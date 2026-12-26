// Як дріт провисає та втягується.
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class VerletWire : MonoBehaviour
{
    [Header("Connections")]
    [SerializeField] private Transform startAnchor;
    [SerializeField] private Transform plug;

    [Header("Wire Physics")]
    [SerializeField, Range(2, 40)] private int minSegments = 5;
    [SerializeField, Range(5, 40)] private int segments = 24;
    [SerializeField] private float maxWireLength = 1.5f;
    [SerializeField] private float gravity = 9.81f;
    [SerializeField, Range(0f, 1f)] private float damping = 0.98f;
    [SerializeField, Range(1, 40)] private int iterations = 24;
    [SerializeField, Range(1, 4)] private int substeps = 2;

    [Header("Extension")]
    [SerializeField] private float slackMultiplier = 1f;
    [SerializeField] private float visibleThreshold = 0.0005f;
    [SerializeField] private float wireWidth = 0.025f;

    [Header("Visual Settings")]
    [SerializeField] private float visualTolerance = 0.005f;

    [Header("Collisions")]
    [SerializeField] private LayerMask collisionMask;
    [SerializeField] private float wireRadius = 0.0125f;
    [SerializeField] private float anchorClearance = 0.015f;
    [SerializeField] private float collisionSkin = 0.001f;

    // Дріт може бути схований, захоплений, у падінні, на паузі, у втягуванні або підключений.
    private enum State { Stored, Dragging, Falling, Waiting, Retracting, Connected }
    private State state;
    private LineRenderer lineRenderer;
    private Vector3[] points, previousPoints, collisionPositions;
    private readonly Collider[] collisionHits = new Collider[24];
    private int activeSegments;
    private float currentWireLength;
    private bool isExtended;
    private float elapsed, settledTime, pauseTime, retractSpeed, fallLimit, retractElapsed;
    private LayerMask plugObstacleMask;
    private float plugRadius = 0.0125f;
    private float plugSkin = 0.001f;

    public float CurrentWireLength => currentWireLength;
    public float SlackMultiplier => Mathf.Max(1f, slackMultiplier);
    public bool IsReturning => state == State.Falling || state == State.Waiting || state == State.Retracting;
    public bool IsRetracting => state == State.Retracting;
    // Коли штекер у руці чи роз’ємі, його положення задається ззовні.
    private bool EndIsPinned => state == State.Dragging || state == State.Connected;

    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        if (startAnchor == null || plug == null)
        {
            Debug.LogError("VerletWire: Missing connections!", this);
            enabled = false;
            return;
        }
        lineRenderer.useWorldSpace = true;
        lineRenderer.widthMultiplier = wireWidth;
        lineRenderer.numCapVertices = 6;
        ResetWire();
    }

    public void ConfigurePlugCollisions(LayerMask mask, float radius, float skin)
    {
        plugObstacleMask = mask;
        plugRadius = Mathf.Max(0.0001f, radius);
        plugSkin = Mathf.Max(0f, skin);
    }

    public void SetMaxWireLength(float length)
    {
        maxWireLength = Mathf.Max(0.001f, length);
    }

    public void SetDragging(bool dragging)
    {
        if (!dragging)
        {
            if (state == State.Dragging) BeginReturn(0.2f, 0.25f, 1.5f);
            return;
        }
        state = State.Dragging;
        if (isExtended) previousPoints[activeSegments] = points[activeSegments] = plug.position;
    }

    // Під час перетягування обмежуємо довжину й перевіряємо шлях до нової позиції.
    public void MoveDraggedPlug(Vector3 target)
    {
        if (state != State.Dragging || startAnchor == null) return;
        Vector3 offset = target - startAnchor.position;
        if (offset.magnitude > maxWireLength)
            target = startAnchor.position + offset.normalized * maxWireLength;
        LayerMask mask = plugObstacleMask.value != 0 ? plugObstacleMask : collisionMask;
        Vector3 safe = Sweep(plug.position, target, plugRadius, mask, plugSkin, true);
        if (Vector3.Distance(startAnchor.position, safe) <= maxWireLength + 0.0001f)
            plug.position = safe;
        UpdatePinnedLength();
    }

    // Перевіряємо, чи дістане штекер до точки без проходження крізь перешкоду.
    public bool CanSnap(Vector3 target)
    {
        if (Vector3.Distance(startAnchor.position, target) > maxWireLength + 0.0001f)
            return false;
        LayerMask mask = plugObstacleMask.value != 0 ? plugObstacleMask : collisionMask;
        return Vector3.Distance(Sweep(plug.position, target, plugRadius,
            mask, plugSkin), target) <= 0.0005f;
    }

    // Після підключення закріплюємо кінець у заданій точці.
    public void PinConnected(Vector3 target)
    {
        state = State.Connected;
        plug.position = target;
        UpdatePinnedLength();
    }

    // Відпущений штекер спочатку падає, потім чекає і втягується.
    public void BeginReturn(float pause, float speed, float maximumFallTime)
    {
        if (state == State.Connected || startAnchor == null) return;
        UpdatePinnedLength();
        if (!isExtended) { ResetWire(); return; }
        state = State.Falling;
        elapsed = settledTime = retractElapsed = 0f;
        pauseTime = Mathf.Max(0f, pause);
        retractSpeed = Mathf.Max(0.01f, speed);
        fallLimit = Mathf.Max(0.15f, maximumFallTime);
        // Однакові позиції прибирають початковий ривок під час відпускання.
        previousPoints[activeSegments] = points[activeSegments] = plug.position;
    }

    // Нарощуємо видиму довжину до заданої межі й оновлюємо точки закріплення.
    private void UpdatePinnedLength()
    {
        float distance = Vector3.Distance(startAnchor.position, plug.position);
        currentWireLength = Mathf.Clamp(Mathf.Max(currentWireLength,
            distance * SlackMultiplier), 0f, maxWireLength);
        if (!isExtended && distance >= visibleThreshold)
        {
            isExtended = true;
            InitializeStraight();
            lineRenderer.enabled = true;
        }
        if (isExtended)
        {
            UpdateSegmentCount();
            points[0] = startAnchor.position;
            points[activeSegments] = plug.position;
            previousPoints[activeSegments] = plug.position;
        }
    }

    // Кроки симуляції виконуються через фіксовані проміжки ігрового часу.
    private void FixedUpdate()
    {
        if (state == State.Stored || startAnchor == null || plug == null) return;
        if (EndIsPinned) UpdatePinnedLength();
        if (!isExtended) return;

        float dt = Time.fixedDeltaTime;
        Vector3 before = plug.position;
        if (state == State.Retracting)
        {
            currentWireLength = Mathf.MoveTowards(currentWireLength, 0.001f, retractSpeed * dt);
            retractElapsed += dt;
            UpdateSegmentCount();
        }

        int steps = Mathf.Max(1, substeps);
        // Ділимо фізичний крок на менші частини для стійкості розрахунку.
        for (int s = 0; s < steps; s++) Simulate(dt / steps, steps);
        if (!EndIsPinned) plug.position = points[activeSegments];

        // Чекаємо сповільнення або завершення ліміту падіння перед паузою.
        if (state == State.Falling)
        {
            elapsed += dt;
            float speed = Vector3.Distance(before, plug.position) / Mathf.Max(dt, 0.0001f);
            if (speed < 0.06f) settledTime += dt;
            else settledTime = 0f;
            if ((elapsed >= 0.15f && settledTime >= 0.15f) || elapsed >= fallLimit)
            {
                state = State.Waiting;
                elapsed = 0f;
            }
        }
        else if (state == State.Waiting)
        {
            elapsed += dt;
            if (elapsed >= pauseTime) state = State.Retracting;
        }
        else if (state == State.Retracting)
        {
            float distance = Vector3.Distance(startAnchor.position, plug.position);
            if (currentWireLength <= 0.0011f && distance <= 0.008f)
            {
                ResetWire();
            }
            else if (retractElapsed > maxWireLength / retractSpeed + 2f)
            {
                Debug.LogWarning("[Wire] Return obstructed; resetting " + name, this);
                ResetWire();
            }
        }
    }

    private void InitializeStraight()
    {
        for (int i = 0; i <= activeSegments; i++)
        {
            Vector3 p = Vector3.Lerp(startAnchor.position, plug.position, (float)i / activeSegments);
            points[i] = previousPoints[i] = collisionPositions[i] = p;
        }
    }

    // Зі зміною довжини змінюємо кількість відрізків, зберігаючи форму інтерполяцією.
    private void UpdateSegmentCount()
    {
        int max = Mathf.Max(2, segments);
        int min = Mathf.Clamp(minSegments, 2, max);
        float progress = Mathf.Clamp01(currentWireLength / Mathf.Max(0.001f, maxWireLength));
        int desired = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(min, max, progress)), min, max);
        if (desired == activeSegments) return;
        Vector3[] newPoints = new Vector3[desired + 1];
        Vector3[] newPrevious = new Vector3[desired + 1];
        for (int i = 0; i <= desired; i++)
        {
            float oldIndex = (float)i / desired * activeSegments;
            int a = Mathf.Min(Mathf.FloorToInt(oldIndex), activeSegments);
            int b = Mathf.Min(a + 1, activeSegments);
            float t = oldIndex - a;
            newPoints[i] = Vector3.Lerp(points[a], points[b], t);
            newPrevious[i] = Vector3.Lerp(previousPoints[a], previousPoints[b], t);
        }
        points = newPoints;
        previousPoints = newPrevious;
        collisionPositions = (Vector3[])points.Clone();
        activeSegments = desired;
        lineRenderer.positionCount = activeSegments + 1;
    }

    // Спочатку прогнозуємо рух вільних точок, далі уточнюємо форму дроту.
    private void Simulate(float dt, int steps)
    {
        bool pinned = EndIsPinned;
        int last = activeSegments;
        int freeLast = pinned ? last - 1 : last;
        Vector3 anchor = startAnchor.position;
        points[0] = anchor;
        if (pinned) points[last] = plug.position;
        float damp = Mathf.Pow(Mathf.Clamp01(damping), 1f / steps);
        float gravityScale = Mathf.Clamp01(currentWireLength / 0.025f);
        for (int i = 1; i <= freeLast; i++)
        {
            Vector3 p = points[i];
            // У методі Верле різниця двох позицій дає зміщення за попередній крок.
            Vector3 velocity = (p - previousPoints[i]) * damp;
            previousPoints[i] = p;
            collisionPositions[i] = p;
            // Додаємо інерцію зі згасанням і зміщення від тяжіння, пропорційне dt².
            points[i] = p + velocity + Vector3.down * (gravity * gravityScale * dt * dt);
        }
        ResolveCollisions(freeLast);

        // Визначаємо бажану довжину одного відрізка.
        float rest = Mathf.Max(0.00001f, currentWireLength / last);
        int solverIterations = Mathf.Max(1, iterations);
        // Кілька проходів поступово виправляють похибки вздовж усього дроту.
        for (int j = 0; j < solverIterations; j++)
        {
            for (int k = 0; k < last; k++)
            {
                int i = (j & 1) == 0 ? k : last - 1 - k;
                Vector3 delta = points[i + 1] - points[i];
                float length = delta.magnitude;
                if (length < 0.000001f) continue;
                float error = length - rest;
                // Слабше виправляємо стискання, щоб дріт міг згинатися.
                if (error < 0f) error *= 0.12f;
                // Нульова вага залишає закріплений кінець нерухомим.
                float wa = i == 0 ? 0f : 1f;
                float wb = pinned && i + 1 == last ? 0f : 1f;
                if (wa + wb == 0f) continue;
                Vector3 correction = delta * (error / length / (wa + wb));
                points[i] += correction * wa;
                points[i + 1] -= correction * wb;
            }
            for (int i = 1; i <= freeLast; i++)
            {
                // Додатково обмежуємо віддалення кожної точки від закріплених кінців.
                points[i] = LimitDistance(points[i], anchor, rest * i);
                if (pinned) points[i] = LimitDistance(points[i], plug.position, rest * (last - i));
            }
            if ((j + 1) % 6 == 0) ResolveCollisions(freeLast);
        }
        ResolveCollisions(freeLast);
        points[0] = anchor;
        if (pinned) points[last] = plug.position;
    }

    private static Vector3 LimitDistance(Vector3 point, Vector3 anchor, float radius)
    {
        Vector3 delta = point - anchor;
        float length = delta.magnitude;
        return length > radius && length > 0.000001f ? anchor + delta * (radius / length) : point;
    }

    // Виштовхуємо точку, якщо вона вже опинилась усередині перешкоди.
    private Vector3 PushOutside(Vector3 position, float radius, LayerMask mask)
    {
        if (mask.value == 0) return position;
        for (int pass = 0; pass < 3; pass++)
        {
            int count = Physics.OverlapSphereNonAlloc(position, radius,
                collisionHits, mask, QueryTriggerInteraction.Ignore);
            bool moved = false;
            for (int h = 0; h < count; h++)
            {
                Collider obstacle = collisionHits[h];
                if (obstacle == null) continue;
                Vector3 offset = position - obstacle.ClosestPoint(position);
                float distance = offset.magnitude;
                Vector3 correction = Vector3.zero;
                if (distance > 0.000001f)
                {
                    if (distance < radius)
                        correction = offset / distance * (radius - distance + 0.00005f);
                }
                else if (obstacle is BoxCollider box)
                {
                    correction = BoxExit(box, position, radius + 0.00005f);
                }
                if (correction.sqrMagnitude > 0.000000000001f)
                {
                    position += correction;
                    moved = true;
                }
            }
            if (!moved) break;
        }
        return position;
    }

    // Перевіряємо траєкторію сферою, враховуючи товщину дроту чи штекера.
    private Vector3 Sweep(Vector3 from, Vector3 to, float radius, LayerMask mask,
        float skin, bool slide = false)
    {
        if (mask.value == 0) return to;
        radius = Mathf.Max(0.0001f, radius);
        skin = Mathf.Max(0.0001f, skin);
        Vector3 position = PushOutside(from, radius + skin, mask);
        Vector3 remaining = to - position;
        int passes = slide ? 3 : 1;
        for (int i = 0; i < passes; i++)
        {
            float distance = remaining.magnitude;
            if (distance < 0.000001f) break;
            Vector3 direction = remaining / distance;
            if (!Physics.SphereCast(position, radius, direction, out RaycastHit hit,
                distance + skin, mask, QueryTriggerInteraction.Ignore))
            {
                position += remaining;
                break;
            }
            float allowed = Mathf.Clamp(hit.distance - skin, 0f, distance);
            Vector3 movement = direction * allowed;
            position += movement;
            if (!slide) break;
            remaining -= movement;
            // При ковзанні прибираємо частину руху, спрямовану всередину стінки.
            float inward = Vector3.Dot(remaining, hit.normal);
            if (inward >= 0f) break;
            remaining -= hit.normal * inward;
        }
        return PushOutside(position, radius + skin, mask);
    }

    // Виправляємо зіткнення вільних точок і зберігаємо рух уздовж поверхні.
    private void ResolveCollisions(int freeLast)
    {
        for (int i = 1; i <= freeLast; i++)
        {
            bool end = i == activeSegments;
            float radius = end ? plugRadius : Mathf.Max(0.0001f, wireRadius);
            float skin = end ? plugSkin : Mathf.Max(0f, collisionSkin);
            LayerMask mask = end && plugObstacleMask.value != 0 ? plugObstacleMask : collisionMask;
            Vector3 from = collisionPositions[i];
            Vector3 desired = points[i];
            Vector3 p = desired;
            if (Vector3.Distance(p, startAnchor.position) > anchorClearance && mask.value != 0)
            {
                p = Sweep(from, p, radius, mask, skin);
            }
            Vector3 correction = p - desired;
            if (correction.sqrMagnitude > 0.0000000001f)
            {
                Vector3 normal = correction.normalized;
                Vector3 velocity = desired - previousPoints[i];
                float inward = Vector3.Dot(velocity, normal);
                if (inward < 0f) velocity -= inward * normal;
                previousPoints[i] = p - velocity * 0.85f;
            }
            points[i] = collisionPositions[i] = p;
        }
    }

    // Для точки всередині коробки шукаємо найближчу грань для виходу.
    private static Vector3 BoxExit(BoxCollider box, Vector3 point, float radius)
    {
        Transform t = box.transform;
        Vector3 local = t.InverseTransformPoint(point) - box.center;
        Vector3 half = box.size * 0.5f;
        Vector3 scale = t.lossyScale;
        float x = (half.x - Mathf.Abs(local.x)) * Mathf.Abs(scale.x);
        float y = (half.y - Mathf.Abs(local.y)) * Mathf.Abs(scale.y);
        float z = (half.z - Mathf.Abs(local.z)) * Mathf.Abs(scale.z);
        if (x < -0.00001f || y < -0.00001f || z < -0.00001f) return Vector3.zero;
        Vector3 normal;
        float depth;
        if (x <= y && x <= z) { normal = Vector3.right * (local.x < 0f ? -1f : 1f); depth = x; }
        else if (y <= z) { normal = Vector3.up * (local.y < 0f ? -1f : 1f); depth = y; }
        else { normal = Vector3.forward * (local.z < 0f ? -1f : 1f); depth = z; }
        return t.TransformVector(normal).normalized * (Mathf.Max(0f, depth) + radius);
    }

    // Перед відображенням передаємо кінцеві координати точок у LineRenderer.
    private void LateUpdate()
    {
        if (!isExtended || lineRenderer == null) return;
        points[0] = startAnchor.position;
        if (EndIsPinned) points[activeSegments] = plug.position;
        lineRenderer.positionCount = activeSegments + 1;
        lineRenderer.SetPositions(points);
        lineRenderer.Simplify(visualTolerance);
    }

    // Повертаємо штекер до початку, скидаємо точки та ховаємо лінію.
    public void ResetWire()
    {
        if (startAnchor == null || plug == null) return;
        if (lineRenderer == null) lineRenderer = GetComponent<LineRenderer>();
        state = State.Stored;
        plug.position = startAnchor.position;
        currentWireLength = 0f;
        isExtended = false;
        activeSegments = Mathf.Clamp(minSegments, 2, Mathf.Max(2, segments));
        points = new Vector3[activeSegments + 1];
        previousPoints = new Vector3[activeSegments + 1];
        collisionPositions = new Vector3[activeSegments + 1];
        InitializeStraight();
        lineRenderer.positionCount = 0;
        lineRenderer.enabled = false;
        lineRenderer.positionCount = activeSegments + 1;
    }

    public void ResetForPuzzle() => ResetWire();

#if UNITY_EDITOR
    [ContextMenu("DEBUG / Reset Wire")]
    private void DebugResetWire() => ResetWire();
#endif
}
