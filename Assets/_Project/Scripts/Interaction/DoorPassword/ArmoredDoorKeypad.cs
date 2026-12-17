using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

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

    [Header("Спрайт курсора під час введення коду")]
    [Tooltip("Спрайт курсора замість системної стрілки. Якщо порожньо — береться Idle.png")]
    [SerializeField] private Sprite cursorSprite;
    [SerializeField] private Vector2 cursorSize = new Vector2(36f, 36f);
    [SerializeField] private Color cursorColor = Color.white;

    [SerializeField] private bool debugClicks = true;

    private PlayerControls controls;
    private string input = "";
    private bool active;
    private bool closeRequested;
    private GameObject cursorCanvasObj;
    private RectTransform cursorRect;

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
        SetKeypadCursorVisible(false);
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

        // Розблоковуємо мишу, але показуємо власний спрайт-курсор замість системної стрілки
        Cursor.lockState = CursorLockMode.None;
        EnsureKeypadCursorUI();
        UpdateKeypadCursor(false);

        bool success = false;
        while (!closeRequested && !success)
        {
            bool paused = PauseMenuController.Instance != null && PauseMenuController.Instance.IsPaused;
            if (!paused)
            {
                if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
                UpdateKeypadCursor(false);

                HandleInput(length);
            }
            else
            {
                UpdateKeypadCursor(true);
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
        SetKeypadCursorVisible(false);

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

    private void EnsureKeypadCursorUI()
    {
        if (cursorSprite == null)
        {
#if UNITY_EDITOR
            cursorSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/UI/Crosshair/Idle.png");
#endif
        }

        if (cursorCanvasObj != null || cursorSprite == null) return;

        cursorCanvasObj = new GameObject("Canvas_KeypadCursor");
        Canvas canvas = cursorCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150;

        GameObject imgObj = new GameObject("KeypadCursor", typeof(RectTransform));
        imgObj.transform.SetParent(cursorCanvasObj.transform, false);

        cursorRect = imgObj.GetComponent<RectTransform>();
        cursorRect.anchorMin = new Vector2(0.5f, 0.5f);
        cursorRect.anchorMax = new Vector2(0.5f, 0.5f);
        cursorRect.pivot = new Vector2(0.5f, 0.5f);
        cursorRect.sizeDelta = cursorSize;

        Image img = imgObj.AddComponent<Image>();
        img.sprite = cursorSprite;
        img.color = cursorColor;
        img.raycastTarget = false;
    }

    private void UpdateKeypadCursor(bool isPaused)
    {
        if (isPaused || cursorSprite == null)
        {
            SetKeypadCursorVisible(false);
            if (!Cursor.visible) Cursor.visible = true;
            return;
        }

        EnsureKeypadCursorUI();
        SetKeypadCursorVisible(true);
        if (Cursor.visible) Cursor.visible = false;

        if (cursorRect != null && Mouse.current != null)
        {
            cursorRect.position = Mouse.current.position.ReadValue();
        }
    }

    private void SetKeypadCursorVisible(bool visible)
    {
        if (cursorCanvasObj != null)
        {
            cursorCanvasObj.SetActive(visible);
        }
    }
}
