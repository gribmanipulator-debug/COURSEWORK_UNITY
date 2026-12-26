// Вибір сидіння.
using UnityEngine;

public class SwingSeatInteractable : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [SerializeField] private SwingInteraction swing;
    [SerializeField] private int seatIndex;

    // Передаємо гойдалці номер саме того сидіння, на яке навівся гравець.
    public void Interact(PlayerInteractor interactor)
    {
        if (swing != null) swing.TrySit(seatIndex, interactor);
    }

    public CursorIconType GetCursorIconType() => CursorIconType.Default;

    // Показуємо підказку, лише якщо CanSit дозволяє посадку.
    public string GetInteractionPrompt()
    {
        return swing != null && swing.CanSit(seatIndex) ? "[E] СІСТИ" : "";
    }
}
