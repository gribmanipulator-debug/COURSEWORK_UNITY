using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class RingStick : MonoBehaviour
{
    [Tooltip("Порожній об'єкт з Scale (1,1,1) в основі палки, Y угору вздовж палки. До нього чіпляються кільця")]
    [SerializeField] private Transform stackBase;
    [SerializeField] private float stickHeight = 0.35f;
    [SerializeField] private int maxRings = 6;
    [Tooltip("Наскільки кільце може бути зміщене від осі палки, щоб нанизатись")]
    [SerializeField] private float catchRadius = 0.07f;
    [SerializeField, Range(5f, 80f)] private float maxTiltDegrees = 40f;
    [Tooltip("Нагорода зі стресу за кожне нанизане кільце (через спільний бюджет PlayToy)")]
    [SerializeField] private float stackRelief = 0.015f;

    private readonly List<StackRing> rings = new();

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        if (stackBase == null) stackBase = transform;
    }

    private void OnTriggerStay(Collider other)
    {
        if (rings.Count >= maxRings) return;

        StackRing ring = other.GetComponentInParent<StackRing>();
        if (ring == null || !ring.IsFree || ring.Item.IsBeingHeld) return;

        Vector3 local = stackBase.InverseTransformPoint(ring.transform.position);
        float radial = new Vector2(local.x, local.z).magnitude;

        if (radial > catchRadius) return;
        if (local.y < -0.05f || local.y > stickHeight + 0.25f) return;
        if (Vector3.Angle(ring.transform.up, stackBase.up) > maxTiltDegrees) return;

        Place(ring);
    }

    private void Place(StackRing ring)
    {
        float height = 0f;
        foreach (StackRing r in rings) height += r.Thickness;

        // Нижче кільце більше не береться, лише верхнє
        if (rings.Count > 0) rings[rings.Count - 1].SetCollidersEnabled(false);

        rings.Add(ring);
        ring.SnapTo(this, stackBase, stackBase.TransformPoint(Vector3.up * height), stackBase.rotation);

        PlayToy.Relieve(stackRelief);
    }

    public void Remove(StackRing ring)
    {
        int index = rings.IndexOf(ring);
        if (index < 0) return;

        rings.RemoveAt(index);

        // Якщо взяли не верхнє, ті, що були вище, падають
        while (rings.Count > index)
        {
            StackRing above = rings[rings.Count - 1];
            rings.RemoveAt(rings.Count - 1);
            above.Detach();
        }

        if (rings.Count > 0) rings[rings.Count - 1].SetCollidersEnabled(true);
    }
}