// Відкручування гвинта.
using System.Collections;
using UnityEngine;

public class RepairPanelScrew : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [SerializeField] private Transform movingPart;
    [SerializeField] private Vector3 localAxis = Vector3.forward;
    [SerializeField, Min(0.1f)] private float turns = 3f;
    [Tooltip("World-space distance the screw moves outward. Set Local Axis to point out of the cover.")]
    [SerializeField, Min(0f)] private float travel = 0.008f;
    [SerializeField, Min(0.01f)] private float duration = 1.2f;
    [SerializeField, Min(0f)] private float removedVisibleTime = 0.15f;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip[] screwSounds = new AudioClip[3];
    [SerializeField, Range(0f, 1f)] private float screwVolume = 1f;

    private RepairPanelInput panelInput;
    private RepairPanelController panelController;
    private bool IsBlockedByWorkingWindmill => panelController != null && !panelController.IsRepairAllowed;
    private Vector3 seatedPosition;
    private Quaternion seatedRotation;
    private Collider[] screwColliders;
    private Renderer[] screwRenderers;
    private bool[] colliderStates, rendererStates;
    private bool busy;
    public bool IsBusy => busy;
    public bool IsRemoved { get; private set; }
    private bool CanUnscrew => panelInput != null && panelInput.CanUnscrew;

    // Зберігаємо початкову позу й налаштування видимості та колайдерів гвинта.
    private void Awake()
    {
        if (movingPart == null) movingPart = transform;
        else if (movingPart != transform && !movingPart.IsChildOf(transform))
        {
            Debug.LogWarning("[RepairPanel] Screw Moving Part must be the screw itself or its child.", this);
            movingPart = transform;
        }
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        panelInput = GetComponentInParent<RepairPanelInput>();
        panelController = GetComponentInParent<RepairPanelController>();
        seatedPosition = movingPart.localPosition;
        seatedRotation = movingPart.localRotation;
        screwColliders = GetComponentsInChildren<Collider>(true);
        screwRenderers = GetComponentsInChildren<Renderer>(true);
        colliderStates = new bool[screwColliders.Length];
        rendererStates = new bool[screwRenderers.Length];
        for (int i = 0; i < screwColliders.Length; i++) colliderStates[i] = screwColliders[i].enabled;
        for (int i = 0; i < screwRenderers.Length; i++) rendererStates[i] = screwRenderers[i].enabled;
    }

    public void Interact(PlayerInteractor interactor) => RemoveScrew();
    public CursorIconType GetCursorIconType() => IsBlockedByWorkingWindmill ? CursorIconType.LockedDoor :
        (IsRemoved || busy ? CursorIconType.Default :
        (CanUnscrew ? CursorIconType.Keypad : CursorIconType.LockedDoor));
    public string GetInteractionPrompt() => IsBlockedByWorkingWindmill ? RepairPanelController.WorkingWindmillMessage :
        (IsRemoved || busy ? "" :
        (CanUnscrew ? RepairPanelInput.InteractionKey(this) + " ВІДКРУТИТИ ГВИНТ" : "ПОТРІБНА ВИКРУТКА"));

    // Перед відкручуванням перевіряємо справність вітряка, стан гвинта та викрутку.
    [ContextMenu("DEBUG / Unscrew")]
    public void RemoveScrew()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || busy || IsRemoved || IsBlockedByWorkingWindmill) return;
        if (!CanUnscrew)
        {
            Debug.Log("[RepairPanel] Screwdriver required.", this);
            return;
        }
        StartCoroutine(AnimateScrew(false));
    }

    // Закручування відтворює ту саму анімацію у зворотному напрямку.
    [ContextMenu("DEBUG / Tighten")]
    public void RestoreScrew()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || busy || !IsRemoved) return;
        StartCoroutine(AnimateScrew(true));
    }

    private IEnumerator AnimateScrew(bool tightening)
    {
        busy = true;
        Vector3 axis = localAxis.sqrMagnitude > 0.0001f ? localAxis.normalized : Vector3.forward;
        // Враховуємо масштаб батьківського об’єкта під час висування гвинта.
        Vector3 direction = seatedRotation * axis;
        Vector3 offset = movingPart.parent != null
            ? movingPart.parent.InverseTransformVector(
                movingPart.parent.TransformDirection(direction).normalized * travel)
            : direction.normalized * travel;
        float seconds = Mathf.Max(0.01f, duration);
        // Поки гвинт рухається, вимикаємо його колайдери для повторних натискань.
        for (int i = 0; i < screwColliders.Length; i++)
            if (screwColliders[i] != null) screwColliders[i].enabled = false;
        for (int i = 0; i < screwRenderers.Length; i++)
            if (screwRenderers[i] != null) screwRenderers[i].enabled = rendererStates[i];
        if (audioSource != null && screwSounds != null && screwSounds.Length > 0)
        {
            AudioClip clip = screwSounds[Random.Range(0, screwSounds.Length)];

            if (clip != null)
                audioSource.PlayOneShot(clip, screwVolume);
        }
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            float t = Mathf.Clamp01(elapsed / seconds);
            // Один параметр керує обертанням і зміщенням уздовж осі гвинта.
            float progress = tightening ? 1f - t : t;
            movingPart.localRotation = seatedRotation * Quaternion.AngleAxis(-360f * turns * progress, axis);
            movingPart.localPosition = seatedPosition + offset * progress;
            elapsed += Time.deltaTime;
            yield return null;
        }
        float finalProgress = tightening ? 0f : 1f;
        movingPart.localPosition = seatedPosition + offset * finalProgress;
        movingPart.localRotation = seatedRotation * Quaternion.AngleAxis(-360f * turns * finalProgress, axis);
        if (!tightening && removedVisibleTime > 0f)
            yield return new WaitForSeconds(removedVisibleTime);
        // Лише після завершення руху оновлюємо стан, який читає кришка.
        IsRemoved = !tightening;
        for (int i = 0; i < screwColliders.Length; i++)
            if (screwColliders[i] != null) screwColliders[i].enabled = tightening && colliderStates[i];
        for (int i = 0; i < screwRenderers.Length; i++)
            if (screwRenderers[i] != null) screwRenderers[i].enabled = rendererStates[i];
        busy = false;
    }
}
