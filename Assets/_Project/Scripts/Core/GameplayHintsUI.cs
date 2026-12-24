using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Автоматично створює й оновлює екранні підказки:
/// - збоку внизу: [Tab] відкрити/закрити блокнот або шифр (над підказкою викидання) та [G] Викинути;
/// - у правому верхньому куті: [Q] Вийти (крісло/термінал, вентиль, клавіатура дверей);
/// - під час крутіння вентиля: <- A зліва, D -> справа та відсоток відкручення знизу;
/// - повідомлення дверей (зокрема коли інші двері вже відчинені).
/// </summary>
public class GameplayHintsUI : MonoBehaviour
{
    public static GameplayHintsUI Instance { get; private set; }

    [SerializeField] private float doorMessageDuration = 2.5f;
    [SerializeField] private float toastFadeIn = 0.25f;
    [SerializeField] private float toastHold = 3.0f;
    [SerializeField] private float toastFadeOut = 0.5f;

    private Canvas canvas;
    private TMP_FontAsset fontAsset;
    private RectTransform toastContainer;

    private TMP_Text exitHintText;
    private TMP_Text tabHintText;
    private TMP_Text dropHintText;
    private TMP_Text valveLeftText;
    private TMP_Text valveRightText;
    private TMP_Text valveProgressText;
    private TMP_Text doorMessageText;

    private HeldItemController heldItemController;
    private CutsceneSubtitlesUI cutsceneSubs;
    private TaskManager hookedTaskManager;
    private Coroutine doorMessageRoutine;

    private int lastShift = -1;
    private GameObject reportCard;
    private Coroutine reportCardRoutine;
    private GameObject doorsCard;
    private Coroutine doorsCardRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureAutoInstance()
    {
        if (Instance == null && FindFirstObjectByType<GameplayHintsUI>() == null)
        {
            GameObject go = new GameObject("GameplayHintsUI");
            go.AddComponent<GameplayHintsUI>();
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
        BuildUI();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        ArmoredDoorController.OnMessage += ShowDoorMessage;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        ArmoredDoorController.OnMessage -= ShowDoorMessage;
        UnhookTaskManager();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        heldItemController = null;
        cutsceneSubs = null;
        UnhookTaskManager();
        lastShift = -1;
        ClearPersistentCardsImmediate();
    }

    private void HookTaskManager()
    {
        TaskManager tm = TaskManager.Instance;
        if (tm == null || tm == hookedTaskManager) return;

        UnhookTaskManager();
        hookedTaskManager = tm;
        hookedTaskManager.OnTaskCompleted += HandleTaskCompleted;
    }

    private void UnhookTaskManager()
    {
        if (hookedTaskManager == null) return;
        hookedTaskManager.OnTaskCompleted -= HandleTaskCompleted;
        hookedTaskManager = null;
    }

    private static readonly Color TermGreenBorder = new Color(0.16f, 0.55f, 0.20f, 0.85f);
    private static readonly Color TermGreenText = new Color(0.45f, 0.78f, 0.48f, 0.95f);
    private static readonly Color TermAmberBorder = new Color(0.72f, 0.50f, 0.14f, 0.85f);
    private static readonly Color TermAmberText = new Color(0.88f, 0.70f, 0.30f, 0.95f);

    private void HandleTaskCompleted(int index)
    {
        if (hookedTaskManager == null) return;
        string taskName = hookedTaskManager.GetTaskDisplayName(index);
        ShowToast($"> ЗАВДАННЯ ВИКОНАНО\n> {taskName.ToUpperInvariant()}", TermGreenBorder, TermGreenText);
    }

    private void CheckShiftNotifications()
    {
        ShiftManager sm = ShiftManager.Instance;
        bool running = sm != null && sm.Phase == ShiftPhase.Running;

        if (running && sm.CurrentShift != lastShift)
        {
            lastShift = sm.CurrentShift;
            ClearPersistentCardsImmediate();
        }

        bool doorsWarningNow = running && sm.ReportBlockReason == "ЗАЧИНІТЬ УСІ ДВЕРІ (ВЕНТИЛЬ НА 0)";
        bool reportNow = running && sm.ReportAvailable && !doorsWarningNow;

        SetPersistentCard(
            ref reportCard, ref reportCardRoutine, reportNow,
            "> СТАТУС: ЗВІТ ДОСТУПНИЙ\n> ПЕРЕЙДІТЬ ДО ТЕРМІНАЛА",
            TermGreenBorder, TermGreenText);

        SetPersistentCard(
            ref doorsCard, ref doorsCardRoutine, doorsWarningNow,
            "> УВАГА: УСІ ЗАВДАННЯ ВИКОНАНО\n> ЗАЧИНІТЬ УСІ ДВЕРІ (ВЕНТИЛЬ НА 0)",
            TermAmberBorder, TermAmberText);
    }

    private void ClearPersistentCardsImmediate()
    {
        if (reportCardRoutine != null) { StopCoroutine(reportCardRoutine); reportCardRoutine = null; }
        if (reportCard != null) { Destroy(reportCard); reportCard = null; }

        if (doorsCardRoutine != null) { StopCoroutine(doorsCardRoutine); doorsCardRoutine = null; }
        if (doorsCard != null) { Destroy(doorsCard); doorsCard = null; }
    }

    private void Update()
    {
        if (canvas == null) return;

        HookTaskManager();
        CheckShiftNotifications();

        bool busy = IsBusy();
        if (busy)
        {
            SetAllHidden();
            return;
        }

        if (heldItemController == null)
            heldItemController = FindFirstObjectByType<HeldItemController>();

        // 1. Підказка виходу [Q] у правому верхньому куті (коли сидимо за столом, але не в інтерфейсі терміналу)
        bool inChair = WorkstationChair.Instance != null &&
                       WorkstationChair.Instance.State == WorkstationChair.ChairState.SittingDesk;
        bool inValve = ArmoredDoorValve.ActiveValve != null;
        bool inKeypad = ArmoredDoorKeypad.IsAnyActive;
        bool showExit = inChair || inValve || inKeypad;

        SetText(exitHintText, showExit ? "[Q] Вийти" : null);

        // 2. Підказки збоку справа внизу: [Tab] над [G] Викинути
        bool hasHeld = heldItemController != null && heldItemController.HeldItem != null;
        string dropStr = hasHeld ? "[G] Викинути" : null;
        string tabStr = NotebookCodesUI.GetTabHintText();

        SetText(dropHintText, dropStr);
        SetText(tabHintText, tabStr);

        if (tabHintText != null)
        {
            RectTransform rt = tabHintText.rectTransform;
            rt.anchoredPosition = hasHeld ? new Vector2(-36f, 76f) : new Vector2(-36f, 36f);
        }

        // 3. Підказки вентиля: <- A, D -> і відсоток знизу
        ArmoredDoorValve valve = ArmoredDoorValve.ActiveValve;
        if (valve != null)
        {
            SetText(valveLeftText, "<- A");
            SetText(valveRightText, "D ->");
            SetText(valveProgressText, $"Вентиль: {Mathf.RoundToInt(valve.ValveProgress * 100f)}%");
        }
        else
        {
            SetText(valveLeftText, null);
            SetText(valveRightText, null);
            SetText(valveProgressText, null);
        }
    }

    private bool IsBusy()
    {
        if (ShiftTransitionUI.Instance != null && ShiftTransitionUI.Instance.IsPlaying)
            return true;

        if (PauseMenuController.Instance != null && PauseMenuController.Instance.IsPaused)
            return true;

        if (cutsceneSubs == null)
            cutsceneSubs = FindFirstObjectByType<CutsceneSubtitlesUI>();

        if (cutsceneSubs != null && cutsceneSubs.IsPlaying)
            return true;

        return false;
    }

    private void SetAllHidden()
    {
        SetText(exitHintText, null);
        SetText(tabHintText, null);
        SetText(dropHintText, null);
        SetText(valveLeftText, null);
        SetText(valveRightText, null);
        SetText(valveProgressText, null);
    }

    private void ShowDoorMessage(string message)
    {
        if (string.IsNullOrWhiteSpace(message) || doorMessageText == null) return;

        if (doorMessageRoutine != null) StopCoroutine(doorMessageRoutine);
        doorMessageRoutine = StartCoroutine(DoorMessageRoutine(message));
    }

    private IEnumerator DoorMessageRoutine(string message)
    {
        SetText(doorMessageText, message);
        yield return new WaitForSecondsRealtime(doorMessageDuration);
        SetText(doorMessageText, null);
        doorMessageRoutine = null;
    }

    private static void SetText(TMP_Text label, string value)
    {
        if (label == null) return;

        bool active = !string.IsNullOrEmpty(value);
        if (label.gameObject.activeSelf != active)
            label.gameObject.SetActive(active);

        if (active && label.text != value)
            label.text = value;
    }

    private void BuildUI()
    {
        fontAsset = FindFont();

        GameObject canvasObj = new GameObject("Canvas_GameplayHints");
        canvasObj.transform.SetParent(transform, false);

        canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Color hintColor = new Color(0.92f, 0.98f, 0.95f, 0.95f);
        Color warningColor = new Color(1f, 0.78f, 0.25f, 1f);

        // Правий верхній кут: [Q] Вийти
        exitHintText = CreateLabel(
            "ExitHint",
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-36f, -32f), new Vector2(360f, 44f),
            26f, TextAlignmentOptions.TopRight, hintColor);

        // Правий нижній бік: [Tab] та [G] Викинути
        tabHintText = CreateLabel(
            "TabHint",
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-36f, 76f), new Vector2(520f, 40f),
            24f, TextAlignmentOptions.BottomRight, hintColor);

        dropHintText = CreateLabel(
            "DropHint",
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-36f, 36f), new Vector2(520f, 40f),
            24f, TextAlignmentOptions.BottomRight, hintColor);

        // Вентиль: <- A, D -> та відсоток знизу
        valveLeftText = CreateLabel(
            "ValveLeftHint",
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(90f, 0f), new Vector2(220f, 64f),
            40f, TextAlignmentOptions.MidlineLeft, hintColor);

        valveRightText = CreateLabel(
            "ValveRightHint",
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-90f, 0f), new Vector2(220f, 64f),
            40f, TextAlignmentOptions.MidlineRight, hintColor);

        valveProgressText = CreateLabel(
            "ValveProgressHint",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 80f), new Vector2(460f, 48f),
            28f, TextAlignmentOptions.Center, hintColor);

        // Повідомлення дверей (інші двері відчинені, заблоковано тощо)
        doorMessageText = CreateLabel(
            "DoorMessageHint",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -84f), new Vector2(1100f, 60f),
            28f, TextAlignmentOptions.Center, warningColor);

        // Контейнер сповіщень зліва вгорі (завдання, звіт, двері)
        GameObject containerObj = new GameObject("ToastContainer", typeof(RectTransform));
        containerObj.transform.SetParent(canvas.transform, false);
        toastContainer = containerObj.GetComponent<RectTransform>();
        toastContainer.anchorMin = new Vector2(0f, 1f);
        toastContainer.anchorMax = new Vector2(0f, 1f);
        toastContainer.pivot = new Vector2(0f, 1f);
        toastContainer.anchoredPosition = new Vector2(32f, -32f);
        toastContainer.sizeDelta = new Vector2(460f, 500f);

        VerticalLayoutGroup vlg = containerObj.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 10f;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;
    }

    private (GameObject card, CanvasGroup cg) CreateToastCard(string message, Color borderColor, Color textColor)
    {
        GameObject card = new GameObject("ToastCard", typeof(RectTransform));
        card.transform.SetParent(toastContainer, false);

        Image bg = card.AddComponent<Image>();
        bg.color = new Color(0.02f, 0.05f, 0.03f, 0.85f);
        bg.raycastTarget = false;

        Outline border = card.AddComponent<Outline>();
        border.effectColor = borderColor;
        border.effectDistance = new Vector2(2f, -2f);

        CanvasGroup cg = card.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.blocksRaycasts = false;
        cg.interactable = false;

        HorizontalLayoutGroup hlg = card.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(14, 14, 10, 10);
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        ContentSizeFitter cardFitter = card.AddComponent<ContentSizeFitter>();
        cardFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        cardFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject txtObj = new GameObject("Text", typeof(RectTransform));
        txtObj.transform.SetParent(card.transform, false);

        TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
        if (fontAsset != null) tmp.font = fontAsset;
        tmp.fontSize = 20f;
        tmp.color = textColor;
        tmp.alignment = TextAlignmentOptions.Left;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        tmp.text = message;

        LayoutElement le = txtObj.AddComponent<LayoutElement>();
        le.preferredWidth = 420f;

        return (card, cg);
    }

    private void SetPersistentCard(
        ref GameObject card,
        ref Coroutine routine,
        bool shouldShow,
        string message,
        Color borderColor,
        Color textColor)
    {
        if (toastContainer == null) return;

        if (shouldShow && card == null)
        {
            if (routine != null) StopCoroutine(routine);
            (GameObject created, CanvasGroup cg) = CreateToastCard(message, borderColor, textColor);
            card = created;
            routine = StartCoroutine(FadeCanvasGroup(cg, 0f, 1f, toastFadeIn, null));
        }
        else if (!shouldShow && card != null)
        {
            if (routine != null) StopCoroutine(routine);
            GameObject toDestroy = card;
            card = null;
            CanvasGroup cg = toDestroy.GetComponent<CanvasGroup>();
            routine = StartCoroutine(FadeCanvasGroup(cg, cg != null ? cg.alpha : 1f, 0f, toastFadeOut, () =>
            {
                if (toDestroy != null) Destroy(toDestroy);
            }));
        }
    }

    private IEnumerator FadeCanvasGroup(CanvasGroup cg, float from, float to, float duration, System.Action onComplete)
    {
        if (cg != null)
        {
            float elapsed = 0f;
            float safe = Mathf.Max(0.01f, duration);
            while (elapsed < safe)
            {
                elapsed += Time.unscaledDeltaTime;
                cg.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / safe));
                yield return null;
            }
            cg.alpha = to;
        }
        onComplete?.Invoke();
    }

    private void ShowToast(string message, Color borderColor, Color textColor)
    {
        if (toastContainer == null || string.IsNullOrWhiteSpace(message)) return;
        StartCoroutine(ToastRoutine(message, borderColor, textColor));
    }

    private IEnumerator ToastRoutine(string message, Color borderColor, Color textColor)
    {
        (GameObject card, CanvasGroup cg) = CreateToastCard(message, borderColor, textColor);

        yield return FadeCanvasGroup(cg, 0f, 1f, toastFadeIn, null);
        yield return new WaitForSecondsRealtime(toastHold);
        yield return FadeCanvasGroup(cg, 1f, 0f, toastFadeOut, null);

        if (card != null) Destroy(card);
    }

    private TMP_Text CreateLabel(
        string name,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPos,
        Vector2 size,
        float fontSize,
        TextAlignmentOptions alignment,
        Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(canvas.transform, false);

        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (fontAsset != null) tmp.font = fontAsset;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        tmp.text = string.Empty;

        obj.SetActive(false);
        return tmp;
    }

    private static TMP_FontAsset FindFont()
    {
        CutsceneSubtitlesUI cutscene = FindFirstObjectByType<CutsceneSubtitlesUI>(FindObjectsInactive.Include);
        if (cutscene != null)
        {
            TMP_Text tmp = cutscene.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null && tmp.font != null) return tmp.font;
        }

        TMP_FontAsset[] fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
        for (int i = 0; i < fonts.Length; i++)
        {
            if (fonts[i] != null && fonts[i].name.Contains("Fixedsys"))
                return fonts[i];
        }

#if UNITY_EDITOR
        TMP_FontAsset editorFont = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Fonts/Fixedsys_SDF.asset");
        if (editorFont != null) return editorFont;
#endif

        return TMP_Settings.defaultFontAsset;
    }
}
