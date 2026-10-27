using UnityEngine;

public class BucketFillVisual : MonoBehaviour
{
    [Tooltip("true на heldPrefab (відро в руці), false на worldPrefab")]
    [SerializeField] private bool isHeld;
    [Tooltip("Порожній об'єкт у центрі горловини відра")]
    [SerializeField] private Transform mouth;
    [Tooltip("Кульки-папірці всередині, вимкнені за замовчуванням. Вмикаються по мірі наповнення")]
    [SerializeField] private GameObject[] fillObjects;

    public Transform Mouth => mouth != null ? mouth : transform;

    private void OnEnable()
    {
        BucketContents b = BucketContents.Instance;
        if (b == null) return;

        b.Changed += OnChanged;
        if (isHeld) b.RegisterHeld(this);
        Refresh(b.Count);
    }

    private void Start()
    {
        // Якщо відро лежало в сцені, а BucketContents ще не прокинувся в OnEnable
        BucketContents b = BucketContents.Instance;
        if (b == null) return;

        b.Changed -= OnChanged;
        b.Changed += OnChanged;
        if (isHeld) b.RegisterHeld(this);
        Refresh(b.Count);
    }

    private void OnDisable()
    {
        BucketContents b = BucketContents.Instance;
        if (b == null) return;

        b.Changed -= OnChanged;
        if (isHeld) b.UnregisterHeld(this);
    }

    private void OnChanged(int count) => Refresh(count);

    private void Refresh(int count)
    {
        if (fillObjects == null || fillObjects.Length == 0) return;

        BucketContents b = BucketContents.Instance;
        float fill = b != null && b.Capacity > 0 ? (float)count / b.Capacity : 0f;
        int visible = count <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(fill * fillObjects.Length), 1, fillObjects.Length);

        for (int i = 0; i < fillObjects.Length; i++)
            if (fillObjects[i] != null) fillObjects[i].SetActive(i < visible);
    }
}