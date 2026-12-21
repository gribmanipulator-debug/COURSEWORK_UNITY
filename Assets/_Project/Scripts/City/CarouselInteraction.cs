using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(10000)]
public class CarouselInteraction : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [Header("Carousel")]
    [SerializeField] private Transform rotationPivot;
    [SerializeField] private Transform sitPoint;
    [SerializeField] private Transform exitPoint;
    [SerializeField] private Collider centerHandle;
    [SerializeField] private ItemOutline wholeOutline;
    [SerializeField] private ItemOutline handleOutline;

    [Header("Rotation")]
    [SerializeField, Min(0f)] private float speedPerPress = 30f;
    [SerializeField, Min(0f)] private float maxSpeed = 150f;
    [SerializeField, Min(0f)] private float damping = 8f;
    [SerializeField, Min(0f)] private float emptyDamping = 35f;
    [SerializeField] private bool reverseDirection;

    [Header("Camera")]
    [SerializeField] private float cameraHeight = 1.15f;
    [SerializeField] private float mouseSensitivity = 0.12f;
    [SerializeField, Min(0.01f)] private float cameraSmoothness = 12f;

    private static CarouselInteraction activeCarousel;
    public static bool IsRiding => activeCarousel != null;

    private float speed;
    private float yaw, pitch, targetYaw, targetPitch;
    private PlayerInteractor rider;
    private CharacterController controller;
    private Transform player, playerCamera;
    private PlayerMovement movement;
    private PlayerLook look;
    private CameraMovementEffects cameraEffects;
    private bool controllerEnabled, movementEnabled, lookEnabled, effectsEnabled;
    private Quaternion savedPlayerRotation, savedCameraRotation;
    private Vector3 savedCameraPosition;

    private bool Ready => isActiveAndEnabled && rotationPivot != null &&
        sitPoint != null && exitPoint != null && centerHandle != null;

    private void Awake()
    {
        if (centerHandle == null) centerHandle = GetComponent<Collider>();

        // Keep explicit references; use the two root components as a fallback.
        ItemOutline[] outlines = GetComponents<ItemOutline>();
        if (wholeOutline == null && outlines.Length > 0)
            wholeOutline = outlines[0];
        if (handleOutline == null || handleOutline == wholeOutline)
        {
            handleOutline = null;
            foreach (ItemOutline candidate in outlines)
            {
                if (candidate == wholeOutline) continue;
                handleOutline = candidate;
                break;
            }
        }

        if (!Ready)
            Debug.LogWarning("[Carousel] Check Rotation Pivot, Sit Point, Exit Point and Center Handle.", this);
        if (wholeOutline == null || handleOutline == null)
            Debug.LogWarning("[Carousel] Assign two ItemOutline components: whole and handle.", this);
    }

    // Fallback for the standard PlayerInteractor path when it hits a child collider.
    public void InteractFromChild(PlayerInteractor interactor)
    {
        if (activeCarousel != null) return;
        Interact(interactor);
    }

    public string GetChildPrompt()
    {
        if (activeCarousel != null) return "";
        return Ready ? "[E] СІСТИ" : "";
    }

    // Called by PlayerInteractor, so the same ray, cursor and outline material are used.
    public static bool TryResolveAim(Collider hitCollider,
        out CarouselInteraction target, out ItemOutline outline, out string prompt)
    {
        target = null;
        outline = null;
        prompt = null;

        if (activeCarousel != null)
        {
            CarouselInteraction c = activeCarousel;
            prompt = "[Q] ЗЛІЗТИ";
            if (hitCollider == c.centerHandle)
            {
                target = c;
                outline = c.handleOutline;
                prompt = "[E] РОЗКРУТИТИ   [Q] ЗЛІЗТИ";
            }
            // While seated, ignore every other interaction target.
            return true;
        }

        if (hitCollider == null) return false;
        CarouselInteraction carousel = hitCollider.GetComponentInParent<CarouselInteraction>();
        if (carousel == null) return false;
        if (!carousel.isActiveAndEnabled) return false;
        // Hover feedback should not depend on the SitPoint/ExitPoint setup.
        outline = carousel.wholeOutline;
        if (carousel.Ready)
        {
            target = carousel;
            prompt = "[E] СІСТИ";
        }
        return true;
    }

    public CursorIconType GetCursorIconType() => CursorIconType.Default;
    public string GetInteractionPrompt() => activeCarousel == this
        ? "[E] РОЗКРУТИТИ   [Q] ЗЛІЗТИ" : GetChildPrompt();

    public void Interact(PlayerInteractor interactor)
    {
        if (!Ready || interactor == null) return;
        if (activeCarousel == this)
        {
            if (interactor == rider)
                speed = Mathf.Min(maxSpeed, speed + speedPerPress);
            return;
        }
        if (activeCarousel == null) SitDown(interactor);
    }

    private void ClearOutlines()
    {
        if (wholeOutline != null) wholeOutline.ShowOutline(false);
        if (handleOutline != null) handleOutline.ShowOutline(false);
    }

    private void SitDown(PlayerInteractor interactor)
    {
        controller = interactor.GetComponentInParent<CharacterController>();
        Camera camera = interactor.GetComponentInChildren<Camera>();
        if (controller == null || camera == null) return;

        rider = interactor;
        player = controller.transform;
        playerCamera = camera.transform;
        movement = player.GetComponent<PlayerMovement>();
        look = interactor.GetComponent<PlayerLook>();
        cameraEffects = camera.GetComponent<CameraMovementEffects>();

        savedPlayerRotation = player.rotation;
        savedCameraPosition = playerCamera.localPosition;
        savedCameraRotation = playerCamera.localRotation;
        controllerEnabled = controller.enabled;
        movementEnabled = movement != null && movement.enabled;
        lookEnabled = look != null && look.enabled;
        effectsEnabled = cameraEffects != null && cameraEffects.enabled;

        if (movement != null) movement.enabled = false;
        if (look != null) look.enabled = false;
        if (cameraEffects != null) cameraEffects.enabled = false;
        controller.enabled = false;
        // PlayerInteractor stays enabled: its raycast is needed to spin the handle.
        ClearOutlines();
        activeCarousel = this;
        yaw = pitch = targetYaw = targetPitch = 0f;
        UpdateRiderPose();
    }

    private void Update()
    {
        if (rotationPivot == null) return;
        bool occupied = activeCarousel == this;
        if (occupied && Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame)
        {
            StandUp();
            occupied = false;
        }

        float dt = Time.deltaTime;
        float previousSpeed = speed;
        speed = Mathf.MoveTowards(speed, 0f, (occupied ? damping : emptyDamping) * dt);
        float direction = reverseDirection ? -1f : 1f;
        if (previousSpeed > 0f)
            rotationPivot.Rotate(Vector3.up, direction * (previousSpeed + speed) * 0.5f * dt, Space.World);

        if (!occupied) return;
        Vector2 mouse = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
        targetYaw += mouse.x * mouseSensitivity;
        targetPitch = Mathf.Clamp(targetPitch - mouse.y * mouseSensitivity, -80f, 80f);
        float smooth = 1f - Mathf.Exp(-cameraSmoothness * dt);
        yaw = Mathf.Lerp(yaw, targetYaw, smooth);
        pitch = Mathf.Lerp(pitch, targetPitch, smooth);
    }

    private void LateUpdate()
    {
        if (activeCarousel == this) UpdateRiderPose();
    }

    private void UpdateRiderPose()
    {
        if (player == null || playerCamera == null) return;
        Vector3 eye = sitPoint.position;
        player.position = eye - Vector3.up * cameraHeight;
        Vector3 inward = Vector3.ProjectOnPlane(centerHandle.bounds.center - eye, Vector3.up);
        if (inward.sqrMagnitude < 0.0001f)
            inward = Vector3.ProjectOnPlane(sitPoint.forward, Vector3.up);
        if (inward.sqrMagnitude < 0.0001f) inward = Vector3.forward;
        Quaternion facing = Quaternion.LookRotation(inward, Vector3.up);
        playerCamera.SetPositionAndRotation(eye, facing * Quaternion.Euler(pitch, yaw, 0f));
    }

    private void StandUp()
    {
        if (activeCarousel != this) return;
        ClearOutlines();
        activeCarousel = null;
        if (player != null && exitPoint != null)
            player.SetPositionAndRotation(exitPoint.position, savedPlayerRotation);
        if (playerCamera != null)
        {
            playerCamera.localPosition = savedCameraPosition;
            playerCamera.localRotation = savedCameraRotation;
        }
        if (controller != null) controller.enabled = controllerEnabled;
        if (movement != null) movement.enabled = movementEnabled;
        if (look != null) look.enabled = lookEnabled;
        if (cameraEffects != null) cameraEffects.enabled = effectsEnabled;
        rider = null;
    }

    private void OnDisable()
    {
        if (activeCarousel == this) StandUp();
    }
}
