// Керує виявленням об'єктів для взаємодії за допомогою рейкасту
// Вішається на CameraHolder або Player
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PlayerInteractor : MonoBehaviour
{
    [Header("Налаштування рейкасту")]
    [SerializeField] private float interactRange = 3f;
    [SerializeField] private LayerMask interactableLayer;
    [SerializeField] private LayerMask carryableLayer;

    [Header("Іконки прицілу")]
    [SerializeField] private Image crosshairImage;
    [SerializeField] private List<CursorIconMapping> iconMappings;

    [Header("Підсвічування контуру (Outline)")]
    [Tooltip("Матеріал контуру. Якщо не призначено в Inspector, завантажиться автоматично")]
    [SerializeField] private Material outlineMaterial;

    private Camera cam;
    private PlayerControls controls;
    private IInteractable currentTarget;
    private Dictionary<CursorIconType, Sprite> iconLookup;
    private CursorIconType currentIconType = CursorIconType.Default;
    private ItemOutline currentHighlightedItem;

    private void Awake()
    {
        cam = GetComponentInChildren<Camera>();
        if (cam == null) cam = Camera.main;
        controls = new PlayerControls();

        if (outlineMaterial == null)
        {
            #if UNITY_EDITOR
            outlineMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_ItemOutline.mat");
            #endif
        }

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
        UpdateHighlight(null);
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
            // 1. Перевірка об'єкта на наявність контуру (підсвічування)
            ItemOutline outline = hit.collider.GetComponentInParent<ItemOutline>();
            if (outline == null && hit.collider.TryGetComponent(out PickupInteractable _))
            {
                // Автоматично додаємо контур для предметів інвентаря, якщо компонент ще не додали вручну
                outline = hit.collider.gameObject.AddComponent<ItemOutline>();
                if (outlineMaterial != null) outline.SetOutlineMaterial(outlineMaterial);
            }

            UpdateHighlight(outline);

            // 2. Об'єкти взаємодії IInteractable
            if (hit.collider.TryGetComponent(out IInteractable interactable))
            {
                currentTarget = interactable;
                SetIcon(interactable.GetCursorIconType());
                return;
            }

            // 3. Об'єкти для перенесення CarryableItem
            if (hit.collider.TryGetComponent(out CarryableItem carryItem))
            {
                currentTarget = null;
                SetIcon(CursorIconType.CarryItem);
                return;
            }
        }

        UpdateHighlight(null);
        currentTarget = null;
        SetIcon(CursorIconType.Default);
    }

    private void UpdateHighlight(ItemOutline newOutline)
    {
        if (currentHighlightedItem == newOutline) return;

        if (currentHighlightedItem != null)
        {
            currentHighlightedItem.ShowOutline(false);
        }

        currentHighlightedItem = newOutline;

        if (currentHighlightedItem != null)
        {
            currentHighlightedItem.ShowOutline(true);
        }
    }

    private void SetIcon(CursorIconType type)
    {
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
