using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class ArmoredDoorValve : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    public static ArmoredDoorValve ActiveValve { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => ActiveValve = null;

    [SerializeField] private ArmoredDoorController door;
    [Tooltip("Порожній об'єкт перед вентилем. Вісь Z дивиться на вентиль")]
    [SerializeField] private Transform viewPoint;
    [Tooltip("Скільки секунд вентиль розганяється до швидкості")]
    [SerializeField] private float responseTime = 0.25f;
    [Tooltip("Скільки секунд утримувати вентиль у кінці, щоб вийти автоматично")]
    [SerializeField] private float autoExitDelay = 0.5f;

    private PlayerControls controls;
    private bool active;
    private bool closeRequested;

    public Transform ViewPoint => viewPoint;
    public float ValveProgress => door != null ? door.ValveProgress : 0f;
    private void Awake()
    {
        controls = new PlayerControls();
        if (door == null) door = GetComponentInParent<ArmoredDoorController>();
    }

    private void OnEnable()
    {
        controls.Player.Enable();
        controls.UI.Enable();
        controls.UI.Close.performed += OnClose;
    }

    private void OnDisable()
    {
        controls.UI.Close.performed -= OnClose;
        controls.UI.Disable();
        controls.Player.Disable();
        if (ActiveValve == this) ActiveValve = null;
        active = false;
    }

    private void OnClose(InputAction.CallbackContext ctx)
    {
        if (active) closeRequested = true;
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (active) return;

        if (door == null || viewPoint == null)
        {
            Debug.LogError("ArmoredDoorValve: не призначено Door або View Point", this);
            return;
        }
        if (PlayerControlLock.Instance == null)
        {
            Debug.LogError("PlayerControlLock не знайдено на сцені.", this);
            return;
        }

        if (!door.IsUnlocked)
        {
            door.Say("Заблоковано. Спочатку введіть код доступу");
            return;
        }

        if (!door.CanInteract(out string reason))
        {
            door.Say(reason);
            return;
        }

        StartCoroutine(Session());
    }

    public CursorIconType GetCursorIconType()
    {
        if (door == null) return CursorIconType.Default;
        return door.IsUnlocked ? CursorIconType.Valve : CursorIconType.LockedDoor;
    }

    public string GetInteractionPrompt()
    {
        if (door == null) return "[Е] ВЗАЄМОДІЯ";
        return door.IsUnlocked ? "[Е] КРУТИТИ ВЕНТИЛЬ" : "[ЗАБЛОКОВАНО]";
    }

    private IEnumerator Session()
    {
        active = true;
        ActiveValve = this;
        closeRequested = false;

        yield return PlayerControlLock.Instance.FocusRoutine(this, viewPoint, 0.5f, false);

        float smoothed = 0f;
        float endTimer = 0f;

        while (!closeRequested)
        {
            // A = -1 ліворуч (засуви відкрити), D = +1 праворуч
            float x = controls.Player.Move.ReadValue<Vector2>().x;
            smoothed = Mathf.MoveTowards(smoothed, x, Time.deltaTime / Mathf.Max(responseTime, 0.01f));

            if (Mathf.Abs(smoothed) > 0.01f)
            {
                bool ok = door.SetValveProgress(door.ValveProgress - smoothed * door.ValveSpeed * Time.deltaTime);
                if (!ok) smoothed = 0f;
            }

            // Упор до кінця: автовихід
            bool openEnd = x < -0.1f && door.ValveProgress >= 0.999f;
            bool closedEnd = x > 0.1f && door.ValveProgress <= 0.001f;

            if (openEnd || closedEnd)
            {
                endTimer += Time.deltaTime;
                if (endTimer >= autoExitDelay)
                {
                    door.Say(openEnd ? "Засуви відведено. Можна відкривати шлюз" : "Шлюз герметично заблоковано");
                    break;
                }
            }
            else
            {
                endTimer = 0f;
            }

            yield return null;
        }

        if (ActiveValve == this) ActiveValve = null;
        yield return PlayerControlLock.Instance.ReleaseRoutine(this, 0.4f);
        active = false;
    }
}