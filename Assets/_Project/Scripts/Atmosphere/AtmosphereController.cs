using UnityEngine;

// На Managers. Тримає поточну атмосферу гравця (небо, туман, ambient).
// Для Hub є дві версії: звичайна й темна для блекауту. Темна вмикається, поки гравець у Hub,
// а якщо блекаут триває, коли гравець повертається з виміру, Hub одразу зустрічає його темним.
public class AtmosphereController : MonoBehaviour
{
    public static AtmosphereController Instance { get; private set; }

    [SerializeField] private AtmospherePreset hubPreset;
    [Tooltip("Копія пресету Hub з майже нульовим Ambient Color. Показується під час блекауту. Порожньо = блекаут не міняє атмосферу")]
    [SerializeField] private AtmospherePreset hubBlackoutPreset;

    private AtmospherePreset current;
    private bool hubBlackout;

    private AtmospherePreset HubNow =>
        hubBlackout && hubBlackoutPreset != null ? hubBlackoutPreset : hubPreset;

    private void Awake()
    {
        Instance = this;
        Set(HubNow);
    }

    public void Set(AtmospherePreset preset)
    {
        if (preset == null) return;
        current = preset;
        current.Apply();
    }

    public void SetHub() => Set(HubNow);

    // Викликає BlackoutController. Якщо гравець зараз у Hub, атмосфера перемикається одразу
    public void SetHubBlackout(bool on)
    {
        hubBlackout = on;

        if (current == hubPreset || current == hubBlackoutPreset)
            Set(HubNow);
    }

    public void ReapplyCurrent()
    {
        if (current != null) current.Apply();
    }

    [ContextMenu("Debug: стан атмосфери")]
    private void DebugState()
    {
        Vector4 c = Shader.GetGlobalVector("_HF_Color");
        Vector4 p = Shader.GetGlobalVector("_HF_Params");
        Debug.Log($"Пресет: {(current != null ? current.name : "немає")}, блекаут Hub = {hubBlackout}, " +
                  $"ambient = {RenderSettings.ambientLight}, HF_Color = {c}, bottomY = {p.x}, topY = {p.y}, " +
                  $"fog = {RenderSettings.fog}, density = {RenderSettings.fogDensity}", this);
    }
}