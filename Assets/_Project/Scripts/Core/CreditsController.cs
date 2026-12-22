using System;
using System.Collections;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Автоматично запускає фінальні титри з музикою після будь-якої кінцівки гри
/// (оператора або ангела) та плавно повертає у початкове меню.
/// Працює автономно, без зміни існуючих файлів гри.
/// </summary>
public class CreditsController : MonoBehaviour
{
    public static CreditsController Instance { get; private set; }

    [Header("Тривалість та музика")]
    [SerializeField] private float delayAfterEndingText = 2.0f;
    [SerializeField] private float fadeInDuration = 1.2f;
    [SerializeField] private float creditsDuration = 60f;
    [SerializeField] private float fadeOutDuration = 1.5f;
    [Range(0f, 1f)]
    [SerializeField] private float musicVolume = 0.5f;
    [SerializeField] private string mainMenuSceneName = "Hub";

    private enum EndingKind
    {
        Operator,
        Angel,
        Fired
    }

    private ShiftManager subscribedShiftManager;
    private EndingController trackedEndingController;
    private FieldInfo endingPlayingField;
    private bool wasEndingPlaying;

    private AudioSource musicSource;
    private AudioClip creditsMusicClip;

    private Canvas creditsCanvas;
    private CanvasGroup overlayGroup;
    private CanvasGroup textGroup;
    private RectTransform creditsTextRt;
    private TMP_Text creditsText;
    private TMP_Text hintText;

    private bool isPlayingCredits;
    private Coroutine creditsRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureAutoInstance()
    {
        if (Instance == null && FindFirstObjectByType<CreditsController>() == null)
        {
            GameObject go = new GameObject("CreditsController");
            go.AddComponent<CreditsController>();
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        creditsMusicClip = Resources.Load<AudioClip>("Audio/music_credits");
        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.clip = creditsMusicClip;
        musicSource.loop = false;
        musicSource.playOnAwake = false;
        musicSource.spatialBlend = 0f;
        musicSource.volume = 0f;

        endingPlayingField = typeof(EndingController).GetField("playing", BindingFlags.NonPublic | BindingFlags.Instance);

        CreateCreditsUI();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        BindShiftManager();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        UnbindShiftManager();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        BindShiftManager();
    }

    private void Update()
    {
        if (subscribedShiftManager == null)
        {
            BindShiftManager();
        }

        if (trackedEndingController == null)
        {
            trackedEndingController = FindFirstObjectByType<EndingController>();
            wasEndingPlaying = false;
        }

        if (trackedEndingController != null && endingPlayingField != null && !isPlayingCredits)
        {
            object val = endingPlayingField.GetValue(trackedEndingController);
            bool endingPlayingNow = val is bool b && b;
            if (!wasEndingPlaying && endingPlayingNow)
            {
                EndingKind kind = DetectEndingKindFromUI();
                creditsRoutine = StartCoroutine(CreditsSequenceRoutine(kind));
            }
            wasEndingPlaying = endingPlayingNow;
        }
    }

    private void BindShiftManager()
    {
        if (subscribedShiftManager != null) return;

        ShiftManager sm = FindFirstObjectByType<ShiftManager>();
        if (sm == null) return;

        subscribedShiftManager = sm;
        subscribedShiftManager.OnAllShiftsFinished += HandleAllShiftsFinished;
        subscribedShiftManager.OnFiredEnding += HandleFiredEnding;
    }

    private void UnbindShiftManager()
    {
        if (subscribedShiftManager == null) return;

        subscribedShiftManager.OnAllShiftsFinished -= HandleAllShiftsFinished;
        subscribedShiftManager.OnFiredEnding -= HandleFiredEnding;
        subscribedShiftManager = null;
    }

    private void HandleAllShiftsFinished()
    {
        if (isPlayingCredits) return;

        bool helped = !RunState.AngelReported
            && RunState.AngelHelpCount >= 1
            && ArmoredDoorController.IsDoorOpenNow("Dreamcore");
        creditsRoutine = StartCoroutine(CreditsSequenceRoutine(helped ? EndingKind.Angel : EndingKind.Operator));
    }

    private void HandleFiredEnding()
    {
        if (isPlayingCredits) return;
        creditsRoutine = StartCoroutine(CreditsSequenceRoutine(EndingKind.Fired));
    }

    private static EndingKind DetectEndingKindFromUI(EndingKind fallback = EndingKind.Operator)
    {
        if (ShiftTransitionUI.Instance != null)
        {
            TMP_Text tmp = ShiftTransitionUI.Instance.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null && !string.IsNullOrEmpty(tmp.text))
            {
                if (tmp.text.Contains("ЗВІЛЬНЕНО")) return EndingKind.Fired;
                if (tmp.text.Contains("ВІДЧИНЕНИМИ")) return EndingKind.Angel;
                if (tmp.text.Contains("ЗАВЕРШЕНО")) return EndingKind.Operator;
            }
        }
        return fallback;
    }

    private IEnumerator CreditsSequenceRoutine(EndingKind initialKind)
    {
        isPlayingCredits = true;

        // 1. Чекаємо, поки EndingController запустить ShiftTransitionUI (до 1.0 с)
        float waitStart = 0f;
        while (waitStart < 1.0f && (ShiftTransitionUI.Instance == null || !ShiftTransitionUI.Instance.IsPlaying))
        {
            waitStart += Time.unscaledDeltaTime;
            yield return null;
        }

        // Чекаємо, поки текст кінцівки повністю додрукується
        while (ShiftTransitionUI.Instance != null && ShiftTransitionUI.Instance.IsPlaying)
        {
            yield return null;
        }

        EndingKind endingKind = DetectEndingKindFromUI(initialKind);

        // Пауза, щоб гравець спокійно дочитав текст кінцівки
        if (delayAfterEndingText > 0f)
        {
            yield return new WaitForSecondsRealtime(delayAfterEndingText);
        }

        // 2. Вмикаємо Canvas (прозорим) і рахуємо висоту тексту
        creditsCanvas.gameObject.SetActive(true);
        overlayGroup.alpha = 0f;
        textGroup.alpha = 0f;

        TMP_FontAsset font = FindGameFont();
        if (font != null)
        {
            creditsText.font = font;
            if (hintText != null) hintText.font = font;
        }

        creditsText.text = BuildCreditsContent(endingKind);
        creditsText.ForceMeshUpdate();

        float textHeight = Mathf.Max(1400f, creditsText.preferredHeight + 120f);
        creditsTextRt.sizeDelta = new Vector2(1200f, textHeight);

        float startY = -40f;
        float endY = 1080f + textHeight + 80f;
        creditsTextRt.anchoredPosition = new Vector2(0f, startY);

        // 3. Зупиняємо всі фонові звуки сцени та запускаємо фінальну музику титрів
        MuteAllOtherAudio();

        if (creditsMusicClip == null)
        {
            creditsMusicClip = Resources.Load<AudioClip>("Audio/music_credits");
            musicSource.clip = creditsMusicClip;
        }

        if (creditsMusicClip != null)
        {
            musicSource.volume = 0f;
            musicSource.Play();
        }

        float fadeElapsed = 0f;
        while (fadeElapsed < fadeInDuration)
        {
            fadeElapsed += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(fadeElapsed / Mathf.Max(0.01f, fadeInDuration));
            overlayGroup.alpha = k;
            if (creditsMusicClip != null) musicSource.volume = Mathf.Lerp(0f, musicVolume, k);
            yield return null;
        }
        overlayGroup.alpha = 1f;
        if (creditsMusicClip != null) musicSource.volume = musicVolume;

        // Плавна поява тексту титрів
        float textFade = 0f;
        while (textFade < 0.8f)
        {
            textFade += Time.unscaledDeltaTime;
            textGroup.alpha = Mathf.Clamp01(textFade / 0.8f);
            yield return null;
        }
        textGroup.alpha = 1f;

        // 4. Прокрутка титрів знизу до верху (~1 хвилина)
        float progress = 0f;
        float safeDuration = Mathf.Max(10f, creditsDuration);
        bool skipRequested = false;

        while (progress < 1f && !skipRequested)
        {
            float speedMultiplier = 1f;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    skipRequested = true;
                    break;
                }
                if (Keyboard.current.spaceKey.isPressed)
                {
                    speedMultiplier = 4f;
                }
            }

            progress += (Time.unscaledDeltaTime * speedMultiplier) / safeDuration;
            float y = Mathf.Lerp(startY, endY, Mathf.Clamp01(progress));
            creditsTextRt.anchoredPosition = new Vector2(0f, y);
            yield return null;
        }

        // 5. Плавне затихання музики та перехід у початкове меню
        float outElapsed = 0f;
        float startVol = musicSource != null ? musicSource.volume : 0f;
        while (outElapsed < fadeOutDuration)
        {
            outElapsed += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(outElapsed / Mathf.Max(0.01f, fadeOutDuration));
            textGroup.alpha = Mathf.Lerp(1f, 0f, k);
            if (musicSource != null) musicSource.volume = Mathf.Lerp(startVol, 0f, k);
            yield return null;
        }

        if (musicSource != null && musicSource.isPlaying)
        {
            musicSource.Stop();
        }

        // Очищаємо сесію та повертаємо гравця в початкове меню (Hub)
        GameSaveSystem.ClearSave();
        RunState.Clear();
        DimensionObjectState.Clear();
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        AsyncOperation loadOp = SceneManager.LoadSceneAsync(mainMenuSceneName, LoadSceneMode.Single);
        if (loadOp != null)
        {
            while (!loadOp.isDone)
            {
                yield return null;
            }
        }

        yield return null;

        if (LocationAudioManager.Instance != null)
        {
            LocationAudioManager.Instance.enabled = true;
        }

        // Ховаємо полотно титрів уже після завантаження головного меню
        float hideElapsed = 0f;
        while (hideElapsed < 0.8f)
        {
            hideElapsed += Time.unscaledDeltaTime;
            overlayGroup.alpha = Mathf.Lerp(1f, 0f, Mathf.Clamp01(hideElapsed / 0.8f));
            yield return null;
        }

        overlayGroup.alpha = 0f;
        creditsCanvas.gameObject.SetActive(false);
        isPlayingCredits = false;
        creditsRoutine = null;
    }

    private void MuteAllOtherAudio()
    {
        if (LocationAudioManager.Instance != null)
        {
            LocationAudioManager.Instance.enabled = false;
        }

        AudioSource[] allSources = FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allSources.Length; i++)
        {
            AudioSource src = allSources[i];
            if (src == null || src == musicSource) continue;

            src.volume = 0f;
            if (src.isPlaying)
            {
                src.Stop();
            }
        }
    }

    private static string BuildCreditsContent(EndingKind endingKind)
    {
        string statusLine;
        string terminalFooter;

        switch (endingKind)
        {
            case EndingKind.Angel:
                statusLine = "ECHO-OS  //  ДВЕРІ БІЛЬШЕ НЕ ЗАЧИНЯЮТЬСЯ";
                terminalFooter = "[СТАТУС: КОНТРАКТ РОЗІРВАНО]";
                break;
            case EndingKind.Fired:
                statusLine = "ECHO-OS  //  ЗВІЛЬНЕННЯ ЗА ПОМИЛКИ";
                terminalFooter = "[СТАТУС: ОПЕРАТОРА ВІДСТОРОНЕНО]";
                break;
            default:
                statusLine = "ECHO-OS  //  ЗМІНУ ЗАВЕРШЕНО";
                terminalFooter = "[СТАТУС: КОНТРАКТ ЗАВЕРШЕНО]";
                break;
        }

        return
            "<size=76><b>OUT OF BOUNDS</b></size>\n" +
            $"<size=32><color=#88B8A8>{statusLine}</color></size>\n\n\n\n\n" +

            "<size=36><color=#88B8A8>РОЗРОБКА</color></size>\n\n" +
            "Діденко Катерина\n" +
            "<size=34><color=#9AA8A3>Програміст</color></size>\n\n" +
            "Пащенко Юлія\n" +
            "<size=34><color=#9AA8A3>UI/UX Дизайнер</color></size>\n\n" +
            "Шатило Вероніка\n" +
            "<size=34><color=#9AA8A3>3D-дизайнер, звуки</color></size>\n\n" +
            "Штарова Анна\n" +
            "<size=34><color=#9AA8A3>Level-дизайнер</color></size>\n\n\n\n" +

            "<size=36><color=#88B8A8>ТЕСТУВАННЯ</color></size>\n\n" +
            "Діденко Яна\n" +
            "Степенко Христина\n\n\n\n" +

            "<size=36><color=#88B8A8>ОСОБЛИВА ПОДЯКА</color></size>\n\n" +
            "Висловлюємо подяку\n" +
            "Марчук Галині Вікторівні\n" +
            "<size=34><color=#9AA8A3>Керівник процесу, наглядач</color></size>\n\n\n\n" +

            "<size=36><color=#88B8A8>ТЕХНОЛОГІЇ</color></size>\n\n" +
            "<size=34><color=#9AA8A3>Unity 6  •  Blender  •  Figma</color></size>\n\n\n\n\n" +

            "<size=52><b>ДЯКУЄМО ЗА ГРУ</b></size>\n\n" +
            $"<size=30><color=#88B8A8>{terminalFooter}</color></size>\n" +
            "<size=30><color=#88B8A8>[СИСТЕМА ОЧІКУЄ НАСТУПНОГО ОПЕРАТОРА...]</color></size>";
    }

    private void CreateCreditsUI()
    {
        GameObject canvasObj = new GameObject("Canvas_EndCredits");
        canvasObj.transform.SetParent(transform, false);

        creditsCanvas = canvasObj.AddComponent<Canvas>();
        creditsCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        creditsCanvas.sortingOrder = 260;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject bgObj = new GameObject("BlackBackdrop", typeof(RectTransform));
        bgObj.transform.SetParent(canvasObj.transform, false);
        RectTransform bgRt = bgObj.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;

        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = Color.black;
        bgImg.raycastTarget = true;

        overlayGroup = bgObj.AddComponent<CanvasGroup>();
        overlayGroup.alpha = 0f;

        GameObject textContainer = new GameObject("CreditsText", typeof(RectTransform));
        textContainer.transform.SetParent(bgObj.transform, false);
        creditsTextRt = textContainer.GetComponent<RectTransform>();
        creditsTextRt.anchorMin = new Vector2(0.5f, 0f);
        creditsTextRt.anchorMax = new Vector2(0.5f, 0f);
        creditsTextRt.pivot = new Vector2(0.5f, 1f);
        creditsTextRt.anchoredPosition = new Vector2(0f, -40f);
        creditsTextRt.sizeDelta = new Vector2(1200f, 2000f);

        textGroup = textContainer.AddComponent<CanvasGroup>();
        textGroup.alpha = 0f;

        TMP_FontAsset font = FindGameFont();

        TextMeshProUGUI tmp = textContainer.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.fontSize = 46f;
        tmp.lineSpacing = 16f;
        tmp.color = new Color(0.92f, 0.98f, 0.95f, 1f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.richText = true;
        tmp.raycastTarget = false;
        creditsText = tmp;

        GameObject hintObj = new GameObject("HintText", typeof(RectTransform));
        hintObj.transform.SetParent(bgObj.transform, false);
        RectTransform hintRt = hintObj.GetComponent<RectTransform>();
        hintRt.anchorMin = new Vector2(0.5f, 0f);
        hintRt.anchorMax = new Vector2(0.5f, 0f);
        hintRt.pivot = new Vector2(0.5f, 0f);
        hintRt.anchoredPosition = new Vector2(0f, 24f);
        hintRt.sizeDelta = new Vector2(900f, 36f);

        TextMeshProUGUI hintTmp = hintObj.AddComponent<TextMeshProUGUI>();
        if (font != null) hintTmp.font = font;
        hintTmp.fontSize = 24f;
        hintTmp.color = new Color(0.55f, 0.65f, 0.62f, 0.7f);
        hintTmp.alignment = TextAlignmentOptions.Center;
        hintTmp.text = "[SPACE] — прискорити   |   [ESC] — пропустити в меню";
        hintTmp.raycastTarget = false;
        hintText = hintTmp;

        canvasObj.SetActive(false);
    }

    private static TMP_FontAsset FindGameFont()
    {
        CutsceneSubtitlesUI cutsceneSubs = FindFirstObjectByType<CutsceneSubtitlesUI>(FindObjectsInactive.Include);
        if (cutsceneSubs != null)
        {
            TMP_Text tmp = cutsceneSubs.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null && tmp.font != null) return tmp.font;
        }

        TMP_FontAsset[] fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
        for (int i = 0; i < fonts.Length; i++)
        {
            if (fonts[i] != null && fonts[i].name.Contains("Fixedsys"))
            {
                return fonts[i];
            }
        }

        return null;
    }
}
