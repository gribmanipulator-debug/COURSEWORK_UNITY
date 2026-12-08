
using UnityEngine;
using UnityEngine.Events;

public class WirePuzzleController : MonoBehaviour
{
    [Header("Wires")]
    [SerializeField]
    private WirePlugDrag[] plugs =
        new WirePlugDrag[6];
    [Header("Sockets")]
    [SerializeField]
    private WireSocket[] sockets =
        new WireSocket[6];

    [Header("Events")]
    [SerializeField] private UnityEvent onSolved = new UnityEvent();

    private bool isSolved = false;
    private int lastConnectedCount = -1;

    public bool IsSolved => isSolved;

    private void Update()
    {
        if (isSolved || plugs == null || plugs.Length != 6)
            return;

        int connectedCount = 0;

        foreach (WirePlugDrag plug in plugs)
        {
            if (plug == null)
                return;

            if (plug.IsConnected)
                connectedCount++;
        }

        // Print progress only when it changes.
        if (connectedCount != lastConnectedCount)
        {
            lastConnectedCount = connectedCount;

            Debug.Log(
                $"[WirePuzzle] Connected: {connectedCount}/6"
            );
        }

        // All six wires are connected.
        if (connectedCount == plugs.Length)
        {
            CompletePuzzle();
        }
    }

    private void CompletePuzzle()
    {
        if (isSolved)
            return;

        isSolved = true;

        Debug.Log("[WirePuzzle] PUZZLE SOLVED!");

        onSolved.Invoke();
    }


    [ContextMenu("DEBUG / Reset Wire Puzzle")]
    public void ResetPuzzle()
    {
        // Free all sockets.
        foreach (WireSocket socket in sockets)
        {
            if (socket != null)
                socket.ResetSocket();
        }

        // Reset all plugs and wires.
        foreach (WirePlugDrag plug in plugs)
        {
            if (plug != null)
                plug.ResetPlug();
        }

        // Reset puzzle completion state.
        isSolved = false;
        lastConnectedCount = -1;

        Debug.Log("[WirePuzzle] Puzzle fully reset!");
    }
}
