using System;
using System.Collections;
using UnityEngine;

public class PaperPickup : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [SerializeField] private float flightTime = 0.45f;
    [SerializeField] private float arcHeight = 0.35f;
    [SerializeField] private float spinDegrees = 540f;
    [SerializeField, Range(0.1f, 1f)] private float endScale = 0.4f;

    public bool Collected { get; private set; }

    public static event Action<PaperPickup> OnCollected;

    private static HeldItemController cachedHeld;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        OnCollected = null;
        cachedHeld = null;
    }

    private bool flying;

    private static HeldItemController GetHeld()
    {
        if (cachedHeld == null) cachedHeld = FindFirstObjectByType<HeldItemController>();
        return cachedHeld;
    }

    private static bool BucketInHand(BucketContents bucket)
    {
        HeldItemController held = GetHeld();
        return bucket != null && held != null && held.HeldItem == bucket.BucketItem;
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (flying || Collected) return;

        BucketContents bucket = BucketContents.Instance;
        if (!BucketInHand(bucket)) return;
        if (bucket.IsFull || bucket.HeldMouth == null) return;

        StartCoroutine(Fly(bucket));
    }

    public CursorIconType GetCursorIconType() => CursorIconType.PickupItem;

    public string GetInteractionPrompt()
    {
        BucketContents bucket = BucketContents.Instance;
        if (bucket == null || !BucketInHand(bucket)) return "[ÏÎÒÐ²ÁÍÅ Â²ÄÐÎ Â ÐÓÖ²]";
        return bucket.IsFull ? "[Â²ÄÐÎ ÏÎÂÍÅ]" : "[E] ÏÐÈÁÐÀÒÈ ÑÌ²ÒÒß";
    }

    private IEnumerator Fly(BucketContents bucket)
    {
        flying = true;

        GetComponent<ItemOutline>()?.ShowOutline(false);
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        if (TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;

        Vector3 start = transform.position;
        Vector3 startScale = transform.localScale;
        Quaternion startRot = transform.rotation;
        Vector3 lastEnd = bucket.HeldMouth != null ? bucket.HeldMouth.position : start;
        Vector3 spinAxis = UnityEngine.Random.onUnitSphere;

        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(flightTime, 0.05f))
        {
            Transform mouth = bucket.HeldMouth;
            if (mouth != null) lastEnd = mouth.position;

            float k = Mathf.SmoothStep(0f, 1f, t);
            transform.position = Vector3.Lerp(start, lastEnd, k)
                                 + Vector3.up * (Mathf.Sin(k * Mathf.PI) * arcHeight);
            transform.rotation = Quaternion.AngleAxis(spinDegrees * k, spinAxis) * startRot;
            transform.localScale = Vector3.Lerp(startScale, startScale * endScale, k);
            yield return null;
        }

        Collected = true;
        bucket.TryAdd();
        OnCollected?.Invoke(this);
        Destroy(gameObject);
    }
}