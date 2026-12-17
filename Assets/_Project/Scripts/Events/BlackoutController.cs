using UnityEngine;
using UnityEngine.SceneManagement;

// Слухає EventScheduler і керує світлом, живленням моніторів, темрявою Hub
// та поломкою випадкового вітряка/генератора під час події blackout.
// Виселенням гравця з моніторів займаються самі монітори (MonitorUIController і WorkstationChair
// слухають MonitorPowerGate).
public class BlackoutController : MonoBehaviour
{
    public static BlackoutController Instance { get; private set; }

    [SerializeField] private EventScheduler scheduler;
    [SerializeField] private string eventId = "blackout";
    [SerializeField] private LightGroup[] lightGroups;

    [Header("Вітряки та генератори")]
    [SerializeField] private string windmillsSceneName = "Windmills";
    [SerializeField, Min(1)] private int windmillCount = 5;

    public bool IsBlackoutActive { get; private set; }
    public int BrokenWindmillIndex { get; private set; }

    private int lastBrokenWindmillIndex;
    private System.Random rng;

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
        rng = new System.Random(System.Guid.NewGuid().GetHashCode());
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;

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
        SceneManager.sceneLoaded -= HandleSceneLoaded;

        if (scheduler != null)
        {
            scheduler.OnEventWarningStarted -= HandleWarning;
            scheduler.OnEventBecameActive -= HandleActive;
            scheduler.OnEventResolved -= HandleResolved;
            scheduler.OnShiftReset -= HandleShiftReset;
        }

        IsBlackoutActive = false;
        BrokenWindmillIndex = 0;
        SetPower(true);
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (string.Equals(scene.name, windmillsSceneName, System.StringComparison.OrdinalIgnoreCase))
            SyncWindmillsScene();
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
        IsBlackoutActive = true;
        if (BrokenWindmillIndex <= 0)
            BrokenWindmillIndex = PickRandomWindmill();

        foreach (LightGroup group in lightGroups) group.TurnOff();
        SetPower(false);
        SyncWindmillsScene();
        Debug.Log($"[Blackout] Активовано: зламано Windmill_{BrokenWindmillIndex} / shield_electric ({BrokenWindmillIndex})", this);
    }

    private int PickRandomWindmill()
    {
        if (rng == null)
            rng = new System.Random(System.Guid.NewGuid().GetHashCode());

        int count = Mathf.Max(1, windmillCount);
        if (count == 1)
        {
            lastBrokenWindmillIndex = 1;
            return 1;
        }

        int picked;
        do
        {
            picked = rng.Next(1, count + 1);
        } while (picked == lastBrokenWindmillIndex);

        lastBrokenWindmillIndex = picked;
        return picked;
    }

    private void PowerBack()
    {
        IsBlackoutActive = false;
        BrokenWindmillIndex = 0;

        foreach (LightGroup group in lightGroups) group.TurnOn();
        SetPower(true);
        SyncWindmillsScene();
    }

    public bool IsGeneratorBroken(string generatorName)
    {
        return IsBlackoutActive &&
               BrokenWindmillIndex > 0 &&
               string.Equals(generatorName, $"shield_electric ({BrokenWindmillIndex})", System.StringComparison.Ordinal);
    }

    public void NotifyGeneratorRepaired(RepairPanelController panel)
    {
        if (!IsBlackoutActive || panel == null) return;
        if (!IsGeneratorBroken(panel.gameObject.name)) return;

        if (scheduler != null && scheduler.ResolveEvent(eventId))
            return;

        PowerBack();
    }

    public void SyncWindmillsScene()
    {
        Scene scene = SceneManager.GetSceneByName(windmillsSceneName);
        if (!scene.IsValid() || !scene.isLoaded) return;

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 1; i <= windmillCount; i++)
        {
            bool broken = IsBlackoutActive && BrokenWindmillIndex == i;

            Transform windmill = FindInRoots(roots, $"Windmill_{i}");
            if (windmill != null)
            {
                foreach (WindmillBlades blade in windmill.GetComponentsInChildren<WindmillBlades>(true))
                    blade.SetSpinning(!broken);
            }

            Transform generator = FindInRoots(roots, $"shield_electric ({i})");
            if (generator != null)
            {
                RepairPanelController panel = generator.GetComponent<RepairPanelController>();
                if (panel != null)
                    panel.SetBrokenForBlackout(broken);
            }
        }
    }

    private static Transform FindInRoots(GameObject[] roots, string targetName)
    {
        foreach (GameObject root in roots)
        {
            if (root == null) continue;
            if (root.name == targetName) return root.transform;

            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == targetName) return child;
            }
        }
        return null;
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