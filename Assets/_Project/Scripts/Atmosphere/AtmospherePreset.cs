using UnityEngine;
using UnityEngine.Rendering;

[CreateAssetMenu(fileName = "NewAtmosphere", menuName = "Environment/Atmosphere Preset")]
public class AtmospherePreset : ScriptableObject
{
    [Header("Небо, туман, ambient")]
    public Material skybox;
    public Color fogColor = Color.black;
    [Min(0f)] public float fogDensity = 0.004f;
    public Color ambientColor = new Color(0.02f, 0.02f, 0.025f);

    [Header("Затемнення до низу (див. розділ 2)")]
    [Tooltip("RGB = колір, A = сила (0 = вимкнено)")]
    public Color heightFogColor = new Color(0f, 0f, 0f, 0f);
    [Tooltip("Нижче цього Y все повністю в кольорі затемнення")]
    public float heightFogBottomY = -40f;
    [Tooltip("Вище цього Y затемнення немає")]
    public float heightFogTopY = -2f;

    public void Apply()
    {
        RenderSettings.skybox = skybox;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogDensity = fogDensity;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = ambientColor;

        Shader.SetGlobalVector("_HF_Color", heightFogColor);
        Shader.SetGlobalVector("_HF_Params", new Vector4(heightFogBottomY, heightFogTopY, 0f, 0f));
    }
}