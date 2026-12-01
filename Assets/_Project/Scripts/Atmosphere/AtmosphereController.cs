using UnityEngine;

public class AtmosphereController : MonoBehaviour
{
    public static AtmosphereController Instance { get; private set; }

    [SerializeField] private AtmospherePreset hubPreset;

    private AtmospherePreset current;

    private void Awake()
    {
        Instance = this;
        Set(hubPreset);
    }

    public void Set(AtmospherePreset preset)
    {
        if (preset == null) return;
        current = preset;
        current.Apply();
    }

    public void ReapplyCurrent()
    {
        if (current != null) current.Apply();
    }
    public void SetHub() => Set(hubPreset);

    [ContextMenu("Debug: стан туману")]
    private void DebugFog()
    {
        Vector4 c = Shader.GetGlobalVector("_HF_Color");
        Vector4 p = Shader.GetGlobalVector("_HF_Params");
        Debug.Log($"Пресет: {(current != null ? current.name : "немає")}, HF_Color = {c}, bottomY = {p.x}, topY = {p.y}, fog = {RenderSettings.fog}, density = {RenderSettings.fogDensity}", this);
    }
}