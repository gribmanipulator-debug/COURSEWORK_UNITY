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
}