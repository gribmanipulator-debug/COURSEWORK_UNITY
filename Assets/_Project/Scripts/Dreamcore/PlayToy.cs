using UnityEngine;

[RequireComponent(typeof(CarryableItem))]
public class PlayToy : MonoBehaviour
{
    // Спільний бюджет нагород на всі іграшки
    public static float MaxBudget = 0.2f;
    public static float BudgetRegenPerSecond = 0.004f;

    private static float budget = 0.2f;
    private static float lastBudgetTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        budget = MaxBudget;
        lastBudgetTime = 0f;
    }

    public static void Relieve(float amount)
    {
        PlayerStress stress = PlayerStress.Instance;
        if (stress == null || amount <= 0f) return;

        budget = Mathf.Min(MaxBudget, budget + (Time.time - lastBudgetTime) * BudgetRegenPerSecond);
        lastBudgetTime = Time.time;

        float give = Mathf.Min(amount, budget);
        if (give <= 0f) return;

        budget -= give;
        stress.ReduceStress(give);
    }

    [Header("Нагороди (частка шкали стресу 0..1)")]
    [SerializeField] private float throwRelief = 0.01f;
    [SerializeField] private float bounceRelief = 0.004f;
    [Tooltip("Скільки секунд після відпускання відскоки рахуються як гра")]
    [SerializeField] private float playWindow = 6f;
    [SerializeField] private float minBounceSpeed = 2f;
    [SerializeField] private float bounceCooldown = 0.3f;

    private CarryableItem item;
    private float lastBounceTime = -10f;

    private void Awake() => item = GetComponent<CarryableItem>();
    private void OnEnable() => item.Thrown += OnThrown;
    private void OnDisable() => item.Thrown -= OnThrown;

    private void OnThrown(CarryableItem _) => Relieve(throwRelief);

    private void OnCollisionEnter(Collision collision)
    {
        if (item.IsBeingHeld) return;
        if (Time.time - item.LastReleaseTime > playWindow) return;
        if (collision.relativeVelocity.magnitude < minBounceSpeed) return;
        if (Time.time - lastBounceTime < bounceCooldown) return;

        lastBounceTime = Time.time;
        Relieve(bounceRelief);
    }
}