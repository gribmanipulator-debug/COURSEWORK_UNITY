using System;
using UnityEngine;

// Єдине місце, де зберігається, чи є живлення на моніторах.
// BlackoutController вмикає PowerOut на час блекауту. Монітори й крісло перевіряють PowerOut перед входом,
// а MonitorPowerVisual вимикає екрани.
public static class MonitorPowerGate
{
    public static bool PowerOut { get; private set; }
    public static event Action<bool> Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        PowerOut = false;
        Changed = null;
    }

    public static void Set(bool powerOut)
    {
        if (PowerOut == powerOut) return;

        PowerOut = powerOut;
        Changed?.Invoke(powerOut);
    }
}