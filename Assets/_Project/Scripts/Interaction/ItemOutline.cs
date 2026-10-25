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

    [Header("Виключення з контуру")]
    [Tooltip("Рендерери, які не повинні отримувати контур (наприклад, скло екрана)")]
    [SerializeField] private List<Renderer> excludedRenderers = new List<Renderer>();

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
        if (outlineMaterial == null)
        {
            #if UNITY_EDITOR
            outlineMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_ItemOutline.mat");
            #endif
        }

        var allRenderers = GetComponentsInChildren<Renderer>(true);
        var filtered = new List<Renderer>();

        foreach (var r in allRenderers)
        {
            if (r == null) continue;

            string n = r.gameObject.name.ToLower();
            bool isExcluded = n.Contains("screen") || n.Contains("glass") || n.Contains("display") 
                           || n.Contains("quad") || n.Contains("plane")
                           || r.GetComponent<NoOutline>() != null 
                           || r.GetComponentInParent<NoOutline>() != null
                           || (excludedRenderers != null && excludedRenderers.Contains(r));

            if (isExcluded)
            {
                // Якщо на екран випадково потрапив матеріал контуру — негайно знімаємо його
                if (outlineMaterial != null && r.sharedMaterials != null)
                {
                    var mats = new List<Material>(r.sharedMaterials);
                    if (mats.Remove(outlineMaterial))
                    {
                        r.sharedMaterials = mats.ToArray();
                    }
                }
                continue;
            }

            filtered.Add(r);
        }

        targetRenderers = filtered.ToArray();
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
        if (mat == null) return;
        if (outlineMaterial != mat)
        {
            outlineMaterial = mat;
            targetRenderers = null;
            Init();
        }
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
