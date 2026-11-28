using System;
using UnityEngine;

public class TaskManager : MonoBehaviour
{
    public static TaskManager Instance { get; private set; }

    [SerializeField] private PaperSpawner paperSpawner;
    [SerializeField] private PuddleSpawner puddleSpawner;
    [SerializeField] private EventScheduler scheduler;

    public event Action<int> OnTaskCompleted;
    public event Action OnAllCompleted;

    private ShiftDefinition shift;
    private bool[] done = Array.Empty<bool>();
    private bool codesHooked;
    private bool applying;

    public int Count => done.Length;

    public int CompletedCount
    {
        get
        {
            int n = 0;
            foreach (bool d in done) if (d) n++;
            return n;
        }
    }

    public bool AllDone
    {
        get
        {
            foreach (bool d in done) if (!d) return false;
            return true;
        }
    }

    public bool IsDone(int index) => index >= 0 && index < done.Length && done[index];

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

    private void OnEnable()
    {
        if (paperSpawner != null) paperSpawner.OnAllCollected += HandlePapers;
        if (puddleSpawner != null) puddleSpawner.OnAllCleaned += HandlePuddles;
        if (scheduler != null)
        {
            scheduler.OnEventResolved += HandleEventEnded;
            scheduler.OnEventExpired += HandleEventEnded;
        }

        ArmoredDoorController.OnDoorUnlocked += HandleDoorUnlocked;
        StressRecoveryZone.OnAnyPlayerEntered += HandleRecoveryEntered;
        HookCodes();
    }

    private void OnDisable()
    {
        if (paperSpawner != null) paperSpawner.OnAllCollected -= HandlePapers;
        if (puddleSpawner != null) puddleSpawner.OnAllCleaned -= HandlePuddles;
        if (scheduler != null)
        {
            scheduler.OnEventResolved -= HandleEventEnded;
            scheduler.OnEventExpired -= HandleEventEnded;
        }

        ArmoredDoorController.OnDoorUnlocked -= HandleDoorUnlocked;
        StressRecoveryZone.OnAnyPlayerEntered -= HandleRecoveryEntered;

        if (codesHooked && DoorCodeManager.Instance != null)
            DoorCodeManager.Instance.OnCodeRevealed -= HandleCodeRevealed;
        codesHooked = false;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // DoorCodeManager.Instance може з'явитись пізніше за OnEnable, тому підписка ліниво
    private void HookCodes()
    {
        if (codesHooked || DoorCodeManager.Instance == null) return;
        DoorCodeManager.Instance.OnCodeRevealed += HandleCodeRevealed;
        codesHooked = true;
    }

    // Викликає ShiftManager ПІСЛЯ того, як спавнери й EventScheduler вже підготовлені
    public void Begin(ShiftDefinition def)
    {
        HookCodes();

        shift = def;
        done = new bool[def != null && def.tasks != null ? def.tasks.Length : 0];

        MainTerminalUI terminal = MainTerminalUI.Instance;
        if (terminal != null) terminal.ResetTasks();

        // Якщо розкидати нічого не вдалося, завдання не повинно блокувати зміну
        if (paperSpawner != null && paperSpawner.Total == 0) HandlePapers();
        if (puddleSpawner != null && puddleSpawner.Total == 0) HandlePuddles();
        EvaluateEvents();
    }

    // Терміналь викликає це в UpdateTasksUI: так він підхоплює стан, навіть якщо ще не був відкритий
    public void ApplyToTerminal(MainTerminalUI terminal)
    {
        if (applying || shift == null || shift.tasks == null || terminal == null || terminal.tasksList == null) return;

        applying = true;
        try
        {
            for (int i = 0; i < done.Length && i < shift.tasks.Length; i++)
            {
                if (!done[i]) continue;

                int idx = shift.tasks[i].terminalIndex;
                if (idx < 0 || idx >= terminal.tasksList.Count) continue;

                TaskItemUI item = terminal.tasksList[idx];
                if (item != null && !item.IsCompleted) item.SetCompleted(true);
            }
        }
        finally
        {
            applying = false;
        }
    }

    private void HandlePapers()
    {
        Record("papers");
        CompleteWhere(ShiftTaskType.CollectPapers, null);
    }

    private void HandlePuddles()
    {
        Record("puddles");
        CompleteWhere(ShiftTaskType.MopPuddles, null);
    }

    private void HandleCodeRevealed(string doorId)
    {
        Record("signal:" + doorId);
        CompleteWhere(ShiftTaskType.DecodeSignal, doorId);
    }

    private void HandleDoorUnlocked(string doorId)
    {
        Record("door:" + doorId);
        CompleteWhere(ShiftTaskType.UnlockDoor, doorId);
    }

    private void HandleRecoveryEntered()
    {
        Record("recovery");
        CompleteWhere(ShiftTaskType.EnterRecoveryZone, null);
    }

    private void HandleEventEnded(GameEventDefinition _) => EvaluateEvents();

    private void EvaluateEvents()
    {
        if (scheduler != null && scheduler.QuotaFinished)
            CompleteWhere(ShiftTaskType.ResolveAllEvents, null);
    }

    private static void Record(string key)
    {
        if (ShiftLog.Instance != null) ShiftLog.Instance.Record(key);
    }

    private void CompleteWhere(ShiftTaskType type, string doorId)
    {
        if (shift == null || shift.tasks == null) return;

        for (int i = 0; i < shift.tasks.Length && i < done.Length; i++)
        {
            ShiftTask t = shift.tasks[i];
            if (done[i] || t == null || t.type != type) continue;

            if (doorId != null && !string.Equals(t.doorId, doorId, StringComparison.OrdinalIgnoreCase))
                continue;

            Complete(i);
        }
    }

    private void Complete(int i)
    {
        done[i] = true;

        MainTerminalUI terminal = MainTerminalUI.Instance;
        if (terminal != null) terminal.CompleteTask(shift.tasks[i].terminalIndex);

        OnTaskCompleted?.Invoke(i);
        if (AllDone) OnAllCompleted?.Invoke();
    }
}