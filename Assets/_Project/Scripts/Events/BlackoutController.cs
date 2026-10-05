using UnityEngine;

// Слухає EventScheduler (Крок 11) і керує світлом під час події «blackout»
public class BlackoutController : MonoBehaviour
{
    [SerializeField] private EventScheduler scheduler;
    [SerializeField] private string eventId = "blackout";
    [SerializeField] private LightGroup[] lightGroups;

    private void OnEnable()
    {
        scheduler.OnEventWarningStarted += HandleWarning;
        scheduler.OnEventBecameActive += HandleActive;
        scheduler.OnEventResolved += HandleResolved;
    }

    private void OnDisable()
    {
        scheduler.OnEventWarningStarted -= HandleWarning;
        scheduler.OnEventBecameActive -= HandleActive;
        scheduler.OnEventResolved -= HandleResolved;
    }

    private void HandleWarning(GameEventDefinition def)
    {
        if (def.eventId != eventId) return;
        foreach (LightGroup group in lightGroups) group.StartFlicker(def.warningDuration);
    }

    private void HandleActive(GameEventDefinition def)
    {
        if (def.eventId != eventId) return;
        foreach (LightGroup group in lightGroups) group.TurnOff();
    }

    private void HandleResolved(GameEventDefinition def)
    {
        if (def.eventId != eventId) return;
        foreach (LightGroup group in lightGroups) group.TurnOn();
    }

    // Швидкий тест без очікування таймерів: ПКМ на назві компонента в Inspector (у Play Mode)
    [ContextMenu("Test: 1. Warning (блимання)")]
    private void TestWarning() { foreach (LightGroup g in lightGroups) g.StartFlicker(10f); }

    [ContextMenu("Test: 2. Blackout (вимкнути)")]
    private void TestBlackout() { foreach (LightGroup g in lightGroups) g.TurnOff(); }

    [ContextMenu("Test: 3. Restore (увімкнути)")]
    private void TestRestore() { foreach (LightGroup g in lightGroups) g.TurnOn(); }
}