using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class WirePlugDrag : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform startAnchor;
    [SerializeField] private Transform dragPlaneTransform;
    [SerializeField] private Camera puzzleCamera;
    [SerializeField] private Collider plugCollider;

    [Header("Dragging")]
    [SerializeField] private float maxReach = 1.5f;
    [SerializeField] private float dragSpeed = 3f;
    [SerializeField] private float resistance = 0.5f;

    [Header("Testing")]
    [SerializeField] private bool unlockCursorForTesting = true;

    [Header("Connection")]
    [SerializeField] private int wireId = 0;
    [SerializeField]
    private WireSocket[] availableSockets =
        new WireSocket[6];
    [SerializeField] private float snapDistance = 0.18f;

    [Header("Falling Plug")]
    [SerializeField] private float fallGravity = 9.81f;

    [Header("Ground And Retraction")]
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private float groundPause = 0.5f;
    [SerializeField] private float maxFallTime = 4f;
    [SerializeField] private float retractSpeed = 0.3f;
    [SerializeField] private float floorClearance = 0.025f;

    private Coroutine fallingCoroutine;
    private bool isConnected;
    private WireSocket connectedSocket;
    public bool IsConnected => isConnected;
    private bool isDragging;
    private Vector3 grabOffset;

    private void Awake()
    {
        if (puzzleCamera == null)
            puzzleCamera = Camera.main;

        if (plugCollider == null)
            plugCollider = GetComponent<Collider>();
    }

    private void Start()
    {
#if UNITY_EDITOR
        if (unlockCursorForTesting)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
#endif
    }

    private void Update()
    {
        if (isConnected || fallingCoroutine != null)
            return;

        Mouse mouse = Mouse.current;

        if (mouse == null || puzzleCamera == null ||
            startAnchor == null || plugCollider == null ||
            dragPlaneTransform == null)
            return;

        Vector2 mousePosition = mouse.position.ReadValue();

        Ray ray = puzzleCamera.ScreenPointToRay(mousePosition);

        if (mouse.leftButton.wasPressedThisFrame && !isDragging)
        {
            RaycastHit hit;

            if (plugCollider.Raycast(ray, out hit, 100f))
            {
                isDragging = true;

                if (TryGetMousePoint(ray, out Vector3 point))
                    grabOffset = transform.position - point;
                else
                    grabOffset = Vector3.zero;

                Debug.Log("[Wire] Plug grabbed: " + name);
            }
        }

        if (isDragging && mouse.leftButton.isPressed)
        {
            DragPlug(ray);
        }

        if (isDragging && mouse.leftButton.wasReleasedThisFrame)
        {
            isDragging = false;

            TryConnectSocket();
            if (!isConnected)
            {
                StartFalling();
            }

            Debug.Log("[Wire] Plug released: " + name);
        }
    }

    private bool TryGetMousePoint(Ray ray, out Vector3 point)
    {
        Plane plane = new Plane(
            dragPlaneTransform.forward,
            startAnchor.position
        );

        if (plane.Raycast(ray, out float distance))
        {
            point = ray.GetPoint(distance);
            return true;
        }

        point = Vector3.zero;
        return false;
    }

    private void DragPlug(Ray ray)
    {
        if (!TryGetMousePoint(ray, out Vector3 mousePoint))
            return;

        Vector3 target = mousePoint + grabOffset;

        // Keep movement on the panel plane.
        Plane plane = new Plane(
            dragPlaneTransform.forward,
            startAnchor.position
        );

        target = plane.ClosestPointOnPlane(target);

        Vector3 direction = target - startAnchor.position;

        // Limit how far the plug can be pulled.
        if (direction.magnitude > maxReach)
        {
            target = startAnchor.position +
                     direction.normalized * maxReach;
        }

        // Increase resistance near maximum reach.
        float distanceFromStart = Vector3.Distance(
            transform.position,
            startAnchor.position
        );

        float reachRatio = Mathf.Clamp01(
            distanceFromStart / Mathf.Max(maxReach, 0.01f)
        );

        float slowdown = Mathf.Lerp(
            1f,
            Mathf.Clamp01(1f - resistance),
            reachRatio
        );

        float speed = dragSpeed * slowdown;

        transform.position = Vector3.MoveTowards(
            transform.position,
            target,
            speed * Time.deltaTime
        );
    }

    public void SetMaxReach(float length)
    {
        maxReach = length;
    }

    private void TryConnectSocket()
    {
        if (isConnected || availableSockets == null)
            return;

        WireSocket nearestSocket = null;
        float nearestDistance = snapDistance;

        // Find the closest socket.
        foreach (WireSocket socket in availableSockets)
        {
            if (socket == null)
                continue;

            float distance = Vector3.Distance(
                transform.position,
                socket.ConnectionPosition
            );

            if (distance <= nearestDistance)
            {
                nearestDistance = distance;
                nearestSocket = socket;
            }
        }

        // No socket is close enough.
        if (nearestSocket == null)
            return;

        // Check whether this connection is correct.
        if (nearestSocket.TryConnect(wireId))
        {
            StopFalling();
            transform.position = nearestSocket.ConnectionPosition;

            isConnected = true;
            connectedSocket = nearestSocket;

            Debug.Log(
                $"[WirePuzzle] {name} connected to {nearestSocket.name}"
            );
        }
        else if (!nearestSocket.IsOccupied)
        {
            Debug.LogWarning(
                $"BOOM! Wire {wireId + 1:00} Ч WRONG CONNECTION!"
            );
        }
    }



    public void ResetPlug()
    {
        // «упин€Їмо пад≥нн€ та вт€гуванн€.
        if (fallingCoroutine != null)
        {
            StopCoroutine(fallingCoroutine);
            fallingCoroutine = null;
        }

        // «в≥льн€Їмо зайн€тий роз'Їм.
        if (connectedSocket != null)
        {
            connectedSocket.ResetSocket();
            connectedSocket = null;
        }

        // —кидаЇмо стан штекера.
        isDragging = false;
        isConnected = false;
        grabOffset = Vector3.zero;

        // ѕовертаЇмо штекер на початок.
        if (startAnchor != null)
            transform.position = startAnchor.position;

        // —кидаЇмо ф≥зику та довжину проводу.
        VerletWire wire = GetComponentInParent<VerletWire>();

        if (wire != null)
            wire.ResetWire();

        Debug.Log("[Wire] Plug reset: " + name);
    }

    private void StartFalling()
    {
        if (fallingCoroutine != null)
            StopCoroutine(fallingCoroutine);

        fallingCoroutine = StartCoroutine(FallDown());
    }

    private void StopFalling()
    {
        if (fallingCoroutine != null)
        {
            StopCoroutine(fallingCoroutine);
            fallingCoroutine = null;
        }
    }

    private IEnumerator FallDown()
    {
        if (isConnected)
        {
            fallingCoroutine = null;
            yield break;
        }
        VerletWire wire = GetComponentInParent<VerletWire>();

        if (startAnchor == null)
        {
            fallingCoroutine = null;
            yield break;
        }

        Vector3 anchor = startAnchor.position;

        float slack = wire != null
            ? wire.SlackMultiplier
            : 1f;

        // «апам'€товуЇмо вже вит€гнуту довжину.
        // ѕ≥д час пад≥нн€ вона Ќ≈ зб≥льшуЇтьс€.
        float releasedLength = wire != null
            ? Mathf.Max(
                wire.CurrentWireLength,
                Vector3.Distance(anchor, transform.position) * slack
              )
            : Vector3.Distance(anchor, transform.position);

        releasedLength = Mathf.Min(releasedLength, maxReach);

        float ropeRadius = releasedLength / slack;

        // «находимо п≥длогу п≥д штекером.
        bool hasGround = Physics.Raycast(
            transform.position + Vector3.up * 0.05f,
            Vector3.down,
            out RaycastHit groundHit,
            5f,
            groundMask,
            QueryTriggerInteraction.Ignore
        );

        float floorY = hasGround
            ? groundHit.point.y + floorClearance
            : float.NegativeInfinity;

        // „и може пров≥д взагал≥ д≥стати до п≥длоги?
        bool canReachGround = hasGround &&
            Mathf.Abs(anchor.y - floorY) <= ropeRadius;

        // ---------------------------
        // ≈“јѕ 1. ѕјƒ≤ЌЌя
        // ---------------------------

        Vector3 velocity = Vector3.zero;
        float elapsed = 0f;
        float settledTime = 0f;

        while (elapsed < maxFallTime)
        {
            float dt = Mathf.Min(Time.deltaTime, 0.033f);

            velocity += Vector3.down * fallGravity * dt;
            velocity *= Mathf.Exp(-1.5f * dt);

            Vector3 next = transform.position + velocity * dt;

            // ќбмежуЇмо рух вже вит€гнутою довжиною.
            Vector3 offset = next - anchor;

            if (offset.magnitude > ropeRadius)
            {
                Vector3 normal = offset.normalized;

                next = anchor + normal * ropeRadius;

                float outward = Vector3.Dot(velocity, normal);

                if (outward > 0f)
                    velocity -= normal * outward;
            }

            bool grounded = false;

            // Ўтекер не проходить кр≥зь п≥длогу.
            if (canReachGround && next.y <= floorY)
            {
                next.y = floorY;
                velocity.y = 0f;
                grounded = true;
            }

            transform.position = next;

            // якщо пров≥д закороткий, чекаЇмо,
            // поки штекер заспокоњтьс€ у п≥дв≥шеному стан≥.
            bool ropeTaut =
                Vector3.Distance(anchor, next) >= ropeRadius - 0.002f;

            if (!grounded && ropeTaut &&
                velocity.sqrMagnitude < 0.0025f)
            {
                settledTime += dt;
            }
            else
            {
                settledTime = 0f;
            }

            elapsed += dt;

            if (grounded || settledTime >= 0.25f)
                break;

            yield return null;
        }

        // ---------------------------
        // ≈“јѕ 2. ѕј”«ј
        // ---------------------------

        yield return new WaitForSeconds(groundPause);

        // ---------------------------
        // ≈“јѕ 3. ѕќ¬≤Ћ№Ќ≈ ¬“я√”¬јЌЌя
        // ---------------------------
        if (isConnected)
        {
            fallingCoroutine = null;
            yield break;
        }

        float remainingLength = releasedLength;

        while (remainingLength > 0.015f)
        {
            float dt = Time.deltaTime;

            remainingLength = Mathf.MoveTowards(
                remainingLength,
                0f,
                retractSpeed * dt
            );

            float allowedRadius = remainingLength / slack;

            Vector3 current = transform.position;
            Vector3 offset = current - anchor;

            // якщо штекер на п≥длоз≥, спочатку
            // т€гнемо його ѕќ ѕ≤ƒЋќ«≤.
            if (canReachGround &&
                current.y <= floorY + 0.04f &&
                anchor.y >= floorY)
            {
                float height = anchor.y - floorY;

                if (allowedRadius >= height)
                {
                    float horizontalRadius = Mathf.Sqrt(
                        Mathf.Max(
                            0f,
                            allowedRadius * allowedRadius -
                            height * height
                        )
                    );

                    Vector2 horizontal = new Vector2(
                        current.x - anchor.x,
                        current.z - anchor.z
                    );

                    if (horizontal.magnitude > horizontalRadius)
                    {
                        horizontal = horizontal.normalized *
                                     horizontalRadius;

                        current = new Vector3(
                            anchor.x + horizontal.x,
                            floorY,
                            anchor.z + horizontal.y
                        );
                    }
                }
            }

            //  оли пров≥д нат€гнувс€, в≥н починаЇ
            // п≥дт€гувати штекер до початковоњ точки.
            offset = current - anchor;

            if (offset.magnitude > allowedRadius)
            {
                current = anchor +
                    offset.normalized * allowedRadius;
            }

            transform.position = current;

            // ќдночасно скорочуЇтьс€ сам кабель.
            if (wire != null)
                wire.RetractWire(remainingLength);

            yield return null;
        }

        // ѕовн≥стю прибираЇмо пров≥д у панель.
        if (wire != null)
            wire.ResetWire();
        else
            transform.position = anchor;

        fallingCoroutine = null;
    }
}
