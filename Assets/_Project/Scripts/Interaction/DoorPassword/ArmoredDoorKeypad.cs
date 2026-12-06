using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class ArmoredDoorKeypad : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    public static bool IsAnyActive { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => IsAnyActive = false;

    [SerializeField] private ArmoredDoorController door;
    [Tooltip("Порожній об'єкт перед панеллю. Його вісь Z дивиться на кнопки")]
    [SerializeField] private Transform viewPoint;
    [SerializeField] private float buttonRange = 3f;

    [Header("Зручні клавіші: Backspace або права кнопка миші")]
    [SerializeField] private bool allowClear = true;

    [Header("Звук (необов'язково, можна лишити пустим)")]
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
        if (active)
        {
            active = false;
            IsAnyActive = false;
        }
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
            door.Say("Замок уже розблоковано");
            return;
        }

        if (!door.CanInteract(out string reason))
        {
            door.Say(reason);
            return;
        }

        if (DoorCodeManager.Instance == null)
        {
            Debug.LogError("DoorCodeManager немає в сцені. Додай його на Managers у Hub.", this);
            return;
        }
        if (PlayerControlLock.Instance == null)
        {
            Debug.LogError("PlayerControlLock немає в сцені. Додай його на Player.", this);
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
        IsAnyActive = true;
        closeRequested = false;
        input = "";

        int length = DoorCodeManager.Instance.GetAsciiLength(door.DoorId);

        yield return PlayerControlLock.Instance.FocusRoutine(this, viewPoint, 0.5f, true);

        // Гарантуємо, що системний курсор розблокований і видимий для натискання кнопок
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        bool success = false;
        while (!closeRequested && !success)
        {
            bool paused = PauseMenuController.Instance != null && PauseMenuController.Instance.IsPaused;
            if (!paused)
            {
                if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
                if (!Cursor.visible) Cursor.visible = true;

                HandleInput(length);
            }

            if (input.Length >= length)
            {
                if (DoorCodeManager.Instance.CheckAscii(door.DoorId, input))
                {
                    success = true;
                }
                else
                {
                    Debug.Log($"[Keypad {door.DoorId}] Неправильний код: {input}");
                    Play(errorClip);
                    yield return new WaitForSeconds(0.8f);
                    input = "";
                }
            }

            yield return null;
        }

        if (success)
        {
            Debug.Log($"[Keypad {door.DoorId}] Код прийнято, замок розблоковано");
            Play(successClip);
            door.Unlock();                       // Самі двері не відчиняються
            yield return new WaitForSeconds(0.7f);
        }

        input = "";

        yield return PlayerControlLock.Instance.ReleaseRoutine(this, 0.4f);
        active = false;
        IsAnyActive = false;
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
                Debug.Log($"[Keypad {door.DoorId}] Введення очищено");
                return;
            }
        }

        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;

        Camera cam = Camera.main;
        if (cam == null)
        {
            Debug.LogError("[Keypad] Camera.main не знайдено: потрібен тег MainCamera", this);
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

            if (h.collider.CompareTag("Player")) continue;                 // крізь гравця
            if (h.collider.transform.IsChildOf(transform)) continue;       // панель рамки не блокує кнопки
            break;                                                         // інша стіна блокує клік
        }

        if (button == null)
        {
            if (debugClicks)
            {
                string names = hits.Length == 0 ? "нічого" : string.Join(", ", System.Array.ConvertAll(hits, x => x.collider.name));
                Debug.Log($"[Keypad] Клік не влучив у кнопку. Перший об'єкт: {names}");
            }
            return;
        }

        if (debugClicks) Debug.Log($"[Keypad] Натиснуто {button.name} (цифра {button.Digit})");

        button.Press();
        Play(buttonClip);

        if (input.Length < length) input += button.Digit.ToString();
    }

    private void Play(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }
}
