using System;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class StressRecoveryZone : MonoBehaviour
{
    [Tooltip("Скільки стресу (частка шкали 0..1) знімається за секунду додатково до природного відновлення")]
    [SerializeField] private float recoveryPerSecond = 0.04f;
    [SerializeField] private bool applyRecovery = true;

    public bool PlayerInside { get; private set; }
    public float TimeInside { get; private set; }

    public event Action Entered;
    public event Action Exited;

    private Collider zone;

    public static event Action OnAnyPlayerEntered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => OnAnyPlayerEntered = null;

    private void Awake()
    {
        zone = GetComponent<Collider>();
        zone.isTrigger = true;
    }

    private void Update()
    {
        PlayerStress stress = PlayerStress.Instance;
        if (stress == null) return;

        bool inside = Contains(stress.transform.position);
        if (inside != PlayerInside)
        {
            PlayerInside = inside;
            if (inside) { Entered?.Invoke(); OnAnyPlayerEntered?.Invoke(); }
            else Exited?.Invoke();
        }

        if (!inside) return;

        TimeInside += Time.deltaTime;
        if (applyRecovery) stress.ReduceStress(recoveryPerSecond * Time.deltaTime);
    }

    private bool Contains(Vector3 point)
    {
        Vector3 closest = zone.ClosestPoint(point);
        return (closest - point).sqrMagnitude < 0.0001f;
    }
}