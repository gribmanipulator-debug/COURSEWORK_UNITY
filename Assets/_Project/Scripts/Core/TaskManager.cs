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

    private bool papersDone;
    private bool puddlesDone;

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

    public string GetTaskDisplayName(int index)
    {
        if (shift == null || shift.tasks == null || index < 0 || index >= shift.tasks.Length)
            return "Завдання";

        ShiftTask t = shift.tasks[index];
        if (t == null) return "Завдання";

        string door = DoorTitle(t.doorId);
        switch (t.type)
        {
            case ShiftTaskType.CollectPapers:     return "Зібрати папери";
            case ShiftTaskType.MopPuddles:        return "Витерти калюжі";
            case ShiftTaskType.Cleanliness:       return "Порядок наведено";
            case ShiftTaskType.DecodeSignal:      return string.IsNullOrEmpty(door) ? "Сигнал розшифровано" : $"Сигнал розшифровано ({door})";
            case ShiftTaskType.UnlockDoor:        return string.IsNullOrEmpty(door) ? "Двері розблоковано" : $"Двері розблоковано ({door})";
            case ShiftTaskType.EnterRecoveryZone: return string.IsNullOrEmpty(door) ? "Стрес відновлено" : $"Стрес відновлено ({door})";
            case ShiftTaskType.ResolveAllEvents:  return "Усі події закрито";
            default:                              return "Завдання";
        }
    }

    private static string DoorTitle(string doorId)
    {
        if (string.IsNullOrWhiteSpace(doorId)) return "";
        if (string.Equals(doorId, "Dreamcore", StringComparison.OrdinalIgnoreCase)) return "Коридори";
        if (string.Equals(doorId, "Windmills", StringComparison.OrdinalIgnoreCase)) return "Вітряки";
        if (string.Equals(doorId, "Street", StringComparison.OrdinalIgnoreCase)) return "Місто";
        if (string.Equals(doorId, "Secret", StringComparison.OrdinalIgnoreCase)) return "Секретна";
        return doorId;
    }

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
        if (scheduler != null) scheduler.OnEventResolved += HandleEventResolved;

        ArmoredDoorController.OnDoorUnlocked += HandleDoorUnlocked;
        StressRecoveryZone.OnAnyPlayerEntered += HandleRecoveryEntered;
        HookCodes();
    }

    private void OnDisable()
    {
        if (paperSpawner != null) paperSpawner.OnAllCollected -= HandlePapers;
        if (puddleSpawner != null) puddleSpawner.OnAllCleaned -= HandlePuddles;
        if (scheduler != null) scheduler.OnEventResolved -= HandleEventResolved;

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

    // DoorCodeManager.Instance ���� �'������� ����� �� OnEnable, ���� ������� �����
    private void HookCodes()
    {
        if (codesHooked || DoorCodeManager.Instance == null) return;
        DoorCodeManager.Instance.OnCodeRevealed += HandleCodeRevealed;
        codesHooked = true;
    }

    // ������� ShiftManager ϲ��� ����, �� �������� � EventScheduler ��� ����������
    public void Begin(ShiftDefinition def)
    {
        HookCodes();

        shift = def;
        done = new bool[def != null && def.tasks != null ? def.tasks.Length : 0];
        papersDone = false; puddlesDone = false;

        MainTerminalUI terminal = MainTerminalUI.Instance;
        if (terminal != null) terminal.ResetTasks();

        // ���� ��������� ����� �� �������, �������� �� ������� ��������� ����
        if (paperSpawner != null && paperSpawner.Total == 0) HandlePapers();
        if (puddleSpawner != null && puddleSpawner.Total == 0) HandlePuddles();
        EvaluateEvents();
    }

    // ������� ������� �� � UpdateTasksUI: ��� �� �������� ����, ����� ���� �� �� ��� ��������.
    // �����, �� ������� ���� �� �����������, ���������.
    public void ApplyToTerminal(MainTerminalUI terminal)
    {
        if (applying || shift == null || shift.tasks == null || terminal == null || terminal.tasksList == null) return;

        applying = true;
        try
        {
            int rows = terminal.tasksList.Count;
            var used = new bool[rows];

            for (int i = 0; i < shift.tasks.Length; i++)
            {
                ShiftTask t = shift.tasks[i];
                if (t == null || t.terminalIndex < 0 || t.terminalIndex >= rows) continue;
                used[t.terminalIndex] = true;
            }

            for (int r = 0; r < rows; r++)
            {
                TaskItemUI item = terminal.tasksList[r];
                if (item != null && item.gameObject.activeSelf != used[r]) item.gameObject.SetActive(used[r]);
            }

            for (int i = 0; i < done.Length && i < shift.tasks.Length; i++)
            {
                if (!done[i]) continue;

                int idx = shift.tasks[i].terminalIndex;
                if (idx < 0 || idx >= rows) continue;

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
        papersDone = true;
        Record("papers");
        CompleteWhere(ShiftTaskType.CollectPapers, null);
        CheckCleanliness();
    }

    private void HandlePuddles()
    {
        puddlesDone = true;
        Record("puddles");
        CompleteWhere(ShiftTaskType.MopPuddles, null);
        CheckCleanliness();
    }

    private void CheckCleanliness()
    {
        if (!papersDone || !puddlesDone) return;
        Record("clean");
        CompleteWhere(ShiftTaskType.Cleanliness, null);
    }

    private void HandleCodeRevealed(string doorId)
    {
        Record("signal:" + doorId);
        CompleteWhere(ShiftTaskType.DecodeSignal, doorId);
    }

    private void HandleDoorUnlocked(string doorId)
    {
        Record("door");
        Record("door:" + doorId);
        CompleteWhere(ShiftTaskType.UnlockDoor, doorId);
    }

    private void HandleRecoveryEntered(string locationId)
    {
        Record("recovery");
        if (!string.IsNullOrEmpty(locationId)) Record("recovery:" + locationId);
        CompleteWhere(ShiftTaskType.EnterRecoveryZone, string.IsNullOrEmpty(locationId) ? null : locationId);
    }

    private void HandleEventResolved(GameEventDefinition _) => EvaluateEvents();

    private void EvaluateEvents()
    {
        if (scheduler != null && scheduler.QuotaFinished)
            CompleteWhere(ShiftTaskType.ResolveAllEvents, null);
    }

    private static void Record(string key)
    {
        if (ShiftLog.Instance != null) ShiftLog.Instance.Record(key);
    }

    // id == null ��� ������� doorId � ������� ������ �����-����
    private void CompleteWhere(ShiftTaskType type, string id)
    {
        if (shift == null || shift.tasks == null) return;

        for (int i = 0; i < shift.tasks.Length && i < done.Length; i++)
        {
            ShiftTask t = shift.tasks[i];
            if (done[i] || t == null || t.type != type) continue;

            if (id != null && !string.IsNullOrEmpty(t.doorId) &&
                !string.Equals(t.doorId, id, StringComparison.OrdinalIgnoreCase))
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

    [ContextMenu("Debug: закрити всі завдання")]
    public void CompleteAllForDebug()
    {
        if (!Application.isPlaying || shift == null || shift.tasks == null) return;

        for (int i = 0; i < shift.tasks.Length && i < done.Length; i++)
        {
            if (done[i]) continue;

            ShiftTask t = shift.tasks[i];
            if (t != null) RecordTaskLogForDebug(t);
            Complete(i);
        }
    }

    private void RecordTaskLogForDebug(ShiftTask t)
    {
        switch (t.type)
        {
            case ShiftTaskType.CollectPapers:
                papersDone = true;
                Record("papers");
                break;
            case ShiftTaskType.MopPuddles:
                puddlesDone = true;
                Record("puddles");
                break;
            case ShiftTaskType.Cleanliness:
                papersDone = true;
                puddlesDone = true;
                Record("papers");
                Record("puddles");
                Record("clean");
                break;
            case ShiftTaskType.DecodeSignal:
                Record("signal:" + t.doorId);
                break;
            case ShiftTaskType.UnlockDoor:
                Record("door");
                Record("door:" + t.doorId);
                break;
            case ShiftTaskType.EnterRecoveryZone:
                Record("recovery");
                if (!string.IsNullOrEmpty(t.doorId)) Record("recovery:" + t.doorId);
                break;
            case ShiftTaskType.ResolveAllEvents:
                Record("event:resolved");
                break;
        }
    }
}