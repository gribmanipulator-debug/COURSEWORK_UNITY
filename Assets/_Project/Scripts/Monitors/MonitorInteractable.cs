//Дозволяє натискати на монітор на Е і міняє курсор
//чіпляється на монітори
using UnityEngine;

public class MonitorInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private MonitorType monitorType;

    [Tooltip("Тільки для типу CameraFeed - яку локацію показує саме цей монітор")]
    [SerializeField] private string locationId;

    public void Interact(PlayerInteractor interactor)
    {
        MonitorUIController.Instance.OpenMonitor(monitorType, locationId, transform);
    }

    public CursorIconType GetCursorIconType() => CursorIconType.Monitor;
}