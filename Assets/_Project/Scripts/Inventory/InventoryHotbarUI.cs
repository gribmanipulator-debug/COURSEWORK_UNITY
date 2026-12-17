using System;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// Керує 4-слотовим хотбаром інвентарю внизу екрана гравця (HUD).
/// Автоматично ховається під екран і плавно згасає, коли гравець не взаємодіє з ним.
/// Виїжджає вгору та стає непрозорим при:
/// - перемиканні слотів (1, 2, 3, 4)
/// - прокручуванні коліщатка миші
/// - підборі предмета в інвентар
/// - викиданні предмета
/// </summary>
[AddComponentMenu("Echo-OS/Inventory Hotbar UI")]
public class InventoryHotbarUI : MonoBehaviour
{
    [Header("Посилання на систему")]
    public InventorySystem inventory;
    public InventorySlotUI[] slots = new InventorySlotUI[4];
    public TextMeshProUGUI textSelectedItemName; // Опціональний напис назви обраного предмета

    [Header("Стелс-занурення (Auto-hide у спокої)")]
    [Tooltip("Плавно ховати інвентар вниз і згасати, коли гравець не взаємодіє")]
    public bool enableAutoHide = true;

    [Tooltip("Час у секундах до початку ховання після останньої дії")]
    public float autoHideDelay = 3.0f;

    [Tooltip("Швидкість анімації виїжджання / заїжджання")]
    public float slideSpeed = 8.0f;

    [Tooltip("Видима Y-позиція на екрані (за замовчуванням 40)")]
    public float visiblePosY = 40f;

    [Tooltip("Прихована Y-позиція під екраном")]
    public float hiddenPosY = -120f;

    [Tooltip("Прозорість у прихованому стані (0 = повністю невидимий)")]
    [Range(0f, 1f)]
    public float hiddenAlpha = 0f;

    [Tooltip("Прозорість у видимому стані")]
    [Range(0f, 1f)]
    public float visibleAlpha = 1f;

    private CanvasGroup canvasGroup;
    private RectTransform rectTransform;
    private RectTransform itemNameRect;
    private CanvasGroup itemNameCanvasGroup;
    private float itemNameVisibleY = 130f;
    private float itemNameHiddenY = -30f;

    private PlayerControls controls;
    private InputAction[] slotActions;
    private Action<InputAction.CallbackContext>[] slotHandlers;

    private float lastInteractionTime;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
        {
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        if (textSelectedItemName != null)
        {
            itemNameRect = textSelectedItemName.GetComponent<RectTransform>();
            itemNameCanvasGroup = textSelectedItemName.GetComponent<CanvasGroup>();
            if (itemNameCanvasGroup == null)
            {
                itemNameCanvasGroup = textSelectedItemName.gameObject.AddComponent<CanvasGroup>();
            }
            if (itemNameRect != null)
            {
                itemNameVisibleY = itemNameRect.anchoredPosition.y;
                itemNameHiddenY = itemNameVisibleY - (visiblePosY - hiddenPosY);
            }
        }

        controls = new PlayerControls();
        slotActions = new[]
        {
            controls.Player.Slot1,
            controls.Player.Slot2,
            controls.Player.Slot3,
            controls.Player.Slot4
        };

        slotHandlers = new Action<InputAction.CallbackContext>[slotActions.Length];
        for (int i = 0; i < slotActions.Length; i++)
        {
            slotHandlers[i] = _ => NotifyInteraction();
        }
    }

    private void OnEnable()
    {
        if (controls != null)
        {
            controls.Player.Enable();
            for (int i = 0; i < slotActions.Length; i++)
            {
                slotActions[i].performed += slotHandlers[i];
            }
            controls.Player.Scroll.performed += OnScrollInput;
            controls.Player.Drop.performed += OnDropInput;
        }
    }

    private void OnDisable()
    {
        if (controls != null)
        {
            for (int i = 0; i < slotActions.Length; i++)
            {
                slotActions[i].performed -= slotHandlers[i];
            }
            controls.Player.Scroll.performed -= OnScrollInput;
            controls.Player.Drop.performed -= OnDropInput;
            controls.Player.Disable();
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
            inventory.OnInventoryChanged += OnInventoryChangedHandler;
            inventory.OnSelectionChanged += OnSelectionChangedHandler;
        }

        // Початковий стан: інвентар схований під екран
        if (enableAutoHide)
        {
            lastInteractionTime = -999f;
            if (rectTransform != null)
            {
                rectTransform.anchoredPosition = new Vector2(rectTransform.anchoredPosition.x, hiddenPosY);
            }
            if (canvasGroup != null)
            {
                canvasGroup.alpha = hiddenAlpha;
            }

            if (itemNameRect != null)
            {
                itemNameRect.anchoredPosition = new Vector2(itemNameRect.anchoredPosition.x, itemNameHiddenY);
            }
            if (itemNameCanvasGroup != null)
            {
                itemNameCanvasGroup.alpha = hiddenAlpha;
            }
        }
        else
        {
            lastInteractionTime = Time.time;
        }

        UpdateUI(false);
        UpdateSelection(false);
    }

    private void OnDestroy()
    {
        if (inventory != null)
        {
            inventory.OnInventoryChanged -= OnInventoryChangedHandler;
            inventory.OnSelectionChanged -= OnSelectionChangedHandler;
        }
    }

    private void OnScrollInput(InputAction.CallbackContext ctx)
    {
        Vector2 scroll = ctx.ReadValue<Vector2>();
        if (Mathf.Abs(scroll.y) > 0.01f)
        {
            NotifyInteraction();
        }
    }

    private void OnDropInput(InputAction.CallbackContext ctx)
    {
        NotifyInteraction();
    }

    private void OnInventoryChangedHandler()
    {
        NotifyInteraction();
        UpdateUI(false);
    }

    private void OnSelectionChangedHandler()
    {
        NotifyInteraction();
        UpdateSelection(false);
    }

    /// <summary>
    /// Викликається будь-коли, коли гравець взаємодіє з інвентарем
    /// (вибір слота, скрол, підбір чи викидання предмета).
    /// </summary>
    public void NotifyInteraction()
    {
        lastInteractionTime = Time.time;
    }

    private void Update()
    {
        if (!enableAutoHide)
        {
            // Якщо авто-ховання вимкнено, тримаємо інвентар повністю видимим
            SetTargetState(visiblePosY, visibleAlpha);
            return;
        }

        // Чи перебуває інвентар у періоді активної видимості
        bool shouldBeVisible = (Time.time - lastInteractionTime) < autoHideDelay;

        float targetY = shouldBeVisible ? visiblePosY : hiddenPosY;
        float targetAlpha = shouldBeVisible ? visibleAlpha : hiddenAlpha;

        float dt = Time.deltaTime * slideSpeed;

        // 1. Плавне переміщення та згасання самого хотбару
        if (rectTransform != null)
        {
            Vector2 pos = rectTransform.anchoredPosition;
            pos.y = Mathf.Lerp(pos.y, targetY, dt);
            rectTransform.anchoredPosition = pos;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = Mathf.Lerp(canvasGroup.alpha, targetAlpha, dt);
            // Блокуємо кліки, коли інвентар повністю прихований
            canvasGroup.blocksRaycasts = canvasGroup.alpha > 0.1f;
        }

        // 2. Синхронне переміщення та згасання підпису назви обраного предмета
        if (itemNameRect != null)
        {
            float targetNameY = shouldBeVisible ? itemNameVisibleY : itemNameHiddenY;
            Vector2 nPos = itemNameRect.anchoredPosition;
            nPos.y = Mathf.Lerp(nPos.y, targetNameY, dt);
            itemNameRect.anchoredPosition = nPos;
        }

        if (itemNameCanvasGroup != null)
        {
            itemNameCanvasGroup.alpha = Mathf.Lerp(itemNameCanvasGroup.alpha, targetAlpha, dt);
        }
    }

    private void SetTargetState(float y, float alpha)
    {
        if (rectTransform != null)
        {
            Vector2 pos = rectTransform.anchoredPosition;
            pos.y = Mathf.MoveTowards(pos.y, y, Time.deltaTime * 300f);
            rectTransform.anchoredPosition = pos;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, alpha, Time.deltaTime * 5f);
            canvasGroup.blocksRaycasts = canvasGroup.alpha > 0.1f;
        }

        if (itemNameRect != null)
        {
            Vector2 nPos = itemNameRect.anchoredPosition;
            nPos.y = Mathf.MoveTowards(nPos.y, itemNameVisibleY, Time.deltaTime * 300f);
            itemNameRect.anchoredPosition = nPos;
        }

        if (itemNameCanvasGroup != null)
        {
            itemNameCanvasGroup.alpha = Mathf.MoveTowards(itemNameCanvasGroup.alpha, alpha, Time.deltaTime * 5f);
        }
    }

    public void UpdateUI(bool triggerInteraction = true)
    {
        if (triggerInteraction) NotifyInteraction();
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

        UpdateSelection(false);
    }

    public void UpdateSelection(bool triggerInteraction = true)
    {
        if (triggerInteraction) NotifyInteraction();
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
