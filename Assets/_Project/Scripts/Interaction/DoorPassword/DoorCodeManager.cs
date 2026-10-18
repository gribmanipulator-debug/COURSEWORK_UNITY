using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

public class DoorCodeManager : MonoBehaviour
{
    public static DoorCodeManager Instance { get; private set; }

    // Без голосних, Q, Y, L: випадкові слова не складаються, схожі літери не плутаються
    public const string Alphabet = "BCDFGHJKMNPRSTVWXZ";

    [Serializable]
    public struct DoorCodeSetting
    {
        public string doorId;
        [Range(3, 4)] public int length;
        [Tooltip("Якщо заповнено, код статичний (наприклад, для навчальної зміни)")]
        public string fixedCode;
    }

    [SerializeField] private DoorCodeSetting[] doors;
    [SerializeField] private int baseSeed = 1984;
    [SerializeField] private int startShift = 1;
    [SerializeField] private bool debugLogCodes = true;

    public event Action OnCodesChanged;
    public event Action<string> OnCodeRevealed;   // для екрана дешифратора

    private readonly Dictionary<string, string> codes = new();
    private readonly HashSet<string> revealed = new();
    private static readonly Regex Placeholder = new(@"\{code:(\w+)\}");

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        GenerateForShift(startShift);
    }

    // Викликати на початку кожної зміни
    public void GenerateForShift(int shiftIndex)
    {
        var rng = new System.Random(baseSeed * 31 + shiftIndex);
        codes.Clear();
        revealed.Clear();

        foreach (DoorCodeSetting d in doors)
        {
            if (!string.IsNullOrEmpty(d.fixedCode))
            {
                codes[d.doorId] = d.fixedCode.ToUpperInvariant();
                continue;
            }

            int len = Mathf.Clamp(d.length, 3, 4);
            var sb = new StringBuilder();
            for (int i = 0; i < len; i++) sb.Append(Alphabet[rng.Next(Alphabet.Length)]);
            codes[d.doorId] = sb.ToString();
        }

        if (debugLogCodes)
        {
            foreach (var kv in codes)
                Debug.Log($"[Codes] {kv.Key}: {kv.Value} -> {ToAscii(kv.Value)}");
        }

        OnCodesChanged?.Invoke();
    }

    // ---------- ASCII ----------

    public static string ToAscii(string code)
    {
        var sb = new StringBuilder();
        foreach (char c in code.ToUpperInvariant()) sb.Append((int)c);
        return sb.ToString();
    }

    public int GetAsciiLength(string doorId) =>
        codes.TryGetValue(doorId, out string c) ? c.Length * 2 : 6;

    public bool CheckAscii(string doorId, string digits) =>
        codes.TryGetValue(doorId, out string c) && ToAscii(c) == digits.Trim();

    // ---------- Літери (для звичайної клавіатури й листів) ----------

    public int GetLength(string doorId) =>
        codes.TryGetValue(doorId, out string c) ? c.Length : 3;

    public bool Check(string doorId, string input) =>
        codes.TryGetValue(doorId, out string c) &&
        string.Equals(c, input.Trim(), StringComparison.OrdinalIgnoreCase);

    public string Resolve(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;

        return Placeholder.Replace(text, m =>
            codes.TryGetValue(m.Groups[1].Value, out string c)
                ? $"<mspace=0.7em><color=#7CFF6B>{c}</color></mspace>"
                : m.Value);
    }

    // ---------- Для екрана дешифратора (UI-дизайнер підключить пізніше) ----------

    public bool IsRevealed(string doorId) => revealed.Contains(doorId);

    public bool TryGetRevealedCode(string doorId, out string code)
    {
        code = null;
        return revealed.Contains(doorId) && codes.TryGetValue(doorId, out code);
    }

    public void Reveal(string doorId)
    {
        if (!codes.ContainsKey(doorId) || !revealed.Add(doorId)) return;
        OnCodeRevealed?.Invoke(doorId);
    }

    // ---------- Для тестування ----------

    public IEnumerable<string> DebugLines()
    {
        foreach (var kv in codes) yield return $"{kv.Key}: {kv.Value} -> {ToAscii(kv.Value)}";
    }
}