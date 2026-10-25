using UnityEngine;
using TMPro;

/// <summary>
/// Керує 4-слотовим хотбаром інвентарю внизу екрана гравця (HUD).
/// Слухає події InventorySystem (зміна предметів, вибір слота).
/// </summary>
[AddComponentMenu("Echo-OS/Inventory Hotbar UI")]
public class InventoryHotbarUI : MonoBehaviour
{
    [Header("Посилання на систему")]
    public InventorySystem inventory;
    public InventorySlotUI[] slots = new InventorySlotUI[4];
    public TextMeshProUGUI textSelectedItemName; // Опціональний напис назви обраного предмета

    [Header("Стелс-занурення (Auto-hide у спокої)")]
    [Tooltip("Плавно ховати інвентар, коли гравець довго не перемикає предмети")]
    public bool enableAutoHide = false;
    public float autoHideDelay = 3.0f;
    public float idleAlpha = 0.25f;

    private CanvasGroup canvasGroup;
    private float lastInteractionTime;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null && enableAutoHide)
        {
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }
    }

    private void Start()
    {
        if (inventory == null)
        {
            inventory = FindAnyObjectByType<InventorySystem>();
        }

        if (inventory != null)
        {
            inventory.OnInventoryChanged += UpdateUI;
            inventory.OnSelectionChanged += UpdateSelection;
        }

        lastInteractionTime = Time.time;
        UpdateUI();
        UpdateSelection();
    }

    private void OnDestroy()
    {
        if (inventory != null)
        {
            inventory.OnInventoryChanged -= UpdateUI;
            inventory.OnSelectionChanged -= UpdateSelection;
        }
    }

    private void Update()
    {
        // Опціональне плавне згасання для атмосфери горору
        if (enableAutoHide && canvasGroup != null)
        {
            float targetAlpha = (Time.time - lastInteractionTime < autoHideDelay) ? 1.0f : idleAlpha;
            canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, targetAlpha, Time.deltaTime * 3f);
        }
    }

    public void UpdateUI()
    {
        lastInteractionTime = Time.time;
        if (inventory == null || slots == null) return;

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null) continue;

            if (i < inventory.SlotCount)
            {
                var slotData = inventory.GetSlot(i);
                slots[i].SetData(slotData.item, slotData.amount);
            }
            else
            {
                slots[i].SetData(null, 0);
            }
        }

        UpdateSelection();
    }

    public void UpdateSelection()
    {
        lastInteractionTime = Time.time;
        if (inventory == null || slots == null) return;

        int selectedIdx = inventory.SelectedIndex;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null)
            {
                slots[i].SetSelected(i == selectedIdx);
            }
        }

        if (textSelectedItemName != null)
        {
            ItemData item = inventory.SelectedItem;
            if (item != null && !string.IsNullOrEmpty(item.itemName))
            {
                textSelectedItemName.text = item.itemName;
                textSelectedItemName.enabled = true;
            }
            else
            {
                textSelectedItemName.enabled = false;
            }
        }
    }
}
