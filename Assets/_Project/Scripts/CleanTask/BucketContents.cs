using System;
using UnityEngine;

public class BucketContents : MonoBehaviour
{
    public static BucketContents Instance { get; private set; }

    [SerializeField] private ItemData bucketItem;
    [SerializeField] private int capacity = 30;

    public ItemData BucketItem => bucketItem;
    public int Capacity => capacity;
    public int Count { get; private set; }
    public bool IsFull => Count >= capacity;

    public event Action<int> Changed;

    private BucketFillVisual heldVisual;
    public Transform HeldMouth => heldVisual != null ? heldVisual.Mouth : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public bool TryAdd()
    {
        if (IsFull) return false;
        Count++;
        Changed?.Invoke(Count);
        return true;
    }

    // Для початку зміни або майбутньої «висипати відро»
    public void Clear()
    {
        Count = 0;
        Changed?.Invoke(Count);
    }

    public void RegisterHeld(BucketFillVisual v) => heldVisual = v;

    public void UnregisterHeld(BucketFillVisual v)
    {
        if (heldVisual == v) heldVisual = null;
    }
}