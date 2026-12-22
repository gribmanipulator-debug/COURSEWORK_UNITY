using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public enum TargetRoom
{
    Windmills,  // Зміна 1: Вітряки (Канал 1)
    Corridors,  // Зміна 2: Коридори / Dreamcore (Канал 2)
    Street,     // Зміна 3: Вулиця / Місто (Канал 3)
    Secret      // Секретна кімната (Секретний канал)
}

public enum TaskState
{
    Locked, // Заблоковано (сіра рамка, тьмяний текст)
    Active, // Активне / в процесі (бурштинова рамка, яскравий текст)
    Done    // Виконано (зелена рамка, зелений текст)
}


/// <summary>
/// Головний скрипт керування робочим терміналом ECHO-OS.
/// Керує 4 вкладками: СИГНАЛ, КАМЕРИ, ЗАВДАННЯ, ЗВІТ.
/// </summary>
public class MainTerminalUI : MonoBehaviour
{
    public static MainTerminalUI Instance { get; private set; }

    [Header("Головні панелі (Tabs)")]
    public GameObject panelSignals;
    public GameObject panelCameras;
    public GameObject panelTasks;
    public GameObject panelReport;

    [Header("Вкладка ЗАВДАННЯ (Tasks)")]
    public Sprite sprTaskLocked;
    public Sprite sprTaskActive;
    public Sprite sprTaskDone;

    public TextMeshProUGUI textTasksHeader;
    public TextMeshProUGUI textTasksProgress;

    public System.Collections.Generic.List<TaskItemUI> tasksList = new System.Collections.Generic.List<TaskItemUI>();

    [Header("Вкладка ЗВІТ (Report)")]
    public ReportSectorSelector reportSectorSelector;
    public ReportTaskToggle[] reportTasks = new ReportTaskToggle[6];
    public Button btnSubmitReport;
    public TextMeshProUGUI textReportStatus;

    [Header("Екран результату звіту (Report Result Screen)")]
    public GameObject panelReportResult;
    public TextMeshProUGUI textReportResultHeader;
    public TextMeshProUGUI textReportResultDetails;
    public Button btnReportRetry;
    public Button btnReportConfirm;
    public AudioClip reportBeepSound;
    public AudioClip reportSuccessSound;
    public AudioClip reportErrorSound;
    private Coroutine submitReportCoroutine;

    [Header("Кнопки вкладок (Buttons)")]
    public Image btnSignals;
    public Image btnCameras;
    public Image btnTasks;
    public Image btnReport;

    [Header("Кнопка виходу з терміналу (Exit Button)")]
    public Button btnExit;

    [Header("Спрайти станів кнопок вкладок (Default та Active)")]
    public Sprite sprBtnSignalsDefault;
    public Sprite sprBtnSignalsActive;
    public Sprite sprBtnCamerasDefault;
    public Sprite sprBtnCamerasActive;
    public Sprite sprBtnTasksDefault;
    public Sprite sprBtnTasksActive;
    public Sprite sprBtnReportDefault;
    public Sprite sprBtnReportActive;

    [Header("Поточна зміна (Shift 1, 2, 3, 4)")]
    [Range(1, 4)]
    public int currentShift = 1;
    public TargetRoom currentTargetRoom = TargetRoom.Corridors;

    [Header("Окремі об'єкти каналів у Hierarchy (Опціонально)")]
    public GameObject channelObjectShift1;
    public GameObject channelObjectShift2;
    public GameObject channelObjectShift3;
    public GameObject channelObjectShiftSecret;

    [Header("Канал сигналу (Channel Bar)")]
    public Image channelBarImage;
    public Sprite sprCh1Default, sprCh1Active;
    public Sprite sprCh2Default, sprCh2Active;
    public Sprite sprCh3Default, sprCh3Active;
    public Sprite sprSecretDefault, sprSecretActive;

    [Header("Вибір каналу (Dropdown / Список)")]
    public GameObject channelDropdownPanel;
    public TMP_Dropdown channelDropdown;

    [Header("Дешифрований код дверей (Code Decryption)")]
    public Image codeDisplayImage;
    public Sprite sprCodeDefault; // * * * *
    public Sprite sprCodeWindmills;
    public Sprite sprCodeCorridors;
    public Sprite sprCodeStreet;
    public Sprite sprCodeSecret;

    [Header("Відображення коду дверей")]
    public TextMeshProUGUI textDecryptedCode; // Текстовий об'єкт для коду на екрані (наприклад 'K  D  M')
    public string CurrentDoorCode { get; private set; } = "*  *  *";
    public string CleanDoorCode => CurrentDoorCode.Replace(" ", "").Replace("-", "").Trim();

    [Header("Осцилограф")]
    public OscilloscopeWaveUI waveTarget; // Зелена опорна хвиля
    public OscilloscopeWaveUI wavePlayer; // Жовта хвиля гравця

    [Header("Повзунки регуляторів (Sliders)")]
    public Slider sliderFrequency;
    public Slider sliderGain;
    public Slider sliderPhase;
    public TextMeshProUGUI textFrequencyVal;
    public TextMeshProUGUI textGainVal;
    public TextMeshProUGUI textPhaseVal;
    public TextMeshProUGUI textSyncStatus;

    [Header("Похибка та магнітне автодоведення (Game Feel)")]
    [Tooltip("Допустима похибка частоти (МГц)")]
    public float toleranceFrequency = 8.0f;
    [Tooltip("Допустима похибка підсилення (dB)")]
    public float toleranceGain = 10.0f;
    [Tooltip("Допустима похибка фази (градуси)")]
    public float tolerancePhase = 60.0f;
    [Tooltip("Магнітне притягування хвилі та слайдерів при близькому налаштуванні")]
    public bool enableMagneticSnap = true;

    [Header("Камери")]
    public RawImage cameraDisplay;
    public RenderTexture[] cameraFeeds;
    public TextMeshProUGUI textCameraName;

    [Header("Назви камер")]
    public string[] cameraTitles = new string[]
    {
        "● КАМЕРА 0 // ВУЗОЛ",
        "● КАМЕРА 1 // ВІТРЯКИ",
        "● КАМЕРА 2 // КОРИДОРИ",
        "● КАМЕРА 3 // МІСТО",
        "● КАМЕРА ? // СЕКРЕТНА"
    };

    [Header("Кнопки камер (Camera Buttons)")]
    public Image btnCam0;
    public Image btnCam1;
    public Image btnCam2;
    public Image btnCam3;
    public Image btnCamSecret;

    [Header("Спрайти станів кнопок камер (Default та Active)")]
    public Sprite sprBtnCam0Default;
    public Sprite sprBtnCam0Active;
    public Sprite sprBtnCam1Default;
    public Sprite sprBtnCam1Active;
    public Sprite sprBtnCam2Default;
    public Sprite sprBtnCam2Active;
    public Sprite sprBtnCam3Default;
    public Sprite sprBtnCam3Active;
    public Sprite sprBtnCamSecretDefault;
    public Sprite sprBtnCamSecretActive;

    public int currentCameraIndex = 0;

    [Header("Цільові параметри поточної передачі HQ")]
    public float targetFrequency = 44.1f;
    public float targetGain = 25f;
    public float targetPhase = 180f;

    public TextMeshProUGUI textDoorLocation;
    public GameObject unlockedDoorAlertPanel;

    private bool isMatched = false;

    [Header("CRT Ефект увімкнення екрана")]
    [Tooltip("Тривалість ефекту увімкнення монітора (секунди)")]
    public float screenTurnOnDuration = 0.25f;
    [Tooltip("Звук увімкнення ЕПТ монітора (клацання / гудіння)")]
    public AudioClip crtTurnOnSound;

    private CanvasGroup canvasGroup;
    private Coroutine screenTurnOnCoroutine;
    private Vector2[] taskSlotPositions;

    private void Awake()
    {
        Instance = this;
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
        {
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }
        CacheTaskSlotPositions();
    }

    private void OnEnable()
    {
        if (PlayerControlLock.Instance != null)
        {
            PlayerControlLock.Instance.Lock(this, true);
        }

        if (canvasGroup != null)
        {
            if (screenTurnOnCoroutine != null) StopCoroutine(screenTurnOnCoroutine);
            screenTurnOnCoroutine = StartCoroutine(CRTTurnOnRoutine());
        }
    }

    private IEnumerator CRTTurnOnRoutine()
    {
        if (crtTurnOnSound != null)
        {
            AudioSource.PlayClipAtPoint(crtTurnOnSound, transform.position, 0.7f);
        }

        canvasGroup.alpha = 0f;
        float elapsed = 0f;

        // Швидке CRT розгортання свічення (люмінофор)
        while (elapsed < screenTurnOnDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / screenTurnOnDuration);

            // Аутентична крива ввімкнення: швидкий сплеск яскравості -> легке коливання -> плавна стабілізація на 1.0
            float alpha = Mathf.SmoothStep(0f, 1f, t);
            if (t > 0.1f && t < 0.3f)
            {
                alpha = Mathf.Lerp(0.35f, 0.85f, (t - 0.1f) / 0.2f);
            }

            canvasGroup.alpha = alpha;
            yield return null;
        }

        canvasGroup.alpha = 1f;
        screenTurnOnCoroutine = null;
    }

    private void OnDisable()
    {
        if (PlayerControlLock.Instance != null)
        {
            PlayerControlLock.Instance.Unlock(this);
        }
    }

    void Start()
    {
        // 1. Автоматично підключаємо кліки на вкладки
        SetupNavButton(btnSignals, OpenSignalsTab);
        SetupNavButton(btnCameras, OpenCamerasTab);
        SetupNavButton(btnTasks, OpenTasksTab);
        SetupNavButton(btnReport, OpenReportTab);

        // Підключення кнопки виходу з терміналу
        if (btnExit == null)
        {
            Transform exitTr = transform.Find("Header_Navigation/Btn_Exit")
                ?? transform.Find("Btn_Exit")
                ?? transform.Find("Button_Exit");
            if (exitTr != null)
            {
                btnExit = exitTr.GetComponent<Button>();
            }
        }

        if (btnExit != null)
        {
            btnExit.onClick.RemoveListener(ExitTerminal);
            btnExit.onClick.AddListener(ExitTerminal);
        }

        // Автоматичне підключення кнопок камер
        SetupCameraButtons();

        // 2. Автоматично чіпляємо слухачі на повзунки
        if (sliderFrequency != null) sliderFrequency.onValueChanged.AddListener(_ => OnSlidersChanged());
        if (sliderGain != null) sliderGain.onValueChanged.AddListener(_ => OnSlidersChanged());
        if (sliderPhase != null) sliderPhase.onValueChanged.AddListener(_ => OnSlidersChanged());

        // 3. Підключення Dropdown, якщо є
        if (channelDropdown != null)
        {
            channelDropdown.onValueChanged.AddListener(SelectChannel);
        }

        // Якщо в проекті є DoorCodeManager - підписуємось на оновлення кодів
        if (DoorCodeManager.Instance != null)
        {
            DoorCodeManager.Instance.OnCodesChanged += GenerateNewDoorCode;
        }

        // Зміну задає ShiftManager: беремо актуальний номер
        if (ShiftManager.Instance != null) SetShift(ShiftManager.Instance.CurrentShift);

        InitTasks();
        ApplyRoomSettings();
        SwitchCamera(0);
        SetupReportTabReferences();
        OpenTab("signals");
    }

    private void SetupReportTabReferences()
    {
        if (panelReport == null)
        {
            panelReport = transform.Find("Panel_Report")?.gameObject;
        }

        if (panelReport != null)
        {
            if (reportSectorSelector == null)
            {
                reportSectorSelector = panelReport.GetComponentInChildren<ReportSectorSelector>(true);
            }

            if (reportTasks == null || reportTasks.Length == 0 || reportTasks[0] == null)
            {
                reportTasks = panelReport.GetComponentsInChildren<ReportTaskToggle>(true);
            }

            if (btnSubmitReport == null)
            {
                btnSubmitReport = panelReport.transform.Find("Btn_SubmitReport")?.GetComponent<Button>();
            }
            if (btnSubmitReport != null)
            {
                btnSubmitReport.onClick.RemoveListener(SubmitReport);
                btnSubmitReport.onClick.AddListener(SubmitReport);
            }

            if (panelReportResult == null)
            {
                Transform resTr = panelReport.transform.Find("Panel_ReportResult");
                if (resTr != null) panelReportResult = resTr.gameObject;
            }

            if (panelReportResult != null)
            {
                if (textReportResultHeader == null)
                    textReportResultHeader = panelReportResult.transform.Find("Text_Result_Header")?.GetComponent<TextMeshProUGUI>();
                if (textReportResultDetails == null)
                    textReportResultDetails = panelReportResult.transform.Find("Text_Result_Details")?.GetComponent<TextMeshProUGUI>();
                if (btnReportRetry == null)
                    btnReportRetry = panelReportResult.transform.Find("Btn_Report_Retry")?.GetComponent<Button>();
                if (btnReportConfirm == null)
                    btnReportConfirm = panelReportResult.transform.Find("Btn_Report_Confirm")?.GetComponent<Button>();

                if (btnReportRetry != null)
                {
                    btnReportRetry.onClick.RemoveListener(RetryReport);
                    btnReportRetry.onClick.AddListener(RetryReport);
                }
                if (btnReportConfirm != null)
                {
                    btnReportConfirm.onClick.RemoveListener(ConfirmReportAndAdvance);
                    btnReportConfirm.onClick.AddListener(ConfirmReportAndAdvance);
                }

                // Гарантуємо, що екран вердикту прихований на старті
                panelReportResult.SetActive(false);
            }
        }
    }

    private void SetupCameraButtons()
    {
        if (btnCam0 == null) btnCam0 = transform.Find("Panel_Cameras/Btn_Cam0_Node")?.GetComponent<Image>();
        if (btnCam1 == null) btnCam1 = transform.Find("Panel_Cameras/Btn_Cam1_Windmills")?.GetComponent<Image>();
        if (btnCam2 == null) btnCam2 = transform.Find("Panel_Cameras/Btn_Cam2_Corridors")?.GetComponent<Image>();
        if (btnCam3 == null) btnCam3 = transform.Find("Panel_Cameras/Btn_Cam3_City")?.GetComponent<Image>();
        if (btnCamSecret == null) btnCamSecret = transform.Find("Panel_Cameras/Btn_Cam_Secret")?.GetComponent<Image>();

        SetupCamClick(btnCam0, 0);
        SetupCamClick(btnCam1, 1);
        SetupCamClick(btnCam2, 2);
        SetupCamClick(btnCam3, 3);
        SetupCamClick(btnCamSecret, 4);
    }

    private void SetupCamClick(Image btnImg, int camIndex)
    {
        if (btnImg == null) return;
        Button b = btnImg.GetComponent<Button>();
        if (b != null && b.onClick.GetPersistentEventCount() == 0)
        {
            b.onClick.AddListener(() => SwitchCamera(camIndex));
        }
    }

    private void OnDestroy()
    {
        if (DoorCodeManager.Instance != null)
        {
            DoorCodeManager.Instance.OnCodesChanged -= GenerateNewDoorCode;
        }
    }

    private void SetupNavButton(Image btnImg, UnityEngine.Events.UnityAction action)
    {
        if (btnImg == null) return;
        btnImg.color = Color.white;

        TextMeshProUGUI tmp = btnImg.GetComponentInChildren<TextMeshProUGUI>();
        if (tmp != null) tmp.raycastTarget = false;

        Button b = btnImg.GetComponent<Button>();
        if (b != null)
        {
            b.onClick.RemoveListener(action);
            b.onClick.AddListener(action);
        }
    }

    void Update()
    {
        // Коли гравець наблизився до цільових значень — сигнал вважається правильним (isMatched),
        // і слайдери разом з хвилею самі плавно дотягуються до ідеалу
        if (isMatched && enableMagneticSnap)
        {
            if (sliderFrequency != null && Mathf.Abs(sliderFrequency.value - targetFrequency) > 0.05f)
            {
                sliderFrequency.value = Mathf.MoveTowards(sliderFrequency.value, targetFrequency, Time.deltaTime * 30f);
            }
            if (sliderGain != null && Mathf.Abs(sliderGain.value - targetGain) > 0.05f)
            {
                sliderGain.value = Mathf.MoveTowards(sliderGain.value, targetGain, Time.deltaTime * 25f);
            }
            if (sliderPhase != null && Mathf.Abs(sliderPhase.value - targetPhase) > 0.05f)
            {
                sliderPhase.value = Mathf.MoveTowards(sliderPhase.value, targetPhase, Time.deltaTime * 140f);
            }

            if (wavePlayer != null)
            {
                wavePlayer.frequency = Mathf.Lerp(wavePlayer.frequency, targetFrequency, Time.deltaTime * 12f);
                wavePlayer.amplitude = Mathf.Lerp(wavePlayer.amplitude, targetGain, Time.deltaTime * 12f);
                wavePlayer.phase = Mathf.Lerp(wavePlayer.phase, targetPhase, Time.deltaTime * 12f);
            }
        }

        // Стан блокування звіту оновлюється, поки вкладка відкрита

        RefreshReportTabLock();

        if (panelTasks != null && panelTasks.activeSelf)
        {
            tasksRefreshTimer -= Time.unscaledDeltaTime;
            if (tasksRefreshTimer <= 0f) { tasksRefreshTimer = 0.5f; UpdateTasksUI(); }
        }
    }

    public void OpenSignalsTab() => OpenTab("signals");
    public void OpenCamerasTab() => OpenTab("cameras");
    public void OpenTasksTab() => OpenTab("tasks");
    public void OpenReportTab() => OpenTab("report");

    public void OpenTab(string tabName)
    {
        if (tabName.ToLower() == "report" && ShiftManager.Instance != null && !ShiftManager.Instance.ReportAvailable)
            return;
        if (panelSignals != null) panelSignals.SetActive(false);
        if (panelCameras != null) panelCameras.SetActive(false);
        if (panelTasks != null) panelTasks.SetActive(false);
        if (panelReport != null) panelReport.SetActive(false);

        string lower = tabName.ToLower();

        // Перемикаємо візуальний стан кожної кнопки (активна світиться, інші дефолтні)
        SetTabVisual(btnSignals, sprBtnSignalsActive, sprBtnSignalsDefault, lower == "signals");
        SetTabVisual(btnCameras, sprBtnCamerasActive, sprBtnCamerasDefault, lower == "cameras");
        SetTabVisual(btnTasks, sprBtnTasksActive, sprBtnTasksDefault, lower == "tasks");
        SetTabVisual(btnReport, sprBtnReportActive, sprBtnReportDefault, lower == "report");

        switch (lower)
        {
            case "signals":
                if (panelSignals != null) panelSignals.SetActive(true);
                break;
            case "cameras":
                if (panelCameras != null) panelCameras.SetActive(true);
                SwitchCamera(currentCameraIndex);
                break;
            case "tasks":
                if (panelTasks != null) panelTasks.SetActive(true);
                UpdateTasksUI();
                break;
            case "report":
                if (panelReport != null) panelReport.SetActive(true);
                RefreshReportLock();
                break;
        }
    }

    private float tasksRefreshTimer;

    private void RefreshReportTabLock()
    {
        ShiftManager sm = ShiftManager.Instance;
        if (sm == null || btnReport == null) return;

        bool open = sm.ReportAvailable;

        Button b = btnReport.GetComponent<Button>();
        if (b != null) b.interactable = open;

        Color c = btnReport.color;
        c.a = open ? 1f : 0.35f;
        btnReport.color = c;

        // звіт став недоступним, поки вкладка відкрита (з'явилась нова подія)
        if (!open && panelReport != null && panelReport.activeSelf) OpenTab("tasks");
    }

    private void SetTabVisual(Image btnImage, Sprite activeSprite, Sprite defaultSprite, bool isActive)
    {
        if (btnImage == null) return;
        btnImage.color = Color.white; // Завжди чистий білий колір

        Sprite target = isActive ? activeSprite : defaultSprite;
        if (target != null)
        {
            btnImage.sprite = target;
        }

        Button b = btnImage.GetComponent<Button>();
        if (b != null && b.transition == Selectable.Transition.SpriteSwap)
        {
            var ss = b.spriteState;
            ss.highlightedSprite = activeSprite != null ? activeSprite : target;
            ss.pressedSprite = activeSprite != null ? activeSprite : target;
            ss.selectedSprite = target;
            b.spriteState = ss;
        }
    }

    public void ToggleChannelDropdown()
    {
        if (channelDropdownPanel != null)
        {
            channelDropdownPanel.SetActive(!channelDropdownPanel.activeSelf);
        }
    }

    public void SelectChannel(int index)
    {
        switch (index)
        {
            case 0: SetTargetRoom(TargetRoom.Windmills); break;
            case 1: SetTargetRoom(TargetRoom.Corridors); break;
            case 2: SetTargetRoom(TargetRoom.Street); break;
            case 3: SetTargetRoom(TargetRoom.Secret); break;
        }

        if (channelDropdownPanel != null)
        {
            channelDropdownPanel.SetActive(false);
        }
    }

    private static string DoorIdFor(TargetRoom room)
    {
        switch (room)
        {
            case TargetRoom.Windmills: return "Windmills";
            case TargetRoom.Corridors: return "Dreamcore";
            case TargetRoom.Street:    return "Street";
            default:                   return "Secret";
        }
    }

    /// <summary>
    /// Отримання коду дверей з DoorCodeManager
    /// </summary>
    public void GenerateNewDoorCode()
    {
        string doorId = DoorIdFor(currentTargetRoom);

        if (DoorCodeManager.Instance != null &&
            DoorCodeManager.Instance.TryGetCode(doorId, out string code))
        {
            // "KDM" -> "K  D  M" для виведення на екран
            CurrentDoorCode = string.Join("  ", code.ToCharArray());
            Debug.Log($"[ECHO-OS] Код дверей з DoorCodeManager для {doorId}: {CurrentDoorCode}");
        }
    }

    public void SetShift(int shift)
    {
        currentShift = Mathf.Clamp(shift, 1, 4);
        switch (currentShift)
        {
            case 1: currentTargetRoom = TargetRoom.Corridors; break; // Зміна 1: Дрімкор
            case 2: currentTargetRoom = TargetRoom.Windmills; break; // Зміна 2: Вітряки
            case 3: currentTargetRoom = TargetRoom.Street; break;    // Зміна 3: Вулиця
            case 4: currentTargetRoom = TargetRoom.Secret; break;    // Зміна 4: секретна
        }
        ApplyRoomSettings();
    }

    public void SetTargetRoom(TargetRoom room)
    {
        currentTargetRoom = room;
        ApplyRoomSettings();
    }

    public void ApplyRoomSettings()
    {
        GenerateNewDoorCode();
        UpdateTasksHeader();

        if (channelObjectShift1 != null) channelObjectShift1.SetActive(currentTargetRoom == TargetRoom.Corridors);
        if (channelObjectShift2 != null) channelObjectShift2.SetActive(currentTargetRoom == TargetRoom.Windmills);
        if (channelObjectShift3 != null) channelObjectShift3.SetActive(currentTargetRoom == TargetRoom.Street);
        if (channelObjectShiftSecret != null) channelObjectShiftSecret.SetActive(currentTargetRoom == TargetRoom.Secret);

        if (channelBarImage != null)
        {
            switch (currentTargetRoom)
            {
                case TargetRoom.Corridors:
                    if (sprCh1Default != null) channelBarImage.sprite = sprCh1Default;
                    break;
                case TargetRoom.Windmills:
                    if (sprCh2Default != null) channelBarImage.sprite = sprCh2Default;
                    break;
                case TargetRoom.Street:
                    if (sprCh3Default != null) channelBarImage.sprite = sprCh3Default;
                    break;
                case TargetRoom.Secret:
                    if (sprSecretDefault != null) channelBarImage.sprite = sprSecretDefault;
                    break;
            }
        }

        GenerateRandomTargetSignal();
    }

    /// <summary>
    /// Генерує випадкові цільові параметри осцилограми кожного разу, коли шукається новий сигнал
    /// </summary>
    public void GenerateRandomTargetSignal()
    {
        switch (currentTargetRoom)
        {
            case TargetRoom.Windmills:
                targetFrequency = Mathf.Round(Random.Range(28f, 48f) * 2f) / 2f;
                targetGain = Mathf.Round(Random.Range(22f, 36f));
                targetPhase = Mathf.Round(Random.Range(0f, 24f)) * 15f;
                break;
            case TargetRoom.Corridors:
                targetFrequency = Mathf.Round(Random.Range(45f, 70f) * 2f) / 2f;
                targetGain = Mathf.Round(Random.Range(20f, 40f));
                targetPhase = Mathf.Round(Random.Range(0f, 24f)) * 15f;
                break;
            case TargetRoom.Street:
                targetFrequency = Mathf.Round(Random.Range(65f, 92f) * 2f) / 2f;
                targetGain = Mathf.Round(Random.Range(25f, 48f));
                targetPhase = Mathf.Round(Random.Range(0f, 24f)) * 15f;
                break;
            case TargetRoom.Secret:
                targetFrequency = Mathf.Round(Random.Range(12f, 28f) * 2f) / 2f;
                targetGain = Mathf.Round(Random.Range(30f, 50f));
                targetPhase = Mathf.Round(Random.Range(0f, 24f)) * 15f;
                break;
        }

        if (waveTarget != null)
        {
            waveTarget.frequency = targetFrequency;
            waveTarget.amplitude = targetGain;
            waveTarget.phase = targetPhase;
        }

        // Встановлюємо початкове положення слайдерів гравця з помітним зміщенням від цілі,
        // щоб потрібно було провести налаштування
        if (sliderFrequency != null)
        {
            float offset = (targetFrequency > 55f) ? -28f : 28f;
            sliderFrequency.value = Mathf.Clamp(targetFrequency + offset, 10f, 100f);
        }
        if (sliderGain != null)
        {
            sliderGain.value = Mathf.Clamp(targetGain - 18f, 0f, 50f);
        }
        if (sliderPhase != null)
        {
            sliderPhase.value = (targetPhase + 180f) % 360f;
        }

        isMatched = false;
        OnSlidersChanged();
    }

    public void OnSlidersChanged()
    {
        if (sliderFrequency == null || sliderGain == null || sliderPhase == null) return;

        bool freqNear = Mathf.Abs(sliderFrequency.value - targetFrequency) <= toleranceFrequency;
        bool gainNear = Mathf.Abs(sliderGain.value - targetGain) <= toleranceGain;
        bool phaseNear = Mathf.Abs(sliderPhase.value - targetPhase) <= tolerancePhase;

        isMatched = freqNear && gainNear && phaseNear;

        // Повідомляємо DoorCodeManager про відкриття коду (завдання закриває TaskManager)
        if (isMatched && DoorCodeManager.Instance != null)
        {
            DoorCodeManager.Instance.Reveal(DoorIdFor(currentTargetRoom));
        }

        if (wavePlayer != null && !isMatched)
        {
            wavePlayer.frequency = sliderFrequency.value;
            wavePlayer.amplitude = sliderGain.value;
            wavePlayer.phase = sliderPhase.value;
        }

        if (textFrequencyVal != null)
            textFrequencyVal.text = $"{sliderFrequency.value:F1} МГц";

        if (textGainVal != null)
            textGainVal.text = $"+{sliderGain.value:F0} dB";

        if (textPhaseVal != null)
            textPhaseVal.text = $"{sliderPhase.value:F0}°";

        // Оновлюємо Channel Bar
        if (channelBarImage != null)
        {
            switch (currentTargetRoom)
            {
                case TargetRoom.Corridors:
                    channelBarImage.sprite = isMatched && sprCh1Active != null ? sprCh1Active : sprCh1Default;
                    break;
                case TargetRoom.Windmills:
                    channelBarImage.sprite = isMatched && sprCh2Active != null ? sprCh2Active : sprCh2Default;
                    break;
                case TargetRoom.Street:
                    channelBarImage.sprite = isMatched && sprCh3Active != null ? sprCh3Active : sprCh3Default;
                    break;
                case TargetRoom.Secret:
                    channelBarImage.sprite = isMatched && sprSecretActive != null ? sprSecretActive : sprSecretDefault;
                    break;
            }
        }

        // Оновлюємо картинку дешифратора
        if (codeDisplayImage != null)
        {
            if (isMatched)
            {
                switch (currentTargetRoom)
                {
                    case TargetRoom.Windmills:
                        codeDisplayImage.sprite = sprCodeWindmills != null ? sprCodeWindmills : sprCodeDefault;
                        break;
                    case TargetRoom.Corridors:
                        codeDisplayImage.sprite = sprCodeCorridors != null ? sprCodeCorridors : sprCodeDefault;
                        break;
                    case TargetRoom.Street:
                        codeDisplayImage.sprite = sprCodeStreet != null ? sprCodeStreet : sprCodeDefault;
                        break;
                    case TargetRoom.Secret:
                        codeDisplayImage.sprite = sprCodeSecret != null ? sprCodeSecret : sprCodeDefault;
                        break;
                }
            }
            else
            {
                if (sprCodeDefault != null) codeDisplayImage.sprite = sprCodeDefault;
            }
        }

        // Оновлюємо текст розшифрованого коду
        if (textDecryptedCode != null)
        {
            textDecryptedCode.text = isMatched ? CurrentDoorCode : "";
            textDecryptedCode.color = new Color(0.29f, 0.96f, 0.15f, 1f);
        }

        if (textSyncStatus != null)
        {
            textSyncStatus.text = isMatched ? "СИНХРОНІЗОВАНО: 100% [СИГНАЛ ЗАХОПЛЕНО]" : "СИНХРОНІЗАЦІЯ: ПОТРІБНЕ ЗВЕДЕННЯ";
            textSyncStatus.color = isMatched ? new Color(0.29f, 0.96f, 0.15f, 1f) : new Color(1f, 0.7f, 0f);
        }

        if (unlockedDoorAlertPanel != null)
        {
            unlockedDoorAlertPanel.SetActive(isMatched);
        }
    }

    public void SwitchCamera(int index)
    {
        currentCameraIndex = index;

        if (cameraFeeds != null && index >= 0 && index < cameraFeeds.Length && cameraDisplay != null)
        {
            cameraDisplay.texture = cameraFeeds[index];
            cameraDisplay.color = cameraFeeds[index] != null ? Color.white : Color.black;
        }

        if (textCameraName != null && cameraTitles != null && index >= 0 && index < cameraTitles.Length)
        {
            textCameraName.text = cameraTitles[index];
        }

        // Оновлюємо візуальний стан кнопок камер: обрана кнопка стає активною і світиться, інші — дефолтні
        SetTabVisual(btnCam0, sprBtnCam0Active, sprBtnCam0Default, index == 0);
        SetTabVisual(btnCam1, sprBtnCam1Active, sprBtnCam1Default, index == 1);
        SetTabVisual(btnCam2, sprBtnCam2Active, sprBtnCam2Default, index == 2);
        SetTabVisual(btnCam3, sprBtnCam3Active, sprBtnCam3Default, index == 3);
        SetTabVisual(btnCamSecret, sprBtnCamSecretActive, sprBtnCamSecretDefault, index == 4);
    }

    public void EnterTerminal()
    {
        gameObject.SetActive(true);
    }

    // ---------- Керування завданнями (Tasks System) ----------

    public void UpdateTasksHeader()
    {
        if (textTasksHeader != null)
        {
            string shiftStr = currentShift == 4 ? "#04 [ЗАСЕКРЕЧЕНО]" : $"#{currentShift:D2}";
            textTasksHeader.text = $"> РОБОЧИЙ ЛИСТ ОПЕРАТОРА НА ЗМІНУ {shiftStr}:";
        }
    }

    public void InitTasks()
    {
        UpdateTasksUI();
    }

    public void OnTaskToggled()
    {
        UpdateTasksUI();
    }

    public void CompleteTask(int index)
    {
        if (tasksList == null || index < 0 || index >= tasksList.Count) return;
        if (tasksList[index] != null)
        {
            tasksList[index].SetCompleted(true);
        }
        UpdateTasksUI();
    }

    private void CacheTaskSlotPositions()
    {
        if (taskSlotPositions != null || tasksList == null || tasksList.Count == 0) return;

        taskSlotPositions = new Vector2[tasksList.Count];
        for (int i = 0; i < tasksList.Count; i++)
        {
            if (tasksList[i] != null && tasksList[i].transform is RectTransform rt)
            {
                taskSlotPositions[i] = rt.anchoredPosition;
            }
        }
    }

    public void UpdateTasksUI()
    {
        CacheTaskSlotPositions();
        if (TaskManager.Instance != null) TaskManager.Instance.ApplyToTerminal(this);

        if (tasksList == null || tasksList.Count == 0) return;

        int total = 0;
        int completed = 0;
        int slotIndex = 0;
        for (int i = 0; i < tasksList.Count; i++)
        {
            var task = tasksList[i];
            if (task == null || !task.gameObject.activeSelf) continue;

            if (taskSlotPositions != null && slotIndex < taskSlotPositions.Length && task.transform is RectTransform rt)
            {
                rt.anchoredPosition = taskSlotPositions[slotIndex];
            }
            slotIndex++;

            total++;
            if (task.IsCompleted) completed++;
        }

        if (textTasksProgress == null) return;

        ShiftManager sm = ShiftManager.Instance;
        string reason = sm != null && !string.IsNullOrEmpty(sm.ReportBlockReason) ? sm.ReportBlockReason : null;
        bool allDone = total > 0 && completed >= total;
        bool ready = allDone && reason == null;

        string state = ready ? "ГОТОВО ДО ЗВІТУ" : (allDone && reason != null ? reason : "В ПРОЦЕСІ");
        textTasksProgress.text = $"ПРОГРЕС: {completed} / {total} [{state}]";
        textTasksProgress.color = ready
            ? new Color(0.29f, 0.96f, 0.15f, 1f)
            : new Color(1f, 0.75f, 0.15f, 1f);
    }

    /// <summary>
    /// Знімає позначки з усіх завдань на початку нової зміни
    /// </summary>
    public void ResetTasks()
    {
        if (tasksList != null)
        {
            foreach (TaskItemUI t in tasksList)
            {
                if (t != null && t.IsCompleted) t.SetCompleted(false);
            }
        }
        UpdateTasksUI();
    }

    /// <summary>
    /// Блокує кнопку відправки звіту, поки ShiftManager не дозволив (завдання, події, двері)
    /// </summary>
    private void RefreshReportLock()
    {
        ShiftManager sm = ShiftManager.Instance;
        if (sm == null) return;

        bool open = sm.ReportAvailable;
        if (btnSubmitReport != null) btnSubmitReport.interactable = open;
        if (textReportStatus != null)
        {
            textReportStatus.text = open
                ? "> ФОРМА ГОТОВА ДО ВІДПРАВКИ"
                : "> ЗВІТ ЗАБЛОКОВАНО: " + sm.ReportBlockReason;
        }
    }

    public void SubmitReport()
    {
        if (ShiftManager.Instance != null && !ShiftManager.Instance.ReportAvailable)
        {
            Debug.Log("[Report] Заблоковано: " + ShiftManager.Instance.ReportBlockReason);
            return;
        }

        Debug.Log("<color=yellow>[Report]</color> SubmitReport() активовано!");
        if (panelReportResult == null) SetupReportTabReferences();
        if (submitReportCoroutine != null) StopCoroutine(submitReportCoroutine);
        submitReportCoroutine = StartCoroutine(SubmitReportRoutine());
    }

    private IEnumerator SubmitReportRoutine()
    {
        // 1. Активація екрана результату та анімація відправки даних
        if (panelReportResult != null)
        {
            panelReportResult.SetActive(true);
            if (btnReportRetry != null) btnReportRetry.gameObject.SetActive(false);
            if (btnReportConfirm != null) btnReportConfirm.gameObject.SetActive(false);

            if (textReportResultHeader != null)
            {
                textReportResultHeader.text = "> ВСТАНОВЛЕННЯ ЗВ'ЯЗКУ З ГОЛОВНИМ УПРАВЛІННЯМ...";
                textReportResultHeader.color = new Color(0.29f, 0.96f, 0.15f, 1f);
            }
            if (textReportResultDetails != null)
            {
                textReportResultDetails.text = "> ПЕРЕДАЧА СИГНАЛУ ТЕЛЕМЕТРІЇ (ФОРМА № 84-B)\n> БУФЕРИЗАЦІЯ ПАКЕТІВ ДАНИХ...\n> [ ■ ■ ■ ■ ■ ■ □ □ □ □ ]";
                textReportResultDetails.color = new Color(0.29f, 0.96f, 0.15f, 1f);
            }
        }

        if (reportBeepSound != null && Camera.main != null)
        {
            AudioSource.PlayClipAtPoint(reportBeepSound, Camera.main.transform.position, 0.7f);
        }

        yield return new WaitForSeconds(1.2f);

        if (textReportResultDetails != null)
        {
            textReportResultDetails.text = "> ПЕРЕДАЧА СИГНАЛУ ТЕЛЕМЕТРІЇ (ФОРМА № 84-B)\n> ДЕШИФРУВАННЯ ТА ВАЛІДАЦІЯ ШТАБОМ...\n> [ ■ ■ ■ ■ ■ ■ ■ ■ ■ ■ ] 100%";
        }

        yield return new WaitForSeconds(0.8f);

        // 2. Зчитування даних форми
        int selectedSector = (reportSectorSelector != null) ? reportSectorSelector.CurrentSectorIndex : 0;
        bool[] checkedTasks = new bool[6];
        if (reportTasks != null)
        {
            for (int i = 0; i < Mathf.Min(6, reportTasks.Length); i++)
            {
                checkedTasks[i] = (reportTasks[i] != null && reportTasks[i].IsChecked);
            }
        }

        Debug.Log($"<color=#4AF626>[Report]</color> Відправлено звіт на зміні #{currentShift}: Сектор #{selectedSector + 1}. Пункти: {string.Join(", ", checkedTasks)}");

        // 3. Перевірка правильності сектора та завдань
        bool isSectorCorrect = ShiftManager.Instance != null
    ? ShiftManager.Instance.IsReportSectorCorrect(selectedSector)
    : (selectedSector == ExpectedSectorIndex);
        bool areTasksCorrect = CheckTasksValidity(currentShift, checkedTasks);
        bool isValid = isSectorCorrect && areTasksCorrect;

        if (isValid)
        {
            if (reportSuccessSound != null && Camera.main != null)
            {
                AudioSource.PlayClipAtPoint(reportSuccessSound, Camera.main.transform.position, 0.8f);
            }

            if (textReportResultHeader != null)
            {
                textReportResultHeader.text = "● [ЗВІТ ПРИЙНЯТО БЕЗ ЗАУВАЖЕНЬ]";
                textReportResultHeader.color = new Color(0.29f, 0.96f, 0.15f, 1f);
            }
            if (textReportResultDetails != null)
            {
                string sectorName = (reportSectorSelector != null) ? reportSectorSelector.SelectedSectorName : $"Сектор {selectedSector + 1}";
                textReportResultDetails.text = 
                    $"ГОЛОВНЕ УПРАВЛІННЯ ПІДТВЕРДЖУЄ ДАНІ ЗМІНИ #{currentShift:D2}.\n\n" +
                    $"> ОБ'ЄКТ: {sectorName} [ВІРНО]\n" +
                    $"> ТЕЛЕМЕТРІЯ: ВСІ ПАРАМЕТРИ В МЕЖАХ НОРМИ\n" +
                    $"> СТАТУС: ЗМІНУ ОФІЦІЙНО ЗАКРИТО БЕЗ ЗАУВАЖЕНЬ.\n\n" +
                    $"ПРИПИС ДИСПЕТЧЕРА: ЗАЛИШИТИ РОБОЧЕ МІСЦЕ ТА ПРИБУТИ ДО ЖИЛОГО БЛОКУ.";
                textReportResultDetails.color = new Color(0.29f, 0.96f, 0.15f, 1f);
            }
            if (btnReportConfirm != null) btnReportConfirm.gameObject.SetActive(true);
        }
        else
        {
            if (reportErrorSound != null && Camera.main != null)
            {
                AudioSource.PlayClipAtPoint(reportErrorSound, Camera.main.transform.position, 0.8f);
            }

            bool isFired = ShiftManager.Instance != null && ShiftManager.Instance.RegisterWrongReport();

            if (textReportResultHeader != null)
            {
                textReportResultHeader.text = "⚠ [ВІДХИЛЕНО: НЕВІДПОВІДНІСТЬ ДАНИХ]";
                textReportResultHeader.color = new Color(1f, 0.3f, 0.15f, 1f);
            }
            if (textReportResultDetails != null)
            {
                System.Text.StringBuilder errors = new System.Text.StringBuilder();
                errors.AppendLine($"УВАГА! ГОЛОВНИЙ СЕРВЕР ВИЯВИВ РОЗБІЖНОСТІ У ЗВІТІ ЗМІНИ #{currentShift:D2}:");
                errors.AppendLine();

                if (!isSectorCorrect)
                {
                    errors.AppendLine("> [!] ХИБНИЙ СЕКТОР: Вказаний сектор не відповідає поточному наряду штабу.");
                }
                if (!areTasksCorrect)
                {
                    errors.AppendLine("> [!] РОЗБІЖНІСТЬ ЖУРНАЛУ: Перелік відмічених робіт не збігається з телеметрією датчиків.");
                }

                errors.AppendLine();
                errors.AppendLine("> СТАТУС: ЗМІНУ НЕ ЗАКРИТО. ЗАФІКСОВАНО ДИСЦИПЛІНАРНЕ ПОПЕРЕДЖЕННЯ.");
                errors.AppendLine("ПРИПИС: ПЕРЕВІРИТИ ДАНІ МОНІТОРА ТА СФОРМУВАТИ ЗВІТ ЗАНОВО.");

                textReportResultDetails.text = errors.ToString();
                textReportResultDetails.color = new Color(1f, 0.75f, 0.2f, 1f);
            }

            if (isFired)
            {
                if (btnReportRetry != null) btnReportRetry.gameObject.SetActive(false);
                yield return new WaitForSeconds(2.5f);
                RetryReport();
                ExitTerminal();
                ShiftManager.Instance.CompleteFiredEnding();
                yield break;
            }

            if (btnReportRetry != null) btnReportRetry.gameObject.SetActive(true);
        }
    }

    // Індекс сектора у ReportSectorSelector, який відповідає поточній зміні.
    // Припущено, що порядок секторів збігається з TargetRoom: Вітряки, Коридори, Вулиця, Секретна
    private int ExpectedSectorIndex => (int)currentTargetRoom;

    public bool CheckTasksValidity(int shift, bool[] checkedTasks)
    {
        // Якщо в ShiftDefinition заповнені Report Keys, звіряємо з ShiftLog
        if (ShiftManager.Instance != null && ShiftManager.Instance.TryValidateReport(checkedTasks, out bool valid))
            return valid;

        // Запасна перевірка, коли ключів немає
        switch (shift)
        {
            case 1:
                return checkedTasks[0] && checkedTasks[1] && checkedTasks[3];
            case 2:
                return checkedTasks[1] && checkedTasks[2] && checkedTasks[4];
            case 3:
                return checkedTasks[0] && checkedTasks[2] && checkedTasks[5];
            case 4:
                return true; // Секретна зміна (фінал)
            default:
                return true;
        }
    }

    public void ConfirmReportAndAdvance()
    {
        RetryReport();

        if (ShiftManager.Instance != null) ShiftManager.Instance.FinishShiftAndAdvance();
        else SetShift(currentShift + 1);

        ExitTerminal();
    }
    public void RetryReport()
    {
        if (panelReportResult != null)
        {
            panelReportResult.SetActive(false);
        }
    }

    public void ExitTerminal()
    {
        if (WorkstationChair.Instance != null)
        {
            WorkstationChair.Instance.ExitMainTerminal();
        }
        else
        {
            gameObject.SetActive(false);
            if (PlayerControlLock.Instance != null)
            {
                PlayerControlLock.Instance.Unlock(this);
            }
        }
    }
}