using UnityEngine;

public class MonitorInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private MonitorType monitorType;

    [Tooltip("Тільки для типу CameraFeed - яку локацію показує саме цей монітор (наприклад \"Vitryaky\")")]
    [SerializeField] private string locationId;

    // Публічні властивості потрібні WorkstationChair: він бере з монітора тип і локацію
    public MonitorType Type => monitorType;
    public string LocationId => locationId;

    public void Interact(PlayerInteractor interactor)
    {
        MonitorUIController.Instance.OpenMonitor(monitorType, locationId, transform);
    }

    public CursorIconType GetCursorIconType() => CursorIconType.Monitor;
}