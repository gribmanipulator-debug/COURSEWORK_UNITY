//Панель відображення статусу аномальних вимірів UI
using UnityEngine;
using TMPro;

public class SectorStatusPanel : MonoBehaviour
{
    [System.Serializable]
    public struct SectorRow
    {
        public string locationId;
        public TextMeshProUGUI statusText;
    }

    [SerializeField] private SectorRow[] rows;

    private void OnEnable()
    {
        Refresh();
    }

    private void Refresh()
    {
        foreach (SectorRow row in rows)
        {
            LocationState state = GameStateManager.Instance.GetState(row.locationId);
            if (state == null) continue;

            row.statusText.text = state.hasAnomaly ? $"{row.locationId}: АНОМАЛІЯ" : $"{row.locationId}: норма";
        }
    }
}