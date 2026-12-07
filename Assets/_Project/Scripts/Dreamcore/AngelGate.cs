using UnityEngine;

// Ставиться в префаб лабіринту, у якому має бути «зустріч з ангелом-оком» (зміна 2).
// Поки гравець не зустріне око, портал назад закритий. Інші префаби лабіринтів цього компонента не мають,
// тому на змінах 3 і 4 портал нічим не заблокований.
// Саму зустріч фіксує ShiftLogTrigger з ключем angel навколо ока.
public class AngelGate : MonoBehaviour
{
    [Tooltip("Ключ ShiftLog, який відкриває портал. Той самий, що записує ShiftLogTrigger біля ока")]
    [SerializeField] private string requiredKey = "angel";

    [TextArea(2, 4)]
    [Tooltip("Текст, коли портал зачиняється")]
    [SerializeField] private string closedMessage = "ВИХІД ЗАЧИНЕНО. ЩОСЬ КЛИЧЕ ТЕБЕ ГЛИБШЕ";

    [TextArea(2, 4)]
    [Tooltip("Текст, коли око знайдено і портал відкрито. Сюди пізніше можна вставити слова ока про організацію")]
    [SerializeField] private string openedMessage = "ВИХІД ВІДКРИТО";

    private PortalLock portalLock;

    private void Start()
    {
        portalLock = FindFirstObjectByType<PortalLock>();
        if (portalLock == null)
        {
            Debug.LogWarning("[AngelGate] У сцені Дрімкору немає PortalLock біля порталу назад.", this);
            return;
        }

        // Якщо гравець уже зустрів око на цій зміні, повторно не закриваємо
        if (ShiftLog.Instance != null && ShiftLog.Instance.Has(requiredKey)) return;

        portalLock.Arm(requiredKey, closedMessage, openedMessage);
    }

    private void OnDestroy()
    {
        if (portalLock != null) portalLock.Disarm();
    }
}