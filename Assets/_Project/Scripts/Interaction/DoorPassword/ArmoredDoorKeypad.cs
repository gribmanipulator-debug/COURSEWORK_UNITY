using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class ArmoredDoorKeypad : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [SerializeField] private ArmoredDoorController door;
    [Tooltip("������� ��'��� ����� �������. ���� ���� ��� Z �� �������� �� ������")]
    [SerializeField] private Transform viewPoint;
    [SerializeField] private float buttonRange = 3f;

    [Header("������� �������: Backspace ��� ����� ������ ����")]
    [SerializeField] private bool allowClear = true;

    [Header("���� (������'������, ����� ������ �����)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip buttonClip;
    [SerializeField] private AudioClip successClip;
    [SerializeField] private AudioClip errorClip;

    [SerializeField] private bool debugClicks = true;

    private PlayerControls controls;
    private string input = "";
    private bool active;
    private bool closeRequested;

    public Transform ViewPoint => viewPoint;
    private void Awake() => controls = new PlayerControls();

    private void OnEnable()
    {
        controls.UI.Enable();
        controls.UI.Close.performed += OnClose;
    }

    private void OnDisable()
    {
        controls.UI.Close.performed -= OnClose;
        controls.UI.Disable();
    }

    private void OnClose(InputAction.CallbackContext ctx)
    {
        if (active) closeRequested = true;
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (active) return;

        if (door.IsUnlocked)
        {
            door.Say("������ ��� ���������");
            return;
        }

        if (!door.CanInteract(out string reason))
        {
            door.Say(reason);
            return;
        }

        if (DoorCodeManager.Instance == null)
        {
            Debug.LogError("DoorCodeManager ���� � ����. ����� ���� �� Managers � Hub.", this);
            return;
        }
        if (PlayerControlLock.Instance == null)
        {
            Debug.LogError("PlayerControlLock ���� � ����. ����� ���� �� Player.", this);
            return;
        }

        StartCoroutine(Session());
    }

    public CursorIconType GetCursorIconType() =>
        door != null && door.IsUnlocked ? CursorIconType.Default : CursorIconType.Keypad;

    public string GetInteractionPrompt() =>
        door != null && door.IsUnlocked ? "" : "[Е] ВВЕСТИ КОД";

    private IEnumerator Session()
    {
        active = true;
        closeRequested = false;
        input = "";

        int length = DoorCodeManager.Instance.GetAsciiLength(door.DoorId);

        yield return PlayerControlLock.Instance.FocusRoutine(this, viewPoint, 0.5f, true);

        bool success = false;
        while (!closeRequested && !success)
        {
            HandleInput(length);

            if (input.Length >= length)
            {
                if (DoorCodeManager.Instance.CheckAscii(door.DoorId, input))
                {
                    success = true;
                }
                else
                {
                    Debug.Log($"[Keypad {door.DoorId}] ������������ ���: {input}");
                    Play(errorClip);
                    yield return new WaitForSeconds(0.8f);
                    input = "";
                }
            }

            yield return null;
        }

        if (success)
        {
            Debug.Log($"[Keypad {door.DoorId}] ��� ����������, ���� �������������");
            Play(successClip);
            door.Unlock();                       // ���� ������ �����������
            yield return new WaitForSeconds(0.7f);
        }

        input = "";

        yield return PlayerControlLock.Instance.ReleaseRoutine(this, 0.4f);
        active = false;
    }

    private void HandleInput(int length)
    {
        if (allowClear && input.Length > 0)
        {
            bool backspace = Keyboard.current != null && Keyboard.current.backspaceKey.wasPressedThisFrame;
            bool rightClick = Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;

            if (backspace || rightClick)
            {
                input = "";
                Debug.Log($"[Keypad {door.DoorId}] ������� �������");
                return;
            }
        }

        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;

        Camera cam = Camera.main;
        if (cam == null)
        {
            Debug.LogError("[Keypad] Camera.main �� ��������: ������ ��� MainCamera", this);
            return;
        }

        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        RaycastHit[] hits = Physics.RaycastAll(ray, buttonRange, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        KeypadButton3D button = null;
        foreach (RaycastHit h in hits)
        {
            KeypadButton3D b = h.collider.GetComponentInParent<KeypadButton3D>();
            if (b != null) { button = b; break; }

            if (h.collider.CompareTag("Player")) continue;                 // ��� �������
            if (h.collider.transform.IsChildOf(transform)) continue;       // ������ ����� �� ������� ������
            break;                                                         // ���� ���� ����� �� �����
        }

        if (button == null)
        {
            if (debugClicks)
            {
                string names = hits.Length == 0 ? "�����" : string.Join(", ", System.Array.ConvertAll(hits, x => x.collider.name));
                Debug.Log($"[Keypad] ��� �� ������ � ������. ������ ������: {names}");
            }
            return;
        }

        if (debugClicks) Debug.Log($"[Keypad] ��������� {button.name} (����� {button.Digit})");

        button.Press();
        Play(buttonClip);

        if (input.Length < length) input += button.Digit.ToString();
    }

    private void Play(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }
}