using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Керує відображенням одного слота інвентарю на HUD гравця:
/// зміна рамки (default/active), іконка предмета, номер слота та кількість.
/// </summary>
[AddComponentMenu("Echo-OS/Inventory Slot UI")]
public class InventorySlotUI : MonoBehaviour
{
    [Header("UI Елементи")]
    public Image background;
    public Image itemIcon;
    public TextMeshProUGUI slotNumberText;
    public TextMeshProUGUI amountText;

    [Header("Спрайти станів")]
    public Sprite sprDefault;
    public Sprite sprActive;

    [Header("Кольори")]
    public Color normalColor = Color.white;
    public Color activeColor = Color.white;

    private RectTransform rectTransform;
    private float originalPosY;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        if (rectTransform != null) originalPosY = rectTransform.anchoredPosition.y;
    }

    public void SetData(ItemData item, int amount)
    {
        if (itemIcon != null)
        {
            if (item != null && item.icon != null)
            {
                itemIcon.sprite = item.icon;
                itemIcon.enabled = true;
                itemIcon.color = Color.white;
            }
            else
            {
                itemIcon.sprite = null;
                itemIcon.enabled = false;
            }
        }

        if (amountText != null)
        {
            if (item != null && item.isStackable && amount > 1)
            {
                amountText.text = amount.ToString();
                amountText.enabled = true;
            }
            else
            {
                amountText.enabled = false;
            }
        }
    }

    public void SetSelected(bool isSelected)
    {
        if (background != null)
        {
            background.sprite = (isSelected && sprActive != null) ? sprActive : sprDefault;
            background.color = isSelected ? activeColor : normalColor;
        }

        // Тактильний мікро-підйом активного слота (+4px вгору)
        if (rectTransform != null)
        {
            Vector2 pos = rectTransform.anchoredPosition;
            pos.y = isSelected ? (originalPosY + 4f) : originalPosY;
            rectTransform.anchoredPosition = pos;
        }
    }

    public void SetSlotNumber(int number)
    {
        if (slotNumberText != null)
        {
            slotNumberText.text = number.ToString();
        }
    }
}
