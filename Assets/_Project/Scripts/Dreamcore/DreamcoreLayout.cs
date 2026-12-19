using UnityEngine;

public class DreamcoreLayout : MonoBehaviour
{
    [Tooltip("Префаби лабіринтів. Усі починаються з однієї точки входу")]
    [SerializeField] private GameObject[] variantPrefabs;
    [Tooltip("Порожній об'єкт на місці початку лабіринту. Сам DreamcoreLayout або mount мають бути дітьми кореня сцени")]
    [SerializeField] private Transform mount;
    [Tooltip("true: варіант за номером зміни по колу. false: випадковий, без повтору підряд")]
    [SerializeField] private bool byShiftIndex = true;

    private static int lastRandomIndex = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => lastRandomIndex = -1;

    private void Awake()
    {
        if (variantPrefabs == null || variantPrefabs.Length == 0)
        {
            Debug.LogWarning("[DreamcoreLayout] Не призначено жодного варіанта лабіринту.", this);
            return;
        }

        if (mount == null) mount = transform;

        int n = variantPrefabs.Length;
        int index;

        if (byShiftIndex)
        {
            int shift = DoorCodeManager.Instance != null ? DoorCodeManager.Instance.CurrentShift : 1;
            index = RunState.AngelReported ? 0 : Mathf.Clamp(shift - 1, 0, n - 1);
        }
        else
        {
            index = Random.Range(0, n);
            if (n > 1 && index == lastRandomIndex) index = (index + 1 + Random.Range(0, n - 1)) % n;
            lastRandomIndex = index;
        }

        GameObject variant = Instantiate(variantPrefabs[index], mount);
        variant.transform.localPosition = Vector3.zero;
        variant.transform.localRotation = Quaternion.identity;
    }
}