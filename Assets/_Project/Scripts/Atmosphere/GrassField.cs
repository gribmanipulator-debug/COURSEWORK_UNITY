using System.Collections.Generic;
using UnityEngine;

public class GrassField : MonoBehaviour
{
    [SerializeField] private Vector2 fieldSize = new Vector2(60f, 60f);
    [SerializeField] private float tileSize = 4f;
    [SerializeField] private Material grassMaterial;
    [SerializeField] private int seed = 7;

    [Header("Де тримати траву")]
    [Tooltip("Радіус навколо гравця (камера з тегом MainCamera)")]
    [SerializeField] private float activeRadius = 30f;
    [Tooltip("Точка, навколо якої трава є завжди (спавн входу), щоб її було видно крізь портал з Hub")]
    [SerializeField] private Transform alwaysCenter;
    [SerializeField] private float alwaysRadius = 14f;

    [Header("Продуктивність")]
    [SerializeField] private float checkInterval = 0.25f;
    [SerializeField] private int maxBuildsPerCheck = 2;

    [SerializeField] private GrassPatch patchPrefab;
    [SerializeField] private Mesh bladeMesh;

    private readonly Dictionary<Vector2Int, GrassPatch> tiles = new();
    private readonly List<Vector2Int> buildQueue = new();
    private float nextCheck;
    private int tilesX, tilesZ;

    private void Awake()
    {
        tilesX = Mathf.Max(1, Mathf.CeilToInt(fieldSize.x / tileSize));
        tilesZ = Mathf.Max(1, Mathf.CeilToInt(fieldSize.y / tileSize));
    }

    private void Update()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + checkInterval;
        Refresh();
    }

    private Vector3 TileLocalCenter(int ix, int iz) => new Vector3(
        (ix - (tilesX - 1) * 0.5f) * tileSize,
        0f,
        (iz - (tilesZ - 1) * 0.5f) * tileSize);

    private void Refresh()
    {
        if (patchPrefab == null) return;

        Camera cam = Camera.main;
        Vector3 playerPos = cam != null ? cam.transform.position : transform.position;
        Vector3 anchorPos = alwaysCenter != null ? alwaysCenter.position : transform.position;
        bool useAnchor = alwaysCenter != null;

        buildQueue.Clear();

        for (int ix = 0; ix < tilesX; ix++)
        {
            for (int iz = 0; iz < tilesZ; iz++)
            {
                Vector3 center = transform.TransformPoint(TileLocalCenter(ix, iz));

                bool wanted = Flat(center, playerPos) <= activeRadius
                              || (useAnchor && Flat(center, anchorPos) <= alwaysRadius);

                var key = new Vector2Int(ix, iz);
                tiles.TryGetValue(key, out GrassPatch patch);

                if (wanted)
                {
                    if (patch == null) buildQueue.Add(key);
                    else if (!patch.gameObject.activeSelf) patch.gameObject.SetActive(true);
                }
                else if (patch != null && patch.gameObject.activeSelf)
                {
                    patch.gameObject.SetActive(false);
                }
            }
        }

        int builds = 0;
        foreach (Vector2Int key in buildQueue)
        {
            if (builds >= maxBuildsPerCheck) break;

            GrassPatch patch = Instantiate(patchPrefab, transform);
            patch.transform.localPosition = TileLocalCenter(key.x, key.y);
            patch.Setup(
                new Vector2(tileSize, tileSize),
                seed + key.x * 7919 + key.y * 104729,
                grassMaterial,
                bladeMesh);

            tiles[key] = patch;
            builds++;
        }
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