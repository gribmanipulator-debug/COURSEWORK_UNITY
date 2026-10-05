//Підбирає предмет в інвентар
//чіпляється на предмети які можна взяти в інвентар
using UnityEngine;

public class PickupInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private ItemData item;
    [SerializeField] private int amount = 1;

    public void Interact(PlayerInteractor interactor)
    {
        // GetComponentInParent, а не GetComponent - PlayerInteractor висить на CameraHolder,
        // а InventorySystem на батьківському Player, GetComponent бачить лише той самий об'єкт
        InventorySystem inventory = interactor.GetComponentInParent<InventorySystem>();

        if (inventory == null)
        {
            Debug.LogWarning("InventorySystem не знайдено");
            return;
        }

        inventory.AddItem(item, amount);
        gameObject.SetActive(false);
    }
    public CursorIconType GetCursorIconType() => CursorIconType.PickupItem;
}