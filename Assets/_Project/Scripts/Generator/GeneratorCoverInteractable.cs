
using UnityEngine;

public class GeneratorCoverInteractable : MonoBehaviour,
    IInteractable, IHasInteractionPrompt
{
    [SerializeField] private GeneratorCover cover;

    public void Interact(PlayerInteractor interactor)
    {
        if (cover == null)
            return;

        cover.ToggleDoors();
    }

    public CursorIconType GetCursorIconType()
    {
        return CursorIconType.Door;
    }

    public string GetInteractionPrompt()
    {
        if (cover == null)
            return "";

        return cover.GetInteractionPrompt();
    }
}
