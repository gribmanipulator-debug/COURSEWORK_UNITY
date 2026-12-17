using System;
using System.Collections.Generic;
using UnityEngine;

public class PuddleSpawner : MonoBehaviour
{
    [SerializeField] private Puddle puddlePrefab;
    [Tooltip("Порожні об'єкти на підлозі, бажано не ближче 2 м одна до одної")]
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private int puddleCount = 4;
    [SerializeField] private bool scatterOnStart = true;

    [Header("Розкид і розмір")]
    [SerializeField] private Vector2 sizeRange = new Vector2(1f, 1.8f);
    [SerializeField] private float scatterRadius = 0.5f;
    [SerializeField] private LayerMask floorMask = ~0;
    [SerializeField] private float groundOffset = 0.012f;

    private readonly List<Puddle> spawned = new();
    private readonly HashSet<int> lastUsed = new();

    public event Action OnAllCleaned;

    public int Total { get; private set; }

    public int Remaining
    {
        get
        {
            int n = 0;
            foreach (Puddle p in spawned)
                if (p != null && !p.Cleaned) n++;
            return n;
        }
    }

    private void OnEnable() => Puddle.OnCleaned += HandleCleaned;
    private void OnDisable() => Puddle.OnCleaned -= HandleCleaned;

    private void Start()
    {
        if (scatterOnStart) Scatter(Environment.TickCount, puddleCount);
    }

    // Викликатиме ShiftManager на початку кожної зміни
    public void Scatter(int seed, int count)
    {
        foreach (Puddle p in spawned)
        {
            if (p == null) continue;
            p.gameObject.SetActive(false);
            Destroy(p.gameObject);
        }
        spawned.Clear();
        Total = 0;

        if (puddlePrefab == null || spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogWarning("[PuddleSpawner] Заповни Puddle Prefab і Spawn Points.", this);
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
                Debug.LogWarning($"[PuddleSpawner] Під точкою '{point.name}' немає підлоги з колайдером.", point);
                groundY = point.position.y;
            }

            Quaternion rot = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
            Puddle puddle = Instantiate(puddlePrefab, new Vector3(pos.x, groundY + groundOffset, pos.z), rot);
            puddle.gameObject.SetActive(true);

            float size = Mathf.Lerp(sizeRange.x, sizeRange.y, (float)rng.NextDouble());
            puddle.Setup(size, rng.Next());

            spawned.Add(puddle);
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

    private void HandleCleaned(Puddle puddle)
    {
        if (!spawned.Contains(puddle)) return;
        if (Remaining == 0) OnAllCleaned?.Invoke();
    }

    [ContextMenu("Test: розкидати калюжі")]
    private void TestScatter()
    {
        if (Application.isPlaying) Scatter(Environment.TickCount, puddleCount);
    }
}