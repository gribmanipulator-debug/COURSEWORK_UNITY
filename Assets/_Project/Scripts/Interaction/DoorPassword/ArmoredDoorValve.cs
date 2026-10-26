using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class ArmoredDoorValve : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [SerializeField] private ArmoredDoorController door;
    [Tooltip("������� ��'��� ����� ��������. ���� ���� ��� Z �� �������� �� �������")]
    [SerializeField] private Transform viewPoint;
    [Tooltip("������ ������ ������� ������������ � ���������� (����� = �����)")]
    [SerializeField] private float responseTime = 0.25f;
    [Tooltip("������ ������ ���������� ������� �� ����, ��� ����� �����������")]
    [SerializeField] private float autoExitDelay = 0.5f;

    private PlayerControls controls;
    private bool active;
    private bool closeRequested;

    public Transform ViewPoint => viewPoint;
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

        if (door == null || viewPoint == null)
        {
            Debug.LogError("ArmoredDoorValve: ������� Door � View Point", this);
            return;
        }
        if (PlayerControlLock.Instance == null)
        {
            Debug.LogError("PlayerControlLock ���� � ����. ����� ���� �� Player.", this);
            return;
        }

        if (!door.IsUnlocked)
        {
            door.Say("�����������. ���Ĳ�� ��� �������");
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

    public string GetInteractionPrompt()
    {
        if (door == null) return "[Е] ВЗАЄМОДІЯ";
        return door.IsUnlocked ? "[Е] КЕРУВАТИ ВЕНТИЛЕМ" : "[ЗАБЛОКОВАНО]";
    }

    private IEnumerator Session()
    {
        active = true;
        closeRequested = false;

        yield return PlayerControlLock.Instance.FocusRoutine(this, viewPoint, 0.5f, false);

        float smoothed = 0f;
        float endTimer = 0f;

        while (!closeRequested)
        {
            // A = -1 ������� (������ ��������), D = +1 �������
            float x = controls.Player.Move.ReadValue<Vector2>().x;
            smoothed = Mathf.MoveTowards(smoothed, x, Time.deltaTime / Mathf.Max(responseTime, 0.01f));

            if (Mathf.Abs(smoothed) > 0.01f)
            {
                bool ok = door.SetValveProgress(door.ValveProgress - smoothed * door.ValveSpeed * Time.deltaTime);
                if (!ok) smoothed = 0f;
            }

            // ĳ���� �� ���� � �� ����: �������� �����������
            bool openEnd = x < -0.1f && door.ValveProgress >= 0.999f;
            bool closedEnd = x > 0.1f && door.ValveProgress <= 0.001f;

            if (openEnd || closedEnd)
            {
                endTimer += Time.deltaTime;
                if (endTimer >= autoExitDelay)
                {
                    door.Say(openEnd ? "������ ²������. ����� ²������� ���в" : "���в ����������� ��������");
                    break;
                }
            }
            else
            {
                endTimer = 0f;
            }

            yield return null;
        }

        yield return PlayerControlLock.Instance.ReleaseRoutine(this, 0.4f);
        active = false;
    }
}