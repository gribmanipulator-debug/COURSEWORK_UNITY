// Правила й ліміт ходів.

using UnityEngine;
using UnityEngine.Events;

public class GeneratorPuzzle : MonoBehaviour
{
    [Header("Buttons")]
    [SerializeField] private GeneratorButton[] buttons = new GeneratorButton[8];

    [Header("Testing")]
    [SerializeField] private bool coverOpenForTesting = true;

    [Header("Events")]
    [SerializeField] private UnityEvent onSolved = new UnityEvent();

    [Header("Sounds")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip buttonClickSound;
    [SerializeField] private AudioClip buttonGreenSound;
    [SerializeField] private AudioClip buttonRedSound;
    [SerializeField] private AudioClip resetSound;
    [SerializeField] private AudioClip solvedSound;

    [Header("Sound Volumes")]
    [SerializeField, Range(0f, 1f)] private float buttonClickVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float buttonGreenVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float buttonRedVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float resetVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float solvedVolume = 1f;

    private void Awake()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
    }

    private void PlaySound(AudioClip clip, float volume)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip, volume);
    }

    // Кожен індекс відповідає одній фізичній кнопці з восьми.
    private const int TotalButtons = 8;

    private bool[] activeButtons = new bool[TotalButtons];
    private bool[] greenButtons = new bool[TotalButtons];

    private int specialButton;
    private int linkedButton;

    private bool coverOpen;
    private bool isSolved;

    private int initialGreenButton;

    private int maxMoves;
    private int movesLeft;

    private bool isResetting;

    public bool IsSolved => isSolved;
    public int MovesLeft => movesLeft;
    public int MaxMoves => maxMoves;

    // Підписуємо один обробник на події натискання всіх кнопок.
    private void OnEnable()
    {
        foreach (GeneratorButton button in buttons)
        {
            if (button != null)
                button.ButtonPressed += HandleButtonPressed;
        }
    }

    // Відписуємось, щоб після повторного ввімкнення один клік не оброблявся кілька разів.
    private void OnDisable()
    {
        CancelInvoke(nameof(PlaySolvedSound));
        foreach (GeneratorButton button in buttons)
        {
            if (button != null)
                button.ButtonPressed -= HandleButtonPressed;
        }
    }

    private void Start()
    {
        GenerateNewPuzzle();

        SetCoverOpen(coverOpenForTesting);
    }

    // Перевіряємо посилання, скидаємо старі стани й створюємо нову комбінацію.
    public void GenerateNewPuzzle()
    {
        CancelInvoke(nameof(ResetAttempt));
        CancelInvoke(nameof(PlaySolvedSound));

        if (buttons == null || buttons.Length != TotalButtons)
        {
            Debug.LogError("GeneratorPuzzle requires exactly 8 buttons.");
            return;
        }

        for (int i = 0; i < TotalButtons; i++)
        {
            if (buttons[i] == null)
            {
                Debug.LogError("GeneratorPuzzle: Missing button " + i);
                return;
            }

            activeButtons[i] = false;
            greenButtons[i] = false;
        }

        isSolved = false;

        // Верхня межа для цілих виключена, тому отримуємо 6, 7 або 8.
        int activeCount = Random.Range(6, 9);

        int[] order = new int[TotalButtons];

        for (int i = 0; i < TotalButtons; i++)
            order[i] = i;

        // Алгоритм Фішера — Єйтса перемішує індекси без повторів.
        for (int i = TotalButtons - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);

            int temp = order[i];
            order[i] = order[j];
            order[j] = temp;
        }

        // Перші activeCount індексів стають активними, перший із них одразу зелений.
        for (int i = 0; i < activeCount; i++)
            activeButtons[order[i]] = true;

        int initialGreen = order[0];
        greenButtons[initialGreen] = true;
        initialGreenButton = initialGreen;

        // Вибираємо дві різні кнопки серед початково червоних, пропускаючи позицію 0.
        int specialPosition = Random.Range(1, activeCount);
        int linkedPosition = Random.Range(1, activeCount - 1);

        if (linkedPosition >= specialPosition)
            linkedPosition++;

        specialButton = order[specialPosition];
        linkedButton = order[linkedPosition];

        // Одна кнопка вже зелена, ще один хід заощаджуємо подвійним перемиканням.
        maxMoves = activeCount - 2;
        movesLeft = maxMoves;

        isResetting = false;

        Debug.Log($"[Generator] Available moves: {maxMoves}");

        Debug.Log($"[Generator] Special button: Button_{specialButton + 1:00} " +
            $"-> Button_{linkedButton + 1:00}");

        // Передаємо початкові стани окремим кнопкам.
        for (int i = 0; i < TotalButtons; i++)
        {
            buttons[i].Configure(
                i,
                activeButtons[i],
                greenButtons[i]
            );
        }

        SetCoverOpen(false);

        Debug.Log("New generator puzzle: " + activeCount + " active buttons.");

        Debug.Log($"[Generator] Initial green: {buttons[initialGreen].name}");

        Debug.Log($"[Generator] Double button: {buttons[specialButton].name} " +
                  $"-> {buttons[linkedButton].name}");
    }


    // Приймаємо індекс натиснутої кнопки та перевіряємо доступність ходу.
    private void HandleButtonPressed(int index)
    {
        Debug.Log($"[Generator] Button {index + 1} pressed. " +
                  $"Solved: {isSolved}, Cover open: {coverOpen}");

        if (isSolved || isResetting || !coverOpen)
            return;

        if (index < 0 || index >= TotalButtons)
            return;

        if (!activeButtons[index])
            return;

        // Змінюємо обрану кнопку, а для особливої ще й пов’язану з нею.
        ToggleButton(index);

        if (index == specialButton)
        {
            ToggleButton(linkedButton);

            Debug.Log($"[Generator] Double toggle: " +
                      $"Button_{index + 1:00} -> Button_{linkedButton + 1:00}");
        }

        // Якщо хоча б одна зі змінених кнопок стала червоною, обираємо відповідний звук.
        bool anyRed = !greenButtons[index] ||
                      (index == specialButton && !greenButtons[linkedButton]);
        AudioClip stateSound = anyRed ? buttonRedSound : buttonGreenSound;
        float stateVolume = anyRed ? buttonRedVolume : buttonGreenVolume;
        if (stateSound != null)
            PlaySound(stateSound, stateVolume);
        else
            PlaySound(buttonClickSound, buttonClickVolume);

        // Одне натискання витрачає рівно один хід, навіть за двох перемикань.
        movesLeft--;

        Debug.Log($"[Generator] Moves left: {movesLeft}");

        // Спочатку зараховуємо перемогу, щоб дозволити розв’язання останнім ходом.
        CheckSolution();

        if (!isSolved && movesLeft <= 0)
        {
            isResetting = true;

            Debug.Log("[Generator] No moves left! Attempt failed.");

            Invoke(nameof(ResetAttempt), 1f);
        }
    }


    // Відновлюємо ту саму комбінацію й ліміт ходів без нового жеребкування.
    private void ResetAttempt()
    {
        if (isSolved)
            return;

        for (int i = 0; i < TotalButtons; i++)
        {
            greenButtons[i] =
                activeButtons[i] && i == initialGreenButton;

            buttons[i].SetGreen(greenButtons[i]);
        }

        movesLeft = maxMoves;

        isResetting = false;

        PlaySound(resetSound, resetVolume);
        Debug.Log($"[Generator] Attempt reset. Moves available: {movesLeft}");
    }

    // Оператор ! змінює стан на протилежний. Після цього оновлюємо модель кнопки.
    private void ToggleButton(int index)
    {
        greenButtons[index] = !greenButtons[index];
        buttons[index].SetGreen(greenButtons[index]);
    }

    // Достатньо однієї активної червоної кнопки, щоб відкласти перемогу.
    private void CheckSolution()
    {
        for (int i = 0; i < TotalButtons; i++)
        {
            if (activeButtons[i] && !greenButtons[i])
                return;
        }

        isSolved = true;

        Invoke(nameof(PlaySolvedSound), 0.5f);
        Debug.Log("Generator puzzle SOLVED!");

        onSolved.Invoke();
    }

    private void PlaySolvedSound()
    {
        if (isSolved) PlaySound(solvedSound, solvedVolume);
    }

    // Передаємо стан доступу до панелі кожній кнопці.
    public void SetCoverOpen(bool open)
    {
        coverOpen = open;

        foreach (GeneratorButton button in buttons)
        {
            if (button != null)
                button.SetCoverOpen(open);
        }
    }

    public void SetIndicatorPreview(bool visible)
    {
        foreach (GeneratorButton button in buttons)
        {
            if (button != null)
                button.SetIndicatorPreview(visible);
        }
    }

    #if UNITY_EDITOR
    [ContextMenu("DEBUG / Generate New Puzzle")]
        private void DebugGenerateNewPuzzle()
        {
            bool wasOpen = coverOpen;
            GenerateNewPuzzle();
            SetCoverOpen(wasOpen);
        }
    #endif
}
