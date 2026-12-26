// Взаємодія з подвійними дверцятами.

using UnityEngine;

public class GeneratorCoverInteractable : MonoBehaviour,
    IInteractable, IHasInteractionPrompt
{
    [SerializeField] private GeneratorCover cover;

    // Передаємо натискання компоненту, що керує парою дверцят.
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

    // Показуємо дію, доступну при поточному стані дверцят.
    public string GetInteractionPrompt()
    {
        if (cover == null)
            return "";

        return cover.GetInteractionPrompt();
    }
}
