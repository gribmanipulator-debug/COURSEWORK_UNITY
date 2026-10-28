using System.Collections.Generic;
using UnityEngine;

public class GrassField : MonoBehaviour
{
    [SerializeField] private Vector2 fieldSize = new Vector2(60f, 60f);
    [SerializeField] private float tileSize = 4f;
    [SerializeField] private Material grassMaterial;
    [SerializeField] private GrassPatch patchPrefab;
    [SerializeField] private Mesh bladeMesh;
    [SerializeField] private int seed = 7;

    [Header("Хто «дивиться» на поле")]
    [Tooltip("Перетягни сюди камеру порталу, яка показує Дрімкор (Transform)")]
    [SerializeField] private Transform[] extraViewers;
    [Tooltip("Точка входу: трава навколо неї є завжди")]
    [SerializeField] private Transform alwaysCenter;
    [SerializeField] private float alwaysRadius = 14f;
    [SerializeField] private float activeRadius = 24f;
    [SerializeField] private float hideHysteresis = 4f;
    [Tooltip("Далі цієї відстані від усіх плитка видаляється з пам'яті")]
    [SerializeField] private float destroyRadius = 48f;

    [Header("Рівні деталізації")]
    [SerializeField] private float nearRadius = 12f;
    [SerializeField, Range(0.1f, 1f)] private float farDensity = 0.35f;
    [SerializeField, Range(1f, 3f)] private float farWidth = 1.6f;

    [Header("Продуктивність")]
    [SerializeField] private float checkInterval = 0.2f;
    [Tooltip("Скільки мілісекунд на кадр можна витратити на побудову плиток")]
    [SerializeField] private float buildBudgetMs = 3f;

    private struct Job
    {
        public Vector2Int key;
        public float dist;
        public int lod;
    }

    private readonly Dictionary<Vector2Int, GrassPatch> tiles = new();
    private readonly List<Job> pending = new();
    private readonly List<(Vector3 pos, float radius)> viewers = new();
    private readonly List<Vector2Int> removeKeys = new();

    private float nextCheck;
    private int tilesX, tilesZ;
    private Vector2 noiseBase;

    private void Awake()
    {
        tilesX = Mathf.Max(1, Mathf.CeilToInt(fieldSize.x / tileSize));
        tilesZ = Mathf.Max(1, Mathf.CeilToInt(fieldSize.y / tileSize));
        noiseBase = new Vector2(1000f + (seed * 0.37f) % 100f, 1000f + (seed * 0.71f) % 100f);
    }

    private void Update()
    {
        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + checkInterval;
            Refresh();
        }

        ProcessJobs();
    }

    private Vector3 TileLocalCenter(int ix, int iz) => new Vector3(
        (ix - (tilesX - 1) * 0.5f) * tileSize,
        0f,
        (iz - (tilesZ - 1) * 0.5f) * tileSize);

    private void Refresh()
    {
        if (grassMaterial == null || patchPrefab == null) return;

        viewers.Clear();

        Camera cam = Camera.main;
        if (cam != null) viewers.Add((cam.transform.position, activeRadius));

        if (extraViewers != null)
            foreach (Transform t in extraViewers)
                if (t != null && t.gameObject.activeInHierarchy)
                    viewers.Add((t.position, activeRadius));

        if (alwaysCenter != null) viewers.Add((alwaysCenter.position, alwaysRadius));

        pending.Clear();
        removeKeys.Clear();

        for (int ix = 0; ix < tilesX; ix++)
        {
            for (int iz = 0; iz < tilesZ; iz++)
            {
                Vector3 center = transform.TransformPoint(TileLocalCenter(ix, iz));

                float best = float.MaxValue;
                bool wanted = false;
                bool keep = false;

                foreach ((Vector3 pos, float radius) v in viewers)
                {
                    float d = Flat(center, v.pos);
                    if (d < best) best = d;
                    if (d <= v.radius) wanted = true;
                    if (d <= v.radius + hideHysteresis) keep = true;
                }

                var key = new Vector2Int(ix, iz);
                tiles.TryGetValue(key, out GrassPatch patch);
                int lod = best <= nearRadius ? 0 : 1;

                if (wanted)
                {
                    if (patch == null)
                    {
                        pending.Add(new Job { key = key, dist = best, lod = lod });
                    }
                    else
                    {
                        if (!patch.gameObject.activeSelf) patch.gameObject.SetActive(true);
                        if (patch.Lod != lod) pending.Add(new Job { key = key, dist = best, lod = lod });
                    }
                }
                else if (patch != null && !keep)
                {
                    if (best > destroyRadius) removeKeys.Add(key);
                    else if (patch.gameObject.activeSelf) patch.gameObject.SetActive(false);
                }
            }
        }

        foreach (Vector2Int key in removeKeys)
        {
            if (tiles.TryGetValue(key, out GrassPatch p) && p != null) Destroy(p.gameObject);
            tiles.Remove(key);
        }

        // Спершу найближчі до глядача
        pending.Sort((a, b) => a.dist.CompareTo(b.dist));
    }

    private void ProcessJobs()
    {
        if (pending.Count == 0) return;

        var sw = System.Diagnostics.Stopwatch.StartNew();
        int done = 0;

        while (done < pending.Count)
        {
            BuildTile(pending[done]);
            done++;
            if (sw.Elapsed.TotalMilliseconds >= buildBudgetMs) break;
        }

        pending.RemoveRange(0, done);
    }

    private void BuildTile(Job job)
    {
        if (!tiles.TryGetValue(job.key, out GrassPatch patch) || patch == null)
        {
            patch = Instantiate(patchPrefab, transform);
            tiles[job.key] = patch;
        }
        else if (!patch.gameObject.activeSelf)
        {
            patch.gameObject.SetActive(true);
        }

        Vector3 local = TileLocalCenter(job.key.x, job.key.y);
        patch.transform.localPosition = local;
        patch.transform.localRotation = Quaternion.identity;

        bool far = job.lod > 0;
        patch.Setup(
            new Vector2(tileSize, tileSize),
            seed + job.key.x * 7919 + job.key.y * 104729,
            grassMaterial,
            bladeMesh,
            noiseBase + new Vector2(local.x, local.z),
            far ? farDensity : 1f,
            far ? farWidth : 1f,
            job.lod);
    }

    private static float Flat(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(new Vector3(0f, 0.1f, 0f), new Vector3(fieldSize.x, 0.2f, fieldSize.y));
    }
}