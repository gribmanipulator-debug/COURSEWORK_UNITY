using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Автоматично створює та підключає в активній сцені систему орбітальної кат-сцени та компактних субтитрів.
/// Видаляє зайве згенероване меню (якщо було) і прив'язується до існуючого меню в сцені.
/// Запуск: меню вгорі Unity -> Echo-OS -> Створити початкову кат-сцену та субтитри
/// </summary>
public class IntroCutsceneBuilder : Editor
{
    private const string SystemObjectName = "IntroCutsceneSystem";
    private const string SubtitlesCanvasName = "Canvas_CutsceneSubtitles";
    private const string OldMenuCanvasName = "Canvas_StartMenu";

    [MenuItem("Echo-OS/Створити початкову кат-сцену та субтитри")]
    public static void BuildIntroCutscene()
    {
        DestroyIfExists(SystemObjectName);
        DestroyIfExists(SubtitlesCanvasName);
        DestroyIfExists(OldMenuCanvasName);

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Fonts/Fixedsys_SDF.asset");

        Camera playerCam = FindPlayerCamera();
        Vector3 basePos = playerCam != null ? playerCam.transform.position : Vector3.zero;
        Vector3 forward = playerCam != null ? playerCam.transform.forward : Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

        // 1. Головний об'єкт кат-сцени
        GameObject systemObj = new GameObject(SystemObjectName);
        Undo.RegisterCreatedObjectUndo(systemObj, "Create Intro Cutscene System");
        IntroCutsceneController controller = systemObj.AddComponent<IntroCutsceneController>();

        // 2. Точки руху (трішки зміщена позиція + легкий нахил на локацію)
        GameObject startPointObj = new GameObject("CutsceneStartPoint");
        startPointObj.transform.SetParent(systemObj.transform, false);
        startPointObj.transform.position = basePos - forward * 50f + right * 14f + Vector3.up * 24f;

        GameObject endPointObj = new GameObject("CutsceneEndPoint");
        endPointObj.transform.SetParent(systemObj.transform, false);
        endPointObj.transform.position = basePos - forward * 8f + right * 2f + Vector3.up * 3f;

        GameObject lookTargetObj = new GameObject("CutsceneLookTarget");
        lookTargetObj.transform.SetParent(systemObj.transform, false);
        lookTargetObj.transform.position = basePos + forward * 3f + Vector3.up * 1.2f;

        startPointObj.transform.LookAt(lookTargetObj.transform);
        startPointObj.transform.Rotate(4f, 0f, 0f, Space.Self);
        endPointObj.transform.LookAt(lookTargetObj.transform);

        // 3. Камера кат-сцени
        GameObject camObj = new GameObject("CutsceneCamera");
        camObj.transform.SetParent(systemObj.transform, false);
        camObj.transform.SetPositionAndRotation(startPointObj.transform.position, startPointObj.transform.rotation);

        Camera cutsceneCam = camObj.AddComponent<Camera>();
        if (playerCam != null)
        {
            cutsceneCam.fieldOfView = playerCam.fieldOfView;
            cutsceneCam.nearClipPlane = playerCam.nearClipPlane;
            cutsceneCam.farClipPlane = playerCam.farClipPlane;

            UniversalAdditionalCameraData playerUrp = playerCam.GetUniversalAdditionalCameraData();
            UniversalAdditionalCameraData cutsceneUrp = cutsceneCam.GetUniversalAdditionalCameraData();
            if (playerUrp != null && cutsceneUrp != null)
            {
                cutsceneUrp.renderPostProcessing = playerUrp.renderPostProcessing;
                cutsceneUrp.volumeLayerMask = playerUrp.volumeLayerMask;
                cutsceneUrp.volumeTrigger = playerUrp.volumeTrigger;
                cutsceneUrp.antialiasing = playerUrp.antialiasing;
                cutsceneUrp.antialiasingQuality = playerUrp.antialiasingQuality;
                cutsceneUrp.renderShadows = playerUrp.renderShadows;
                cutsceneUrp.dithering = playerUrp.dithering;
            }
        }
        camObj.AddComponent<AudioListener>();

        // 4. Компактний Canvas субтитрів
        CutsceneSubtitlesUI subtitlesUI = CreateSubtitlesCanvas(font, out TMP_Text tmpText, out CanvasGroup subCanvasGroup);
        WireSubtitles(subtitlesUI, tmpText, subCanvasGroup);

        // 5. Шукаємо існуючу кнопку Play/Start у сцені
        Button existingPlayBtn = FindExistingPlayButton(out GameObject existingMenuRoot);

        // 6. Прив'язка контролера кат-сцени
        WireController(
            controller,
            cutsceneCam,
            playerCam,
            startPointObj.transform,
            endPointObj.transform,
            lookTargetObj.transform,
            subtitlesUI,
            existingPlayBtn,
            existingMenuRoot);

        if (!Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        Selection.activeGameObject = systemObj;

        string menuInfo = existingPlayBtn != null
            ? $"Знайдено та прив'язано кнопку меню: {existingPlayBtn.name}"
            : "Кнопку Play готового меню не знайдено автоматично — перетягни її вручну в External Play Button та панель меню в External Menu Root на IntroCutsceneSystem.";

        Debug.Log($"[IntroCutsceneBuilder] Орбітальну кат-сцену та компактні субтитри оновлено! {menuInfo}");
    }

    private static CutsceneSubtitlesUI CreateSubtitlesCanvas(TMP_FontAsset font, out TMP_Text tmpText, out CanvasGroup canvasGroup)
    {
        GameObject canvasObj = CreateScreenCanvas(SubtitlesCanvasName, 50);
        CutsceneSubtitlesUI subtitlesUI = canvasObj.AddComponent<CutsceneSubtitlesUI>();

        GameObject panelObj = new GameObject("SubtitlePanel", typeof(RectTransform));
        panelObj.transform.SetParent(canvasObj.transform, false);
        RectTransform panelRt = panelObj.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0.5f, 0f);
        panelRt.anchorMax = new Vector2(0.5f, 0f);
        panelRt.pivot = new Vector2(0.5f, 0f);
        panelRt.anchoredPosition = new Vector2(0f, 38f);
        panelRt.sizeDelta = new Vector2(760f, 70f);

        canvasGroup = panelObj.AddComponent<CanvasGroup>();

        GameObject textObj = new GameObject("SubtitleText", typeof(RectTransform));
        textObj.transform.SetParent(panelObj.transform, false);
        RectTransform textRt = textObj.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(18f, 8f);
        textRt.offsetMax = new Vector2(-18f, -8f);

        TextMeshProUGUI textMesh = textObj.AddComponent<TextMeshProUGUI>();
        if (font != null) textMesh.font = font;
        textMesh.fontSize = 22f;
        textMesh.color = new Color(0.92f, 0.98f, 0.95f, 1f);
        textMesh.alignment = TextAlignmentOptions.MidlineLeft;
        textMesh.textWrappingMode = TextWrappingModes.Normal;
        textMesh.raycastTarget = false;
        textMesh.text = string.Empty;

        tmpText = textMesh;
        return subtitlesUI;
    }

    private static GameObject CreateScreenCanvas(string name, int sortingOrder)
    {
        GameObject canvasObj = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(canvasObj, "Create " + name);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();
        return canvasObj;
    }

    private static void WireSubtitles(CutsceneSubtitlesUI subtitlesUI, TMP_Text tmpText, CanvasGroup canvasGroup)
    {
        SerializedObject so = new SerializedObject(subtitlesUI);
        so.FindProperty("subtitleText").objectReferenceValue = tmpText;
        so.FindProperty("canvasGroup").objectReferenceValue = canvasGroup;

        SerializedProperty linesProp = so.FindProperty("lines");
        linesProp.ClearArray();
        AddSubtitleLine(linesProp, 0, "Марк (думки): «Нарешті дістався. Стара нафтобаза... і ні душі навколо».", 0.4f, 2.2f);
        AddSubtitleLine(linesProp, 1, "Диспетчер «CENTRAL» (рація, з перешкодами): «Увага. Оператор OP-8492, прибуття зафіксовано. Вітаємо на зміні».", 0.25f, 2.5f);
        AddSubtitleLine(linesProp, 2, "Марк: «Прийом. Навколо порожньо, попередньої зміни не видно. Тут точно все гаразд?»", 0.25f, 2.3f);
        AddSubtitleLine(linesProp, 3, "Диспетчер «CENTRAL»: «Попередній персонал переведено. Зайві питання не передбачені контрактом».", 0.25f, 2.3f);
        AddSubtitleLine(linesProp, 4, "Диспетчер «CENTRAL»: «Твоє завдання просте: тримати базу в робочому стані, перевіряти показники та звітувати».", 0.2f, 2.5f);
        AddSubtitleLine(linesProp, 5, "Марк (думки): «Глушина, залізо й дивний гул під ногами... Але гроші самі себе не зароблять».", 0.3f, 2.3f);
        AddSubtitleLine(linesProp, 6, "Диспетчер «CENTRAL»: «Прохід у технічні зони обмежено. Дотримуйся інструкцій на терміналі».", 0.25f, 2.2f);
        AddSubtitleLine(linesProp, 7, "Диспетчер «CENTRAL»: «Зміна розпочалась. Перший список завдань уже чекає в операторській».", 0.2f, 2.3f);
        AddSubtitleLine(linesProp, 8, "Марк: «Зрозумів. Заходжу всередину й беруся до роботи».", 0.25f, 2.0f);

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void AddSubtitleLine(SerializedProperty linesProp, int index, string text, float delayBefore, float duration)
    {
        linesProp.InsertArrayElementAtIndex(index);
        SerializedProperty element = linesProp.GetArrayElementAtIndex(index);
        element.FindPropertyRelative("text").stringValue = text;
        element.FindPropertyRelative("delayBefore").floatValue = delayBefore;
        element.FindPropertyRelative("duration").floatValue = duration;
    }

    private static void WireController(
        IntroCutsceneController controller,
        Camera cutsceneCam,
        Camera playerCam,
        Transform startPoint,
        Transform endPoint,
        Transform lookTarget,
        CutsceneSubtitlesUI subtitlesUI,
        Button externalPlayButton,
        GameObject externalMenuRoot)
    {
        SerializedObject so = new SerializedObject(controller);
        so.FindProperty("cutsceneCamera").objectReferenceValue = cutsceneCam;
        so.FindProperty("playerCamera").objectReferenceValue = playerCam;
        so.FindProperty("startPoint").objectReferenceValue = startPoint;
        so.FindProperty("endPoint").objectReferenceValue = endPoint;
        so.FindProperty("lookAtTarget").objectReferenceValue = lookTarget;
        so.FindProperty("subtitlesUI").objectReferenceValue = subtitlesUI;
        so.FindProperty("externalPlayButton").objectReferenceValue = externalPlayButton;
        so.FindProperty("externalMenuRoot").objectReferenceValue = externalMenuRoot;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Button FindExistingPlayButton(out GameObject menuRoot)
    {
        menuRoot = null;
        Button[] allButtons = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        // 1. Шукаємо кнопку [ПРОДОВЖИТИ] (Btn_Resume) у готовому меню Canvas_PauseMenu
        GameObject pauseCanvas = GameObject.Find("Canvas_PauseMenu");
        if (pauseCanvas != null)
        {
            foreach (Button btn in pauseCanvas.GetComponentsInChildren<Button>(true))
            {
                if (btn.name == "Btn_Resume")
                {
                    // PauseMenuController сам керує відкриттям/закриттям PauseRoot, тому menuRoot залишаємо null
                    return btn;
                }
            }
        }

        // 2. Резервний пошук іншої кнопки Play/Start у сцені
        foreach (Button btn in allButtons)
        {
            string n = btn.name.ToLowerInvariant();
            if (n.Contains("play") || n.Contains("start") || n.Contains("грати") || n.Contains("почати"))
            {
                Canvas parentCanvas = btn.GetComponentInParent<Canvas>(true);
                if (parentCanvas != null && parentCanvas.name != "Canvas_PauseMenu" && parentCanvas.name != "CanvasMonitor")
                {
                    menuRoot = parentCanvas.gameObject;
                    return btn;
                }
            }
        }

        return null;
    }

    private static Camera FindPlayerCamera()
    {
        PlayerLook look = Object.FindFirstObjectByType<PlayerLook>();
        if (look != null)
        {
            Camera cam = look.GetComponentInChildren<Camera>(true);
            if (cam != null) return cam;
        }

        return Camera.main;
    }

    private static void DestroyIfExists(string objectName)
    {
        GameObject existing = GameObject.Find(objectName);
        if (existing != null)
        {
            Undo.DestroyObjectImmediate(existing);
        }
    }
}
