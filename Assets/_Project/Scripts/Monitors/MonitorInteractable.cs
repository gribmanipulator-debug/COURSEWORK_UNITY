using UnityEngine;

/// <summary>
/// Інтерактивний об'єкт монітора в 3D просторі.
/// При взаємодії з ним (клавіша E), гравець сідає за стілець робочого місця (WorkstationChair).
/// </summary>
public class MonitorInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private MonitorType monitorType;

    [Tooltip("ID локації для CameraFeed - показує цю камеру при зумі")]
    [SerializeField] private string locationId;

    [Header("Прив'язка до стільця")]
    [Tooltip("Посилання на стілець. Якщо не вказано, знайде WorkstationChair автоматично")]
    [SerializeField] private WorkstationChair workstationChair;

    public void Interact(PlayerInteractor interactor)
    {
        // 1. Шукаємо стілець робочого місця
        WorkstationChair chair = workstationChair != null ? workstationChair : WorkstationChair.Instance;
        if (chair == null)
        {
            chair = Object.FindFirstObjectByType<WorkstationChair>();
        }

        // 2. Якщо стілець є в сцені — сідаємо за стіл!
        if (chair != null)
        {
            chair.Interact(interactor);
            return;
        }

        // 3. Запасний варіант: якщо стільця в сцені немає, відкриваємо старий контролер
        if (MonitorUIController.Instance != null)
        {
            MonitorUIController.Instance.OpenMonitor(monitorType, locationId, transform);
        }
    }

    public CursorIconType GetCursorIconType() => CursorIconType.Monitor;
}
