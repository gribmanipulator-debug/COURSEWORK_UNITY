using System;
using UnityEngine;

// Лежить у сцені Дрімкору біля порталу назад на нафтобазу.
// Коли AngelGate «озброїть» замок, портал закривається в момент приходу гравця
// і відкривається знову, щойно в ShiftLog з'являється потрібний ключ (гравець знайшов ангела-око).
public class PortalLock : MonoBehaviour
{
    // Текстові повідомлення: їх показує HintMessageUI
    public static event Action<string> OnMessage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => OnMessage = null;

    [Header("Що закриваємо")]
    [Tooltip("PortalTeleporter порталу назад (DreamcoreDoorToHub). Його вимикання зупиняє телепортацію")]
    [SerializeField] private PortalTeleporter teleporter;
    [Tooltip("MeshRenderer квада порталу: ховається, поки портал закритий")]
    [SerializeField] private Renderer portalRenderer;
    [Tooltip("Об'єкт, який з'являється на місці порталу (стіна, двері). Вимкнений за замовчуванням")]
    [SerializeField] private GameObject closedVisual;

    [Header("Коли закривати")]
    [Tooltip("Location Id зони StressRecoveryZone цього виміру. Замок закривається, коли гравець прибув у неї")]
    [SerializeField] private string locationId = "Dreamcore";

    [Header("Звук (необов'язково)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip closeClip;
    [SerializeField] private AudioClip openClip;

    public bool IsClosed { get; private set; }

    private bool armed;
    private string requiredKey;
    private string closedMessage;
    private string openedMessage;

    private void Awake() => ApplyState(false);

    private void OnEnable() => StressRecoveryZone.OnAnyPlayerEntered += HandleEntered;
    private void OnDisable() => StressRecoveryZone.OnAnyPlayerEntered -= HandleEntered;

    private void Update()
    {
        if (!IsClosed || ShiftLog.Instance == null) return;
        if (ShiftLog.Instance.Has(requiredKey)) Open(true);
    }

    // Викликає AngelGate з префаба лабіринту. Замок закриється, коли гравець прибуде у вимір
    public void Arm(string key, string closedMsg, string openedMsg)
    {
        requiredKey = key;
        closedMessage = closedMsg;
        openedMessage = openedMsg;
        armed = true;
    }

    public void Disarm()
    {
        armed = false;
        if (IsClosed) Open(false);
    }

    private void HandleEntered(string location)
    {
        if (!armed || IsClosed) return;
        if (!string.Equals(location, locationId, StringComparison.OrdinalIgnoreCase)) return;
        if (ShiftLog.Instance != null && ShiftLog.Instance.Has(requiredKey)) return; // ангела вже знайдено

        IsClosed = true;
        ApplyState(true);
        if (audioSource != null && closeClip != null) audioSource.PlayOneShot(closeClip);
        if (!string.IsNullOrEmpty(closedMessage)) OnMessage?.Invoke(closedMessage);
    }

    private void Open(bool announce)
    {
        IsClosed = false;
        ApplyState(false);

        if (!announce) return;
        if (audioSource != null && openClip != null) audioSource.PlayOneShot(openClip);
        if (!string.IsNullOrEmpty(openedMessage)) OnMessage?.Invoke(openedMessage);
    }

    private void ApplyState(bool closed)
    {
        if (teleporter != null) teleporter.enabled = !closed;
        if (portalRenderer != null) portalRenderer.enabled = !closed;
        if (closedVisual != null) closedVisual.SetActive(closed);
    }
}