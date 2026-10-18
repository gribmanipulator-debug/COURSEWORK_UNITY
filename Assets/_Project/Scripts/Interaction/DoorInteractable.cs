using UnityEngine;

public class DoorInteractable : MonoBehaviour, IInteractable
{
    private Door door;

    private void Awake()
    {
        door = GetComponentInParent<Door>();

        if (door == null)
        {
            Debug.LogError(
                $"DoorInteractable на '{name}' не знайшов компонент Door у себе чи в батьках. " +
                "Додай Door на цей чи батьківський об'єкт, або прибери DoorInteractable.", this);
        }
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (door == null) return;
        door.Toggle();
    }

    public CursorIconType GetCursorIconType()
    {
        if (door == null) return CursorIconType.Default;
        return door.IsLocked ? CursorIconType.LockedDoor : CursorIconType.Door;
    }
}