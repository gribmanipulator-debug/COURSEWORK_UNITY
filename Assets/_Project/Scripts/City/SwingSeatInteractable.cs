using UnityEngine;

public class SwingSeatInteractable : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [SerializeField] private SwingInteraction swing;
    [SerializeField] private int seatIndex;

    public void Interact(PlayerInteractor interactor)
    {
        if (swing != null) swing.TrySit(seatIndex, interactor);
    }

    public CursorIconType GetCursorIconType() => CursorIconType.Default;

    public string GetInteractionPrompt()
    {
        return swing != null && swing.CanSit(seatIndex) ? "[E] СІСТИ" : "";
    }
}
