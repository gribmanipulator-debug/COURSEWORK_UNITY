using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Елемент завдання оператора на вкладці «ЗАВДАННЯ».
/// Дозволяє гравцеві власноруч клікати на завдання для позначення виконаним
/// (закреслює текст, перемикає рамку на зелену та оновлює лічильник зміни).
/// </summary>
[AddComponentMenu("Echo-OS/Task Item UI")]
public class TaskItemUI : MonoBehaviour
{
    [Header("UI Елементи")]
    public Image backgroundImage;
    public TextMeshProUGUI taskText;
    public Button clickButton;

    [Header("Спрайти станів")]
    public Sprite sprActive; // task_active.png (бурштинова рамка)
    public Sprite sprDone;   // task_done.png (зелена рамка)

    [Header("Кольори тексту")]
    public Color colorActive = new Color(1f, 0.82f, 0.25f, 1f); // Бурштиновий / золотий
    public Color colorDone = new Color(0.35f, 0.85f, 0.45f, 0.75f); // Приглушений зелений

    [Header("Префікси позначок (ASCII)")]
    [Tooltip("Префікс активного завдання")]
    public string prefixActive = "[ ] ";
    [Tooltip("Префікс виконаного завдання (замість ✓ використовуємо стандартний X)")]
    public string prefixDone = "[X] ";

    [Header("Опис завдання")]
    [TextArea(2, 3)]
    public string taskDescription = "Дешифрувати код доступу та відкрити гермодвері до сектору";

    [Header("Аудіо (опціонально)")]
    public AudioClip checkSound;

    [Header("Керування")]
    [Tooltip("Вимкнено: завдання виконуються автоматично скриптом, гравець не може закреслювати їх вручну")]
    [SerializeField] private bool allowManualToggle = false;

    public bool IsCompleted { get; private set; } = false;

    private void Awake()
    {
        if (backgroundImage == null) backgroundImage = GetComponent<Image>();
        if (clickButton == null) clickButton = GetComponent<Button>();
        if (taskText == null) taskText = GetComponentInChildren<TextMeshProUGUI>();
    }

    private void Start()
    {
        if (clickButton != null)
        {
            clickButton.onClick.RemoveListener(ToggleComplete);
            if (allowManualToggle)
            {
                clickButton.onClick.AddListener(ToggleComplete);
            }
            clickButton.interactable = allowManualToggle;
        }
        UpdateVisuals();
    }

    /// <summary>Перемикання виконання завдання по кліку гравця</summary>
    public void ToggleComplete()
    {
        if (!allowManualToggle) return;

        SetCompleted(!IsCompleted);

        if (checkSound != null)
        {
            AudioSource.PlayClipAtPoint(checkSound, Camera.main != null ? Camera.main.transform.position : transform.position, 0.8f);
        }

        if (MainTerminalUI.Instance != null)
        {
            MainTerminalUI.Instance.OnTaskToggled();
        }
    }

    public void SetCompleted(bool done)
    {
        IsCompleted = done;
        UpdateVisuals();
    }

    public void UpdateVisuals()
    {
        if (backgroundImage != null)
        {
            if (IsCompleted && sprDone != null)
            {
                backgroundImage.sprite = sprDone;
            }
            else if (!IsCompleted && sprActive != null)
            {
                backgroundImage.sprite = sprActive;
            }
        }

        if (taskText != null)
        {
            if (IsCompleted)
            {
                taskText.color = colorDone;
                taskText.fontStyle = FontStyles.Strikethrough;
                taskText.text = $"{prefixDone}<s>{taskDescription}</s>";
            }
            else
            {
                taskText.color = colorActive;
                taskText.fontStyle = FontStyles.Normal;
                taskText.text = $"{prefixActive}{taskDescription}";
            }
        }
    }

    private void OnValidate()
    {
        // Для зручного попереднього перегляду в редакторі
        if (taskText != null && !Application.isPlaying)
        {
            taskText.text = IsCompleted ? $"{prefixDone}<s>{taskDescription}</s>" : $"{prefixActive}{taskDescription}";
        }
    }
}
