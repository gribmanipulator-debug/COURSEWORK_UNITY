
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class SwingInteraction : MonoBehaviour
{
    [System.Serializable]
    public class SwingSeat
    {
        public Transform pivot;
        public Transform sitPoint;
        public Transform exitPoint;

        [HideInInspector] public float angle;
        [HideInInspector] public float velocity;
        [HideInInspector] public float smoothInput;
        [HideInInspector] public float pauseTimer;
        [HideInInspector] public Quaternion startRotation;
    }

    [Header("Swings")]
    public SwingSeat[] swings;

    [Header("Player")]
    public Transform player;
    public Transform playerCamera;
    public Behaviour[] disableWhileSeated;

    [Header("Swing Settings")]
    public float interactionDistance = 2f;
    public float maxAngle = 90f;
    public float swingForce = 220f;
    public float spring = 2.5f;
    public float damping = 0.25f;
    public float inputSmoothness = 3f;
    public Vector3 rotationAxis = Vector3.right;

    [Header("Apex Settings")]
    public float apexPause = 0.15f;

    [Range(0f, 1f)]
    public float apexThreshold = 0.8f;

    [Header("Camera Settings")]
    public float cameraHeight = 0.75f;
    public float mouseSensitivity = 0.12f;

    [Range(0f, 1f)]
    public float cameraTilt = 0.8f;

    public float cameraSmoothness = 10f;

    private int activeSeat = -1;

    private float yaw;
    private float pitch;
    private float targetYaw;
    private float targetPitch;

    private CharacterController controller;
    private bool controllerWasEnabled;
    private bool[] previousStates;

    private Vector3 savedCameraPosition;
    private Quaternion savedCameraRotation;
    private Quaternion savedPlayerRotation;

    private void Start()
    {
        controller = player.GetComponent<CharacterController>();

        foreach (SwingSeat seat in swings)
        {
            seat.startRotation = seat.pivot.localRotation;
        }
    }

    private void Update()
    {
        // E — сісти
        if (activeSeat < 0 && InteractPressed())
        {
            FindSeat();
        }

        // Q — злізти
        if (activeSeat >= 0 && ExitPressed())
        {
            StandUp();
        }

        for (int i = 0; i < swings.Length; i++)
        {
            float input = i == activeSeat
                ? SwingInput()
                : 0f;

            UpdateSwing(swings[i], input);
        }

        if (activeSeat >= 0)
        {
            Vector2 mouse = MouseInput();

            targetYaw += mouse.x * mouseSensitivity;
            targetPitch -= mouse.y * mouseSensitivity;

            targetPitch = Mathf.Clamp(
                targetPitch, -80f, 80f);

            float smoothing = 1f - Mathf.Exp(
                -cameraSmoothness * Time.deltaTime);

            yaw = Mathf.Lerp(yaw, targetYaw, smoothing);
            pitch = Mathf.Lerp(pitch, targetPitch, smoothing);
        }
    }

    private void UpdateSwing(SwingSeat seat, float input)
    {
        float dt = Time.deltaTime;

        seat.smoothInput = Mathf.MoveTowards(
            seat.smoothInput,
            input,
            inputSmoothness * dt);

        int steps = Mathf.Max(
            1, Mathf.CeilToInt(dt / 0.005f));

        float step = dt / steps;

        for (int i = 0; i < steps; i++)
        {
            // Коротка затримка у верхній точці
            if (seat.pauseTimer > 0f)
            {
                seat.pauseTimer -= step;
                continue;
            }

            float previousVelocity = seat.velocity;

            float gravity =
                -Mathf.Sin(seat.angle * Mathf.Deg2Rad)
                * spring * Mathf.Rad2Deg;

            float progress =
                Mathf.Abs(seat.angle) /
                Mathf.Max(maxAngle, 1f);

            float inputForce =
                -seat.smoothInput * swingForce;

            // Плавно зменшуємо силу розгону
            // при наближенні до крайньої точки
            if (inputForce * seat.angle > 0f)
            {
                float fade = Mathf.SmoothStep(
                    0f, 1f,
                    Mathf.InverseLerp(0.65f, 0.95f, progress));

                inputForce *= 1f - fade;
            }

            float acceleration =
                gravity
                - seat.velocity * damping
                + inputForce;

            seat.velocity += acceleration * step;
            seat.angle += seat.velocity * step;

            bool reachedLimit = false;

            if (seat.angle >= maxAngle)
            {
                seat.angle = maxAngle;
                reachedLimit = seat.velocity > 0f;

                if (reachedLimit)
                    seat.velocity = 0f;
            }
            else if (seat.angle <= -maxAngle)
            {
                seat.angle = -maxAngle;
                reachedLimit = seat.velocity < 0f;

                if (reachedLimit)
                    seat.velocity = 0f;
            }

            // Перевіряємо зміну напрямку руху
            bool reachedApex =
                previousVelocity * seat.angle > 0f &&
                seat.velocity * seat.angle <= 0f;

            bool highEnough =
                Mathf.Abs(seat.angle) >=
                maxAngle * apexThreshold;

            if (reachedLimit || (reachedApex && highEnough))
            {
                seat.velocity = 0f;
                seat.pauseTimer = apexPause;
            }
        }

        seat.pivot.localRotation =
            seat.startRotation *
            Quaternion.AngleAxis(
                seat.angle,
                rotationAxis.normalized);
    }

    private void LateUpdate()
    {
        if (activeSeat < 0)
            return;

        SwingSeat seat = swings[activeSeat];
        Transform point = seat.sitPoint;

        player.position =
            point.position - Vector3.up * cameraHeight;

        playerCamera.position = point.position;

        Vector3 worldAxis =
            seat.pivot.TransformDirection(
                rotationAxis.normalized);

        Quaternion tiltCorrection =
            Quaternion.AngleAxis(
                -seat.angle * (1f - cameraTilt),
                worldAxis);

        Quaternion swingRotation =
            tiltCorrection * point.rotation;

        Quaternion mouseRotation =
            Quaternion.AngleAxis(yaw, Vector3.up) *
            Quaternion.AngleAxis(pitch, Vector3.right);

        playerCamera.rotation =
            swingRotation * mouseRotation;
    }

    private void FindSeat()
    {
        int nearest = -1;
        float distance = interactionDistance;

        for (int i = 0; i < swings.Length; i++)
        {
            float d = Vector3.Distance(
                playerCamera.position,
                swings[i].sitPoint.position);

            if (d < distance)
            {
                distance = d;
                nearest = i;
            }
        }

        if (nearest >= 0)
            SitDown(nearest);
    }

    private void SitDown(int index)
    {
        savedPlayerRotation = player.rotation;
        savedCameraPosition = playerCamera.localPosition;
        savedCameraRotation = playerCamera.localRotation;

        previousStates =
            new bool[disableWhileSeated.Length];

        for (int i = 0; i < disableWhileSeated.Length; i++)
        {
            if (disableWhileSeated[i] == null)
                continue;

            previousStates[i] =
                disableWhileSeated[i].enabled;

            disableWhileSeated[i].enabled = false;
        }

        if (controller != null)
        {
            controllerWasEnabled = controller.enabled;
            controller.enabled = false;
        }

        activeSeat = index;

        yaw = 0f;
        pitch = 0f;
        targetYaw = 0f;
        targetPitch = 0f;
    }

    private void StandUp()
    {
        Transform exit = swings[activeSeat].exitPoint;

        activeSeat = -1;

        player.SetPositionAndRotation(
            exit.position,
            savedPlayerRotation);

        playerCamera.localPosition = savedCameraPosition;
        playerCamera.localRotation = savedCameraRotation;

        if (controller != null)
            controller.enabled = controllerWasEnabled;

        for (int i = 0; i < disableWhileSeated.Length; i++)
        {
            if (disableWhileSeated[i] != null)
                disableWhileSeated[i].enabled =
                    previousStates[i];
        }
    }

    private bool InteractPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null &&
               Keyboard.current.eKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.E);
#endif
    }

    private bool ExitPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null &&
               Keyboard.current.qKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Q);
#endif
    }

    private float SwingInput()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current == null)
            return 0f;

        return (Keyboard.current.wKey.isPressed ? 1f : 0f)
             - (Keyboard.current.sKey.isPressed ? 1f : 0f);
#else
        return (Input.GetKey(KeyCode.W) ? 1f : 0f)
             - (Input.GetKey(KeyCode.S) ? 1f : 0f);
#endif
    }

    private Vector2 MouseInput()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null
            ? Mouse.current.delta.ReadValue()
            : Vector2.zero;
#else
        return new Vector2(
            Input.GetAxisRaw("Mouse X"),
            Input.GetAxisRaw("Mouse Y")) * 15f;
#endif
    }
}
