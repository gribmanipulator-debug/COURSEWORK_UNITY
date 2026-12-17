using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class GrassPatch : MonoBehaviour
{
    [SerializeField] private Vector2 size = new Vector2(4f, 4f);
    [Tooltip("Пучків трави на квадратний метр (пучок = кілька лез)")]
    [SerializeField] private float tuftsPerSquareMeter = 30f;
    [SerializeField, Range(2, 6)] private int bladesPerTuft = 3;
    [SerializeField] private int seed = 1;
    [Tooltip("Вимкни на префабі-шаблоні: плитку збудує GrassField через Setup")]
    [SerializeField] private bool buildOnAwake = true;

    [Header("Лезо")]
    [SerializeField] private float minHeight = 0.2f;
    [SerializeField] private float maxHeight = 0.5f;
    [SerializeField] private float minWidth = 0.06f;
    [SerializeField] private float maxWidth = 0.11f;
    [Tooltip("Наскільки лезо вигинається до верхівки")]
    [SerializeField, Range(0f, 0.8f)] private float bend = 0.3f;
    [Tooltip("Ширина леза посередині від ширини в основі. 1 = стрічка, 0.5 = звужується")]
    [SerializeField, Range(0.4f, 1f)] private float midWidth = 0.8f;
    [Tooltip("Розкид лез в одному пучку, метри")]
    [SerializeField] private float tuftSpread = 0.05f;

    [Header("Власна модель (необов'язково)")]
    [SerializeField] private Mesh bladeMesh;
    [SerializeField] private float modelScale = 1f;
    [SerializeField, Range(0f, 25f)] private float modelTiltDegrees = 8f;

    [Header("Покриття")]
    [SerializeField] private float noiseScale = 0.6f;
    [Tooltip("Нижче цього значення шуму трава не росте. 0 = суцільна")]
    [SerializeField, Range(0f, 0.9f)] private float coverage = 0.1f;
    [Tooltip("Залиш 0, інакше між плитками буде видно пробіли")]
    [SerializeField] private float edgeMargin = 0f;

    [Header("Квіти")]
    [SerializeField] private bool flowersEnabled = true;
    [Tooltip("Кольори квітів. Кожна ділянка отримує один з них")]
    [SerializeField] private Color[] flowerColors = { new Color(1f, 0.82f, 0.1f, 1f), new Color(0.25f, 0.45f, 1f, 1f) };
    [Tooltip("Масштаб ділянок квітів. Менше значення = більші ділянки")]
    [SerializeField] private float flowerPatchScale = 0.12f;
    [Tooltip("Вище = квіткових ділянок менше")]
    [SerializeField, Range(0.3f, 0.95f)] private float flowerPatchThreshold = 0.62f;
    [Tooltip("Яка частка пучків у квітковій ділянці отримує квітку")]
    [SerializeField, Range(0f, 1f)] private float flowerChance = 0.35f;
    [SerializeField] private float flowerMinHeight = 0.25f;
    [SerializeField] private float flowerMaxHeight = 0.45f;
    [SerializeField] private float flowerHeadRadius = 0.045f;

    public int Lod { get; private set; }

    private const int MaxBlades = 6;
    private const int BaseDraws = 8;

    private Mesh mesh;
    private Vector2 noiseOrigin = new Vector2(1000f, 1000f);
    private float densityMul = 1f;
    private float widthMul = 1f;

    public void Setup(Vector2 newSize, int newSeed, Material mat, Mesh blade,
                      Vector2 newNoiseOrigin, float newDensityMul, float newWidthMul, int lod)
    {
        size = newSize;
        seed = newSeed;
        noiseOrigin = newNoiseOrigin;
        densityMul = newDensityMul;
        widthMul = newWidthMul;
        Lod = lod;

        if (mat != null) GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (blade != null) bladeMesh = blade;

        Build();
    }

    private void Awake()
    {
        MeshRenderer mr = GetComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        if (buildOnAwake) Build();
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    [ContextMenu("Rebuild")]
    public void Build()
    {
        var rng = new System.Random(seed);

        int total = Mathf.RoundToInt(size.x * size.y * tuftsPerSquareMeter * densityMul);
        int estimate = Mathf.Max(total * bladesPerTuft * 5, 16);
        var verts = new List<Vector3>(estimate);
        var uvs = new List<Vector2>(estimate);
        var cols = new List<Color32>(estimate);
        var tris = new List<int>(estimate);

        float hx = Mathf.Max(size.x * 0.5f - edgeMargin, 0f);
        float hz = Mathf.Max(size.y * 0.5f - edgeMargin, 0f);

        Vector3[] bv = null;
        int[] bt = null;
        float maxY = 0f;
        if (bladeMesh != null)
        {
            if (!bladeMesh.isReadable)
            {
                Debug.LogWarning("[GrassPatch] У моделі вимкнений Read/Write. Увімкни в Import Settings.", this);
            }
            else
            {
                bv = bladeMesh.vertices;
                bt = bladeMesh.triangles;
                foreach (Vector3 v in bv) maxY = Mathf.Max(maxY, v.y);
            }
        }

        bool flowers = flowersEnabled && flowerColors != null && flowerColors.Length > 0;
        var r = new float[BaseDraws + MaxBlades * 4];

        for (int i = 0; i < total; i++)
        {
            // Усі випадкові числа беремо завжди, щоб розріджена версія була початком густої
            for (int k = 0; k < r.Length; k++) r[k] = (float)rng.NextDouble();

            float x = Mathf.Lerp(-hx, hx, r[0]);
            float z = Mathf.Lerp(-hz, hz, r[1]);

            float n = Mathf.PerlinNoise((x + noiseOrigin.x) * noiseScale, (z + noiseOrigin.y) * noiseScale);
            if (n < coverage) continue;

            Vector3 b = new Vector3(x, 0f, z);

            if (bv != null)
            {
                AppendModel(verts, uvs, cols, tris, bv, bt, maxY, b, r[3], r[4], r[6], r[7], r[2], n);
                continue;
            }

            AppendTuft(verts, uvs, cols, tris, b, r, n);
            if (flowers) TryAppendFlower(verts, uvs, cols, tris, b, r, x, z);
        }

        if (mesh != null) Destroy(mesh);
        mesh = new Mesh { name = "GrassPatch" };

        if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;

        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(cols);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();

        Bounds bounds = mesh.bounds;
        bounds.Expand(new Vector3(0.3f, 0.1f, 0.3f));   // запас під вітер у шейдері
        mesh.bounds = bounds;

        mesh.UploadMeshData(true);

        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    private void AppendTuft(List<Vector3> verts, List<Vector2> uvs, List<Color32> cols, List<int> tris,
        Vector3 b, float[] r, float n)
    {
        float baseHeight = Mathf.Lerp(minHeight, maxHeight, r[4]) * Mathf.Lerp(0.7f, 1.2f, n);
        float tuftYaw = r[3] * Mathf.PI * 2f;
        float tint = r[2];
        var grass = new Color32(0, 0, 0, 0);

        for (int k = 0; k < bladesPerTuft; k++)
        {
            int o = BaseDraws + k * 4;

            float a = tuftYaw + (k + (r[o] - 0.5f) * 0.6f) / bladesPerTuft * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);

            float h = baseHeight * Mathf.Lerp(0.65f, 1.15f, r[o + 1]);
            float w = Mathf.Lerp(minWidth, maxWidth, r[o + 2]) * widthMul;
            Vector3 root = b + dir * (tuftSpread * r[o + 3]);

            Vector3 half = side * (w * 0.5f);
            Vector3 halfMid = side * (w * 0.5f * midWidth);
            Vector3 mid = root + Vector3.up * (h * 0.5f) + dir * (bend * h * 0.25f);
            Vector3 tip = root + Vector3.up * h + dir * (bend * h);

            int v = verts.Count;
            verts.Add(root - half);
            verts.Add(root + half);
            verts.Add(mid - halfMid);
            verts.Add(mid + halfMid);
            verts.Add(tip);

            uvs.Add(new Vector2(tint, 0f));
            uvs.Add(new Vector2(tint, 0f));
            uvs.Add(new Vector2(tint, 0.5f));
            uvs.Add(new Vector2(tint, 0.5f));
            uvs.Add(new Vector2(tint, 1f));

            for (int c = 0; c < 5; c++) cols.Add(grass);

            tris.Add(v); tris.Add(v + 2); tris.Add(v + 1);
            tris.Add(v + 1); tris.Add(v + 2); tris.Add(v + 3);
            tris.Add(v + 2); tris.Add(v + 4); tris.Add(v + 3);
        }
    }

    private void TryAppendFlower(List<Vector3> verts, List<Vector2> uvs, List<Color32> cols, List<int> tris,
        Vector3 b, float[] r, float x, float z)
    {
        float px = x + noiseOrigin.x;
        float pz = z + noiseOrigin.y;

        float patch = Mathf.PerlinNoise(px * flowerPatchScale + 53.1f, pz * flowerPatchScale + 17.3f);
        if (patch < flowerPatchThreshold || r[5] > flowerChance) return;

        float cn = Mathf.PerlinNoise(px * flowerPatchScale * 0.7f + 211.7f, pz * flowerPatchScale * 0.7f + 91.3f);
        float cpos = Mathf.InverseLerp(0.25f, 0.75f, cn);
        int ci = Mathf.Clamp(Mathf.FloorToInt(cpos * flowerColors.Length), 0, flowerColors.Length - 1);

        Color petal = flowerColors[ci] * Mathf.Lerp(0.85f, 1.1f, r[3]);
        petal.a = 1f;
        Color center = Color.Lerp(petal, new Color(1f, 0.8f, 0.25f, 1f), 0.6f);
        center.a = 1f;

        Vector3 root = b + new Vector3((r[0] - 0.5f) * 0.1f, 0f, (r[1] - 0.5f) * 0.1f);
        float stemH = Mathf.Lerp(flowerMinHeight, flowerMaxHeight, r[6]);
        float tilt = r[7] * Mathf.PI * 2f;
        Vector3 bendDir = new Vector3(Mathf.Cos(tilt), 0f, Mathf.Sin(tilt));
        Vector3 top = root + Vector3.up * stemH + bendDir * (stemH * 0.12f);
        Vector3 side = new Vector3(-bendDir.z, 0f, bendDir.x) * (0.008f * widthMul);
        float t = r[2];

        // Стебло
        int sv = verts.Count;
        verts.Add(root - side);
        verts.Add(root + side);
        verts.Add(top - side * 0.7f);
        verts.Add(top + side * 0.7f);

        uvs.Add(new Vector2(t, 0f));
        uvs.Add(new Vector2(t, 0f));
        uvs.Add(new Vector2(t, 1f));
        uvs.Add(new Vector2(t, 1f));

        var green = new Color32(0, 0, 0, 0);
        for (int c = 0; c < 4; c++) cols.Add(green);

        tris.Add(sv); tris.Add(sv + 2); tris.Add(sv + 1);
        tris.Add(sv + 1); tris.Add(sv + 2); tris.Add(sv + 3);

        // Голівка: зірочка з шести променів, світліша в центрі
        const int Points = 6;
        float radius = flowerHeadRadius * Mathf.Lerp(0.8f, 1.25f, r[3]);

        int hv = verts.Count;
        verts.Add(top + Vector3.up * (radius * 0.15f));
        uvs.Add(new Vector2(t, 1f));
        cols.Add(center);

        for (int p = 0; p < Points * 2; p++)
        {
            float ang = p * Mathf.PI / Points;
            float rad = (p % 2 == 0) ? radius : radius * 0.55f;
            Vector3 ring = new Vector3(
                Mathf.Cos(ang) * rad,
                Mathf.Cos(ang - tilt) * radius * 0.3f,
                Mathf.Sin(ang) * rad);

            verts.Add(top + ring);
            uvs.Add(new Vector2(t, 1f));
            cols.Add(petal);
        }

        for (int p = 0; p < Points * 2; p++)
        {
            tris.Add(hv);
            tris.Add(hv + 1 + p);
            tris.Add(hv + 1 + (p + 1) % (Points * 2));
        }
    }

    private void AppendModel(List<Vector3> verts, List<Vector2> uvs, List<Color32> cols, List<int> tris,
        Vector3[] bv, int[] bt, float maxY, Vector3 basePos,
        float yawR, float scaleR, float tiltAR, float tiltBR, float tint, float n)
    {
        float s = modelScale * widthMul * Mathf.Lerp(0.8f, 1.2f, scaleR) * Mathf.Lerp(0.7f, 1.2f, n);
        Quaternion rot = Quaternion.AngleAxis(yawR * 360f, Vector3.up)
                       * Quaternion.Euler((tiltAR - 0.5f) * 2f * modelTiltDegrees, 0f,
                                          (tiltBR - 0.5f) * 2f * modelTiltDegrees);

        var grass = new Color32(0, 0, 0, 0);
        int start = verts.Count;

        for (int k = 0; k < bv.Length; k++)
        {
            verts.Add(basePos + rot * (bv[k] * s));
            uvs.Add(new Vector2(tint, maxY > 0.0001f ? Mathf.Clamp01(bv[k].y / maxY) : 0f));
            cols.Add(grass);
        }

        for (int k = 0; k < bt.Length; k++) tris.Add(start + bt[k]);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(new Vector3(0f, 0.1f, 0f), new Vector3(size.x, 0.2f, size.y));
    }
}