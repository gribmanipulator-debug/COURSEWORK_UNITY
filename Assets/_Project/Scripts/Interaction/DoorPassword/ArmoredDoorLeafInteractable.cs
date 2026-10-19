using UnityEngine;

public class ArmoredDoorLeafInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private ArmoredDoorController door;

    private void Awake()
    {
        if (door == null) door = GetComponentInParent<ArmoredDoorController>();
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (door != null) door.TryToggleLeaf();
    }

    public CursorIconType GetCursorIconType()
    {
        if (door == null) return CursorIconType.Default;
        return door.BoltsRetracted ? CursorIconType.Door : CursorIconType.LockedDoor;
    }
}