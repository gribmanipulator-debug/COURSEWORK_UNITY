// Обертання каруселі.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Audio;
using TMPro;

[DefaultExecutionOrder(10000)]
public class CarouselInteraction : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [Header("Carousel")]
    [SerializeField] private Transform rotationPivot;
    [SerializeField] private Transform sitPoint;
    [SerializeField] private Transform exitPoint;
    [SerializeField] private Collider centerHandle;
    [SerializeField] private ItemOutline wholeOutline;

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

    [Header("Player Footsteps")]
    [Tooltip("Assign only the player's dedicated footstep Audio Sources on the scene instance.")]
    [SerializeField] private AudioSource[] footstepSources;
    [Tooltip("Optional: component responsible only for playing footsteps.")]
    [SerializeField] private Behaviour footstepScript;
    private readonly Dictionary<AudioSource, bool> previousFootstepMute = new Dictionary<AudioSource, bool>();
    private bool footstepsSuppressed, footstepScriptWasEnabled;

    [Header("Audio")]
    [SerializeField] private AudioClip[] sitSounds;
    [SerializeField] private AudioClip[] pushSounds;
    [SerializeField] private AudioClip[] rotationSounds;
    [SerializeField] private AudioClip[] windSounds;
    [SerializeField] private AudioClip[] exitSounds;
    [SerializeField, Range(0f, 3f)] private float sitVolume = 0.65f;
    [SerializeField, Range(0f, 3f)] private float pushVolume = 0.35f;
    [SerializeField, Range(0f, 3f)] private float rotationVolume = 0.4f;
    [SerializeField, Range(0f, 1f)] private float windVolume = 0.6f;
    [SerializeField, Range(0f, 3f)] private float exitVolume = 0.65f;
    [SerializeField, Range(0f, 359f)] private float squeakAngle = 90f;
    [SerializeField, Range(0f, 0.95f)] private float windStartSpeed = 0.2f;
    [SerializeField] private AudioMixerGroup audioMixerGroup;

    private AudioSource effectsSource, windSource;
    private float rotationPhase;
    private bool windActive;

    private static CarouselInteraction activeCarousel;

    private float speed;
    private float yaw, pitch, targetYaw, targetPitch;
    private PlayerInteractor rider;
    private CharacterController controller;
    private Transform player, playerCamera;
    private PlayerMovement movement;
    private PlayerLook look;
    private CameraMovementEffects cameraEffects;
    private bool controllerEnabled, movementEnabled, lookEnabled, effectsEnabled;
    private bool interactorEnabled;
    private int boardingFrame;
    private TMP_Text ridingPrompt;
    private Quaternion savedPlayerRotation, savedCameraRotation;
    private Vector3 savedCameraPosition;

    // Для посадки потрібні платформа, дві точки й центральний поручень.
    private bool Ready => isActiveAndEnabled && rotationPivot != null &&
        sitPoint != null && exitPoint != null && centerHandle != null;

    private void Awake()
    {
        if (centerHandle == null) centerHandle = GetComponent<Collider>();

        if (wholeOutline == null) wholeOutline = GetComponent<ItemOutline>();
        effectsSource = CreateAudioSource(transform, true);
        windSource = CreateAudioSource(transform, false);
        windSource.loop = true;
        windSource.volume = 0f;
    }

    public void InteractFromChild(PlayerInteractor interactor) => Interact(interactor);

    public string GetChildPrompt() => GetInteractionPrompt();

    public CursorIconType GetCursorIconType() => CursorIconType.Default;

    public string GetInteractionPrompt() => Ready && activeCarousel == null ? "[E] СІСТИ" : "";

    public void Interact(PlayerInteractor interactor)
    {
        if (!Ready || interactor == null || activeCarousel != null) return;
        SitDown(interactor);
    }

    // Зберігаємо налаштування камери та компонентів керування перед посадкою.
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
        GameObject promptObject = GameObject.Find("Text_InteractionPrompt");
        ridingPrompt = promptObject != null ? promptObject.GetComponent<TMP_Text>() : null;
        interactorEnabled = rider.enabled;
        rider.enabled = false;
        SuppressFootsteps();
        activeCarousel = this;
        // Запам’ятовуємо кадр посадки, щоб одне E не дало ще й поштовх.
        boardingFrame = Time.frameCount;
        PlayRandom(effectsSource, sitSounds, sitVolume);
        if (ridingPrompt != null)
        {
            ridingPrompt.text = "[E] РОЗКРУТИТИ   [Q] ЗЛІЗТИ";
            ridingPrompt.gameObject.SetActive(true);
        }
        yaw = targetYaw = 0f;
        // Визначаємо початковий нахил погляду за висотою поручня.
        Bounds handleBounds = centerHandle.bounds;
        Vector3 handleAim = handleBounds.center;
        handleAim.y = Mathf.Lerp(handleBounds.min.y, handleBounds.max.y, 0.9f);
        Vector3 toHandle = handleAim - sitPoint.position;
        float horizontalDistance = Vector3.ProjectOnPlane(toHandle, Vector3.up).magnitude;
        pitch = targetPitch = horizontalDistance > 0.001f
            ? Mathf.Clamp(-Mathf.Atan2(toHandle.y, horizontalDistance) * Mathf.Rad2Deg, -80f, 80f)
            : 0f;
        UpdateRiderPose();
        UpdateRidingOutline();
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

        // Після посадки E додає швидкість до maxSpeed незалежно від підсвічування.
        if (occupied && Time.frameCount != boardingFrame &&
            Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            speed = Mathf.Min(maxSpeed, speed + speedPerPress);
            PlayRandom(effectsSource, pushSounds, pushVolume);
        }

        float dt = Time.deltaTime;
        float previousSpeed = speed;
        // Опір зменшує швидкість до нуля. Для порожньої каруселі є окреме значення.
        speed = Mathf.MoveTowards(speed, 0f, (occupied ? damping : emptyDamping) * dt);
        float direction = reverseDirection ? -1f : 1f;
        if (previousSpeed > 0f)
        {
            // Середня швидкість за кадр, помножена на час кадру, дає кут повороту.
            float delta = direction * (previousSpeed + speed) * 0.5f * dt;
            rotationPivot.Rotate(Vector3.up, delta, Space.World);
            UpdateRotationAudio(delta, (previousSpeed + speed) * 0.5f);
        }
        UpdateWindAudio(occupied, dt);

        if (!occupied) return;
        Vector2 mouse = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
        targetYaw += mouse.x * mouseSensitivity;
        targetPitch = Mathf.Clamp(targetPitch - mouse.y * mouseSensitivity, -80f, 80f);
        float smooth = 1f - Mathf.Exp(-cameraSmoothness * dt);
        yaw = Mathf.Lerp(yaw, targetYaw, smooth);
        pitch = Mathf.Lerp(pitch, targetPitch, smooth);
    }

    // Після руху платформи оновлюємо положення пасажира та підсвічування.
    private void LateUpdate()
    {
        if (activeCarousel != this) return;
        UpdateRiderPose();
        UpdateRidingOutline();
    }

    private void UpdateRidingOutline()
    {
        if (wholeOutline == null || playerCamera == null) return;

        // Шукаємо найближчий колайдер перед камерою, пропускаючи самого гравця.
        Physics.SyncTransforms();
        Ray ray = new Ray(playerCamera.position, playerCamera.forward);
        RaycastHit[] hits = Physics.RaycastAll(ray, 3f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Collider nearest = null;
        float nearestDistance = float.PositiveInfinity;
        foreach (RaycastHit hit in hits)
        {
            Collider candidate = hit.collider;
            if (candidate == null || hit.distance >= nearestDistance) continue;
            if (player != null && (candidate.transform == player ||
                candidate.transform.IsChildOf(player))) continue;
            nearest = candidate;
            nearestDistance = hit.distance;
        }
        // Підсвічуємо карусель, коли найближчою є вона або її дочірня деталь.
        bool hovering = nearest != null &&
            (nearest.transform == transform || nearest.transform.IsChildOf(transform));
        wholeOutline.ShowOutline(hovering);
    }

    // Напрямок до центру задає базовий погляд, миша додає власний поворот.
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

    // На Q використовуємо поточне положення виходу й відновлюємо керування.
    private void StandUp()
    {
        if (activeCarousel != this) return;
        PlayRandom(effectsSource, exitSounds, exitVolume);
        if (wholeOutline != null) wholeOutline.ShowOutline(false);
        if (ridingPrompt != null)
        {
            ridingPrompt.text = "";
            ridingPrompt.gameObject.SetActive(false);
        }
        ridingPrompt = null;
        activeCarousel = null;
        if (player != null && exitPoint != null)
            player.SetPositionAndRotation(exitPoint.position, savedPlayerRotation);
        if (playerCamera != null)
        {
            playerCamera.localPosition = savedCameraPosition;
            playerCamera.localRotation = savedCameraRotation;
        }
        if (controller != null) controller.enabled = controllerEnabled;
        RestoreFootsteps();
        if (movement != null) movement.enabled = movementEnabled;
        if (look != null) look.enabled = lookEnabled;
        if (cameraEffects != null) cameraEffects.enabled = effectsEnabled;
        if (rider != null) rider.enabled = interactorEnabled;
        rider = null;
    }

    // Запам’ятовуємо та приглушуємо кроки до виходу.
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

    // Розділяємо просторові звуки каруселі й фоновий вітер.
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

    // Вичерпуємо перемішаний набір кліпів перед наступним циклом.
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

    // Скрип лунає при проходженні заданого кута навіть між двома кадрами.
    private void UpdateRotationAudio(float delta, float angularSpeed)
    {
        if (delta == 0f) return;
        float distance = Mathf.Repeat(delta > 0f
            ? squeakAngle - rotationPhase : rotationPhase - squeakAngle, 360f);
        if (distance == 0f) distance = 360f;
        if (Mathf.Abs(delta) >= distance)
        {
            float normalizedSpeed = Mathf.Clamp01(angularSpeed / Mathf.Max(maxSpeed, 1f));
            PlayRandom(effectsSource, rotationSounds, rotationVolume * Mathf.Lerp(0.25f, 1f, normalizedSpeed));
        }
        rotationPhase = Mathf.Repeat(rotationPhase + delta, 360f);
    }

    // Для пасажира плавно збільшуємо гучність вітру зі швидкістю.
    private void UpdateWindAudio(bool occupied, float dt)
    {
        if (windSource == null) return;
        float normalizedSpeed = Mathf.Clamp01(speed / Mathf.Max(maxSpeed, 1f));
        float intensity = occupied ? Mathf.InverseLerp(windStartSpeed, 1f, normalizedSpeed) : 0f;
        if (intensity > 0f && !windActive)
        {
            windActive = true;
            windSource.clip = RandomClip(windSounds);
            if (windSource.clip != null) windSource.Play();
        }
        windSource.volume = Mathf.MoveTowards(windSource.volume, windVolume * intensity, 4f * dt);
        if (intensity <= 0f && windSource.volume <= 0f)
        {
            windSource.Stop();
            windActive = false;
        }
    }

    // Гарантуємо вихід із режиму катання при вимкненні компонента.
    private void OnDisable()
    {
        if (activeCarousel == this) StandUp();
        RestoreFootsteps();
        if (effectsSource != null) effectsSource.Stop();
        if (windSource != null) { windSource.Stop(); windSource.volume = 0f; }
        windActive = false;
    }
}
