using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Меню паузи на клавішу ESC (дизайн за макетом Figma: 4 кнопки зліва в рамці).
/// Інтегрується з PlayerControlLock, MonitorUIController та Time.timeScale.
/// </summary>
public class PauseMenuController : MonoBehaviour
{
    public static PauseMenuController Instance { get; private set; }

    [Header("Панелі")]
    [SerializeField] private GameObject pauseRoot;
    [SerializeField] private GameObject buttonsContainer;
    [SerializeField] private GameObject settingsPanel;

    [Header("Кнопки головного списку")]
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
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField] private AudioClip buttonClickSound;

    private const string PrefVolume = "Settings_MasterVolume";
    private const string PrefSensitivity = "Settings_MouseSensitivity";

    public bool IsPaused { get; private set; }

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

        BindButtons();
        LoadSavedSettings();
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

    public void Pause()
    {
        if (IsPaused) return;
        IsPaused = true;

        if (pauseRoot != null) pauseRoot.SetActive(true);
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
        if (buttonsContainer != null) buttonsContainer.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);
    }

    public void CloseSettings()
    {
        PlayClick();
        PlayerPrefs.Save();
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (buttonsContainer != null) buttonsContainer.SetActive(true);
    }

    public void GoToMainMenu()
    {
        PlayClick();
        SaveProgress();
        IsPaused = false;
        Time.timeScale = 1f;

        if (PlayerControlLock.Instance != null)
        {
            PlayerControlLock.Instance.Unlock(this);
        }

        if (!string.IsNullOrEmpty(mainMenuSceneName) && Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
        {
            SceneManager.LoadScene(mainMenuSceneName);
        }
        else
        {
            Debug.LogWarning($"[PauseMenu] Сцена '{mainMenuSceneName}' ще не додана в Build Settings.");
        }
    }

    public void SaveAndQuit()
    {
        PlayClick();
        SaveProgress();
        Time.timeScale = 1f;

        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private void SaveProgress()
    {
        if (ShiftManager.Instance != null)
        {
            PlayerPrefs.SetInt("Saved_Shift", ShiftManager.Instance.CurrentShift);
        }
        PlayerPrefs.Save();
    }

    private void BindButtons()
    {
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
