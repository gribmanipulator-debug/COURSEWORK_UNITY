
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

    public Vector3 ConnectionPosition =>
        snapPoint != null ? snapPoint.position : transform.position;

    public void SetCorrectWireId(int newId)
    {
        correctWireId = newId;
    }
    public bool TryConnect(int wireId)
    {
        if (isOccupied)
            return false;

        if (wireId != correctWireId)
        {
            Debug.Log("[WirePuzzle] Wrong connection!");
            return false;
        }

        isOccupied = true;

        Debug.Log("[WirePuzzle] Correct connection: " + wireId);
        return true;
    }

    public void ResetSocket()
    {
        isOccupied = false;
        Debug.Log("[WireSocket] Released: " + name);
    }
}