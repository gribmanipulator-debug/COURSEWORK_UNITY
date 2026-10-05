//Спрощений варіант
using UnityEngine;

// Прототип: вимикає світло через фіксований час (або за прямим викликом),
// вмикає назад, коли гравець "полагодив" генератор у Вітряках
public class PowerController : MonoBehaviour
{
    public static PowerController Instance { get; private set; }

    [SerializeField] private LightGroup[] lightGroups;
    [SerializeField] private float timeUntilBlackout = 30f; // секунд з початку гри - підбери під тест

    private bool blackoutActive;
    private float timer;

    private void Awake()
    {
        Instance = this;
    }

    private void Update()
    {
        if (blackoutActive) return; // уже темно - чекаємо на ремонт, таймер не йде

        timer += Time.deltaTime;
        if (timer >= timeUntilBlackout)
        {
            TriggerBlackout();
        }
    }

    public void TriggerBlackout()
    {
        if (blackoutActive) return;

        blackoutActive = true;
        foreach (LightGroup group in lightGroups) group.TurnOff();
    }

    public void RestorePower()
    {
        blackoutActive = false;
        timer = 0f;
        foreach (LightGroup group in lightGroups) group.TurnOn();
    }

    // Для ручного тесту без очікування таймера
    [ContextMenu("Test: Trigger Blackout Now")]
    private void TestBlackout() => TriggerBlackout();
}