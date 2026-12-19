using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

// Тимчасовий скрипт для тестування: раз на секунду пише рівень стресу в CSV.
// Повісьте його на порожній об'єкт у сцені Hub, пройдіть зміну(и), а файл візьміть
// за шляхом, який з'явиться в Console (Application.persistentDataPath).
// Файл перезаписується на початку кожного запуску Play Mode, а під час зриву
// (перезавантаження Hub) дописується далі, тож лог не губиться.
public class StressLogger : MonoBehaviour
{
    [SerializeField] private float interval = 1f;

    private static bool sessionStarted;
    private static float sessionStartTime;

    private StreamWriter writer;
    private float nextWrite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => sessionStarted = false;

    private void Start()
    {
        string path = Path.Combine(Application.persistentDataPath, "stress_log.csv");

        if (!sessionStarted)
        {
            sessionStarted = true;
            sessionStartTime = Time.time;
            writer = new StreamWriter(path, false, Encoding.UTF8);
            writer.WriteLine("time_s,shift,stress");
        }
        else
        {
            writer = new StreamWriter(path, true, Encoding.UTF8);
        }

        Debug.Log("[StressLogger] Файл: " + path);
    }

    private void Update()
    {
        if (writer == null || Time.time < nextWrite) return;
        nextWrite = Time.time + interval;

        PlayerStress stress = PlayerStress.Instance;
        if (stress == null) return;

        int shift = ShiftManager.Instance != null ? ShiftManager.Instance.CurrentShift : 0;
        writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "{0:F1},{1},{2:F4}", Time.time - sessionStartTime, shift, stress.currentStress));
        writer.Flush();
    }

    private void OnDestroy()
    {
        if (writer == null) return;
        writer.Flush();
        writer.Dispose();
        writer = null;
    }
}