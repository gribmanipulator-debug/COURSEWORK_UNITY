using UnityEngine;
using UnityEngine.Events;

// Facade for the game. No dependency on inventory, camera movement or power systems.
public class RepairPanelController : MonoBehaviour
{
    [Header("Panel references")]
    [SerializeField] private GeneratorPuzzle generatorPuzzle;
    [SerializeField] private WirePuzzleController wirePuzzle;
    [SerializeField] private WirePuzzleRandomizer wireRandomizer;
    [SerializeField] private RepairPanelLever lever;
    [SerializeField] private RepairPanelInput panelInput;
    [SerializeField] private RepairPanelCover leftDoor;

    [Header("Integration events")]
    [SerializeField] private UnityEvent onReady = new UnityEvent();
    [SerializeField] private UnityEvent onNotReady = new UnityEvent();
    [SerializeField] private UnityEvent onStarted = new UnityEvent();
    [SerializeField] private UnityEvent onStopped = new UnityEvent();
    [SerializeField] private UnityEvent onRepairReset = new UnityEvent();

    public bool ButtonsSolved => generatorPuzzle != null && generatorPuzzle.IsSolved;
    public bool WiresSolved => wirePuzzle != null && wirePuzzle.IsSolved;
    public bool IsReady => ButtonsSolved && WiresSolved;
    public bool IsRunning => lever != null && lever.IsStarted;
    public bool IsStarting => lever != null && lever.IsStarting;
    public bool InteractionEnabled => panelInput != null && panelInput.InteractionEnabled;
    private bool wasReady;
    private bool wasRunning;

    private void Awake()
    {
        if (panelInput == null) panelInput = GetComponent<RepairPanelInput>();
        if (generatorPuzzle == null) generatorPuzzle = GetComponentInChildren<GeneratorPuzzle>(true);
        if (wirePuzzle == null) wirePuzzle = GetComponentInChildren<WirePuzzleController>(true);
        if (wireRandomizer == null) wireRandomizer = GetComponentInChildren<WirePuzzleRandomizer>(true);
        if (lever == null) lever = GetComponentInChildren<RepairPanelLever>(true);
        if (generatorPuzzle == null || wirePuzzle == null || lever == null || panelInput == null)
            Debug.LogWarning("[RepairPanel] Assign all panel controller references.", this);
    }

    private void LateUpdate()
    {
        // If an external system resets a puzzle, don't leave a running lever behind.
        if (IsRunning && !IsReady) lever.StopGenerator();
        PublishState();
    }

    private void PublishState()
    {
        bool ready = IsReady;
        bool running = IsRunning;
        bool readyChanged = ready != wasReady;
        bool runningChanged = running != wasRunning;
        wasReady = ready;
        wasRunning = running;
        if (readyChanged)
        {
            if (ready) onReady.Invoke();
            else onNotReady.Invoke();
        }
        if (runningChanged)
        {
            if (running) onStarted.Invoke();
            else onStopped.Invoke();
        }
    }

    // Normal startup: both puzzles must be solved, even when called externally.
    public void StartGenerator()
    {
        if (lever != null && IsReady) lever.PullLever();
    }

    [ContextMenu("DEBUG / Stop Generator")]
    public void StopGenerator()
    {
        if (lever != null) lever.StopGenerator();
        PublishState();
    }

    [ContextMenu("DEBUG / Reset Repair")]

    // Starts a fresh repair, not a retry of the same combination.
    // Keeps the current physical positions of doors and covers.
    public void ResetRepair()
    {
        if (!Application.isPlaying || generatorPuzzle == null || wirePuzzle == null || wireRandomizer == null) return;
        StopGenerator();
        generatorPuzzle.GenerateNewPuzzle();
        generatorPuzzle.SetCoverOpen(leftDoor == null || leftDoor.IsOpen);
        wireRandomizer.GenerateNewPuzzle();
        PublishState();
        onRepairReset.Invoke();
    }

    public void SetInteractionEnabled(bool enabled)
    {
        if (panelInput != null) panelInput.SetInteractionEnabled(enabled);
        if (wirePuzzle != null) wirePuzzle.SetInteractionEnabled(enabled);
        if (!enabled)
            foreach (WirePlugDrag plug in GetComponentsInChildren<WirePlugDrag>(true))
                plug.CancelActiveDrag();
    }

    public void SetScrewdriverAvailable(bool available)
    {
        if (panelInput != null) panelInput.SetScrewdriverAvailable(available);
    }

    public void SetRequireScrewdriver(bool required)
    {
        if (panelInput != null) panelInput.SetRequireScrewdriver(required);
    }

    // Changes raycast camera only, never moves or locks the player camera.
    public void SetInteractionCamera(Camera cameraToUse)
    {
        if (panelInput != null) panelInput.SetInteractionCamera(cameraToUse);
        foreach (WirePlugDrag plug in GetComponentsInChildren<WirePlugDrag>(true))
            plug.SetPuzzleCamera(cameraToUse);
    }
}
