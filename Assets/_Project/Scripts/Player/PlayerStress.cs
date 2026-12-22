using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Керує рівнем стресу/страху гравця.
/// При підвищенні стресу:
/// 1. Все починає тремтіти (нервовий тремор камери через шум Перліна + збите дихання).
/// 2. Темніє в очах (глибоке віньєтування, пульсація серцебиття, хроматична аберація).
/// </summary>
[AddComponentMenu("Echo-OS/Player Stress System")]
public class PlayerStress : MonoBehaviour
{
    public static PlayerStress Instance { get; private set; }

    [Header("Рівень стресу (0 = спокій, 1 = паніка)")]
    [Range(0f, 1f)]
    public float currentStress = 0f;

    [Tooltip("Швидкість природного заспокоєння в секунду (0 = не спадає сам)")]
    public float recoveryRate = 0.015f;

    [Tooltip("Чи ввімкнене автоматичне заспокоєння")]
    public bool autoRecover = true;

    [Header("Камера та тремтіння (Tremor / Shake)")]
    [Tooltip("Трансформ камери гравця (якщо пусто, знайде Camera.main)")]
    public Transform cameraTransform;

    [Tooltip("Частота/швидкість нервового тремору")]
    public float tremorFrequency = 18f;

    [Tooltip("Максимальний кут тремтіння при 100% стресі (в градусах, акуратне мікро-тремтіння)")]
    public float maxTremorAngle = 0.55f;

    [Tooltip("Максимальне зміщення позиції камери при 100% стресі")]
    public float maxTremorOffset = 0.003f;

    [Tooltip("Амплітуда важкого панічного дихання (повільні хвилі)")]
    public float panicBreathingAmount = 0.25f;

    [Header("Пост-процесинг фільтр (Темніє в очах / Віньєтка)")]
    [Tooltip("Volume для ефекту стресу (якщо призначений, керується його Weight)")]
    public Volume stressVolume;

    [Tooltip("Швидкість пульсації темряви в очах (серцебиття)")]
    public float heartbeatSpeed = 5.5f;

    [Tooltip("Сила пульсації віньєтки при сильному стресі")]
    public float pulseIntensity = 0.15f;

    [Header("Пряме керування URP ефектами (якщо немає окремого Volume)")]
    public bool enableDirectURPControl = true;
    public Volume globalVolume;

    [Range(0f, 1f)] public float minVignette = 0.0f;
    [Range(0f, 1f)] public float maxVignette = 0.88f;
    [Range(0f, 1f)] public float maxChromaticAberration = 0.75f;
    [Range(0f, 1f)] public float maxFilmGrain = 0.7f;

    private Vignette vignette;
    private ChromaticAberration chromaticAberration;
    private FilmGrain filmGrain;
    private ColorAdjustments colorAdjustments;

    [Header("Аудіо серцебиття (Опціонально)")]
    public AudioSource heartbeatAudio;
    public float minHeartPitch = 0.8f;
    public float maxHeartPitch = 1.4f;

    private float breathTimer;
    private Vector3 initialCamLocalPos;
    private Quaternion initialCamLocalRot;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else if (Instance != this) Destroy(this);
    }

    private void Start()
    {
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (cameraTransform != null)
        {
            initialCamLocalPos = cameraTransform.localPosition;
            initialCamLocalRot = cameraTransform.localRotation;
        }

        SetupVolumeOverrides();
    }

    private void SetupVolumeOverrides()
    {
        // Якщо призначено окремий Stress Volume, він керується через Weight
        if (stressVolume != null) return;

        // Інакше знаходимо або створюємо прямий доступ до ефектів
        if (globalVolume == null)
        {
            globalVolume = FindAnyObjectByType<Volume>();
        }

        if (globalVolume != null && globalVolume.profile != null)
        {
            globalVolume.profile.TryGet(out vignette);
            globalVolume.profile.TryGet(out chromaticAberration);
            globalVolume.profile.TryGet(out filmGrain);
            globalVolume.profile.TryGet(out colorAdjustments);
        }
    }

    private void Update()
    {
        // 1. Природне повільне заспокоєння
        if (autoRecover && currentStress > 0f)
        {
            currentStress = Mathf.Max(0f, currentStress - recoveryRate * Time.deltaTime);
        }

        breathTimer += Time.deltaTime;

        // 2. Оновлення візуального фільтра (віньєтка, темніє в очах)
        UpdateVisualFilter();

        // 3. Оновлення аудіо пульсу (якщо є)
        UpdateHeartbeatAudio();
    }

    private void LateUpdate()
    {
        // 4. Тремтіння камери накладається в LateUpdate поверх звичайного огляду та погойдування
        ApplyCameraTremor();
    }

    private void UpdateVisualFilter()
    {
        // Пульс серцебиття: хвиляста крива (прискорюється зі зростанням стресу)
        float pulse = Mathf.Sin(Time.time * (heartbeatSpeed + currentStress * 4.5f));
        float normalizedPulse = (pulse + 1f) * 0.5f; // 0..1

        // Нелінійна експоненційна крива стресу:
        // при слабкому стресі (0..0.4) екран залишається повністю чистим і світлим,
        // а при сильному стресі (>0.6..1.0) віньєтка та темрява різко стискаються навколо погляду
        float stressCurve = Mathf.Pow(currentStress, 1.4f);
        float dynamicPulse = (normalizedPulse - 0.5f) * pulseIntensity * currentStress;

        // Варіант А: Через окремий Stress Volume (Weight)
        if (stressVolume != null)
        {
            stressVolume.weight = Mathf.Clamp01(stressCurve + dynamicPulse);
            return;
        }

        // Варіант Б: Пряме регулювання компонентів URP
        if (!enableDirectURPControl) return;

        float targetVignette = Mathf.Lerp(minVignette, maxVignette, stressCurve) + dynamicPulse;

        if (vignette != null)
        {
            vignette.intensity.value = Mathf.Clamp01(targetVignette);
        }

        if (chromaticAberration != null)
        {
            chromaticAberration.intensity.value = Mathf.Lerp(0f, maxChromaticAberration, stressCurve);
        }

        if (filmGrain != null)
        {
            filmGrain.intensity.value = Mathf.Lerp(0f, maxFilmGrain, stressCurve);
        }

        if (colorAdjustments != null)
        {
            // Поступове знебарвлення та затемнення світу при паніці
            colorAdjustments.saturation.value = Mathf.Lerp(0f, -40f, stressCurve);
            colorAdjustments.postExposure.value = Mathf.Lerp(0f, -0.45f, stressCurve);
        }
    }

    private void ApplyCameraTremor()
    {
        if (cameraTransform == null || currentStress <= 0.001f) return;

        // До 0.6 тремтіння мінімальне (щоб не заважало розв'язувати головоломки),
        // а вище 0.6 плавно наростає до повного тремтіння.
        float stressFactor;
        if (currentStress <= 0.6f)
        {
            float t = currentStress / 0.6f;
            stressFactor = Mathf.Pow(t, 2f) * 0.12f;
        }
        else
        {
            float t = (currentStress - 0.6f) / 0.4f;
            stressFactor = Mathf.Lerp(0.12f, 1f, Mathf.Pow(t, 1.5f));
        }

        // 1. Дрібний нервовий мікротремор голови (Perlin Noise)
        float seed = Time.time * tremorFrequency;
        float jitterX = (Mathf.PerlinNoise(seed, 0.1f) - 0.5f) * 2f * maxTremorAngle * stressFactor;
        float jitterY = (Mathf.PerlinNoise(0.2f, seed) - 0.5f) * 2f * maxTremorAngle * stressFactor;
        float jitterZ = (Mathf.PerlinNoise(seed * 0.8f, seed * 0.8f) - 0.5f) * 2f * (maxTremorAngle * 0.5f) * stressFactor;

        // 2. Важке нерівне дихання паніки (м'які збиті коливання)
        float breathWave = Mathf.Sin(breathTimer * (2f + currentStress * 2.5f)) * panicBreathingAmount * stressFactor;

        Quaternion tremorRotation = Quaternion.Euler(jitterX + breathWave, jitterY, jitterZ);
        cameraTransform.localRotation *= tremorRotation;

        // Мікроскопічне зміщення позиції очей (без артефактів та нудоти)
        if (maxTremorOffset > 0.0001f)
        {
            float offsetX = (Mathf.PerlinNoise(seed + 10f, 0f) - 0.5f) * 2f * maxTremorOffset * stressFactor;
            float offsetY = (Mathf.PerlinNoise(0f, seed + 10f) - 0.5f) * 2f * maxTremorOffset * stressFactor;
            cameraTransform.localPosition += new Vector3(offsetX, offsetY, 0f);
        }
    }

    private void UpdateHeartbeatAudio()
    {
        if (heartbeatAudio == null) return;

        if (currentStress > 0.15f)
        {
            if (!heartbeatAudio.isPlaying) heartbeatAudio.Play();
            heartbeatAudio.volume = Mathf.Lerp(0.1f, 1f, (currentStress - 0.15f) / 0.85f);
            heartbeatAudio.pitch = Mathf.Lerp(minHeartPitch, maxHeartPitch, currentStress);
        }
        else
        {
            if (heartbeatAudio.isPlaying) heartbeatAudio.Stop();
        }
    }

    // ==========================================
    // ПУБЛІЧНИЙ API ДЛЯ ГЕЙМПЛЕЮ / ТРИГЕРІВ
    // ==========================================

    /// <summary>
    /// Додати стрес (наприклад: побачив аномалію, вимкнулось світло, рик монстра)
    /// </summary>
    public void AddStress(float amount)
    {
        currentStress = Mathf.Clamp01(currentStress + amount);
    }

    /// <summary>
    /// Зменшити стрес (наприклад: увімкнув ліхтарик, зайшов у безпечну кімнату)
    /// </summary>
    public void ReduceStress(float amount)
    {
        currentStress = Mathf.Clamp01(currentStress - amount);
    }

    /// <summary>
    /// Встановити конкретний рівень стресу
    /// </summary>
    public void SetStress(float target)
    {
        currentStress = Mathf.Clamp01(target);
    }
}
