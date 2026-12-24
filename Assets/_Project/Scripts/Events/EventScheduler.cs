using System;
using System.Collections.Generic;
using UnityEngine;

public enum EventPhase { Idle, Warning, Active }

public class RuntimeEventState
{
    public GameEventDefinition definition;
    public EventPhase phase = EventPhase.Idle;
    public float timer;     // Warning: секунд до початку події
    public float elapsed;   // Active: скільки секунд подія триває
    public bool overdue;    // Active довше за Resolution Window
}

// Запускає події за квотою зміни. Чіпляти на об'єкт у сцені Hub.
// Правила: квота на зміну, не більше maxConcurrentEvents одночасно, одна подія на локацію,
// подія може чекати на розшифрований сигнал (Requires Signal For у квоті зміни).
// Подія НЕ зникає сама: вона тримається, доки її не виправлять (ResolveEvent).
// Коли вона триває довше за Resolution Window, вона стає простроченою (OnEventOverdue).
public class EventScheduler : MonoBehaviour
{
    private class Slot
    {
        public GameEventDefinition def;
        public int remaining;
        public string requiresSignalFor;
        public bool armed;
        public bool first = true;
        public float timer; // секунд до початку фази попередження
    }

    public event Action<GameEventDefinition> OnEventWarningStarted;
    public event Action<GameEventDefinition> OnEventBecameActive;
    public event Action<GameEventDefinition> OnEventResolved;
    public event Action<GameEventDefinition> OnEventOverdue;
    public event Action OnShiftReset;

    private readonly List<Slot> slots = new();
    private readonly Dictionary<string, RuntimeEventState> active = new();
    private readonly List<RuntimeEventState> buffer = new();

    private bool running;
    private int maxConcurrent = 1;
    private float startDelay;

    public int ActiveCount => active.Count;

    // Для підрахунку стресу: foreach по цьому не створює сміття
    public Dictionary<string, RuntimeEventState>.ValueCollection ActiveStates => active.Values;

    // Усі події квоти вже стартували
    public bool QuotaExhausted
    {
        get
        {
            foreach (Slot s in slots)
                if (s.remaining > 0) return false;
            return true;
        }
    }

    // Квота вичерпана й жодна подія не триває
    public bool QuotaFinished => QuotaExhausted && active.Count == 0;

    public bool IsActive(string eventId) => active.ContainsKey(eventId);

    public bool IsLocationBusy(string locationId)
    {
        if (string.IsNullOrEmpty(locationId)) return false;

        foreach (RuntimeEventState s in active.Values)
            if (string.Equals(s.definition.locationId, locationId, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    public void BeginShift(ShiftDefinition shift)
    {
        Clear();

        maxConcurrent = shift != null ? Mathf.Max(1, shift.maxConcurrentEvents) : 1;
        startDelay = shift != null ? Mathf.Max(0f, shift.eventsStartDelay) : 0f;

        if (shift != null && shift.events != null)
        {
            foreach (ShiftEventQuota q in shift.events)
            {
                if (q == null || q.definition == null || string.IsNullOrWhiteSpace(q.definition.eventId)) continue;

                slots.Add(new Slot
                {
                    def = q.definition,
                    remaining = Mathf.Max(1, q.count),
                    requiresSignalFor = q.requiresSignalFor != null ? q.requiresSignalFor.Trim() : null
                });
            }
        }

        running = true;
        OnShiftReset?.Invoke();
    }

    public void StopAll()
    {
        running = false;
        Clear();
        OnShiftReset?.Invoke();
    }

    private void Clear()
    {
        slots.Clear();
        active.Clear();
    }

    public bool ResolveEvent(string eventId)
    {
        if (!active.TryGetValue(eventId, out RuntimeEventState state) || state.phase != EventPhase.Active)
            return false;

        active.Remove(eventId);
        OnEventResolved?.Invoke(state.definition);
        return true;
    }

    // Лише для тестування: закриває всі події, навіть ті, що ще в попередженні
    public int ForceResolveAll()
    {
        buffer.Clear();
        buffer.AddRange(active.Values);
        active.Clear();

        foreach (RuntimeEventState s in buffer) OnEventResolved?.Invoke(s.definition);
        return buffer.Count;
    }

    /// <summary>Лише для тестування: вичерпує квоту та закриває всі активні події.</summary>
    public void ForceFinishAllForDebug()
    {
        foreach (Slot s in slots) s.remaining = 0;
        ForceResolveAll();
    }

    private void Update()
    {
        if (!running) return;

        TickStates();
        TickSlots();
    }

    private void TickStates()
    {
        if (active.Count == 0) return;

        buffer.Clear();
        buffer.AddRange(active.Values);

        foreach (RuntimeEventState s in buffer)
        {
            // подію могли закрити обробником іншої події в цьому ж кадрі
            if (!active.TryGetValue(s.definition.eventId, out RuntimeEventState current) || current != s) continue;

            if (s.phase == EventPhase.Warning)
            {
                s.timer -= Time.deltaTime;
                if (s.timer > 0f) continue;

                s.phase = EventPhase.Active;
                s.elapsed = 0f;
                OnEventBecameActive?.Invoke(s.definition);
            }
            else
            {
                s.elapsed += Time.deltaTime;

                if (!s.overdue && s.elapsed >= Mathf.Max(s.definition.resolutionWindow, 1f))
                {
                    s.overdue = true;
                    OnEventOverdue?.Invoke(s.definition);
                }
            }
        }
    }

    // Умова сигналу виконана, якщо поле порожнє або код цих дверей уже розшифровано.
    // Розшифровані коди зберігаються на всю гру, тому перевіряємо саме DoorCodeManager.
    private static bool SignalReady(Slot slot)
    {
        if (string.IsNullOrEmpty(slot.requiresSignalFor)) return true;

        DoorCodeManager codes = DoorCodeManager.Instance;
        return codes != null && codes.IsRevealed(slot.requiresSignalFor);
    }

    private void TickSlots()
    {
        foreach (Slot slot in slots)
        {
            if (slot.remaining <= 0) continue;

            GameEventDefinition def = slot.def;
            if (active.ContainsKey(def.eventId)) continue; // та сама подія ще триває

            // Поки сигнал не розшифровано, таймер навіть не запускається
            if (!SignalReady(slot)) continue;

            if (!slot.armed)
            {
                slot.armed = true;
                slot.timer = UnityEngine.Random.Range(def.minInterval, Mathf.Max(def.minInterval, def.maxInterval));
                if (slot.first) slot.timer += startDelay;
            }

            slot.timer -= Time.deltaTime;
            if (slot.timer > 0f || !CanStart(def)) continue; // якщо зайнято, чекаємо з таймером ≤ 0

            StartWarning(slot);
        }
    }

    private bool CanStart(GameEventDefinition def) =>
        active.Count < maxConcurrent && !IsLocationBusy(def.locationId);

    private void StartWarning(Slot slot)
    {
        slot.remaining--;
        slot.armed = false;
        slot.first = false;

        var state = new RuntimeEventState
        {
            definition = slot.def,
            phase = EventPhase.Warning,
            timer = Mathf.Max(slot.def.warningDuration, 0f)
        };

        active[slot.def.eventId] = state;
        OnEventWarningStarted?.Invoke(slot.def);
    }

    // ПКМ на назві компонента в Play Mode: чому подія ще не почалась
    [ContextMenu("Debug: стан подій")]
    private void DebugState()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"running = {running}, активних подій = {active.Count}, макс. одночасно = {maxConcurrent}, слотів = {slots.Count}");

        foreach (Slot s in slots)
        {
            string need = string.IsNullOrEmpty(s.requiresSignalFor)
                ? "умови немає"
                : $"потрібен сигнал '{s.requiresSignalFor}': {(SignalReady(s) ? "розшифровано" : "ще НЕ розшифровано")}";

            sb.AppendLine($"  {s.def.eventId}: лишилось {s.remaining}, таймер {(s.armed ? s.timer.ToString("F0") + " с" : "не запущено")}, {need}, " +
                          $"локація '{s.def.locationId}' зайнята = {IsLocationBusy(s.def.locationId)}");
        }

        Debug.Log(sb.ToString(), this);
    }
}