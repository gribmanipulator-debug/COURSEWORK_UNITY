using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class MonitorUIController : MonoBehaviour
{
    public static MonitorUIController Instance { get; private set; }

    [Header("UI-панелі (по одній на тип монітора)")]
    [SerializeField] private GameObject cameraFeedPanel;
    [SerializeField] private GameObject sectorStatusPanel;
    [SerializeField] private GameObject signalProcessingPanel;
    [SerializeField] private GameObject messagesPanel;

    [Header("Ефект наближення (лише коли гравець стоїть біля монітора)")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float zoomedFOV = 25f;
    [SerializeField] private float zoomDuration = 0.25f;

    // Стілець підписується на цю подію, щоб знати, що панель закрили
    public event Action PanelClosed;
    public bool IsOpen { get; private set; }

    private GameObject currentPanel;
    private float defaultFOV;
    private bool lockedByThis;     // true, якщо гравця заблокували ми (режим "стоїть біля монітора")
    private Coroutine zoomRoutine;
    private PlayerControls controls;

    private void Awake()
    {
        Instance = this;
        defaultFOV = playerCamera != null ? playerCamera.fieldOfView : 60f;
        controls = new PlayerControls();
        HideAllPanels();
    }

    private void OnEnable()
    {
        // UI/Close має дві прив'язки: Escape і Q. Окремий Update з Keyboard.current більше не потрібен
        controls.UI.Enable();
        controls.UI.Close.performed += OnClosePressed;
        MonitorPowerGate.Changed += HandlePowerChanged;
    }

    private void OnDisable()
    {
        controls.UI.Close.performed -= OnClosePressed;
        controls.UI.Disable();
        MonitorPowerGate.Changed -= HandlePowerChanged;
    }

    /// <summary>Режим «гравець стоїть біля монітора»: наближення камери + блокування керування.</summary>
    public bool OpenMonitor(MonitorType type, string locationId, Transform monitorTransform)
    {
        if (MonitorPowerGate.PowerOut) return false;

        if (IsOpen) return false;

        currentPanel = GetPanel(type);
        if (currentPanel == null) return false;

        IsOpen = true;
        lockedByThis = true;
        PlayerControlLock.Instance.Lock(this, true);
        zoomRoutine = StartCoroutine(ZoomAndShow(type, locationId));
        return true;
    }

    /// <summary>Режим «гравець сидить за столом»: лише показати панель (камера вже дивиться на монітор).</summary>
    public bool OpenPanel(MonitorType type, string locationId)
    {
        if (MonitorPowerGate.PowerOut) return false;

        if (IsOpen) return false;

        currentPanel = GetPanel(type);
        if (currentPanel == null) return false;

        IsOpen = true;
        lockedByThis = false;
        ShowCurrentPanel(type, locationId);
        return true;
    }

    private void HandlePowerChanged(bool powerOut)
    {
        if (powerOut && IsOpen) CloseMonitor();
    }
    private IEnumerator ZoomAndShow(MonitorType type, string locationId)
    {
        yield return Zoom(zoomedFOV);
        ShowCurrentPanel(type, locationId);
        zoomRoutine = null;
    }

    private void ShowCurrentPanel(MonitorType type, string locationId)
    {
        currentPanel.SetActive(true);

        // Для камер передаємо, яку локацію показувати
        if (type == MonitorType.CameraFeed)
        {
            currentPanel.GetComponent<CameraFeedPanel>()?.ShowLocation(locationId);
        }
    }

    private void OnClosePressed(InputAction.CallbackContext ctx)
    {
        CloseMonitor();
    }

    public void CloseMonitor()
    {
        if (!IsOpen) return;

        // Швидкий Esc під час наближення: зупиняємо корутину, інакше панель відкрилась би вже після закриття
        if (zoomRoutine != null)
        {
            StopCoroutine(zoomRoutine);
            zoomRoutine = null;
        }

        if (currentPanel != null) currentPanel.SetActive(false);
        currentPanel = null;
        IsOpen = false;

        if (lockedByThis)
        {
            lockedByThis = false;
            PlayerControlLock.Instance.Unlock(this);
            zoomRoutine = StartCoroutine(Zoom(defaultFOV));
        }

        PanelClosed?.Invoke();
    }

    private IEnumerator Zoom(float targetFOV)
    {
        float elapsed = 0f;
        float startFOV = playerCamera.fieldOfView;

        while (elapsed < zoomDuration)
        {
            elapsed += Time.deltaTime;
            playerCamera.fieldOfView = Mathf.Lerp(startFOV, targetFOV, elapsed / zoomDuration);
            yield return null;
        }

        playerCamera.fieldOfView = targetFOV;
    }

    private void HideAllPanels()
    {
        if (cameraFeedPanel != null) cameraFeedPanel.SetActive(false);
        if (sectorStatusPanel != null) sectorStatusPanel.SetActive(false);
        if (signalProcessingPanel != null) signalProcessingPanel.SetActive(false);
        if (messagesPanel != null) messagesPanel.SetActive(false);
    }

    private GameObject GetPanel(MonitorType type)
    {
        return type switch
        {
            MonitorType.CameraFeed => cameraFeedPanel,
            MonitorType.SectorStatus => sectorStatusPanel,
            MonitorType.SignalProcessing => signalProcessingPanel,
            MonitorType.Messages => messagesPanel,
            _ => null
        };
    }
}
