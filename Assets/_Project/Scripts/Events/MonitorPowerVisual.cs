using UnityEngine;

// Ставиться на кожен 3D-монітор у Hub. Під час блекауту гасить екран і вимикає все, що світиться саме по собі.
// За замовчуванням екран гаситься через MaterialPropertyBlock (чорний колір і нульова емісія),
// тож це не конфліктує з ItemOutline, який додає й прибирає матеріали контуру.
public class MonitorPowerVisual : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Tooltip("Рендерер, на якому лежить матеріал екрана")]
    [SerializeField] private Renderer screenRenderer;
    [Tooltip("Номер матеріалу екрана в списку Materials рендерера (зазвичай 0)")]
    [SerializeField] private int materialIndex = 0;
    [Tooltip("Колір екрана без живлення")]
    [SerializeField] private Color offColor = new Color(0.01f, 0.01f, 0.012f, 1f);

    [Header("Запасний спосіб (лише якщо екран не гаснe через колір)")]
    [Tooltip("Якщо шейдер екрана не має _BaseColor/_EmissionColor, призначте темний матеріал, і він підміниться")]
    [SerializeField] private Material offMaterial;

    [Tooltip("Об'єкти, які мають зникнути без живлення: лампи підсвітки, світні квади, Canvas")]
    [SerializeField] private GameObject[] hideWhenOut;

    private MaterialPropertyBlock block;
    private Material onMaterial;
    private bool cachedMaterial;

    private void Awake() => CacheOnMaterial();

    private void OnEnable()
    {
        MonitorPowerGate.Changed += Apply;
        Apply(MonitorPowerGate.PowerOut);
    }

    private void OnDisable() => MonitorPowerGate.Changed -= Apply;

    private void CacheOnMaterial()
    {
        if (cachedMaterial || screenRenderer == null || offMaterial == null) return;

        Material[] mats = screenRenderer.sharedMaterials;
        if (materialIndex < 0 || materialIndex >= mats.Length)
        {
            Debug.LogError($"[MonitorPowerVisual] Material Index {materialIndex} поза межами списку матеріалів.", this);
            return;
        }

        onMaterial = mats[materialIndex];
        cachedMaterial = true;
    }

    private void Apply(bool powerOut)
    {
        if (screenRenderer != null)
        {
            if (offMaterial != null) SwapMaterial(powerOut);
            else TintScreen(powerOut);
        }

        if (hideWhenOut == null) return;
        foreach (GameObject go in hideWhenOut)
            if (go != null) go.SetActive(!powerOut);
    }

    private void TintScreen(bool powerOut)
    {
        if (!powerOut)
        {
            screenRenderer.SetPropertyBlock(null, materialIndex);
            return;
        }

        block ??= new MaterialPropertyBlock();
        screenRenderer.GetPropertyBlock(block, materialIndex);
        block.SetColor(BaseColorId, offColor);
        block.SetColor(EmissionColorId, Color.black);
        screenRenderer.SetPropertyBlock(block, materialIndex);
    }

    private void SwapMaterial(bool powerOut)
    {
        CacheOnMaterial();
        if (!cachedMaterial) return;

        Material[] mats = screenRenderer.sharedMaterials;
        mats[materialIndex] = powerOut ? offMaterial : onMaterial;
        screenRenderer.sharedMaterials = mats;
    }
}