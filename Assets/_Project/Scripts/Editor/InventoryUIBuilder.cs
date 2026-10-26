#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using TMPro;

public class InventoryUIBuilder : EditorWindow
{
    private const string PATH_SLOT_DEF = "Assets/_Project/UI/Inventory/slot_default.png";
    private const string PATH_SLOT_ACT = "Assets/_Project/UI/Inventory/slot_active.png";
    private const string PATH_FONT = "Assets/TextMesh Pro/Fonts/Fixedsys_SDF.asset";

    [MenuItem("Tools/Розмістити 4-слотовий інвентар на екрані (Build Player Hotbar UI)")]
    public static void BuildHotbarUI()
    {
        // 1. Переконуємось, що текстури налаштовані як Sprite
        ForceTextureToSprite(PATH_SLOT_DEF);
        ForceTextureToSprite(PATH_SLOT_ACT);

        Sprite sprDefault = AssetDatabase.LoadAssetAtPath<Sprite>(PATH_SLOT_DEF);
        Sprite sprActive = AssetDatabase.LoadAssetAtPath<Sprite>(PATH_SLOT_ACT);
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PATH_FONT);

        // 2. Знаходимо або створюємо Canvas
        Canvas canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            GameObject cGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = cGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = cGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
        }

        GameObject canvasGo = canvas.gameObject;

        // Кореневий контейнер хотбару
        GameObject hotbarGo = GetOrCreateChild(canvasGo.transform, "Inventory_Hotbar");
        RectTransform hbRt = hotbarGo.GetComponent<RectTransform>();
        hbRt.anchorMin = new Vector2(0.5f, 0f);
        hbRt.anchorMax = new Vector2(0.5f, 0f);
        hbRt.pivot = new Vector2(0.5f, 0f);
        hbRt.anchoredPosition = new Vector2(0f, 40f);
        hbRt.sizeDelta = new Vector2(380f, 90f);

        HorizontalLayoutGroup layout = hotbarGo.GetComponent<HorizontalLayoutGroup>();
        if (layout == null) layout = hotbarGo.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 14f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        InventoryHotbarUI hotbarScript = hotbarGo.GetComponent<InventoryHotbarUI>();
        if (hotbarScript == null) hotbarScript = hotbarGo.AddComponent<InventoryHotbarUI>();
        hotbarScript.slots = new InventorySlotUI[4];

        // 3. Текст назви вибраного предмета
        GameObject txtNameGo = GetOrCreateChild(hotbarGo.transform.parent, "Text_SelectedItemName");
        RectTransform tnRt = txtNameGo.GetComponent<RectTransform>();
        tnRt.anchorMin = new Vector2(0.5f, 0f);
        tnRt.anchorMax = new Vector2(0.5f, 0f);
        tnRt.pivot = new Vector2(0.5f, 0f);
        tnRt.anchoredPosition = new Vector2(0f, 130f);
        tnRt.sizeDelta = new Vector2(400f, 30f);

        TextMeshProUGUI tnTmp = txtNameGo.GetComponent<TextMeshProUGUI>();
        if (tnTmp == null) tnTmp = txtNameGo.AddComponent<TextMeshProUGUI>();
        tnTmp.alignment = TextAlignmentOptions.Center;
        tnTmp.fontSize = 18f;
        tnTmp.color = new Color(0.29f, 0.96f, 0.15f, 1f); // Зелений фосфор
        if (font != null) tnTmp.font = font;
        tnTmp.text = "";
        hotbarScript.textSelectedItemName = tnTmp;

        // 3.1. Текст підказки дії над інвентарем ([E] ПІДНЯТИ, [ПКМ] ТЯГНУТИ)
        SetupInteractionPromptOnly();

        // 4. Створюємо 4 слоти
        for (int i = 0; i < 4; i++)
        {
            int slotNum = i + 1;
            GameObject slotGo = GetOrCreateChild(hotbarGo.transform, $"Slot_{slotNum}");
            RectTransform sRt = slotGo.GetComponent<RectTransform>();
            sRt.sizeDelta = new Vector2(80f, 80f);

            Image bgImg = slotGo.GetComponent<Image>();
            if (bgImg == null) bgImg = slotGo.AddComponent<Image>();
            bgImg.sprite = sprDefault;
            bgImg.color = Color.white;

            // Іконка предмета
            GameObject iconGo = GetOrCreateChild(slotGo.transform, "Icon");
            RectTransform iRt = iconGo.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.5f, 0.5f);
            iRt.anchorMax = new Vector2(0.5f, 0.5f);
            iRt.pivot = new Vector2(0.5f, 0.5f);
            iRt.anchoredPosition = Vector2.zero;
            iRt.sizeDelta = new Vector2(50f, 50f);

            Image iconImg = iconGo.GetComponent<Image>();
            if (iconImg == null) iconImg = iconGo.AddComponent<Image>();
            iconImg.enabled = false;
            iconImg.preserveAspect = true;

            // Цифра слота (1..4)
            GameObject numGo = GetOrCreateChild(slotGo.transform, "Text_Number");
            RectTransform numRt = numGo.GetComponent<RectTransform>();
            numRt.anchorMin = new Vector2(0f, 1f);
            numRt.anchorMax = new Vector2(0f, 1f);
            numRt.pivot = new Vector2(0f, 1f);
            numRt.anchoredPosition = new Vector2(6f, -4f);
            numRt.sizeDelta = new Vector2(25f, 20f);

            TextMeshProUGUI numTmp = numGo.GetComponent<TextMeshProUGUI>();
            if (numTmp == null) numTmp = numGo.AddComponent<TextMeshProUGUI>();
            numTmp.alignment = TextAlignmentOptions.TopLeft;
            numTmp.fontSize = 13f;
            numTmp.text = slotNum.ToString();
            numTmp.color = new Color(0.7f, 0.85f, 0.75f, 0.9f);
            if (font != null) numTmp.font = font;

            // Кількість (xN)
            GameObject amtGo = GetOrCreateChild(slotGo.transform, "Text_Amount");
            RectTransform amtRt = amtGo.GetComponent<RectTransform>();
            amtRt.anchorMin = new Vector2(1f, 0f);
            amtRt.anchorMax = new Vector2(1f, 0f);
            amtRt.pivot = new Vector2(1f, 0f);
            amtRt.anchoredPosition = new Vector2(-6f, 4f);
            amtRt.sizeDelta = new Vector2(35f, 20f);

            TextMeshProUGUI amtTmp = amtGo.GetComponent<TextMeshProUGUI>();
            if (amtTmp == null) amtTmp = amtGo.AddComponent<TextMeshProUGUI>();
            amtTmp.alignment = TextAlignmentOptions.BottomRight;
            amtTmp.fontSize = 13f;
            amtTmp.text = "";
            amtTmp.color = Color.white;
            if (font != null) amtTmp.font = font;
            amtTmp.enabled = false;

            // Компонент слота
            InventorySlotUI slotScript = slotGo.GetComponent<InventorySlotUI>();
            if (slotScript == null) slotScript = slotGo.AddComponent<InventorySlotUI>();
            slotScript.background = bgImg;
            slotScript.itemIcon = iconImg;
            slotScript.slotNumberText = numTmp;
            slotScript.amountText = amtTmp;
            slotScript.sprDefault = sprDefault;
            slotScript.sprActive = sprActive;

            hotbarScript.slots[i] = slotScript;
        }

        EditorUtility.SetDirty(canvasGo);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(canvasGo.scene);
        Debug.Log("<color=#4AF626>[InventoryUIBuilder]</color> 4-слотовий інвентар та підказки успішно розміщено на Canvas!");
    }

    [MenuItem("Tools/Розмістити підказки взаємодії над інвентарем (Setup Interaction Prompt UI)")]
    public static void SetupInteractionPromptOnly()
    {
        Canvas canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            Debug.LogWarning("[InventoryUIBuilder] Не знайдено Canvas у сцені!");
            return;
        }

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PATH_FONT);

        GameObject txtPromptGo = GetOrCreateChild(canvas.transform, "Text_InteractionPrompt");
        RectTransform tpRt = txtPromptGo.GetComponent<RectTransform>();
        tpRt.anchorMin = new Vector2(0.5f, 0f);
        tpRt.anchorMax = new Vector2(0.5f, 0f);
        tpRt.pivot = new Vector2(0.5f, 0f);
        tpRt.anchoredPosition = new Vector2(0f, 165f);
        tpRt.sizeDelta = new Vector2(500f, 35f);

        TextMeshProUGUI tpTmp = txtPromptGo.GetComponent<TextMeshProUGUI>();
        if (tpTmp == null) tpTmp = txtPromptGo.AddComponent<TextMeshProUGUI>();
        tpTmp.alignment = TextAlignmentOptions.Center;
        tpTmp.fontSize = 20f;
        tpTmp.fontStyle = FontStyles.Bold;
        tpTmp.color = new Color(0.29f, 0.96f, 0.15f, 1f); // Зелений фосфор
        if (font != null) tpTmp.font = font;
        tpTmp.text = "";
        txtPromptGo.SetActive(false);

        // Прив'язуємо до PlayerInteractor
        PlayerInteractor interactor = Object.FindFirstObjectByType<PlayerInteractor>();
        if (interactor != null)
        {
            SerializedObject so = new SerializedObject(interactor);
            SerializedProperty prop = so.FindProperty("interactionPromptText");
            if (prop != null)
            {
                prop.objectReferenceValue = tpTmp;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(interactor);
            }
        }

        EditorUtility.SetDirty(txtPromptGo);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Debug.Log("<color=#4AF626>[InventoryUIBuilder]</color> Об'єкт Text_InteractionPrompt успішно створено та прив'язано до PlayerInteractor!");
    }

    [MenuItem("Tools/Налаштувати іконки прицілу (Setup Valve and Keypad Crosshairs)")]
    public static void SetupCrosshairs()
    {
        ForceTextureToSprite("Assets/_Project/UI/Crosshair/valve.png");
        ForceTextureToSprite("Assets/_Project/UI/Crosshair/keypad.png");

        Sprite sprValve = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/UI/Crosshair/valve.png");
        Sprite sprKeypad = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/UI/Crosshair/keypad.png");

        PlayerInteractor interactor = Object.FindFirstObjectByType<PlayerInteractor>();
        if (interactor != null)
        {
            SerializedObject so = new SerializedObject(interactor);
            SerializedProperty mappingsProp = so.FindProperty("iconMappings");
            if (mappingsProp != null)
            {
                SetOrAddMapping(mappingsProp, CursorIconType.Valve, sprValve);
                SetOrAddMapping(mappingsProp, CursorIconType.Keypad, sprKeypad);

                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(interactor);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(interactor.gameObject.scene);
                Debug.Log("<color=#4AF626>[Crosshairs]</color> Іконки Valve та Keypad успішно додано в PlayerInteractor!");
            }
        }
    }

    private static void SetOrAddMapping(SerializedProperty listProp, CursorIconType type, Sprite sprite)
    {
        if (sprite == null) return;
        int targetTypeInt = (int)type;

        for (int i = 0; i < listProp.arraySize; i++)
        {
            SerializedProperty elem = listProp.GetArrayElementAtIndex(i);
            SerializedProperty typeProp = elem.FindPropertyRelative("type");
            if (typeProp.enumValueIndex == targetTypeInt || typeProp.intValue == targetTypeInt)
            {
                elem.FindPropertyRelative("sprite").objectReferenceValue = sprite;
                return;
            }
        }

        int newIdx = listProp.arraySize;
        listProp.InsertArrayElementAtIndex(newIdx);
        SerializedProperty newElem = listProp.GetArrayElementAtIndex(newIdx);
        newElem.FindPropertyRelative("type").enumValueIndex = targetTypeInt;
        newElem.FindPropertyRelative("sprite").objectReferenceValue = sprite;
    }

    private static void ForceTextureToSprite(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.SaveAndReimport();
        }
    }

    private static GameObject GetOrCreateChild(Transform parent, string name)
    {
        Transform child = parent.Find(name);
        if (child == null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }
        return child.gameObject;
    }
}
#endif