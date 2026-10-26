// Інтерфейс взаємодії (інтерактивні об'єкти)
public interface IInteractable
{
    void Interact(PlayerInteractor interactor); // Що робити при взаємодії (клавіша E)
    CursorIconType GetCursorIconType();        // Який тип іконки прицілу показувати
}

/// <summary>
/// Інтерфейс для інтерактивних об'єктів, які надають динамічний текст підказки над інвентарем.
/// Наприклад: "[E] ВВЕСТИ КОД", "[E] ВІДЧИНИТИ", "[E] ЗАЧИНИТИ", "[ЗАБЛОКОВАНО]".
/// </summary>
public interface IHasInteractionPrompt
{
    string GetInteractionPrompt();
}