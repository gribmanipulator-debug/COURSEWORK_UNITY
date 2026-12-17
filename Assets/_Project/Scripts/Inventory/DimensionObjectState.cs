using System.Collections.Generic;
using UnityEngine;

// Пам'ятає, де лишились предмети виміру, коли сцену вивантажено.
// Позиції зберігаються відносно кореня сцени виміру, бо PortalPreloader зсуває цей корінь на офсет.
public static class DimensionObjectState
{
    public struct Entry
    {
        public Vector3 localPosition;
        public Quaternion localRotation;
        public bool takenToHub; // предмет забрали в Hub: у виміру його вдруге створювати не можна
    }

    private static readonly Dictionary<string, Entry> entries = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => entries.Clear();

    public static bool TryGet(string key, out Entry entry) => entries.TryGetValue(key, out entry);

    public static void Set(string key, Entry entry) => entries[key] = entry;

    // Викликати, коли потрібно повернути виміри до початкового вигляду (наприклад, на початку нової зміни)
    public static void Clear() => entries.Clear();
}