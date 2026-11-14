//Відповідає за увімкнення/вимкнення ліхтарика на F
//чіпляється на CameraHolder у Player
using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class Flashlight : MonoBehaviour
{
    [SerializeField] private Light flashlightLight;
    [SerializeField] private HeldItemController heldItems;
    [SerializeField] private ItemData flashlightItem;

    [Header("Перегрів")]
    [SerializeField] private bool overheatEnabled = true;
    [Tooltip("Скільки секунд можна світити безперервно до вимкнення")]
    [SerializeField] private float maxOnTime = 25f;
    [Tooltip("За скільки секунд до вимкнення світло починає блимати")]
    [SerializeField] private float warningTime = 5f;
    [Tooltip("За скільки секунд повністю перегрітий ліхтарик остигає до нуля")]
    [SerializeField] private float cooldownTime = 10f;
    [Tooltip("Ввімкнути знову можна, коли нагрів упав нижче цього значення")]
    [SerializeField, Range(0f, 0.9f)] private float reenableHeat = 0.3f;
    [Tooltip("Яскравість у темні моменти блимання (частка від нормальної)")]
    [SerializeField, Range(0f, 0.5f)] private float flickerDimLevel = 0.08f;

    [Header("Звук (необов'язково)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip clickClip;
    [SerializeField] private AudioClip overheatClip;
    [SerializeField] private AudioClip readyClip;

    public float Heat01 => heat;
    public bool IsOverheated { get; private set; }
    public bool IsOn => isOn;

    public event Action<bool> OverheatChanged;

    private PlayerControls controls;
    private bool isOn;
    private float heat;
    private float baseIntensity = 1f;

    private bool Equipped =>
        heldItems != null && flashlightItem != null && heldItems.HeldItem == flashlightItem;

    private void Awake()
    {
        controls = new PlayerControls();

        if (flashlightLight != null)
        {
            baseIntensity = flashlightLight.intensity;
            flashlightLight.enabled = false;
        }
    }

    private void OnEnable()
    {
        if (flashlightItem == null)
            Debug.LogWarning("Flashlight: поле Flashlight Item не заповнене", this);

        controls.Player.Enable();
        controls.Player.ToggleFlashlight.performed += OnTogglePressed;
        if (heldItems != null) heldItems.HeldChanged += OnHeldChanged;
    }

    private void OnDisable()
    {
        controls.Player.ToggleFlashlight.performed -= OnTogglePressed;
        controls.Player.Disable();
        if (heldItems != null) heldItems.HeldChanged -= OnHeldChanged;
    }

    private void Update()
    {
        UpdateHeat();
        UpdateLight();
    }

    private void UpdateHeat()
    {
        if (!overheatEnabled)
        {
            heat = 0f;
            return;
        }

        if (isOn && Equipped)
            heat += Time.deltaTime / Mathf.Max(maxOnTime, 0.1f);
        else
            heat -= Time.deltaTime / Mathf.Max(cooldownTime, 0.1f);

        heat = Mathf.Clamp01(heat);

        if (isOn && heat >= 1f) Overheat();

        if (IsOverheated && heat <= reenableHeat)
        {
            IsOverheated = false;
            Play(readyClip);
            OverheatChanged?.Invoke(false);
        }
    }

    private void UpdateLight()
    {
        if (flashlightLight == null) return;

        bool lit = isOn && Equipped;
        flashlightLight.enabled = lit;
        if (!lit) return;

        float intensity = 1f;

        if (overheatEnabled)
        {
            float warnHeat = 1f - Mathf.Clamp(warningTime, 0.1f, maxOnTime) / Mathf.Max(maxOnTime, 0.1f);

            if (heat >= warnHeat)
            {
                float severity = Mathf.InverseLerp(warnHeat, 1f, heat);
                float freq = Mathf.Lerp(6f, 24f, severity);
                float threshold = Mathf.Lerp(0.15f, 0.6f, severity);

                float noise = Mathf.PerlinNoise(Time.time * freq, 0.37f);
                intensity = noise > threshold ? 1f : flickerDimLevel;
            }
        }

        flashlightLight.intensity = baseIntensity * intensity;
    }

    private void Overheat()
    {
        isOn = false;
        IsOverheated = true;
        Play(overheatClip);
        OverheatChanged?.Invoke(true);
    }

    private void OnTogglePressed(InputAction.CallbackContext ctx)
    {
        if (!Equipped) return;

        if (IsOverheated)
        {
            Debug.Log("[Flashlight] Ліхтарик перегрітий, зачекай.");
            return;
        }

        isOn = !isOn;
        Play(clickClip);
    }

    private void OnHeldChanged(ItemData item)
    {
        // При виборі ліхтарика він завжди вимкнений: вмикається лише на F
        isOn = false;
    }

    private void Play(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }

    [ContextMenu("Діагностика ліхтарика")]
    private void Diagnose()
    {
        Debug.Log(
            $"[Flashlight] Held Items: {(heldItems != null ? "є" : "НЕ ЗАПОВНЕНО")}\n" +
            $"Flashlight Item: {(flashlightItem != null ? flashlightItem.name : "НЕ ЗАПОВНЕНО")}\n" +
            $"Flashlight Light: {(flashlightLight != null ? "є" : "НЕ ЗАПОВНЕНО")}\n" +
            $"У руці: {(heldItems != null && heldItems.HeldItem != null ? heldItems.HeldItem.name : "нічого")}\n" +
            $"Equipped: {Equipped}, isOn: {isOn}, heat: {heat:F2}, перегрітий: {IsOverheated}", this);
    }
}