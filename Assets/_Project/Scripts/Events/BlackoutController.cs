using UnityEngine;

// Слухає EventScheduler і керує світлом, живленням моніторів і темрявою Hub під час події blackout.
// Виселенням гравця з моніторів займаються самі монітори (MonitorUIController і WorkstationChair
// слухають MonitorPowerGate).
public class BlackoutController : MonoBehaviour
{
    [SerializeField] private EventScheduler scheduler;
    [SerializeField] private string eventId = "blackout";
    [SerializeField] private LightGroup[] lightGroups;

    private void OnEnable()
    {
        if (scheduler == null)
        {
            Debug.LogError("[Blackout] Не призначено Scheduler.", this);
            return;
        }

        scheduler.OnEventWarningStarted += HandleWarning;
        scheduler.OnEventBecameActive += HandleActive;
        scheduler.OnEventResolved += HandleResolved;
        scheduler.OnShiftReset += HandleShiftReset;
    }

    private void OnDisable()
    {
        if (scheduler != null)
        {
            scheduler.OnEventWarningStarted -= HandleWarning;
            scheduler.OnEventBecameActive -= HandleActive;
            scheduler.OnEventResolved -= HandleResolved;
            scheduler.OnShiftReset -= HandleShiftReset;
        }

        SetPower(true);
    }

    private void HandleWarning(GameEventDefinition def)
    {
        if (def.eventId != eventId) return;
        foreach (LightGroup group in lightGroups) group.StartFlicker(def.warningDuration);
    }

    private void HandleActive(GameEventDefinition def)
    {
        if (def.eventId != eventId) return;
        BlackOut();
    }

    private void HandleResolved(GameEventDefinition def)
    {
        if (def.eventId != eventId) return;
        PowerBack();
    }

    // Початок нової зміни (або кінець гри): світло й монітори завжди повертаються
    private void HandleShiftReset() => PowerBack();

    private void BlackOut()
    {
        foreach (LightGroup group in lightGroups) group.TurnOff();
        SetPower(false);
    }

    private void PowerBack()
    {
        foreach (LightGroup group in lightGroups) group.TurnOn();
        SetPower(true);
    }

    // true = живлення є
    private static void SetPower(bool on)
    {
        MonitorPowerGate.Set(!on);

        if (AtmosphereController.Instance != null)
            AtmosphereController.Instance.SetHubBlackout(!on);
    }

    [ContextMenu("Test: 1. Warning (блимання)")]
    private void TestWarning() { foreach (LightGroup g in lightGroups) g.StartFlicker(10f); }

    [ContextMenu("Test: 2. Blackout (вимкнути)")]
    private void TestBlackout() { BlackOut(); }

    [ContextMenu("Test: 3. Restore (увімкнути)")]
    private void TestRestore() { PowerBack(); }
}