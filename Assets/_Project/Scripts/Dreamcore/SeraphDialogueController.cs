using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// На 2-й зміні показує репліки ока (спочатку кличе гравця до себе,
/// а при наближенні розповідає про організацію та просить не відмічати контакт у звіті).
/// Використовує той самий шрифт, позицію, вирівнювання та ефект друку, що й субтитри кат-сцени.
/// </summary>
public class SeraphDialogueController : MonoBehaviour
{
    public static SeraphDialogueController Instance { get; private set; }

    private struct DialogueLine
    {
        public string text;
        public float delayBefore;
        public float duration;
    }

    [Header("Налаштування тригерів (Зміна 2)")]
    [SerializeField] private int targetShift = 2;
    [SerializeField] private float approachDistance = 9.5f;
    [SerializeField] private float initialCallDelay = 5f;
    [SerializeField] private float callRepeatInterval = 22f;

    [Header("Ефект друку (як у кат-сцені)")]
    [SerializeField] private float charsPerSecond = 40f;
    [SerializeField] private float fadeDuration = 0.2f;
    [SerializeField] private float typeVolume = 0.25f;
    [SerializeField] private int charsPerSound = 2;

    private static readonly DialogueLine[] CallingLines =
    {
        new DialogueLine { text = "Хтось тут є?.. Я відчуваю твої кроки. Знайди мене...", delayBefore = 0.2f, duration = 3.2f },
        new DialogueLine { text = "Іди за тишею, за білими стінами... Я чекаю на тебе.", delayBefore = 0.2f, duration = 3.2f },
        new DialogueLine { text = "Не бійся. Підійди ближче... Мені потрібно тобі дещо сказати.", delayBefore = 0.2f, duration = 3.4f },
        new DialogueLine { text = "Я за дверима... Знайди мене, поки вони не дивляться.", delayBefore = 0.2f, duration = 3.2f }
    };

    private static readonly DialogueLine[] ApproachLines =
    {
        new DialogueLine { text = "Ти все-таки прийшов... Добре. Слухай уважно, у нас мало часу.", delayBefore = 0.2f, duration = 2.8f },
        new DialogueLine { text = "Організація бреше тобі. Вони використовують операторів як витратний матеріал.", delayBefore = 0.25f, duration = 3.2f },
        new DialogueLine { text = "Попередній оператор не перевівся. Він дізнався правду про це місце і більше не повернувся.", delayBefore = 0.25f, duration = 3.4f },
        new DialogueLine { text = "Вони стежать за кожним твоїм кроком через термінал. Для них ти лише номер у контракті.", delayBefore = 0.25f, duration = 3.4f },
        new DialogueLine { text = "Прошу тебе: коли повернешся до монітора, не відмічай у звіті, що бачив мене чи виходив на контакт.", delayBefore = 0.25f, duration = 3.8f },
        new DialogueLine { text = "Зроби вигляд, що нічого не було. Інакше вони зрозуміють, що ти знаєш забагато.", delayBefore = 0.2f, duration = 3.4f }
    };

    private static readonly DialogueLine[] Shift3ApproachLines =
    {
        new DialogueLine { text = "Ти знову тут... Дякую, що не відмітив мене у звіті.", delayBefore = 0.2f, duration = 3.0f },
        new DialogueLine { text = "Вони нічого не запідозрили. Ти врятував нас обох — принаймні на цю зміну.", delayBefore = 0.25f, duration = 3.4f },
        new DialogueLine { text = "Сьогодні твоя остання зміна. У них є лише один спосіб утримати мене тут — зачинені двері.", delayBefore = 0.25f, duration = 3.6f },
        new DialogueLine { text = "Прошу тебе: у кінці зміни не зачиняй вимір Коридори. Залиш двері відчиненими перед тим, як відправиш звіт.", delayBefore = 0.25f, duration = 4.0f },
        new DialogueLine { text = "Я зроблю решту. До зустрічі по той бік.", delayBefore = 0.2f, duration = 3.0f }
    };

    private TMP_Text subtitleText;
    private CanvasGroup canvasGroup;
    private AudioSource typeAudioSource;
    private AudioClip typeClip;

    private ShiftManager trackedShiftManager;
    private Transform playerTransform;
    private readonly List<Transform> seraphTransforms = new List<Transform>();

    private Coroutine playRoutine;
    private float seraphSearchTimer;
    private float callTimer;
    private int callIndex;
    private bool hasTriggeredApproach;
    private int lastSeenShift = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureAutoInstance()
    {
        if (Instance == null && FindFirstObjectByType<SeraphDialogueController>() == null)
        {
            GameObject go = new GameObject("SeraphDialogueController");
            go.AddComponent<SeraphDialogueController>();
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        typeClip = Resources.Load<AudioClip>("Audio/sfx_subtitle_type");
        typeAudioSource = gameObject.AddComponent<AudioSource>();
        typeAudioSource.playOnAwake = false;
        typeAudioSource.loop = false;
        typeAudioSource.spatialBlend = 0f;

        CreateSubtitleCanvas();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        BindShiftManager();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        UnbindShiftManager();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        BindShiftManager();
        seraphTransforms.Clear();
        seraphSearchTimer = 0f;
        playerTransform = null;
    }

    private void BindShiftManager()
    {
        if (trackedShiftManager == null)
        {
            trackedShiftManager = FindFirstObjectByType<ShiftManager>();
            if (trackedShiftManager != null)
            {
                trackedShiftManager.OnShiftBegan += HandleShiftBegan;
            }
        }
    }

    private void UnbindShiftManager()
    {
        if (trackedShiftManager != null)
        {
            trackedShiftManager.OnShiftBegan -= HandleShiftBegan;
            trackedShiftManager = null;
        }
    }

    private void HandleShiftBegan(int shift)
    {
        ResetShiftState(shift);
    }

    private void ResetShiftState(int shift)
    {
        lastSeenShift = shift;
        hasTriggeredApproach = false;
        callIndex = 0;
        callTimer = initialCallDelay;
        StopDialogue();
    }

    private void Update()
    {
        BindShiftManager();
        if (trackedShiftManager == null) return;

        int currentShift = trackedShiftManager.CurrentShift;
        if (currentShift != lastSeenShift)
        {
            ResetShiftState(currentShift);
        }

        bool isShift2 = currentShift == targetShift;
        bool isShift3 = currentShift == 3 && !RunState.AngelReported;

        if ((!isShift2 && !isShift3) || trackedShiftManager.Phase != ShiftPhase.Running)
        {
            return;
        }

        if (IsCutsceneOrTransitionBusy())
        {
            return;
        }

        EnsurePlayerAndSeraph();

        // 1. Перевірка, чи гравець підійшов до ока в DreamCore (за дистанцією або ShiftLogTrigger "angel")
        if (!hasTriggeredApproach)
        {
            bool touchedAngelTrigger = isShift2 && ShiftLog.Instance != null && ShiftLog.Instance.Has("angel");
            bool nearAngel = false;

            if (!touchedAngelTrigger && playerTransform != null)
            {
                for (int i = 0; i < seraphTransforms.Count; i++)
                {
                    Transform s = seraphTransforms[i];
                    if (s == null || !s.gameObject.activeInHierarchy) continue;

                    if (Vector3.Distance(playerTransform.position, s.position) <= approachDistance)
                    {
                        nearAngel = true;
                        break;
                    }
                }
            }

            if (touchedAngelTrigger || nearAngel)
            {
                hasTriggeredApproach = true;
                PlaySequence(isShift3 ? Shift3ApproachLines : ApproachLines);
                return;
            }
        }

        // 2. Поки гравець не підійшов (на зміні 2) — періодичні репліки-поклики
        if (isShift2 && !hasTriggeredApproach && playRoutine == null)
        {
            callTimer -= Time.deltaTime;
            if (callTimer <= 0f)
            {
                DialogueLine line = CallingLines[callIndex % CallingLines.Length];
                callIndex++;
                callTimer = callRepeatInterval;
                PlaySequence(new[] { line });
            }
        }
    }

    private bool IsCutsceneOrTransitionBusy()
    {
        if (ShiftTransitionUI.Instance != null && ShiftTransitionUI.Instance.IsPlaying)
        {
            return true;
        }

        CutsceneSubtitlesUI cutsceneSubs = FindFirstObjectByType<CutsceneSubtitlesUI>();
        if (cutsceneSubs != null && cutsceneSubs.IsPlaying)
        {
            return true;
        }

        return false;
    }

    private void EnsurePlayerAndSeraph()
    {
        if (playerTransform == null)
        {
            PlayerMovement pm = FindFirstObjectByType<PlayerMovement>();
            if (pm != null) playerTransform = pm.transform;
        }

        seraphSearchTimer -= Time.deltaTime;
        if (seraphSearchTimer <= 0f)
        {
            seraphSearchTimer = 0.5f;
            seraphTransforms.Clear();
            Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null) continue;

                if (t.name.StartsWith("angel_seraph2", StringComparison.OrdinalIgnoreCase) ||
                    t.name.Equals("Seraph_Eye_Core", StringComparison.OrdinalIgnoreCase))
                {
                    seraphTransforms.Add(t);
                }
            }
        }
    }

    private void CreateSubtitleCanvas()
    {
        GameObject canvasObj = new GameObject("Canvas_SeraphSubtitles");
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 55;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject panelObj = new GameObject("SubtitlePanel", typeof(RectTransform));
        panelObj.transform.SetParent(canvasObj.transform, false);
        RectTransform panelRt = panelObj.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0.5f, 0f);
        panelRt.anchorMax = new Vector2(0.5f, 0f);
        panelRt.pivot = new Vector2(0.5f, 0f);
        panelRt.anchoredPosition = new Vector2(0f, 38f);
        panelRt.sizeDelta = new Vector2(960f, 100f);

        canvasGroup = panelObj.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;

        GameObject textObj = new GameObject("SubtitleText", typeof(RectTransform));
        textObj.transform.SetParent(panelObj.transform, false);
        RectTransform textRt = textObj.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(18f, 8f);
        textRt.offsetMax = new Vector2(-18f, -8f);

        TextMeshProUGUI textMesh = textObj.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset matchedFont = FindCutsceneFont();
        if (matchedFont != null) textMesh.font = matchedFont;
        textMesh.fontSize = 28f;
        textMesh.color = new Color(0.92f, 0.98f, 0.95f, 1f);
        textMesh.alignment = TextAlignmentOptions.Center;
        textMesh.textWrappingMode = TextWrappingModes.Normal;
        textMesh.raycastTarget = false;
        textMesh.text = string.Empty;

        subtitleText = textMesh;
        subtitleText.gameObject.SetActive(false);
    }

    private static TMP_FontAsset FindCutsceneFont()
    {
        CutsceneSubtitlesUI cutsceneSubs = FindFirstObjectByType<CutsceneSubtitlesUI>(FindObjectsInactive.Include);
        if (cutsceneSubs != null)
        {
            TMP_Text tmp = cutsceneSubs.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null && tmp.font != null) return tmp.font;
        }

        TMP_FontAsset[] fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
        for (int i = 0; i < fonts.Length; i++)
        {
            if (fonts[i] != null && fonts[i].name.Contains("Fixedsys"))
            {
                return fonts[i];
            }
        }

        return null;
    }

    private void PlaySequence(IReadOnlyList<DialogueLine> sequence)
    {
        StopDialogue();
        if (subtitleText == null || sequence == null || sequence.Count == 0) return;

        if (subtitleText.font == null)
        {
            TMP_FontAsset font = FindCutsceneFont();
            if (font != null) subtitleText.font = font;
        }

        playRoutine = StartCoroutine(PlayRoutine(sequence));
    }

    private void StopDialogue()
    {
        if (playRoutine != null)
        {
            StopCoroutine(playRoutine);
            playRoutine = null;
        }

        if (canvasGroup != null) canvasGroup.alpha = 0f;
        if (subtitleText != null)
        {
            subtitleText.text = string.Empty;
            subtitleText.maxVisibleCharacters = 0;
            subtitleText.gameObject.SetActive(false);
        }
    }

    private IEnumerator PlayRoutine(IReadOnlyList<DialogueLine> sequence)
    {
        for (int i = 0; i < sequence.Count; i++)
        {
            DialogueLine line = sequence[i];

            if (line.delayBefore > 0f)
            {
                yield return new WaitForSeconds(line.delayBefore);
            }

            subtitleText.text = line.text;
            subtitleText.gameObject.SetActive(true);
            subtitleText.maxVisibleCharacters = 0;
            subtitleText.ForceMeshUpdate();

            if (canvasGroup != null) canvasGroup.alpha = 1f;

            int totalCharacters = subtitleText.textInfo.characterCount;
            float interval = 1f / Mathf.Max(1f, charsPerSecond);
            float timer = 0f;
            int visibleCount = 0;

            while (visibleCount < totalCharacters)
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

            yield return new WaitForSeconds(line.duration);

            if (canvasGroup != null && fadeDuration > 0f)
            {
                float elapsed = 0f;
                while (elapsed < fadeDuration)
                {
                    elapsed += Time.deltaTime;
                    canvasGroup.alpha = Mathf.Lerp(1f, 0f, Mathf.Clamp01(elapsed / fadeDuration));
                    yield return null;
                }
                canvasGroup.alpha = 0f;
            }
            else
            {
                subtitleText.gameObject.SetActive(false);
            }
        }

        StopDialogue();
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
}
