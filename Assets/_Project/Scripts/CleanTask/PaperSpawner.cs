using System;
using System.Collections.Generic;
using UnityEngine;

public class PaperSpawner : MonoBehaviour
{
    [Tooltip("Різні види папірців. Для кожного обирається випадковий")]
    [SerializeField] private PaperPickup[] paperPrefabs;
    [Tooltip("Порожні об'єкти на підлозі. Краще вдвічі-втричі більше, ніж папірців")]
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private int paperCount = 8;
    [SerializeField] private bool scatterOnStart = true;

    [Header("Розкид і розмір")]
    [SerializeField] private float scatterRadius = 0.6f;
    [Tooltip("Шари підлоги. Interactable, Carryable і гравець ігноруються автоматично")]
    [SerializeField] private LayerMask floorMask = ~0;
    [SerializeField] private float groundOffset = 0.005f;
    [Tooltip("Множник розміру папірця (мін, макс). Збільшуй, якщо замалі")]
    [SerializeField] private Vector2 sizeRange = new Vector2(1.5f, 2f);

    private readonly List<PaperPickup> spawned = new();
    private readonly HashSet<int> lastUsed = new();

    public event Action OnAllCollected;

    public int Total { get; private set; }

    public int Remaining
    {
        get
        {
            int n = 0;
            foreach (PaperPickup p in spawned)
                if (p != null && !p.Collected) n++;
            return n;
        }
    }

    private void OnEnable() => PaperPickup.OnCollected += HandleCollected;
    private void OnDisable() => PaperPickup.OnCollected -= HandleCollected;

    private void Start()
    {
        if (scatterOnStart) Scatter(Environment.TickCount, paperCount);
    }

    // Викликатиме ShiftManager на початку кожної зміни
    public void Scatter(int seed, int count)
    {
        foreach (PaperPickup p in spawned)
        {
            if (p == null) continue;
            GameObject root = p.transform.root.gameObject;
            root.SetActive(false);
            Destroy(root);
        }
        spawned.Clear();
        Total = 0;

        var prefabs = new List<PaperPickup>();
        if (paperPrefabs != null)
            foreach (PaperPickup p in paperPrefabs)
                if (p != null) prefabs.Add(p);

        if (prefabs.Count == 0 || spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogWarning("[PaperSpawner] Заповни Paper Prefabs і Spawn Points.", this);
            return;
        }

        var rng = new System.Random(seed);

        var indices = new List<int>();
        for (int i = 0; i < spawnPoints.Length; i++)
            if (spawnPoints[i] != null) indices.Add(i);

        for (int i = indices.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (indices[i], indices[j]) = (indices[j], indices[i]);
        }

        var ordered = new List<int>(indices.Count);
        foreach (int i in indices) if (!lastUsed.Contains(i)) ordered.Add(i);
        foreach (int i in indices) if (lastUsed.Contains(i)) ordered.Add(i);

        int n = Mathf.Min(count, ordered.Count);
        lastUsed.Clear();

        for (int i = 0; i < n; i++)
        {
            int idx = ordered[i];
            lastUsed.Add(idx);
            Transform point = spawnPoints[idx];

            float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
            float r = Mathf.Sqrt((float)rng.NextDouble()) * scatterRadius;
            Vector3 pos = point.position + new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);

            if (!FindGround(pos, out float groundY))
            {
                Debug.LogWarning($"[PaperSpawner] Під точкою '{point.name}' немає підлоги з колайдером у Floor Mask.", point);
                groundY = point.position.y;
            }

            Quaternion rot = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
            PaperPickup prefab = prefabs[rng.Next(prefabs.Count)];

            PaperPickup paper = Instantiate(prefab, new Vector3(pos.x, groundY, pos.z), rot);
            Transform root = paper.transform.root;
            root.gameObject.SetActive(true);

            float size = Mathf.Lerp(sizeRange.x, sizeRange.y, (float)rng.NextDouble());
            root.localScale *= size;

            // Низ меша кладемо на підлогу, хоч би де стояв пивот
            if (TryGetBounds(root, out Bounds b))
                root.position += Vector3.up * (groundY + groundOffset - b.min.y);

            spawned.Add(paper);
        }

        Total = spawned.Count;
    }

    private bool FindGround(Vector3 pos, out float y)
    {
        int mask = floorMask & ~LayerMask.GetMask("Interactable", "Carryable");

        RaycastHit[] hits = Physics.RaycastAll(pos + Vector3.up * 0.5f, Vector3.down, 3f, mask,
            QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit h in hits)
        {
            if (h.collider.CompareTag("Player")) continue;
            y = h.point.y;
            return true;
        }

        y = pos.y;
        return false;
    }

    private static bool TryGetBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        bool found = false;

        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }

        return found;
    }

    private void HandleCollected(PaperPickup paper)
    {
        if (!spawned.Contains(paper)) return;
        if (Remaining == 0) OnAllCollected?.Invoke();
    }

    [ContextMenu("Test: розкидати папірці")]
    private void TestScatter()
    {
        if (Application.isPlaying) Scatter(Environment.TickCount, paperCount);
    }
}