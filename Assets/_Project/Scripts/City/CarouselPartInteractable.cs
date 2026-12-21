using UnityEngine;

// Put on the rotating GameObject that owns the interaction collider.
public class CarouselPartInteractable : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [SerializeField] private CarouselInteraction carousel;

    private void Awake()
    {
        if (carousel == null)
            carousel = GetComponentInParent<CarouselInteraction>();
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (carousel != null) carousel.InteractFromChild(interactor);
    }

    public CursorIconType GetCursorIconType() => CursorIconType.Default;

    public string GetInteractionPrompt()
    {
        return carousel != null ? carousel.GetChildPrompt() : "";
    }
}
