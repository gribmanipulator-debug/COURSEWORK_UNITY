using UnityEngine;

// ѕоставити на Player або Managers (один екземпл€р).
// –обить тремт≥нн€ камери в≥д стресу Ђчемнимї: поки керуванн€ заблоковано
// (клав≥атура дверей, вентиль, терм≥нал, м≥н≥≥гри), воно майже зникаЇ,
// а ще Ї налаштуванн€ сили тремт≥нн€ дл€ гравц€ (0 = вимкнено, 1 = повне).
// ” PlayerStress ампл≥туду тремт≥нн€ камери треба помножити на StressComfort.TremorScale.
public class StressComfort : MonoBehaviour
{
    private const string ShakePrefKey = "ShakeStrength";

    public static StressComfort Instance { get; private set; }

    [Tooltip("яка частка тремт≥нн€ лишаЇтьс€, поки керуванн€ заблоковано (клав≥атура, вентиль, терм≥нал, м≥н≥≥гра)")]
    [SerializeField, Range(0f, 1f)] private float lockedTremorScale = 0.1f;
    [Tooltip("як швидко тремт≥нн€ плавно гаситьс€ й повертаЇтьс€ (1/сек)")]
    [SerializeField] private float blendSpeed = 3f;

    private float calm = 1f;

    // 0..1: налаштуванн€ гравц€. ћеню налаштувань викликаЇ StressComfort.SetUserShake(x)
    public static float UserShake { get; private set; } = 1f;

    // ÷е число множитьс€ на ампл≥туду тремт≥нн€ камери
    public static float TremorScale => (Instance != null ? Instance.calm : 1f) * UserShake;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        Instance = this;
        UserShake = Mathf.Clamp01(PlayerPrefs.GetFloat(ShakePrefKey, 1f));
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        bool busy = PlayerControlLock.Instance != null && PlayerControlLock.Instance.IsLocked;
        float target = busy ? lockedTremorScale : 1f;
        calm = Mathf.MoveTowards(calm, target, blendSpeed * Time.unscaledDeltaTime);
    }

    public static void SetUserShake(float value)
    {
        UserShake = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(ShakePrefKey, UserShake);
        PlayerPrefs.Save();
    }
}