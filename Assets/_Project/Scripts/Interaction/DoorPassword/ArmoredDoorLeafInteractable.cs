using UnityEngine;

public class ArmoredDoorLeafInteractable : MonoBehaviour, IInteractable, IHasInteractionPrompt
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

    public string GetInteractionPrompt()
    {
        if (door == null) return "[Е] ВЗАЄМОДІЯ";
        if (!door.BoltsRetracted) return "[ЗАБЛОКОВАНО]";
        return door.LeafOpenOrMoving ? "[Е] ЗАЧИНИТИ ШЛЮЗ" : "[Е] ВІДЧИНИТИ ШЛЮЗ";
    }
}