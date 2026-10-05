//Генератор псевдовипадкових подій - розподіляє події керовано (щоб не було однакових два рази підряд), але гравцеві здаватиметься випадковістю
//(ще не дороблено!!!)
//подія, яку довго не викликали, отримує коротший інтервал (з'являється частіше), а та що недавно була — довший (з'являється рідше)
//Перед подіями попередження (наприклад мигання світла)
//повинна чіплятися на об'єкт у сцені Hub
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

public class EventScheduler : MonoBehaviour
{
    [SerializeField] private List<GameEventDefinition> eventPool;

    private readonly List<GameEventDefinition> recentlyUsedOrder = new();

    private readonly Dictionary<string, RuntimeEventState> activeStates = new();
    private readonly Dictionary<string, float> nextTriggerTimers = new();

    public event Action<GameEventDefinition> OnEventWarningStarted;
    public event Action<GameEventDefinition> OnEventBecameActive;
    public event Action<GameEventDefinition> OnEventResolved;

    private void Start()
    {
        foreach (GameEventDefinition def in eventPool)
        {
            ScheduleNext(def);
            recentlyUsedOrder.Add(def);
        }
    }

    private void Update()
    {
        List<string> keys = new List<string>(nextTriggerTimers.Keys);
        foreach (string id in keys)
        {
            nextTriggerTimers[id] -= Time.deltaTime;

            GameEventDefinition def = eventPool.Find(e => e.eventId == id);
            if (def == null) continue;

            // Момент початку фази попередження
            if (nextTriggerTimers[id] <= def.warningDuration && !activeStates.ContainsKey(id))
            {
                RuntimeEventState state = new RuntimeEventState { definition = def, phase = EventPhase.Warning };
                activeStates[id] = state;
                OnEventWarningStarted?.Invoke(def);
            }

            // Момент, коли подія реально стається
            if (nextTriggerTimers[id] <= 0f && activeStates.TryGetValue(id, out RuntimeEventState st) && st.phase == EventPhase.Warning)
            {
                st.phase = EventPhase.Active;
                st.timer = def.resolutionWindow;
                OnEventBecameActive?.Invoke(def);
            }
        }
    }

    // Викликає дія гравця (наприклад полагодив вітряк)
    public void ResolveEvent(string eventId)
    {
        if (!activeStates.TryGetValue(eventId, out RuntimeEventState state)) return;

        activeStates.Remove(eventId);
        OnEventResolved?.Invoke(state.definition);

        ScheduleNext(state.definition);
    }

    private void ScheduleNext(GameEventDefinition def)
    {
        int recencyIndex = recentlyUsedOrder.IndexOf(def);
        float recencyFactor = recencyIndex >= 0 ? (float)recencyIndex / recentlyUsedOrder.Count : 1f;

        float interval = Mathf.Lerp(def.minInterval, def.maxInterval, 1f - recencyFactor);
        nextTriggerTimers[def.eventId] = interval;

        recentlyUsedOrder.Remove(def);
        recentlyUsedOrder.Add(def);
    }
}