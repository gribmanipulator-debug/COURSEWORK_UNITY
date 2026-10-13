using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Керує посадкою на стілець, перемиканням погляду між моніторами
/// та відкриттям повноекранного інтерфейсу головного комп'ютера.
/// </summary>
public class WorkstationChair : MonoBehaviour, IInteractable
{
    public static WorkstationChair Instance { get; private set; }

    public enum ChairState
    {
        Standing,     // Гравець ходить по кімнаті
        SittingDesk,  // Гравець сидить за столом і оглядає монітори
        InTerminal    // Гравець відкрив повноекранний інтерфейс головного монітора
    }

    [Header("Точки позиціонування")]
    [Tooltip("Точка, де розташовується голова гравця, коли він сидить")]
    [SerializeField] private Transform sitPosition;

    [Tooltip("Головний монітор (для сумісності, якщо список моніторів порожній)")]
    [SerializeField] private Transform monitorLookTarget;

    [Header("Список моніторів (для крутіння погляду)")]
    [Tooltip("Список точок/моніторів (наприклад: 0 - Лівий, 1 - Головний, 2 - Правий)")]
    [SerializeField] private Transform[] monitorTargets;

    [Tooltip("Індекс головного монітора в масиві monitorTargets (куди можна увійти в інтерфейс)")]
    [SerializeField] private int mainMonitorIndex = 0;

    [Header("Налаштування переходу камери")]
    [SerializeField] private float transitionDuration = 0.6f;
    [SerializeField] private float monitorSwitchSpeed = 0.35f;
    [SerializeField] private AnimationCurve transitionCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Підказки та Інтерфейс")]
    [Tooltip("Підказка 'Натисніть E щоб увійти в інтерфейс' (видима тільки коли дивимось на головний монітор)")]
    [SerializeField] private GameObject enterPromptUI;

    [Tooltip("Підказка керування на стільці '[A / D] Монітори   [Q] Встати'")]
    [SerializeField] private GameObject seatControlsHintUI;

    [Tooltip("Canvas інтерфейсу головного монітора (на весь екран)")]
    [SerializeField] private GameObject terminalCanvas;

    private Transform playerTransform;
    private Transform cameraHolder;
    private PlayerMovement playerMovement;
    private PlayerLook playerLook;
    private PlayerInteractor playerInteractor;
    private CarrySystem carrySystem;

    private Vector3 originalCameraLocalPos;
    private Quaternion originalCameraLocalRot;

    private ChairState currentState = ChairState.Standing;
    private bool isTransitioning = false;
    private int currentMonitorIndex = 0;
    private Coroutine monitorRotateCoroutine;

    private void Awake()
    {
        Instance = this;

        // Валідація масиву моніторів
        if ((monitorTargets == null || monitorTargets.Length == 0) && monitorLookTarget != null)
        {
            monitorTargets = new Transform[] { monitorLookTarget };
            mainMonitorIndex = 0;
        }

        if (monitorTargets != null && monitorTargets.Length > 0)
        {
            mainMonitorIndex = Mathf.Clamp(mainMonitorIndex, 0, monitorTargets.Length - 1);
        }

        // Початково ховаємо підказки та термінал
        if (enterPromptUI != null) enterPromptUI.SetActive(false);
        if (seatControlsHintUI != null) seatControlsHintUI.SetActive(false);
        if (terminalCanvas != null) terminalCanvas.SetActive(false);
    }

    private void OnEnable()
    {
        if (Instance == null)
            Instance = this;
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (isTransitioning || currentState != ChairState.Standing) return;

        // Отримуємо компоненти гравця
        playerTransform = interactor.transform.root;
        cameraHolder = interactor.GetComponent<Camera>() != null
            ? interactor.transform
            : interactor.GetComponentInParent<PlayerLook>().transform;

        playerMovement = playerTransform.GetComponent<PlayerMovement>();
        playerLook = playerTransform.GetComponentInChildren<PlayerLook>();
        playerInteractor = interactor;
        carrySystem = playerTransform.GetComponent<CarrySystem>();

        StartCoroutine(SitDownRoutine());
    }

    public CursorIconType GetCursorIconType() => CursorIconType.Monitor;

    private void Update()
    {
        if (isTransitioning) return;

        if (currentState == ChairState.SittingDesk)
        {
            HandleDeskInput();
        }
        else if (currentState == ChairState.InTerminal)
        {
            HandleTerminalInput();
        }
    }

    /// <summary>
    /// Обробка дій під час сидіння за столом
    /// </summary>
    private void HandleDeskInput()
    {
        if (Keyboard.current == null) return;

        // 1. Поворот ліворуч (A або стрілка вліво)
        if (Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame)
        {
            SwitchToPreviousMonitor();
        }
        // 2. Поворот праворуч (D або стрілка вправо)
        else if (Keyboard.current.dKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame)
        {
            SwitchToNextMonitor();
        }

        // 3. Вхід в інтерфейс головного монітора (E, Enter, Space або клік миші)
        if (IsLookingAtMainMonitor())
        {
            bool clickPressed = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            if (Keyboard.current.eKey.wasPressedThisFrame ||
                Keyboard.current.enterKey.wasPressedThisFrame ||
                Keyboard.current.spaceKey.wasPressedThisFrame ||
                clickPressed)
            {
                EnterMainTerminal();
                return;
            }
        }

        // 4. Підйом зі стільця (Escape)
        if (Keyboard.current.qKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            StartCoroutine(StandUpRoutine());
        }
    }

    /// <summary>
    /// Обробка дій у повноекранному інтерфейсі
    /// </summary>
    private void HandleTerminalInput()
    {
        if (Keyboard.current == null) return;

        // Escape повертає назад до огляду столу
        if (Keyboard.current.qKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            ExitMainTerminal();
        }
    }

    private void SwitchToPreviousMonitor()
    {
        if (monitorTargets == null || monitorTargets.Length <= 1) return;

        currentMonitorIndex--;
        if (currentMonitorIndex < 0)
            currentMonitorIndex = monitorTargets.Length - 1;

        RotateCameraToCurrentMonitor();
    }

    private void SwitchToNextMonitor()
    {
        if (monitorTargets == null || monitorTargets.Length <= 1) return;

        currentMonitorIndex++;
        if (currentMonitorIndex >= monitorTargets.Length)
            currentMonitorIndex = 0;

        RotateCameraToCurrentMonitor();
    }

    private void RotateCameraToCurrentMonitor()
    {
        Transform target = GetCurrentMonitorTarget();
        if (target == null) return;

        if (monitorRotateCoroutine != null)
            StopCoroutine(monitorRotateCoroutine);

        monitorRotateCoroutine = StartCoroutine(SmoothRotateRoutine(target));
        UpdatePromptsVisibility();
    }

    private IEnumerator SmoothRotateRoutine(Transform target)
    {
        Quaternion startRot = cameraHolder.rotation;
        Vector3 direction = target.position - cameraHolder.position;
        Quaternion targetRot = Quaternion.LookRotation(direction);

        float elapsed = 0f;
        while (elapsed < monitorSwitchSpeed)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / monitorSwitchSpeed;
            cameraHolder.rotation = Quaternion.Slerp(startRot, targetRot, t);
            yield return null;
        }

        cameraHolder.rotation = targetRot;
    }

    private bool IsLookingAtMainMonitor()
    {
        return currentMonitorIndex == mainMonitorIndex;
    }

    private void UpdatePromptsVisibility()
    {
        bool isAtMain = IsLookingAtMainMonitor();

        if (enterPromptUI != null)
            enterPromptUI.SetActive(isAtMain);

        if (seatControlsHintUI != null)
            seatControlsHintUI.SetActive(true);
    }

    /// <summary>
    /// Вхід у повноекранний інтерфейс головного монітора (можна викликати й з кнопки UI)
    /// </summary>
    public void EnterMainTerminal()
    {
        if (currentState != ChairState.SittingDesk) return;

        currentState = ChairState.InTerminal;

        // Ховаємо підказки столу
        if (enterPromptUI != null) enterPromptUI.SetActive(false);
        if (seatControlsHintUI != null) seatControlsHintUI.SetActive(false);

        // Вмикаємо екранний інтерфейс
        if (terminalCanvas != null)
            terminalCanvas.SetActive(true);

        // Розблоковуємо мишу для роботи в системі
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    /// <summary>
    /// Вихід з повноекранного інтерфейсу назад до огляду стільця
    /// </summary>
    public void ExitMainTerminal()
    {
        if (currentState != ChairState.InTerminal) return;

        if (terminalCanvas != null)
            terminalCanvas.SetActive(false);

        currentState = ChairState.SittingDesk;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        UpdatePromptsVisibility();
    }

    private IEnumerator SitDownRoutine()
    {
        isTransitioning = true;
        SetPlayerControlsActive(false);

        originalCameraLocalPos = cameraHolder.localPosition;
        originalCameraLocalRot = cameraHolder.localRotation;

        Vector3 startPos = cameraHolder.position;
        Quaternion startRot = cameraHolder.rotation;

        Vector3 targetPos = sitPosition.position;

        // ЗАВЖДИ скидаємо фокус на ГОЛОВНИЙ монітор при кожній посадці
        if (monitorTargets != null && monitorTargets.Length > 0)
        {
            mainMonitorIndex = Mathf.Clamp(mainMonitorIndex, 0, monitorTargets.Length - 1);
        }
        currentMonitorIndex = mainMonitorIndex;

        Transform targetMonitor = GetCurrentMonitorTarget();
        Quaternion targetRot = targetMonitor != null
            ? Quaternion.LookRotation(targetMonitor.position - targetPos)
            : startRot;

        float elapsed = 0f;
        while (elapsed < transitionDuration)
        {
            elapsed += Time.deltaTime;
            float t = transitionCurve.Evaluate(elapsed / transitionDuration);

            cameraHolder.position = Vector3.Lerp(startPos, targetPos, t);
            cameraHolder.rotation = Quaternion.Slerp(startRot, targetRot, t);
            yield return null;
        }

        cameraHolder.position = targetPos;
        cameraHolder.rotation = targetRot;

        currentState = ChairState.SittingDesk;
        isTransitioning = false;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // Одразу активуємо підказку для головного монітора
        UpdatePromptsVisibility();
    }

    private IEnumerator StandUpRoutine()
    {
        isTransitioning = true;

        if (enterPromptUI != null) enterPromptUI.SetActive(false);
        if (seatControlsHintUI != null) seatControlsHintUI.SetActive(false);
        if (terminalCanvas != null) terminalCanvas.SetActive(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        Vector3 startPos = cameraHolder.position;
        Quaternion startRot = cameraHolder.rotation;

        Transform parentTransform = cameraHolder.parent != null ? cameraHolder.parent : playerTransform;
        Vector3 targetPos = parentTransform.TransformPoint(originalCameraLocalPos);
        Quaternion targetRot = parentTransform.rotation * originalCameraLocalRot;

        float elapsed = 0f;
        while (elapsed < transitionDuration)
        {
            elapsed += Time.deltaTime;
            float t = transitionCurve.Evaluate(elapsed / transitionDuration);

            cameraHolder.position = Vector3.Lerp(startPos, targetPos, t);
            cameraHolder.rotation = Quaternion.Slerp(startRot, targetRot, t);
            yield return null;
        }

        cameraHolder.localPosition = originalCameraLocalPos;
        cameraHolder.localRotation = originalCameraLocalRot;

        SetPlayerControlsActive(true);

        currentState = ChairState.Standing;
        isTransitioning = false;
    }

    private Transform GetCurrentMonitorTarget()
    {
        if (monitorTargets != null && monitorTargets.Length > 0)
        {
            int index = Mathf.Clamp(currentMonitorIndex, 0, monitorTargets.Length - 1);
            if (monitorTargets[index] != null)
                return monitorTargets[index];
        }
        return monitorLookTarget;
    }

    private void SetPlayerControlsActive(bool active)
    {
        if (playerMovement != null) playerMovement.enabled = active;
        if (playerLook != null) playerLook.enabled = active;
        if (playerInteractor != null) playerInteractor.enabled = active;
        if (carrySystem != null) carrySystem.enabled = active;
    }
}
