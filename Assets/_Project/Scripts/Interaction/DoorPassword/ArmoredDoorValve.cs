using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class ArmoredDoorValve : MonoBehaviour, IInteractable
{
    [SerializeField] private ArmoredDoorController door;
    [Tooltip("Ïîðîæí³é îá'ºêò ïåðåä âåíòèëåì. Éîãî ñèíÿ â³ñü Z ìàº äèâèòèñü ÍÀ âåíòèëü")]
    [SerializeField] private Transform viewPoint;

    private PlayerControls controls;
    private bool active;
    private bool closeRequested;

    private void Awake() => controls = new PlayerControls();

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

        if (!door.IsUnlocked)
        {
            door.Say("ÇÀÁËÎÊÎÂÀÍÎ. ÂÂÅÄ²ÒÜ ÊÎÄ ÄÎÑÒÓÏÓ");
            return;
        }

        if (!door.CanInteract(out string reason))
        {
            door.Say(reason);
            return;
        }

        StartCoroutine(Session());
    }

    public CursorIconType GetCursorIconType() =>
        door.IsUnlocked ? CursorIconType.Door : CursorIconType.LockedDoor;

    private IEnumerator Session()
    {
        active = true;
        closeRequested = false;

        yield return PlayerControlLock.Instance.FocusRoutine(this, viewPoint, 0.5f, false);

        while (!closeRequested)
        {
            // A = -1 â³ä÷èíÿº, D = +1 çà÷èíÿº
            float x = controls.Player.Move.ReadValue<Vector2>().x;

            if (Mathf.Abs(x) > 0.1f)
            {
                door.SetValveProgress(door.ValveProgress - x * door.ValveSpeed * Time.deltaTime);
            }

            yield return null;
        }

        yield return PlayerControlLock.Instance.ReleaseRoutine(this, 0.4f);
        active = false;
    }
}