// Як щиток об’єднує головоломки.
using UnityEngine;
using UnityEngine.Events;

public class RepairPanelController : MonoBehaviour
{
    [Header("Panel references")]
    [SerializeField] private GeneratorPuzzle generatorPuzzle;
    [SerializeField] private WirePuzzleController wirePuzzle;
    [SerializeField] private WirePuzzleRandomizer wireRandomizer;
    [SerializeField] private RepairPanelLever lever;
    [SerializeField] private RepairPanelInput panelInput;
    [SerializeField] private RepairPanelCover leftDoor;

    [Header("Work light")]
    [SerializeField] private bool enableWorkLight = true;
    [SerializeField] private Light workLight;
    [SerializeField] private Vector3 workLightLocalPosition = new Vector3(-0.35f, 0.85f, 0.95f);
    [SerializeField] private Color workLightColor = new Color(1f, 0.95f, 0.85f, 1f);
    [SerializeField, Min(0f)] private float workLightIntensity = 1.2f;
    [SerializeField, Min(0.1f)] private float workLightRange = 3.5f;

    [Header("Integration events")]
    [SerializeField] private UnityEvent onReady = new UnityEvent();
    [SerializeField] private UnityEvent onNotReady = new UnityEvent();
    [SerializeField] private UnityEvent onStarted = new UnityEvent();
    [SerializeField] private UnityEvent onStopped = new UnityEvent();
    [SerializeField] private UnityEvent onRepairReset = new UnityEvent();

    public const string WorkingWindmillMessage = "ЦЕЙ ВІТРЯК УЖЕ СПРАВНИЙ";

    // Читаємо два незалежні результати. Для готовності потрібні обидва.
    public bool ButtonsSolved => generatorPuzzle != null && generatorPuzzle.IsSolved;
    public bool WiresSolved => wirePuzzle != null && wirePuzzle.IsSolved;
    public bool IsReady => ButtonsSolved && WiresSolved;
    public bool IsRunning => lever != null && lever.IsStarted;
    public bool IsStarting => lever != null && lever.IsStarting;
    public bool InteractionEnabled => panelInput != null && panelInput.InteractionEnabled;
    // За наявності системи аварій ремонт дозволено для позначеного несправного вітряка.
    public bool IsRepairAllowed => BlackoutController.Instance == null || isBrokenForBlackout;
    private bool wasReady;
    private bool wasRunning;
    private bool isBrokenForBlackout;

    // Знаходимо компоненти щитка, які не призначили в Inspector.
    private void Awake()
    {
        if (panelInput == null) panelInput = GetComponent<RepairPanelInput>();
        if (generatorPuzzle == null) generatorPuzzle = GetComponentInChildren<GeneratorPuzzle>(true);
        if (wirePuzzle == null) wirePuzzle = GetComponentInChildren<WirePuzzleController>(true);
        if (wireRandomizer == null) wireRandomizer = GetComponentInChildren<WirePuzzleRandomizer>(true);
        if (lever == null) lever = GetComponentInChildren<RepairPanelLever>(true);
        if (generatorPuzzle == null || wirePuzzle == null || lever == null || panelInput == null)
            Debug.LogWarning("[RepairPanel] Assign all panel controller references.", this);

        EnsureWorkLight();
    }

    // За потреби створюємо локальне освітлення робочої зони.
    private void EnsureWorkLight()
    {
        if (!enableWorkLight) return;

        if (workLight == null)
        {
            Transform existing = transform.Find("GeneratorWorkLight");
            if (existing != null) workLight = existing.GetComponent<Light>();
        }

        if (workLight == null)
        {
            GameObject lightGo = new GameObject("GeneratorWorkLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = workLightLocalPosition;
            workLight = lightGo.AddComponent<Light>();
        }

        workLight.type = LightType.Point;
        workLight.color = workLightColor;
        workLight.intensity = workLightIntensity;
        workLight.range = workLightRange;
        workLight.shadows = LightShadows.None;
        workLight.enabled = true;
    }

    private void Start()
    {
        if (BlackoutController.Instance != null)
            SetBrokenForBlackout(BlackoutController.Instance.IsGeneratorBroken(gameObject.name));
    }

    // Залежно від стану аварії готуємо ремонт або блокуємо доступ до задач.
    public void SetBrokenForBlackout(bool broken)
    {
        isBrokenForBlackout = broken;
        if (broken)
        {
            if (IsRunning || IsReady)
                ResetRepair();
            SetInteractionEnabled(true);
        }
        else
        {
            if (generatorPuzzle != null) generatorPuzzle.SetCoverOpen(false);
            if (wirePuzzle != null) wirePuzzle.SetInteractionEnabled(false);
            foreach (WirePlugDrag plug in GetComponentsInChildren<WirePlugDrag>(true))
                plug.CancelActiveDrag();
        }
    }

    // Якщо одну головоломку скинули, працюючий генератор треба зупинити.
    private void LateUpdate()
    {
        if (IsRunning && !IsReady) lever.StopGenerator();
        PublishState();
    }

    // Порівнюємо поточний і попередній стан, щоб події не повторювались щокадру.
    private void PublishState()
    {
        bool ready = IsReady;
        bool running = IsRunning;
        bool readyChanged = ready != wasReady;
        bool runningChanged = running != wasRunning;
        wasReady = ready;
        wasRunning = running;
        if (readyChanged)
        {
            if (ready) onReady.Invoke();
            else onNotReady.Invoke();
        }
        if (runningChanged)
        {
            if (running)
            {
                // Після запуску передаємо системі аварій посилання на відремонтований щиток.
                onStarted.Invoke();
                if (BlackoutController.Instance != null)
                    BlackoutController.Instance.NotifyGeneratorRepaired(this);
            }
            else onStopped.Invoke();
        }
    }

    public void StartGenerator()
    {
        if (lever != null && IsReady) lever.PullLever();
    }

    [ContextMenu("DEBUG / Stop Generator")]
    public void StopGenerator()
    {
        if (lever != null) lever.StopGenerator();
        PublishState();
    }

    [ContextMenu("DEBUG / Reset Repair")]

    // Для нового ремонту генеруємо обидві задачі заново, залишаючи дверцята на місці.
    public void ResetRepair()
    {
        if (!Application.isPlaying || generatorPuzzle == null || wirePuzzle == null || wireRandomizer == null) return;
        StopGenerator();
        generatorPuzzle.GenerateNewPuzzle();
        generatorPuzzle.SetCoverOpen(leftDoor == null || leftDoor.IsOpen);
        wireRandomizer.GenerateNewPuzzle();
        PublishState();
        onRepairReset.Invoke();
    }

    // Коли доступ вимкнено, скасовуємо й розпочате перетягування штекера.
    public void SetInteractionEnabled(bool enabled)
    {
        if (panelInput != null) panelInput.SetInteractionEnabled(enabled);
        if (wirePuzzle != null) wirePuzzle.SetInteractionEnabled(enabled);
        if (!enabled)
            foreach (WirePlugDrag plug in GetComponentsInChildren<WirePlugDrag>(true))
                plug.CancelActiveDrag();
    }

    public void SetScrewdriverAvailable(bool available)
    {
        if (panelInput != null) panelInput.SetScrewdriverAvailable(available);
    }

    public void SetRequireScrewdriver(bool required)
    {
        if (panelInput != null) panelInput.SetRequireScrewdriver(required);
    }

    // Вибираємо камеру для променів взаємодії без зміни її положення.
    public void SetInteractionCamera(Camera cameraToUse)
    {
        if (panelInput != null) panelInput.SetInteractionCamera(cameraToUse);
        foreach (WirePlugDrag plug in GetComponentsInChildren<WirePlugDrag>(true))
            plug.SetPuzzleCamera(cameraToUse);
    }
}
