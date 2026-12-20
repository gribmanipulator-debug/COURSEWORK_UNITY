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

    private Canvas canvas;
    private TMP_FontAsset fontAsset;

    private TMP_Text exitHintText;
    private TMP_Text tabHintText;
    private TMP_Text dropHintText;
    private TMP_Text valveLeftText;
    private TMP_Text valveRightText;
    private TMP_Text valveProgressText;
    private TMP_Text doorMessageText;

    private HeldItemController heldItemController;
    private CutsceneSubtitlesUI cutsceneSubs;
    private Coroutine doorMessageRoutine;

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
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        heldItemController = null;
        cutsceneSubs = null;
    }

    private void Update()
    {
        if (canvas == null) return;

        bool busy = IsBusy();
        if (busy)
        {
            SetAllHidden();
            return;
        }

        if (heldItemController == null)
            heldItemController = FindFirstObjectByType<HeldItemController>();

        // 1. Підказка виходу [Q] у правому верхньому куті
        bool inChair = WorkstationChair.Instance != null &&
                       WorkstationChair.Instance.State != WorkstationChair.ChairState.Standing;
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

        return TMP_Settings.defaultFontAsset;
    }
}
