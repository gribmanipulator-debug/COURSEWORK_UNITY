using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Керує показом субтитрів передісторії внизу екрана під час кат-сцени
/// з появою тексту зліва направо по літерах.
/// </summary>
public class CutsceneSubtitlesUI : MonoBehaviour
{
    [Serializable]
    public class SubtitleLine
    {
        [Tooltip("Текст субтитру, який з'явиться на екрані.")]
        [TextArea(2, 4)]
        public string text;

        [Tooltip("Пауза (у секундах) перед появою цього рядка.")]
        [Min(0f)]
        public float delayBefore = 0f;

        [Tooltip("Скільки секунд повний рядок залишається на екрані після завершення друку.")]
        [Min(0.1f)]
        public float duration = 2.5f;
    }

    [Header("Посилання на UI")]
    [SerializeField] private TMP_Text subtitleText;
    [Tooltip("Необов'язково: CanvasGroup для плавного зникнення/появи. Якщо не задано, текст просто вмикається/вимикається.")]
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Ефект друку (зліва направо по буквах)")]
    [SerializeField] private bool typewriterEffect = true;
    [Tooltip("Швидкість появи літер (символів за секунду).")]
    [Min(1f)]
    [SerializeField] private float charsPerSecond = 40f;

    [Header("Звук друку субтитрів")]
    [SerializeField] private AudioClip typeClip;
    [Range(0f, 1f)]
    [SerializeField] private float typeVolume = 0.25f;
    [Min(1)]
    [SerializeField] private int charsPerSound = 2;

    [Header("Налаштування анімації та тексту")]
    [SerializeField] private float fadeDuration = 0.2f;
    [SerializeField] private bool hideOnAwake = true;
    [Tooltip("Якщо > 0, задає розмір шрифту субтитрів під час запуску.")]
    [SerializeField] private float fontSizeOverride = 28f;
    [Tooltip("Автоматично застосовує очищений текст передісторії без дужок та вказання мовців.")]
    [SerializeField] private bool useCleanBackstoryDefaults = true;

    [Header("Список субтитрів")]
    [SerializeField] private List<SubtitleLine> lines = new List<SubtitleLine>();

    private Coroutine playRoutine;
    private AudioSource typeAudioSource;
    private bool skipCurrentLineRequested;

    public bool IsPlaying => playRoutine != null;
    public int CurrentLineIndex { get; private set; }
    public int LineCount => lines != null ? lines.Count : 0;

    /// <summary>
    /// Повертає нормалізований прогрес (0..1) наступної фрази після поточного рядка.
    /// </summary>
    public float GetNextLineNormalizedProgress()
    {
        int total = LineCount;
        if (total <= 0) return 1f;
        return Mathf.Clamp01((CurrentLineIndex + 1f) / total);
    }

    private void Awake()
    {
        if (typeClip == null)
        {
            typeClip = Resources.Load<AudioClip>("Audio/sfx_subtitle_type");
        }

        typeAudioSource = GetComponent<AudioSource>();
        if (typeAudioSource == null)
        {
            typeAudioSource = gameObject.AddComponent<AudioSource>();
        }
        typeAudioSource.playOnAwake = false;
        typeAudioSource.loop = false;
        typeAudioSource.spatialBlend = 0f;

        ApplyTextAndBackstorySettings();

        if (hideOnAwake)
        {
            HideImmediate();
        }
    }

    private void ApplyTextAndBackstorySettings()
    {
        if (subtitleText != null)
        {
            subtitleText.alignment = TextAlignmentOptions.Center;

            if (fontSizeOverride > 0f)
            {
                subtitleText.fontSize = fontSizeOverride;

                RectTransform panelRt = subtitleText.transform.parent as RectTransform;
                if (panelRt != null)
                {
                    panelRt.sizeDelta = new Vector2(
                        Mathf.Max(panelRt.sizeDelta.x, 960f),
                        Mathf.Max(panelRt.sizeDelta.y, 100f));
                }
            }
        }

        if (useCleanBackstoryDefaults)
        {
            lines = new List<SubtitleLine>
            {
                new SubtitleLine { text = "Нарешті дістався. Стара нафтобаза... і ні душі навколо.", delayBefore = 0.4f, duration = 2.2f },
                new SubtitleLine { text = "Оператор OP-8492, прибуття зафіксовано. Зміна розпочинається.", delayBefore = 0.25f, duration = 2.5f },
                new SubtitleLine { text = "Навколо порожньо, попередньої зміни не видно. Тут точно все гаразд?", delayBefore = 0.25f, duration = 2.3f },
                new SubtitleLine { text = "Попередній персонал переведено. Зайві питання не передбачені контрактом.", delayBefore = 0.25f, duration = 2.3f },
                new SubtitleLine { text = "Завдання просте: тримати базу в робочому стані, перевіряти показники та звітувати.", delayBefore = 0.2f, duration = 2.5f },
                new SubtitleLine { text = "Глушина, залізо й дивний гул під ногами... Але гроші самі себе не зароблять.", delayBefore = 0.3f, duration = 2.3f },
                new SubtitleLine { text = "Прохід у технічні зони обмежено. Потрібно дотримуватися інструкцій на терміналі.", delayBefore = 0.25f, duration = 2.2f },
                new SubtitleLine { text = "Зміна розпочалась. Перший список завдань уже чекає в операторській.", delayBefore = 0.2f, duration = 2.3f },
                new SubtitleLine { text = "Час заходити всередину й братися до роботи.", delayBefore = 0.25f, duration = 2.0f }
            };
        }
    }

    /// <summary>
    /// Запускає послідовний показ усіх субтитрів зі списку.
    /// </summary>
    public void Play()
    {
        Stop();

        if (subtitleText == null || lines == null || lines.Count == 0)
        {
            return;
        }

        playRoutine = StartCoroutine(PlaySequenceRoutine(lines, charsPerSecond));
    }

    /// <summary>
    /// Запускає повільні підказки після передачі керування гравцеві.
    /// </summary>
    public void PlayPostIntroHints()
    {
        Stop();

        if (subtitleText == null)
        {
            return;
        }

        var hintLines = new List<SubtitleLine>
        {
            new SubtitleLine
            {
                text = "Якщо на базі почне блимати світло, скоро станеться блекаут: згаснуть лампи й вимкнуться монітори.",
                delayBefore = 1.2f,
                duration = 4.6f
            },
            new SubtitleLine
            {
                text = "Щоб відновити живлення під час блекауту, знайди причину збою за межами операторської та усунь її.",
                delayBefore = 0.5f,
                duration = 4.8f
            },
            new SubtitleLine
            {
                text = "Слідкуй за своїм станом: напруга та аномалії підвищують стрес.",
                delayBefore = 0.6f,
                duration = 4.2f
            },
            new SubtitleLine
            {
                text = "Коли тебе починає трусити й темніє в очах — біжи в Дрімкор, там можна зняти стрес і заспокоїтись.",
                delayBefore = 0.5f,
                duration = 5.0f
            }
        };

        playRoutine = StartCoroutine(PlaySequenceRoutine(hintLines, 24f));
    }

    /// <summary>
    /// Пропускає тільки поточну фразу субтитрів і переходить до наступної.
    /// </summary>
    public bool SkipCurrentLine()
    {
        if (!IsPlaying)
        {
            return false;
        }

        skipCurrentLineRequested = true;
        return true;
    }

    /// <summary>
    /// Миттєво зупиняє показ субтитрів та ховає текст.
    /// </summary>
    public void Stop()
    {
        skipCurrentLineRequested = false;

        if (playRoutine != null)
        {
            StopCoroutine(playRoutine);
            playRoutine = null;
        }

        HideImmediate();
    }

    private IEnumerator PlaySequenceRoutine(List<SubtitleLine> sequence, float speedCharsPerSecond)
    {
        for (int i = 0; i < sequence.Count; i++)
        {
            CurrentLineIndex = i;
            skipCurrentLineRequested = false;
            SubtitleLine line = sequence[i];

            if (line.delayBefore > 0f)
            {
                float delayElapsed = 0f;
                while (delayElapsed < line.delayBefore && !skipCurrentLineRequested)
                {
                    delayElapsed += Time.deltaTime;
                    yield return null;
                }
            }

            if (skipCurrentLineRequested)
            {
                continue;
            }

            subtitleText.text = line.text;
            subtitleText.gameObject.SetActive(true);

            if (typewriterEffect)
            {
                subtitleText.maxVisibleCharacters = 0;
                subtitleText.ForceMeshUpdate();

                if (canvasGroup != null)
                {
                    canvasGroup.alpha = 1f;
                }

                int totalCharacters = subtitleText.textInfo.characterCount;
                float interval = 1f / Mathf.Max(1f, speedCharsPerSecond);
                float timer = 0f;
                int visibleCount = 0;

                while (visibleCount < totalCharacters && !skipCurrentLineRequested)
                {
                    timer += Time.deltaTime;
                    int targetCount = Mathf.Min(totalCharacters, Mathf.FloorToInt(timer / interval) + 1);
                    if (targetCount > visibleCount)
                    {
                        visibleCount = targetCount;
                        subtitleText.maxVisibleCharacters = visibleCount;
                        PlayTypeTick(visibleCount, line.text);
                    }
                    yield return null;
                }

                subtitleText.maxVisibleCharacters = totalCharacters;
            }
            else
            {
                subtitleText.maxVisibleCharacters = int.MaxValue;

                if (canvasGroup != null && fadeDuration > 0f)
                {
                    yield return FadeCanvasGroup(0f, 1f, fadeDuration);
                }
                else if (canvasGroup != null)
                {
                    canvasGroup.alpha = 1f;
                }
            }

            if (skipCurrentLineRequested)
            {
                continue;
            }

            float holdElapsed = 0f;
            while (holdElapsed < line.duration && !skipCurrentLineRequested)
            {
                holdElapsed += Time.deltaTime;
                yield return null;
            }

            if (skipCurrentLineRequested)
            {
                continue;
            }

            if (canvasGroup != null && fadeDuration > 0f)
            {
                yield return FadeCanvasGroup(1f, 0f, fadeDuration);
            }
            else
            {
                subtitleText.gameObject.SetActive(false);
            }
        }

        HideImmediate();
        playRoutine = null;
    }

    private void PlayTypeTick(int visibleCount, string fullText)
    {
        if (typeClip == null || typeAudioSource == null) return;
        if (visibleCount % Mathf.Max(1, charsPerSound) != 0) return;

        int idx = Mathf.Clamp(visibleCount - 1, 0, fullText.Length - 1);
        if (fullText.Length > 0 && char.IsWhiteSpace(fullText[idx])) return;

        typeAudioSource.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
        typeAudioSource.PlayOneShot(typeClip, typeVolume);
    }

    private IEnumerator FadeCanvasGroup(float from, float to, float time)
    {
        float elapsed = 0f;
        canvasGroup.alpha = from;

        while (elapsed < time)
        {
            elapsed += Time.deltaTime;
            canvasGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / time));
            yield return null;
        }

        canvasGroup.alpha = to;
    }

    private void HideImmediate()
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
        }

        if (subtitleText != null)
        {
            subtitleText.text = string.Empty;
            subtitleText.maxVisibleCharacters = 0;
            subtitleText.gameObject.SetActive(false);
        }
    }
}
