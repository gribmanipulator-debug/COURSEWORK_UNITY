using System.Collections;
using UnityEngine;

[RequireComponent(typeof(CarryableItem), typeof(Rigidbody))]
public class StackRing : MonoBehaviour
{
    [Tooltip("¬исота к≥льц€ вздовж ос≥ отвору. ѕивот: центр низу к≥льц€, в≥сь Y угору кр≥зь отв≥р")]
    [SerializeField] private float thickness = 0.04f;
    [SerializeField] private float snapTime = 0.2f;

    public float Thickness => thickness;
    public CarryableItem Item { get; private set; }
    public bool IsFree => stick == null;

    private Rigidbody rb;
    private Collider[] colliders;
    private RingStick stick;
    private Coroutine snapRoutine;

    private void Awake()
    {
        Item = GetComponent<CarryableItem>();
        rb = GetComponent<Rigidbody>();
        colliders = GetComponentsInChildren<Collider>();
    }

    private void OnEnable() => Item.Grabbed += HandleGrabbed;
    private void OnDisable() => Item.Grabbed -= HandleGrabbed;

    private void HandleGrabbed(CarryableItem _)
    {
        if (snapRoutine != null)
        {
            StopCoroutine(snapRoutine);
            snapRoutine = null;
        }

        if (stick != null)
        {
            RingStick s = stick;
            stick = null;
            s.Remove(this);
        }

        SetCollidersEnabled(true);
        transform.SetParent(null, true);
    }

    public void SnapTo(RingStick target, Transform parent, Vector3 position, Quaternion rotation)
    {
        stick = target;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.None;

        transform.SetParent(parent, true);
        snapRoutine = StartCoroutine(Snap(position, rotation));
    }

    private IEnumerator Snap(Vector3 position, Quaternion rotation)
    {
        Vector3 p0 = transform.position;
        Quaternion r0 = transform.rotation;

        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(snapTime, 0.01f))
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            transform.SetPositionAndRotation(Vector3.Lerp(p0, position, k), Quaternion.Slerp(r0, rotation, k));
            yield return null;
        }

        transform.SetPositionAndRotation(position, rotation);
        snapRoutine = null;
    }

    //  ≥льце знову стаЇ звичайним ф≥зичним предметом (напр. нижче к≥льце, коли зн€ли те, що п≥д ним)
    public void Detach()
    {
        if (snapRoutine != null)
        {
            StopCoroutine(snapRoutine);
            snapRoutine = null;
        }

        stick = null;
        transform.SetParent(null, true);
        SetCollidersEnabled(true);

        rb.isKinematic = false;
        rb.useGravity = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
    }

    public void SetCollidersEnabled(bool enabled)
    {
        foreach (Collider c in colliders)
            if (c != null) c.enabled = enabled;
    }
}