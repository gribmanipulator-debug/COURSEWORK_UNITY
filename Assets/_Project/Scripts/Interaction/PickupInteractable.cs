//Підбирає предмет в інвентар
//чіпляється на предмети які можна взяти в інвентар
using UnityEngine;

public class PickupInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private ItemData item;
    [SerializeField] private int amount = 1;

    public void Interact(PlayerInteractor interactor)
    {
        if (item == null)
        {
            Debug.LogWarning("PickupInteractable: не заповнене поле Item", this);
            return;
        }

        InventorySystem inventory = interactor.GetComponentInParent<InventorySystem>();
        if (inventory == null)
        {
            Debug.LogWarning("InventorySystem не знайдено", this);
            return;
        }

        if (!inventory.AddItem(item, amount))
        {
            Debug.Log("Інвентар повний");
            return;
        }

        gameObject.SetActive(false);
    }

    public CursorIconType GetCursorIconType() => CursorIconType.PickupItem;
}