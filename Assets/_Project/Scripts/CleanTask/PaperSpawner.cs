using System;
using System.Collections.Generic;
using UnityEngine;

public class PaperSpawner : MonoBehaviour
{
    [SerializeField] private PaperPickup paperPrefab;
    [Tooltip("Порожні об'єкти на підлозі по всій базі. Y угору, позиція на самій підлозі")]
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private int paperCount = 8;
    [SerializeField] private bool scatterOnStart = true;

    private readonly List<PaperPickup> spawned = new();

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
            if (p != null) Destroy(p.gameObject);
        spawned.Clear();
        Total = 0;

        if (paperPrefab == null || spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogWarning("[PaperSpawner] Заповни Paper Prefab і Spawn Points.", this);
            return;
        }

        var rng = new System.Random(seed);

        var indices = new List<int>();
        for (int i = 0; i < spawnPoints.Length; i++) indices.Add(i);
        for (int i = indices.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (indices[i], indices[j]) = (indices[j], indices[i]);
        }

        int n = Mathf.Min(count, indices.Count);
        for (int i = 0; i < n; i++)
        {
            Transform point = spawnPoints[indices[i]];
            if (point == null) continue;

            Quaternion rot = point.rotation * Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
            PaperPickup paper = Instantiate(paperPrefab, point.position, rot);
            paper.gameObject.SetActive(true);
            spawned.Add(paper);
        }

        Total = spawned.Count;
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