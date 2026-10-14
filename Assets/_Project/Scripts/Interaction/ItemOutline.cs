using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Додає та вмикає/вимикає матеріал контуру для предметів (інвентар, збір, перенесення, стілець, монітори).
/// Підтримує групове підсвічування (Linked Outlines), щоб пов'язані об'єкти (стілець + монітори)
/// підсвічувалися разом.
/// </summary>
public class ItemOutline : MonoBehaviour
{
    public enum OutlineMode
    {
        OnlyWhenHovered, // Вмикається лише коли гравець дивиться на предмет
        AlwaysOn         // Світиться постійно
    }

    [Header("Режим")]
    [SerializeField] private OutlineMode mode = OutlineMode.OnlyWhenHovered;

    [Header("Матеріал контуру")]
    [Tooltip("Посилання на M_ItemOutline")]
    [SerializeField] private Material outlineMaterial;

    [Header("Індивідуальний колір (опціонально)")]
    [Tooltip("Увімкніть галочку, щоб налаштувати колір саме тут, а не з матеріалу")]
    [SerializeField] private bool useCustomColor = false;

    [ColorUsage(true, true)]
    [SerializeField] private Color outlineColor = new Color(0.29f, 0.96f, 0.15f, 1f);

    [Range(0.002f, 0.08f)]
    [SerializeField] private float outlineWidth = 0.02f;

    [Range(0f, 3f)]
    [SerializeField] private float glowIntensity = 1.2f;

    [Header("Групове підсвічування (Linked Outlines)")]
    [Tooltip("Об'єкти, які підсвічуються разом із цим (наприклад: стілець + монітори)")]
    [SerializeField] private List<ItemOutline> linkedOutlines = new List<ItemOutline>();

    private Renderer[] targetRenderers;
    private MaterialPropertyBlock propertyBlock;
    private bool isOutlined = false;

    // Захист від нескінченної рекурсії у взаємно зв'язаних об'єктах
    private static readonly HashSet<ItemOutline> activeOutlineRecursion = new HashSet<ItemOutline>();

    private void Awake()
    {
        Init();
        if (mode == OutlineMode.AlwaysOn)
        {
            ShowOutline(true);
        }
    }

    private void Init()
    {
        targetRenderers = GetComponentsInChildren<Renderer>(true);
        if (outlineMaterial == null)
        {
            #if UNITY_EDITOR
            outlineMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_ItemOutline.mat");
            #endif
        }
    }

    private void OnValidate()
    {
        if (isOutlined && useCustomColor)
        {
            ApplyCustomProperties();
        }
    }

    private void ApplyCustomProperties()
    {
        if (propertyBlock == null)
            propertyBlock = new MaterialPropertyBlock();

        propertyBlock.SetColor("_OutlineColor", outlineColor);
        propertyBlock.SetFloat("_OutlineWidth", outlineWidth);
        propertyBlock.SetFloat("_GlowIntensity", glowIntensity);

        if (targetRenderers == null) Init();
        foreach (var r in targetRenderers)
        {
            if (r != null)
                r.SetPropertyBlock(propertyBlock);
        }
    }

    public void SetOutlineMaterial(Material mat)
    {
        outlineMaterial = mat;
    }

    public void AddLinkedOutline(ItemOutline other)
    {
        if (other == null || other == this) return;
        if (!linkedOutlines.Contains(other))
        {
            linkedOutlines.Add(other);
        }
    }

    public bool IsLinkedWith(ItemOutline other)
    {
        if (other == null) return false;
        if (other == this) return true;
        return linkedOutlines.Contains(other);
    }

    public void ShowOutline(bool show)
    {
        if (mode == OutlineMode.AlwaysOn && !show) return;

        if (activeOutlineRecursion.Contains(this))
        {
            InternalShowOutline(show);
            return;
        }

        activeOutlineRecursion.Add(this);
        try
        {
            InternalShowOutline(show);
            foreach (var linked in linkedOutlines)
            {
                if (linked != null)
                {
                    linked.ShowOutline(show);
                }
            }
        }
        finally
        {
            activeOutlineRecursion.Remove(this);
        }
    }

    private void InternalShowOutline(bool show)
    {
        if (isOutlined == show) return;

        if (outlineMaterial == null)
        {
            Init();
            if (outlineMaterial == null) return;
        }

        isOutlined = show;

        if (targetRenderers == null || targetRenderers.Length == 0)
        {
            Init();
        }

        foreach (var r in targetRenderers)
        {
            if (r == null) continue;

            var mats = new List<Material>(r.sharedMaterials);
            if (show)
            {
                if (!mats.Contains(outlineMaterial))
                {
                    mats.Add(outlineMaterial);
                    r.sharedMaterials = mats.ToArray();
                }

                if (useCustomColor)
                {
                    ApplyCustomProperties();
                }
            }
            else
            {
                if (mats.Contains(outlineMaterial))
                {
                    mats.Remove(outlineMaterial);
                    r.sharedMaterials = mats.ToArray();
                }

                if (useCustomColor)
                {
                    r.SetPropertyBlock(null);
                }
            }
        }
    }

    public OutlineMode GetMode() => mode;
}
