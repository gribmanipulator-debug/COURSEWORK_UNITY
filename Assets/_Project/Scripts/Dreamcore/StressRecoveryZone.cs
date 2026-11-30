using System;
using UnityEngine;

// BoxCollider-зона, у якій стрес знижується. Дитина кореня сцени виміру.
// Location Id: Dreamcore, Windmills або Street. За ним завдання EnterRecoveryZone розуміє, де гравець.
[RequireComponent(typeof(Collider))]
public class StressRecoveryZone : MonoBehaviour
{
    // Статична подія: зона живе в сцені виміру, тому TaskManager слухає її через клас
    public static event Action<string> OnAnyPlayerEntered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => OnAnyPlayerEntered = null;

    [Tooltip("Dreamcore, Windmills або Street (так само, як doorId завдання)")]
    [SerializeField] private string locationId = "Dreamcore";
    [Tooltip("Скільки стресу (частка шкали 0..1) знімається за секунду додатково до природного відновлення")]
    [SerializeField] private float recoveryPerSecond = 0.04f;
    [Tooltip("Вимкни, якщо зона потрібна лише для завдання, а стрес знижувати не треба")]
    [SerializeField] private bool applyRecovery = true;

    public string LocationId => locationId;
    public bool PlayerInside { get; private set; }
    public float TimeInside { get; private set; }

    public event Action Entered;
    public event Action Exited;

    private Collider zone;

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
            if (inside)
            {
                Entered?.Invoke();
                OnAnyPlayerEntered?.Invoke(locationId);
            }
            else
            {
                Exited?.Invoke();
            }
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