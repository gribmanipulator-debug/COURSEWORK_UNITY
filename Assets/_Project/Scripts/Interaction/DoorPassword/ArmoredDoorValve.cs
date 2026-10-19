using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class ArmoredDoorValve : MonoBehaviour, IInteractable
{
    [SerializeField] private ArmoredDoorController door;
    [Tooltip("Порожній об'єкт перед вентилем. Його синя вісь Z має дивитись НА вентиль")]
    [SerializeField] private Transform viewPoint;
    [Tooltip("Скільки секунд вентиль розганяється й гальмується (менше = різкіше)")]
    [SerializeField] private float responseTime = 0.25f;

    private PlayerControls controls;
    private bool active;
    private bool closeRequested;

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
    }

    private void OnClose(InputAction.CallbackContext ctx)
    {
        if (active) closeRequested = true;
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (active) return;

        if (door == null || viewPoint == null || PlayerControlLock.Instance == null)
        {
            Debug.LogError("ArmoredDoorValve: заповни Door і View Point, а PlayerControlLock має бути на Player", this);
            return;
        }

        if (!door.IsUnlocked)
        {
            door.Say("ЗАБЛОКОВАНО. ВВЕДІТЬ КОД ДОСТУПУ");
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
        return door.IsUnlocked ? CursorIconType.Door : CursorIconType.LockedDoor;
    }

    private IEnumerator Session()
    {
        active = true;
        closeRequested = false;

        yield return PlayerControlLock.Instance.FocusRoutine(this, viewPoint, 0.5f, false);

        float smoothed = 0f;

        while (!closeRequested)
        {
            // A = -1 відкручує (засуви відходять), D = +1 закручує
            float x = controls.Player.Move.ReadValue<Vector2>().x;
            smoothed = Mathf.MoveTowards(smoothed, x, Time.deltaTime / Mathf.Max(responseTime, 0.01f));

            if (Mathf.Abs(smoothed) > 0.01f)
            {
                bool ok = door.SetValveProgress(door.ValveProgress - smoothed * door.ValveSpeed * Time.deltaTime);
                if (!ok) smoothed = 0f;
            }

            yield return null;
        }

        yield return PlayerControlLock.Instance.ReleaseRoutine(this, 0.4f);
        active = false;
    }
}