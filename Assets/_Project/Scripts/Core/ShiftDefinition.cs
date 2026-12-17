using System;
using UnityEngine;

public enum ShiftTaskType
{
    CollectPapers,      // всі папірці у відрі
    MopPuddles,         // всі калюжі прибрані
    DecodeSignal,       // у терміналі розшифровано код дверей doorId
    UnlockDoor,         // на клавіатурі введено правильний код дверей doorId
    EnterRecoveryZone,  // гравець зайшов у StressRecoveryZone з Location Id = doorId (порожнє = будь-яка)
    ResolveAllEvents,   // не використовується: звіт і так чекає на всі події
    Cleanliness         // і папірці, і калюжі прибрані (одне завдання «Чистота»)
}

[Serializable]
public class ShiftTask
{
    [Tooltip("Підпис лише для вас в Inspector. Текст у терміналі задає TaskItemUI")]
    public string label;
    public ShiftTaskType type;
    [Tooltip("Для DecodeSignal і UnlockDoor: Windmills, Dreamcore, Street, Secret. Для EnterRecoveryZone: Location Id зони. Порожнє = будь-який")]
    public string doorId;
    [Tooltip("Номер рядка (з нуля) у tasksList терміналу. Рядки, які жодне завдання не використовує, ховаються")]
    public int terminalIndex;
}

[Serializable]
public class ShiftEventQuota
{
    public GameEventDefinition definition;
    [Min(1)] public int count = 1;

    [Tooltip("doorId, сигнал якого має бути розшифрований, перш ніж подія зможе початись (наприклад Windmills). Порожньо = без умови")]
    public string requiresSignalFor;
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

    [Header("Стрес (частки шкали 0..1)")]
    [Tooltip("За кожен зібраний папірець")]
    public float paperStress = 0.004f;
    [Tooltip("За секунду, поки гравець миє підлогу")]
    public float moppingStressPerSecond = 0.0012f;
    [Tooltip("Одноразово, коли подія стала активною")]
    public float eventAppearStress = 0.04f;
    [Tooltip("За секунду, поки подія активна й не виправлена")]
    public float eventStressPerSecond = 0.0012f;
    [Tooltip("У скільки разів швидше росте стрес, коли подію ігнорують довго (після Resolution Window події)")]
    [Min(1f)] public float overdueStressMultiplier = 3f;
    [Tooltip("За скільки секунд після Resolution Window множник виростає до максимуму")]
    [Min(1f)] public float overdueRampSeconds = 180f;

    [Header("Звіт")]
    [Tooltip("Сектор, який гравець має обрати стрілками: 0 Вітряки, 1 Дрімкор, 2 Місто. -1 = не перевіряти")]
    public int reportSectorIndex = 1;

    public bool IsDoorOpen(string doorId)
    {
        if (openDoorIds == null) return false;
        foreach (string id in openDoorIds)
            if (string.Equals(id, doorId, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}