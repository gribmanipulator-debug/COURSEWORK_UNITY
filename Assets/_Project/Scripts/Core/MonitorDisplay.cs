//Показує стан вимірів на моніторах
//(ще не дороблено!!!)
using UnityEngine;
using TMPro;

public class MonitorDisplay : MonoBehaviour
{
    [SerializeField] private string locationId;
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private GameObject anomalyIndicator;

    private void Update()
    {
        LocationState state = GameStateManager.Instance.GetState(locationId);
        if (state == null) return;

        statusText.text = state.hasAnomaly ? "АНОМАЛІЯ ВИЯВЛЕНА" : "Норма";
        anomalyIndicator.SetActive(state.hasAnomaly);
    }
}