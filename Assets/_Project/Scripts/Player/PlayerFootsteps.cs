using UnityEngine;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerMovement))]
public class PlayerFootsteps : MonoBehaviour
{
    [Header("Аудіо джерело (Audio Source)")]
    [Tooltip("AudioSource для кроків. Якщо пусте, знайдеться або створиться автоматично")]
    [SerializeField] private AudioSource audioSource;

    [Header("Звуки кроків (Footstep Clips)")]
    [Tooltip("Звуки кроків по бетону / звичайній підлозі")]
    [SerializeField] private AudioClip[] concreteSteps;

    [Tooltip("Звуки кроків по металу (решітки, платформа, сходи)")]
    [SerializeField] private AudioClip[] metalSteps;

    [Header("Звук приземлення (Landing)")]
    [Tooltip("Звук удару ніг об підлогу після падіння/стрибка")]
    [SerializeField] private AudioClip[] landSteps;

    [Header("Налаштування інтервалу (Step Intervals)")]
    [Tooltip("Інтервал між кроками при звичайній ходьбі (секунди)")]
    [SerializeField] private float walkInterval = 0.5f;

    [Tooltip("Інтервал між кроками при бігу (секунди)")]
    [SerializeField] private float sprintInterval = 0.33f;

    [Header("Гучність та висота тону (Volume & Pitch)")]
    [Range(0.1f, 1f)]
    [SerializeField] private float walkVolume = 0.75f;

    [Range(0.1f, 1f)]
    [SerializeField] private float sprintVolume = 1.0f;

    [SerializeField] private float minPitch = 0.93f;
    [SerializeField] private float maxPitch = 1.07f;

    private CharacterController controller;
    private PlayerMovement playerMovement;

    private float stepCycleProgress = 0f;
    private float airTime = 0f;
    private int lastClipIndex = -1;
    private bool isMoving = false;
    private float lastStepTime = -10f;
    private float stopTimer = 0f;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        playerMovement = GetComponent<PlayerMovement>();

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }
        }

        // Оптимальні налаштування для кроків гравця від першої особи
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0.1f; // майже 2D звук прямо під вухами гравця
    }

    private void Update()
    {
        bool isGrounded = controller.isGrounded;

        if (!isGrounded)
        {
            airTime += Time.deltaTime;
        }
        else
        {
            // Звук приземлення граємо ТІЛЬКИ якщо гравець реально летів/падав з висоти (> 0.25 сек),
            // а не просто зробив мікро-крок сходинкою вниз (де airTime < 0.15 сек)
            if (airTime >= 0.25f)
            {
                PlayLandingSound();
                lastStepTime = Time.time;
                stepCycleProgress = 0f;
            }
            airTime = 0f;
        }

        // Вважаємо гравця "на землі" навіть під час коротких відривів на сходах (до 0.18 сек)
        bool effectivelyGrounded = isGrounded || airTime < 0.18f;

        if (!effectivelyGrounded)
        {
            // Гравець дійсно летить/падає
            isMoving = false;
            return;
        }

        // Горизонтальна швидкість руху (ігноруємо вертикальну гравітацію)
        Vector3 horizontalVelocity = new Vector3(controller.velocity.x, 0f, controller.velocity.z);
        float speed = horizontalVelocity.magnitude;

        // Перевіряємо, чи гравець дійсно зупинився
        if (speed < 0.2f)
        {
            stopTimer += Time.deltaTime;
            if (stopTimer > 0.1f)
            {
                isMoving = false;
                stepCycleProgress = 0f;
            }
            return;
        }

        stopTimer = 0f;
        bool isSprinting = playerMovement != null && playerMovement.IsSprinting;
        float currentInterval = isSprinting ? sprintInterval : walkInterval;

        // Перший крок звучить миттєво при старті руху після повної зупинки
        if (!isMoving)
        {
            isMoving = true;
            if (Time.time - lastStepTime >= 0.25f)
            {
                PlayFootstep(isSprinting);
                lastStepTime = Time.time;
            }
            stepCycleProgress = 0f;
        }
        else
        {
            // Рівномірний темп ходьби, в тому числі на сходах
            stepCycleProgress += Time.deltaTime;

            if (stepCycleProgress >= currentInterval)
            {
                // Запобігаємо кулеметному спрацьовуванню частіше за безпечний інтервал
                if (Time.time - lastStepTime >= currentInterval * 0.75f)
                {
                    PlayFootstep(isSprinting);
                    lastStepTime = Time.time;
                }
                stepCycleProgress = 0f;
            }
        }
    }

    private void PlayFootstep(bool isSprinting)
    {
        AudioClip[] clipsToUse = DetectSurfaceClips();
        if (clipsToUse == null || clipsToUse.Length == 0) return;

        AudioClip clip = GetRandomClipWithoutDirectRepeat(clipsToUse);
        if (clip == null) return;

        // Рандомізація тону для усунення монотонності
        audioSource.pitch = Random.Range(minPitch, maxPitch);
        float volume = isSprinting ? sprintVolume : walkVolume;

        audioSource.PlayOneShot(clip, volume);
    }

    private void PlayLandingSound()
    {
        AudioClip[] clips = (landSteps != null && landSteps.Length > 0) ? landSteps : DetectSurfaceClips();
        if (clips == null || clips.Length == 0) return;

        AudioClip clip = GetRandomClipWithoutDirectRepeat(clips);
        if (clip == null) return;

        audioSource.pitch = Random.Range(minPitch * 0.95f, maxPitch * 0.95f);
        audioSource.PlayOneShot(clip, sprintVolume * 1.15f);
    }

    private AudioClip[] DetectSurfaceClips()
    {
        // Промінь вниз для визначення типу поверхні
        if (Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 1.5f))
        {
            string hitName = hit.collider.gameObject.name.ToLower();
            string tag = hit.collider.tag.ToLower();

            // Перевіряємо чи це метал/решітка
            if (hitName.Contains("metal") || hitName.Contains("grate") || hitName.Contains("platform") 
                || hitName.Contains("ladder") || hitName.Contains("fence") || tag.Contains("metal"))
            {
                if (metalSteps != null && metalSteps.Length > 0)
                {
                    return metalSteps;
                }
            }
        }

        // За замовчуванням — бетон
        if (concreteSteps != null && concreteSteps.Length > 0)
        {
            return concreteSteps;
        }

        // Якщо бетон порожній, пробуємо метал
        return metalSteps;
    }

    private AudioClip GetRandomClipWithoutDirectRepeat(AudioClip[] clips)
    {
        if (clips.Length == 1) return clips[0];

        int newIndex = Random.Range(0, clips.Length);
        if (newIndex == lastClipIndex)
        {
            newIndex = (newIndex + 1) % clips.Length;
        }

        lastClipIndex = newIndex;
        return clips[newIndex];
    }
}
