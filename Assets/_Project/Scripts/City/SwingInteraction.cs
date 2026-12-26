// Розгойдування й камера.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(10000)]
public class SwingInteraction : MonoBehaviour
{
    // Кожне сидіння має власну вісь підвісу, точки посадки й виходу та стан руху.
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
        [System.NonSerialized] public AudioSource effectsSource;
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

    [Header("Player Footsteps")]
    [Tooltip("Assign only the player's dedicated footstep Audio Sources on the scene instance.")]
    [SerializeField] private AudioSource[] footstepSources;
    [Tooltip("Optional: component responsible only for playing footsteps.")]
    [SerializeField] private Behaviour footstepScript;
    private readonly Dictionary<AudioSource, bool> previousFootstepMute = new Dictionary<AudioSource, bool>();
    private bool footstepsSuppressed, footstepScriptWasEnabled;

    [Header("Audio")]
    [SerializeField] private AudioClip[] sitSounds;
    [SerializeField] private AudioClip[] ascendingSounds;
    [SerializeField] private AudioClip[] descendingSounds;
    [SerializeField] private AudioClip[] windSounds;
    [SerializeField] private AudioClip[] exitSounds;
    [SerializeField, Range(0f, 3f)] private float sitVolume = 0.65f;
    [SerializeField, Range(0f, 3f)] private float ascendingVolume = 0.5f;
    [SerializeField, Range(0f, 3f)] private float descendingVolume = 0.5f;
    [SerializeField, Range(0f, 1f)] private float windVolume = 0.6f;
    [SerializeField, Range(0f, 3f)] private float exitVolume = 0.65f;
    [SerializeField, Min(1f)] private float squeakAngle = 15f;
    [SerializeField, Min(0f)] private float windStartSpeed = 45f;
    [SerializeField, Min(1f)] private float windFullSpeed = 160f;
    [SerializeField] private AudioMixerGroup audioMixerGroup;

    private AudioSource windSource;
    private bool windActive;
    private int activeSeat = -1;
    public bool IsRiding => activeSeat >= 0;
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

    // Запам’ятовуємо початковий поворот, від якого відхилятиметься кожне сидіння.
    private void Start()
    {
        windSource = CreateAudioSource(transform, false);
        windSource.loop = false;
        windSource.volume = 0f;
        if (swings == null) return;
        foreach (SwingSeat seat in swings)
            if (seat != null && seat.pivot != null)
            {
                seat.startRotation = seat.pivot.localRotation;
                seat.effectsSource = CreateAudioSource(seat.pivot, true);
            }
    }

    // Знаходимо камеру й контролер того гравця, який взаємодіє з гойдалкою.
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

    // Зберігаємо стан звичайного керування перед тим, як його призупинити.
    private void PausePlayerScripts(PlayerInteractor interactor)
    {
        pausedScripts.Clear();
        previousStates.Clear();
        PauseScript(player.GetComponent<PlayerMovement>());
        PauseScript(interactor.GetComponent<PlayerLook>());
        PauseScript(ridingCamera.GetComponent<CameraMovementEffects>());
        PauseScript(interactor);
    }

    // Перевіряємо індекс, зайнятість, потрібні точки та відстань до сидіння.
    public bool CanSit(int index)
    {
        if (!isActiveAndEnabled || activeSeat >= 0 || occupiedSwing != null ||
            swings == null || index < 0 || index >= swings.Length) return false;
        if ((player == null || playerCamera == null) && !ResolvePlayer(null)) return false;
        SwingSeat seat = swings[index];
        return seat != null && seat.pivot != null && seat.sitPoint != null && seat.exitPoint != null
            && Vector3.Distance(playerCamera.position, seat.sitPoint.position) <= interactionDistance;
    }

    // PlayerInteractor уже обробив E. Тут перевіряємо, чи можна сісти.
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
        // Обчислюємо рух усіх сидінь, але W і S впливають лише на зайняте.
        for (int i = 0; i < swings.Length; i++)
        {
            if (swings[i] == null || swings[i].pivot == null) continue;
            bool occupied = i == activeSeat;
            UpdateSwing(swings[i], occupied ? SwingInput() : 0f, occupied);
        }
        UpdateWindAudio(activeSeat >= 0 ? Mathf.Abs(swings[activeSeat].velocity) : 0f, Time.deltaTime);
        if (activeSeat >= 0)
        {
            // Миша задає бажаний напрямок, до якого погляд плавно наближається.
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
        // У цієї моделі напрямок уперед задає локальна вісь +X.
        Vector3 forward = Vector3.ProjectOnPlane(rest * Vector3.right, Vector3.up);
        if (forward.sqrMagnitude < 0.000001f)
            forward = Vector3.ProjectOnPlane(rest * Vector3.forward, Vector3.up);
        return forward.normalized;
    }

    // Знаходимо вісь обертання підвісу або використовуємо задану вручну.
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
        // Поступово нарощуємо поштовх, щоб уникнути різкого ривка.
        seat.smoothInput = occupied
            ? Mathf.MoveTowards(seat.smoothInput, input, inputSmoothness * dt)
            : 0f;
        if (!occupied) seat.pauseTimer = 0f;
        float currentDamping = occupied ? damping : emptyDamping;
        Vector3 localAxis = LocalHingeAxis(seat);
        Vector3 worldAxis = RestWorldRotation(seat) * localAxis;
        // Узгоджуємо знак поштовху W з напрямком конкретного сидіння.
        float forwardSign = Vector3.Dot(Vector3.Cross(worldAxis, Vector3.down), RestForward(seat)) >= 0f ? 1f : -1f;
        // Ділимо кадр на кроки до 0,005 с, щоб рух був стійкішим при низькому FPS.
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
            float previousAngle = Mathf.Abs(seat.angle);
            // Знак мінус спрямовує прискорення до нижньої точки. Sin приймає радіани.
            float gravity = -Mathf.Sin(seat.angle * Mathf.Deg2Rad) * spring * Mathf.Rad2Deg;
            float progress = Mathf.Abs(seat.angle) / Mathf.Max(maxAngle, 1f);
            float inputForce = forwardSign * seat.smoothInput * swingForce;
            // Біля межі послаблюємо поштовх, який ще збільшує відхилення.
            if (inputForce * seat.angle > 0f)
                inputForce *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 0.95f, progress));
            // Спочатку оновлюємо швидкість за сумою прискорень, потім змінюємо кут.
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
            // Зміна напрямку на достатній висоті запускає коротку паузу для пасажира.
            bool reachedApex = previousVelocity * seat.angle > 0f && seat.velocity * seat.angle <= 0f;
            bool highEnough = Mathf.Abs(seat.angle) >= maxAngle * apexThreshold;
            if (reachedLimit || (reachedApex && highEnough))
            {
                seat.velocity = 0f;
                seat.pauseTimer = occupied ? apexPause : 0f;
            }
            UpdateSqueakAudio(seat, previousAngle, Mathf.Abs(seat.angle), previousVelocity);
        }
        if (!occupied && Mathf.Abs(seat.angle) < 0.1f && Mathf.Abs(seat.velocity) < 0.25f)
        {
            seat.angle = 0f;
            seat.velocity = 0f;
        }
        // Застосовуємо обчислений кут до шарніра відносно його початкового повороту.
        seat.pivot.localRotation = seat.startRotation * Quaternion.AngleAxis(seat.angle, localAxis);
    }

    private void LateUpdate()
    {
        if (activeSeat < 0) return;
        SwingSeat seat = swings[activeSeat];
        // Після обертання знаходимо актуальне положення сидіння для камери.
        bool followsPivot = seat.sitPoint == seat.pivot || seat.sitPoint.IsChildOf(seat.pivot);
        Vector3 anchorPosition = followsPivot ? seat.sitPoint.position : seat.pivot.TransformPoint(seat.seatLocalPosition);
        Vector3 seatPosition = anchorPosition + seat.pivot.rotation * seat.cameraOffset;
        player.position = seatPosition - Vector3.up * cameraHeight;
        if (ridingCamera == null) return;
        ridingCamera.position = seatPosition;
        Vector3 worldAxis = RestWorldRotation(seat) * LocalHingeAxis(seat);
        // До нахилу гойдалки додаємо поворот голови від миші.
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
        // Зберігаємо місце посадки відносно шарніра та початкові параметри камери.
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
        PlayRandom(seat.effectsSource, sitSounds, sitVolume);
        PausePlayerScripts(interactor);
        SuppressFootsteps();
        if (controller != null) controller.enabled = false;
        yaw = pitch = targetYaw = targetPitch = 0f;
        // Тимчасово робимо камеру дочірнім об’єктом шарніра обраного сидіння.
        ridingCamera.SetParent(seat.pivot, true);
        ridingCamera.localPosition = seat.seatLocalPosition;
        LateUpdate();
    }

    // На Q ставимо гравця біля сидіння, повертаємо камеру й керування.
    private void StandUp()
    {
        SwingSeat seat = swings[activeSeat];
        Transform exit = seat.exitPoint;
        PlayRandom(seat.effectsSource, exitSounds, exitVolume);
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
        RestoreFootsteps();
        for (int i = 0; i < pausedScripts.Count; i++)
        {
            Behaviour b = pausedScripts[i];
            if (b != null) b.enabled = previousStates[i];
        }
        pausedScripts.Clear();
        previousStates.Clear();
        if (occupiedSwing == this) occupiedSwing = null;
    }

    // На час катання запам’ятовуємо стан звуків кроків і приглушуємо їх.
    private void SuppressFootsteps()
    {
        if (footstepsSuppressed) return;
        footstepsSuppressed = true;
        previousFootstepMute.Clear();
        footstepScriptWasEnabled = footstepScript != null && footstepScript != this && footstepScript.enabled;
        if (footstepScriptWasEnabled) footstepScript.enabled = false;
        if (footstepSources == null) return;
        foreach (AudioSource source in footstepSources)
        {
            if (source == null || previousFootstepMute.ContainsKey(source)) continue;
            previousFootstepMute.Add(source, source.mute);
            source.Stop();
            source.mute = true;
        }
    }

    private void RestoreFootsteps()
    {
        if (!footstepsSuppressed) return;
        footstepsSuppressed = false;
        foreach (var entry in previousFootstepMute)
        {
            if (entry.Key == null) continue;
            entry.Key.Stop();
            entry.Key.mute = entry.Value;
        }
        previousFootstepMute.Clear();
        if (footstepScriptWasEnabled && footstepScript != null) footstepScript.enabled = true;
        footstepScriptWasEnabled = false;
    }

    // Для просторових ефектів і вітру створюємо окремі джерела.
    private AudioSource CreateAudioSource(Transform owner, bool spatial)
    {
        AudioSource source = owner.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = spatial ? 1f : 0f;
        source.dopplerLevel = 0f;
        source.outputAudioMixerGroup = audioMixerGroup;
        if (spatial)
        {
            source.minDistance = 1f;
            source.maxDistance = 12f;
            source.rolloffMode = AudioRolloffMode.Linear;
        }
        return source;
    }

    private sealed class ClipBag
    {
        public readonly List<AudioClip> remaining = new List<AudioClip>();
        public AudioClip last;
    }

    private readonly Dictionary<AudioClip[], ClipBag> clipBags =
        new Dictionary<AudioClip[], ClipBag>();

    // Перемішуємо унікальні кліпи й беремо по одному до вичерпання набору.
    private AudioClip RandomClip(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;
        if (!clipBags.TryGetValue(clips, out ClipBag bag))
        {
            bag = new ClipBag();
            clipBags.Add(clips, bag);
        }

        if (bag.remaining.Count == 0)
        {
            foreach (AudioClip clip in clips)
                if (clip != null && !bag.remaining.Contains(clip))
                    bag.remaining.Add(clip);

            for (int i = bag.remaining.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                AudioClip temp = bag.remaining[i];
                bag.remaining[i] = bag.remaining[j];
                bag.remaining[j] = temp;
            }

            int lastIndex = bag.remaining.Count - 1;
            if (lastIndex > 0 && bag.remaining[lastIndex] == bag.last)
            {
                int j = Random.Range(0, lastIndex);
                AudioClip temp = bag.remaining[j];
                bag.remaining[j] = bag.remaining[lastIndex];
                bag.remaining[lastIndex] = temp;
            }
        }

        if (bag.remaining.Count == 0) return null;
        int index = bag.remaining.Count - 1;
        AudioClip result = bag.remaining[index];
        bag.remaining.RemoveAt(index);
        bag.last = result;
        return result;
    }

    private void PlayRandom(AudioSource source, AudioClip[] clips, float volume)
    {
        if (source == null || volume <= 0f) return;
        AudioClip clip = RandomClip(clips);
        if (clip != null) source.PlayOneShot(clip, Mathf.Clamp(volume, 0f, 3f));
    }

    private void UpdateSqueakAudio(SwingSeat seat, float before, float after, float beforeVelocity)
    {
        float marker = Mathf.Min(Mathf.Max(squeakAngle, 1f), Mathf.Max(maxAngle, 1f));
        float normalizedSpeed = Mathf.Clamp01(Mathf.Max(Mathf.Abs(beforeVelocity), Mathf.Abs(seat.velocity))
            / Mathf.Max(windFullSpeed, 1f));
        float gain = Mathf.Lerp(0.25f, 1f, normalizedSpeed);
        // Вибираємо звук підйому або спуску за напрямком перетину заданого кута.
        if (before < marker && after >= marker)
            PlayRandom(seat.effectsSource, ascendingSounds, ascendingVolume * gain);
        else if (before >= marker && after < marker)
            PlayRandom(seat.effectsSource, descendingSounds, descendingVolume * gain);
    }

    // Гучність вітру залежить від модуля швидкості зайнятого сидіння.
    private void UpdateWindAudio(float angularSpeed, float dt)
    {
        if (windSource == null) return;
        float intensity = activeSeat >= 0 ? Mathf.InverseLerp(windStartSpeed,
            Mathf.Max(windStartSpeed + 1f, windFullSpeed), angularSpeed) : 0f;
        if (intensity > 0f && !windActive)
        {
            windActive = true;
            windSource.clip = RandomClip(windSounds);
            if (windSource.clip != null) windSource.Play();
        }
        windSource.volume = Mathf.MoveTowards(windSource.volume, windVolume * intensity, 5f * dt);
        if (intensity <= 0f && windSource.volume <= 0f)
        {
            windSource.Stop();
            windActive = false;
        }
    }

    // Якщо гойдалку вимкнули під час катання, повертаємо керування.
    private void OnDisable()
    {
        if (activeSeat >= 0 && player != null && playerCamera != null) StandUp();
        RestoreFootsteps();
        if (occupiedSwing == this) occupiedSwing = null;
        if (swings != null)
            foreach (SwingSeat seat in swings)
                if (seat != null && seat.effectsSource != null) seat.effectsSource.Stop();
        if (windSource != null) { windSource.Stop(); windSource.volume = 0f; }
        windActive = false;
    }

    private bool ExitPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Q);
#endif
    }
    // W дає +1, S дає −1. Одночасне натискання дає нуль.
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
