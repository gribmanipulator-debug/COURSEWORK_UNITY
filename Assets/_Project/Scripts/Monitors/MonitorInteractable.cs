using UnityEngine;

/// <summary>
/// Інтерактивний об'єкт монітора в 3D просторі.
/// При взаємодії з ним (клавіша E), гравець сідає за стілець робочого місця (WorkstationChair),
/// а не відкриває одразу інтерфейс.
/// </summary>
public class MonitorInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private MonitorType monitorType;

    [Tooltip("ID локації для CameraFeed")]
    [SerializeField] private string locationId;

    [Header("Прив'язка до стільця")]
    [Tooltip("Посилання на стілець. Якщо не вказано, знайде WorkstationChair автоматично")]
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
        WorkstationChair chair = GetWorkstationChair();

        // 1. Сідаємо за стілець робочого місця!
        if (chair != null)
        {
            chair.Interact(interactor);
            return;
        }

        // 2. Якщо стільця в сцені взагалі немає, запасний варіант
        if (MonitorUIController.Instance != null)
        {
            MonitorUIController.Instance.OpenMonitor(monitorType, locationId, transform);
        }
    }

    public CursorIconType GetCursorIconType() => CursorIconType.Monitor;
}
