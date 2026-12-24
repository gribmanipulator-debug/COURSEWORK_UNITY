using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum ShiftPhase { Idle, Running, Finished }

// На Managers у Hub. Починає зміни, скидає все потрібне, веде стрес від роботи й подій,
// вирішує, коли відкрити звіт, звіряє звіт із журналом і влаштовує зрив, коли стрес доходить до кінця.
public class ShiftManager : MonoBehaviour
{
    public static ShiftManager Instance { get; private set; }

    // Індекс чекбокса «зустріч з оком-ангелом» у звіті: не впливає на правильність звіту
    private const int AngelToggleIndex = 5;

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

    [Header("Звіт: ключ ShiftLog для кожного з 6 чекбоксів (за порядком у терміналі)")]
    [Tooltip("Чекбокс відмічений у правильному звіті тоді й лише тоді, коли ключ є в журналі. Останній (ангел) лише фіксується")]
    [SerializeField]
    private string[] reportKeys =
    {
        "door",                // 0 розблокування дверей
        "event:resolved",      // 1 усунення аномальної події
        "recovery:Dreamcore",  // 2 відновлення стресу в Дрімкорі
        "visit:Street",        // 3 візит у Місто
        "clean",               // 4 чистота
        "angel"                // 5 зустріч з оком-ангелом
    };

    [Header("Початок зміни")]
    [Tooltip("Необов'язково: порожній об'єкт біля столу. Гравець ставиться сюди, коли керування вільне")]
    [SerializeField] private Transform deskSpawn;
    [Tooltip("Яка частка стресу лишається на новій зміні (0 = скинути повністю)")]
    [SerializeField, Range(0f, 1f)] private float stressCarryOver = 0.3f;
    [SerializeField] private float reportCheckInterval = 0.25f;
    [Tooltip("Скільки неправильних звітів за одну зміну призводять до звільнення (третьої кінцівки)")]
    [SerializeField, Min(1)] private int maxWrongReportsPerShift = 3;

    [Header("Зрив: стрес дійшов до кінця, зміна починається заново")]
    [Tooltip("Рівень стресу, з якого починається відлік зриву")]
    [SerializeField, Range(0.5f, 1f)] private float breakdownThreshold = 0.99f;
    [Tooltip("Скільки секунд стрес має триматися на максимумі, щоб стався зрив. Це шанс встигнути в Дрімкор")]
    [SerializeField] private float breakdownHoldSeconds = 4f;
    [Tooltip("Стрес на початку повторної спроби")]
    [SerializeField, Range(0f, 1f)] private float stressAfterBreakdown = 0.2f;
    [SerializeField] private float fadeOutSeconds = 2f;
    [SerializeField] private float messageSeconds = 2.5f;
    [SerializeField] private float fadeInSeconds = 2f;
    [TextArea(2, 4)]
    [SerializeField] private string breakdownMessage = "СТРЕС КРИТИЧНИЙ.\nОПЕРАТОР ВТРАТИВ ПРИТОМНІСТЬ.\nЗМІНА ПОЧИНАЄТЬСЯ ЗАНОВО.";

    [Header("Тестування")]
    [Tooltip("Для ПКМ-меню 'Debug: почати зміну' у Play Mode")]
    [SerializeField] private int debugShift = 2;

    public event Action<int> OnShiftBegan;
    public event Action<int> OnShiftFinished;
    public event Action OnAllShiftsFinished;
    public event Action OnFiredEnding;
    public event Action<bool> OnReportAvailabilityChanged;

    public int CurrentShift { get; private set; }
    public ShiftDefinition Current { get; private set; }
    public ShiftPhase Phase { get; private set; } = ShiftPhase.Idle;
    public bool ReportAvailable { get; private set; }
    public string ReportBlockReason { get; private set; } = "";
    public int ShiftCount => shifts != null ? shifts.Length : 0;
    public int WrongReportAttempts => wrongReportAttempts;
    public int MaxWrongReportsPerShift => maxWrongReportsPerShift;

    // Скільки разів гравець заперечив справжній контакт з ангелом (для кінцівки). Переживає повторний запуск зміни
    public int AngelHelpCount => RunState.AngelHelpCount;
    public bool AngelHelped => RunState.AngelHelpCount > 0;

    private int sessionSeed;
    private float nextCheck;
    private bool pendingAngelHelp;
    private Coroutine placeAtDeskCoroutine;
    private bool pendingAngelReported;
    private bool breakingDown;
    private float breakdownTimer;
    private int wrongReportAttempts;
    private Vector3 initialPlayerPosition;
    private Quaternion initialPlayerRotation;
    private bool hasInitialPlayerSpawn;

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
        CurrentShift = RunState.Restarting
            ? RunState.ResumeShift
            : Mathf.Clamp(startShift, 1, Mathf.Max(ShiftCount, 1));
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

    private void Start()
    {
        CacheInitialPlayerSpawn();

        bool restarting = RunState.Restarting;
        BeginShift(restarting ? RunState.ResumeShift : startShift);

        if (restarting) StartCoroutine(AfterRestartRoutine());
    }

    private void CacheInitialPlayerSpawn()
    {
        if (hasInitialPlayerSpawn) return;
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) return;

        initialPlayerPosition = player.transform.position;
        initialPlayerRotation = player.transform.rotation;
        hasInitialPlayerSpawn = true;
    }

    private void Update()
    {
        if (Phase != ShiftPhase.Running || breakingDown) return;

        ApplyStressOverTime();
        CheckBreakdown();

        if (Time.time < nextCheck) return;
        nextCheck = Time.time + reportCheckInterval;
        EvaluateReport();
    }

    public bool IsDoorOpen(string doorId) => Current == null || Current.IsDoorOpen(doorId);

    // Сектор, який гравець обрав стрілками у звіті. -1 в асеті зміни = не перевіряти
    public bool IsReportSectorCorrect(int selectedSector) =>
        Current == null || Current.reportSectorIndex < 0 || selectedSector == Current.reportSectorIndex;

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
        pendingAngelHelp = false;
        pendingAngelReported = false;
        breakdownTimer = 0f;
        wrongReportAttempts = 0;
        SetReportAvailable(false, "ЗАВДАННЯ НЕ ВИКОНАНО");

        int seed = unchecked(sessionSeed * 31 + shift * 7919);

        // Паролі генеруються один раз за гру (DoorCodeManager.Awake). Тут лише передаємо номер зміни
        if (DoorCodeManager.Instance != null) DoorCodeManager.Instance.SetCurrentShift(shift);

        if (log != null) log.Begin(shift);
        if (BucketContents.Instance != null) BucketContents.Instance.Clear();
        if (paperSpawner != null) paperSpawner.Scatter(seed, def.paperCount);
        if (puddleSpawner != null) puddleSpawner.Scatter(seed + 1, def.puddleCount);
        if (scheduler != null) scheduler.BeginShift(def); // його OnShiftReset вмикає світло

        PlayerStress stress = PlayerStress.Instance;
        if (stress != null) stress.SetStress(stress.currentStress * stressCarryOver);

        if (tasks != null) tasks.Begin(def);

        if (MainTerminalUI.Instance != null) MainTerminalUI.Instance.SetShift(shift);

        if (placeAtDeskCoroutine != null) StopCoroutine(placeAtDeskCoroutine);
        placeAtDeskCoroutine = StartCoroutine(PlaceAtDesk());
        OnShiftBegan?.Invoke(shift);
    }

    // Викликає термінал після підтвердження правильного звіту. false = гра закінчилась
    public bool FinishShiftAndAdvance()
    {
        if (Phase != ShiftPhase.Running || !ReportAvailable)
        {
            Debug.LogWarning("[ShiftManager] Повторний або передчасний виклик завершення зміни проігноровано.", this);
            return false;
        }

        if (pendingAngelHelp)
        {
            RunState.AngelHelpCount++;
            pendingAngelHelp = false;
            Debug.Log($"[ShiftManager] Гравець заперечив контакт з ангелом. AngelHelpCount = {RunState.AngelHelpCount}", this);
        }

        if (pendingAngelReported)
        {
            RunState.AngelReported = true;
            pendingAngelReported = false;
            Debug.Log("[ShiftManager] Гравець відмітив ангела у звіті.", this);
        }

        OnShiftFinished?.Invoke(CurrentShift);

        if (WorkstationChair.Instance != null)
            WorkstationChair.Instance.ForceStandUpImmediate();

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

    // Фіксує хибну відправку звіту. Повертає true, якщо ліміт вичерпано.
    public bool RegisterWrongReport()
    {
        if (Phase != ShiftPhase.Running) return false;

        wrongReportAttempts++;
        if (wrongReportAttempts < maxWrongReportsPerShift)
            return false;

        Phase = ShiftPhase.Finished;
        if (scheduler != null) scheduler.StopAll();
        return true;
    }

    // Викликається після затримки показу помилки звіту, щоб вийти з терміналу й запустити 3-тю кінцівку.
    public void CompleteFiredEnding()
    {
        SetReportAvailable(false, "ЗВІЛЬНЕНО");

        if (WorkstationChair.Instance != null)
            WorkstationChair.Instance.ForceStandUpImmediate();

        OnFiredEnding?.Invoke();
    }

    // Звіряє чекбокси звіту із ShiftLog. Звіт правильний, якщо відмічено рівно те, що сталося.
    // Чекбокс ангела не впливає на правильність: його стан лише запам'ятовується.
    public bool TryValidateReport(bool[] checkedTasks, out bool valid)
    {
        valid = false;
        pendingAngelHelp = false;
        pendingAngelReported = false;

        if (log == null || checkedTasks == null || reportKeys == null) return false;

        valid = true;
        for (int i = 0; i < checkedTasks.Length; i++)
        {
            string key = i < reportKeys.Length ? reportKeys[i] : null;
            bool happened = !string.IsNullOrWhiteSpace(key) && log.Has(key.Trim());

            if (i == AngelToggleIndex)
            {
                pendingAngelHelp = happened && !checkedTasks[i];
                pendingAngelReported = checkedTasks[i];
                continue;
            }

            if (checkedTasks[i] != happened) valid = false;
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

        // На зміні 3 вкладка звіту доступна одразу після виконання завдань і подій,
        // навіть якщо двері ще не зачинені (але попередження в завданнях лишається).
        bool allowReport = reason == null ||
            (CurrentShift == 3 && reason == "ЗАЧИНІТЬ УСІ ДВЕРІ (ВЕНТИЛЬ НА 0)");

        SetReportAvailable(allowReport, reason ?? "");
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

    // ---- Зрив ----

    // Відлік іде, поки стрес на максимумі; якщо гравець вчасно знизив його, відлік повільно спадає
    private void CheckBreakdown()
    {
        PlayerStress stress = PlayerStress.Instance;
        if (stress == null) return;

        if (stress.currentStress >= breakdownThreshold)
            breakdownTimer += Time.deltaTime;
        else
            breakdownTimer = Mathf.Max(0f, breakdownTimer - Time.deltaTime * 2f);

        if (breakdownTimer >= breakdownHoldSeconds) StartCoroutine(BreakdownRoutine());
    }

    // Екран гасне, гравець бачить повідомлення, потім Hub завантажується заново (Single).
    // Це гарантовано закриває всі двері, виміри, сеанси клавіатури/терміналу й предмети в руках.
    private IEnumerator BreakdownRoutine()
    {
        breakingDown = true;

        ShiftTransitionUI ui = ShiftTransitionUI.Instance;
        if (ui != null)
        {
            ui.PlayAndHold(breakdownMessage);
            while (ui.IsPlaying) yield return null;
        }
        else if (PlayerControlLock.Instance != null)
        {
            PlayerControlLock.Instance.Lock(this, false);
        }

        RunState.Restarting = true;
        RunState.ResumeShift = CurrentShift;
        DimensionObjectState.Clear();
        // Сигнал, який треба було розшифрувати на проваленій зміні, розшифровується заново
        if (Current != null && Current.tasks != null)
        {
            foreach (ShiftTask t in Current.tasks)
            {
                if (t != null && t.type == ShiftTaskType.DecodeSignal && !string.IsNullOrEmpty(t.doorId))
                    RunState.Revealed.Remove(t.doorId);
            }
        }
        SceneManager.LoadScene(gameObject.scene.name, LoadSceneMode.Single);
    }

    private IEnumerator AfterRestartRoutine()
    {
        PlayerStress stress = PlayerStress.Instance;
        if (stress != null) stress.SetStress(stressAfterBreakdown);

        ShiftTransitionUI ui = ShiftTransitionUI.Instance;
        if (ui != null)
        {
            ui.PlayFromBlack($"ЗМІНА {CurrentShift}\nПОВТОРНИЙ ЗАПУСК");
            while (ui.IsPlaying) yield return null;
        }

        RunState.Restarting = false;
    }

    public void CancelPlaceAtDesk()
    {
        if (placeAtDeskCoroutine != null)
        {
            StopCoroutine(placeAtDeskCoroutine);
            placeAtDeskCoroutine = null;
        }
    }

    private IEnumerator PlaceAtDesk()
    {
        CacheInitialPlayerSpawn();
        if (!hasInitialPlayerSpawn && deskSpawn == null)
        {
            placeAtDeskCoroutine = null;
            yield break;
        }

        float waited = 0f;
        while (PlayerControlLock.Instance != null && PlayerControlLock.Instance.IsLocked && waited < 10f)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
        {
            placeAtDeskCoroutine = null;
            yield break;
        }

        Vector3 targetPos = hasInitialPlayerSpawn ? initialPlayerPosition : deskSpawn.position;
        Quaternion targetRot = hasInitialPlayerSpawn ? initialPlayerRotation : deskSpawn.rotation;

        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.SetPositionAndRotation(targetPos, targetRot);
        if (cc != null) cc.enabled = true;
        placeAtDeskCoroutine = null;
    }

    private void HandleEventActive(GameEventDefinition def)
    {
        if (log != null) log.Record("event:" + def.eventId);

        if (Current != null && PlayerStress.Instance != null)
            PlayerStress.Instance.AddStress(Current.eventAppearStress);
    }

    private void HandleEventResolved(GameEventDefinition def)
    {
        if (log == null) return;
        log.Record("event:" + def.eventId + ":resolved");
        log.Record("event:resolved"); // загальний ключ для звіту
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

    [ContextMenu("Debug: виконати всі завдання зміни")]
    public void DebugCompleteAllShiftTasks()
    {
        if (!Application.isPlaying) return;

        if (scheduler != null) scheduler.ForceFinishAllForDebug();
        if (tasks != null) tasks.CompleteAllForDebug();
        EvaluateReport();
        Debug.Log($"[ShiftManager] Усі завдання зміни {CurrentShift} виконано (ReportAvailable = {ReportAvailable}).", this);
    }

    [ContextMenu("Debug: закрити всі події")]
    private void DebugResolveAll()
    {
        if (!Application.isPlaying || scheduler == null) return;
        Debug.Log($"[ShiftManager] Закрито подій: {scheduler.ForceResolveAll()}", this);
    }

    [ContextMenu("Debug: стрес на максимум (перевірка зриву)")]
    private void DebugMaxStress()
    {
        if (Application.isPlaying && PlayerStress.Instance != null) PlayerStress.Instance.SetStress(1f);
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