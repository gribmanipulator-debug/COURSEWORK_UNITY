using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Керує ручним вибором розблокованого сектора на вкладці «ЗВІТ».
/// Підтримує як випадаючий список (TMP_Dropdown), так і ретро-перемикач зі стрілками [ < ] СЕКТОР [ > ].
/// </summary>
[AddComponentMenu("Echo-OS/Report Sector Selector")]
public class ReportSectorSelector : MonoBehaviour
{
    [Header("Варіант А: Через випадаючий список (TMP_Dropdown)")]
    public TMP_Dropdown sectorDropdown;

    [Header("Варіант Б: Через стрілки [ < ] та [ > ]")]
    public Button btnPrev;
    public Button btnNext;
    public Button btnClickArea; // Опціонально: клік по всій панелі також гортає вперед
    public TextMeshProUGUI textCurrentSector;

    [Header("Список секторів")]
    public string[] sectorNames = new string[]
    {
        "Сектор 01 // Поле Вітряків (Windmills)",
        "Сектор 02 // Коридори Станції (Corridors)",
        "Сектор 03 // Вулиця та Вежа (Street)",
        "Сектор 04 // Засекречений Вузол (Secret)"
    };

    public int CurrentSectorIndex { get; private set; } = 0;
    public string SelectedSectorName => (sectorNames != null && CurrentSectorIndex >= 0 && CurrentSectorIndex < sectorNames.Length) 
        ? sectorNames[CurrentSectorIndex] 
        : "";

    private void Start()
    {
        // Налаштування TMP_Dropdown
        if (sectorDropdown != null)
        {
            sectorDropdown.ClearOptions();
            var options = new System.Collections.Generic.List<string>(sectorNames);
            sectorDropdown.AddOptions(options);
            sectorDropdown.value = CurrentSectorIndex;
            sectorDropdown.onValueChanged.RemoveListener(OnDropdownChanged);
            sectorDropdown.onValueChanged.AddListener(OnDropdownChanged);
        }

        // Налаштування кнопок-стрілок
        if (btnPrev != null)
        {
            btnPrev.onClick.RemoveListener(SelectPrev);
            btnPrev.onClick.AddListener(SelectPrev);
        }
        if (btnNext != null)
        {
            btnNext.onClick.RemoveListener(SelectNext);
            btnNext.onClick.AddListener(SelectNext);
        }
        if (btnClickArea != null)
        {
            btnClickArea.onClick.RemoveListener(SelectNext);
            btnClickArea.onClick.AddListener(SelectNext);
        }

        UpdateVisuals();
    }

    private void OnDropdownChanged(int index)
    {
        CurrentSectorIndex = index;
        UpdateVisuals();
    }

    public void SelectPrev()
    {
        if (sectorNames == null || sectorNames.Length == 0) return;
        CurrentSectorIndex = (CurrentSectorIndex - 1 + sectorNames.Length) % sectorNames.Length;
        if (sectorDropdown != null) sectorDropdown.value = CurrentSectorIndex;
        UpdateVisuals();
    }

    public void SelectNext()
    {
        if (sectorNames == null || sectorNames.Length == 0) return;
        CurrentSectorIndex = (CurrentSectorIndex + 1) % sectorNames.Length;
        if (sectorDropdown != null) sectorDropdown.value = CurrentSectorIndex;
        UpdateVisuals();
    }

    public void UpdateVisuals()
    {
        if (textCurrentSector != null && sectorNames != null && sectorNames.Length > 0)
        {
            textCurrentSector.text = sectorNames[CurrentSectorIndex];
        }
    }
}
