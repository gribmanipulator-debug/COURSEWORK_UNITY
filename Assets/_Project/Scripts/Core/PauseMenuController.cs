using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Керує Головним меню та Меню паузи (ESC) за макетами Figma.
/// Головне меню: [ПОЧАТИ ЗМІНУ], [НАЛАШТУВАННЯ], [ЗБЕРЕГТИ ТА ВИЙТИ].
/// Пауза: [ПРОДОВЖИТИ ЗМІНУ], [НАЛАШТУВАННЯ], [ГОЛОВНЕ МЕНЮ], [ЗБЕРЕГТИ ТА ВИЙТИ].
/// Зберігає прогрес при виході в головне меню або закритті гри через GameSaveSystem.
/// </summary>
public class PauseMenuController : MonoBehaviour
{
    public static PauseMenuController Instance { get; private set; }

    [Header("Панелі")]
    [SerializeField] private GameObject pauseRoot;
    [Tooltip("Контейнер кнопок паузи (4 кнопки)")]
    [SerializeField] private GameObject buttonsContainer;
    [Tooltip("Контейнер кнопок головного меню (3 кнопки). Якщо порожньо — використовується buttonsContainer")]
    [SerializeField] private GameObject mainMenuButtonsContainer;
    [SerializeField] private GameObject settingsPanel;

    [Header("Кнопки головного меню (3 без збереження, 4 зі збереженням)")]
    [SerializeField] private Button btnStartShift;
    [SerializeField] private Button btnContinueShift;
    [SerializeField] private Button btnMainMenuSettings;
    [SerializeField] private Button btnMainMenuSaveQuit;

    [Header("Кнопки паузи (4 кнопки)")]
    [SerializeField] private Button btnResume;
    [SerializeField] private Button btnSettings;
    [SerializeField] private Button btnMainMenu;
    [SerializeField] private Button btnSaveAndQuit;

    [Header("Налаштування (опціонально)")]
    [SerializeField] private Slider sliderVolume;
    [SerializeField] private TextMeshProUGUI textVolumeValue;
    [SerializeField] private Slider sliderSensitivity;
    [SerializeField] private TextMeshProUGUI textSensitivityValue;
    [SerializeField] private Button btnSettingsBack;

    [Header("Параметри")]
    [Tooltip("Якщо false — головне меню відкривається прямо в цій сцені поверх орбітальної камери (рекомендовано)")]
    [SerializeField] private bool loadSeparateMainMenuScene = false;
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [Tooltip("Показувати головне меню одразу при старті сцени (якщо немає IntroCutsceneController)")]
    [SerializeField] private bool showMainMenuOnStart = false;
    [SerializeField] private AudioClip buttonClickSound;

    private const string PrefVolume = "Settings_MasterVolume";
    private const string PrefSensitivity = "Settings_MouseSensitivity";

    public bool IsPaused { get; private set; }
    public bool IsInMainMenu { get; private set; }

    private bool hasStartedGame;
    private bool settingsOpenedFromMainMenu;
    private bool monitorWasOpenLastFrame;
    private PlayerLook cachedPlayerLook;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (pauseRoot != null) pauseRoot.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (mainMenuButtonsContainer != null) mainMenuButtonsContainer.SetActive(false);

        BindButtons();
        LoadSavedSettings();
        if (RunState.Restarting) hasStartedGame = true;
    }

    private void Start()
    {
        if (showMainMenuOnStart && !hasStartedGame)
        {
            OpenMainMenu();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (IsPaused) Time.timeScale = 1f;
    }

    private void Update()
    {
        bool monitorOpenNow = (MonitorUIController.Instance != null && MonitorUIController.Instance.IsOpen)
            || ArmoredDoorKeypad.IsAnyActive;

        // Якщо цього кадру монітор або кодовий замок був відкритий і щойно закрився по ESC — не відкриваємо паузу одразу
        bool suppressThisFrame = monitorOpenNow || monitorWasOpenLastFrame;
        monitorWasOpenLastFrame = monitorOpenNow;

        if (suppressThisFrame) return;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (IsPaused && settingsPanel != null && settingsPanel.activeSelf)
            {
                CloseSettings();
            }
            else if (IsInMainMenu)
            {
                // У головному меню ESC не знімає паузу
                return;
            }
            else
            {
                TogglePause();
            }
        }
    }

    public void TogglePause()
    {
        if (IsPaused) Resume();
        else Pause();
    }

    /// <summary>
    /// Відкриває головне меню (3 кнопки: [ПОЧАТИ ЗМІНУ], [НАЛАШТУВАННЯ], [ЗБЕРЕГТИ ТА ВИЙТИ]).
    /// </summary>
    public void OpenMainMenu()
    {
        IsPaused = true;
        IsInMainMenu = true;

        if (pauseRoot != null) pauseRoot.SetActive(true);
        if (settingsPanel != null) settingsPanel.SetActive(false);

        UpdateMainMenuButtonsVisibility();

        bool hasDedicatedMainMenu = mainMenuButtonsContainer != null;
        if (mainMenuButtonsContainer != null) mainMenuButtonsContainer.SetActive(true);
        if (buttonsContainer != null) buttonsContainer.SetActive(!hasDedicatedMainMenu);

        Time.timeScale = 0f;

        if (PlayerControlLock.Instance != null)
        {
            PlayerControlLock.Instance.Lock(this, true);
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    /// <summary>
    /// Викликається кнопкою [НОВА ЗМІНА] у головному меню.
    /// Очищає старе збереження, починає 1-шу зміну та запускає інтро-кат-сцену.
    /// </summary>
    public void StartNewShiftFromMainMenu()
    {
        PlayClick();

        bool hadSave = GameSaveSystem.HasSave;
        GameSaveSystem.ClearSave();

        if (PlayerStress.Instance != null)
        {
            PlayerStress.Instance.SetStress(0f);
        }

        if (ShiftManager.Instance != null && (hadSave || ShiftManager.Instance.CurrentShift != 1))
        {
            ShiftManager.Instance.BeginShift(1);
        }

        EnterGameplayFromMenu(skipIntroCutscene: false);
    }

    /// <summary>
    /// Викликається кнопкою [ПРОДОВЖИТИ ЗМІНУ] у головному меню (видима лише за наявності збереження).
    /// Завантажує збереження та повертає гравця одразу в гру.
    /// </summary>
    public void ContinueShiftFromMainMenu()
    {
        PlayClick();

        bool hadSave = GameSaveSystem.HasSave;
        if (hadSave)
        {
            GameSaveSystem.LoadIntoScene(restorePlayerPosition: true);
        }

        EnterGameplayFromMenu(skipIntroCutscene: hadSave);
    }

    /// <summary>
    /// Залишено для зворотної сумісності: якщо є збереження — продовжує, інакше починає нову.
    /// </summary>
    public void StartShiftFromMainMenu()
    {
        if (GameSaveSystem.HasSave) ContinueShiftFromMainMenu();
        else StartNewShiftFromMainMenu();
    }

    private void EnterGameplayFromMenu(bool skipIntroCutscene)
    {
        hasStartedGame = true;
        IsInMainMenu = false;
        IsPaused = false;

        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (mainMenuButtonsContainer != null) mainMenuButtonsContainer.SetActive(false);
        if (buttonsContainer != null) buttonsContainer.SetActive(false);
        if (pauseRoot != null) pauseRoot.SetActive(false);

        Time.timeScale = 1f;

        if (PlayerControlLock.Instance != null)
        {
            PlayerControlLock.Instance.Unlock(this);
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        IntroCutsceneController cutscene = FindFirstObjectByType<IntroCutsceneController>();
        if (cutscene != null)
        {
            if (skipIntroCutscene && ShiftTransitionUI.Instance != null)
            {
                ShiftTransitionUI.Instance.SuppressNextCutsceneTitle();
            }

            cutscene.BeginCutsceneFromMenu();
            if (skipIntroCutscene)
            {
                cutscene.SkipCutscene();
            }
        }
    }

    public void Pause()
    {
        if (IsPaused) return;

        // Якщо гру ще не почали — відкриваємо головне меню (для сумісності з IntroCutsceneController)
        if (!hasStartedGame && mainMenuButtonsContainer != null)
        {
            OpenMainMenu();
            return;
        }

        IsPaused = true;
        IsInMainMenu = false;

        if (pauseRoot != null) pauseRoot.SetActive(true);
        if (mainMenuButtonsContainer != null) mainMenuButtonsContainer.SetActive(false);
        if (buttonsContainer != null) buttonsContainer.SetActive(true);
        if (settingsPanel != null) settingsPanel.SetActive(false);

        Time.timeScale = 0f;

        if (PlayerControlLock.Instance != null)
        {
            PlayerControlLock.Instance.Lock(this, true);
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    public void Resume()
    {
        if (!IsPaused) return;

        if (IsInMainMenu)
        {
            StartShiftFromMainMenu();
            return;
        }

        PlayClick();
        IsPaused = false;

        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (pauseRoot != null) pauseRoot.SetActive(false);

        Time.timeScale = 1f;

        if (PlayerControlLock.Instance != null)
        {
            PlayerControlLock.Instance.Unlock(this);
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    public void OpenSettings()
    {
        PlayClick();
        settingsOpenedFromMainMenu = IsInMainMenu;

        if (buttonsContainer != null) buttonsContainer.SetActive(false);
        if (mainMenuButtonsContainer != null) mainMenuButtonsContainer.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);
    }

    public void CloseSettings()
    {
        PlayClick();
        PlayerPrefs.Save();
        if (settingsPanel != null) settingsPanel.SetActive(false);

        if (settingsOpenedFromMainMenu && mainMenuButtonsContainer != null)
        {
            mainMenuButtonsContainer.SetActive(true);
        }
        else if (buttonsContainer != null)
        {
            buttonsContainer.SetActive(true);
        }
    }

    public void GoToMainMenu()
    {
        PlayClick();
        SaveProgress();

        if (loadSeparateMainMenuScene && !string.IsNullOrEmpty(mainMenuSceneName) && Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
        {
            IsPaused = false;
            IsInMainMenu = false;
            Time.timeScale = 1f;

            if (PlayerControlLock.Instance != null)
            {
                PlayerControlLock.Instance.Unlock(this);
            }

            SceneManager.LoadScene(mainMenuSceneName);
            return;
        }

        // Повернення в головне меню всередині поточної сцени поверх камери кат-сцени
        OpenMainMenu();

        IntroCutsceneController cutscene = FindFirstObjectByType<IntroCutsceneController>();
        if (cutscene != null)
        {
            cutscene.EnterMenuBackgroundMode();
        }
    }

    public void SaveAndQuit()
    {
        PlayClick();
        if (hasStartedGame)
        {
            SaveProgress();
        }
        Time.timeScale = 1f;

        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private void UpdateMainMenuButtonsVisibility()
    {
        if (btnContinueShift != null)
        {
            btnContinueShift.gameObject.SetActive(GameSaveSystem.HasSave);
        }
    }

    private void SaveProgress()
    {
        GameSaveSystem.SaveCurrentGame();
    }

    private void BindButtons()
    {
        // Головне меню
        if (btnStartShift != null)
        {
            btnStartShift.onClick.RemoveListener(StartNewShiftFromMainMenu);
            btnStartShift.onClick.AddListener(StartNewShiftFromMainMenu);
        }
        if (btnContinueShift != null)
        {
            btnContinueShift.onClick.RemoveListener(ContinueShiftFromMainMenu);
            btnContinueShift.onClick.AddListener(ContinueShiftFromMainMenu);
        }
        if (btnMainMenuSettings != null)
        {
            btnMainMenuSettings.onClick.RemoveListener(OpenSettings);
            btnMainMenuSettings.onClick.AddListener(OpenSettings);
        }
        if (btnMainMenuSaveQuit != null)
        {
            btnMainMenuSaveQuit.onClick.RemoveListener(SaveAndQuit);
            btnMainMenuSaveQuit.onClick.AddListener(SaveAndQuit);
        }

        // Меню паузи
        if (btnResume != null)
        {
            btnResume.onClick.RemoveListener(Resume);
            btnResume.onClick.AddListener(Resume);
        }
        if (btnSettings != null)
        {
            btnSettings.onClick.RemoveListener(OpenSettings);
            btnSettings.onClick.AddListener(OpenSettings);
        }
        if (btnMainMenu != null)
        {
            btnMainMenu.onClick.RemoveListener(GoToMainMenu);
            btnMainMenu.onClick.AddListener(GoToMainMenu);
        }
        if (btnSaveAndQuit != null)
        {
            btnSaveAndQuit.onClick.RemoveListener(SaveAndQuit);
            btnSaveAndQuit.onClick.AddListener(SaveAndQuit);
        }
        if (btnSettingsBack != null)
        {
            btnSettingsBack.onClick.RemoveListener(CloseSettings);
            btnSettingsBack.onClick.AddListener(CloseSettings);
        }

        if (sliderVolume != null)
        {
            sliderVolume.onValueChanged.RemoveListener(OnVolumeChanged);
            sliderVolume.onValueChanged.AddListener(OnVolumeChanged);
        }
        if (sliderSensitivity != null)
        {
            sliderSensitivity.onValueChanged.RemoveListener(OnSensitivityChanged);
            sliderSensitivity.onValueChanged.AddListener(OnSensitivityChanged);
        }
    }

    private void LoadSavedSettings()
    {
        float vol = PlayerPrefs.GetFloat(PrefVolume, 1f);
        AudioListener.volume = vol;
        if (sliderVolume != null) sliderVolume.SetValueWithoutNotify(vol);
        UpdateVolumeText(vol);

        cachedPlayerLook = FindFirstObjectByType<PlayerLook>();
        float defaultSens = cachedPlayerLook != null ? cachedPlayerLook.MouseSensitivity : 0.15f;
        float sens = PlayerPrefs.GetFloat(PrefSensitivity, defaultSens);
        if (cachedPlayerLook != null) cachedPlayerLook.MouseSensitivity = sens;
        if (sliderSensitivity != null) sliderSensitivity.SetValueWithoutNotify(sens);
        UpdateSensitivityText(sens);
    }

    private void OnVolumeChanged(float value)
    {
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(PrefVolume, value);
        UpdateVolumeText(value);
    }

    private void OnSensitivityChanged(float value)
    {
        if (cachedPlayerLook == null) cachedPlayerLook = FindFirstObjectByType<PlayerLook>();
        if (cachedPlayerLook != null) cachedPlayerLook.MouseSensitivity = value;
        PlayerPrefs.SetFloat(PrefSensitivity, value);
        UpdateSensitivityText(value);
    }

    private void UpdateVolumeText(float value)
    {
        if (textVolumeValue != null) textVolumeValue.text = $"{Mathf.RoundToInt(value * 100f)}%";
    }

    private void UpdateSensitivityText(float value)
    {
        if (textSensitivityValue != null) textSensitivityValue.text = $"{value:F2}";
    }

    private void PlayClick()
    {
        if (buttonClickSound != null && Camera.main != null)
        {
            AudioSource.PlayClipAtPoint(buttonClickSound, Camera.main.transform.position, 0.7f);
        }
    }
}
