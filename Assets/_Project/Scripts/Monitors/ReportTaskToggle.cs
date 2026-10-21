using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Інтерактивний пункт-чекбокс для форми звіту штабу (Форма № 84-B).
/// При кліку перемикає спрайт між taskX_default (порожній квадратик)
/// та taskX_active (заповнений зелений квадратик).
/// </summary>
[AddComponentMenu("Echo-OS/Report Task Toggle")]
public class ReportTaskToggle : MonoBehaviour
{
    [Header("UI Компоненти")]
    public Image taskImage;
    public Button taskButton;

    [Header("Спрайти станів")]
    public Sprite sprDefault; // taskX_default.png (не обрано)
    public Sprite sprActive;  // taskX_active.png (обрано)

    [Header("Звук кліку (опціонально)")]
    public AudioClip toggleSound;

    public bool IsChecked { get; private set; } = false;

    private void Awake()
    {
        if (taskImage == null) taskImage = GetComponent<Image>();
        if (taskButton == null) taskButton = GetComponent<Button>();
    }

    private void Start()
    {
        if (taskButton != null)
        {
            taskButton.onClick.RemoveListener(Toggle);
            taskButton.onClick.AddListener(Toggle);
        }
        UpdateVisuals();
    }

    public void Toggle()
    {
        SetChecked(!IsChecked);

        if (toggleSound != null && Camera.main != null)
        {
            AudioSource.PlayClipAtPoint(toggleSound, Camera.main.transform.position, 0.7f);
        }
    }

    public void SetChecked(bool isChecked)
    {
        IsChecked = isChecked;
        UpdateVisuals();
    }

    public void UpdateVisuals()
    {
        if (taskImage != null)
        {
            taskImage.sprite = (IsChecked && sprActive != null) ? sprActive : sprDefault;
        }
    }
}
