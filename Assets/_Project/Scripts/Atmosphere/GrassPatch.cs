using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class GrassPatch : MonoBehaviour
{
    [SerializeField] private Vector2 size = new Vector2(4f, 4f);
    [SerializeField] private float bladesPerSquareMeter = 80f;
    [SerializeField] private int seed = 1;
    [SerializeField] private bool buildOnAwake = true;

    [Header("Лезо")]
    [SerializeField] private float minHeight = 0.15f;
    [SerializeField] private float maxHeight = 0.4f;
    [SerializeField] private float minWidth = 0.04f;
    [SerializeField] private float maxWidth = 0.08f;
    [SerializeField, Range(0f, 0.6f)] private float lean = 0.25f;

    [Header("Плямистість")]
    [SerializeField] private float noiseScale = 0.6f;
    [Tooltip("Нижче цього значення шуму трава не росте. 0 = суцільна")]
    [SerializeField, Range(0f, 0.9f)] private float coverage = 0.35f;
    [Tooltip("Відступ від країв патча, щоб трава не лізла в стіни")]
    [SerializeField] private float edgeMargin = 0.15f;
    [Header("Власна модель (необов'язково)")]
    [SerializeField] private Mesh bladeMesh;
    [SerializeField] private float modelScale = 1f;
    [SerializeField, Range(0f, 25f)] private float modelTiltDegrees = 8f;
    private Mesh mesh;

    public static GrassPatch Create(Transform parent, Vector3 localPos, Vector2 size, int seed, Material mat, Mesh blade = null)
    {
        // Вимкнений об'єкт, щоб Awake не збудував меш зі стандартним сідом

        var go = new GameObject("Grass");
        go.SetActive(false);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;

        GrassPatch patch = go.AddComponent<GrassPatch>();
        patch.size = size;
        patch.seed = seed;
        patch.GetComponent<MeshRenderer>().sharedMaterial = mat;

        go.SetActive(true);
        patch.bladeMesh = blade;
        return patch;
    }

    private void Awake()
    {
        MeshRenderer mr = GetComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        if (buildOnAwake) Build();
    }
    private void AppendModel(List<Vector3> verts, List<Vector2> uvs, List<Color> colors,
    List<int> tris, Vector3[] bv, int[] bt, float maxY,
    Vector3 basePos, System.Random rng, float n)
    {
        float s = modelScale * Mathf.Lerp(0.8f, 1.2f, (float)rng.NextDouble()) * Mathf.Lerp(0.7f, 1.2f, n);
        Quaternion rot = Quaternion.AngleAxis((float)rng.NextDouble() * 360f, Vector3.up)
                       * Quaternion.Euler(
                             ((float)rng.NextDouble() - 0.5f) * 2f * modelTiltDegrees, 0f,
                             ((float)rng.NextDouble() - 0.5f) * 2f * modelTiltDegrees);

        var tint = new Color((float)rng.NextDouble(), 0f, 0f, 1f);
        int start = verts.Count;

        for (int k = 0; k < bv.Length; k++)
        {
            verts.Add(basePos + rot * (bv[k] * s));
            // uv.y = висота 0..1, її читає шейдер для градієнта й вітру
            uvs.Add(new Vector2(0f, maxY > 0.0001f ? Mathf.Clamp01(bv[k].y / maxY) : 0f));
            colors.Add(tint);
        }

        for (int k = 0; k < bt.Length; k++) tris.Add(start + bt[k]);
    }
    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    [ContextMenu("Rebuild")]
    public void Build()
    {
        var rng = new System.Random(seed);

        int candidates = Mathf.RoundToInt(size.x * size.y * bladesPerSquareMeter);
        var verts = new List<Vector3>(candidates * 3);
        var uvs = new List<Vector2>(candidates * 3);
        var colors = new List<Color>(candidates * 3);
        var tris = new List<int>(candidates * 3);

        float offX = (float)rng.NextDouble() * 100f;
        float offZ = (float)rng.NextDouble() * 100f;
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
        for (int i = 0; i < candidates; i++)
        {
            float x = Mathf.Lerp(-hx, hx, (float)rng.NextDouble());
            float z = Mathf.Lerp(-hz, hz, (float)rng.NextDouble());

            float n = Mathf.PerlinNoise(x * noiseScale + offX, z * noiseScale + offZ);
            if (n < coverage) continue;
            if (bv != null)
            {
                AppendModel(verts, uvs, colors, tris, bv, bt, maxY, new Vector3(x, 0f, z), rng, n);
                continue;
            }

            float height = Mathf.Lerp(minHeight, maxHeight, (float)rng.NextDouble()) * Mathf.Lerp(0.7f, 1.2f, n);
            float width = Mathf.Lerp(minWidth, maxWidth, (float)rng.NextDouble());
            float yaw = (float)rng.NextDouble() * Mathf.PI * 2f;
            float leanAngle = (float)rng.NextDouble() * Mathf.PI * 2f;

            Vector3 side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * (width * 0.5f);
            Vector3 leanVec = new Vector3(Mathf.Cos(leanAngle), 0f, Mathf.Sin(leanAngle)) * (lean * height);
            Vector3 b = new Vector3(x, 0f, z);

            int v = verts.Count;
            verts.Add(b - side);
            verts.Add(b + side);
            verts.Add(b + leanVec + Vector3.up * height);

            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(0.5f, 1f));

            var tint = new Color((float)rng.NextDouble(), 0f, 0f, 1f);
            colors.Add(tint);
            colors.Add(tint);
            colors.Add(tint);

            tris.Add(v);
            tris.Add(v + 1);
            tris.Add(v + 2);
        }

        if (mesh == null) mesh = new Mesh { name = "GrassPatch" };
        else mesh.Clear();

        if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colors);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();

        GetComponent<MeshFilter>().sharedMesh = mesh;
    }
    public void Setup(Vector2 newSize, int newSeed, Material mat, Mesh blade)
    {
        size = newSize;
        seed = newSeed;
        if (mat != null) GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (blade != null) bladeMesh = blade;
        Build();
    }
    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(new Vector3(0f, 0.1f, 0f), new Vector3(size.x, 0.2f, size.y));
    }
}