//Реалізує взаємодію з предметами - зміна курсору, випускає промінь який перевіряє чи є на об'єкті шар Interactable
//чіпляється на CameraHolder у Player
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PlayerInteractor : MonoBehaviour
{
    [Header("Налаштування променя")]
    [SerializeField] private float interactRange = 3f;
    [SerializeField] private LayerMask interactableLayer; // двері, дрібні предмети, монітори (усе через IInteractable)
    [SerializeField] private LayerMask carryableLayer;    // великі предмети для фізичного носіння (Крок 13)

    [Header("Іконка прицілу")]
    [SerializeField] private Image crosshairImage;
    [SerializeField] private List<CursorIconMapping> iconMappings; // заповнюється в Inspector

    private Camera cam;
    private PlayerControls controls;
    private IInteractable currentTarget;
    private Dictionary<CursorIconType, Sprite> iconLookup;
    private CursorIconType currentIconType = CursorIconType.Default;

    private void Awake()
    {
        cam = GetComponentInChildren<Camera>();
        if (cam == null) cam = Camera.main; // запасний варіант, якщо камера не дочірня цього об'єкта
        controls = new PlayerControls();

        // List -> Dictionary один раз при старті, а не щокадру - пошук іконки потім O(1)
        iconLookup = new Dictionary<CursorIconType, Sprite>();
        foreach (CursorIconMapping mapping in iconMappings)
        {
            iconLookup[mapping.type] = mapping.sprite;
        }
    }

    private void OnEnable()
    {
        controls.Player.Enable();
        controls.Player.Interact.performed += OnInteractPressed;
    }

    private void OnDisable()
    {
        controls.Player.Interact.performed -= OnInteractPressed;
        controls.Player.Disable();
    }

    private void Update()
    {
        CheckForInteractable();
    }

    private void CheckForInteractable()
    {
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        int combinedMask = interactableLayer | carryableLayer;

        if (Physics.Raycast(ray, out RaycastHit hit, interactRange, combinedMask))
        {
            // Гілка 1: звичайна взаємодія (двері, дрібний предмет, монітор)
            if (hit.collider.TryGetComponent(out IInteractable interactable))
            {
                currentTarget = interactable;
                SetIcon(interactable.GetCursorIconType());
                return;
            }

            // Гілка 2: великий предмет для фізичного носіння - не через IInteractable,
            // бо його підбирає CarrySystem окремою кнопкою миші (Крок 13.2), не через Interact()
            if (hit.collider.TryGetComponent(out CarryableItem carryItem))
            {
                currentTarget = null;
                SetIcon(CursorIconType.CarryItem);
                return;
            }
        }

        currentTarget = null;
        SetIcon(CursorIconType.Default);
    }

    private void SetIcon(CursorIconType type)
    {
        // Перемикаємо спрайт тільки на зміні типу, а не щокадру - трохи дешевше
        if (type == currentIconType) return;

        currentIconType = type;
        if (iconLookup.TryGetValue(type, out Sprite sprite))
        {
            crosshairImage.sprite = sprite;
        }
    }

    private void OnInteractPressed(InputAction.CallbackContext ctx)
    {
        currentTarget?.Interact(this);
    }
}
[System.Serializable]
public struct CursorIconMapping
{
    public CursorIconType type;
    public Sprite sprite;
}