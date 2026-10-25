#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using TMPro;

public class InventoryUIBuilder : EditorWindow
{
    private const string UI_DIR = "Assets/_Project/UI/Inventory/";
    private const string FONT_PATH = "Assets/TextMesh Pro/Fonts/Fixedsys_SDF.asset";

    [MenuItem("Tools/Розмістити 4-слотовий інвентар на екрані (Build Player Hotbar UI)")]
    public static void BuildHotbarUI()
    {
        // 1. Знаходимо головний Canvas гравця
        GameObject canvasGo = GameObject.Find("Canvas");
        if (canvasGo == null)
        {
            canvasGo = GameObject.Find("PlayerCanvas") ?? GameObject.Find("HUDCanvas");
        }

        if (canvasGo == null)
        {
            Debug.LogError("[InventoryUIBuilder] Не знайдено Canvas гравця в сцені!");
            return;
        }

        // Завантаження спрайтів та шрифту
        Sprite sprDefault = AssetDatabase.LoadAssetAtPath<Sprite>(UI_DIR + "slot_default.png");
        Sprite sprActive = AssetDatabase.LoadAssetAtPath<Sprite>(UI_DIR + "slot_active_80.png")
            ?? AssetDatabase.LoadAssetAtPath<Sprite>(UI_DIR + "slot_active.png");
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FONT_PATH);

        if (sprDefault == null)
        {
            // Спробуємо змусити Unity імпортувати текстури як Sprite, якщо ще не імпортовані
            ForceTextureToSprite(UI_DIR + "slot_default.png");
            ForceTextureToSprite(UI_DIR + "slot_active_80.png");
            ForceTextureToSprite(UI_DIR + "slot_active.png");
            sprDefault = AssetDatabase.LoadAssetAtPath<Sprite>(UI_DIR + "slot_default.png");
            sprActive = AssetDatabase.LoadAssetAtPath<Sprite>(UI_DIR + "slot_active_80.png")
                ?? AssetDatabase.LoadAssetAtPath<Sprite>(UI_DIR + "slot_active.png");
        }

        // 2. Створюємо контейнер хотбара Panel_Hotbar
        GameObject hotbarGo = GetOrCreateChild(canvasGo.transform, "Panel_Hotbar");
        RectTransform hbRt = hotbarGo.GetComponent<RectTransform>();
        hbRt.anchorMin = new Vector2(0.5f, 0f);
        hbRt.anchorMax = new Vector2(0.5f, 0f);
        hbRt.pivot = new Vector2(0.5f, 0f);
        hbRt.anchoredPosition = new Vector2(0f, 40f);
        hbRt.sizeDelta = new Vector2(356f, 80f);

        HorizontalLayoutGroup layout = hotbarGo.GetComponent<HorizontalLayoutGroup>();
        if (layout == null) layout = hotbarGo.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 12f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        InventoryHotbarUI hotbarScript = hotbarGo.GetComponent<InventoryHotbarUI>();
        if (hotbarScript == null) hotbarScript = hotbarGo.AddComponent<InventoryHotbarUI>();
        hotbarScript.slots = new InventorySlotUI[4];

        // 3. Текст назви обраного предмета над інвентарем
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
        tnTmp.color = new Color(0.29f, 0.96f, 0.15f, 1f); // Зелений люмінофор
        if (font != null) tnTmp.font = font;
        tnTmp.text = "";
        hotbarScript.textSelectedItemName = tnTmp;

        // 4. Створення 4 слотів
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

            // Номер слота [1..4]
            GameObject numGo = GetOrCreateChild(slotGo.transform, "Text_Number");
            RectTransform numRt = numGo.GetComponent<RectTransform>();
            numRt.anchorMin = new Vector2(0f, 1f);
            numRt.anchorMax = new Vector2(0f, 1f);
            numRt.pivot = new Vector2(0f, 1f);
            numRt.anchoredPosition = new Vector2(6f, -4f);
            numRt.sizeDelta = new Vector2(24f, 20f);

            TextMeshProUGUI numTmp = numGo.GetComponent<TextMeshProUGUI>();
            if (numTmp == null) numTmp = numGo.AddComponent<TextMeshProUGUI>();
            numTmp.text = slotNum.ToString();
            numTmp.fontSize = 15f;
            numTmp.color = new Color(0.85f, 0.85f, 0.85f, 0.9f);
            if (font != null) numTmp.font = font;

            // Лічильник кількості (Amount)
            GameObject amtGo = GetOrCreateChild(slotGo.transform, "Text_Amount");
            RectTransform amtRt = amtGo.GetComponent<RectTransform>();
            amtRt.anchorMin = new Vector2(1f, 0f);
            amtRt.anchorMax = new Vector2(1f, 0f);
            amtRt.pivot = new Vector2(1f, 0f);
            amtRt.anchoredPosition = new Vector2(-5f, 4f);
            amtRt.sizeDelta = new Vector2(35f, 18f);

            TextMeshProUGUI amtTmp = amtGo.GetComponent<TextMeshProUGUI>();
            if (amtTmp == null) amtTmp = amtGo.AddComponent<TextMeshProUGUI>();
            amtTmp.alignment = TextAlignmentOptions.Right;
            amtTmp.fontSize = 14f;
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
        Debug.Log("<color=#4AF626>[InventoryUIBuilder]</color> 4-слотовий інвентар успішно створено та налаштовано на Canvas!");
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
