using System;
using UnityEngine;
using UnityEngine.Serialization;

public class ArmoredDoorController : MonoBehaviour
{
    // Лише одні двері можуть бути не зачинені одночасно
    private static ArmoredDoorController openDoor;

    public static event Action<string> OnMessage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => openDoor = null;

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
    [SerializeField] private Transform valveVisual;
    [Tooltip("Локальна вісь вентиля, що дивиться НАЗОВНІ з його лицьової сторони")]
    [SerializeField] private LocalAxis valveAxis = LocalAxis.Z;
    [FormerlySerializedAs("valveTotalTurns")]
    [Tooltip("Скільки обертів до повного відкриття засувів. Від'ємне значення міняє напрямок")]
    [SerializeField] private float valveTurns = 3f;
    [Tooltip("Частка повного ходу за секунду: 0.2 = 5 секунд від краю до краю")]
    [SerializeField] private float valveSpeed = 0.2f;

    [Header("Засуви (необов'язково)")]
    [SerializeField] private Transform[] bolts;
    [SerializeField] private Vector3 boltSlideOffset = new Vector3(0f, 0.1f, 0f);

    public string DoorId => doorId;
    public bool IsUnlocked { get; private set; }
    public float ValveProgress { get; private set; }
    public float ValveSpeed => valveSpeed;
    public bool BoltsRetracted => ValveProgress >= 0.999f;
    public bool LeafOpenOrMoving => leafAmount > 0.01f || leafTarget > 0.5f;

    private Vector3 leafClosedPos;
    private Quaternion leafClosedRot;
    private Quaternion valveClosedRot;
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
        }

        if (valveVisual != null) valveClosedRot = valveVisual.localRotation;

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
            Say("ЗАСУВИ ЗАКРИТІ. ВІДКРУТІТЬ ВЕНТИЛЬ");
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
            Vector3 axis = valveAxis == LocalAxis.X ? Vector3.right
                         : valveAxis == LocalAxis.Y ? Vector3.up
                         : Vector3.forward;

            valveVisual.localRotation = valveClosedRot *
                Quaternion.AngleAxis(ValveProgress * valveTurns * 360f, axis);
        }

        if (bolts != null && boltClosedPos != null)
        {
            for (int i = 0; i < bolts.Length; i++)
                if (bolts[i] != null)
                    bolts[i].localPosition = boltClosedPos[i] + boltSlideOffset * ValveProgress;
        }
    }
}