// Фінальний запуск важелем.
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class RepairPanelLever : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [SerializeField] private GeneratorPuzzle generatorPuzzle;
    [SerializeField] private WirePuzzleController wirePuzzle;
    [Header("Lever animation")]
    [SerializeField] private Transform movingPart;
    [SerializeField] private Vector3 onRotation = new Vector3(60f, 0f, 0f);
    [SerializeField, Min(0.01f)] private float duration = 0.35f;
    [Header("Sound")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip leverSound;
    [SerializeField, Range(0f, 1f)] private float soundVolume = 1f;
    [Header("Events")]
    [SerializeField] private UnityEvent onStarted = new UnityEvent();
    private Quaternion offPose;
    private bool busy;
    private RepairPanelController panelController;
    private bool IsBlockedByWorkingWindmill => panelController != null && !panelController.IsRepairAllowed;
    public bool IsStarted { get; private set; }
    public bool IsStarting => busy;
    // Дозволяємо запуск лише за двох успішних результатів.
    public bool CanStart => generatorPuzzle != null && generatorPuzzle.IsSolved &&
        wirePuzzle != null && wirePuzzle.IsSolved;

    private void Awake()
    {
        panelController = GetComponentInParent<RepairPanelController>();
        if (movingPart == null) movingPart = transform;
        offPose = movingPart.localRotation;
    }
    public void Interact(PlayerInteractor interactor) => PullLever();

    // Скасовуємо рух і повертаємо важіль у вимкнену позу без скидання головоломок.
    public void StopGenerator()
    {
        StopAllCoroutines();
        busy = false;
        IsStarted = false;
        if (movingPart != null) movingPart.localRotation = offPose;
    }
    public CursorIconType GetCursorIconType() => IsBlockedByWorkingWindmill ? CursorIconType.LockedDoor :
        (IsStarted || busy ? CursorIconType.Default :
        (CanStart ? CursorIconType.Valve : CursorIconType.LockedDoor));
    public string GetInteractionPrompt() => IsBlockedByWorkingWindmill ? RepairPanelController.WorkingWindmillMessage :
        (IsStarted || busy ? "" :
        (CanStart ? RepairPanelInput.InteractionKey(this) + " ЗАПУСТИТИ ГЕНЕРАТОР" : "СПОЧАТКУ ВИРІШІТЬ ОБИДВІ ГОЛОВОЛОМКИ"));
    // Захищаємо від подвійного запуску та взаємодії зі справним вітряком.
    [ContextMenu("DEBUG / Pull Lever")]
    public void PullLever()
    {
        if (!Application.isPlaying || busy || IsStarted || IsBlockedByWorkingWindmill) return;
        if (generatorPuzzle == null || wirePuzzle == null)
        {
            Debug.LogWarning("[RepairPanel] Lever: assign both puzzle controllers.", this);
            return;
        }
        if (!CanStart)
        {
            Debug.LogWarning($"[RepairPanel] Lever blocked: Buttons solved = {generatorPuzzle.IsSolved}, Wires solved = {wirePuzzle.IsSolved}", this);
            return;
        }
        Debug.Log("[RepairPanel] Lever accepted: both puzzles solved.", this);
        StartCoroutine(PullRoutine());
    }
    // Плавно повертаємо важіль від початкового положення до заданого кута.
    private IEnumerator PullRoutine()
    {
        busy = true;
        if (audioSource != null && leverSound != null) audioSource.PlayOneShot(leverSound, soundVolume);
        Quaternion target = offPose * Quaternion.Euler(onRotation);
        float seconds = Mathf.Max(0.01f, duration);
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / seconds));
            movingPart.localRotation = Quaternion.Slerp(offPose, target, t);
            yield return null;
        }
        // Повторно перевіряємо обидві задачі, бо за час анімації їхній стан міг змінитися.
        if (!CanStart)
        {
            movingPart.localRotation = offPose;
            busy = false;
            yield break;
        }
        movingPart.localRotation = target;
        // Фіксуємо запуск після успішного завершення руху.
        IsStarted = true;
        busy = false;
        Debug.Log("[RepairPanel] Generator started!", this);
        onStarted.Invoke();
    }
}
