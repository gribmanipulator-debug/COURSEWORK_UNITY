using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Чорний екран переходу між змінами з анімованим друком номера зміни (наприклад, «ЗМІНА 2»).
/// Працює автоматично: підписується на ShiftManager (OnShiftFinished / OnShiftBegan),
/// не перекриває початкову кат-сцену та меню, і використовує існуючий звук sfx_subtitle_type.
/// Також показує повідомлення про зрив (PlayAndHold), повторний запуск зміни (PlayFromBlack) і кінцівки (PlayAndHold).
/// </summary>
public class ShiftTransitionUI : MonoBehaviour
{
    public static ShiftTransitionUI Instance { get; private set; }

    [Header("Посилання на UI (якщо порожньо — створяться автоматично)")]
    [SerializeField] private Canvas targetCanvas;
    [SerializeField] private CanvasGroup overlayGroup;
    [SerializeField] private Image backgroundImage;
    [SerializeField] private TMP_Text titleText;

    [Header("Формат тексту")]
    [Tooltip("Використовувати displayName із ShiftDefinition (якщо доступно)")]
    [SerializeField] private bool useShiftDisplayName = false;
    [Tooltip("Формат номера зміни ({0:D2} = 01, 02, 03...)")]
    [SerializeField] private string fallbackFormat = "ЗМІНА {0:D2}";
    [SerializeField] private bool uppercaseTitle = true;
    [SerializeField] private bool showBlinkingCursor = true;
    [SerializeField] private string cursorSymbol = "_";

    [Header("Зовнішній вигляд")]
    [SerializeField] private int canvasSortingOrder = 200;
    [SerializeField] private Color backgroundColor = Color.black;
    [SerializeField] private Color textColor = new Color(0.92f, 0.98f, 0.95f, 1f);
    [SerializeField] private float fontSize = 56f;
    [SerializeField] private TMP_FontAsset customFont;

    [Header("Таймінги анімації (секунди)")]
    [Tooltip("Показувати екран 'Зміна 1' після завершення початкової кат-сцени")]
    [SerializeField] private bool showShift1AfterIntroCutscene = true;
    [Tooltip("Показувати екран також на старті першої зміни (вимкнено, щоб не перекривати кат-сцену/меню)")]
    [SerializeField] private bool showOnFirstShift = false;
    [Min(0.05f)][SerializeField] private float fadeInDuration = 0.45f;
    [Min(0f)][SerializeField] private float delayBeforeTyping = 0.35f;
    [Min(1f)][SerializeField] private float charsPerSecond = 8f;
    [Tooltip("Швидкість друку для довгих текстів (зрив, кінцівки)")]
    [Min(1f)][SerializeField] private float longTextCharsPerSecond = 28f;
    [Tooltip("Текст довший за це число символів друкується швидкістю для довгих текстів")]
    [Min(1)][SerializeField] private int longTextThreshold = 24;
    [Min(0.2f)][SerializeField] private float holdDuration = 1.8f;
    [Min(0.05f)][SerializeField] private float fadeOutDuration = 0.8f;
    [Min(0.1f)][SerializeField] private float cursorBlinkInterval = 0.4f;

    [Header("Звук друку")]
    [SerializeField] private AudioClip typeClip;
    [Range(0f, 1f)][SerializeField] private float typeVolume = 0.35f;
    [SerializeField] private Vector2 pitchVariation = new Vector2(0.92f, 1.04f);

    [Header("Керування")]
    [Tooltip("Блокувати рух гравця та приховувати курсор на час показу екрана")]
    [SerializeField] private bool lockPlayerDuringTransition = true;

    private Coroutine transitionRoutine;
    private AudioSource audioSource;
    private ShiftManager subscribedManager;
    private IntroCutsceneController subscribedCutscene;
    private bool pendingShiftTransition;
    private bool suppressNextCutsceneTitle;

    public bool IsPlaying => transitionRoutine != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureAutoInstance()
    {
        if (Instance == null && FindFirstObjectByType<ShiftTransitionUI>() == null)
        {
            GameObject go = new GameObject("ShiftTransitionUI");
            go.AddComponent<ShiftTransitionUI>();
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

        if (typeClip == null)
        {
            typeClip = Resources.Load<AudioClip>("Audio/sfx_subtitle_type");
        }

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0f;

        EnsureUI();
        HideImmediate();

        // Після зриву сцена завантажується заново: одразу чорний екран, щоб не було видно меню чи вступу
        if (RunState.Restarting) ShowBlackInstantly();
    }

    private void OnEnable()
    {
        TrySubscribeToShiftManager();
        TrySubscribeToCutscene();
    }

    private void Start()
    {
        TrySubscribeToShiftManager();
        TrySubscribeToCutscene();
    }

    private void Update()
    {
        if (subscribedManager == null && ShiftManager.Instance != null)
        {
            TrySubscribeToShiftManager();
        }

        if (subscribedCutscene == null)
        {
            TrySubscribeToCutscene();
        }
    }

    private void OnDisable()
    {
        UnsubscribeFromShiftManager();
        UnsubscribeFromCutscene();
    }

    private void OnDestroy()
    {
        UnsubscribeFromShiftManager();
        UnsubscribeFromCutscene();
        if (Instance == this) Instance = null;
    }

    private void TrySubscribeToShiftManager()
    {
        ShiftManager manager = ShiftManager.Instance;
        if (manager == null || manager == subscribedManager) return;

        UnsubscribeFromShiftManager();
        subscribedManager = manager;
        subscribedManager.OnShiftFinished += HandleShiftFinished;
        subscribedManager.OnShiftBegan += HandleShiftBegan;
        subscribedManager.OnAllShiftsFinished += HandleAllShiftsFinished;
    }

    private void UnsubscribeFromShiftManager()
    {
        if (subscribedManager == null) return;

        subscribedManager.OnShiftFinished -= HandleShiftFinished;
        subscribedManager.OnShiftBegan -= HandleShiftBegan;
        subscribedManager.OnAllShiftsFinished -= HandleAllShiftsFinished;
        subscribedManager = null;
    }

    private void TrySubscribeToCutscene()
    {
        if (subscribedCutscene != null) return;

        IntroCutsceneController cutscene = FindFirstObjectByType<IntroCutsceneController>();
        if (cutscene == null) return;

        subscribedCutscene = cutscene;
        subscribedCutscene.onCutsceneFinished.AddListener(HandleIntroCutsceneFinished);
    }

    private void UnsubscribeFromCutscene()
    {
        if (subscribedCutscene == null) return;

        subscribedCutscene.onCutsceneFinished.RemoveListener(HandleIntroCutsceneFinished);
        subscribedCutscene = null;
    }

    public void SuppressNextCutsceneTitle()
    {
        suppressNextCutsceneTitle = true;
    }

    private void HandleIntroCutsceneFinished()
    {
        if (suppressNextCutsceneTitle)
        {
            suppressNextCutsceneTitle = false;
            return;
        }

        if (!showShift1AfterIntroCutscene) return;

        int shiftNum = ShiftManager.Instance != null ? Mathf.Max(1, ShiftManager.Instance.CurrentShift) : 1;
        PlayTransition(shiftNum);
    }

    private void HandleShiftFinished(int finishedShift)
    {
        pendingShiftTransition = true;
    }

    private void HandleAllShiftsFinished()
    {
        pendingShiftTransition = false;
    }

    private void HandleShiftBegan(int newShift)
    {
        bool shouldPlay = pendingShiftTransition || (showOnFirstShift && newShift == 1);
        pendingShiftTransition = false;

        if (!shouldPlay) return;

        PlayTransition(newShift);
    }

    /// <summary>
    /// Запускає чорний екран з анімованим друком назви/номера зміни.
    /// </summary>
    public void PlayTransition(int shiftNumber)
    {
        string text = ResolveShiftTitle(shiftNumber);
        PlayTransition(text);
    }

    /// <summary>
    /// Запускає чорний екран з анімованим друком довільного тексту.
    /// </summary>
    public void PlayTransition(string customText)
    {
        PlayInternal(customText, fromBlack: false, stayBlack: false);
    }

    /// <summary>
    /// Екран темніє, друкується текст, і екран ЛИШАЄТЬСЯ чорним (зрив, кінцівки).
    /// Керування лишається заблокованим. Дочекатися завершення: while (IsPlaying) yield return null;
    /// </summary>
    public void PlayAndHold(string text)
    {
        PlayInternal(text, fromBlack: false, stayBlack: true);
    }

    /// <summary>
    /// Починає з уже чорного екрана, друкує текст і плавно повертає гру (повторний запуск зміни після зриву).
    /// </summary>
    public void PlayFromBlack(string text)
    {
        PlayInternal(text, fromBlack: true, stayBlack: false);
    }

    private void PlayInternal(string customText, bool fromBlack, bool stayBlack)
    {
        EnsureUI();

        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            ReleaseLock();
        }

        string finalText = uppercaseTitle && !string.IsNullOrEmpty(customText)
            ? customText.ToUpperInvariant()
            : (customText ?? string.Empty);

        transitionRoutine = StartCoroutine(TransitionRoutine(finalText, fromBlack, stayBlack));
    }

    /// <summary>
    /// Миттєво ховає екран переходу та розблоковує керування.
    /// </summary>
    public void HideImmediate()
    {
        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }

        ReleaseLock();

        if (overlayGroup != null)
        {
            overlayGroup.alpha = 0f;
            overlayGroup.blocksRaycasts = false;
            overlayGroup.interactable = false;
        }

        if (titleText != null)
        {
            titleText.text = string.Empty;
        }

        if (targetCanvas != null && targetCanvas.gameObject != gameObject)
        {
            targetCanvas.gameObject.SetActive(false);
        }
    }

    private void ShowBlackInstantly()
    {
        if (targetCanvas != null) targetCanvas.gameObject.SetActive(true);

        overlayGroup.alpha = 1f;
        overlayGroup.blocksRaycasts = true;
        overlayGroup.interactable = false;
        titleText.text = string.Empty;
    }

    private string ResolveShiftTitle(int shiftNumber)
    {
        if (useShiftDisplayName
            && ShiftManager.Instance != null
            && ShiftManager.Instance.Current != null
            && ShiftManager.Instance.CurrentShift == shiftNumber
            && !string.IsNullOrWhiteSpace(ShiftManager.Instance.Current.displayName))
        {
            string raw = ShiftManager.Instance.Current.displayName.Trim();
            return System.Text.RegularExpressions.Regex.Replace(
                raw,
                @"\b(\d)\b",
                m => "0" + m.Groups[1].Value);
        }

        return string.Format(fallbackFormat, shiftNumber);
    }

    private IEnumerator TransitionRoutine(string fullText, bool fromBlack, bool stayBlack)
    {
        if (targetCanvas != null)
        {
            targetCanvas.gameObject.SetActive(true);
        }

        if (lockPlayerDuringTransition && PlayerControlLock.Instance != null)
        {
            PlayerControlLock.Instance.Lock(this, showCursor: false);
        }

        overlayGroup.blocksRaycasts = true;
        overlayGroup.interactable = false;
        titleText.text = string.Empty;

        // 1. Плавне затемнення в чорний екран (або одразу чорний)
        if (fromBlack)
        {
            overlayGroup.alpha = 1f;
        }
        else
        {
            yield return FadeOverlay(overlayGroup.alpha, 1f, fadeInDuration);
        }

        // 2. Коротка пауза в тиші перед друком
        if (delayBeforeTyping > 0f)
        {
            yield return new WaitForSecondsRealtime(delayBeforeTyping);
        }

        // 3. Анімований друк по літерах
        float speed = fullText.Length > longTextThreshold ? longTextCharsPerSecond : charsPerSecond;
        float interval = 1f / Mathf.Max(1f, speed);
        float timer = 0f;
        int visibleCount = 0;

        if (showBlinkingCursor)
        {
            titleText.text = cursorSymbol;
        }

        while (visibleCount < fullText.Length)
        {
            timer += Time.unscaledDeltaTime;
            int targetCount = Mathf.Min(fullText.Length, Mathf.FloorToInt(timer / interval) + 1);

            if (targetCount > visibleCount)
            {
                visibleCount = targetCount;
                string typed = fullText.Substring(0, visibleCount);
                titleText.text = showBlinkingCursor ? typed + cursorSymbol : typed;

                char lastChar = fullText[visibleCount - 1];
                if (!char.IsWhiteSpace(lastChar))
                {
                    PlayTypeSound();
                }
            }

            yield return null;
        }

        // 4. Утримання повного напису з миготливим курсором
        float holdElapsed = 0f;
        bool cursorVisible = true;
        float blinkTimer = 0f;

        while (holdElapsed < holdDuration)
        {
            float dt = Time.unscaledDeltaTime;
            holdElapsed += dt;

            if (showBlinkingCursor)
            {
                blinkTimer += dt;
                if (blinkTimer >= cursorBlinkInterval)
                {
                    blinkTimer = 0f;
                    cursorVisible = !cursorVisible;
                    titleText.text = cursorVisible ? fullText + cursorSymbol : fullText;
                }
            }
            else
            {
                titleText.text = fullText;
            }

            yield return null;
        }

        // Зрив або кінцівка: екран лишається чорним із текстом, керування не повертаємо
        if (stayBlack)
        {
            titleText.text = fullText;
            transitionRoutine = null;
            yield break;
        }

        // 5. Плавне повернення у гру
        yield return FadeOverlay(1f, 0f, fadeOutDuration);

        overlayGroup.blocksRaycasts = false;
        titleText.text = string.Empty;

        if (targetCanvas != null && targetCanvas.gameObject != gameObject)
        {
            targetCanvas.gameObject.SetActive(false);
        }

        ReleaseLock();
        transitionRoutine = null;
    }

    private IEnumerator FadeOverlay(float from, float to, float duration)
    {
        float elapsed = 0f;
        float safeDuration = Mathf.Max(0.01f, duration);
        overlayGroup.alpha = from;

        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            overlayGroup.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        overlayGroup.alpha = to;
    }

    private void PlayTypeSound()
    {
        if (typeClip == null || audioSource == null) return;

        audioSource.pitch = Random.Range(pitchVariation.x, pitchVariation.y);
        audioSource.PlayOneShot(typeClip, typeVolume);
    }

    private void ReleaseLock()
    {
        if (lockPlayerDuringTransition && PlayerControlLock.Instance != null)
        {
            PlayerControlLock.Instance.Unlock(this);
        }
    }

    private void EnsureUI()
    {
        if (targetCanvas != null && overlayGroup != null && backgroundImage != null && titleText != null)
        {
            return;
        }

        GameObject canvasObj = new GameObject("Canvas_ShiftTransition");
        canvasObj.transform.SetParent(transform, false);

        targetCanvas = canvasObj.AddComponent<Canvas>();
        targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        targetCanvas.sortingOrder = canvasSortingOrder;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        overlayGroup = canvasObj.AddComponent<CanvasGroup>();
        overlayGroup.alpha = 0f;
        overlayGroup.blocksRaycasts = false;
        overlayGroup.interactable = false;

        GameObject bgObj = new GameObject("Background", typeof(RectTransform));
        bgObj.transform.SetParent(canvasObj.transform, false);
        RectTransform bgRt = bgObj.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;

        backgroundImage = bgObj.AddComponent<Image>();
        backgroundImage.color = backgroundColor;
        backgroundImage.raycastTarget = true;

        GameObject textObj = new GameObject("ShiftTitleText", typeof(RectTransform));
        textObj.transform.SetParent(canvasObj.transform, false);
        RectTransform textRt = textObj.GetComponent<RectTransform>();
        textRt.anchorMin = new Vector2(0.5f, 0.5f);
        textRt.anchorMax = new Vector2(0.5f, 0.5f);
        textRt.pivot = new Vector2(0.5f, 0.5f);
        textRt.sizeDelta = new Vector2(1400f, 420f);

        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset fontToUse = ResolveFont();
        if (fontToUse != null)
        {
            tmp.font = fontToUse;
        }
        tmp.fontSize = fontSize;
        tmp.color = textColor;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        tmp.text = string.Empty;

        titleText = tmp;
    }

    private TMP_FontAsset ResolveFont()
    {
        if (customFont != null) return customFont;

#if UNITY_EDITOR
        customFont = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Fonts/Fixedsys_SDF.asset");
        if (customFont != null) return customFont;
#endif

        return TMP_Settings.defaultFontAsset;
    }

    [ContextMenu("Debug: показати екран Зміна 2")]
    private void DebugShowShift2()
    {
        if (Application.isPlaying) PlayTransition(2);
    }

    [ContextMenu("Debug: показати екран Зміна 3")]
    private void DebugShowShift3()
    {
        if (Application.isPlaying) PlayTransition(3);
    }
}