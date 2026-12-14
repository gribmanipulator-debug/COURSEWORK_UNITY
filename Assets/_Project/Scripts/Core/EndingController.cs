using NUnit.Framework.Interfaces;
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
        "ВИ НЕ РОЗПОВІЛИ ПРО НЬОГО.\nВІН ЦЕ ПАМ'ЯТАЄ.\nДВЕРІ БІЛЬШЕ НЕ ЗАЧИНЯЮТЬСЯ.";

    [SerializeField] private float fadeSeconds = 3f;

    private bool playing;

    private void OnEnable()
    {
        if (shiftManager == null)
        {
            Debug.LogError("[Ending] Не призначено Shift Manager.", this);
            return;
        }

        shiftManager.OnAllShiftsFinished += HandleFinished;
    }

    private void OnDisable()
    {
        if (shiftManager != null) shiftManager.OnAllShiftsFinished -= HandleFinished;
    }

    private void HandleFinished()
    {
        bool helped = RunState.AngelHelpCount >= helpThreshold;
        Play(helped ? angelEnding : operatorEnding);
    }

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

        if (PlayerControlLock.Instance != null) PlayerControlLock.Instance.Lock(this, false);

        ScreenFader fader = ScreenFader.Instance;
        if (fader == null)
        {
            Debug.LogWarning("[Ending] У сцені немає ScreenFader. Текст кінцівки:\n" + text, this);
            yield break;
        }

        fader.SetText(text);
        yield return fader.FadeTo(1f, fadeSeconds);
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
}