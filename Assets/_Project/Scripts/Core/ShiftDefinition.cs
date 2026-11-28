using System;
using UnityEngine;

public enum ShiftTaskType
{
    CollectPapers,      // всі папірці у відрі
    MopPuddles,         // всі калюжі прибрані
    DecodeSignal,       // у терміналі розшифровано код дверей doorId
    UnlockDoor,         // на клавіатурі введено правильний код дверей doorId
    EnterRecoveryZone,  // гравець зайшов у StressRecoveryZone (Дрімкор)
    ResolveAllEvents    // квота подій вичерпана й усі події закриті
}

[Serializable]
public class ShiftTask
{
    [Tooltip("Підпис лише для вас в Inspector. Текст у терміналі задає TaskItemUI")]
    public string label;
    public ShiftTaskType type;
    [Tooltip("Для DecodeSignal і UnlockDoor: Windmills, Dreamcore, Street або Secret")]
    public string doorId;
    [Tooltip("Номер рядка (з нуля) у tasksList терміналу, який закриває це завдання")]
    public int terminalIndex;
}

[Serializable]
public class ShiftEventQuota
{
    public GameEventDefinition definition;
    [Min(1)] public int count = 1;
}

[CreateAssetMenu(fileName = "Shift_1", menuName = "Shifts/Shift Definition")]
public class ShiftDefinition : ScriptableObject
{
    public string displayName = "Зміна 1";

    [Header("Доступні виміри (doorId)")]
    public string[] openDoorIds = { "Windmills" };

    [Header("Прибирання")]
    [Min(0)] public int paperCount = 8;
    [Min(0)] public int puddleCount = 4;

    [Header("Завдання")]
    public ShiftTask[] tasks;

    [Header("Події")]
    public ShiftEventQuota[] events;
    [Min(1)] public int maxConcurrentEvents = 2;
    [Tooltip("Секунд, які додаються до першого очікування перед першою подією")]
    [Min(0)] public float eventsStartDelay = 30f;
    [Tooltip("Скільки стресу (0..1) додається, якщо подію не виправили вчасно")]
    [Range(0f, 1f)] public float expiredEventStress = 0.15f;

    [Header("Звіт: ключ ShiftLog для кожного з 6 перемикачів (порожньо = має бути знятий)")]
    public string[] reportKeys = new string[6];

    public bool IsDoorOpen(string doorId)
    {
        if (openDoorIds == null) return false;
        foreach (string id in openDoorIds)
            if (string.Equals(id, doorId, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}