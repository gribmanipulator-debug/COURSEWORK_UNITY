#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;

public class TerminalUIBuilder : EditorWindow
{
    private const string UI_ROOT = "Assets/_Project/UI/Terminal/";

    [MenuItem("Tools/Розмістити весь інтерфейс монітора (Auto-Build Terminal UI)")]
    public static void BuildTerminalUI()
    {
        // 1. Знаходимо або створюємо CanvasMonitor
        GameObject canvasGo = GameObject.Find("CanvasMonitor");
        if (canvasGo == null)
        {
            canvasGo = new GameObject("CanvasMonitor", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        }

        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1300, 975);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // 2. Головний контролер монітора
        MainTerminalUI terminalScript = canvasGo.GetComponent<MainTerminalUI>();
        if (terminalScript == null) terminalScript = canvasGo.AddComponent<MainTerminalUI>();

        // Завантаження фонів
        Sprite sprSignalBg = LoadSprite(UI_ROOT + "signal/signal_bg.png");
        Sprite sprCamsBg = LoadSprite(UI_ROOT + "cams/cams_bg.png");
        Sprite sprTasksBg = LoadSprite(UI_ROOT + "tasks/tasks_bg.png");
        Sprite sprReportBg = LoadSprite(UI_ROOT + "report/report_bg.png");

        // 3. Створення 4-х головних панелей
        GameObject pSignals = GetOrCreatePanel(canvasGo.transform, "Panel_Signals", sprSignalBg);
        GameObject pCameras = GetOrCreatePanel(canvasGo.transform, "Panel_Cameras", sprCamsBg);
        GameObject pTasks = GetOrCreatePanel(canvasGo.transform, "Panel_Tasks", sprTasksBg);
        GameObject pReport = GetOrCreatePanel(canvasGo.transform, "Panel_Report", sprReportBg);

        terminalScript.panelSignals = pSignals;
        terminalScript.panelCameras = pCameras;
        terminalScript.panelTasks = pTasks;
        terminalScript.panelReport = pReport;

        // 4. Верхній спільний Header (вкладки навігації)
        // Точні координати з Figma: Y = 47 від верху, кнопки 158x51
        GameObject header = GetOrCreateChild(canvasGo.transform, "Header_Navigation");
        ClearChildren(header.transform);

        RectTransform headerRt = header.GetComponent<RectTransform>();
        headerRt.anchorMin = new Vector2(0f, 1f);
        headerRt.anchorMax = new Vector2(1f, 1f);
        headerRt.pivot = new Vector2(0f, 1f);
        headerRt.anchoredPosition = new Vector2(0f, 0f);
        headerRt.sizeDelta = new Vector2(0f, 110f);

        // 4 кнопки вкладок + 1 кнопка Вихід (ідеальна симетрія 35px зліва, 34px справа)
        Button btnSignals = CreateHeaderButton(header.transform, "Btn_Signals", 35f, "signal", terminalScript, "signals");
        Button btnCameras = CreateHeaderButton(header.transform, "Btn_Cameras", 216f, "cams", terminalScript, "cameras");
        Button btnTasks = CreateHeaderButton(header.transform, "Btn_Tasks", 397f, "tasks", terminalScript, "tasks");
        Button btnReport = CreateHeaderButton(header.transform, "Btn_Report", 579f, "report", terminalScript, "report");
        CreateExitButton(header.transform, 1108f, terminalScript);

        terminalScript.btnSignals = btnSignals.GetComponent<Image>();
        terminalScript.btnCameras = btnCameras.GetComponent<Image>();
        terminalScript.btnTasks = btnTasks.GetComponent<Image>();
        terminalScript.btnReport = btnReport.GetComponent<Image>();

        // 5. Налаштування екрану: СИГНАЛ / ДЕШИФРАТОР
        SetupSignalsPanel(pSignals.transform, terminalScript);

        // 6. Налаштування екрану: КАМЕРИ
        SetupCamerasPanel(pCameras.transform, terminalScript);

        // 7. Налаштування екрану: ЗАВДАННЯ
        SetupTasksPanel(pTasks.transform, terminalScript);

        // 8. Налаштування екрану: ЗВІТ
        SetupReportPanel(pReport.transform, terminalScript);

        // Початковий стан: активна вкладка Сигнали
        pSignals.SetActive(true);
        pCameras.SetActive(false);
        pTasks.SetActive(false);
        pReport.SetActive(false);

        EditorUtility.SetDirty(canvasGo);
        Debug.Log("<color=#4AF626>[TerminalUIBuilder]</color> Інтерфейс успішно оновлено з ідеальним вирівнюванням!");
    }

    [MenuItem("Tools/Екран монітора/Оновити тільки вкладку ЗВІТ (Build Report Panel Only)")]
    public static void BuildReportPanelOnly()
    {
        GameObject canvasGo = GameObject.Find("CanvasMonitor");
        if (canvasGo == null)
        {
            Debug.LogError("Не знайдено CanvasMonitor в сцені!");
            return;
        }

        MainTerminalUI terminalScript = canvasGo.GetComponent<MainTerminalUI>();
        Sprite sprReportBg = LoadSprite(UI_ROOT + "report/report_bg.png");
        GameObject pReport = GetOrCreatePanel(canvasGo.transform, "Panel_Report", sprReportBg);
        if (terminalScript != null) terminalScript.panelReport = pReport;

        SetupReportPanel(pReport.transform, terminalScript);
        EditorUtility.SetDirty(canvasGo);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(canvasGo.scene);
        Debug.Log("<color=#4AF626>[TerminalUIBuilder]</color> Вкладку «ЗВІТ» успішно згенеровано та налаштовано!");
    }

    private static Sprite LoadSprite(string path)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void ClearChildren(Transform parent)
    {
        int count = parent.childCount;
        for (int i = count - 1; i >= 0; i--)
        {
            DestroyImmediate(parent.GetChild(i).gameObject);
        }
    }

    private static GameObject GetOrCreateChild(Transform parent, string name)
    {
        Transform child = parent.Find(name);
        if (child != null) return child.gameObject;
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static GameObject GetOrCreatePanel(Transform parent, string name, Sprite bgSprite)
    {
        GameObject panel = GetOrCreateChild(parent, name);
        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;
        rt.anchoredPosition = Vector2.zero;

        Image img = panel.GetComponent<Image>();
        if (img == null) img = panel.AddComponent<Image>();
        img.sprite = bgSprite;
        img.color = Color.white;
        img.type = Image.Type.Simple;
        return panel;
    }

    private static Button CreateHeaderButton(Transform parent, string goName, float posX, string baseName, MainTerminalUI controller, string tabName)
    {
        GameObject go = GetOrCreateChild(parent, goName);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(posX, -47f);
        rt.sizeDelta = new Vector2(158f, 51f);

        Image img = go.GetComponent<Image>();
        if (img == null) img = go.AddComponent<Image>();

        Sprite defSprite = LoadSprite(UI_ROOT + "dafault_buttons/" + baseName + "_default.png");
        Sprite hovSprite = LoadSprite(UI_ROOT + "dafault_buttons/" + baseName + "_hover.png");
        Sprite actSprite = LoadSprite(UI_ROOT + "dafault_buttons/" + baseName + "_active.png");

        img.sprite = defSprite;

        Button btn = go.GetComponent<Button>();
        if (btn == null) btn = go.AddComponent<Button>();
        btn.transition = Selectable.Transition.SpriteSwap;
        SpriteState ss = new SpriteState();
        ss.highlightedSprite = hovSprite;
        ss.pressedSprite = actSprite;
        ss.selectedSprite = actSprite;
        btn.spriteState = ss;

        btn.onClick.RemoveAllListeners();
        UnityEditor.Events.UnityEventTools.AddStringPersistentListener(btn.onClick, controller.OpenTab, tabName);
        return btn;
    }

    private static void CreateExitButton(Transform parent, float posX, MainTerminalUI controller)
    {
        GameObject go = GetOrCreateChild(parent, "Btn_Exit");
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(posX, -47f);
        rt.sizeDelta = new Vector2(158f, 51f);

        Image img = go.GetComponent<Image>();
        if (img == null) img = go.AddComponent<Image>();

        Sprite defSprite = LoadSprite(UI_ROOT + "dafault_buttons/exit_default.png");
        Sprite hovSprite = LoadSprite(UI_ROOT + "dafault_buttons/exit_hover.png");

        img.sprite = defSprite;

        Button btn = go.GetComponent<Button>();
        if (btn == null) btn = go.AddComponent<Button>();
        btn.transition = Selectable.Transition.SpriteSwap;
        SpriteState ss = new SpriteState();
        ss.highlightedSprite = hovSprite;
        ss.pressedSprite = hovSprite;
        btn.spriteState = ss;

        btn.onClick.RemoveAllListeners();
        UnityEditor.Events.UnityEventTools.AddPersistentListener(btn.onClick, controller.ExitTerminal);
    }

    private static void SetupSignalsPanel(Transform panel, MainTerminalUI controller)
    {
        ClearChildren(panel);

        // 1. Смуга перемикача каналу (Y = 115, розмір 1232x75)
        GameObject chGo = GetOrCreateChild(panel, "Channel_Selector_Bar");
        RectTransform chRt = chGo.GetComponent<RectTransform>();
        chRt.anchorMin = new Vector2(0f, 1f);
        chRt.anchorMax = new Vector2(0f, 1f);
        chRt.pivot = new Vector2(0f, 1f);
        chRt.anchoredPosition = new Vector2(34f, -115f);
        chRt.sizeDelta = new Vector2(1232f, 75f);
        Image chImg = chGo.GetComponent<Image>();
        if (chImg == null) chImg = chGo.AddComponent<Image>();
        chImg.sprite = LoadSprite(UI_ROOT + "signal/channel1_default.png");

        // 2. Осцилограф (Розміщується точно всередині намальованої сітки signal_bg від Y=220 до 550)
        GameObject waveBox = GetOrCreateChild(panel, "Oscilloscope_Wave_Box");
        RectTransform wRt = waveBox.GetComponent<RectTransform>();
        wRt.anchorMin = new Vector2(0f, 1f);
        wRt.anchorMax = new Vector2(0f, 1f);
        wRt.pivot = new Vector2(0f, 1f);
        wRt.anchoredPosition = new Vector2(34f, -270f);
        wRt.sizeDelta = new Vector2(1232f, 260f);

        // Цільова опорна хвиля (Зелена)
        GameObject waveTarget = GetOrCreateChild(waveBox.transform, "Wave_Target_HQ");
        RectTransform wtRt = waveTarget.GetComponent<RectTransform>();
        wtRt.anchorMin = Vector2.zero;
        wtRt.anchorMax = Vector2.one;
        wtRt.sizeDelta = Vector2.zero;
        OscilloscopeWaveUI oscTarget = waveTarget.GetComponent<OscilloscopeWaveUI>();
        if (oscTarget == null) oscTarget = waveTarget.AddComponent<OscilloscopeWaveUI>();
        oscTarget.color = new Color(0.29f, 0.96f, 0.15f, 1f);
        oscTarget.frequency = 44.1f;
        oscTarget.amplitude = 35f;

        // Хвиля налаштування гравця (Жовта)
        GameObject wavePlayer = GetOrCreateChild(waveBox.transform, "Wave_Player_Tuner");
        RectTransform wpRt = wavePlayer.GetComponent<RectTransform>();
        wpRt.anchorMin = Vector2.zero;
        wpRt.anchorMax = Vector2.one;
        wpRt.sizeDelta = Vector2.zero;
        OscilloscopeWaveUI oscPlayer = wavePlayer.GetComponent<OscilloscopeWaveUI>();
        if (oscPlayer == null) oscPlayer = wavePlayer.AddComponent<OscilloscopeWaveUI>();
        oscPlayer.color = new Color(1f, 0.7f, 0f, 1f);
        oscPlayer.frequency = 25f;
        oscPlayer.amplitude = 20f;

        // 3. Блок повзунків налаштування сигналу (FREQUENCY / GAIN / PHASE)
        // Точна посадка на пікселі фону: Y = 575px, розмір 1232x124
        GameObject adjGo = GetOrCreateChild(panel, "Signal_Adjustment_Box");
        RectTransform adjRt = adjGo.GetComponent<RectTransform>();
        adjRt.anchorMin = new Vector2(0f, 1f);
        adjRt.anchorMax = new Vector2(0f, 1f);
        adjRt.pivot = new Vector2(0f, 1f);
        adjRt.anchoredPosition = new Vector2(34f, -575f);
        adjRt.sizeDelta = new Vector2(1232f, 124f);
        Image adjImg = adjGo.GetComponent<Image>();
        if (adjImg == null) adjImg = adjGo.AddComponent<Image>();
        adjImg.sprite = LoadSprite(UI_ROOT + "signal/signal_adjustment.png");

        // 4. Вікно розшифрованого коду (Починається після блоку регуляторів: Y = 720px, розмір 1232x181)
        GameObject codeGo = GetOrCreateChild(panel, "Code_Decryption_Box");
        RectTransform codeRt = codeGo.GetComponent<RectTransform>();
        codeRt.anchorMin = new Vector2(0f, 1f);
        codeRt.anchorMax = new Vector2(0f, 1f);
        codeRt.pivot = new Vector2(0f, 1f);
        codeRt.anchoredPosition = new Vector2(34f, -720f);
        codeRt.sizeDelta = new Vector2(1232f, 181f);
        Image codeImg = codeGo.GetComponent<Image>();
        if (codeImg == null) codeImg = codeGo.AddComponent<Image>();
        codeImg.sprite = LoadSprite(UI_ROOT + "signal/code_default.png");

        var codeField = typeof(MainTerminalUI).GetField("codeDisplayImage");
        if (codeField != null) codeField.SetValue(controller, codeImg);
    }

    private static void SetupCamerasPanel(Transform panel, MainTerminalUI controller)
    {
        ClearChildren(panel);

        // 1. Екран спостереження камери (RawImage)
        GameObject display = GetOrCreateChild(panel, "CameraDisplayViewport");
        RectTransform dRt = display.GetComponent<RectTransform>();
        dRt.anchorMin = new Vector2(0f, 1f);
        dRt.anchorMax = new Vector2(0f, 1f);
        dRt.pivot = new Vector2(0f, 1f);
        dRt.anchoredPosition = new Vector2(34f, -115f);
        dRt.sizeDelta = new Vector2(1232f, 600f);

        RawImage rawImg = display.GetComponent<RawImage>();
        if (rawImg == null) rawImg = display.AddComponent<RawImage>();
        rawImg.color = Color.white;
        controller.cameraDisplay = rawImg;

        // 2. Кнопка [0] ГОЛОВНИЙ ВУЗОЛ СПОСТЕРЕЖЕННЯ (ширина 1232, висота 70)
        CreateCamButton(panel, "Btn_Cam0_Node", 34f, -735f, 1232f, 70f, "cams/cam0", controller, 0);

        // 3. Чотири кнопки локацій: [1] Млини, [2] Коридори, [3] Місто, [ERR ???] Секретна (кожна 300x70)
        CreateCamButton(panel, "Btn_Cam1_Windmills", 34f, -820f, 300f, 70f, "cams/cam1", controller, 1);
        CreateCamButton(panel, "Btn_Cam2_Corridors", 345f, -820f, 300f, 70f, "cams/cam2", controller, 2);
        CreateCamButton(panel, "Btn_Cam3_City", 655f, -820f, 300f, 70f, "cams/cam3", controller, 3);
        CreateCamButton(panel, "Btn_Cam_Secret", 965f, -820f, 300f, 70f, "cams/secret", controller, 0);
    }

    [MenuItem("Tools/Echo-OS/Зібрати вкладку ЗАВДАННЯ (Build Tasks Tab)")]
    public static void BuildTasksTabOnly()
    {
        GameObject canvasGo = GameObject.Find("CanvasMonitor");
        if (canvasGo == null)
        {
            Debug.LogError("Не знайдено CanvasMonitor у сцені!");
            return;
        }

        MainTerminalUI terminalScript = canvasGo.GetComponent<MainTerminalUI>();
        if (terminalScript == null) terminalScript = canvasGo.AddComponent<MainTerminalUI>();

        Sprite sprTasksBg = LoadSprite(UI_ROOT + "tasks/tasks_bg.png");
        GameObject pTasks = GetOrCreatePanel(canvasGo.transform, "Panel_Tasks", sprTasksBg);
        terminalScript.panelTasks = pTasks;

        SetupTasksPanel(pTasks.transform, terminalScript);
        EditorUtility.SetDirty(terminalScript);
        EditorUtility.SetDirty(canvasGo);
        Debug.Log("Вкладку ЗАВДАННЯ успішно зібрано та підключено!");
    }

    private static void SetupTasksPanel(Transform panel, MainTerminalUI controller)
    {
        ClearChildren(panel);

        Sprite sprActive = LoadSprite(UI_ROOT + "tasks/task_active.png");
        Sprite sprDone = LoadSprite(UI_ROOT + "tasks/task_done.png");
        Sprite sprLocked = LoadSprite(UI_ROOT + "tasks/task_locked.png");

        if (controller != null)
        {
            controller.sprTaskActive = sprActive;
            controller.sprTaskDone = sprDone;
            controller.sprTaskLocked = sprLocked;
            controller.tasksList.Clear();
        }

        // Заголовок
        GameObject hGo = GetOrCreateChild(panel, "Text_Tasks_Header");
        RectTransform hRt = hGo.GetComponent<RectTransform>();
        hRt.anchorMin = new Vector2(0f, 1f);
        hRt.anchorMax = new Vector2(0f, 1f);
        hRt.pivot = new Vector2(0f, 1f);
        hRt.anchoredPosition = new Vector2(58f, -95f);
        hRt.sizeDelta = new Vector2(650f, 35f);
        TMPro.TextMeshProUGUI hTmp = hGo.GetComponent<TMPro.TextMeshProUGUI>();
        if (hTmp == null) hTmp = hGo.AddComponent<TMPro.TextMeshProUGUI>();
        hTmp.text = "> РОБОЧИЙ ЛИСТ ОПЕРАТОРА НА ЗМІНУ #01:";
        hTmp.fontSize = 20f;
        hTmp.color = new Color(0.29f, 0.96f, 0.15f, 1f);
        if (controller != null) controller.textTasksHeader = hTmp;

        // Лічильник прогресу
        GameObject pGo = GetOrCreateChild(panel, "Text_Tasks_Progress");
        RectTransform pRt = pGo.GetComponent<RectTransform>();
        pRt.anchorMin = new Vector2(1f, 1f);
        pRt.anchorMax = new Vector2(1f, 1f);
        pRt.pivot = new Vector2(1f, 1f);
        pRt.anchoredPosition = new Vector2(-58f, -95f);
        pRt.sizeDelta = new Vector2(450f, 35f);
        TMPro.TextMeshProUGUI pTmp = pGo.GetComponent<TMPro.TextMeshProUGUI>();
        if (pTmp == null) pTmp = pGo.AddComponent<TMPro.TextMeshProUGUI>();
        pTmp.alignment = TMPro.TextAlignmentOptions.Right;
        pTmp.text = "ПРОГРЕС: 0 / 4 [В ПРОЦЕСІ]";
        pTmp.fontSize = 20f;
        pTmp.color = new Color(1f, 0.75f, 0.15f, 1f);
        if (controller != null) controller.textTasksProgress = pTmp;

        string[] defaultDescriptions = new string[]
        {
            "1. Дешифрувати код доступу та відкрити гермодвері сектору",
            "2. Дослідити сектор та відновити подачу електроенергії",
            "3. Синхронізувати турбіни та перевірити стабільність напруги",
            "4. Заповнити підсумковий щоденний звіт керівництву (вкладка 4)"
        };

        float[] taskY = new float[] { -145f, -255f, -365f, -475f };
        for (int i = 0; i < taskY.Length; i++)
        {
            GameObject tGo = GetOrCreateChild(panel, $"Task_Item_{i + 1}");
            RectTransform rt = tGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(58f, taskY[i]);
            rt.sizeDelta = new Vector2(1184f, 89f);

            Image img = tGo.GetComponent<Image>();
            if (img == null) img = tGo.AddComponent<Image>();
            img.sprite = (i == 0) ? sprActive : sprLocked;

            // Текст всередині смуги
            GameObject txtGo = GetOrCreateChild(tGo.transform, "Text_Description");
            RectTransform txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.pivot = new Vector2(0.5f, 0.5f);
            txtRt.offsetMin = new Vector2(35f, 0f);
            txtRt.offsetMax = new Vector2(-35f, 0f);

            TMPro.TextMeshProUGUI tTmp = txtGo.GetComponent<TMPro.TextMeshProUGUI>();
            if (tTmp == null) tTmp = txtGo.AddComponent<TMPro.TextMeshProUGUI>();
            tTmp.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
            tTmp.fontSize = 20f;

            Button btn = tGo.GetComponent<Button>();
            if (btn == null) btn = tGo.AddComponent<Button>();

            TaskItemUI taskItem = tGo.GetComponent<TaskItemUI>();
            if (taskItem == null) taskItem = tGo.AddComponent<TaskItemUI>();
            taskItem.backgroundImage = img;
            taskItem.taskText = tTmp;
            taskItem.clickButton = btn;
            taskItem.taskDescription = defaultDescriptions[i];
            taskItem.sprActive = sprActive;
            taskItem.sprDone = sprDone;
            taskItem.SetCompleted(false);

            if (controller != null)
            {
                controller.tasksList.Add(taskItem);
            }
        }

        if (controller != null)
        {
            controller.UpdateTasksUI();
        }
    }

    private static void SetupReportPanel(Transform panel, MainTerminalUI controller)
    {
        ClearChildren(panel);

        TMPro.TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/TextMesh Pro/Fonts/Fixedsys_SDF.asset");

        // 1. Блок вибору сектора «1. ВІДКРИТО ДОСТУП ДО СЕКТОРУ:»
        GameObject sectorRow = GetOrCreateChild(panel, "Report_Sector_Selector");
        RectTransform sRowRt = sectorRow.GetComponent<RectTransform>();
        sRowRt.anchorMin = new Vector2(0f, 1f);
        sRowRt.anchorMax = new Vector2(0f, 1f);
        sRowRt.pivot = new Vector2(0f, 1f);
        sRowRt.anchoredPosition = new Vector2(34f, -225f);
        sRowRt.sizeDelta = new Vector2(1232f, 44f);

        Image sRowImg = sectorRow.GetComponent<Image>();
        if (sRowImg == null) sRowImg = sectorRow.AddComponent<Image>();
        sRowImg.color = new Color(0.06f, 0.03f, 0.01f, 1f); // Перекриває статичний текст на фоні

        ReportSectorSelector selector = sectorRow.GetComponent<ReportSectorSelector>();
        if (selector == null) selector = sectorRow.AddComponent<ReportSectorSelector>();

        // Кнопка [ < ]
        GameObject btnPrevGo = GetOrCreateChild(sectorRow.transform, "Btn_Sector_Prev");
        RectTransform bpRt = btnPrevGo.GetComponent<RectTransform>();
        bpRt.anchorMin = new Vector2(0f, 0.5f);
        bpRt.anchorMax = new Vector2(0f, 0.5f);
        bpRt.pivot = new Vector2(0f, 0.5f);
        bpRt.anchoredPosition = new Vector2(10f, 0f);
        bpRt.sizeDelta = new Vector2(40f, 36f);

        Image bpImg = btnPrevGo.GetComponent<Image>();
        if (bpImg == null) bpImg = btnPrevGo.AddComponent<Image>();
        bpImg.color = new Color(0.12f, 0.25f, 0.12f, 0.5f);
        Button bpBtn = btnPrevGo.GetComponent<Button>();
        if (bpBtn == null) bpBtn = btnPrevGo.AddComponent<Button>();

        GameObject bpTxtGo = GetOrCreateChild(btnPrevGo.transform, "Text");
        TMPro.TextMeshProUGUI bpTxt = bpTxtGo.GetComponent<TMPro.TextMeshProUGUI>();
        if (bpTxt == null) bpTxt = bpTxtGo.AddComponent<TMPro.TextMeshProUGUI>();
        bpTxt.text = "<";
        bpTxt.alignment = TMPro.TextAlignmentOptions.Center;
        bpTxt.fontSize = 24f;
        bpTxt.color = new Color(0.29f, 0.96f, 0.15f, 1f);
        if (font != null) bpTxt.font = font;

        // Текст обраного сектора
        GameObject txtSectorGo = GetOrCreateChild(sectorRow.transform, "Text_CurrentSector");
        RectTransform tsRt = txtSectorGo.GetComponent<RectTransform>();
        tsRt.anchorMin = new Vector2(0f, 0.5f);
        tsRt.anchorMax = new Vector2(0f, 0.5f);
        tsRt.pivot = new Vector2(0f, 0.5f);
        tsRt.anchoredPosition = new Vector2(60f, 0f);
        tsRt.sizeDelta = new Vector2(850f, 36f);

        TMPro.TextMeshProUGUI tsTmp = txtSectorGo.GetComponent<TMPro.TextMeshProUGUI>();
        if (tsTmp == null) tsTmp = txtSectorGo.AddComponent<TMPro.TextMeshProUGUI>();
        tsTmp.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
        tsTmp.text = "Сектор 01 // Поле Вітряків (Windmills)";
        tsTmp.fontSize = 20f;
        tsTmp.color = new Color(0.29f, 0.96f, 0.15f, 1f);
        if (font != null) tsTmp.font = font;

        // Кнопка [ > ]
        GameObject btnNextGo = GetOrCreateChild(sectorRow.transform, "Btn_Sector_Next");
        RectTransform bnRt = btnNextGo.GetComponent<RectTransform>();
        bnRt.anchorMin = new Vector2(0f, 0.5f);
        bnRt.anchorMax = new Vector2(0f, 0.5f);
        bnRt.pivot = new Vector2(0f, 0.5f);
        bnRt.anchoredPosition = new Vector2(920f, 0f);
        bnRt.sizeDelta = new Vector2(40f, 36f);

        Image bnImg = btnNextGo.GetComponent<Image>();
        if (bnImg == null) bnImg = btnNextGo.AddComponent<Image>();
        bnImg.color = new Color(0.12f, 0.25f, 0.12f, 0.5f);
        Button bnBtn = btnNextGo.GetComponent<Button>();
        if (bnBtn == null) bnBtn = btnNextGo.AddComponent<Button>();

        GameObject bnTxtGo = GetOrCreateChild(btnNextGo.transform, "Text");
        TMPro.TextMeshProUGUI bnTxt = bnTxtGo.GetComponent<TMPro.TextMeshProUGUI>();
        if (bnTxt == null) bnTxt = bnTxtGo.AddComponent<TMPro.TextMeshProUGUI>();
        bnTxt.text = ">";
        bnTxt.alignment = TMPro.TextAlignmentOptions.Center;
        bnTxt.fontSize = 24f;
        bnTxt.color = new Color(0.29f, 0.96f, 0.15f, 1f);
        if (font != null) bnTxt.font = font;

        // Прив'язка до селектора
        selector.btnPrev = bpBtn;
        selector.btnNext = bnBtn;
        selector.textCurrentSector = tsTmp;
        if (controller != null) controller.reportSectorSelector = selector;

        // 2. 6 чекбоксів завдань (task1..6)
        if (controller != null) controller.reportTasks = new ReportTaskToggle[6];
        float[] reportY = new float[] { -310f, -375f, -440f, -505f, -570f, -635f };
        for (int i = 0; i < reportY.Length; i++)
        {
            int index = i + 1;
            GameObject item = GetOrCreateChild(panel, $"Report_Task_{index}");
            RectTransform rt = item.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(52f, reportY[i]);
            rt.sizeDelta = new Vector2(1197f, 48f);

            Image img = item.GetComponent<Image>();
            if (img == null) img = item.AddComponent<Image>();

            Sprite sprDef = LoadSprite(UI_ROOT + $"report/task{index}_default.png");
            Sprite sprAct = LoadSprite(UI_ROOT + $"report/task{index}_active.png");
            img.sprite = sprDef;

            Button btn = item.GetComponent<Button>();
            if (btn == null) btn = item.AddComponent<Button>();

            ReportTaskToggle toggle = item.GetComponent<ReportTaskToggle>();
            if (toggle == null) toggle = item.AddComponent<ReportTaskToggle>();
            toggle.taskImage = img;
            toggle.taskButton = btn;
            toggle.sprDefault = sprDef;
            toggle.sprActive = sprAct;
            if (controller != null) controller.reportTasks[i] = toggle;
        }

        // 3. Кнопка [НАДІСЛАТИ ЗВІТ ДО КЕРІВНИЦТВА]
        GameObject btnSend = GetOrCreateChild(panel, "Btn_SubmitReport");
        RectTransform sRt = btnSend.GetComponent<RectTransform>();
        sRt.anchorMin = new Vector2(0f, 1f);
        sRt.anchorMax = new Vector2(0f, 1f);
        sRt.pivot = new Vector2(0f, 1f);
        sRt.anchoredPosition = new Vector2(34f, -815f);
        sRt.sizeDelta = new Vector2(1232f, 68f);

        Image sImg = btnSend.GetComponent<Image>();
        if (sImg == null) sImg = btnSend.AddComponent<Image>();
        sImg.sprite = LoadSprite(UI_ROOT + "report/send_default.png");

        Button sBtn = btnSend.GetComponent<Button>();
        if (sBtn == null) sBtn = btnSend.AddComponent<Button>();
        sBtn.transition = Selectable.Transition.SpriteSwap;
        SpriteState sSs = new SpriteState();
        sSs.highlightedSprite = LoadSprite(UI_ROOT + "report/send_active.png");
        sSs.pressedSprite = LoadSprite(UI_ROOT + "report/send_active.png");
        sBtn.spriteState = sSs;

        if (controller != null)
        {
            controller.btnSubmitReport = sBtn;
            sBtn.onClick.RemoveAllListeners();
            UnityEditor.Events.UnityEventTools.AddPersistentListener(sBtn.onClick, controller.SubmitReport);
        }

        // 4. Панель результату відправки звіту (Report Result Screen Overlay)
        GameObject resultPanel = GetOrCreateChild(panel, "Panel_ReportResult");
        RectTransform rpRt = resultPanel.GetComponent<RectTransform>();
        rpRt.anchorMin = Vector2.zero;
        rpRt.anchorMax = Vector2.one;
        rpRt.pivot = new Vector2(0.5f, 0.5f);
        rpRt.offsetMin = Vector2.zero;
        rpRt.offsetMax = Vector2.zero;

        Image rpImg = resultPanel.GetComponent<Image>();
        if (rpImg == null) rpImg = resultPanel.AddComponent<Image>();
        rpImg.color = new Color(0.04f, 0.08f, 0.04f, 0.98f); // Напівпрозорий темно-зелений фон терміналу

        // Заголовок результату
        GameObject hResGo = GetOrCreateChild(resultPanel.transform, "Text_Result_Header");
        RectTransform hResRt = hResGo.GetComponent<RectTransform>();
        hResRt.anchorMin = new Vector2(0f, 1f);
        hResRt.anchorMax = new Vector2(1f, 1f);
        hResRt.pivot = new Vector2(0.5f, 1f);
        hResRt.anchoredPosition = new Vector2(0f, -120f);
        hResRt.sizeDelta = new Vector2(1100f, 60f);

        TMPro.TextMeshProUGUI hResTmp = hResGo.GetComponent<TMPro.TextMeshProUGUI>();
        if (hResTmp == null) hResTmp = hResGo.AddComponent<TMPro.TextMeshProUGUI>();
        hResTmp.alignment = TMPro.TextAlignmentOptions.Center;
        hResTmp.fontSize = 24f;
        hResTmp.color = new Color(0.29f, 0.96f, 0.15f, 1f);
        if (font != null) hResTmp.font = font;

        // Деталі / Тіло результату
        GameObject dResGo = GetOrCreateChild(resultPanel.transform, "Text_Result_Details");
        RectTransform dResRt = dResGo.GetComponent<RectTransform>();
        dResRt.anchorMin = new Vector2(0f, 1f);
        dResRt.anchorMax = new Vector2(1f, 1f);
        dResRt.pivot = new Vector2(0.5f, 1f);
        dResRt.anchoredPosition = new Vector2(0f, -220f);
        dResRt.sizeDelta = new Vector2(1100f, 400f);

        TMPro.TextMeshProUGUI dResTmp = dResGo.GetComponent<TMPro.TextMeshProUGUI>();
        if (dResTmp == null) dResTmp = dResGo.AddComponent<TMPro.TextMeshProUGUI>();
        dResTmp.alignment = TMPro.TextAlignmentOptions.TopLeft;
        dResTmp.fontSize = 20f;
        dResTmp.color = new Color(0.29f, 0.96f, 0.15f, 1f);
        if (font != null) dResTmp.font = font;

        Sprite sprRetryDef = LoadSprite(UI_ROOT + "report/retry_default.png");
        Sprite sprRetryAct = LoadSprite(UI_ROOT + "report/retry_active.png");
        Sprite sprFinishDef = LoadSprite(UI_ROOT + "report/finish_default.png");
        Sprite sprFinishAct = LoadSprite(UI_ROOT + "report/finish_active.png");

        // Кнопка [ СФОРМУВАТИ ЗВІТ ЗАНОВО ] (Retry)
        GameObject btnRetryGo = GetOrCreateChild(resultPanel.transform, "Btn_Report_Retry");
        RectTransform brRt = btnRetryGo.GetComponent<RectTransform>();
        brRt.anchorMin = new Vector2(0.5f, 0f);
        brRt.anchorMax = new Vector2(0.5f, 0f);
        brRt.pivot = new Vector2(0.5f, 0f);
        brRt.anchoredPosition = new Vector2(0f, 90f);
        brRt.sizeDelta = new Vector2(1024f, 56f);

        Image brImg = btnRetryGo.GetComponent<Image>();
        if (brImg == null) brImg = btnRetryGo.AddComponent<Image>();
        brImg.sprite = sprRetryDef;
        brImg.color = Color.white;

        Button brBtn = btnRetryGo.GetComponent<Button>();
        if (brBtn == null) brBtn = btnRetryGo.AddComponent<Button>();
        brBtn.transition = Selectable.Transition.SpriteSwap;
        SpriteState brSs = new SpriteState();
        brSs.highlightedSprite = sprRetryAct;
        brSs.pressedSprite = sprRetryAct;
        brBtn.spriteState = brSs;

        Transform oldRetryTxt = btnRetryGo.transform.Find("Text");
        if (oldRetryTxt != null) Object.DestroyImmediate(oldRetryTxt.gameObject);
        Transform oldRetryTmp = btnRetryGo.transform.Find("Text (TMP)");
        if (oldRetryTmp != null) Object.DestroyImmediate(oldRetryTmp.gameObject);

        // Кнопка [ ЗАКРИТИ ЗМІНУ ТА ВИЙТИ ] (Confirm / Finish)
        GameObject btnConfirmGo = GetOrCreateChild(resultPanel.transform, "Btn_Report_Confirm");
        RectTransform bcRt = btnConfirmGo.GetComponent<RectTransform>();
        bcRt.anchorMin = new Vector2(0.5f, 0f);
        bcRt.anchorMax = new Vector2(0.5f, 0f);
        bcRt.pivot = new Vector2(0.5f, 0f);
        bcRt.anchoredPosition = new Vector2(0f, 90f);
        bcRt.sizeDelta = new Vector2(1024f, 56f);

        Image bcImg = btnConfirmGo.GetComponent<Image>();
        if (bcImg == null) bcImg = btnConfirmGo.AddComponent<Image>();
        bcImg.sprite = sprFinishDef;
        bcImg.color = Color.white;

        Button bcBtn = btnConfirmGo.GetComponent<Button>();
        if (bcBtn == null) bcBtn = btnConfirmGo.AddComponent<Button>();
        bcBtn.transition = Selectable.Transition.SpriteSwap;
        SpriteState bcSs = new SpriteState();
        bcSs.highlightedSprite = sprFinishAct;
        bcSs.pressedSprite = sprFinishAct;
        bcBtn.spriteState = bcSs;

        Transform oldConfirmTxt = btnConfirmGo.transform.Find("Text");
        if (oldConfirmTxt != null) Object.DestroyImmediate(oldConfirmTxt.gameObject);
        Transform oldConfirmTmp = btnConfirmGo.transform.Find("Text (TMP)");
        if (oldConfirmTmp != null) Object.DestroyImmediate(oldConfirmTmp.gameObject);

        // Прив'язка до контролера
        if (controller != null)
        {
            controller.panelReportResult = resultPanel;
            controller.textReportResultHeader = hResTmp;
            controller.textReportResultDetails = dResTmp;
            controller.btnReportRetry = brBtn;
            controller.btnReportConfirm = bcBtn;

            brBtn.onClick.RemoveAllListeners();
            UnityEditor.Events.UnityEventTools.AddPersistentListener(brBtn.onClick, controller.RetryReport);

            bcBtn.onClick.RemoveAllListeners();
            UnityEditor.Events.UnityEventTools.AddPersistentListener(bcBtn.onClick, controller.ConfirmReportAndAdvance);
        }

        // За замовчуванням екран результату прихований
        resultPanel.SetActive(false);
    }

    private static void CreateCamButton(Transform parent, string goName, float posX, float posY, float width, float height, string spritePrefix, MainTerminalUI controller, int camIndex)
    {
        GameObject go = GetOrCreateChild(parent, goName);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(posX, posY);
        rt.sizeDelta = new Vector2(width, height);

        Image img = go.GetComponent<Image>();
        if (img == null) img = go.AddComponent<Image>();
        img.sprite = LoadSprite(UI_ROOT + spritePrefix + "_default.png");

        Button btn = go.GetComponent<Button>();
        if (btn == null) btn = go.AddComponent<Button>();
        btn.transition = Selectable.Transition.SpriteSwap;
        SpriteState ss = new SpriteState();
        ss.highlightedSprite = LoadSprite(UI_ROOT + spritePrefix + "_active.png");
        ss.pressedSprite = LoadSprite(UI_ROOT + spritePrefix + "_active.png");
        btn.spriteState = ss;

        btn.onClick.RemoveAllListeners();
        UnityEditor.Events.UnityEventTools.AddIntPersistentListener(btn.onClick, controller.SwitchCamera, camIndex);
    }
}
#endif
