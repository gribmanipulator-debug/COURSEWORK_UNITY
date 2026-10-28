using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class GrassPatch : MonoBehaviour
{
    [SerializeField] private Vector2 size = new Vector2(4f, 4f);
    [SerializeField] private float bladesPerSquareMeter = 150f;
    [SerializeField] private int seed = 1;
    [Tooltip("Вимкни на префабі-шаблоні: плитку збудує GrassField через Setup")]
    [SerializeField] private bool buildOnAwake = true;

    [Header("Лезо")]
    [SerializeField] private float minHeight = 0.2f;
    [SerializeField] private float maxHeight = 0.5f;
    [SerializeField] private float minWidth = 0.06f;
    [SerializeField] private float maxWidth = 0.11f;
    [SerializeField, Range(0f, 0.6f)] private float lean = 0.25f;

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

    public int Lod { get; private set; }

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

        int total = Mathf.RoundToInt(size.x * size.y * bladesPerSquareMeter * densityMul);
        var verts = new List<Vector3>(total * 3);
        var uvs = new List<Vector2>(total * 3);
        var tris = new List<int>(total * 3);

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

        for (int i = 0; i < total; i++)
        {
            // Усі випадкові значення беремо завжди, щоб розріджена версія була початком густої
            float rx = (float)rng.NextDouble();
            float rz = (float)rng.NextDouble();
            float rh = (float)rng.NextDouble();
            float rw = (float)rng.NextDouble();
            float ry = (float)rng.NextDouble();
            float rl = (float)rng.NextDouble();
            float rt = (float)rng.NextDouble();
            float rs = (float)rng.NextDouble();
            float ra = (float)rng.NextDouble();
            float rb = (float)rng.NextDouble();

            float x = Mathf.Lerp(-hx, hx, rx);
            float z = Mathf.Lerp(-hz, hz, rz);

            float n = Mathf.PerlinNoise((x + noiseOrigin.x) * noiseScale, (z + noiseOrigin.y) * noiseScale);
            if (n < coverage) continue;

            Vector3 b = new Vector3(x, 0f, z);

            if (bv != null)
            {
                AppendModel(verts, uvs, tris, bv, bt, maxY, b, ry, rs, ra, rb, rt, n);
                continue;
            }

            float height = Mathf.Lerp(minHeight, maxHeight, rh) * Mathf.Lerp(0.7f, 1.2f, n);
            float width = Mathf.Lerp(minWidth, maxWidth, rw) * widthMul;
            float yaw = ry * Mathf.PI * 2f;
            float leanAngle = rl * Mathf.PI * 2f;

            Vector3 side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * (width * 0.5f);
            Vector3 leanVec = new Vector3(Mathf.Cos(leanAngle), 0f, Mathf.Sin(leanAngle)) * (lean * height);

            int v0 = verts.Count;
            verts.Add(b - side);
            verts.Add(b + side);
            verts.Add(b + leanVec + Vector3.up * height);

            // uv.x = відтінок лезa, uv.y = висота 0..1
            uvs.Add(new Vector2(rt, 0f));
            uvs.Add(new Vector2(rt, 0f));
            uvs.Add(new Vector2(rt, 1f));

            tris.Add(v0);
            tris.Add(v0 + 1);
            tris.Add(v0 + 2);
        }

        if (mesh != null) Destroy(mesh);
        mesh = new Mesh { name = "GrassPatch" };

        if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;

        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();

        Bounds bounds = mesh.bounds;
        bounds.Expand(new Vector3(0.3f, 0.1f, 0.3f));   // запас під вітер у шейдері
        mesh.bounds = bounds;

        mesh.UploadMeshData(true);   // звільняє копію меша в оперативній пам'яті

        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    private void AppendModel(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
        Vector3[] bv, int[] bt, float maxY, Vector3 basePos,
        float yawR, float scaleR, float tiltAR, float tiltBR, float tint, float n)
    {
        float s = modelScale * widthMul * Mathf.Lerp(0.8f, 1.2f, scaleR) * Mathf.Lerp(0.7f, 1.2f, n);
        Quaternion rot = Quaternion.AngleAxis(yawR * 360f, Vector3.up)
                       * Quaternion.Euler((tiltAR - 0.5f) * 2f * modelTiltDegrees, 0f,
                                          (tiltBR - 0.5f) * 2f * modelTiltDegrees);

        int start = verts.Count;
        for (int k = 0; k < bv.Length; k++)
        {
            verts.Add(basePos + rot * (bv[k] * s));
            uvs.Add(new Vector2(tint, maxY > 0.0001f ? Mathf.Clamp01(bv[k].y / maxY) : 0f));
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