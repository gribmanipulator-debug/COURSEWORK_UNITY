// Перевірка роз’єму.

using UnityEngine;

public class WireSocket : MonoBehaviour
{
    [Header("Socket Settings")]
    [SerializeField] private int socketId;
    [SerializeField] private int correctWireId;
    [SerializeField] private Transform snapPoint;

    private bool isOccupied;

    public int SocketId => socketId;
    public bool IsOccupied => isOccupied;

    // Штекер фіксуємо в snapPoint або в позиції самого роз’єму.
    public Vector3 ConnectionPosition =>
        snapPoint != null ? snapPoint.position : transform.position;

    // Генератор передає сюди номер правильного дроту.
    public void SetCorrectWireId(int newId)
    {
        correctWireId = newId;
    }
    // Спочатку перевіряємо зайнятість, потім номер дроту.
    public bool TryConnect(int wireId)
    {
        if (isOccupied)
            return false;

        if (wireId != correctWireId)
        {
            Debug.Log("[WirePuzzle] Wrong connection!");
            return false;
        }

        // Лише успішне підключення змінює стан роз’єму.
        isOccupied = true;

        Debug.Log("[WirePuzzle] Correct connection: " + wireId);
        return true;
    }

    // Звільняємо роз’єм, зберігаючи правильну відповідь.
    public void ResetSocket()
    {
        isOccupied = false;
        Debug.Log("[WireSocket] Released: " + name);
    }
}
