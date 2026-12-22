using System.Collections.Generic;
using UnityEngine;

// Статичне сховище того, що має пережити перезавантаження сцени Hub під час повторного запуску зміни:
// зерно паролів, які двері вже розшифровано, номер зміни, лічильник «допомоги ангелу».
// Нова гра (і кожен новий запуск Play Mode) починається з порожнього стану.
public static class RunState
{
    public static bool HasSession { get; private set; }
    public static int SessionSeed { get; private set; }
    public static int CodesShiftIndex { get; private set; }

    // doorId розшифрованих дверей (ту саму множину веде DoorCodeManager.Reveal)
    public static readonly HashSet<string> Revealed = new();

    // true між зривом і моментом, коли Hub знову завантажено й екран світлішає
    public static bool Restarting;
    public static int ResumeShift;
    public static int AngelHelpCount;
    public static bool AngelReported;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Clear();

    // Перший запуск у сесії: DoorCodeManager записує, з яким зерном згенеровано паролі
    public static void BeginSession(int seed, int codesShiftIndex)
    {
        HasSession = true;
        SessionSeed = seed;
        CodesShiftIndex = codesShiftIndex;
    }

    // Нова гра (наприклад з головного меню)
    public static void Clear()
    {
        HasSession = false;
        SessionSeed = 0;
        CodesShiftIndex = 0;
        Revealed.Clear();
        Restarting = false;
        ResumeShift = 0;
        AngelHelpCount = 0;
        AngelReported = false;
    }
}