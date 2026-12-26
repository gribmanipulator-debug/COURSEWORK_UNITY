// Взаємодія з частинами каруселі.
using UnityEngine;

public class CarouselPartInteractable : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [SerializeField] private CarouselInteraction carousel;

    // Якщо посилання порожнє, шукаємо карусель серед батьківських об’єктів.
    private void Awake()
    {
        if (carousel == null)
            carousel = GetComponentInParent<CarouselInteraction>();
    }

    // Делегуємо посадку спільному контролеру.
    public void Interact(PlayerInteractor interactor)
    {
        if (carousel != null) carousel.InteractFromChild(interactor);
    }

    public CursorIconType GetCursorIconType() => CursorIconType.Default;

    // Беремо підказку з того самого контролера, який перевіряє можливість посадки.
    public string GetInteractionPrompt()
    {
        return carousel != null ? carousel.GetChildPrompt() : "";
    }
}
