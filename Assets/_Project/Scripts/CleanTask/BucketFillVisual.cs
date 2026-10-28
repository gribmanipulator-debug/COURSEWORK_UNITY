using UnityEngine;

public class BucketFillVisual : MonoBehaviour
{
    [Tooltip("true на heldPrefab (відро в руці), false на worldPrefab")]
    [SerializeField] private bool isHeld;
    [Tooltip("Порожній об'єкт у центрі горловини відра")]
    [SerializeField] private Transform mouth;
    [Tooltip("Кульки-папірці всередині, вимкнені за замовчуванням")]
    [SerializeField] private GameObject[] fillObjects;
    [Tooltip("На скількох папірцях відро виглядає повним. Рахунок далі йде, але візуально не росте")]
    [SerializeField] private int visualCapacity = 20;

    public Transform Mouth => mouth != null ? mouth : transform;

    private bool subscribed;

    private void OnEnable() => Hook();
    private void Start() => Hook();

    private void OnDisable()
    {
        BucketContents b = BucketContents.Instance;
        if (b != null)
        {
            b.Changed -= Refresh;
            if (isHeld) b.UnregisterHeld(this);
        }
        subscribed = false;
    }

    private void Hook()
    {
        BucketContents b = BucketContents.Instance;
        if (b == null) return;

        if (!subscribed)
        {
            b.Changed += Refresh;
            subscribed = true;
        }

        if (isHeld) b.RegisterHeld(this);
        Refresh(b.Count);
    }

    private void Refresh(int count)
    {
        if (fillObjects == null || fillObjects.Length == 0) return;

        int cap = Mathf.Max(visualCapacity, 1);
        int visible = count <= 0
            ? 0
            : Mathf.Clamp(Mathf.CeilToInt((float)count / cap * fillObjects.Length), 1, fillObjects.Length);

        for (int i = 0; i < fillObjects.Length; i++)
            if (fillObjects[i] != null) fillObjects[i].SetActive(i < visible);
    }
}