// Логіка підняття предмета в інвентар
// Вішається на префаби предметів, що можна підібрати
using UnityEngine;

public class PickupInteractable : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [SerializeField] private ItemData item;
    [SerializeField] private int amount = 1;

    public ItemData Item => item;
    public int Amount => amount;

    public void Interact(PlayerInteractor interactor)
    {
        if (item == null)
        {
            Debug.LogWarning("PickupInteractable: не призначено Item", this);
            return;
        }

        InventorySystem inventory = interactor.GetComponentInParent<InventorySystem>();
        if (inventory == null)
        {
            Debug.LogWarning("InventorySystem не знайдено на гравці", this);
            return;
        }

        if (!inventory.AddItem(item, amount))
        {
            Debug.Log("Інвентар переповнений");
            return;
        }

        gameObject.SetActive(false);
    }

    public CursorIconType GetCursorIconType() => CursorIconType.PickupItem;

    public string GetInteractionPrompt()
    {
        return "[E] ПІДНЯТИ";
    }
}