using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(Camera))]
public class PortalCameraAtmosphere : MonoBehaviour
{
    [Tooltip("Пресет того світу, який ЦЯ камера показує (тобто сцени, в якій вона лежить)")]
    [SerializeField] private AtmospherePreset preset;

    private Camera cam;

    private void Awake()
    {
        cam = GetComponent<Camera>();

        if (preset != null && preset.skybox != null)
        {
            Skybox sky = GetComponent<Skybox>();
            if (sky == null) sky = gameObject.AddComponent<Skybox>();
            sky.material = preset.skybox;
        }
    }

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

    // Туман, ambient і затемнення до низу беруться з глобальних значень
    private void OnBegin(ScriptableRenderContext ctx, Camera c)
    {
        if (c == cam && preset != null) preset.Apply();
    }

    private void OnEnd(ScriptableRenderContext ctx, Camera c)
    {
        if (c == cam) AtmosphereController.Instance?.ReapplyCurrent();
    }
}