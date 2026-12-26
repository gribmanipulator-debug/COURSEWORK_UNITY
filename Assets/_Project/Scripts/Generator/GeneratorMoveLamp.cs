// Одна лампа.

using UnityEngine;

public class GeneratorMoveLamp : MonoBehaviour
{
    [Header("Visual")]
    [SerializeField] private Renderer lampRenderer;

    [Header("Materials")]
    [SerializeField] private Material onMaterial;
    [SerializeField] private Material offMaterial;

    // На початку лампа вимкнена.
    private void Awake()
    {
        SetLit(false);
    }

    // За значенням isLit вибираємо один із двох готових матеріалів.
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
    // Команди нижче дають змогу перевірити лампу в редакторі.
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
