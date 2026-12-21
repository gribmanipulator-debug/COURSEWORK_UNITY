using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(10000)]
public class SwingInteraction : MonoBehaviour
{
    [System.Serializable]
    public class SwingSeat
    {
        public Transform pivot;
        public Transform sitPoint;
        public Transform exitPoint;
        [Tooltip("Extra camera offset in metres, along the moving pivot axes.")]
        public Vector3 cameraOffset;
        [HideInInspector] public float angle, velocity, smoothInput, pauseTimer;
        [HideInInspector] public Quaternion startRotation;
        [System.NonSerialized] public Vector3 seatLocalPosition;
    }

    [Header("Swings")]
    public SwingSeat[] swings;
    [Header("Swing Settings")]
    public float interactionDistance = 2f;
    public float maxAngle = 90f;
    public float swingForce = 220f;
    public float spring = 2.5f;
    public float damping = 0.25f;
    [Min(0f)] public float emptyDamping = 1.5f;
    public float inputSmoothness = 3f;
    [Tooltip("Automatically choose the hinge axis perpendicular to local +X (front) and world up.")]
    public bool autoRotationAxis = true;
    [Tooltip("Manual local hinge axis, used only when Auto Rotation Axis is off.")]
    public Vector3 rotationAxis = Vector3.right;
    [Header("Apex Settings")]
    public float apexPause = 0.15f;
    [Range(0f, 1f)] public float apexThreshold = 0.8f;
    [Header("Camera Settings")]
    public float cameraHeight = 0.75f;
    public float mouseSensitivity = 0.12f;
    [Range(0f, 1f)] public float cameraTilt = 0.8f;
    public float cameraSmoothness = 10f;

    private int activeSeat = -1;
    private float yaw, pitch, targetYaw, targetPitch;
    private CharacterController controller;
    private bool controllerWasEnabled;
    private readonly List<Behaviour> pausedScripts = new List<Behaviour>();
    private readonly List<bool> previousStates = new List<bool>();
    private static SwingInteraction occupiedSwing;
    private Transform player, playerCamera;
    private Vector3 savedCameraPosition, savedCameraScale;
    private Transform ridingCamera, savedCameraParent;
    private int savedCameraSibling;
    private Quaternion savedCameraRotation, savedPlayerRotation;

    private void Start()
    {
        if (swings == null) return;
        foreach (SwingSeat seat in swings)
            if (seat != null && seat.pivot != null)
            {
                seat.startRotation = seat.pivot.localRotation;
            }
    }

    private bool ResolvePlayer(PlayerInteractor interactor)
    {
        if (interactor == null)
        {
            GameObject playerObject = GameObject.FindWithTag("Player");
            if (playerObject == null) return false;
            interactor = playerObject.GetComponentInChildren<PlayerInteractor>();
        }
        if (interactor == null) return false;

        controller = interactor.GetComponentInParent<CharacterController>();
        Camera cam = interactor.GetComponentInChildren<Camera>();
        if (controller == null || cam == null) return false;

        player = controller.transform;
        playerCamera = cam.transform;
        return true;
    }

    private void PauseScript(Behaviour script)
    {
        if (script == null) return;
        pausedScripts.Add(script);
        previousStates.Add(script.enabled);
        script.enabled = false;
    }

    private void PausePlayerScripts(PlayerInteractor interactor)
    {
        pausedScripts.Clear();
        previousStates.Clear();
        PauseScript(player.GetComponent<PlayerMovement>());
        PauseScript(interactor.GetComponent<PlayerLook>());
        PauseScript(ridingCamera.GetComponent<CameraMovementEffects>());
        PauseScript(interactor);
    }

    public bool CanSit(int index)
    {
        if (!isActiveAndEnabled || activeSeat >= 0 || occupiedSwing != null ||
            swings == null || index < 0 || index >= swings.Length) return false;
        if ((player == null || playerCamera == null) && !ResolvePlayer(null)) return false;
        SwingSeat seat = swings[index];
        return seat != null && seat.pivot != null && seat.sitPoint != null && seat.exitPoint != null
            && Vector3.Distance(playerCamera.position, seat.sitPoint.position) <= interactionDistance;
    }

    // E is handled by the existing PlayerInteractor, not polled here.
    public void TrySit(int index, PlayerInteractor interactor)
    {
        if (occupiedSwing != null || activeSeat >= 0) return;
        if (interactor == null || !ResolvePlayer(interactor) || !CanSit(index)) return;
        SitDown(index, interactor);
    }

    private void Update()
    {
        if (activeSeat >= 0 && ExitPressed()) StandUp();
        if (swings == null) return;
        for (int i = 0; i < swings.Length; i++)
        {
            if (swings[i] == null || swings[i].pivot == null) continue;
            bool occupied = i == activeSeat;
            UpdateSwing(swings[i], occupied ? SwingInput() : 0f, occupied);
        }
        if (activeSeat >= 0)
        {
            Vector2 mouse = MouseInput();
            targetYaw += mouse.x * mouseSensitivity;
            targetPitch = Mathf.Clamp(targetPitch - mouse.y * mouseSensitivity, -80f, 80f);
            float smoothing = 1f - Mathf.Exp(-cameraSmoothness * Time.deltaTime);
            yaw = Mathf.Lerp(yaw, targetYaw, smoothing);
            pitch = Mathf.Lerp(pitch, targetPitch, smoothing);
        }
    }

    private Quaternion RestWorldRotation(SwingSeat seat)
    {
        return seat.pivot.parent != null
            ? seat.pivot.parent.rotation * seat.startRotation
            : seat.startRotation;
    }

    private Vector3 RestForward(SwingSeat seat)
    {
        Quaternion rest = RestWorldRotation(seat);
        // The red local +X arrow defines the front of this seat.
        Vector3 forward = Vector3.ProjectOnPlane(rest * Vector3.right, Vector3.up);
        if (forward.sqrMagnitude < 0.000001f)
            forward = Vector3.ProjectOnPlane(rest * Vector3.forward, Vector3.up);
        return forward.normalized;
    }

    private Vector3 LocalHingeAxis(SwingSeat seat)
    {
        if (!autoRotationAxis && rotationAxis.sqrMagnitude > 0.000001f)
            return rotationAxis.normalized;
        Vector3 worldAxis = Vector3.Cross(Vector3.up, RestForward(seat)).normalized;
        return Quaternion.Inverse(RestWorldRotation(seat)) * worldAxis;
    }

    private void UpdateSwing(SwingSeat seat, float input, bool occupied)
    {
        float dt = Time.deltaTime;
        seat.smoothInput = occupied
            ? Mathf.MoveTowards(seat.smoothInput, input, inputSmoothness * dt)
            : 0f;
        if (!occupied) seat.pauseTimer = 0f;
        float currentDamping = occupied ? damping : emptyDamping;
        Vector3 localAxis = LocalHingeAxis(seat);
        Vector3 worldAxis = RestWorldRotation(seat) * localAxis;
        // Positive W input must move the hanging seat toward its own front.
        float forwardSign = Vector3.Dot(Vector3.Cross(worldAxis, Vector3.down), RestForward(seat)) >= 0f ? 1f : -1f;
        int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.005f));
        float step = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            if (seat.pauseTimer > 0f)
            {
                seat.pauseTimer -= step;
                continue;
            }
            float previousVelocity = seat.velocity;
            float gravity = -Mathf.Sin(seat.angle * Mathf.Deg2Rad) * spring * Mathf.Rad2Deg;
            float progress = Mathf.Abs(seat.angle) / Mathf.Max(maxAngle, 1f);
            float inputForce = forwardSign * seat.smoothInput * swingForce;
            if (inputForce * seat.angle > 0f)
                inputForce *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 0.95f, progress));
            seat.velocity += (gravity - seat.velocity * currentDamping + inputForce) * step;
            seat.angle += seat.velocity * step;
            bool reachedLimit = false;
            if (seat.angle >= maxAngle)
            {
                seat.angle = maxAngle;
                reachedLimit = seat.velocity > 0f;
                if (reachedLimit) seat.velocity = 0f;
            }
            else if (seat.angle <= -maxAngle)
            {
                seat.angle = -maxAngle;
                reachedLimit = seat.velocity < 0f;
                if (reachedLimit) seat.velocity = 0f;
            }
            bool reachedApex = previousVelocity * seat.angle > 0f && seat.velocity * seat.angle <= 0f;
            bool highEnough = Mathf.Abs(seat.angle) >= maxAngle * apexThreshold;
            if (reachedLimit || (reachedApex && highEnough))
            {
                seat.velocity = 0f;
                seat.pauseTimer = occupied ? apexPause : 0f;
            }
        }
        if (!occupied && Mathf.Abs(seat.angle) < 0.1f && Mathf.Abs(seat.velocity) < 0.25f)
        {
            seat.angle = 0f;
            seat.velocity = 0f;
        }
        seat.pivot.localRotation = seat.startRotation * Quaternion.AngleAxis(seat.angle, localAxis);
    }

    private void LateUpdate()
    {
        if (activeSeat < 0) return;
        SwingSeat seat = swings[activeSeat];
        // Use the live anchor when it belongs to the moving seat.
        // Otherwise follow the pivot-relative pose captured at the moment of boarding.
        bool followsPivot = seat.sitPoint == seat.pivot || seat.sitPoint.IsChildOf(seat.pivot);
        Vector3 anchorPosition = followsPivot ? seat.sitPoint.position : seat.pivot.TransformPoint(seat.seatLocalPosition);
        Vector3 seatPosition = anchorPosition + seat.pivot.rotation * seat.cameraOffset;
        player.position = seatPosition - Vector3.up * cameraHeight;
        if (ridingCamera == null) return;
        ridingCamera.position = seatPosition;
        Vector3 worldAxis = RestWorldRotation(seat) * LocalHingeAxis(seat);
        // Face local +X at boarding, then tilt with the selected swing.
        Quaternion frontRotation = Quaternion.LookRotation(RestForward(seat), Vector3.up);
        Quaternion swingRotation = Quaternion.AngleAxis(seat.angle * cameraTilt, worldAxis) * frontRotation;
        Quaternion mouseRotation = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, Vector3.right);
        ridingCamera.rotation = swingRotation * mouseRotation;
    }

    private void SitDown(int index, PlayerInteractor interactor)
    {
        ridingCamera = playerCamera;
        SwingSeat seat = swings[index];
        if (ridingCamera == player || player.IsChildOf(ridingCamera) ||
            seat.pivot == ridingCamera || seat.pivot.IsChildOf(ridingCamera))
        {
            Debug.LogError("[Swing] Assign the player camera or its holder, not the Player root.", this);
            ridingCamera = null;
            return;
        }
        // Recompute the relative anchor from the current world pose, not Start().
        seat.seatLocalPosition = seat.pivot.InverseTransformPoint(seat.sitPoint.position);
        savedPlayerRotation = player.rotation;
        savedCameraParent = ridingCamera.parent;
        savedCameraSibling = ridingCamera.GetSiblingIndex();
        savedCameraPosition = ridingCamera.localPosition;
        savedCameraRotation = ridingCamera.localRotation;
        savedCameraScale = ridingCamera.localScale;
        if (controller != null) controllerWasEnabled = controller.enabled;
        activeSeat = index;
        occupiedSwing = this;
        PausePlayerScripts(interactor);
        if (controller != null) controller.enabled = false;
        yaw = pitch = targetYaw = targetPitch = 0f;
        // Keep the actual rendering camera attached to this seat while riding.
        ridingCamera.SetParent(seat.pivot, true);
        ridingCamera.localPosition = seat.seatLocalPosition;
        LateUpdate();
    }

    private void StandUp()
    {
        SwingSeat seat = swings[activeSeat];
        Transform exit = seat.exitPoint;
        seat.smoothInput = 0f;
        seat.pauseTimer = 0f;
        activeSeat = -1;
        player.SetPositionAndRotation(exit.position, savedPlayerRotation);
        if (ridingCamera != null)
        {
            ridingCamera.SetParent(savedCameraParent, false);
            ridingCamera.SetSiblingIndex(savedCameraSibling);
            ridingCamera.localPosition = savedCameraPosition;
            ridingCamera.localRotation = savedCameraRotation;
            ridingCamera.localScale = savedCameraScale;
        }
        ridingCamera = null;
        savedCameraParent = null;
        if (controller != null) controller.enabled = controllerWasEnabled;
        for (int i = 0; i < pausedScripts.Count; i++)
        {
            Behaviour b = pausedScripts[i];
            if (b != null) b.enabled = previousStates[i];
        }
        pausedScripts.Clear();
        previousStates.Clear();
        if (occupiedSwing == this) occupiedSwing = null;
    }

    private void OnDisable()
    {
        if (activeSeat >= 0 && player != null && playerCamera != null) StandUp();
        if (occupiedSwing == this) occupiedSwing = null;
    }

    private bool ExitPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Q);
#endif
    }
    private float SwingInput()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current == null) return 0f;
        return (Keyboard.current.wKey.isPressed ? 1f : 0f) - (Keyboard.current.sKey.isPressed ? 1f : 0f);
#else
        return (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
#endif
    }
    private Vector2 MouseInput()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
#else
        return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 15f;
#endif
    }
}
