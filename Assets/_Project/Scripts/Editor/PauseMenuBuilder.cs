using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Генератор Головного меню та Меню паузи (ESC) за макетами Figma в активній сцені.
/// Запуск: меню вгорі Unity -> Echo-OS -> Створити меню паузи (ESC)
/// </summary>
public class PauseMenuBuilder : Editor
{
    private static readonly Color BackdropColor = new Color(0.02f, 0.05f, 0.04f, 0.78f);
    private static readonly Color FrameBorderColor = new Color(0.0f, 0.65f, 0.45f, 0.75f);
    private static readonly Color ButtonBgColor = new Color(0.01f, 0.14f, 0.12f, 0.98f);
    private static readonly Color ButtonHoverColor = new Color(0.02f, 0.25f, 0.21f, 1f);
    private static readonly Color ButtonPressedColor = new Color(0.0f, 0.4f, 0.3f, 1f);
    private static readonly Color ButtonBorderColor = new Color(0.0f, 0.72f, 0.48f, 0.9f);
    private static readonly Color NeonGreenText = new Color(0.0f, 1.0f, 0.56f, 1f);

    [MenuItem("Echo-OS/Створити меню паузи (ESC)")]
    public static void BuildPauseMenu()
    {
        // Видаляємо старий Canvas_PauseMenu, якщо вже існує, щоб перестворити чисто
        GameObject existing = GameObject.Find("Canvas_PauseMenu");
        if (existing != null)
        {
            Undo.DestroyObjectImmediate(existing);
        }

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Fonts/Fixedsys_SDF.asset");

        // 1. Canvas
        GameObject canvasObj = new GameObject("Canvas_PauseMenu");
        Undo.RegisterCreatedObjectUndo(canvasObj, "Create Pause & Main Menu");

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();
        PauseMenuController controller = canvasObj.AddComponent<PauseMenuController>();

        // 2. Root Overlay (вмикається/вимикається при паузі або головному меню)
        GameObject rootObj = CreateUIObject("PauseRoot", canvasObj.transform);
        StretchFull(rootObj.GetComponent<RectTransform>());
        Image backdrop = rootObj.AddComponent<Image>();
        backdrop.color = BackdropColor;

        // 3. Зовнішня тонка зелена рамка (як на макеті Figma)
        GameObject frameObj = CreateUIObject("Frame_Border", rootObj.transform);
        RectTransform frameRt = frameObj.GetComponent<RectTransform>();
        frameRt.anchorMin = Vector2.zero;
        frameRt.anchorMax = Vector2.one;
        frameRt.offsetMin = new Vector2(76, 66);
        frameRt.offsetMax = new Vector2(-76, -66);
        CreateBorderLines(frameObj.transform, FrameBorderColor, 2f);

        // 4A. Контейнер кнопок ГОЛОВНОГО МЕНЮ (3 без збереження, 4 зі збереженням — за макетами Figma)
        GameObject mainMenuObj = CreateUIObject("Panel_MainMenuButtons", frameObj.transform);
        ConfigureLeftButtonsContainer(mainMenuObj.GetComponent<RectTransform>(), 340f);

        Button btnStartShift = CreateFigmaButton("Btn_NewShift", "[НОВА ЗМІНА]", mainMenuObj.transform, font);
        Button btnContinueShift = CreateFigmaButton("Btn_ContinueShift", "[ПРОДОВЖИТИ ЗМІНУ]", mainMenuObj.transform, font);
        btnContinueShift.gameObject.SetActive(false);
        Button btnMainMenuSettings = CreateFigmaButton("Btn_MainMenuSettings", "[НАЛАШТУВАННЯ]", mainMenuObj.transform, font);
        Button btnMainMenuSaveQuit = CreateFigmaButton("Btn_MainMenuSaveAndQuit", "[ЗБЕРЕГТИ ТА ВИЙТИ]", mainMenuObj.transform, font);
        mainMenuObj.SetActive(false);

        // 4B. Контейнер кнопок ПАУЗИ (4 кнопки — за 2-м макетом Figma)
        GameObject buttonsObj = CreateUIObject("Panel_Buttons", frameObj.transform);
        ConfigureLeftButtonsContainer(buttonsObj.GetComponent<RectTransform>(), 340f);

        Button btnResume = CreateFigmaButton("Btn_Resume", "[ПРОДОВЖИТИ]", buttonsObj.transform, font);
        Button btnSettings = CreateFigmaButton("Btn_Settings", "[НАЛАШТУВАННЯ]", buttonsObj.transform, font);
        Button btnMainMenu = CreateFigmaButton("Btn_MainMenu", "[ГОЛОВНЕ МЕНЮ]", buttonsObj.transform, font);
        Button btnSaveQuit = CreateFigmaButton("Btn_SaveAndQuit", "[ЗБЕРЕГТИ ТА ВИЙТИ]", buttonsObj.transform, font);

        // 5. Панель налаштувань (спільна для обох меню, прихована на старті)
        GameObject settingsObj = CreateUIObject("Panel_Settings", frameObj.transform);
        RectTransform settingsRt = settingsObj.GetComponent<RectTransform>();
        settingsRt.anchorMin = new Vector2(0f, 0.5f);
        settingsRt.anchorMax = new Vector2(0f, 0.5f);
        settingsRt.pivot = new Vector2(0f, 0.5f);
        settingsRt.anchoredPosition = new Vector2(150f, 0f);
        settingsRt.sizeDelta = new Vector2(560f, 360f);

        Image settingsBg = settingsObj.AddComponent<Image>();
        settingsBg.color = new Color(0.01f, 0.11f, 0.09f, 0.96f);
        CreateBorderLines(settingsObj.transform, ButtonBorderColor, 2f);

        CreateLabel("Text_SettingsTitle", "> НАЛАШТУВАННЯ СИСТЕМИ", settingsObj.transform, font, 28,
            new Vector2(30, -24), new Vector2(500, 40));

        (Slider volSlider, TextMeshProUGUI volText) = CreateSliderRow(
            "Row_Volume", "ГУЧНІСТЬ:", 0f, 1f, 1f, settingsObj.transform, font, -95f);

        (Slider sensSlider, TextMeshProUGUI sensText) = CreateSliderRow(
            "Row_Sensitivity", "ЧУТЛИВІСТЬ МИШІ:", 0.02f, 0.6f, 0.15f, settingsObj.transform, font, -175f);

        Button btnBack = CreateFigmaButton("Btn_SettingsBack", "[НАЗАД]", settingsObj.transform, font);
        RectTransform backRt = btnBack.GetComponent<RectTransform>();
        backRt.anchorMin = new Vector2(0f, 0f);
        backRt.anchorMax = new Vector2(0f, 0f);
        backRt.pivot = new Vector2(0f, 0f);
        backRt.anchoredPosition = new Vector2(30f, 26f);
        backRt.sizeDelta = new Vector2(240f, 54f);

        settingsObj.SetActive(false);

        // 5.5. CRT фільтр поверх усього меню (як на моніторах)
        Material crtMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_CRT_MonitorFilter.mat");
        if (crtMat != null)
        {
            GameObject crtOverlay = CreateUIObject("CRT_FilterOverlay", rootObj.transform);
            StretchFull(crtOverlay.GetComponent<RectTransform>());
            crtOverlay.transform.SetAsLastSibling();

            Image crtImg = crtOverlay.AddComponent<Image>();
            crtImg.material = crtMat;
            crtImg.color = Color.white;
            crtImg.raycastTarget = false;
        }
        else
        {
            Debug.LogWarning("[Echo-OS] Не знайдено Assets/_Project/Materials/M_CRT_MonitorFilter.mat");
        }

        // 6. Прив'язуємо поля в PauseMenuController через SerializedObject
        SerializedObject so = new SerializedObject(controller);
        so.FindProperty("pauseRoot").objectReferenceValue = rootObj;
        so.FindProperty("buttonsContainer").objectReferenceValue = buttonsObj;
        so.FindProperty("mainMenuButtonsContainer").objectReferenceValue = mainMenuObj;
        so.FindProperty("settingsPanel").objectReferenceValue = settingsObj;

        so.FindProperty("btnStartShift").objectReferenceValue = btnStartShift;
        so.FindProperty("btnContinueShift").objectReferenceValue = btnContinueShift;
        so.FindProperty("btnMainMenuSettings").objectReferenceValue = btnMainMenuSettings;
        so.FindProperty("btnMainMenuSaveQuit").objectReferenceValue = btnMainMenuSaveQuit;

        so.FindProperty("btnResume").objectReferenceValue = btnResume;
        so.FindProperty("btnSettings").objectReferenceValue = btnSettings;
        so.FindProperty("btnMainMenu").objectReferenceValue = btnMainMenu;
        so.FindProperty("btnSaveAndQuit").objectReferenceValue = btnSaveQuit;

        so.FindProperty("sliderVolume").objectReferenceValue = volSlider;
        so.FindProperty("textVolumeValue").objectReferenceValue = volText;
        so.FindProperty("sliderSensitivity").objectReferenceValue = sensSlider;
        so.FindProperty("textSensitivityValue").objectReferenceValue = sensText;
        so.FindProperty("btnSettingsBack").objectReferenceValue = btnBack;
        so.ApplyModifiedProperties();

        Selection.activeGameObject = canvasObj;
        Debug.Log("<color=#00FF88>[Echo-OS]</color> Canvas_PauseMenu (Головне меню + Пауза) успішно створено за макетами Figma!");
    }

    private static void ConfigureLeftButtonsContainer(RectTransform buttonsRt, float height)
    {
        buttonsRt.anchorMin = new Vector2(0f, 0.5f);
        buttonsRt.anchorMax = new Vector2(0f, 0.5f);
        buttonsRt.pivot = new Vector2(0f, 0.5f);
        buttonsRt.anchoredPosition = new Vector2(150f, 0f);
        buttonsRt.sizeDelta = new Vector2(520f, height);

        VerticalLayoutGroup vlg = buttonsRt.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 24f;
        vlg.childAlignment = TextAnchor.MiddleLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
    }

    private static Button CreateFigmaButton(string name, string label, Transform parent, TMP_FontAsset font)
    {
        GameObject btnObj = CreateUIObject(name, parent);
        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(520f, 58f);

        Image bg = btnObj.AddComponent<Image>();
        bg.color = Color.white;

        CreateBorderLines(btnObj.transform, ButtonBorderColor, 1.5f);

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = bg;
        ColorBlock cb = btn.colors;
        cb.normalColor = ButtonBgColor;
        cb.highlightedColor = ButtonHoverColor;
        cb.pressedColor = ButtonPressedColor;
        cb.selectedColor = ButtonBgColor;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;

        GameObject txtObj = CreateUIObject("Text", btnObj.transform);
        StretchFull(txtObj.GetComponent<RectTransform>());
        TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = 26;
        tmp.color = NeonGreenText;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        if (font != null) tmp.font = font;

        return btn;
    }

    private static (Slider, TextMeshProUGUI) CreateSliderRow(
        string name, string title, float min, float max, float val,
        Transform parent, TMP_FontAsset font, float posY)
    {
        GameObject row = CreateUIObject(name, parent);
        RectTransform rowRt = row.GetComponent<RectTransform>();
        rowRt.anchorMin = new Vector2(0f, 1f);
        rowRt.anchorMax = new Vector2(1f, 1f);
        rowRt.pivot = new Vector2(0.5f, 1f);
        rowRt.anchoredPosition = new Vector2(0f, posY);
        rowRt.sizeDelta = new Vector2(-60f, 60f);

        CreateLabel("Label", title, row.transform, font, 20, new Vector2(0, 0), new Vector2(300, 26));

        TextMeshProUGUI valTmp = CreateLabel("Value", val.ToString("F2"), row.transform, font, 20,
            new Vector2(380, 0), new Vector2(120, 26));
        valTmp.alignment = TextAlignmentOptions.Right;

        // Slider
        GameObject sliderObj = CreateUIObject("Slider", row.transform);
        RectTransform sRt = sliderObj.GetComponent<RectTransform>();
        sRt.anchorMin = new Vector2(0f, 0f);
        sRt.anchorMax = new Vector2(1f, 0f);
        sRt.pivot = new Vector2(0.5f, 0f);
        sRt.anchoredPosition = new Vector2(0f, 6f);
        sRt.sizeDelta = new Vector2(0f, 20f);

        Slider slider = sliderObj.AddComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.value = val;

        GameObject bgObj = CreateUIObject("Background", sliderObj.transform);
        StretchFull(bgObj.GetComponent<RectTransform>());
        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = new Color(0.02f, 0.22f, 0.18f, 1f);

        GameObject fillArea = CreateUIObject("Fill Area", sliderObj.transform);
        StretchFull(fillArea.GetComponent<RectTransform>());
        GameObject fillObj = CreateUIObject("Fill", fillArea.transform);
        StretchFull(fillObj.GetComponent<RectTransform>());
        Image fillImg = fillObj.AddComponent<Image>();
        fillImg.color = NeonGreenText;
        slider.fillRect = fillObj.GetComponent<RectTransform>();

        GameObject handleArea = CreateUIObject("Handle Slide Area", sliderObj.transform);
        StretchFull(handleArea.GetComponent<RectTransform>());
        GameObject handleObj = CreateUIObject("Handle", handleArea.transform);
        RectTransform hRt = handleObj.GetComponent<RectTransform>();
        hRt.sizeDelta = new Vector2(16f, 26f);
        Image handleImg = handleObj.AddComponent<Image>();
        handleImg.color = Color.white;
        slider.handleRect = hRt;
        slider.targetGraphic = handleImg;

        return (slider, valTmp);
    }

    private static TextMeshProUGUI CreateLabel(string name, string text, Transform parent, TMP_FontAsset font, float size, Vector2 pos, Vector2 delta)
    {
        GameObject obj = CreateUIObject(name, parent);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = delta;

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = NeonGreenText;
        tmp.raycastTarget = false;
        if (font != null) tmp.font = font;
        return tmp;
    }

    private static void CreateBorderLines(Transform parent, Color color, float thickness)
    {
        CreateEdge("Border_Top", parent, color, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), thickness, true);
        CreateEdge("Border_Bottom", parent, color, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), thickness, true);
        CreateEdge("Border_Left", parent, color, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), thickness, false);
        CreateEdge("Border_Right", parent, color, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), thickness, false);
    }

    private static void CreateEdge(string name, Transform parent, Color color, Vector2 min, Vector2 max, Vector2 pivot, float thickness, bool horizontal)
    {
        GameObject edge = CreateUIObject(name, parent);
        RectTransform rt = edge.GetComponent<RectTransform>();
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = pivot;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = horizontal ? new Vector2(0f, thickness) : new Vector2(thickness, 0f);

        Image img = edge.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
