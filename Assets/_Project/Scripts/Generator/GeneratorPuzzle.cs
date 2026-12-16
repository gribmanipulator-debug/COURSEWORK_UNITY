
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

    private void OnEnable()
    {
        foreach (GeneratorButton button in buttons)
        {
            if (button != null)
                button.ButtonPressed += HandleButtonPressed;
        }
    }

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

        // Temporary: open the panel for testing.
        SetCoverOpen(coverOpenForTesting);
    }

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

        // Random number of working buttons: 6, 7 or 8.
        int activeCount = Random.Range(6, 9);

        // Shuffle button positions.
        int[] order = new int[TotalButtons];

        for (int i = 0; i < TotalButtons; i++)
            order[i] = i;

        for (int i = TotalButtons - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);

            int temp = order[i];
            order[i] = order[j];
            order[j] = temp;
        }

        // Select active buttons.
        for (int i = 0; i < activeCount; i++)
            activeButtons[order[i]] = true;

        // One random button starts green.
        int initialGreen = order[0];
        greenButtons[initialGreen] = true;
        initialGreenButton = initialGreen;

        // Choose two initially red buttons.
        int specialPosition = Random.Range(1, activeCount);
        int linkedPosition = Random.Range(1, activeCount - 1);

        if (linkedPosition >= specialPosition)
            linkedPosition++;

        specialButton = order[specialPosition];
        linkedButton = order[linkedPosition];

        maxMoves = activeCount - 2;
        movesLeft = maxMoves;

        isResetting = false;

        Debug.Log($"[Generator] Available moves: {maxMoves}");

        Debug.Log($"[Generator] Special button: Button_{specialButton + 1:00} " +
            $"-> Button_{linkedButton + 1:00}");

        // Apply generated states.
        for (int i = 0; i < TotalButtons; i++)
        {
            buttons[i].Configure(
                i,
                activeButtons[i],
                greenButtons[i]
            );
        }

        // New puzzles start with the cover closed.
        SetCoverOpen(false);

        Debug.Log("New generator puzzle: " + activeCount + " active buttons.");

        Debug.Log($"[Generator] Initial green: {buttons[initialGreen].name}");

        Debug.Log($"[Generator] Double button: {buttons[specialButton].name} " +
                  $"-> {buttons[linkedButton].name}");
    }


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

        // Toggle the selected button.
        ToggleButton(index);

        // The special button toggles another button too.
        if (index == specialButton)
        {
            ToggleButton(linkedButton);

            Debug.Log($"[Generator] Double toggle: " +
                      $"Button_{index + 1:00} -> Button_{linkedButton + 1:00}");
        }

        // Red feedback takes priority if either toggled button ends red.
        bool anyRed = !greenButtons[index] ||
                      (index == specialButton && !greenButtons[linkedButton]);
        AudioClip stateSound = anyRed ? buttonRedSound : buttonGreenSound;
        float stateVolume = anyRed ? buttonRedVolume : buttonGreenVolume;
        if (stateSound != null)
            PlaySound(stateSound, stateVolume);
        else
            PlaySound(buttonClickSound, buttonClickVolume);

        // One press always costs one move.
        movesLeft--;

        Debug.Log($"[Generator] Moves left: {movesLeft}");

        // Check success before checking for failure.
        CheckSolution();

        if (!isSolved && movesLeft <= 0)
        {
            isResetting = true;

            Debug.Log("[Generator] No moves left! Attempt failed.");

            // Wait one second before resetting the attempt.
            Invoke(nameof(ResetAttempt), 1f);
        }
    }


    private void ResetAttempt()
    {
        if (isSolved)
            return;

        // Restore the original button states.
        for (int i = 0; i < TotalButtons; i++)
        {
            greenButtons[i] =
                activeButtons[i] && i == initialGreenButton;

            buttons[i].SetGreen(greenButtons[i]);
        }

        // Restore available moves.
        movesLeft = maxMoves;

        isResetting = false;

        PlaySound(resetSound, resetVolume);
        Debug.Log($"[Generator] Attempt reset. Moves available: {movesLeft}");
    }

    private void ToggleButton(int index)
    {
        greenButtons[index] = !greenButtons[index];
        buttons[index].SetGreen(greenButtons[index]);
    }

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
