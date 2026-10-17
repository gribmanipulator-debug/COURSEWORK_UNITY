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

    [Header("Кнопки вкладок (Buttons)")]
    public Image btnSignals;
    public Image btnCameras;
    public Image btnTasks;
    public Image btnReport;

    [Header("Спрайти станів кнопок вкладок (Default та Active)")]
    public Sprite sprBtnSignalsDefault, sprBtnSignalsActive;
    public Sprite sprBtnCamerasDefault, sprBtnCamerasActive;
    public Sprite sprBtnTasksDefault, sprBtnTasksActive;
    public Sprite sprBtnReportDefault, sprBtnReportActive;

    [Header("Поточна зміна (Shift 1, 2, 3, 4)")]
    [Range(1, 4)]
    public int currentShift = 1;
    public TargetRoom currentTargetRoom = TargetRoom.Windmills;

    [Header("Окремі об'єкти каналів у Hierarchy (Опціонально)")]
    public GameObject channelObjectShift1; // Об'єкт для Каналу 1
    public GameObject channelObjectShift2; // Об'єкт для Каналу 2
    public GameObject channelObjectShift3; // Об'єкт для Каналу 3
    public GameObject channelObjectShiftSecret; // Об'єкт для Секретного каналу

    [Header("Канал сигналу (Channel Bar)")]
    public Image channelBarImage;
    public Sprite sprCh1Default, sprCh1Active;
    public Sprite sprCh2Default, sprCh2Active;
    public Sprite sprCh3Default, sprCh3Active;
    public Sprite sprSecretDefault, sprSecretActive;

    [Header("Вибір каналу (Dropdown / Список)")]
    public GameObject channelDropdownPanel; // Спливаюча панель списку каналів
    public TMP_Dropdown channelDropdown;   // Або стандартний компонент TMP Dropdown

    [Header("Дешифрований код дверей (Code Decryption)")]
    public Image codeDisplayImage;
    public Sprite sprCodeDefault; // * * * *
    public Sprite sprCodeWindmills;
    public Sprite sprCodeCorridors;
    public Sprite sprCodeStreet;
    public Sprite sprCodeSecret;

    [Header("Генерація 3-буквеного коду дверей")]
    [Tooltip("Використовувати кирилицю (А, Б, В...) чи латиницю (A, B, C...)")]
    public bool useCyrillicAlphabet = true;
    public TextMeshProUGUI textDecryptedCode; // Текстовий об'єкт для коду на екрані (наприклад 'А  Б  В')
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
    public float toleranceFrequency = 3.5f;
    [Tooltip("Допустима похибка підсилення (dB)")]
    public float toleranceGain = 6.0f;
    [Tooltip("Допустима похибка фази (градуси)")]
    public float tolerancePhase = 35f;
    [Tooltip("Магнітне притягування хвилі при близькому налаштуванні")]
    public bool enableMagneticSnap = true;

    [Header("Камери")]
    public RawImage cameraDisplay;
    public RenderTexture[] cameraFeeds;
    public TextMeshProUGUI textCameraName;    // Текст назви камери (наприклад: '● КАМЕРА 0 // ВУЗОЛ')

    [Header("Назви камер")]
    public string[] cameraTitles = new string[]
    {
        "● КАМЕРА 0 // ВУЗОЛ",
        "● КАМЕРА 1 // ВІТРЯКИ",
        "● КАМЕРА 2 // КОРИДОРИ",
        "● КАМЕРА 3 // МІСТО",
        "● КАМЕРА ? // СЕКРЕТНА"
    };

    [Header("Цільові параметри поточної передачі HQ")]
    public float targetFrequency = 44.1f;
    public float targetGain = 25f;
    public float targetPhase = 180f;

    public TextMeshProUGUI textDoorLocation;
    public GameObject unlockedDoorAlertPanel;

    private static readonly char[] CyrillicLetters = { 'А', 'Б', 'В', 'Г', 'Д', 'Е', 'Ж', 'К', 'Л', 'М', 'Н', 'П', 'Р', 'С', 'Т', 'У', 'Ф', 'Х', 'Ц', 'Ч', 'Ш' };
    private static readonly char[] LatinLetters = { 'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'K', 'L', 'M', 'N', 'P', 'R', 'S', 'T', 'U', 'V', 'W', 'X', 'Y', 'Z' };

    private bool isPlayerUsingTerminal = false;
    private bool isMatched = false;

    private void Awake()
    {
        Instance = this;
    }

    private void OnEnable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (PlayerControlLock.Instance != null)
        {
            PlayerControlLock.Instance.Lock(this, true);
        }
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

        // 2. Автоматично чіпляємо слухачі на повзунки
        if (sliderFrequency != null) sliderFrequency.onValueChanged.AddListener(_ => OnSlidersChanged());
        if (sliderGain != null) sliderGain.onValueChanged.AddListener(_ => OnSlidersChanged());
        if (sliderPhase != null) sliderPhase.onValueChanged.AddListener(_ => OnSlidersChanged());

        // 3. Якщо призначено Dropdown - підключаємо його
        if (channelDropdown != null)
        {
            channelDropdown.onValueChanged.AddListener(SelectChannel);
        }

        ApplyRoomSettings();
        SwitchCamera(0);
        OpenTab("signals");
    }

    private void SetupNavButton(Image btnImg, UnityEngine.Events.UnityAction action)
    {
        if (btnImg == null) return;
        btnImg.color = Color.white; // Завжди чистий білий колір без затемнення

        // Вимикаємо блокування кліків дочірнім текстом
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
        if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // Магнітне автопритягування хвилі при близькому зведенні
        if (isMatched && enableMagneticSnap && wavePlayer != null)
        {
            wavePlayer.frequency = Mathf.Lerp(wavePlayer.frequency, targetFrequency, Time.deltaTime * 8f);
            wavePlayer.amplitude = Mathf.Lerp(wavePlayer.amplitude, targetGain, Time.deltaTime * 8f);
            wavePlayer.phase = Mathf.Lerp(wavePlayer.phase, targetPhase, Time.deltaTime * 8f);
        }

        if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.Escape))
        {
            ExitTerminal();
        }
    }

    public void OpenSignalsTab() => OpenTab("signals");
    public void OpenCamerasTab() => OpenTab("cameras");
    public void OpenTasksTab() => OpenTab("tasks");
    public void OpenReportTab() => OpenTab("report");

    public void OpenTab(string tabName)
    {
        if (panelSignals != null) panelSignals.SetActive(false);
        if (panelCameras != null) panelCameras.SetActive(false);
        if (panelTasks != null) panelTasks.SetActive(false);
        if (panelReport != null) panelReport.SetActive(false);

        // Скидаємо всі кнопки на дефолтні спрайти
        SetTabVisual(btnSignals, sprBtnSignalsDefault, false);
        SetTabVisual(btnCameras, sprBtnCamerasDefault, false);
        SetTabVisual(btnTasks, sprBtnTasksDefault, false);
        SetTabVisual(btnReport, sprBtnReportDefault, false);

        switch (tabName.ToLower())
        {
            case "signals":
                if (panelSignals != null) panelSignals.SetActive(true);
                SetTabVisual(btnSignals, sprBtnSignalsActive, true);
                break;
            case "cameras":
                if (panelCameras != null) panelCameras.SetActive(true);
                SetTabVisual(btnCameras, sprBtnCamerasActive, true);
                break;
            case "tasks":
                if (panelTasks != null) panelTasks.SetActive(true);
                SetTabVisual(btnTasks, sprBtnTasksActive, true);
                break;
            case "report":
                if (panelReport != null) panelReport.SetActive(true);
                SetTabVisual(btnReport, sprBtnReportActive, true);
                break;
        }
    }

    private void SetTabVisual(Image btnImage, Sprite activeOrDefSprite, bool isActive)
    {
        if (btnImage == null) return;
        btnImage.color = Color.white; // Завжди яскравий колір
        if (activeOrDefSprite != null)
        {
            btnImage.sprite = activeOrDefSprite;
        }
    }

    /// <summary>
    /// Відкрити / закрити список каналів
    /// </summary>
    public void ToggleChannelDropdown()
    {
        if (channelDropdownPanel != null)
        {
            channelDropdownPanel.SetActive(!channelDropdownPanel.activeSelf);
        }
    }

    /// <summary>
    /// Вибір каналу за індексом (0 - Вітряки, 1 - Коридори, 2 - Місто, 3 - Секретна)
    /// </summary>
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

    public void GenerateNewDoorCode()
    {
        char[] alphabet = useCyrillicAlphabet ? CyrillicLetters : LatinLetters;
        char c1 = alphabet[Random.Range(0, alphabet.Length)];
        char c2 = alphabet[Random.Range(0, alphabet.Length)];
        char c3 = alphabet[Random.Range(0, alphabet.Length)];
        CurrentDoorCode = $"{c1} {c2} {c3}";
        Debug.Log($"[ECHO-OS] Згенеровано новий код доступу для {currentTargetRoom}: {CurrentDoorCode} (Чистий код: {CleanDoorCode})");
    }

    public void SetTargetRoom(TargetRoom room)
    {
        currentTargetRoom = room;
        ApplyRoomSettings();
    }

    public void SetShift(int shift)
    {
        currentShift = Mathf.Clamp(shift, 1, 4);
        switch (currentShift)
        {
            case 1: currentTargetRoom = TargetRoom.Windmills; break;
            case 2: currentTargetRoom = TargetRoom.Corridors; break;
            case 3: currentTargetRoom = TargetRoom.Street; break;
            case 4: currentTargetRoom = TargetRoom.Secret; break;
        }
        ApplyRoomSettings();
    }

    public void ApplyRoomSettings()
    {
        GenerateNewDoorCode();

        // Якщо в Hierarchy створені окремі об'єкти під кожен канал - вмикаємо потрібний
        if (channelObjectShift1 != null) channelObjectShift1.SetActive(currentTargetRoom == TargetRoom.Windmills);
        if (channelObjectShift2 != null) channelObjectShift2.SetActive(currentTargetRoom == TargetRoom.Corridors);
        if (channelObjectShift3 != null) channelObjectShift3.SetActive(currentTargetRoom == TargetRoom.Street);
        if (channelObjectShiftSecret != null) channelObjectShiftSecret.SetActive(currentTargetRoom == TargetRoom.Secret);

        switch (currentTargetRoom)
        {
            case TargetRoom.Windmills:
                targetFrequency = 44.1f;
                targetGain = 25f;
                targetPhase = 180f;
                if (channelBarImage != null && sprCh1Default != null) channelBarImage.sprite = sprCh1Default;
                break;
            case TargetRoom.Corridors:
                targetFrequency = 62.5f;
                targetGain = 35f;
                targetPhase = 90f;
                if (channelBarImage != null && sprCh2Default != null) channelBarImage.sprite = sprCh2Default;
                break;
            case TargetRoom.Street:
                targetFrequency = 88.0f;
                targetGain = 40f;
                targetPhase = 270f;
                if (channelBarImage != null && sprCh3Default != null) channelBarImage.sprite = sprCh3Default;
                break;
            case TargetRoom.Secret:
                targetFrequency = 13.3f;
                targetGain = 50f;
                targetPhase = 0f;
                if (channelBarImage != null && sprSecretDefault != null) channelBarImage.sprite = sprSecretDefault;
                break;
        }

        if (waveTarget != null)
        {
            waveTarget.frequency = targetFrequency;
            waveTarget.amplitude = targetGain;
            waveTarget.phase = targetPhase;
        }

        OnSlidersChanged();
    }

    /// <summary>
    /// Оновлення показників частот зі слайдерів з урахуванням похибки та автоналаштування
    /// </summary>
    public void OnSlidersChanged()
    {
        if (sliderFrequency == null || sliderGain == null || sliderPhase == null) return;

        // Перевірка з урахуванням допустимої похибки (tolerance)
        bool freqNear = Mathf.Abs(sliderFrequency.value - targetFrequency) <= toleranceFrequency;
        bool gainNear = Mathf.Abs(sliderGain.value - targetGain) <= toleranceGain;
        bool phaseNear = Mathf.Abs(sliderPhase.value - targetPhase) <= tolerancePhase;

        isMatched = freqNear && gainNear && phaseNear;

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

        // Оновлюємо смугу каналу
        if (channelBarImage != null)
        {
            switch (currentTargetRoom)
            {
                case TargetRoom.Windmills:
                    channelBarImage.sprite = isMatched && sprCh1Active != null ? sprCh1Active : sprCh1Default;
                    break;
                case TargetRoom.Corridors:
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

        // Оновлюємо картинку та текст дешифратора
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

        if (textDecryptedCode != null)
        {
            // Поки не розшифровано - залишаємо порожнім (на картинці вже намальовані зірочки)
            // Коли частоти збіглися - показуємо розшифровані 3 букви!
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
        if (cameraFeeds != null && index >= 0 && index < cameraFeeds.Length && cameraDisplay != null)
        {
            cameraDisplay.texture = cameraFeeds[index];
        }

        if (textCameraName != null && cameraTitles != null && index >= 0 && index < cameraTitles.Length)
        {
            textCameraName.text = cameraTitles[index];
        }
    }

    public void EnterTerminal()
    {
        isPlayerUsingTerminal = true;
        gameObject.SetActive(true);
    }

    public void ExitTerminal()
    {
        isPlayerUsingTerminal = false;
        gameObject.SetActive(false);

        if (WorkstationChair.Instance != null)
        {
            WorkstationChair.Instance.ExitMainTerminal();
        }
    }
}