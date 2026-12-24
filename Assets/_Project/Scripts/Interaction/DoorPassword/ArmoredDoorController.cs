using System;
using UnityEngine;
using UnityEngine.Serialization;

public class ArmoredDoorController : MonoBehaviour
{
    // Лише одні двері можуть бути не зачинені одночасно
    private static ArmoredDoorController openDoor;

    public static event Action<string> OnMessage;

    public static event Action<string> OnDoorUnlocked;
    public static bool AnyDoorOpen => openDoor != null;
    public static bool IsDoorOpenNow(string doorId) => openDoor != null && string.Equals(openDoor.doorId, doorId, StringComparison.OrdinalIgnoreCase);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        openDoor = null;
        OnMessage = null;
        OnDoorUnlocked = null;
    }

    public enum LocalAxis { X, Y, Z }

    [SerializeField] private string doorId = "Windmills";
    [SerializeField] private PortalPreloader preloader;

    [Header("Стулка (pivot на петлі!)")]
    [SerializeField] private Transform doorLeaf;
    [FormerlySerializedAs("openEulerOffset")]
    [SerializeField] private Vector3 leafOpenEuler = new Vector3(0f, 90f, 0f);
    [FormerlySerializedAs("openPositionOffset")]
    [SerializeField] private Vector3 leafOpenPosition = Vector3.zero;
    [Tooltip("Скільки секунд відчиняється стулка")]
    [SerializeField] private float leafOpenTime = 1.2f;

    public enum LeafAxisMode { WorldUp, LocalX, LocalY, LocalZ, CustomEuler }

    [Tooltip("Навколо чого обертається стулка. WorldUp: навколо вертикалі світу, як у звичайних дверей")]
    [SerializeField] private LeafAxisMode leafAxisMode = LeafAxisMode.WorldUp;
    [Tooltip("Кут відчинення в градусах. Від'ємне значення відчиняє в інший бік")]
    [SerializeField] private float leafOpenAngle = 90f;

    private Vector3 leafAxisInParent;

    [Header("Вентиль")]
    [Tooltip("Меш ручки, який обертається")]
    [SerializeField] private Transform valveVisual;
    [Tooltip("Порожній об'єкт у ЦЕНТРІ колеса, його синя вісь Z дивиться назовні. Вентиль крутиться навколо нього, навіть якщо pivot меша збоку")]
    [SerializeField] private Transform valvePivot;
    [Tooltip("Використовується, лише коли Valve Pivot порожній: локальна вісь меша")]
    [SerializeField] private LocalAxis valveAxis = LocalAxis.Z;
    [FormerlySerializedAs("valveTotalTurns")]
    [Tooltip("Скільки обертів до повного відкриття засувів. Від'ємне значення міняє напрямок")]
    [SerializeField] private float valveTurns = 3f;
    [Tooltip("Частка повного ходу за секунду: 0.2 = 5 секунд від краю до краю")]
    [SerializeField] private float valveSpeed = 0.2f;
    [Tooltip("true: A крутить вентиль проти годинникової стрілки (ліворуч), D за нею. Вимкни, якщо на якихось дверях вісь Pivot дивиться всередину")]
    [SerializeField] private bool reverseValveRotation = true;

    [Header("Засуви (необов'язково)")]
    [SerializeField] private Transform[] bolts;
    [SerializeField] private Vector3 boltSlideOffset = new Vector3(0f, 0.1f, 0f);

    [Tooltip("true: після зачинення дверей і вентиля в нуль код треба вводити знову (з блокнота). false: двері лишаються розблокованими назавжди")]
    [SerializeField] private bool relockWhenClosed = true;

    [Header("Стан (лише для перегляду в Play Mode)")]
    [SerializeField] private float debugValveProgress;
    [SerializeField] private float debugLeafAmount;
    [SerializeField] private bool debugUnlocked;

    public string DoorId => doorId;
    public bool IsUnlocked { get; private set; }
    public float ValveProgress { get; private set; }
    public float ValveSpeed => valveSpeed;
    public bool BoltsRetracted => ValveProgress >= 0.999f;
    public bool LeafOpenOrMoving => leafAmount > 0.01f || leafTarget > 0.5f;

    private Vector3 leafClosedPos;
    private Quaternion leafClosedRot;
    private Vector3 valveClosedPos;
    private Quaternion valveClosedRot;
    private Vector3 pivotInParent;
    private Vector3 axisInParent;
    private Vector3[] boltClosedPos;

    private float leafAmount;
    private float leafTarget;

    private string lastSayText;
    private float lastSayTime = -10f;

    private void Awake()
    {
        if (doorLeaf != null)
        {
            leafClosedPos = doorLeaf.localPosition;
            leafClosedRot = doorLeaf.localRotation;
            Transform leafParent = doorLeaf.parent;
            leafAxisInParent = leafParent != null
                ? leafParent.InverseTransformDirection(Vector3.up).normalized
                : Vector3.up;

            if (doorLeaf.gameObject.isStatic)
                Debug.LogWarning($"[ArmoredDoor {doorId}] Door Leaf позначений Static і не рухатиметься. Зніми галочку Static.", this);
        }

        if (valveVisual != null)
        {
            valveClosedPos = valveVisual.localPosition;
            valveClosedRot = valveVisual.localRotation;

            if (valvePivot != null)
            {
                Transform parent = valveVisual.parent;
                pivotInParent = parent != null ? parent.InverseTransformPoint(valvePivot.position) : valvePivot.position;
                axisInParent = parent != null
                    ? parent.InverseTransformDirection(valvePivot.forward).normalized
                    : valvePivot.forward;
            }
        }

        if (bolts != null)
        {
            boltClosedPos = new Vector3[bolts.Length];
            for (int i = 0; i < bolts.Length; i++)
                if (bolts[i] != null) boltClosedPos[i] = bolts[i].localPosition;
        }
    }

    private void Start()
    {
        if (DoorCodeManager.Instance != null)
            DoorCodeManager.Instance.OnCodesChanged += HandleCodesChanged;
    }

    private void OnDestroy()
    {
        if (DoorCodeManager.Instance != null)
            DoorCodeManager.Instance.OnCodesChanged -= HandleCodesChanged;
        if (openDoor == this) openDoor = null;
    }

    private void Update()
    {
        debugValveProgress = ValveProgress;
        debugLeafAmount = leafAmount;
        debugUnlocked = IsUnlocked;

        if (Mathf.Approximately(leafAmount, leafTarget)) return;

        leafAmount = Mathf.MoveTowards(leafAmount, leafTarget,
            Time.deltaTime / Mathf.Max(leafOpenTime, 0.05f));
        ApplyLeaf();
    }

    // Нова зміна = нові коди: зачинені двері блокуються знову
    private void HandleCodesChanged()
    {
        if (ValveProgress <= 0f) IsUnlocked = false;
    }

    public bool CanInteract(out string reason)
    {
        if (ShiftManager.Instance != null && !ShiftManager.Instance.IsDoorOpen(doorId))
        {
            reason = "ЦЕЙ ВИМІР НЕДОСТУПНИЙ";
            return false;
        }
        if (openDoor != null && openDoor != this)
        {
            reason = "ІНШІ ДВЕРІ ВІДЧИНЕНІ. СПОЧАТКУ ЗАЧИНІТЬ ЇХ";
            return false;
        }
        reason = null;
        return true;
    }

    public void Say(string message)
    {
        if (message == lastSayText && Time.unscaledTime - lastSayTime < 1.5f) return;
        lastSayText = message;
        lastSayTime = Time.unscaledTime;

        Debug.Log($"[ArmoredDoor {doorId}] {message}");
        OnMessage?.Invoke(message);
    }

    public void Unlock()
    {
        bool was = IsUnlocked;
        IsUnlocked = true;
        if (preloader != null) preloader.SetLoadAllowed(true);
        if (!was) OnDoorUnlocked?.Invoke(doorId);
    }

    // Повертає false, якщо рух заблоковано (стулка відчинена)
    public bool SetValveProgress(float value)
    {
        value = Mathf.Clamp01(value);

        if (value < ValveProgress && LeafOpenOrMoving)
        {
            Say("СПОЧАТКУ ЗАЧИНІТЬ ДВЕРІ");
            return false;
        }

        float old = ValveProgress;
        ValveProgress = value;

        if (old <= 0f && value > 0f)
        {
            openDoor = this;
            if (preloader != null) preloader.SetLoadAllowed(true);
        }
        else if (old > 0f && value <= 0f)
        {
            if (openDoor == this) openDoor = null;
            if (preloader != null) preloader.SetLoadAllowed(false);
            if (relockWhenClosed) IsUnlocked = false;
        }

        ApplyValve();
        return true;
    }

    // Викликається, коли гравець натискає E на стулці
    public void TryToggleLeaf()
    {
        if (!IsUnlocked)
        {
            Say("ЗАБЛОКОВАНО. ВВЕДІТЬ КОД ДОСТУПУ");
            return;
        }

        if (!BoltsRetracted)
        {
            Say($"ЗАСУВИ ЗАКРИТІ. ВІДКРУТІТЬ ВЕНТИЛЬ ({ValveProgress * 100f:F0}%)");
            return;
        }

        leafTarget = leafTarget > 0.5f ? 0f : 1f;
    }

    private void ApplyLeaf()
    {
        if (doorLeaf == null) return;

        float k = Mathf.SmoothStep(0f, 1f, leafAmount);
        float angle = leafOpenAngle * k;

        doorLeaf.localPosition = leafClosedPos + leafOpenPosition * k;

        switch (leafAxisMode)
        {
            case LeafAxisMode.WorldUp:
                doorLeaf.localRotation = Quaternion.AngleAxis(angle, leafAxisInParent) * leafClosedRot;
                break;
            case LeafAxisMode.LocalX:
                doorLeaf.localRotation = leafClosedRot * Quaternion.AngleAxis(angle, Vector3.right);
                break;
            case LeafAxisMode.LocalY:
                doorLeaf.localRotation = leafClosedRot * Quaternion.AngleAxis(angle, Vector3.up);
                break;
            case LeafAxisMode.LocalZ:
                doorLeaf.localRotation = leafClosedRot * Quaternion.AngleAxis(angle, Vector3.forward);
                break;
            default:
                doorLeaf.localRotation = leafClosedRot * Quaternion.Euler(leafOpenEuler * k);
                break;
        }
    }

    private void ApplyValve()
    {
        if (valveVisual != null)
        {
            float angle = ValveProgress * valveTurns * 360f * (reverseValveRotation ? -1f : 1f);

            if (valvePivot != null)
            {
                // Обертання навколо центру колеса, а не навколо pivot меша
                Quaternion q = Quaternion.AngleAxis(angle, axisInParent);
                valveVisual.localRotation = q * valveClosedRot;
                valveVisual.localPosition = pivotInParent + q * (valveClosedPos - pivotInParent);
            }
            else
            {
                Vector3 axis = valveAxis == LocalAxis.X ? Vector3.right
                             : valveAxis == LocalAxis.Y ? Vector3.up
                             : Vector3.forward;

                valveVisual.localRotation = valveClosedRot * Quaternion.AngleAxis(angle, axis);
            }
        }

        if (bolts != null && boltClosedPos != null)
        {
            for (int i = 0; i < bolts.Length; i++)
                if (bolts[i] != null)
                    bolts[i].localPosition = boltClosedPos[i] + boltSlideOffset * ValveProgress;
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (doorLeaf != null)
        {
            Vector3 axis = Vector3.up;
            if (leafAxisMode == LeafAxisMode.LocalX) axis = doorLeaf.right;
            else if (leafAxisMode == LeafAxisMode.LocalY) axis = doorLeaf.up;
            else if (leafAxisMode == LeafAxisMode.LocalZ) axis = doorLeaf.forward;

            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(doorLeaf.position - axis * 1.2f, doorLeaf.position + axis * 1.2f);
            Gizmos.DrawWireSphere(doorLeaf.position, 0.04f);
        }

        if (valvePivot != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(valvePivot.position, 0.03f);
            Gizmos.DrawLine(valvePivot.position, valvePivot.position + valvePivot.forward * 0.3f);
        }
    }
    [ContextMenu("Перевірити збірку (результат у Console)")]
    private void ValidateSetup()
    {
        var keypads = GetComponentsInChildren<ArmoredDoorKeypad>(true);
        var valves = GetComponentsInChildren<ArmoredDoorValve>(true);
        var leaves = GetComponentsInChildren<ArmoredDoorLeafInteractable>(true);

        Debug.Log($"[Перевірка {doorId}] клавіатур: {keypads.Length}, вентилів: {valves.Length}, стулок: {leaves.Length}", this);

        foreach (var k in keypads) ReportPart("Клавіатура", k.gameObject, k.ViewPoint, true);
        foreach (var v in valves) ReportPart("Вентиль", v.gameObject, v.ViewPoint, true);
        foreach (var l in leaves) ReportPart("Стулка", l.gameObject, null, false);

        foreach (var k in keypads)
        {
            foreach (var v in valves)
            {
                if (k.ViewPoint != null && k.ViewPoint == v.ViewPoint)
                    Debug.LogError($"[Перевірка {doorId}] Клавіатура і вентиль використовують ОДИН View Point '{k.ViewPoint.name}'. Це і є причина.", k);

                if (k.gameObject == v.gameObject)
                    Debug.LogError($"[Перевірка {doorId}] Клавіатура і вентиль стоять на ОДНОМУ об'єкті '{k.name}'. Розділи їх: у кожного має бути свій об'єкт і колайдер.", k);
            }
        }
    }

    private void ReportPart(string kind, GameObject go, Transform viewPoint, bool needsViewPoint)
    {
        string layer = LayerMask.LayerToName(go.layer);
        bool hasCollider = go.GetComponent<Collider>() != null;
        int interactables = go.GetComponents<IInteractable>().Length;

        string vp = "не потрібен";
        if (needsViewPoint)
        {
            vp = viewPoint == null
                ? "НЕ ЗАПОВНЕНО"
                : $"'{viewPoint.name}' ({Vector3.Distance(viewPoint.position, go.transform.position):F2} м від об'єкта)";
        }

        Debug.Log($"[Перевірка {doorId}] {kind}: об'єкт '{go.name}', шар {layer}, " +
                  $"колайдер {(hasCollider ? "є" : "НЕМАЄ")}, інтерактивних скриптів на ньому: {interactables}, View Point: {vp}", go);
    }
    // ---- Тестові команди (Play Mode: ПКМ по заголовку компонента) ----

    [ContextMenu("Test: 1. Розблокувати")]
    private void TestUnlock() { if (Application.isPlaying) Unlock(); }

    [ContextMenu("Test: 2. Вентиль на 100%")]
    private void TestValveOpen() { if (Application.isPlaying) SetValveProgress(1f); }

    [ContextMenu("Test: 3. Відчинити/зачинити стулку")]
    private void TestLeaf() { if (Application.isPlaying) TryToggleLeaf(); }

    [ContextMenu("Test: 4. Вентиль на 0%")]
    private void TestValveClose() { if (Application.isPlaying) SetValveProgress(0f); }

    [ContextMenu("Debug: відчинити двері повністю")]
    public void DebugForceOpen()
    {
        if (!Application.isPlaying) return;

        if (openDoor != null && openDoor != this)
        {
            openDoor.leafTarget = 0f;
            openDoor.leafAmount = 0f;
            openDoor.ApplyLeaf();
            openDoor.SetValveProgress(0f);
        }

        Unlock();
        SetValveProgress(1f);
        leafTarget = 1f;
        leafAmount = 1f;
        ApplyLeaf();
    }
}