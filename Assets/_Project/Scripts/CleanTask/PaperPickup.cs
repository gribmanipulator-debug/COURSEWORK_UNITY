using System;
using System.Collections;
using UnityEngine;

public class PaperPickup : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [SerializeField] private float flightTime = 0.3f;
    [Tooltip("Висота дуги в метрах відносно камери")]
    [SerializeField] private float arcHeight = 0.2f;
    [Tooltip("Обертання навколо вертикалі. 0 = без обертання")]
    [SerializeField] private float spinDegrees = 120f;
    [SerializeField, Range(0.1f, 1f)] private float endScale = 0.35f;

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

    private Transform Root => transform.root;

    private static bool BucketInHand(BucketContents bucket)
    {
        if (bucket == null) return false;
        if (cachedHeld == null) cachedHeld = FindFirstObjectByType<HeldItemController>();
        return cachedHeld != null && cachedHeld.HeldItem == bucket.BucketItem;
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (flying || Collected) return;

        BucketContents bucket = BucketContents.Instance;
        if (!BucketInHand(bucket)) return;

        if (bucket.HeldMouth == null)
        {
            Debug.LogWarning("[Paper] BucketFillVisual на heldPrefab не зареєструвався: перевір Is Held і Mouth.", this);
            return;
        }

        StartCoroutine(Fly(bucket));
    }

    public CursorIconType GetCursorIconType() => CursorIconType.PickupItem;

    public string GetInteractionPrompt() =>
        BucketInHand(BucketContents.Instance) ? "[E] ПРИБРАТИ СМІТТЯ" : "[ПОТРІБНЕ ВІДРО В РУЦІ]";

    private Bounds GetVisualBounds()
    {
        Bounds b = new Bounds(Root.position, Vector3.zero);
        bool found = false;

        foreach (Renderer r in Root.GetComponentsInChildren<Renderer>())
        {
            if (!found) { b = r.bounds; found = true; }
            else b.Encapsulate(r.bounds);
        }

        return b;
    }

    private IEnumerator Fly(BucketContents bucket)
    {
        flying = true;

        GetComponent<ItemOutline>()?.ShowOutline(false);
        foreach (Collider c in Root.GetComponentsInChildren<Collider>()) c.enabled = false;
        if (Root.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;

        Transform frame = Camera.main != null ? Camera.main.transform : bucket.HeldMouth;
        if (frame == null)
        {
            flying = false;
            yield break;
        }

        // Візуальний центр меша, щоб летів він, а не пивот кореня
        Bounds bounds = GetVisualBounds();
        Vector3 centerLocal = Root.InverseTransformPoint(bounds.center);

        Vector3 startLocal = frame.InverseTransformPoint(bounds.center);
        Vector3 endLocal = bucket.HeldMouth != null
            ? frame.InverseTransformPoint(bucket.HeldMouth.position)
            : startLocal;
        Quaternion startRotLocal = Quaternion.Inverse(frame.rotation) * Root.rotation;
        Vector3 startScale = Root.localScale;

        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(flightTime, 0.05f))
        {
            Transform mouth = bucket.HeldMouth;
            if (mouth != null) endLocal = frame.InverseTransformPoint(mouth.position);

            float k = Mathf.SmoothStep(0f, 1f, t);
            Vector3 local = Vector3.Lerp(startLocal, endLocal, k)
                            + Vector3.up * (Mathf.Sin(k * Mathf.PI) * arcHeight);
            Vector3 centerWorld = frame.TransformPoint(local);

            Root.rotation = Quaternion.AngleAxis(spinDegrees * k, frame.up) * frame.rotation * startRotLocal;
            Root.localScale = Vector3.Lerp(startScale, startScale * endScale, k);
            Root.position = centerWorld - Root.rotation * Vector3.Scale(centerLocal, Root.localScale);

            yield return null;
        }

        Collected = true;
        bucket.Add();
        OnCollected?.Invoke(this);
        Destroy(Root.gameObject);
    }
}