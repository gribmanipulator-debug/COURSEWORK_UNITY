//чіпляється на порожній об'єкт Lights_Cabinet_Controller
using System.Collections;
using UnityEngine;

// Група ламп однієї кімнати: вмикається, вимикається і блимає разом
public class LightGroup : MonoBehaviour
{
    [Header("Що керується")]
    [SerializeField] private Light[] lights;
    [SerializeField] private Renderer[] emissiveRenderers; // меші ламп з увімкненим Emission у матеріалі

    [Header("Звук (необов'язково)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip flickerClip;
    [SerializeField] private AudioClip powerOffClip;
    [SerializeField] private AudioClip powerOnClip;

    private float[] baseIntensities;
    private Color[] baseEmissionColors;
    private MaterialPropertyBlock block;
    private Coroutine flickerRoutine;

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private void Awake()
    {
        block = new MaterialPropertyBlock();

        baseIntensities = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++)
            baseIntensities[i] = lights[i].intensity;

        baseEmissionColors = new Color[emissiveRenderers.Length];
        for (int i = 0; i < emissiveRenderers.Length; i++)
            baseEmissionColors[i] = emissiveRenderers[i].sharedMaterial.GetColor(EmissionColorId);
    }

    // power: 1 = світить повністю, 0 = вимкнено
    public void SetPower(float power)
    {
        power = Mathf.Clamp01(power);

        for (int i = 0; i < lights.Length; i++)
        {
            lights[i].intensity = baseIntensities[i] * power;
            lights[i].enabled = power > 0.01f; // повністю вимкнена лампа не навантажує рендер
        }

        // MaterialPropertyBlock міняє емісію, не створюючи копій матеріалів
        for (int i = 0; i < emissiveRenderers.Length; i++)
        {
            emissiveRenderers[i].GetPropertyBlock(block);
            block.SetColor(EmissionColorId, baseEmissionColors[i] * power);
            emissiveRenderers[i].SetPropertyBlock(block);
        }
    }

    // rampDuration: за який час блимання доходить до максимуму (беремо warningDuration події)
    public void StartFlicker(float rampDuration)
    {
        StopFlicker();
        flickerRoutine = StartCoroutine(FlickerRoutine(Mathf.Max(0.1f, rampDuration)));
    }

    private IEnumerator FlickerRoutine(float rampDuration)
    {
        Play(flickerClip);
        float startTime = Time.time;

        while (true)
        {
            float progress = Mathf.Clamp01((Time.time - startTime) / rampDuration);

            // Що ближче до відключення, то частіші й глибші «провали» світла
            float dipChance = Mathf.Lerp(0.15f, 0.7f, progress);
            bool dip = Random.value < dipChance;

            SetPower(dip ? Random.Range(0f, 0.35f) : Random.Range(0.75f, 1f));

            // Нерівні паузи: саме нерівність ритму виглядає як несправна проводка
            yield return new WaitForSeconds(Random.Range(0.04f, 0.3f));
        }
    }

    public void StopFlicker()
    {
        if (flickerRoutine != null)
        {
            StopCoroutine(flickerRoutine);
            flickerRoutine = null;
        }
    }

    public void TurnOff()
    {
        StopFlicker();
        SetPower(0f);
        Play(powerOffClip);
    }

    public void TurnOn()
    {
        StopFlicker();
        SetPower(1f);
        Play(powerOnClip);
    }

    private void Play(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }
}