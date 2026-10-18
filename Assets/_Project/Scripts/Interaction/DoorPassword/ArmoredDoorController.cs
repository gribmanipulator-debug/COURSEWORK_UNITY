using System;
using UnityEngine;

public class ArmoredDoorController : MonoBehaviour
{
    // Лише одні двері можуть бути не зачинені одночасно
    private static ArmoredDoorController openDoor;

    public static event Action<string> OnMessage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => openDoor = null;

    [SerializeField] private string doorId = "Windmills";
    [SerializeField] private PortalPreloader preloader;

    [Header("Стулка (pivot на петлі!)")]
    [SerializeField] private Transform doorLeaf;
    [SerializeField] private Vector3 openPositionOffset = Vector3.zero;
    [SerializeField] private Vector3 openEulerOffset = new Vector3(0f, 100f, 0f);
    [Tooltip("Яка частина ходу вентиля йде на засуви, поки стулка ще стоїть")]
    [Range(0f, 0.9f)][SerializeField] private float boltPhase = 0.35f;

    [Header("Вентиль")]
    [SerializeField] private Transform valveVisual;
    [SerializeField] private Vector3 valveAxis = Vector3.forward;
    [Tooltip("Якщо вентиль крутиться не в той бік, зроби від'ємним")]
    [SerializeField] private float valveTotalTurns = 3f;
    [Tooltip("Частка повного ходу за секунду")]
    [SerializeField] private float valveSpeed = 0.12f;

    public string DoorId => doorId;
    public bool IsUnlocked { get; private set; }
    public float ValveProgress { get; private set; }
    public float ValveSpeed => valveSpeed;

    private Vector3 leafClosedPos;
    private Quaternion leafClosedRot;
    private Quaternion valveClosedRot;

    private void Awake()
    {
        if (doorLeaf != null)
        {
            leafClosedPos = doorLeaf.localPosition;
            leafClosedRot = doorLeaf.localRotation;
        }
        if (valveVisual != null) valveClosedRot = valveVisual.localRotation;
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
        Debug.Log($"[ArmoredDoor {doorId}] {message}");
        OnMessage?.Invoke(message);
    }

    public void Unlock()
    {
        IsUnlocked = true;
        if (preloader != null) preloader.SetLoadAllowed(true);
    }

    public void SetValveProgress(float value)
    {
        float old = ValveProgress;
        ValveProgress = Mathf.Clamp01(value);

        if (old <= 0f && ValveProgress > 0f)
        {
            openDoor = this;
            if (preloader != null) preloader.SetLoadAllowed(true);
        }
        else if (old > 0f && ValveProgress <= 0f)
        {
            if (openDoor == this) openDoor = null;
            if (preloader != null) preloader.SetLoadAllowed(false);
        }

        ApplyVisuals();
    }

    private void ApplyVisuals()
    {
        float doorK = Mathf.Clamp01((ValveProgress - boltPhase) / Mathf.Max(1f - boltPhase, 0.01f));
        doorK = Mathf.SmoothStep(0f, 1f, doorK);

        if (doorLeaf != null)
        {
            doorLeaf.localPosition = leafClosedPos + openPositionOffset * doorK;
            doorLeaf.localRotation = leafClosedRot * Quaternion.Euler(openEulerOffset * doorK);
        }

        if (valveVisual != null)
        {
            valveVisual.localRotation = valveClosedRot *
                Quaternion.AngleAxis(ValveProgress * valveTotalTurns * 360f, valveAxis);
        }
    }
}