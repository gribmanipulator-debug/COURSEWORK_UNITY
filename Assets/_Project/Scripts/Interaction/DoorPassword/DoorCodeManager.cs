using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

public class DoorCodeManager : MonoBehaviour
{
    public static DoorCodeManager Instance { get; private set; }

    // Без голосних, L, Q, Y: випадкові слова не складаються, схожі літери не плутаються
    public const string Alphabet = "BCDFGHJKMNPRSTVWXZ";

    [Serializable]
    public struct DoorCodeSetting
    {
        public string doorId;
        [Range(3, 4)] public int length;
        [Tooltip("Лише для тестування: якщо заповнено, код статичний. Допустимі 3-4 літери з Alphabet (наприклад KDM). Для випадкового коду залиш порожнім")]
        public string fixedCode;
    }

    [Header("Двері")]
    [SerializeField] private DoorCodeSetting[] doors;

    [Header("Генерація")]
    [Tooltip("Нові літери при кожному запуску гри. Вимкни, щоб код залежав лише від Base Seed")]
    [SerializeField] private bool randomizeEachLaunch = true;
    [Tooltip("Використовується, коли Randomize Each Launch вимкнено")]
    [SerializeField] private int baseSeed = 1984;
    [SerializeField] private int startShift = 1;

    [Header("Тестування")]
    [SerializeField] private bool debugLogCodes = true;

    public event Action OnCodesChanged;
    public event Action<string> OnCodeRevealed;   // для екрана дешифратора

    public int CurrentShift { get; private set; }
    public int SessionSeed { get; private set; }

    private readonly Dictionary<string, string> codes = new();
    private readonly HashSet<string> revealed = new();
    private static readonly Regex Placeholder = new(@"\{code:(\w+)\}");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;
    // Коди генеруються один раз за гру в Awake. Це лише передає номер зміни
    public void SetCurrentShift(int shiftIndex) => CurrentShift = shiftIndex;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (RunState.HasSession)
        {
            // повторний запуск зміни: ті самі паролі й ті самі розшифровані двері
            SessionSeed = RunState.SessionSeed;
            GenerateForShift(RunState.CodesShiftIndex);
            foreach (string id in RunState.Revealed) revealed.Add(id);
        }
        else
        {
            SessionSeed = randomizeEachLaunch ? Environment.TickCount : baseSeed;
            GenerateForShift(startShift);
            RunState.BeginSession(SessionSeed, startShift);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---------- Генерація ----------

    // Викликати на початку кожної зміни
    public void GenerateForShift(int shiftIndex)
    {
        CurrentShift = shiftIndex;

        var rng = new System.Random(unchecked(SessionSeed * 31 + shiftIndex));
        codes.Clear();
        revealed.Clear();

        if (doors == null) doors = Array.Empty<DoorCodeSetting>();

        // Спершу статичні коди, щоб випадкові не збіглися з ними
        var used = new HashSet<string>();
        foreach (DoorCodeSetting d in doors)
        {
            if (string.IsNullOrWhiteSpace(d.doorId)) continue;

            if (TryNormalizeFixed(d.fixedCode, out string fixedCode))
            {
                codes[d.doorId] = fixedCode;
                used.Add(fixedCode);
            }
            else if (!string.IsNullOrWhiteSpace(d.fixedCode))
            {
                Debug.LogWarning(
                    $"[Codes] '{d.doorId}': Fixed Code '{d.fixedCode}' ігнорується. " +
                    $"Дозволені 3-4 літери з набору {Alphabet}. Генерується випадковий код.");
            }
        }

        foreach (DoorCodeSetting d in doors)
        {
            if (string.IsNullOrWhiteSpace(d.doorId)) continue;
            if (codes.ContainsKey(d.doorId)) continue;

            int len = Mathf.Clamp(d.length, 3, 4);
            string code = null;

            // Різні двері не повинні мати однаковий код
            for (int attempt = 0; attempt < 50; attempt++)
            {
                code = RandomCode(rng, len);
                if (!used.Contains(code)) break;
            }

            used.Add(code);
            codes[d.doorId] = code;
        }

        if (debugLogCodes)
        {
            foreach (var kv in codes)
                Debug.Log($"[Codes] {kv.Key}: {kv.Value} -> {ToAscii(kv.Value)}");
        }

        OnCodesChanged?.Invoke();
    }

    private static string RandomCode(System.Random rng, int length)
    {
        var sb = new StringBuilder(length);
        for (int i = 0; i < length; i++) sb.Append(Alphabet[rng.Next(Alphabet.Length)]);
        return sb.ToString();
    }

    private static bool TryNormalizeFixed(string raw, out string result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        string s = raw.Trim().ToUpperInvariant();
        if (s.Length < 3 || s.Length > 4) return false;

        foreach (char c in s)
        {
            if (Alphabet.IndexOf(c) < 0) return false;
        }

        result = s;
        return true;
    }

    // ---------- ASCII (для клавіатури броньованих дверей) ----------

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

    // Підставляє {code:DoorId} у тексті листа
    public string Resolve(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;

        return Placeholder.Replace(text, m =>
            codes.TryGetValue(m.Groups[1].Value, out string c)
                ? $"<mspace=0.7em><color=#7CFF6B>{c}</color></mspace>"
                : m.Value);
    }

    // ---------- Для екрана дешифратора ----------

    public bool TryGetCode(string doorId, out string code) =>
        codes.TryGetValue(doorId, out code);

    public bool IsRevealed(string doorId) => revealed.Contains(doorId);

    public bool TryGetRevealedCode(string doorId, out string code)
    {
        code = null;
        return revealed.Contains(doorId) && codes.TryGetValue(doorId, out code);
    }

    // Викликає термінал, коли сигнал синхронізовано
    public void Reveal(string doorId)
    {
        if (!codes.ContainsKey(doorId) || !revealed.Add(doorId)) return;
        RunState.Revealed.Add(doorId);
        OnCodeRevealed?.Invoke(doorId);
    }

    // ---------- Для тестування ----------

    public IEnumerable<string> DebugLines()
    {
        foreach (var kv in codes) yield return $"{kv.Key}: {kv.Value} -> {ToAscii(kv.Value)}";
    }

    [ContextMenu("Test: нові коди зараз")]
    private void TestRegenerateNow()
    {
        if (!Application.isPlaying) return;

        SessionSeed = Environment.TickCount;
        GenerateForShift(CurrentShift);
    }
}