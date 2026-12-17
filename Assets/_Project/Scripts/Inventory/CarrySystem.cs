//Дозволяє гравцю піднімати предмети мишкою та керувати ними
//чіпляється на Player
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class CarrySystem : MonoBehaviour
{
    [Header("Захоплення")]
    [SerializeField] private float pickupRange = 3f;
    [SerializeField] private LayerMask carryableLayer;

    [Header("Утримання")]
    [SerializeField] private float holdDistance = 1.5f;
    [SerializeField] private float followSpeed = 12f;
    [SerializeField] private float maxSpeed = 8f;
    [SerializeField] private float itemRadius = 0.25f;
    [SerializeField] private LayerMask obstacleLayerMask; // стіни/двері/геометрія рівня (НЕ Carryable, НЕ Player, НЕ портал)
    [SerializeField] private float portalTransitTime = 0.01f; // скільки секунд предмет їде з гравцем як привид після телепорту

    [Header("Посилання")]
    [SerializeField] private Collider playerCollider;

    private Camera playerCamera;
    private CarryableItem heldItem;
    private PlayerControls controls;
    private bool isInPortalTransit;
    private Coroutine transitRoutine;

    public bool IsHolding => heldItem != null;

    private void Awake()
    {
        controls = new PlayerControls();
        playerCamera = GetComponentInChildren<Camera>();
        if (playerCamera == null) playerCamera = Camera.main;
    }
    private void Update()
    {
        if (heldItem == null || isInPortalTransit) return;

        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
            ThrowHeld();
    }

    private void ThrowHeld()
    {
        if (!heldItem.CanBeThrown) return;

        CarryableItem item = heldItem;
        heldItem = null;
        item.Throw(playerCamera.transform.forward, playerCollider);
    }
    private void OnEnable()
    {
        controls.Player.Enable();
        controls.Player.Grab.started += OnGrabStarted;
        controls.Player.Grab.canceled += OnGrabReleased;
    }

    private void OnDisable()
    {
        controls.Player.Grab.started -= OnGrabStarted;
        controls.Player.Grab.canceled -= OnGrabReleased;
        controls.Player.Disable();
    }

    private void OnGrabStarted(InputAction.CallbackContext ctx)
    {
        if (heldItem != null) return; // руки вже зайняті

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, pickupRange, carryableLayer, QueryTriggerInteraction.Ignore))
        {
            CarryableItem item = hit.collider.GetComponentInParent<CarryableItem>();
            if (item != null)
            {
                heldItem = item;
                heldItem.StartHold(playerCollider);
            }
        }
    }

    private void OnGrabReleased(InputAction.CallbackContext ctx)
    {
        if (heldItem == null) return;

        heldItem.EndHold(playerCollider);
        heldItem = null;
    }

    // Тримає предмет перед камерою але не пропускає його через перешкоди
    private Vector3 ComputeHoldTarget()
    {
        Transform cam = playerCamera.transform;
        Vector3 target = cam.position + cam.forward * holdDistance;

        if (Physics.SphereCast(cam.position, itemRadius, cam.forward,
            out RaycastHit hit, holdDistance, obstacleLayerMask))
        {
            target = hit.point - cam.forward * itemRadius;
        }

        return target;
    }

    private void FixedUpdate()
    {
        if (heldItem == null || isInPortalTransit) return;

        heldItem.MoveTowards(ComputeHoldTarget(), followSpeed, maxSpeed);
    }

    private void LateUpdate()
    {
        if (isInPortalTransit && heldItem != null)
        {
            heldItem.SnapTo(ComputeHoldTarget());
        }
    }

    // Предмет на короткий час стає привидом і їде з гравцем ігноруючи всю тверду геометрію
    public void HandlePortalTeleport()
    {
        if (heldItem == null) return;
        // Предмети, що живуть лише у своїй сцені, не їдуть через портал
        if (!heldItem.PersistAcrossScenes)
        {
            heldItem.EndHold(playerCollider);
            heldItem = null;
            return;
        }

        if (transitRoutine != null) StopCoroutine(transitRoutine);
        transitRoutine = StartCoroutine(PortalTransitRoutine());
    }

    private IEnumerator PortalTransitRoutine()
    {
        CarryableItem item = heldItem;

        isInPortalTransit = true;
        item.SetTransitGhost(true, playerCollider);
        item.SnapTo(ComputeHoldTarget()); // одразу біля гравця на новому місці

        yield return new WaitForSeconds(portalTransitTime);

        isInPortalTransit = false;
        if (item != null) item.SetTransitGhost(false, playerCollider);
        transitRoutine = null;
    }
}