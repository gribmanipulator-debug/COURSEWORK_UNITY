using System;
using System.Collections.Generic;
using UnityEngine;

public enum EventPhase { Idle, Warning, Active }

public class RuntimeEventState
{
    public GameEventDefinition definition;
    public EventPhase phase = EventPhase.Idle;
    public float timer;
}

// Запускає події за квотою зміни. Чіпляти на об'єкт у сцені Hub.
// Правила: квота на зміну, не більше maxConcurrentEvents одночасно, одна подія на локацію,
// прострочена подія гасне (OnEventExpired), запуск лише після BeginShift.
public class EventScheduler : MonoBehaviour
{
    private class Slot
    {
        public GameEventDefinition def;
        public int remaining;
        public bool armed;
        public bool first = true;
        public float timer; // секунд до початку фази попередження
    }

    public event Action<GameEventDefinition> OnEventWarningStarted;
    public event Action<GameEventDefinition> OnEventBecameActive;
    public event Action<GameEventDefinition> OnEventResolved;
    public event Action<GameEventDefinition> OnEventExpired;
    public event Action OnShiftReset;

    private readonly List<Slot> slots = new();
    private readonly Dictionary<string, RuntimeEventState> active = new();
    private readonly List<RuntimeEventState> buffer = new();

    private bool running;
    private int maxConcurrent = 1;
    private float startDelay;

    public int ActiveCount => active.Count;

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
                slots.Add(new Slot { def = q.definition, remaining = Mathf.Max(1, q.count) });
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

            s.timer -= Time.deltaTime;
            if (s.timer > 0f) continue;

            if (s.phase == EventPhase.Warning)
            {
                s.phase = EventPhase.Active;
                s.timer = Mathf.Max(s.definition.resolutionWindow, 1f);
                OnEventBecameActive?.Invoke(s.definition);
            }
            else
            {
                active.Remove(s.definition.eventId);
                OnEventExpired?.Invoke(s.definition);
            }
        }
    }

    private void TickSlots()
    {
        foreach (Slot slot in slots)
        {
            if (slot.remaining <= 0) continue;

            GameEventDefinition def = slot.def;
            if (active.ContainsKey(def.eventId)) continue; // та сама подія ще триває

            if (!slot.armed)
            {
                slot.armed = true;
                slot.timer = UnityEngine.Random.Range(def.minInterval, Mathf.Max(def.minInterval, def.maxInterval));
                if (slot.first) slot.timer += startDelay;
            }

            slot.timer -= Time.deltaTime;
            if (slot.timer > 0f || !CanStart(def)) continue; // якщо зайнято, чекаємо з таймером <= 0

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
}