
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class WirePuzzleRandomizer : MonoBehaviour
{
    private const int N = 6;

    [Header("Wire 01-06")]
    [SerializeField] private Transform[] startAnchors = new Transform[6];
    [SerializeField] private VerletWire[] wires = new VerletWire[6];
    [SerializeField] private WirePlugDrag[] plugs = new WirePlugDrag[6];

    [Header("Sockets A-F")]
    [SerializeField] private WireSocket[] sockets = new WireSocket[6];

    [Header("Diagram")]
    [SerializeField] private TMP_Text diagramText;

    [Header("Length Settings")]
    [SerializeField] private float maximumLength = 0.5f;
    [SerializeField] private float minimumExtra = 0.004f;
    [SerializeField] private float reachTolerance = 0.001f;

    [Header("Generation")]
    [SerializeField] private int maxAttempts = 500;

    private readonly float[,] distances = new float[N, N];
    private readonly List<int[]> possibleAssignments = new List<int[]>();

    private void Start()
    {
        Generate();
    }

    private bool CanReach(int wire, int socket, float[] lengths)
    {
        return distances[wire, socket] <=
               lengths[wire] + reachTolerance;
    }

    private void CollectAssignments(int wire, int[] current, bool[] used)
    {
        if (wire == N)
        {
            possibleAssignments.Add((int[])current.Clone());
            return;
        }

        for (int socket = 0; socket < N; socket++)
        {
            if (used[socket]) continue;

            if (distances[wire, socket] + minimumExtra > maximumLength)
                continue;

            used[socket] = true;
            current[wire] = socket;

            CollectAssignments(wire + 1, current, used);

            used[socket] = false;
        }
    }

    // Перевіряємо всі можливі відповіді гравця:
    // довжини + рівно 2 неправильні записи в схемі.
    private int CountSolutions(int[] shown, float[] lengths)
    {
        int count = 0;
        float safetyMargin = 0.0054f;

        foreach (int[] candidate in possibleAssignments)
        {
            int mistakes = 0;
            bool reachable = true;

            for (int wire = 0; wire < N; wire++)
            {
                if (distances[wire, candidate[wire]] >
                    lengths[wire] + reachTolerance + safetyMargin)
                {
                    reachable = false;
                    break;
                }

                if (candidate[wire] != shown[wire])
                    mistakes++;
            }

            if (reachable && mistakes == 2)
            {
                count++;

                if (count > 1)
                    return count;
            }
        }

        return count;
    }

    private bool ValidateReferences()
    {
        if (startAnchors.Length != N || wires.Length != N ||
            plugs.Length != N || sockets.Length != N)
        {
            Debug.LogError("[WirePuzzle] All arrays must contain 6 elements.");
            return false;
        }

        for (int i = 0; i < N; i++)
        {
            if (startAnchors[i] == null || wires[i] == null ||
                plugs[i] == null || sockets[i] == null)
            {
                Debug.LogError("[WirePuzzle] Missing reference at index " + i);
                return false;
            }
        }

        return true;
    }

    private void Generate()
    {
        if (!ValidateReferences()) return;

        possibleAssignments.Clear();

        // Реальні відстані з Unity.
        for (int w = 0; w < N; w++)
        {
            for (int s = 0; s < N; s++)
            {
                distances[w, s] = Vector3.Distance(
                    startAnchors[w].position,
                    sockets[s].ConnectionPosition
                );
            }
        }

        CollectAssignments(0, new int[N], new bool[N]);

        if (possibleAssignments.Count == 0)
        {
            Debug.LogError("[WirePuzzle] No reachable configurations.");
            return;
        }

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            int[] correct = possibleAssignments[
                Random.Range(0, possibleAssignments.Count)
            ];

            // Skip the known problematic Wire 01 -> Socket F solution.
            // Keep all assignments in CountSolutions to preserve uniqueness.
            if (correct[0] == 5)
                continue;

            // Випадкові довжини: частіше короткі,
            // інколи довгі, аж до 0.5.
            float[] lengths = new float[N];

            for (int w = 0; w < N; w++)
            {
                float minLength =
                    distances[w, correct[w]] + minimumExtra;

                float shortLimit = Mathf.Min(
                    maximumLength, minLength + 0.012f
                );

                lengths[w] = Random.value < 0.65f
                    ? Random.Range(minLength, shortLimit)
                    : Random.Range(minLength, maximumLength);
            }

            // Вибираємо дві випадкові обманки.
            int a = Random.Range(0, N);
            int b = (a + Random.Range(1, N)) % N;

            // Беремо дві різні букви
            // тільки з чотирьох правильних рядків.
            List<int> correctRows = new List<int>();

            for (int i = 0; i < N; i++)
                if (i != a && i != b)
                    correctRows.Add(i);

            int sourceAIndex = Random.Range(0, correctRows.Count);
            int sourceBIndex = (
                sourceAIndex + Random.Range(1, correctRows.Count)
            ) % correctRows.Count;

            int[] shown = (int[])correct.Clone();

            shown[a] = correct[correctRows[sourceAIndex]];
            shown[b] = correct[correctRows[sourceBIndex]];

            // Одна обманка недосяжна,
            // друга досяжна, але неправильна.
            bool aReach = CanReach(a, shown[a], lengths);
            bool bReach = CanReach(b, shown[b], lengths);

            if (aReach == bReach)
                continue;

            // Головна умова: тільки ОДНЕ рішення.
            if (CountSolutions(shown, lengths) != 1)
                continue;

            // Застосовуємо правильні підключення.
            for (int w = 0; w < N; w++)
            {
                sockets[correct[w]].SetCorrectWireId(w);

                wires[w].SetMaxWireLength(lengths[w]);
                plugs[w].SetMaxReach(lengths[w]);
            }

            // Створюємо текст без позначок обманок.
            string text = "";
            string answer = "";

            for (int w = 0; w < N; w++)
            {
                char shownLetter = (char)('A' + shown[w]);
                char correctLetter = (char)('A' + correct[w]);

                text += $"{w + 1:00}  -  {shownLetter}\n";
                answer += $"{w + 1:00}-{correctLetter} ";
            }

            if (diagramText != null)
                diagramText.text = text;

            Debug.Log("[WirePuzzle] Correct: " + answer);
            Debug.Log(
                $"[WirePuzzle] Fake lines: {a + 1:00}, {b + 1:00}"
            );
            Debug.Log("[WirePuzzle] Puzzle generated!");

            return;
        }

        Debug.LogError(
            "[WirePuzzle] Could not generate a unique puzzle. " +
            "Check positions or increase Max Attempts."
        );
    }

    [ContextMenu("DEBUG / Generate New Puzzle")]
    public void GenerateNewPuzzle()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("Run Play Mode first.");
            return;
        }

        WirePuzzleController controller =
            GetComponent<WirePuzzleController>();

        if (controller != null)
            controller.ResetPuzzle();

        Generate();
    }
}
