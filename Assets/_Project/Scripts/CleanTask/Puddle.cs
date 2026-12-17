using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Puddle : MonoBehaviour
{
    public static readonly List<Puddle> All = new();
    public static event Action<Puddle> OnCleaned;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        All.Clear();
        OnCleaned = null;
    }

    [SerializeField] private Material material;
    [SerializeField, Range(32, 256)] private int resolution = 96;
    [Tooltip("Калюжа вважається прибраною, коли лишилась ця частка води")]
    [SerializeField, Range(0.01f, 0.4f)] private float cleanFraction = 0.08f;
    [SerializeField] private float fadeTime = 0.35f;

    public bool Cleaned { get; private set; }
    public float Size { get; private set; }

    private const byte WetThreshold = 40;

    private Texture2D mask;
    private Mesh mesh;
    private byte[] pixels;
    private int wetCount;
    private int initialWet;
    private bool dirty;
    private MeshRenderer rend;
    private MaterialPropertyBlock block;

    private static readonly int MaskId = Shader.PropertyToID("_MaskTex");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");

    public void Setup(float size, int seed)
    {
        if (material == null)
            Debug.LogError("[Puddle] Не призначено Material (M_Puddle) на префабі калюжі.", this);

        Size = size;
        rend = GetComponent<MeshRenderer>();

        BuildMesh(size);
        BuildMask(seed);

        rend.sharedMaterial = material;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;

        block = new MaterialPropertyBlock();
        block.SetTexture(MaskId, mask);
        block.SetFloat(FadeId, 1f);
        rend.SetPropertyBlock(block);

        if (!All.Contains(this)) All.Add(this);
    }

    private void BuildMesh(float size)
    {
        float h = size * 0.5f;

        mesh = new Mesh { name = "PuddleQuad" };
        mesh.SetVertices(new[]
        {
            new Vector3(-h, 0f, -h), new Vector3(-h, 0f, h),
            new Vector3(h, 0f, h), new Vector3(h, 0f, -h)
        });
        mesh.SetUVs(0, new[]
        {
            new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(1f, 1f), new Vector2(1f, 0f)
        });
        mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    private void BuildMask(int seed)
    {
        int res = resolution;
        pixels = new byte[res * res];

        var rng = new System.Random(seed);
        float ox = (float)rng.NextDouble() * 100f;
        float oy = (float)rng.NextDouble() * 100f;
        float baseR = 0.27f + 0.05f * (float)rng.NextDouble();
        float aspect = 0.75f + 0.5f * (float)rng.NextDouble();
        float rot = (float)rng.NextDouble() * Mathf.PI;
        float cos = Mathf.Cos(rot), sin = Mathf.Sin(rot);

        wetCount = 0;
        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float u = (x + 0.5f) / res - 0.5f;
                float v = (y + 0.5f) / res - 0.5f;

                float ru = (u * cos - v * sin) / aspect;
                float rv = (u * sin + v * cos) * aspect;
                float d = Mathf.Sqrt(ru * ru + rv * rv);

                float n = Mathf.PerlinNoise(ox + u * 3.5f, oy + v * 3.5f);
                float radius = baseR * Mathf.Lerp(0.7f, 1.25f, n);

                float val = 1f - Smooth(radius - 0.07f, radius, d);
                byte b = (byte)Mathf.RoundToInt(val * 255f);
                pixels[y * res + x] = b;
                if (b > WetThreshold) wetCount++;
            }
        }

        initialWet = Mathf.Max(wetCount, 1);

        mask = new Texture2D(res, res, TextureFormat.R8, false)
        {
            name = "PuddleMask",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        mask.SetPixelData(pixels, 0);
        mask.Apply(false);
    }

    private static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    // Повертає true, якщо щось стерто
    public bool Erase(Vector3 worldPoint, float radius, float amount)
    {
        if (Cleaned || pixels == null) return false;

        Vector3 local = transform.InverseTransformPoint(worldPoint);
        if (Mathf.Abs(local.y) > 0.3f) return false;

        int res = resolution;
        float px = (local.x / Size + 0.5f) * res;
        float py = (local.z / Size + 0.5f) * res;
        float rp = radius / Size * res;

        int x0 = Mathf.Max(0, Mathf.FloorToInt(px - rp));
        int x1 = Mathf.Min(res - 1, Mathf.CeilToInt(px + rp));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(py - rp));
        int y1 = Mathf.Min(res - 1, Mathf.CeilToInt(py + rp));
        if (x0 > x1 || y0 > y1) return false;

        int dec = Mathf.RoundToInt(Mathf.Clamp01(amount) * 255f);
        bool changed = false;

        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                float dx = x + 0.5f - px;
                float dy = y + 0.5f - py;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > rp) continue;

                int i = y * res + x;
                int old = pixels[i];
                if (old == 0) continue;

                float w = 1f - Smooth(rp * 0.4f, rp, d);
                int nv = Mathf.Max(0, old - Mathf.RoundToInt(dec * w));
                if (nv == old) continue;

                pixels[i] = (byte)nv;
                if (old > WetThreshold && nv <= WetThreshold) wetCount--;
                changed = true;
            }
        }

        if (changed)
        {
            dirty = true;
            if (wetCount <= initialWet * cleanFraction) Finish();
        }

        return changed;
    }

    private void LateUpdate()
    {
        if (!dirty || mask == null) return;

        mask.SetPixelData(pixels, 0);
        mask.Apply(false);
        dirty = false;
    }

    private void Finish()
    {
        if (Cleaned) return;

        Cleaned = true;
        All.Remove(this);
        OnCleaned?.Invoke(this);
        StartCoroutine(FadeAndDestroy());
    }

    private IEnumerator FadeAndDestroy()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(fadeTime, 0.05f))
        {
            block.SetFloat(FadeId, 1f - t);
            rend.SetPropertyBlock(block);
            yield return null;
        }

        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        All.Remove(this);
        if (mask != null) Destroy(mask);
        if (mesh != null) Destroy(mesh);
    }
}