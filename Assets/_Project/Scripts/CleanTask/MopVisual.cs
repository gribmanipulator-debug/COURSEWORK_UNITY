using UnityEngine;

[DefaultExecutionOrder(1000)]
public class MopVisual : MonoBehaviour
{
    [Tooltip("Pose з heldPrefab: початок координат у місці хвату")]
    [SerializeField] private Transform pose;
    [Tooltip("Порожній об'єкт у центрі низу головки швабри (точка торкання підлоги)")]
    [SerializeField] private Transform head;

    [Header("Рух")]
    [SerializeField] private float blendSpeed = 8f;
    [SerializeField] private float followSpeed = 18f;
    [Tooltip("Градуси скручування головки при швидкому русі. 0 = вимкнено")]
    [SerializeField] private float wobbleDegrees = 6f;
    [SerializeField] private float wobbleSpeed = 11f;

    [Header("Підлога")]
    [SerializeField] private LayerMask floorMask = ~0;
    [SerializeField] private float floorClearance = 0.015f;
    [SerializeField] private float probeUp = 0.6f;

    [Tooltip("Рендерери швабри. Порожньо: беруться всі з префаба")]
    [SerializeField] private Renderer[] bodyRenderers;

    private Vector3 idleLocalPos;
    private Quaternion idleLocalRot;
    private float blend;
    private Vector3 smoothed;
    private Vector3 prevSmoothed;
    private bool hasSmoothed;
    private readonly RaycastHit[] hitBuffer = new RaycastHit[8];

    private void Awake()
    {
        if (pose == null) pose = transform.Find("Pose");
        if (pose == null || head == null)
        {
            Debug.LogError("MopVisual: заповни Pose і Head.", this);
            enabled = false;
            return;
        }
        if (bodyRenderers == null || bodyRenderers.Length == 0)
            bodyRenderers = GetComponentsInChildren<Renderer>();

        idleLocalPos = pose.localPosition;
        idleLocalRot = pose.localRotation;
    }

    private void LateUpdate()
    {
        MopTool tool = MopTool.Instance;
        bool mopping = tool != null && tool.IsMopping;

        blend = Mathf.MoveTowards(blend, mopping ? 1f : 0f, Time.deltaTime * blendSpeed);
        float eased = blend * blend * (3f - 2f * blend);

        pose.localPosition = idleLocalPos;
        pose.localRotation = idleLocalRot;

        if (mopping)
        {
            Vector3 target = tool.ContactPoint + Vector3.up * floorClearance;

            if (!hasSmoothed)
            {
                smoothed = head.position;
                prevSmoothed = smoothed;
                hasSmoothed = true;
            }

            smoothed = Vector3.Lerp(smoothed, target, 1f - Mathf.Exp(-followSpeed * Time.deltaTime));
        }
        else if (blend <= 0f)
        {
            hasSmoothed = false;
        }

        if (eased > 0.001f && hasSmoothed) ApplyMopPose(eased);

        PushOutOfFloor();
    }

    private void ApplyMopPose(float eased)
    {
        Vector3 grip = pose.position;
        Vector3 toHead = head.position - grip;
        Vector3 desired = smoothed - grip;

        if (toHead.sqrMagnitude < 1e-6f || desired.sqrMagnitude < 1e-6f) return;

        Quaternion delta = Quaternion.FromToRotation(toHead, desired);
        pose.rotation = Quaternion.Slerp(pose.rotation, delta * pose.rotation, eased);

        if (wobbleDegrees > 0f && Time.deltaTime > 0f)
        {
            float speed = (smoothed - prevSmoothed).magnitude / Time.deltaTime;
            float amount = Mathf.Clamp01(speed / 1.5f);
            float angle = Mathf.Sin(Time.time * wobbleSpeed) * wobbleDegrees * amount * eased;
            pose.rotation = Quaternion.AngleAxis(angle, desired.normalized) * pose.rotation;
        }
        prevSmoothed = smoothed;

        pose.position += (smoothed - head.position) * eased;
    }

    // Не дає голівці провалитися під підлогу, коли дивишся вниз
    // Не дає швабрі провалитися під підлогу: перевіряє всі кути меша, а не лише Head
    private void PushOutOfFloor()
    {
        int mask = floorMask & ~LayerMask.GetMask("Interactable", "Carryable");
        float maxNeed = 0f;
        float yLimit = head.position.y + 0.35f;

        foreach (Renderer r in bodyRenderers)
        {
            if (r == null) continue;

            Bounds lb = r.localBounds;
            Vector3 c = lb.center;
            Vector3 e = lb.extents;
            Transform t = r.transform;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = c + new Vector3(
                    (i & 1) == 0 ? -e.x : e.x,
                    (i & 2) == 0 ? -e.y : e.y,
                    (i & 4) == 0 ? -e.z : e.z);

                Vector3 w = t.TransformPoint(corner);
                if (w.y > yLimit) continue;   // верх держака не перевіряємо

                if (!TryGetFloorY(w, mask, out float floorY)) continue;

                float need = floorY + floorClearance - w.y;
                if (need > maxNeed) maxNeed = need;
            }
        }

        if (TryGetFloorY(head.position, mask, out float headFloor))
        {
            float need = headFloor + floorClearance - head.position.y;
            if (need > maxNeed) maxNeed = need;
        }

        if (maxNeed > 0f) pose.position += Vector3.up * maxNeed;
    }

    private bool TryGetFloorY(Vector3 point, int mask, out float floorY)
    {
        floorY = float.MinValue;

        int count = Physics.RaycastNonAlloc(point + Vector3.up * probeUp, Vector3.down, hitBuffer,
            probeUp + 2f, mask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            if (hitBuffer[i].collider.CompareTag("Player")) continue;
            if (hitBuffer[i].normal.y < 0.5f) continue;
            if (hitBuffer[i].point.y > floorY) floorY = hitBuffer[i].point.y;
        }

        return floorY != float.MinValue;
    }
}