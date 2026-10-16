using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(Camera))]
public class PortalCameraAtmosphere : MonoBehaviour
{
    [Tooltip("Пресет того світу, який ЦЯ камера показує")]
    [SerializeField] private AtmospherePreset preset;

    private Camera cam;

    private void Awake() => cam = GetComponent<Camera>();

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += OnBegin;
        RenderPipelineManager.endCameraRendering += OnEnd;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBegin;
        RenderPipelineManager.endCameraRendering -= OnEnd;
    }

    private void OnBegin(ScriptableRenderContext ctx, Camera c)
    {
        if (c == cam && preset != null) preset.Apply();
    }

    private void OnEnd(ScriptableRenderContext ctx, Camera c)
    {
        if (c == cam) AtmosphereController.Instance?.ReapplyCurrent();
    }
}