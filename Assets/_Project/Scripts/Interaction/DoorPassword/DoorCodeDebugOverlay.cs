using UnityEngine;
using UnityEngine.InputSystem;

public class DoorCodeDebugOverlay : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private bool visible;

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
            visible = !visible;
    }

    private void OnGUI()
    {
        if (!visible) return;

        GUILayout.BeginArea(new Rect(10, 10, 360, 260), GUI.skin.box);
        GUILayout.Label("КОДИ ДВЕРЕЙ (F1: сховати)");
        if (DoorCodeManager.Instance != null)
        {
            foreach (string line in DoorCodeManager.Instance.DebugLines())
                GUILayout.Label(line);
        }

        if (ShiftManager.Instance != null && GUILayout.Button("Закрити всі завдання зміни"))
            ShiftManager.Instance.DebugCompleteAllShiftTasks();

        GUILayout.EndArea();
    }
#endif
}