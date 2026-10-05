//Вмикає панелі при натисканні на монітори
//чіпляється на об'єкт в сцені Hub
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

    [Header("Ефект наближення")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float zoomedFOV = 25f;
    [SerializeField] private float zoomDuration = 0.25f;

    [Header("Скрипти гравця, які треба вимкнути під час перегляду монітора")]
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private PlayerLook playerLook;
    [SerializeField] private PlayerInteractor playerInteractor;
    [SerializeField] private CarrySystem carrySystem;

    private GameObject currentPanel;
    private float defaultFOV;
    private PlayerControls controls;
    private bool isOpen;

    private void Awake()
    {
        Instance = this;
        defaultFOV = playerCamera.fieldOfView;
        controls = new PlayerControls();

        cameraFeedPanel.SetActive(false);
        sectorStatusPanel.SetActive(false);
        signalProcessingPanel.SetActive(false);
        messagesPanel.SetActive(false);
    }

    private void OnEnable()
    {
        // Окрема Action Map "UI" в PlayerControls - Esc закриває монітор.
        controls.UI.Enable();
        controls.UI.Close.performed += OnClosePressed;
    }

    private void OnDisable()
    {
        controls.UI.Close.performed -= OnClosePressed;
        controls.UI.Disable();
    }

    public void OpenMonitor(MonitorType type, string locationId, Transform monitorTransform)
    {
        if (isOpen) return;

        GameObject panel = GetPanel(type);
        if (panel == null) return;

        currentPanel = panel;
        isOpen = true;

        StartCoroutine(ZoomAndOpen(panel, type, locationId));
    }

    private IEnumerator ZoomAndOpen(GameObject panel, MonitorType type, string locationId)
    {
        // Наближення - плавно звужуємо FOV, ніби гравець нахиляється до екрана
        float elapsed = 0f;
        float startFOV = playerCamera.fieldOfView;

        while (elapsed < zoomDuration)
        {
            elapsed += Time.deltaTime;
            playerCamera.fieldOfView = Mathf.Lerp(startFOV, zoomedFOV, elapsed / zoomDuration);
            yield return null;
        }

        SetPlayerControlEnabled(false);
        panel.SetActive(true);

        // Передаємо конкретні дані в панель - наприклад, яку локацію показує камера
        if (type == MonitorType.CameraFeed)
        {
            panel.GetComponent<CameraFeedPanel>()?.ShowLocation(locationId);
        }
    }

    private void OnClosePressed(InputAction.CallbackContext ctx)
    {
        CloseMonitor();
    }

    public void CloseMonitor()
    {
        if (!isOpen || currentPanel == null) return;

        currentPanel.SetActive(false);
        currentPanel = null;
        isOpen = false;

        SetPlayerControlEnabled(true);
        StartCoroutine(ZoomOut());
    }

    private IEnumerator ZoomOut()
    {
        float elapsed = 0f;
        float startFOV = playerCamera.fieldOfView;

        while (elapsed < zoomDuration)
        {
            elapsed += Time.deltaTime;
            playerCamera.fieldOfView = Mathf.Lerp(startFOV, defaultFOV, elapsed / zoomDuration);
            yield return null;
        }

        playerCamera.fieldOfView = defaultFOV;
    }

    private void SetPlayerControlEnabled(bool enabled)
    {
        // Вимикаємо самі компоненти - кожен з них сам відпише свої Input Actions
        playerMovement.enabled = enabled;
        playerLook.enabled = enabled;
        playerInteractor.enabled = enabled;
        carrySystem.enabled = enabled;

        Cursor.lockState = enabled ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !enabled;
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