
using UnityEngine;

public class GeneratorMoveLamp : MonoBehaviour
{
    [Header("Visual")]
    [SerializeField] private Renderer lampRenderer;

    [Header("Materials")]
    [SerializeField] private Material onMaterial;
    [SerializeField] private Material offMaterial;

    private void Awake()
    {
        SetLit(false);
    }

    public void SetLit(bool isLit)
    {
        if (lampRenderer == null)
            return;

        Material targetMaterial = isLit
            ? onMaterial
            : offMaterial;

        if (targetMaterial != null)
        {
            lampRenderer.sharedMaterial = targetMaterial;
        }
    }
    #if UNITY_EDITOR
        [ContextMenu("DEBUG / Turn Lamp ON")]
        private void DebugTurnOn()
        {
            SetLit(true);
        }

        [ContextMenu("DEBUG / Turn Lamp OFF")]
        private void DebugTurnOff()
        {
            SetLit(false);
        }
    #endif
}
