// Натискання й перевірка викрутки.
using UnityEngine;
using UnityEngine.InputSystem;

public class RepairPanelInput : MonoBehaviour
{
    [Header("Interaction")]
    [SerializeField] private Camera interactionCamera;
    [SerializeField] private PlayerInteractor playerInteractor;
    [SerializeField, Min(0.1f)] private float interactionRange = 3f;
    [SerializeField] private LayerMask rayMask = ~0;
    [SerializeField] private bool mouseInteraction = true;
    [SerializeField] private Transform ignoredPlayerRoot;
    [SerializeField] private bool useEWhenPlayerInteractorDisabled = true;

    [Header("Optional cover occlusion")]
    [SerializeField] private Collider[] wirePickupBlockers = new Collider[0];

    public bool InteractionEnabled { get; private set; } = true;
    public void SetInteractionEnabled(bool enabled) => InteractionEnabled = enabled;
    public bool MouseInteractionEnabled => isActiveAndEnabled && InteractionEnabled && mouseInteraction;

    // PlayerInteractor запитує, чи доступна деталь щитка за цим променем.
    public static bool AllowsTarget(Ray ray, RaycastHit hit)
    {
        RepairPanelInput panel = hit.collider.GetComponentInParent<RepairPanelInput>();
        if (panel == null) return true;
        if (!panel.isActiveAndEnabled || !panel.InteractionEnabled) return false;
        return !panel.IsTargetOccluded(ray, hit);
    }

    // Перевіряємо, чи є перед ціллю один із призначених блокувальних колайдерів.
    private bool IsTargetOccluded(Ray ray, RaycastHit target)
    {
        if (wirePickupBlockers == null) return false;
        RepairPanelScrew screw = target.collider.GetComponentInParent<RepairPanelScrew>();
        RepairPanelCover targetCover = target.collider.GetComponentInParent<RepairPanelCover>();
        foreach (Collider col in wirePickupBlockers)
        {
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy || col == target.collider) continue;
            RepairPanelCover blockerCover = col.GetComponentInParent<RepairPanelCover>();
            // Власна кришка не повинна заважати вибору її гвинтів.
            if (blockerCover != null && blockerCover == targetCover &&
                (screw != null || target.collider.GetComponentInParent<RepairPanelLever>() == null &&
                 target.collider.GetComponentInParent<GeneratorButton>() == null &&
                 target.collider.GetComponentInParent<WirePlugDrag>() == null)) continue;
            if (col.Raycast(ray, out RaycastHit hit, target.distance) && hit.distance < target.distance - 0.0001f)
                return true;
        }
        return false;
    }
    public static string InteractionKey(Component target)
    {
        RepairPanelInput input = target.GetComponentInParent<RepairPanelInput>();
        return input != null && input.MouseInteractionEnabled ? "[E / ЛКМ]" : "[E]";
    }

    // Для штекера окремо перевіряємо, чи не закриває його кришка.
    public bool BlocksWirePickup(Ray ray, float distance)
    {
        if (!isActiveAndEnabled || !InteractionEnabled) return true;
        if (wirePickupBlockers == null || distance <= 0f) return false;
        foreach (Collider col in wirePickupBlockers)
            if (col != null && col.enabled && col.gameObject.activeInHierarchy &&
                col.Raycast(ray, out RaycastHit hit, distance) && hit.distance < distance - 0.0001f)
                return true;
        return false;
    }

    [Header("Screwdriver")]
    [SerializeField] private bool requireScrewdriver = true;
    [SerializeField] private bool screwdriverAvailable = false;
    [SerializeField] private ItemData screwdriverItem;
    [SerializeField] private HeldItemController heldItems;

    // Якщо викрутка обов’язкова, порівнюємо предмет у руці з її ItemData.
    public bool CanUnscrew =>
        !requireScrewdriver ||
        (screwdriverItem != null &&
         heldItems != null &&
         heldItems.HeldItem == screwdriverItem);
    public void SetScrewdriverAvailable(bool available) => screwdriverAvailable = available;
    public void SetRequireScrewdriver(bool required) => requireScrewdriver = required;
    public void SetInteractionCamera(Camera cameraToUse) => interactionCamera = cameraToUse;
    public void SetMouseInteraction(bool enabled) => mouseInteraction = enabled;

    // Знаходимо взаємодію гравця та контролер предмета в руці.
    private void Start()
    {
        if (playerInteractor == null)
            playerInteractor = FindFirstObjectByType<PlayerInteractor>();

        if (heldItems == null)
            heldItems = FindFirstObjectByType<HeldItemController>();
    }

    private void Update()
    {
        if (!InteractionEnabled) return;
        Mouse mouse = Mouse.current;
        Keyboard keyboard = Keyboard.current;
        bool ePressed = keyboard != null && keyboard.eKey.wasPressedThisFrame;
        bool normalE = playerInteractor != null && playerInteractor.isActiveAndEnabled;
        // Якщо E обробляє PlayerInteractor, не виконуємо ту саму дію двічі.
        if (ePressed && normalE) return;
        bool click = mouseInteraction && mouse != null && mouse.leftButton.wasPressedThisFrame;
        bool fallbackE = ePressed && !normalE && useEWhenPlayerInteractorDisabled;
        if (!click && !fallbackE) return;
        if (click && !fallbackE && WirePlugDrag.HasActiveDrag) return;

        Camera cam = interactionCamera != null ? interactionCamera : Camera.main;
        if (cam == null) return;
        // Для заблокованого курсора пускаємо промінь із центра екрана, інакше з позиції миші.
        Ray ray = Cursor.lockState == CursorLockMode.Locked || mouse == null
            ? cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f))
            : cam.ScreenPointToRay(mouse.position.ReadValue());
        Physics.SyncTransforms();
        // Сортуємо влучання за відстанню, щоб першою перевірити найближчу деталь.
        RaycastHit[] hits = Physics.RaycastAll(ray, interactionRange, rayMask, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        Transform playerRoot = ignoredPlayerRoot != null ? ignoredPlayerRoot :
            (playerInteractor != null ? playerInteractor.transform.root : null);
        foreach (RaycastHit hit in hits)
        {
            Transform hitTransform = hit.collider.transform;
            if (playerRoot != null && !transform.IsChildOf(playerRoot) && hitTransform.IsChildOf(playerRoot)) continue;
            if (!hitTransform.IsChildOf(transform) && hitTransform != transform) continue;
            if (hit.collider.GetComponentInParent<WirePlugDrag>() != null) continue;
            IInteractable target = hit.collider.GetComponentInParent<RepairPanelScrew>();
            if (target == null)
            {
                RepairPanelCover cover = hit.collider.GetComponentInParent<RepairPanelCover>();
                if (cover != null)
                {
                    // На встановленій кришці віддаємо пріоритет її доступному гвинту.
                    if (cover.IsRemovableCover && !cover.IsOpen)
                    {
                        foreach (RaycastHit screwHit in hits)
                        {
                            RepairPanelScrew screw = screwHit.collider.GetComponentInParent<RepairPanelScrew>();
                            if (screw == null || !screw.isActiveAndEnabled || screw.IsBusy || screw.IsRemoved)
                                continue;
                            if (screw.GetComponentInParent<RepairPanelCover>() != cover ||
                                IsTargetOccluded(ray, screwHit))
                                continue;
                            screw.Interact(playerInteractor);
                            return;
                        }
                        return;
                    }
                    if (!fallbackE) return;
                    target = cover;
                }
            }
            if (target == null) target = hit.collider.GetComponentInParent<RepairPanelLever>();
            if (target == null) target = hit.collider.GetComponentInParent<GeneratorButton>();
            if (target == null) continue;
            // Перед викликом Interact перевіряємо перекриття та належність деталі щитку.
            if (IsTargetOccluded(ray, hit)) return;
            if (target is MonoBehaviour component && component.isActiveAndEnabled &&
                (component.transform == transform || component.transform.IsChildOf(transform)))
                target.Interact(playerInteractor);
            return;
        }
    }
}
