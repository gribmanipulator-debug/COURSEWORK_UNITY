using UnityEngine;

public class MopTool : MonoBehaviour
{
    public static MopTool Instance { get; private set; }

    [SerializeField] private ItemData mopItem;
    [SerializeField] private HeldItemController heldItems;
    [SerializeField] private Transform cameraTransform;

    [Header("Миття")]
    [SerializeField] private float rayDistance = 3f;
    [Tooltip("Найближча і найдальша відстань по горизонталі від гравця, де можна мити")]
    [SerializeField] private float minHorizontalReach = 0.5f;
    [SerializeField] private float maxHorizontalReach = 2f;
    [SerializeField] private float brushRadius = 0.3f;
    [Tooltip("Скільки води знімає один штамп (0..1). Менше = потрібно більше проходів")]
    [SerializeField, Range(0.05f, 1f)] private float wipeAmount = 0.4f;
    [SerializeField, Range(0.2f, 1f)] private float stampSpacing = 0.4f;
    [SerializeField] private float minMoveToWipe = 0.002f;
    [SerializeField] private LayerMask floorMask = ~0;

    [Header("Автоматичний рух швабри")]
    [SerializeField] private bool autoStroke = true;
    [Tooltip("Наскільки швабра йде вперед і назад від точки прицілу (метри в кожен бік)")]
    [SerializeField] private float strokeLength = 0.35f;
    [Tooltip("Повних рухів вперед-назад за секунду")]
    [SerializeField] private float strokeSpeed = 1.4f;
    [Tooltip("Легке хитання вбік, щоб рух не був механічним. 0 = вимкнено")]
    [SerializeField] private float strokeSway = 0.08f;
    [Tooltip("За скільки секунд амплітуда розганяється після натискання")]
    [SerializeField] private float strokeRampTime = 0.15f;
    public bool IsMopping { get; private set; }
    public bool HasContact { get; private set; }
    public Vector3 ContactPoint { get; private set; }

    private PlayerControls controls;
    private bool hasLast;
    private float strokePhase;
    private float strokeBlend;
    private Vector3 lastPoint;
    private readonly RaycastHit[] hitBuffer = new RaycastHit[8];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        Instance = this;
        controls = new PlayerControls();

        if (heldItems == null) heldItems = GetComponent<HeldItemController>();
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
    }

    private void OnEnable() => controls.Player.Enable();
    private void OnDisable() => controls.Player.Disable();

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        bool mopInHand = heldItems != null && mopItem != null && heldItems.HeldItem == mopItem;

        Vector3 aimPoint = default;
        bool hasAim = mopInHand && TryGetFloorPoint(out aimPoint);
        bool pressed = mopInHand && controls.Player.Grab.IsPressed();

        HasContact = hasAim;
        IsMopping = pressed && hasAim;

        if (!IsMopping)
        {
            hasLast = false;
            strokePhase = 0f;
            strokeBlend = 0f;
            if (hasAim) ContactPoint = aimPoint;
            return;
        }

        ContactPoint = autoStroke ? ApplyStroke(aimPoint) : aimPoint;

        if (!hasLast)
        {
            lastPoint = ContactPoint;
            hasLast = true;
            return;
        }

        float dist = Vector3.Distance(lastPoint, ContactPoint);
        if (dist < minMoveToWipe) return;

        if (dist > 1.2f)
        {
            lastPoint = ContactPoint;
            return;
        }

        float step = Mathf.Max(brushRadius * stampSpacing, 0.02f);
        int n = Mathf.CeilToInt(dist / step);
        for (int i = 1; i <= n; i++)
            Stamp(Vector3.Lerp(lastPoint, ContactPoint, (float)i / n));

        lastPoint = ContactPoint;
    }

    private void Stamp(Vector3 point)
    {
        for (int i = Puddle.All.Count - 1; i >= 0; i--)
        {
            if (i >= Puddle.All.Count) continue;
            Puddle.All[i].Erase(point, brushRadius, wipeAmount);
        }
    }

    private bool TryGetFloorPoint(out Vector3 point)
    {
        point = default;
        if (cameraTransform == null) return false;

        int mask = floorMask & ~LayerMask.GetMask("Interactable", "Carryable");
        var ray = new Ray(cameraTransform.position, cameraTransform.forward);
        int count = Physics.RaycastNonAlloc(ray, hitBuffer, rayDistance, mask, QueryTriggerInteraction.Ignore);

        int best = -1;
        float bestDist = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            if (hitBuffer[i].collider.CompareTag("Player")) continue;
            if (hitBuffer[i].distance < bestDist)
            {
                bestDist = hitBuffer[i].distance;
                best = i;
            }
        }

        if (best < 0) return false;

        RaycastHit h = hitBuffer[best];
        if (h.normal.y < 0.7f) return false;

        Vector3 flat = h.point - transform.position;
        flat.y = 0f;
        float reach = flat.magnitude;
        if (reach < minHorizontalReach || reach > maxHorizontalReach) return false;

        point = h.point;
        return true;
    }
    private Vector3 ApplyStroke(Vector3 aim)
    {
        strokeBlend = Mathf.MoveTowards(strokeBlend, 1f, Time.deltaTime / Mathf.Max(strokeRampTime, 0.01f));
        strokePhase += Time.deltaTime * strokeSpeed * Mathf.PI * 2f;

        Vector3 fwd = cameraTransform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-4f) return aim;   // дивишся прямо вниз
        fwd.Normalize();
        Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);

        float along = Mathf.Sin(strokePhase) * strokeLength * strokeBlend;
        float side = Mathf.Sin(strokePhase * 0.5f) * strokeSway * strokeBlend;
        Vector3 p = aim + fwd * along + right * side;

        // не виходимо за межі зони миття
        Vector3 flat = p - transform.position;
        flat.y = 0f;
        float reach = flat.magnitude;
        if (reach < minHorizontalReach || reach > maxHorizontalReach)
        {
            float clamped = Mathf.Clamp(reach, minHorizontalReach, maxHorizontalReach);
            Vector3 dir = reach > 1e-4f ? flat / reach : fwd;
            p = transform.position + dir * clamped;
            p.y = aim.y;
        }

        return p;
    }
}