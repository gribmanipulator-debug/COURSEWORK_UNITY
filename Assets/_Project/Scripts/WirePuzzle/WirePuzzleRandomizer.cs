// Генерація схеми з двома помилками.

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

    [Header("Wire Labels (01-06)")]
    [SerializeField] private TMP_Text[] wireLabels = new TMP_Text[N];

    [Header("Length Settings")]
    [SerializeField] private float maximumLength = 0.5f;
    [SerializeField] private float minimumExtra = 0.004f;
    [SerializeField] private float reachTolerance = 0.001f;

    [Header("Generation")]
    [SerializeField] private int maxAttempts = 500;

    // Таблиця 6 × 6 зберігає відстань від початку кожного дроту до кожного роз’єму.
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

    // Рекурсивно призначаємо поточному дроту вільний досяжний роз’єм.
    private void CollectAssignments(int wire, int[] current, bool[] used)
    {
        if (wire == N)
        {
            // Усі шість призначено. Зберігаємо копію, бо масив current змінюватиметься далі.
            possibleAssignments.Add((int[])current.Clone());
            return;
        }

        for (int socket = 0; socket < N; socket++)
        {
            if (used[socket]) continue;

            // Відкидаємо пари, яким не вистачить навіть максимальної довжини із запасом.
            if (distances[wire, socket] + minimumExtra > maximumLength)
                continue;

            // Позначаємо роз’єм зайнятим і переходимо до наступного дроту.
            used[socket] = true;
            current[wire] = socket;

            CollectAssignments(wire + 1, current, used);

            // Після повернення з рекурсії звільняємо роз’єм для іншої гілки пошуку.
            used[socket] = false;
        }
    }

    // Рахуємо схеми, у яких вистачає довжини й рівно дві відповіді відрізняються від підказки.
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

                // Другого розв’язку достатньо, щоб відхилити неоднозначний варіант.
                if (count > 1)
                    return count;
            }
        }

        return count;
    }

    // Перевіряємо наявність шести елементів кожного типу перед обчисленнями.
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

        // Заповнюємо таблицю фактичними відстанями між точками у сцені.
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

        // Починаємо перебір із першого дроту. Усі роз’єми спочатку вільні.
        CollectAssignments(0, new int[N], new bool[N]);

        if (possibleAssignments.Count == 0)
        {
            Debug.LogError("[WirePuzzle] No reachable configurations.");
            return;
        }

        // Обмежуємо кількість спроб, щоб уникнути нескінченного пошуку.
        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            int[] correct = possibleAssignments[
                Random.Range(0, possibleAssignments.Count)
            ];

            // Не вибираємо зв’язок 01–F за основу, проте перевіряємо його серед альтернатив.
            if (correct[0] == 5)
                continue;

            // Підбираємо довжину із запасом до правильного роз’єму, частіше близьку до мінімальної.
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

            // Вибираємо два різні рядки, у яких змінимо літери.
            int a = Random.Range(0, N);
            int b = (a + Random.Range(1, N)) % N;

            List<int> correctRows = new List<int>();

            for (int i = 0; i < N; i++)
                if (i != a && i != b)
                    correctRows.Add(i);

            int sourceAIndex = Random.Range(0, correctRows.Count);
            int sourceBIndex = (
                sourceAIndex + Random.Range(1, correctRows.Count)
            ) % correctRows.Count;

            // Змінюємо лише копію схеми. Дві літери беремо з різних правильних рядків.
            int[] shown = (int[])correct.Clone();

            shown[a] = correct[correctRows[sourceAIndex]];
            shown[b] = correct[correctRows[sourceBIndex]];

            bool aReach = CanReach(a, shown[a], lengths);
            bool bReach = CanReach(b, shown[b], lengths);

            // Залишаємо пару, де один хибний роз’єм досяжний, а до другого дріт не дотягується.
            if (aReach == bReach)
                continue;

            // Приймаємо тільки схему з єдиним розв’язком за умовами перевірки.
            if (CountSolutions(shown, lengths) != 1)
                continue;

            // Правильні номери записуємо в роз’єми, а однакові межі довжини задаємо дроту й штекеру.
            for (int w = 0; w < N; w++)
            {
                sockets[correct[w]].SetCorrectWireId(w);

                wires[w].SetMaxWireLength(lengths[w]);
                plugs[w].SetMaxReach(lengths[w]);
            }

            // Для гравця беремо літери з підказки, для Console — справжні пари.
            string answer = "";

            for (int w = 0; w < N; w++)
            {
                char shownLetter = (char)('A' + shown[w]);
                char correctLetter = (char)('A' + correct[w]);

                // Індекс таблички збігається з індексом дроту в Start Anchors.
                if (w < wireLabels.Length && wireLabels[w] != null)
                    wireLabels[w].text = shownLetter.ToString();

                answer += $"{w + 1:00}-{correctLetter} ";
            }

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

    // Для нової задачі звільняємо підключення й повторюємо генерацію.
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
