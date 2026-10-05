//Інтерфейс взаємодії (контракт)
public interface IInteractable
{
    void Interact(PlayerInteractor interactor); // що відбувається при натисканні
    CursorIconType GetCursorIconType(); // яку іконку прицілу показати при наведенні
}