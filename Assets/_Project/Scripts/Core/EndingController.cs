using System.Collections;
using UnityEngine;

// Спрощені кінцівки: після останньої зміни екран темніє й показується один із двох текстів.
public class EndingController : MonoBehaviour
{
    [SerializeField] private ShiftManager shiftManager;

    [Tooltip("Скільки разів треба заперечити зустріч з ангелом, щоб отримати другу кінцівку")]
    [SerializeField, Min(1)] private int helpThreshold = 1;

    [TextArea(3, 8)]
    [SerializeField]
    private string operatorEnding =
        "ЗМІНИ ЗАВЕРШЕНО.\nВАШІ ЗВІТИ ПРИЙНЯТО.\nОРГАНІЗАЦІЯ ПРОДОВЖУЄ СПОСТЕРЕЖЕННЯ.";

    [TextArea(3, 8)]
    [SerializeField]
    private string angelEnding =
        "ВИ ЗАЛИШИЛИ ДВЕРІ ВІДЧИНЕНИМИ.\nВОНО ВИЙШЛО НАЗОВНІ.\nРОБОТУ ОРГАНІЗАЦІЇ ЗНИЩЕНО.";

    [TextArea(3, 8)]
    [SerializeField]
    private string firedEnding =
        "ТРИ ПОМИЛКОВІ ЗВІТИ ЗА ЗМІНУ.\nОРГАНІЗАЦІЯ РОЗЧАРУВАЛАСЯ У ВАС.\nВАС ЗВІЛЬНЕНО.";

    private bool playing;

    private void OnEnable()
    {
        if (shiftManager == null)
        {
            Debug.LogError("[Ending] Не призначено Shift Manager.", this);
            return;
        }

        shiftManager.OnAllShiftsFinished += HandleFinished;
        shiftManager.OnFiredEnding += HandleFired;
    }

    private void OnDisable()
    {
        if (shiftManager != null)
        {
            shiftManager.OnAllShiftsFinished -= HandleFinished;
            shiftManager.OnFiredEnding -= HandleFired;
        }
    }

    private void HandleFinished()
    {
        bool helped = !RunState.AngelReported
            && RunState.AngelHelpCount >= helpThreshold
            && ArmoredDoorController.IsDoorOpenNow("Dreamcore");
        Play(helped ? angelEnding : operatorEnding);
    }

    private void HandleFired() => Play(firedEnding);

    private void Play(string text)
    {
        if (playing) return;
        playing = true;
        StartCoroutine(EndingRoutine(text));
    }

    private IEnumerator EndingRoutine(string text)
    {
        // Один кадр, щоб термінал встиг закритися після підтвердження звіту
        yield return null;

        ShiftTransitionUI ui = ShiftTransitionUI.Instance;
        if (ui == null)
        {
            Debug.LogWarning("[Ending] У сцені немає ShiftTransitionUI. Текст кінцівки:\n" + text, this);
            yield break;
        }

        // Екран темніє, текст друкується, екран лишається чорним
        ui.PlayAndHold(text);
    }

    [ContextMenu("Debug: кінцівка оператора")]
    private void DebugOperator()
    {
        if (Application.isPlaying) Play(operatorEnding);
    }

    [ContextMenu("Debug: кінцівка ангела")]
    private void DebugAngel()
    {
        if (Application.isPlaying) Play(angelEnding);
    }

    [ContextMenu("Debug: кінцівка звільнення")]
    private void DebugFired()
    {
        if (Application.isPlaying) Play(firedEnding);
    }
}