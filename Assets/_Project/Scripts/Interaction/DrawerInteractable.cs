using System.Collections.Generic;
using UnityEngine;

public class DrawerInteractable : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [Tooltip("Рухома частина (корінь шухляди, батько цієї панелі). Предмети всередині мають бути її дітьми")]
    [SerializeField] private Transform drawer;
    [Tooltip("Куди виїжджає шухляда, у локальних осях її батька. Підбери знак за Gizmo в Scene View")]
    [SerializeField] private Vector3 openOffset = new Vector3(0f, 0f, 0.35f);
    [SerializeField] private float openTime = 0.4f;
    [Tooltip("Предмети всередині можна брати, коли шухляда відчинена настільки")]
    [SerializeField, Range(0.1f, 1f)] private float itemsEnableAt = 0.6f;
    [SerializeField] private bool locked;

    [Header("Звук (необов'язково)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip openClip;
    [SerializeField] private AudioClip closeClip;
    [SerializeField] private AudioClip lockedClip;

    public bool IsOpen => target > 0.5f;
    public bool IsLocked => locked;

    private Vector3 closedLocalPos;
    private float amount;
    private float target;
    private bool itemsActive;
    private readonly List<Collider> itemColliders = new();

    private void Awake()
    {
        if (drawer == null) drawer = transform.parent != null ? transform.parent : transform;
        closedLocalPos = drawer.localPosition;

        foreach (PickupInteractable pickup in drawer.GetComponentsInChildren<PickupInteractable>(true))
        {
            foreach (Collider c in pickup.GetComponents<Collider>()) itemColliders.Add(c);
            if (pickup.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
        }

        SetItemsActive(false);
    }

    public void Unlock() => locked = false;
    public void Lock() => locked = true;

    public void Interact(PlayerInteractor interactor)
    {
        if (locked)
        {
            Play(lockedClip);
            return;
        }

        target = IsOpen ? 0f : 1f;
        Play(IsOpen ? openClip : closeClip);
    }

    public CursorIconType GetCursorIconType() => locked ? CursorIconType.LockedDoor : CursorIconType.Door;

    public string GetInteractionPrompt()
    {
        if (locked) return "[ЗАЧИНЕНО]";
        return IsOpen ? "[E] ЗАЧИНИТИ ШУХЛЯДУ" : "[E] ВІДЧИНИТИ ШУХЛЯДУ";
    }

    private void Update()
    {
        if (!Mathf.Approximately(amount, target))
        {
            amount = Mathf.MoveTowards(amount, target, Time.deltaTime / Mathf.Max(openTime, 0.05f));
            drawer.localPosition = closedLocalPos + openOffset * Mathf.SmoothStep(0f, 1f, amount);
        }

        bool shouldBeActive = target > 0.5f && amount >= itemsEnableAt;
        if (shouldBeActive != itemsActive) SetItemsActive(shouldBeActive);
    }

    private void SetItemsActive(bool active)
    {
        itemsActive = active;
        foreach (Collider c in itemColliders)
            if (c != null) c.enabled = active;
    }

    private void Play(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }

    private void OnDrawGizmosSelected()
    {
        Transform d = drawer != null ? drawer : (transform.parent != null ? transform.parent : transform);
        Transform p = d.parent;

        Vector3 from = d.position;
        Vector3 to = p != null ? p.TransformPoint(d.localPosition + openOffset) : d.position + openOffset;

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(from, to);
        Gizmos.DrawWireSphere(to, 0.04f);
    }
}