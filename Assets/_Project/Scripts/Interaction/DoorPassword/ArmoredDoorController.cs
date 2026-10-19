using System;
using UnityEngine;
using UnityEngine.Serialization;

public class ArmoredDoorController : MonoBehaviour
{
    // Лише одні двері можуть бути не зачинені одночасно
    private static ArmoredDoorController openDoor;

    public static event Action<string> OnMessage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        openDoor = null;
        OnMessage = null;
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

    [Header("Засуви (необов'язково)")]
    [SerializeField] private Transform[] bolts;
    [SerializeField] private Vector3 boltSlideOffset = new Vector3(0f, 0.1f, 0f);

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
        IsUnlocked = true;
        if (preloader != null) preloader.SetLoadAllowed(true);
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
        doorLeaf.localPosition = leafClosedPos + leafOpenPosition * k;
        doorLeaf.localRotation = leafClosedRot * Quaternion.Euler(leafOpenEuler * k);
    }

    private void ApplyValve()
    {
        if (valveVisual != null)
        {
            float angle = ValveProgress * valveTurns * 360f;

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
        if (valvePivot == null) return;

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(valvePivot.position, 0.03f);
        Gizmos.DrawLine(valvePivot.position, valvePivot.position + valvePivot.forward * 0.3f);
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
}