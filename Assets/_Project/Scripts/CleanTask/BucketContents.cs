using System;
using UnityEngine;

public class BucketContents : MonoBehaviour
{
    public static BucketContents Instance { get; private set; }

    [SerializeField] private ItemData bucketItem;

    public ItemData BucketItem => bucketItem;
    public int Count { get; private set; }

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

    public void Add()
    {
        Count++;
        Changed?.Invoke(Count);
    }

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