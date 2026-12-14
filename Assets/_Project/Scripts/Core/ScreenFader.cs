using System.Collections;
using TMPro;
using UnityEngine;

// Повноекранне чорне затемнення з написом по центру. Ставиться на панель із CanvasGroup на Canvas з великим Sort Order.
// Панель має лишатися активною (просто з Alpha 0), інакше Awake не спрацює.
// Після зриву Hub завантажується заново з уже чорним екраном, а ShiftManager його висвітлює.
[RequireComponent(typeof(CanvasGroup))]
public class ScreenFader : MonoBehaviour
{
    public static ScreenFader Instance { get; private set; }

    [Tooltip("Текст по центру екрана (необов'язково)")]
    [SerializeField] private TMP_Text label;

    private CanvasGroup group;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        Instance = this;
        group = GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        // Після повторного запуску зміни екран стартує чорним
        group.alpha = RunState.Restarting ? 1f : 0f;
        if (label != null) label.text = "";
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void SetText(string text)
    {
        if (label != null) label.text = text ?? "";
    }

    public IEnumerator FadeTo(float alpha, float seconds)
    {
        float start = group.alpha;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(seconds, 0.05f))
        {
            group.alpha = Mathf.Lerp(start, alpha, t);
            yield return null;
        }

        group.alpha = alpha;
    }
}