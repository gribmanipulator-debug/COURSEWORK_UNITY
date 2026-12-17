using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Посадка за стіл, перемикання погляду між моніторами (A/D) і вхід в інтерфейс монітора (E).
/// Керування гравцем блокується через PlayerControlLock, введення йде через Action Map "Workstation".
/// </summary>
public class WorkstationChair : MonoBehaviour, IInteractable
{
    public static WorkstationChair Instance { get; private set; }

    public enum ChairState
    {
        Standing,     // Гравець ходить по кімнаті
        SittingDesk,  // Гравець сидить за столом і оглядає монітори
        InTerminal    // Гравець у інтерфейсі монітора
    }

    [Header("Точки позиціонування")]
    [Tooltip("Точка, де розташовується голова гравця, коли він сидить")]
    [SerializeField] private Transform sitPosition;

    [Tooltip("Головний монітор (для сумісності, якщо список моніторів порожній)")]
    [SerializeField] private Transform monitorLookTarget;

    [Header("Список моніторів (для крутіння погляду)")]
    [Tooltip("Точки/монітори по черзі зліва направо. На моніторі (або його батьку) може бути MonitorInteractable")]
    [SerializeField] private Transform[] monitorTargets;

    [Tooltip("Індекс монітора, на який дивимось одразу після посадки")]
    [SerializeField] private int mainMonitorIndex = 0;

    [Header("Налаштування переходу камери")]
    [SerializeField] private float transitionDuration = 0.6f;
    [SerializeField] private float monitorSwitchSpeed = 0.35f;
    [SerializeField] private AnimationCurve transitionCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Зум та наближення до головного монітора")]
    [Tooltip("Тривалість анімації наближення камери до монітора")]
    [SerializeField] private float terminalZoomDuration = 0.38f;

    [Tooltip("Кут огляду (FOV) камери під час роботи за терміналом")]
    [SerializeField] private float terminalZoomFOV = 32f;

    [Tooltip("Частка наближення камери вперед до монітора (0.25 = на 25% ближче до екрана)")]
    [Range(0f, 0.5f)]
    [SerializeField] private float terminalForwardStep = 0.25f;

    [Tooltip("Крива згладжування наближення")]
    [SerializeField] private AnimationCurve terminalZoomCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Підказки та Інтерфейс")]
    [Tooltip("Підказка 'Натисніть E щоб увійти' (видима, коли дивимось на монітор, у який можна зайти)")]
    [SerializeField] private GameObject enterPromptUI;

    [Tooltip("Підказка керування на стільці '[A / D] Монітори   [Q] Встати'")]
    [SerializeField] private GameObject seatControlsHintUI;

    [Tooltip("Запасний Canvas для головного монітора (якщо на ньому немає MonitorInteractable)")]
    [SerializeField] private GameObject terminalCanvas;

    [Header("Додатково (необов'язково)")]
    [Tooltip("CameraHolder. Якщо порожньо - береться батько Main Camera")]
    [SerializeField] private Transform cameraHolder;

    [Tooltip("Приціл: ховається, поки гравець сидить")]
    [SerializeField] private GameObject crosshair;

    [Header("Зона доступу до стільця")]
    [Tooltip("Максимальна дистанція від гравця до стільця для дозволу взаємодії")]
    [SerializeField] private float maxChairApproachDistance = 2.2f;

    [Header("Підсвічування робочого місця (Стілець + Монітори)")]
    [Tooltip("Монітори, які підсвічуються разом зі стільцем. Якщо порожньо, заповнюється автоматично з monitorTargets")]
    [SerializeField] private List<GameObject> workstationMonitors = new List<GameObject>();

    private ItemOutline chairOutline;
    private List<ItemOutline> monitorOutlines = new List<ItemOutline>();

    private PlayerControls controls;

    private Vector3 originalCameraLocalPos;
    private Quaternion originalCameraLocalRot;

    private ChairState currentState = ChairState.Standing;
    private bool isTransitioning;
    private bool isRotating;
    private bool panelOpen;          // відкрита панель MonitorUIController
    private int currentMonitorIndex;
    private int ignoreLeaveUntilFrame = -1; // той самий Q/Esc, що закрив панель, не повинен одразу підняти зі стільця
    private Coroutine monitorRotateCoroutine;

    private Camera playerCamera;
    private float defaultFOV = 60f;
    private Vector3 sittingDeskPos;
    private Quaternion sittingDeskRot;
    private Coroutine terminalZoomCoroutine;

    public ChairState State => currentState;

    private void Awake()
    {
        Instance = this;
        controls = new PlayerControls();

        // Якщо масив порожній, але є одиночний монітор - використовуємо його
        if ((monitorTargets == null || monitorTargets.Length == 0) && monitorLookTarget != null)
        {
            monitorTargets = new Transform[] { monitorLookTarget };
            mainMonitorIndex = 0;
        }

        if (monitorTargets != null && monitorTargets.Length > 0)
        {
            mainMonitorIndex = Mathf.Clamp(mainMonitorIndex, 0, monitorTargets.Length - 1);
        }

        if (sitPosition == null)
            Debug.LogWarning("WorkstationChair: не заповнене поле Sit Position", this);

        if (enterPromptUI != null) enterPromptUI.SetActive(false);
        if (seatControlsHintUI != null) seatControlsHintUI.SetActive(false);
        if (terminalCanvas != null) terminalCanvas.SetActive(false);
        SetWorkstationHighlight(false);

        InitWorkstationOutlines();
    }

    private void InitWorkstationOutlines()
    {
        // Завантажуємо матеріал контуру
        Material outlineMat = null;
        #if UNITY_EDITOR
        outlineMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_ItemOutline.mat");
        #endif

        // 1. Отримуємо або додаємо ItemOutline на стільці
        chairOutline = GetComponent<ItemOutline>();
        if (chairOutline == null)
        {
            chairOutline = gameObject.AddComponent<ItemOutline>();
        }
        if (outlineMat != null) chairOutline.SetOutlineMaterial(outlineMat);

        // 2. Якщо список моніторів порожній, знаходимо їх із monitorTargets
        if (workstationMonitors.Count == 0)
        {
            if (monitorLookTarget != null)
            {
                GameObject mainMon = monitorLookTarget.parent != null ? monitorLookTarget.parent.gameObject : monitorLookTarget.gameObject;
                if (!workstationMonitors.Contains(mainMon)) workstationMonitors.Add(mainMon);
            }

            if (monitorTargets != null)
            {
                foreach (var t in monitorTargets)
                {
                    if (t == null) continue;
                    GameObject monObj = t.parent != null ? t.parent.gameObject : t.gameObject;
                    if (!workstationMonitors.Contains(monObj))
                    {
                        workstationMonitors.Add(monObj);
                    }
                }
            }
        }

        // 3. Налаштовуємо кожен монітор (колайдер, Interactable, ItemOutline) та зв'язуємо зі стільцем
        monitorOutlines.Clear();
        foreach (var mon in workstationMonitors)
        {
            if (mon == null) continue;

            mon.layer = 7; // Interactable

            if (!mon.TryGetComponent(out Collider _))
            {
                mon.AddComponent<BoxCollider>();
            }

            if (!mon.TryGetComponent(out MonitorInteractable _))
            {
                mon.AddComponent<MonitorInteractable>();
            }

            ItemOutline monOutline = mon.GetComponent<ItemOutline>();
            if (monOutline == null)
            {
                monOutline = mon.AddComponent<ItemOutline>();
            }
            if (outlineMat != null) monOutline.SetOutlineMaterial(outlineMat);

            // Взаємне зв'язування
            chairOutline.AddLinkedOutline(monOutline);
            monOutline.AddLinkedOutline(chairOutline);
            monitorOutlines.Add(monOutline);
        }

        // 4. Зв'язуємо всі монітори між собою
        foreach (var m1 in monitorOutlines)
        {
            foreach (var m2 in monitorOutlines)
            {
                if (m1 != m2) m1.AddLinkedOutline(m2);
            }
        }
    }

    public void SetWorkstationHighlight(bool active)
    {
        if (currentState != ChairState.Standing && active) return;
        if (chairOutline != null)
        {
            chairOutline.ShowOutline(active);
        }
    }

    private void OnEnable()
    {
        MonitorPowerGate.Changed += HandlePowerChanged;
        Instance = this;
        if (controls == null) controls = new PlayerControls();

        // Карту Workstation вмикаємо лише коли гравець сидить (див. SitDownRoutine)
        controls.Workstation.LookLeft.performed += OnLookLeft;
        controls.Workstation.LookRight.performed += OnLookRight;
        controls.Workstation.Confirm.performed += OnConfirm;
        controls.Workstation.Leave.performed += OnLeave; // Тільки клавіша Q
    }

    private void Start()
    {
        if (playerCamera == null && Camera.main != null)
        {
            playerCamera = Camera.main;
            defaultFOV = playerCamera.fieldOfView;
        }

        // У Start, а не в OnEnable: до цього моменту всі Awake вже відпрацювали, Instance контролера існує
        if (MonitorUIController.Instance != null)
            MonitorUIController.Instance.PanelClosed += OnPanelClosed;
    }

    private void OnDisable()
    {
        MonitorPowerGate.Changed -= HandlePowerChanged;
        if (controls != null)
        {
            controls.Workstation.LookLeft.performed -= OnLookLeft;
            controls.Workstation.LookRight.performed -= OnLookRight;
            controls.Workstation.Confirm.performed -= OnConfirm;
            controls.Workstation.Leave.performed -= OnLeave;
            controls.Workstation.Disable();
        }
    }

    private void OnDestroy()
    {
        if (MonitorUIController.Instance != null)
            MonitorUIController.Instance.PanelClosed -= OnPanelClosed;
    }

    // ---------- Взаємодія (E на стільці) ----------

    /// <summary>
    /// Перевіряє, чи гравець підійшов до робочого місця зі сторони стільця, а не через стіл/ззаду моніторів
    /// </summary>
    public bool CanInteract(Vector3 playerWorldPos)
    {
        if (currentState != ChairState.Standing || isTransitioning)
            return false;

        Vector3 seatPos = sitPosition != null ? sitPosition.position : transform.position;
        
        // Перевірка 1: Гравець повинен бути близько до стільця (не більше 2.2 м)
        Vector2 pFlat = new Vector2(playerWorldPos.x, playerWorldPos.z);
        Vector2 sFlat = new Vector2(seatPos.x, seatPos.z);
        float distToSeat = Vector2.Distance(pFlat, sFlat);

        if (distToSeat > maxChairApproachDistance)
            return false;

        // Перевірка 2: Гравець повинен стояти зі сторони оператора (перед моніторами), а не позаду них
        if (monitorLookTarget != null)
        {
            Vector2 mFlat = new Vector2(monitorLookTarget.position.x, monitorLookTarget.position.z);
            Vector2 toSeat = (sFlat - mFlat).normalized;
            Vector2 toPlayer = (pFlat - mFlat).normalized;

            // Якщо Dot < 0.2f - гравець стоїть позаду або занадто збоку моніторів (через стіл)
            if (Vector2.Dot(toSeat, toPlayer) < 0.15f)
                return false;
        }

        return true;
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (MonitorPowerGate.PowerOut) return;
        if (isTransitioning || currentState != ChairState.Standing) return;
        if (!CanInteract(interactor.transform.root.position)) return;

        if (sitPosition == null || PlayerControlLock.Instance == null)
        {
            Debug.LogError("WorkstationChair: потрібні Sit Position і PlayerControlLock у сцені", this);
            return;
        }

        if (cameraHolder == null)
        {
            // Main Camera лежить усередині CameraHolder (Крок 1 основного гайду)
            Transform camTransform = Camera.main.transform;
            cameraHolder = camTransform.parent != null ? camTransform.parent : camTransform;
        }

        StartCoroutine(SitDownRoutine());
    }

    public CursorIconType GetCursorIconType() => CursorIconType.Monitor;

    // ---------- Введення ----------

    private void OnLookLeft(InputAction.CallbackContext ctx)
    {
        if (CanSwitchMonitor()) SwitchMonitor(-1);
    }

    private void OnLookRight(InputAction.CallbackContext ctx)
    {
        if (CanSwitchMonitor()) SwitchMonitor(+1);
    }

    private void OnConfirm(InputAction.CallbackContext ctx)
    {
        // Поки камера ще їде до монітора, вхід заблоковано
        if (currentState != ChairState.SittingDesk || isTransitioning || isRotating) return;
        EnterCurrentMonitor();
    }

    private void OnLeave(InputAction.CallbackContext ctx)
    {
        if (isTransitioning || Time.frameCount <= ignoreLeaveUntilFrame) return;

        if (currentState == ChairState.SittingDesk)
        {
            StartCoroutine(StandUpRoutine());
        }
        else if (currentState == ChairState.InTerminal && !panelOpen)
        {
            ExitMainTerminal(); // запасний Canvas; панель MonitorUIController закриває її власна дія Close
        }
    }

    private bool CanSwitchMonitor()
    {
        return currentState == ChairState.SittingDesk && !isTransitioning;
    }

    // ---------- Монітори ----------

    private void SwitchMonitor(int direction)
    {
        if (monitorTargets == null || monitorTargets.Length <= 1) return;

        currentMonitorIndex = (currentMonitorIndex + direction + monitorTargets.Length) % monitorTargets.Length;

        Transform target = GetCurrentMonitorTarget();
        if (target == null) return;

        if (monitorRotateCoroutine != null) StopCoroutine(monitorRotateCoroutine);
        monitorRotateCoroutine = StartCoroutine(SmoothRotateRoutine(target));
        UpdatePromptsVisibility();
    }

    private IEnumerator SmoothRotateRoutine(Transform target)
    {
        isRotating = true;

        Quaternion startRot = cameraHolder.rotation;
        Quaternion targetRot = Quaternion.LookRotation(target.position - cameraHolder.position);

        float elapsed = 0f;
        while (elapsed < monitorSwitchSpeed)
        {
            elapsed += Time.deltaTime;
            cameraHolder.rotation = Quaternion.Slerp(startRot, targetRot, elapsed / monitorSwitchSpeed);
            yield return null;
        }

        cameraHolder.rotation = targetRot;
        isRotating = false;
    }

    private Transform GetCurrentMonitorTarget()
    {
        if (monitorTargets != null && monitorTargets.Length > 0)
        {
            int index = Mathf.Clamp(currentMonitorIndex, 0, monitorTargets.Length - 1);
            if (monitorTargets[index] != null) return monitorTargets[index];
        }
        return monitorLookTarget;
    }

    private bool IsLookingAtMainMonitor() => currentMonitorIndex == mainMonitorIndex;

    private MonitorInteractable GetCurrentMonitorData()
    {
        Transform target = GetCurrentMonitorTarget();
        return target != null ? target.GetComponentInParent<MonitorInteractable>() : null;
    }

    private bool CanEnterCurrentMonitor()
    {
        if (MonitorPowerGate.PowerOut) return false;
        if (IsLookingAtMainMonitor() && terminalCanvas != null) return true;
        if (GetCurrentMonitorData() != null) return true;
        return false;
    }

    private void UpdatePromptsVisibility()
    {
        if (enterPromptUI != null) enterPromptUI.SetActive(CanEnterCurrentMonitor());
        if (seatControlsHintUI != null) seatControlsHintUI.SetActive(true);
    }

    private void HandlePowerChanged(bool powerOut)
    {
        if (powerOut) StartCoroutine(KickRoutine());
        else if (currentState == ChairState.SittingDesk && !isTransitioning) UpdatePromptsVisibility();
    }

    private IEnumerator KickRoutine()
    {
        while (isTransitioning) yield return null; // дочекатись, поки камера доїде

        if (currentState != ChairState.InTerminal)
        {
            UpdatePromptsVisibility();
            yield break;
        }

        if (panelOpen)
        {
            if (MonitorUIController.Instance != null) MonitorUIController.Instance.CloseMonitor();
        }
        else
        {
            ExitMainTerminal();
        }
    }
    // ---------- Вхід / вихід з інтерфейсу ----------

    private void EnterCurrentMonitor()
    {
        if (MonitorPowerGate.PowerOut) return;
        // Якщо дивимось на головний монітор — відкриваємо MainTerminalUI
        if (IsLookingAtMainMonitor() && terminalCanvas != null)
        {
            EnterMainTerminal();
            return;
        }

        MonitorInteractable monitor = GetCurrentMonitorData();

        if (monitor != null && MonitorUIController.Instance != null)
        {
            // Спершу відкриваємо панель: якщо не вийшло (немає такої панелі), стан не змінюємо
            if (!MonitorUIController.Instance.OpenPanel(monitor.Type, monitor.LocationId)) return;

            panelOpen = true;
            currentState = ChairState.InTerminal;
            HidePrompts();
            PlayerControlLock.Instance.Lock(this, true); // потрібен вільний курсор для кліків по UI
        }
    }

    /// <summary>Вхід у Canvas головного монітора з кінематографічним наближенням.</summary>
    public void EnterMainTerminal()
    {
        if (MonitorPowerGate.PowerOut) return;
        if (currentState != ChairState.SittingDesk || isTransitioning) return;

        if (terminalZoomCoroutine != null) StopCoroutine(terminalZoomCoroutine);
        terminalZoomCoroutine = StartCoroutine(EnterTerminalRoutine());
    }

    private IEnumerator EnterTerminalRoutine()
    {
        isTransitioning = true;
        HidePrompts();

        if (playerCamera == null && Camera.main != null) playerCamera = Camera.main;
        if (playerCamera != null && (defaultFOV <= 0f || defaultFOV > 89f)) defaultFOV = playerCamera.fieldOfView;

        sittingDeskPos = cameraHolder.position;
        sittingDeskRot = cameraHolder.rotation;

        Transform targetMon = GetCurrentMonitorTarget();
        Vector3 monitorPos = targetMon != null ? targetMon.position : (sittingDeskPos + cameraHolder.forward * 1.5f);

        Vector3 targetZoomPos = Vector3.Lerp(sittingDeskPos, monitorPos, terminalForwardStep);
        Quaternion targetZoomRot = Quaternion.LookRotation(monitorPos - targetZoomPos);

        float startFOV = playerCamera != null ? playerCamera.fieldOfView : defaultFOV;
        float targetFOV = terminalZoomFOV;

        float elapsed = 0f;
        while (elapsed < terminalZoomDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / terminalZoomDuration);
            float curveT = terminalZoomCurve != null ? terminalZoomCurve.Evaluate(t) : Mathf.SmoothStep(0f, 1f, t);

            cameraHolder.position = Vector3.Lerp(sittingDeskPos, targetZoomPos, curveT);
            cameraHolder.rotation = Quaternion.Slerp(sittingDeskRot, targetZoomRot, curveT);

            if (playerCamera != null)
            {
                playerCamera.fieldOfView = Mathf.Lerp(startFOV, targetFOV, curveT);
            }

            // На 40% наближення вмикаємо інтерфейс — CRT екран плавно оживає просто під час руху камери
            if (t >= 0.4f && terminalCanvas != null && !terminalCanvas.activeSelf)
            {
                terminalCanvas.SetActive(true);
            }

            yield return null;
        }

        cameraHolder.position = targetZoomPos;
        cameraHolder.rotation = targetZoomRot;
        if (playerCamera != null) playerCamera.fieldOfView = targetFOV;

        if (terminalCanvas != null && !terminalCanvas.activeSelf)
        {
            terminalCanvas.SetActive(true);
        }

        currentState = ChairState.InTerminal;
        panelOpen = false;
        PlayerControlLock.Instance.Lock(this, true); // вільний курсор для кліків по UI
        isTransitioning = false;
        terminalZoomCoroutine = null;
    }

    /// <summary>Вихід із Canvas назад до огляду стільця з плавним від'їздом камери.</summary>
    public void ExitMainTerminal()
    {
        if (currentState != ChairState.InTerminal || panelOpen || isTransitioning) return;

        if (terminalZoomCoroutine != null) StopCoroutine(terminalZoomCoroutine);
        terminalZoomCoroutine = StartCoroutine(ExitTerminalRoutine());
    }

    private IEnumerator ExitTerminalRoutine()
    {
        isTransitioning = true;
        PlayerControlLock.Instance.Lock(this, false); // заблокувати курсор

        if (terminalCanvas != null)
        {
            terminalCanvas.SetActive(false);
        }
        SetWorkstationHighlight(false);

        Vector3 startZoomPos = cameraHolder.position;
        Quaternion startZoomRot = cameraHolder.rotation;
        float startFOV = playerCamera != null ? playerCamera.fieldOfView : terminalZoomFOV;

        Vector3 targetPos = sittingDeskPos != Vector3.zero ? sittingDeskPos : (sitPosition != null ? sitPosition.position : cameraHolder.position);
        Quaternion targetRot = sittingDeskRot != Quaternion.identity ? sittingDeskRot : cameraHolder.rotation;

        float targetFOV = defaultFOV > 0f ? defaultFOV : 60f;

        float elapsed = 0f;
        while (elapsed < terminalZoomDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / terminalZoomDuration);
            float curveT = terminalZoomCurve != null ? terminalZoomCurve.Evaluate(t) : Mathf.SmoothStep(0f, 1f, t);

            cameraHolder.position = Vector3.Lerp(startZoomPos, targetPos, curveT);
            cameraHolder.rotation = Quaternion.Slerp(startZoomRot, targetRot, curveT);

            if (playerCamera != null)
            {
                playerCamera.fieldOfView = Mathf.Lerp(startFOV, targetFOV, curveT);
            }

            yield return null;
        }

        cameraHolder.position = targetPos;
        cameraHolder.rotation = targetRot;
        if (playerCamera != null) playerCamera.fieldOfView = targetFOV;

        currentState = ChairState.SittingDesk;
        UpdatePromptsVisibility();
        isTransitioning = false;
        terminalZoomCoroutine = null;
    }

    // Панель MonitorUIController закрита (Q/Esc або кнопка)
    private void OnPanelClosed()
    {
        if (!panelOpen) return; // закрито не нашу панель (режим «стоїть біля монітора»)

        panelOpen = false;
        currentState = ChairState.SittingDesk;
        ignoreLeaveUntilFrame = Time.frameCount; // щоб той самий Q/Esc не підняв одразу зі стільця
        PlayerControlLock.Instance.Lock(this, false);
        UpdatePromptsVisibility();
    }

    private void HidePrompts()
    {
        if (enterPromptUI != null) enterPromptUI.SetActive(false);
        if (seatControlsHintUI != null) seatControlsHintUI.SetActive(false);
    }

    // ---------- Сісти / встати ----------

    private IEnumerator SitDownRoutine()
    {
        isTransitioning = true;

        // Блокуємо одразу, ще до переходу: поки камера їде, гравець не повинен рухатись
        PlayerControlLock.Instance.Lock(this, false);
        if (crosshair != null) crosshair.SetActive(false);

        originalCameraLocalPos = cameraHolder.localPosition;
        originalCameraLocalRot = cameraHolder.localRotation;

        Vector3 startPos = cameraHolder.position;
        Quaternion startRot = cameraHolder.rotation;
        Vector3 targetPos = sitPosition.position;

        // Після кожної посадки починаємо з головного монітора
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

        controls.Workstation.Enable(); // тільки тепер реагуємо на A/D/E/Q
        currentState = ChairState.SittingDesk;
        isTransitioning = false;

        UpdatePromptsVisibility();
    }

    private IEnumerator StandUpRoutine()
    {
        isTransitioning = true;
        controls.Workstation.Disable();

        if (monitorRotateCoroutine != null) StopCoroutine(monitorRotateCoroutine);
        isRotating = false;

        HidePrompts();
        if (terminalCanvas != null) terminalCanvas.SetActive(false);
        SetWorkstationHighlight(false);

        Vector3 startPos = cameraHolder.position;
        Quaternion startRot = cameraHolder.rotation;
        float startFOV = playerCamera != null ? playerCamera.fieldOfView : (defaultFOV > 0f ? defaultFOV : 60f);
        float targetFOV = defaultFOV > 0f ? defaultFOV : 60f;

        Transform parent = cameraHolder.parent;
        Vector3 targetPos = parent != null ? parent.TransformPoint(originalCameraLocalPos) : originalCameraLocalPos;
        Quaternion targetRot = parent != null ? parent.rotation * originalCameraLocalRot : originalCameraLocalRot;

        float elapsed = 0f;
        while (elapsed < transitionDuration)
        {
            elapsed += Time.deltaTime;
            float t = transitionCurve.Evaluate(elapsed / transitionDuration);

            cameraHolder.position = Vector3.Lerp(startPos, targetPos, t);
            cameraHolder.rotation = Quaternion.Slerp(startRot, targetRot, t);

            if (playerCamera != null)
            {
                playerCamera.fieldOfView = Mathf.Lerp(startFOV, targetFOV, t);
            }

            yield return null;
        }

        cameraHolder.localPosition = originalCameraLocalPos;
        cameraHolder.localRotation = originalCameraLocalRot;
        if (playerCamera != null) playerCamera.fieldOfView = targetFOV;

        if (crosshair != null) crosshair.SetActive(true);
        PlayerControlLock.Instance.Unlock(this);

        currentState = ChairState.Standing;
        isTransitioning = false;
    }

    /// <summary>Миттєвий вихід з моніторів та крісла (наприклад, при завершенні зміни).</summary>
    public void ForceStandUpImmediate()
    {
        if (currentState == ChairState.Standing && !isTransitioning) return;

        StopAllCoroutines();
        terminalZoomCoroutine = null;
        monitorRotateCoroutine = null;
        isTransitioning = false;
        isRotating = false;
        panelOpen = false;

        if (controls != null) controls.Workstation.Disable();
        if (MonitorUIController.Instance != null) MonitorUIController.Instance.CloseMonitor();

        HidePrompts();
        if (terminalCanvas != null) terminalCanvas.SetActive(false);
        SetWorkstationHighlight(false);

        if (cameraHolder != null)
        {
            cameraHolder.localPosition = originalCameraLocalPos;
            cameraHolder.localRotation = originalCameraLocalRot;
        }
        if (playerCamera != null)
        {
            playerCamera.fieldOfView = defaultFOV > 0f ? defaultFOV : 60f;
        }

        if (crosshair != null) crosshair.SetActive(true);
        if (PlayerControlLock.Instance != null) PlayerControlLock.Instance.Unlock(this);

        currentState = ChairState.Standing;
    }
}