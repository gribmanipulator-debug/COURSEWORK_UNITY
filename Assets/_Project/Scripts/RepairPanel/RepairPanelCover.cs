using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// One component per door or removable cover. No camera movement here.
public class RepairPanelCover : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    public enum CoverMode { SwingDoor, RemovableCover }

    [Header("Cover type")]
    [SerializeField] private CoverMode mode = CoverMode.SwingDoor;
    [SerializeField] private Transform movingPart;
    [SerializeField] private RepairPanelScrew[] screws = new RepairPanelScrew[0];

    [Header("Swing door")]
    [SerializeField] private Vector3 openRotation = new Vector3(0f, 100f, 0f);

    [Header("Removable cover")]
    [SerializeField] private Transform parkingPoint;
    [SerializeField] private Transform transitPoint;
    [SerializeField] private Vector3 pullOutLocalAxis = Vector3.forward;
    [SerializeField, Min(0f)] private float pullOutDistance = 0.06f;

    [Header("Removable cover layers")]
    [SerializeField] private string closedLayerName = "Environment";
    [SerializeField] private string parkedLayerName = "Interactable";

    [Header("Animation")]
    [SerializeField, Min(0.01f)] private float duration = 0.7f;

    [Header("Puzzle access")]
    [SerializeField] private GeneratorPuzzle generatorPuzzle;
    [SerializeField] private GeneratorMoveIndicators moveIndicators;

    [Header("Sound")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip openSound;
    [SerializeField, Range(0f, 1f)] private float openVolume = 1f;
    [SerializeField] private AudioClip closeSound;
    [SerializeField, Range(0f, 1f)] private float closeVolume = 1f;
    [Header("Events")]
    [SerializeField] private UnityEvent onOpened = new UnityEvent();

    private bool busy;
    private bool ready;
    private RepairPanelController panelController;
    private bool IsBlockedByWorkingWindmill => panelController != null && !panelController.IsRepairAllowed;
    // Disarm automatic opening after a successful opening. Rearm only when
    // at least one screw has actually been restored.
    private bool autoOpenArmed = true;
    private Vector3 closedLocalPosition;
    private Quaternion closedLocalRotation;
    public bool IsOpen { get; private set; }
    public bool IsRemovableCover => mode == CoverMode.RemovableCover;

    private void SetCoverLayer(bool parked)
    {
        if (!IsRemovableCover) return;
        string layerName = parked ? parkedLayerName : closedLayerName;
        int layer = LayerMask.NameToLayer(layerName);
        if (layer < 0)
        {
            Debug.LogWarning("[RepairPanel] Unknown cover layer: " + layerName, this);
            return;
        }
        // Change only the object carrying the cover interaction collider.
        // Screw children keep their own layers.
        gameObject.layer = layer;
    }
    public bool AllScrewsRemoved
    {
        get
        {
            if (screws == null || (mode == CoverMode.RemovableCover && screws.Length == 0)) return false;
            foreach (RepairPanelScrew screw in screws)
                if (screw == null || !screw.isActiveAndEnabled || !screw.IsRemoved || screw.IsBusy) return false;
            return true;
        }
    }

    private void Awake()
    {
        panelController = GetComponentInParent<RepairPanelController>();
        if (movingPart == null) movingPart = transform;
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (transform != movingPart && !transform.IsChildOf(movingPart))
            Debug.LogWarning("[RepairPanel] Cover component and interaction collider should travel with Moving Part.", this);
        if (GetComponent<Collider>() == null)
            Debug.LogWarning("[RepairPanel] E interaction needs a Collider on the same GameObject as RepairPanelCover.", this);
        closedLocalPosition = movingPart.localPosition;
        closedLocalRotation = movingPart.localRotation;
        SetCoverLayer(false);
    }

    private IEnumerator Start()
    {
        LockPuzzles();
        // Run again after the puzzle and lamp Start methods initialise.
        yield return null;
        LockPuzzles();
        ready = true;
        if (mode == CoverMode.RemovableCover &&
            (parkingPoint == null || parkingPoint.IsChildOf(movingPart) ||
             screws == null || screws.Length == 0))
            Debug.LogWarning("[RepairPanel] Assign screws and an independent parking point.", this);
    }

    private void LockPuzzles()
    {
        if (mode == CoverMode.SwingDoor && generatorPuzzle != null) generatorPuzzle.SetCoverOpen(false);
        if (mode == CoverMode.SwingDoor && moveIndicators != null) moveIndicators.TurnOff();
    }

    private bool HasValidParkingPoint => parkingPoint != null &&
        parkingPoint != movingPart && !parkingPoint.IsChildOf(movingPart);

    private bool HasValidTransitPoint => HasValidParkingPoint &&
        transitPoint != null && transitPoint != movingPart &&
        transitPoint != parkingPoint && !transitPoint.IsChildOf(movingPart);

    // Four stages: pull straight out, move sideways, rotate clear of the
    // cabinet, then move to the parking point. Closing retraces the same path.
    private IEnumerator MoveViaTransit(bool opening, float seconds)
    {
        Transform parent = movingPart.parent;
        Vector3 closedPosition = parent != null
            ? parent.TransformPoint(closedLocalPosition) : closedLocalPosition;
        Quaternion closedRotation = parent != null
            ? parent.rotation * closedLocalRotation : closedLocalRotation;

        Vector3 axis = pullOutLocalAxis.sqrMagnitude > 0.0001f
            ? pullOutLocalAxis.normalized : Vector3.forward;
        Vector3 pulled = closedPosition + closedRotation * axis * pullOutDistance;
        Vector3 transit = transitPoint.position;
        Vector3 parked = parkingPoint.position;
        Quaternion parkedRotation = parkingPoint.rotation;

        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / seconds);
            float t = opening ? progress : 1f - progress;

            Vector3 position;
            Quaternion rotation;
            if (t < 0.25f)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / 0.25f);
                position = Vector3.Lerp(closedPosition, pulled, u);
                rotation = closedRotation;
            }
            else if (t < 0.55f)
            {
                float u = Mathf.SmoothStep(0f, 1f, (t - 0.25f) / 0.30f);
                position = Vector3.Lerp(pulled, transit, u);
                rotation = closedRotation;
            }
            else if (t < 0.75f)
            {
                float u = Mathf.SmoothStep(0f, 1f, (t - 0.55f) / 0.20f);
                position = transit;
                rotation = Quaternion.Slerp(closedRotation, parkedRotation, u);
            }
            else
            {
                float u = Mathf.SmoothStep(0f, 1f, (t - 0.75f) / 0.25f);
                position = Vector3.Lerp(transit, parked, u);
                rotation = parkedRotation;
            }

            movingPart.SetPositionAndRotation(position, rotation);
            yield return null;
        }

        if (opening)
            movingPart.SetPositionAndRotation(parked, parkedRotation);
        else
        {
            movingPart.localPosition = closedLocalPosition;
            movingPart.localRotation = closedLocalRotation;
        }
    }


    private void Update()
    {
        if (!ready || mode != CoverMode.RemovableCover || busy || IsOpen)
            return;

        if (!AllScrewsRemoved)
        {
            // A new cycle becomes possible only after at least one screw is seated.
            if (screws != null)
                foreach (RepairPanelScrew screw in screws)
                    if (screw != null && screw.isActiveAndEnabled && !screw.IsRemoved && !screw.IsBusy)
                        autoOpenArmed = true;
            return;
        }

        // Do not immediately reopen a just-closed cover if restoring failed.
        if (autoOpenArmed && HasValidParkingPoint)
            OpenDoors();
    }

    public void Interact(PlayerInteractor interactor) => ToggleCover();
    public void ToggleCover()
    {
        if (IsOpen)
        {
            CloseDoors();
            return;
        }
        if (IsBlockedByWorkingWindmill) return;
        OpenDoors();
    }
    public CursorIconType GetCursorIconType() => busy ? CursorIconType.Default :
        (IsOpen ? CursorIconType.Door :
        (IsBlockedByWorkingWindmill || !AllScrewsRemoved ? CursorIconType.LockedDoor : CursorIconType.Door));
    public string GetInteractionPrompt()
    {
        if (busy) return "";
        if (IsOpen) return "[E] ЗАЧИНИТИ";
        if (IsBlockedByWorkingWindmill) return RepairPanelController.WorkingWindmillMessage;
        if (!AllScrewsRemoved) return "СПОЧАТКУ ВІДКРУТІТЬ ГВИНТИ";
        return "[E] ВІДЧИНИТИ";
    }

    [ContextMenu("DEBUG / Open Cover")]
    public void OpenDoors()
    {
        if (!Application.isPlaying || !ready || busy || IsOpen || !AllScrewsRemoved || IsBlockedByWorkingWindmill) return;
        if (mode == CoverMode.RemovableCover && !HasValidParkingPoint) return;
        StartCoroutine(OpenRoutine());
    }

    private IEnumerator OpenRoutine()
    {
        busy = true;
        if (mode == CoverMode.RemovableCover) autoOpenArmed = false;
        if (audioSource != null && openSound != null)
            audioSource.PlayOneShot(openSound, openVolume);
        float seconds = Mathf.Max(0.01f, duration);
        float elapsed = 0f;

        if (mode == CoverMode.SwingDoor)
        {
            Quaternion start = movingPart.localRotation;
            Quaternion target = closedLocalRotation * Quaternion.Euler(openRotation);
            while (elapsed < seconds)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / seconds));
                movingPart.localRotation = Quaternion.Slerp(start, target, t);
                yield return null;
            }
            movingPart.localRotation = target;
        }
        else if (HasValidTransitPoint)
        {
            yield return MoveViaTransit(true, seconds);
        }
        else
        {
            Vector3 start = movingPart.position;
            Quaternion startRotation = movingPart.rotation;
            Vector3 axis = pullOutLocalAxis.sqrMagnitude > 0.0001f ?
                pullOutLocalAxis.normalized : Vector3.forward;
            Vector3 pulled = start + movingPart.TransformDirection(axis) * pullOutDistance;
            Vector3 target = parkingPoint.position;
            Quaternion targetRotation = parkingPoint.rotation;
            while (elapsed < seconds)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / seconds);
                if (t < 0.3f)
                {
                    float u = Mathf.SmoothStep(0f, 1f, t / 0.3f);
                    movingPart.position = Vector3.Lerp(start, pulled, u);
                    movingPart.rotation = startRotation;
                }
                else
                {
                    float u = Mathf.SmoothStep(0f, 1f, (t - 0.3f) / 0.7f);
                    movingPart.position = Vector3.Lerp(pulled, target, u);
                    movingPart.rotation = Quaternion.Slerp(startRotation, targetRotation, u);
                }
                yield return null;
            }
            movingPart.SetPositionAndRotation(target, targetRotation);
        }
        IsOpen = true;
        SetCoverLayer(true);
        busy = false;
        if (mode == CoverMode.SwingDoor && generatorPuzzle != null) generatorPuzzle.SetCoverOpen(true);
        if (mode == CoverMode.SwingDoor && moveIndicators != null) moveIndicators.TurnOn();
        onOpened.Invoke();
    }

    [ContextMenu("DEBUG / Close Cover")]
    public void CloseDoors()
    {
        if (!Application.isPlaying) return;
        if (!ready || busy || !IsOpen)
        {
            Debug.Log($"[RepairPanel] Close ignored: ready={ready}, busy={busy}, open={IsOpen}", this);
            return;
        }
        Debug.Log("[RepairPanel] Closing cover.", this);
        StartCoroutine(CloseRoutine());
    }

    private IEnumerator CloseRoutine()
    {
        busy = true;
        SetCoverLayer(false);
        // Only access references that were explicitly assigned are affected.
        autoOpenArmed = false;
        LockPuzzles();

        if (audioSource != null)
        {
            AudioClip clip = closeSound != null ? closeSound : openSound;
            if (clip != null) audioSource.PlayOneShot(clip, closeVolume);
        }

        float seconds = Mathf.Max(0.01f, duration);
        float elapsed = 0f;
        if (mode == CoverMode.RemovableCover && HasValidTransitPoint)
        {
            yield return MoveViaTransit(false, seconds);
        }
        else
        {
            Vector3 start = movingPart.localPosition;
            Quaternion startRotation = movingPart.localRotation;
            Vector3 axis = pullOutLocalAxis.sqrMagnitude > 0.0001f ?
                pullOutLocalAxis.normalized : Vector3.forward;
            Vector3 pullOffset = closedLocalRotation * axis;
            if (movingPart.parent != null)
            {
                // Match OpenRoutine's world-space pull-out distance even under scaling.
                Vector3 worldDirection = movingPart.parent.rotation * pullOffset;
                pullOffset = movingPart.parent.InverseTransformVector(worldDirection * pullOutDistance);
            }
            else pullOffset *= pullOutDistance;
            Vector3 pulled = closedLocalPosition + pullOffset;

            while (elapsed < seconds)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / seconds);
                if (mode == CoverMode.SwingDoor)
                {
                    movingPart.localRotation = Quaternion.Slerp(startRotation, closedLocalRotation,
                        Mathf.SmoothStep(0f, 1f, t));
                }
                else if (t < 0.7f)
                {
                    float u = Mathf.SmoothStep(0f, 1f, t / 0.7f);
                    movingPart.localPosition = Vector3.Lerp(start, pulled, u);
                    movingPart.localRotation = Quaternion.Slerp(startRotation, closedLocalRotation, u);
                }
                else
                {
                    float u = Mathf.SmoothStep(0f, 1f, (t - 0.7f) / 0.3f);
                    movingPart.localPosition = Vector3.Lerp(pulled, closedLocalPosition, u);
                    movingPart.localRotation = closedLocalRotation;
                }
                yield return null;
            }
        }
        movingPart.localPosition = closedLocalPosition;
        movingPart.localRotation = closedLocalRotation;
        if (mode == CoverMode.RemovableCover && screws != null)
        {
            foreach (RepairPanelScrew screw in screws)
                if (screw != null) screw.RestoreScrew();
            // Keep the cover locked until the reverse screw animations finish.
            bool restoring;
            do
            {
                restoring = false;
                foreach (RepairPanelScrew screw in screws)
                    if (screw != null && screw.IsBusy) restoring = true;
                if (restoring) yield return null;
            } while (restoring);

            bool allRestored = true;
            foreach (RepairPanelScrew screw in screws)
                if (screw == null || !screw.isActiveAndEnabled || screw.IsRemoved)
                    allRestored = false;
            autoOpenArmed = allRestored;
            if (!allRestored)
                Debug.LogWarning("[RepairPanel] Cover closed, but some screws were not restored. Check active screw objects and references.", this);
        }
        IsOpen = false;
        busy = false;
        Debug.Log("[RepairPanel] Cover closed.", this);
    }
}
