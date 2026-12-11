using UnityEngine;

/// <summary>
/// Інтерактивний об'єкт монітора в 3D просторі.
/// При натисканні на нього (клавіша E), гравець сідає в крісло оператора (WorkstationChair),
/// а комп'ютер вмикає свій інтерфейс.
/// </summary>
public class MonitorInteractable : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [SerializeField] private MonitorType monitorType;

    [Tooltip("ID локації для CameraFeed")]
    [SerializeField] private string locationId;

    [Header("Прив'язка до крісла")]
    [Tooltip("Посилання на крісло. Якщо не вказано, шукає WorkstationChair автоматично")]
    [SerializeField] private WorkstationChair workstationChair;

    public MonitorType Type => monitorType;
    public string LocationId => locationId;

    public WorkstationChair GetWorkstationChair()
    {
        if (workstationChair != null) return workstationChair;
        if (WorkstationChair.Instance != null) return WorkstationChair.Instance;
        return Object.FindFirstObjectByType<WorkstationChair>();
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (MonitorPowerGate.PowerOut) return;
        WorkstationChair chair = GetWorkstationChair();

        // 1. Сідаємо в крісло робочого місця!
        if (chair != null)
        {
            chair.Interact(interactor);
            return;
        }

        // 2. Якщо крісла з якоїсь причини немає, напряму відкриваємо UI
        if (MonitorUIController.Instance != null)
        {
            MonitorUIController.Instance.OpenMonitor(monitorType, locationId, transform);
        }
    }

    public CursorIconType GetCursorIconType() =>
    MonitorPowerGate.PowerOut ? CursorIconType.LockedDoor : CursorIconType.Monitor;

    public string GetInteractionPrompt() =>
    MonitorPowerGate.PowerOut ? "[НЕМАЄ ЖИВЛЕННЯ]" : "[E] ТЕРМІНАЛ";
}