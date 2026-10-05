using UnityEngine;

public class DoorInteractable : MonoBehaviour, IInteractable
{
    private Door door;

    private void Awake()
    {
        // GetComponentInParent, а не GetComponent - ≥ без [RequireComponent(typeof(Door))] зверху.
        // якщо ваша модель дверей нахилена ≥ довелось зробити окремий DoorPivot (чисту точку
        // обертанн€) - Door висить саме на DoorPivot, а DoorInteractable лишаЇтьс€ на мешi
        // разом ≥з Collider. GetComponent шукав би Door на тому самому об'Їкт≥ й не знаходив,
        // а [RequireComponent] заважав би взагал≥ прибрати Door з меша при перенос≥ на DoorPivot
        door = GetComponentInParent<Door>();
    }

    public void Interact(PlayerInteractor interactor)
    {
        door.Toggle();
    }

    public CursorIconType GetCursorIconType()
    {
        return door.IsLocked ? CursorIconType.LockedDoor : CursorIconType.Door;
    }
}