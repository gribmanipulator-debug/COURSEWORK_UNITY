using System.Collections.Generic;
using UnityEngine;

// Пам'ятає, що сталося за поточну зміну. Звіт у терміналі звіряється з цими ключами.
// Ключі: event:<id>, event:<id>:resolved, event:<id>:expired, papers, puddles,
// signal:<doorId>, door:<doorId>, recovery
public class ShiftLog : MonoBehaviour
{
    public static ShiftLog Instance { get; private set; }

    private readonly HashSet<string> flags = new();
    private readonly List<string> lines = new();

    public int Shift { get; private set; }
    public int Penalties { get; private set; }
    public IReadOnlyList<string> Lines => lines;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Begin(int shift)
    {
        Shift = shift;
        Penalties = 0;
        flags.Clear();
        lines.Clear();
    }

    public void Record(string key)
    {
        if (string.IsNullOrEmpty(key) || !flags.Add(key)) return;
        lines.Add($"[{Time.time:F0}s] {key}");
    }

    public bool Has(string key) => !string.IsNullOrEmpty(key) && flags.Contains(key);

    public void AddPenalty(string reason)
    {
        Penalties++;
        lines.Add($"[{Time.time:F0}s] ШТРАФ: {reason}");
    }

    [ContextMenu("Debug: показати журнал")]
    private void Dump()
    {
        Debug.Log($"[ShiftLog] Зміна {Shift}, штрафів: {Penalties}\n" + string.Join("\n", lines), this);
    }
}