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

        GUILayout.BeginArea(new Rect(10, 10, 360, 400), GUI.skin.box);
        GUILayout.Label("КОДИ ДВЕРЕЙ (F1: сховати)");
        if (DoorCodeManager.Instance != null)
        {
            foreach (string line in DoorCodeManager.Instance.DebugLines())
                GUILayout.Label(line);
        }

        if (ShiftManager.Instance != null && GUILayout.Button("Закрити всі завдання зміни"))
            ShiftManager.Instance.DebugCompleteAllShiftTasks();

        ArmoredDoorController[] doors = FindObjectsByType<ArmoredDoorController>(FindObjectsSortMode.None);
        if (doors.Length > 0)
        {
            GUILayout.Space(6);
            GUILayout.Label("Відчинити двері (навіть недоступні):");
            foreach (ArmoredDoorController door in doors)
            {
                if (door != null && GUILayout.Button($"Відчинити: {door.DoorId}"))
                    door.DebugForceOpen();
            }
        }

        GUILayout.EndArea();
    }
#endif
}