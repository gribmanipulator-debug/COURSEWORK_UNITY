using System;
using System.Collections;
using UnityEngine;

public enum ShiftPhase { Idle, Running, Finished }

// На Managers у Hub. Починає зміни, скидає все потрібне, веде стрес від роботи й подій,
// вирішує, коли відкрити звіт.
public class ShiftManager : MonoBehaviour
{
    public static ShiftManager Instance { get; private set; }

    [Tooltip("Елемент 0 = зміна 1, елемент 1 = зміна 2 тощо")]
    [SerializeField] private ShiftDefinition[] shifts;
    [Tooltip("З якої зміни починається гра. Змініть число, щоб одразу запустити потрібну зміну")]
    [SerializeField] private int startShift = 1;

    [Header("Системи")]
    [SerializeField] private EventScheduler scheduler;
    [SerializeField] private TaskManager tasks;
    [SerializeField] private ShiftLog log;
    [SerializeField] private PaperSpawner paperSpawner;
    [SerializeField] private PuddleSpawner puddleSpawner;

    [Header("Початок зміни")]
    [Tooltip("Необов'язково: порожній об'єкт біля столу. Гравець ставиться сюди, коли керування вільне")]
    [SerializeField] private Transform deskSpawn;
    [Tooltip("Яка частка стресу лишається на новій зміні (0 = скинути повністю)")]
    [SerializeField, Range(0f, 1f)] private float stressCarryOver = 0.4f;
    [SerializeField] private float reportCheckInterval = 0.25f;

    [Header("Тестування")]
    [Tooltip("Для ПКМ-меню 'Debug: почати зміну' у Play Mode")]
    [SerializeField] private int debugShift = 2;

    public event Action<int> OnShiftBegan;
    public event Action<int> OnShiftFinished;
    public event Action OnAllShiftsFinished;
    public event Action<bool> OnReportAvailabilityChanged;

    public int CurrentShift { get; private set; }
    public ShiftDefinition Current { get; private set; }
    public ShiftPhase Phase { get; private set; } = ShiftPhase.Idle;
    public bool ReportAvailable { get; private set; }
    public string ReportBlockReason { get; private set; } = "";
    public int ShiftCount => shifts != null ? shifts.Length : 0;

    private int sessionSeed;
    private float nextCheck;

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
        sessionSeed = Environment.TickCount;
        CurrentShift = Mathf.Clamp(startShift, 1, Mathf.Max(ShiftCount, 1));
    }

    private void OnEnable()
    {
        PaperPickup.OnCollected += HandlePaperCollected;

        if (scheduler == null) return;
        scheduler.OnEventBecameActive += HandleEventActive;
        scheduler.OnEventResolved += HandleEventResolved;
        scheduler.OnEventOverdue += HandleEventOverdue;
    }

    private void OnDisable()
    {
        PaperPickup.OnCollected -= HandlePaperCollected;

        if (scheduler == null) return;
        scheduler.OnEventBecameActive -= HandleEventActive;
        scheduler.OnEventResolved -= HandleEventResolved;
        scheduler.OnEventOverdue -= HandleEventOverdue;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start() => BeginShift(startShift);

    private void Update()
    {
        if (Phase != ShiftPhase.Running) return;

        ApplyStressOverTime();

        if (Time.time < nextCheck) return;
        nextCheck = Time.time + reportCheckInterval;
        EvaluateReport();
    }

    public bool IsDoorOpen(string doorId) => Current == null || Current.IsDoorOpen(doorId);

    public void BeginShift(int shift)
    {
        if (shifts == null || shifts.Length == 0)
        {
            Debug.LogError("[ShiftManager] Заповни масив Shifts.", this);
            return;
        }

        shift = Mathf.Clamp(shift, 1, shifts.Length);
        ShiftDefinition def = shifts[shift - 1];
        if (def == null)
        {
            Debug.LogError($"[ShiftManager] Елемент {shift - 1} масиву Shifts порожній.", this);
            return;
        }

        CurrentShift = shift;
        Current = def;
        Phase = ShiftPhase.Running;
        SetReportAvailable(false, "ЗАВДАННЯ НЕ ВИКОНАНО");

        int seed = unchecked(sessionSeed * 31 + shift * 7919);

        if (DoorCodeManager.Instance != null) DoorCodeManager.Instance.GenerateForShift(shift);
        if (log != null) log.Begin(shift);
        if (BucketContents.Instance != null) BucketContents.Instance.Clear();
        if (paperSpawner != null) paperSpawner.Scatter(seed, def.paperCount);
        if (puddleSpawner != null) puddleSpawner.Scatter(seed + 1, def.puddleCount);
        if (scheduler != null) scheduler.BeginShift(def); // його OnShiftReset вмикає світло

        PlayerStress stress = PlayerStress.Instance;
        if (stress != null) stress.SetStress(stress.currentStress * stressCarryOver);

        if (tasks != null) tasks.Begin(def);

        if (MainTerminalUI.Instance != null) MainTerminalUI.Instance.SetShift(shift);

        StartCoroutine(PlaceAtDesk());
        OnShiftBegan?.Invoke(shift);
    }

    // Викликає термінал після підтвердження правильного звіту. false = гра закінчилась
    public bool FinishShiftAndAdvance()
    {
        if (Phase != ShiftPhase.Running) return false;

        OnShiftFinished?.Invoke(CurrentShift);

        if (CurrentShift >= ShiftCount)
        {
            Phase = ShiftPhase.Finished;
            if (scheduler != null) scheduler.StopAll();
            SetReportAvailable(false, "ЗМІНИ ЗАВЕРШЕНО");
            OnAllShiftsFinished?.Invoke();
            return false;
        }

        BeginShift(CurrentShift + 1);
        return true;
    }

    // Звіряє перемикачі звіту із ShiftLog. false = ключі не задані, термінал використає свою стару перевірку
    public bool TryValidateReport(bool[] checkedTasks, out bool valid)
    {
        valid = false;

        string[] keys = Current != null ? Current.reportKeys : null;
        if (keys == null || log == null || checkedTasks == null) return false;

        bool anyKey = false;
        foreach (string k in keys)
            if (!string.IsNullOrWhiteSpace(k)) { anyKey = true; break; }
        if (!anyKey) return false;

        valid = true;
        for (int i = 0; i < checkedTasks.Length; i++)
        {
            string key = i < keys.Length ? keys[i] : null;
            bool expected = !string.IsNullOrWhiteSpace(key) && log.Has(key.Trim());
            if (checkedTasks[i] != expected) valid = false;
        }

        return true;
    }

    private void EvaluateReport()
    {
        string reason = null;

        if (tasks != null && !tasks.AllDone) reason = "НЕ ВСІ ЗАВДАННЯ ВИКОНАНО";
        else if (scheduler != null && !scheduler.QuotaExhausted) reason = "ОЧІКУЮТЬСЯ ПОДІЇ ЗМІНИ";
        else if (scheduler != null && scheduler.ActiveCount > 0) reason = "АНОМАЛІЮ НЕ УСУНЕНО";
        else if (ArmoredDoorController.AnyDoorOpen) reason = "ЗАЧИНІТЬ УСІ ДВЕРІ (ВЕНТИЛЬ НА 0)";

        SetReportAvailable(reason == null, reason ?? "");
    }

    private void SetReportAvailable(bool available, string reason)
    {
        ReportBlockReason = reason;
        if (ReportAvailable == available) return;

        ReportAvailable = available;
        OnReportAvailabilityChanged?.Invoke(available);
    }

    // Стрес росте від прибирання й від незакритих подій
    private void ApplyStressOverTime()
    {
        PlayerStress stress = PlayerStress.Instance;
        if (stress == null || Current == null) return;

        float dt = Time.deltaTime;
        float add = 0f;

        if (MopTool.Instance != null && MopTool.Instance.IsMopping)
            add += Current.moppingStressPerSecond * dt;

        if (scheduler != null)
        {
            foreach (RuntimeEventState s in scheduler.ActiveStates)
            {
                if (s.phase != EventPhase.Active) continue;

                float over = Mathf.Max(0f, s.elapsed - s.definition.resolutionWindow);
                float k = Mathf.Clamp01(over / Mathf.Max(Current.overdueRampSeconds, 1f));
                float mult = Mathf.Lerp(1f, Current.overdueStressMultiplier, k);
                add += Current.eventStressPerSecond * mult * dt;
            }
        }

        if (add > 0f) stress.AddStress(add);
    }

    private void HandlePaperCollected(PaperPickup _)
    {
        if (Phase != ShiftPhase.Running || Current == null || PlayerStress.Instance == null) return;
        PlayerStress.Instance.AddStress(Current.paperStress);
    }

    private IEnumerator PlaceAtDesk()
    {
        if (deskSpawn == null) yield break;

        float waited = 0f;
        while (PlayerControlLock.Instance != null && PlayerControlLock.Instance.IsLocked && waited < 10f)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) yield break;

        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.SetPositionAndRotation(deskSpawn.position, deskSpawn.rotation);
        if (cc != null) cc.enabled = true;
    }

    private void HandleEventActive(GameEventDefinition def)
    {
        if (log != null) log.Record("event:" + def.eventId);

        if (Current != null && PlayerStress.Instance != null)
            PlayerStress.Instance.AddStress(Current.eventAppearStress);
    }

    private void HandleEventResolved(GameEventDefinition def)
    {
        if (log != null) log.Record("event:" + def.eventId + ":resolved");
    }

    private void HandleEventOverdue(GameEventDefinition def)
    {
        if (log == null) return;
        log.Record("event:" + def.eventId + ":overdue");
        log.AddPenalty("подію " + def.eventId + " не виправили вчасно");
    }

    // ---- Тестування (ПКМ на назві компонента в Inspector, у Play Mode) ----

    [ContextMenu("Debug: почати зміну (поле Debug Shift)")]
    private void DebugBeginShift()
    {
        if (Application.isPlaying) BeginShift(debugShift);
    }

    [ContextMenu("Debug: закрити всі події")]
    private void DebugResolveAll()
    {
        if (!Application.isPlaying || scheduler == null) return;
        Debug.Log($"[ShiftManager] Закрито подій: {scheduler.ForceResolveAll()}", this);
    }

    [ContextMenu("Debug: чому звіт заблоковано")]
    private void DebugDiagnoseReport()
    {
        if (!Application.isPlaying) return;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Зміна {CurrentShift}, фаза {Phase}, ReportAvailable = {ReportAvailable}, причина: '{ReportBlockReason}'");

        if (tasks != null)
        {
            sb.AppendLine($"Завдання: {tasks.CompletedCount}/{tasks.Count}");
            for (int i = 0; i < tasks.Count; i++)
            {
                ShiftTask t = Current != null && Current.tasks != null && i < Current.tasks.Length ? Current.tasks[i] : null;
                sb.AppendLine($"  [{i}] {(t != null ? t.type + " " + t.doorId : "?")}: {(tasks.IsDone(i) ? "ГОТОВО" : "НЕ ГОТОВО")}");
            }
        }

        if (scheduler != null)
            sb.AppendLine($"Квота вичерпана: {scheduler.QuotaExhausted}, активних подій: {scheduler.ActiveCount}");

        sb.AppendLine($"Якісь двері відчинені (вентиль не на 0): {ArmoredDoorController.AnyDoorOpen}");
        Debug.Log(sb.ToString(), this);
    }
}