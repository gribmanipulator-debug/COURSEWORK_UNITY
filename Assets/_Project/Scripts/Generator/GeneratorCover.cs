// Анімація подвійних дверцят.

using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class GeneratorCover : MonoBehaviour
{
    [Header("Puzzle")]
    [SerializeField] private GeneratorPuzzle puzzle;

    [Header("Door Hinges")]
    [SerializeField] private Transform leftHinge;
    [SerializeField] private Transform rightHinge;

    [Header("Animation Settings")]
    [SerializeField] private float openAngle = 100f;
    [SerializeField] private float animationDuration = 0.7f;
    [Header("Startup Sequence")]
    [SerializeField] private float startupDelay = 1f;
    [SerializeField] private float moveLightsDelay = 0.3f;
    [SerializeField] private float unlockDelay = 0.2f;

    [Header("Move Lights Events")]
    [SerializeField] private UnityEvent onMoveLightsOn = new UnityEvent();
    [SerializeField] private UnityEvent onMoveLightsOff = new UnityEvent();

    private bool isOpen = false;
    private bool isAnimating = false;

    public bool IsOpen => isOpen;
    public bool IsAnimating => isAnimating;

    // Починаємо із зачинених дверцят і заблокованих кнопок.
    private void Awake()
    {
        if (leftHinge != null)
            leftHinge.localRotation = Quaternion.identity;

        if (rightHinge != null)
            rightHinge.localRotation = Quaternion.identity;

        isOpen = false;

        if (puzzle != null)
            puzzle.SetCoverOpen(false);
    }

    // Не запускаємо другу анімацію, поки перша не завершилась.
    public void ToggleDoors()
    {
        if (isAnimating)
            return;

        StartCoroutine(AnimateDoors(!isOpen));
    }



    private IEnumerator AnimateDoors(bool open)
    {
        if (leftHinge == null || rightHinge == null)
            yield break;

        isAnimating = true;

        // Блокуємо кнопки на весь час руху обох дверцят.
        if (puzzle != null)
            puzzle.SetCoverOpen(false);

        if (!open)
            onMoveLightsOff.Invoke();

        Quaternion leftStart = leftHinge.localRotation;
        Quaternion rightStart = rightHinge.localRotation;

        // Протилежні знаки кута розводять стулки в різні боки.
        Quaternion leftTarget = Quaternion.Euler(
            0f, open ? openAngle : 0f, 0f
        );

        Quaternion rightTarget = Quaternion.Euler(
            0f, open ? -openAngle : 0f, 0f
        );

        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, animationDuration);

        // У кожному кадрі плавно наближаємо обидва шарніри до цільових поворотів.
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / duration);
            t = Mathf.SmoothStep(0f, 1f, t);

            leftHinge.localRotation = Quaternion.Slerp(
                leftStart, leftTarget, t
            );

            rightHinge.localRotation = Quaternion.Slerp(
                rightStart, rightTarget, t
            );

            yield return null;
        }

        leftHinge.localRotation = leftTarget;
        rightHinge.localRotation = rightTarget;

        isOpen = open;

        // Після відкриття послідовно запускаємо мерехтіння, індикатори й доступ до кнопок.
        if (open)
        {
            yield return new WaitForSeconds(startupDelay);

            yield return StartCoroutine(FlickerIndicators());

            yield return new WaitForSeconds(moveLightsDelay);

            onMoveLightsOn.Invoke();

            Debug.Log("[Generator] Move indicators ON");

            yield return new WaitForSeconds(unlockDelay);

            if (puzzle != null)
                puzzle.SetCoverOpen(true);

            Debug.Log("[Generator] Panel ready!");
        }

        isAnimating = false;
    }



    // Короткі перемикання видимості створюють ефект увімкнення живлення.
    private IEnumerator FlickerIndicators()
    {
        if (puzzle == null)
            yield break;

        Debug.Log("[Generator] Indicators flickering...");

        puzzle.SetIndicatorPreview(true);
        yield return new WaitForSeconds(0.08f);

        puzzle.SetIndicatorPreview(false);
        yield return new WaitForSeconds(0.15f);

        puzzle.SetIndicatorPreview(true);
        yield return new WaitForSeconds(0.05f);

        puzzle.SetIndicatorPreview(false);
        yield return new WaitForSeconds(0.18f);

        puzzle.SetIndicatorPreview(true);

        Debug.Log("[Generator] Button indicators ON");
    }

    // Під час руху прибираємо підказку, потім показуємо наступну дію.
    public string GetInteractionPrompt()
    {
        if (isAnimating)
            return "";

        return isOpen
            ? "Закрити дверцята"
            : "Відкрити дверцята";
    }

// У редакторі дверцята можна перевірити окремо.
#if UNITY_EDITOR
    [ContextMenu("DEBUG / Toggle Doors")]
    private void DebugToggleDoors()
    {
        ToggleDoors();
    }
#endif
}
