// Керує виявленням об'єктів для взаємодії за допомогою рейкасту
// Вішається на CameraHolder або Player
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

public class PlayerInteractor : MonoBehaviour
{
    [Header("Налаштування рейкасту")]
    [SerializeField] private float interactRange = 3f;
    [SerializeField] private LayerMask interactableLayer;
    [SerializeField] private LayerMask carryableLayer;

    [Header("Іконки прицілу")]
    [SerializeField] private Image crosshairImage;
    [SerializeField] private List<CursorIconMapping> iconMappings;

    [Header("Текстові підказки дій (над інвентарем)")]
    [Tooltip("Елемент тексту над інвентарем для відображення підказки: [E] ПІДНЯТИ, [ПКМ] ТЯГНУТИ тощо")]
    [SerializeField] private TextMeshProUGUI interactionPromptText;

    [Tooltip("Колір тексту для звичайних дій (зелений фосфор #48F326 / #4AF626)")]
    [SerializeField] private Color defaultPromptColor = new Color(0.29f, 0.96f, 0.15f, 1f);

    [Tooltip("Колір тексту для дій підняття та перенесення (жовтий курсор #BDAB54)")]
    [SerializeField] private Color yellowPromptColor = new Color(189f / 255f, 171f / 255f, 84f / 255f, 1f);

    [Tooltip("Колір тексту для заблокованих дій (червоний/кораловий #9B4C3C / #FF4A4A)")]
    [SerializeField] private Color lockedPromptColor = new Color(1f, 0.29f, 0.29f, 1f);

    [Tooltip("Налаштування тексту для кожного типу курсору")]
    [SerializeField] private List<CursorPromptMapping> promptMappings = new List<CursorPromptMapping>();

    [Header("Підсвічування контуру (Outline)")]
    [Tooltip("Матеріал контуру. Якщо не призначено в Inspector, завантажиться автоматично")]
    [SerializeField] private Material outlineMaterial;

    private Camera cam;
    private PlayerControls controls;
    private IInteractable currentTarget;
    private Dictionary<CursorIconType, Sprite> iconLookup;
    private Dictionary<CursorIconType, CursorPromptMapping> promptLookup;
    private CursorIconType currentIconType = CursorIconType.Default;
    private ItemOutline currentHighlightedItem;

    private void Awake()
    {
        cam = GetComponentInChildren<Camera>();
        if (cam == null) cam = Camera.main;
        controls = new PlayerControls();

        if (outlineMaterial == null)
        {
            #if UNITY_EDITOR
            outlineMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_ItemOutline.mat");
            #endif
        }

        // Ініціалізація іконок (ігноруємо null-спрайти, щоб приціл не перетворювався на білий квадрат)
        iconLookup = new Dictionary<CursorIconType, Sprite>();
        if (iconMappings != null)
        {
            foreach (CursorIconMapping mapping in iconMappings)
            {
                if (mapping.sprite != null)
                {
                    iconLookup[mapping.type] = mapping.sprite;
                }
            }
        }

        // Автозавантаження іконок Valve та Keypad, якщо вони ще не призначені або зникли
        if (!iconLookup.ContainsKey(CursorIconType.Valve))
        {
            Sprite s = LoadCrosshairSprite("valve") ?? LoadCrosshairSprite("Valve") ?? LoadCrosshairSprite("open");
            if (s == null) iconLookup.TryGetValue(CursorIconType.Door, out s);
            if (s == null) iconLookup.TryGetValue(CursorIconType.Default, out s);
            if (s != null) iconLookup[CursorIconType.Valve] = s;
        }
        if (!iconLookup.ContainsKey(CursorIconType.Keypad))
        {
            Sprite s = LoadCrosshairSprite("keypad") ?? LoadCrosshairSprite("Keypad") ?? LoadCrosshairSprite("code") ?? LoadCrosshairSprite("open");
            if (s == null) iconLookup.TryGetValue(CursorIconType.PickupItem, out s);
            if (s == null) iconLookup.TryGetValue(CursorIconType.Default, out s);
            if (s != null) iconLookup[CursorIconType.Keypad] = s;
        }

        // Автопошук тексту підказки, якщо не призначено вручну в Inspector
        if (interactionPromptText == null)
        {
            GameObject promptGo = GameObject.Find("Text_InteractionPrompt");
            if (promptGo != null)
            {
                interactionPromptText = promptGo.GetComponent<TextMeshProUGUI>();
            }
            else
            {
                Canvas canvas = Object.FindFirstObjectByType<Canvas>();
                if (canvas != null)
                {
                    GameObject go = new GameObject("Text_InteractionPrompt", typeof(RectTransform));
                    go.transform.SetParent(canvas.transform, false);
                    RectTransform rt = go.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0.5f, 0f);
                    rt.anchorMax = new Vector2(0.5f, 0f);
                    rt.pivot = new Vector2(0.5f, 0f);
                    rt.anchoredPosition = new Vector2(0f, 165f);
                    rt.sizeDelta = new Vector2(500f, 35f);

                    interactionPromptText = go.AddComponent<TextMeshProUGUI>();
                    interactionPromptText.alignment = TextAlignmentOptions.Center;
                    interactionPromptText.fontSize = 20f;
                    interactionPromptText.fontStyle = FontStyles.Bold;
                    interactionPromptText.color = defaultPromptColor;
                    go.SetActive(false);
                }
            }
        }

        SetupPromptLookup();

        // Початковий стан: приховано
        if (interactionPromptText != null)
        {
            interactionPromptText.text = "";
            interactionPromptText.gameObject.SetActive(false);
        }
    }

    private Sprite LoadCrosshairSprite(string spriteName)
    {
#if UNITY_EDITOR
        string path = $"Assets/_Project/UI/Crosshair/{spriteName}.png";
        return UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(path);
#else
        return null;
#endif
    }

    private void SetupPromptLookup()
    {
        promptLookup = new Dictionary<CursorIconType, CursorPromptMapping>();

        // Якщо в інспекторі задано список, беремо його
        if (promptMappings != null)
        {
            foreach (var m in promptMappings)
            {
                promptLookup[m.type] = m;
            }
        }

        // Забезпечуємо наявність стандартних дефолтних текстів та кольорів для всіх станів
        EnsurePrompt(CursorIconType.Default, "", defaultPromptColor);
        EnsurePrompt(CursorIconType.PickupItem, "[Е] ПІДНЯТИ", defaultPromptColor);
        EnsurePrompt(CursorIconType.CarryItem, "[ПКМ] ТЯГНУТИ", defaultPromptColor);
        EnsurePrompt(CursorIconType.Door, "[Е] ВІДЧИНИТИ", defaultPromptColor);
        EnsurePrompt(CursorIconType.LockedDoor, "[ЗАБЛОКОВАНО]", lockedPromptColor);
        EnsurePrompt(CursorIconType.Monitor, "[Е] ТЕРМІНАЛ", defaultPromptColor);
        EnsurePrompt(CursorIconType.Valve, "[Е] КРУТИТИ ВЕНТИЛЬ", defaultPromptColor);
        EnsurePrompt(CursorIconType.Keypad, "[Е] ВВЕСТИ КОД", defaultPromptColor);
    }

    private void EnsurePrompt(CursorIconType type, string defaultText, Color color)
    {
        if (!promptLookup.ContainsKey(type))
        {
            CursorPromptMapping mapping = new CursorPromptMapping(type, defaultText, color);
            promptLookup[type] = mapping;
        }
    }

    private void OnEnable()
    {
        if (controls != null)
        {
            controls.Player.Enable();
            controls.Player.Interact.performed += OnInteractPressed;
        }

        // Вмикаємо приціл і скидаємо його у стан за замовчуванням
        if (crosshairImage != null)
        {
            crosshairImage.gameObject.SetActive(true);
        }
        SetIcon(CursorIconType.Default, null);
    }

    private void OnDisable()
    {
        UpdateHighlight(null);
        if (controls != null)
        {
            controls.Player.Interact.performed -= OnInteractPressed;
            controls.Player.Disable();
        }
        UpdateInteractionPrompt(CursorIconType.Default, null);

        // Повністю ховаємо приціл, коли взаємодія вимкнена
        // (наприклад: наближення до кодового замка, крутіння вентиля, екран термінала)
        if (crosshairImage != null)
        {
            crosshairImage.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        CheckForInteractable();
    }

    private void CheckForInteractable()
    {
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        int combinedMask = interactableLayer | carryableLayer;

        if (Physics.Raycast(ray, out RaycastHit hit, interactRange, combinedMask))
        {
            if (!RepairPanelInput.AllowsTarget(ray, hit))
            {
                UpdateHighlight(null);
                currentTarget = null;
                SetIcon(CursorIconType.Default, null);
                return;
            }
            // Перевірка: якщо це стілець або монітор робочого місця,
            // дозволяємо взаємодію та підсвічування ТІЛЬКИ якщо гравець підійшов до стільця, а не через стіл
            WorkstationChair wsChair = hit.collider.GetComponentInParent<WorkstationChair>();
            if (wsChair == null)
            {
                MonitorInteractable wsMon = hit.collider.GetComponentInParent<MonitorInteractable>();
                if (wsMon != null) wsChair = wsMon.GetWorkstationChair();
            }

            if (wsChair != null)
            {
                Vector3 playerPos = transform.root.position;
                if (!wsChair.CanInteract(playerPos))
                {
                    // Гравець далеко або через стіл - блокуємо підсвічування та взаємодію
                    UpdateHighlight(null);
                    currentTarget = null;
                    SetIcon(CursorIconType.Default, null);
                    return;
                }
            }

            // 1. Перевірка об'єкта на наявність контуру (підсвічування)
            ItemOutline outline = null;

            // Якщо це двері (полотно або рамка) - контур беремо напряму з DoorInteractable (підсвічується саме рамка)
            DoorInteractable doorInt = hit.collider.GetComponent<DoorInteractable>()
                                      ?? hit.collider.GetComponentInParent<DoorInteractable>();
            if (doorInt != null)
            {
                outline = doorInt.GetOutline();
            }
            else
            {
                // Для інших об'єктів шукаємо ItemOutline вгору по ієрархії
                outline = hit.collider.GetComponentInParent<ItemOutline>();

                if (outline == null)
                {
                    GameObject outlineTarget = hit.collider.gameObject;

                    // Для WorkstationChair - outline на кореневий об'єкт стільця
                    WorkstationChair chair = hit.collider.GetComponent<WorkstationChair>()
                                            ?? hit.collider.GetComponentInParent<WorkstationChair>();
                    if (chair != null) outlineTarget = chair.gameObject;

                    // Для MonitorInteractable - outline на сам монітор
                    MonitorInteractable mon = hit.collider.GetComponent<MonitorInteractable>()
                                             ?? hit.collider.GetComponentInParent<MonitorInteractable>();
                    if (mon != null) outlineTarget = mon.gameObject;

                    outline = outlineTarget.GetComponent<ItemOutline>();
                    if (outline == null)
                    {
                        outline = outlineTarget.AddComponent<ItemOutline>();
                    }
                }
            }

            // Якщо матеріал ще не встановлений в outline - передаємо його
            if (outline != null && outlineMaterial != null)
                outline.SetOutlineMaterial(outlineMaterial);

            UpdateHighlight(outline);

            // 2. Об'єкти взаємодії IInteractable
            if (hit.collider.TryGetComponent(out IInteractable interactable))
            {
                currentTarget = interactable;
                CursorIconType iconType = interactable.GetCursorIconType();

                // Перевіряємо наявність персонального тексту підказки
                string prompt = null;
                if (interactable is IHasInteractionPrompt promptProvider)
                {
                    prompt = promptProvider.GetInteractionPrompt();
                }

                SetIcon(iconType, prompt);
                return;
            }

            // 3. Об'єкти для перенесення CarryableItem
            if (hit.collider.TryGetComponent(out CarryableItem carryItem))
            {
                currentTarget = null;
                SetIcon(CursorIconType.CarryItem, "[ПКМ] ТЯГНУТИ");
                return;
            }
        }

        UpdateHighlight(null);
        currentTarget = null;
        SetIcon(CursorIconType.Default, null);
    }

    private void UpdateHighlight(ItemOutline newOutline)
    {
        if (currentHighlightedItem == newOutline) return;

        // Якщо новий об'єкт уже зв'язаний у групі з поточним (стілець <-> монітори),
        // уникаємо вимикання та повторного вмикання контуру
        if (currentHighlightedItem != null && newOutline != null && currentHighlightedItem.IsLinkedWith(newOutline))
        {
            currentHighlightedItem = newOutline;
            return;
        }

        if (currentHighlightedItem != null)
        {
            currentHighlightedItem.ShowOutline(false);
        }

        currentHighlightedItem = newOutline;

        if (currentHighlightedItem != null)
        {
            currentHighlightedItem.ShowOutline(true);
        }
    }

    private void SetIcon(CursorIconType type, string promptOverride)
    {
        if (type != currentIconType)
        {
            currentIconType = type;
            if (crosshairImage != null && iconLookup != null)
            {
                Sprite sprite = null;
                if (!iconLookup.TryGetValue(type, out sprite) || sprite == null)
                {
                    iconLookup.TryGetValue(CursorIconType.Default, out sprite);
                }

                if (sprite != null)
                {
                    crosshairImage.sprite = sprite;
                }
            }
        }

        UpdateInteractionPrompt(type, promptOverride);
    }

    private void UpdateInteractionPrompt(CursorIconType type, string promptOverride)
    {
        if (interactionPromptText == null) return;

        if (type == CursorIconType.Default && string.IsNullOrEmpty(promptOverride))
        {
            if (interactionPromptText.gameObject.activeSelf)
            {
                interactionPromptText.text = "";
                interactionPromptText.gameObject.SetActive(false);
            }
            return;
        }

        string text = promptOverride;
        Color color = defaultPromptColor;

        // Визначаємо колір за типом курсору
        if (type == CursorIconType.LockedDoor || (text != null && text.Contains("ЗАБЛОКОВАНО")))
        {
            color = lockedPromptColor;
        }
        else if (promptLookup != null && promptLookup.TryGetValue(type, out var mapping))
        {
            color = mapping.textColor;
        }

        // Визначаємо текст підказки
        if (string.IsNullOrEmpty(text))
        {
            if (promptLookup != null && promptLookup.TryGetValue(type, out var mapping))
            {
                text = mapping.promptText;
            }
            else
            {
                text = GetDefaultFallbackText(type, out _);
            }
        }

        if (string.IsNullOrEmpty(text))
        {
            if (interactionPromptText.gameObject.activeSelf)
            {
                interactionPromptText.text = "";
                interactionPromptText.gameObject.SetActive(false);
            }
        }
        else
        {
            if (!interactionPromptText.gameObject.activeSelf)
            {
                interactionPromptText.gameObject.SetActive(true);
            }

            interactionPromptText.text = text;
            interactionPromptText.color = color;
        }
    }

    private string GetDefaultFallbackText(CursorIconType type, out Color color)
    {
        color = defaultPromptColor;
        switch (type)
        {
            case CursorIconType.PickupItem:
                return "[Е] ПІДНЯТИ";
            case CursorIconType.CarryItem:
                return "[ПКМ] ТЯГНУТИ";
            case CursorIconType.Door:
                return "[Е] ВІДЧИНИТИ";
            case CursorIconType.LockedDoor:
                color = lockedPromptColor;
                return "[ЗАБЛОКОВАНО]";
            case CursorIconType.Monitor:
                return "[Е] ТЕРМІНАЛ";
            case CursorIconType.Valve:
                return "[Е] КРУТИТИ ВЕНТИЛЬ";
            case CursorIconType.Keypad:
                return "[Е] ВВЕСТИ КОД";
            default:
                return "";
        }
    }

    private void OnInteractPressed(InputAction.CallbackContext ctx)
    {
        currentTarget?.Interact(this);
    }
}

[System.Serializable]
public struct CursorIconMapping
{
    public CursorIconType type;
    public Sprite sprite;
}

[System.Serializable]
public struct CursorPromptMapping
{
    public CursorIconType type;
    public string promptText;
    public Color textColor;

    public CursorPromptMapping(CursorIconType type, string promptText, Color textColor)
    {
        this.type = type;
        this.promptText = promptText;
        this.textColor = textColor;
    }
}