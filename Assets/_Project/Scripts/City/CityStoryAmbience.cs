// Сценарій міста, звук і субтитри.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using TMPro;
using UnityEngine.UI;
using UnityEngine.Events;

// Одного контролера достатньо для справжнього міста та всіх його декорацій.
[DefaultExecutionOrder(10020)]
public class CityStoryAmbience : MonoBehaviour
{
    [Header("City and exit")]
    [SerializeField] private Transform player;
    [SerializeField] private BoxCollider[] cityAreas;
    [SerializeField] private PortalTeleporter exitPortal;
    [SerializeField] private Renderer portalRenderer;
    [SerializeField] private GameObject closedVisual;
    [Tooltip("Position where the player arrives in the city. If empty, the exit portal position is used.")]
    [SerializeField] private Transform entrancePoint;
    [SerializeField, Min(0.1f)] private float closeDistance = 4f;
    [Tooltip("Door hinge/pivot, initially in its OPEN pose. Do not assign the portal itself.")]
    [SerializeField] private Transform doorHinge;
    [SerializeField] private Vector3 doorClosedRotationOffset = new Vector3(0f, 90f, 0f);
    [SerializeField, Min(0.05f)] private float doorAnimationSeconds = 0.7f;
    [SerializeField] private AudioClip doorClose;
    [SerializeField] private AudioClip doorOpen;
    [SerializeField, Range(0, 1)] private float doorVolume = 0.8f;
    [SerializeField] private bool playDoorOpenSound = false;
    [SerializeField, Min(0)] private float cityExitGrace = 0.75f;

    [Header("Playground")]
    [SerializeField] private SwingInteraction[] swings;
    [SerializeField] private Transform playgroundCenter;
    [SerializeField, Min(0.1f)] private float playgroundRadius = 12f;
    [SerializeField, Min(0.1f)] private float requiredRideSeconds = 5f;
    [SerializeField] private AudioClip playgroundMusic;
    [SerializeField, Range(0, 1)] private float playgroundVolume = 0.55f;
    [SerializeField, Min(0)] private float playgroundMusicDelay = 1.5f;
    [SerializeField, Min(0.1f)] private float playgroundFadeIn = 4f;

    [Header("Story music")]
    [SerializeField] private AudioClip searchMusic;
    [SerializeField, Range(0, 1)] private float searchVolume = 0.4f;
    [SerializeField, Min(0)] private float searchDelayAfterClose = 2f;
    [SerializeField] private AudioClip scaryAmbience;
    [SerializeField, Range(0, 1)] private float scaryVolume = 0.4f;
    [SerializeField, Min(0.1f)] private float musicFadeSeconds = 3f;

    [Header("Repeat visits")]
    [Tooltip("Seconds of normal city ambience before the scary ambience starts. Paused in the playground.")]
    [SerializeField, Min(0f)] private float repeatScaryDelay = 45f;
    [Header("Story integration (optional)")]
    [Tooltip("Invoked once in the current game when the first swing task is complete and the city exit is released.")]
    [SerializeField] private UnityEvent onFirstStoryCompleted = new UnityEvent();

    [Header("City background")]
    [SerializeField] private AudioClip cityWind;
    [SerializeField, Range(0, 1)] private float cityWindVolume = 0.22f;
    [SerializeField, Range(0, 1)] private float windDuringPlayground = 0.3f;
    [SerializeField] private AudioClip[] distantSounds;
    [SerializeField] private Transform[] distantPoints;
    [SerializeField] private Vector2 distantInterval = new Vector2(30, 65);
    [SerializeField, Range(0, 1)] private float distantVolume = 0.22f;
    [SerializeField, Min(2)] private float distantRange = 45f;

    [Header("Cliff and megastructure")]
    [SerializeField] private Transform cliffStart;
    [SerializeField] private Transform cliffEnd;
    [SerializeField, Min(1)] private float cliffRadius = 25f;
    [SerializeField, Min(0.1f)] private float cliffFullVolumeDistance = 3f;
    [SerializeField] private AudioClip cliffWind;
    [SerializeField, Range(0, 1)] private float cliffWindVolume = 0.7f;
    [SerializeField] private AudioClip megaHum;
    [SerializeField, Range(0, 1)] private float megaHumVolume = 0.35f;
    [SerializeField] private AudioClip megaAmbience;
    [SerializeField, Range(0, 1)] private float megaVolume = 0.5f;
    [SerializeField, Min(0.1f)] private float megaTriggerDistance = 18f;
    [SerializeField, Min(0.1f)] private float megaFadeIn = 0.8f;
    [SerializeField, Min(0.1f)] private float megaFadeOut = 1.5f;
    [SerializeField] private bool debugStory = true;

    [Header("Note - look at it to read")]
    [SerializeField] private Collider noteCollider;
    [SerializeField, Min(0.1f)] private float noteLookDistance = 3f;
    [SerializeField, Min(0f)] private float noteLookSeconds = 0.35f;
    [SerializeField] private string noteLine = "Гойдалка?.. Мені потрібно її знайти?";

    [Header("Subtitles - same style as the cutscene")]
    [Tooltip("Optional dedicated city TMP text. Leave empty to create the city subtitle UI automatically.")]
    [SerializeField] private TMP_Text subtitle;
    [Tooltip("Optional font override; otherwise use the cutscene font or find Fixedsys.")]
    [SerializeField] private TMP_FontAsset subtitleFont;
    [SerializeField, Min(1f)] private float subtitleCharsPerSecond = 40f;
    [SerializeField, Min(0f)] private float subtitleFadeSeconds = 0.2f;
    [SerializeField] private AudioClip subtitleTypeClip;
    [SerializeField, Range(0f, 1f)] private float subtitleTypeVolume = 0.25f;
    [SerializeField, Min(1)] private int subtitleCharsPerSound = 2;
    [SerializeField] private string closedLine = "Що?.. Двері зачинилися.";
    [SerializeField] private string swingLine = "Дивно... Тут навіть якось спокійно.";
    [SerializeField] private string scaryLine = "Щось тут не так. Краще повертатися.";
    [SerializeField] private string megaLine = "Наскільки ж вони величезні?..";
    [SerializeField, Min(0.1f)] private float subtitleSeconds = 4f;
    [SerializeField, Min(0f)] private float swingLineDelay = 3.5f;
    [SerializeField, Min(0f)] private float scaryLineDelay = 3.5f;

    [Header("Audio mixer (optional)")]
    [SerializeField] private AudioMixerGroup effectsMixerGroup;
    [SerializeField] private AudioMixerGroup musicMixerGroup;

    private AudioSource windSrc, searchSrc, playgroundSrc, scarySrc, megaSrc;
    private AudioSource cliffSrc, humSrc, distantSrc, doorSrc;
    private bool inVisit, closedOnce, gateOwned, rideComplete, playgroundLatched;
    private bool searchStarted, megaPlayed, scaryStarted, swingLineShown;
    private bool oldLocked, oldRenderer, oldVisual;
    private float closedTime, rideTime, distantTimer, findTimer;
    private bool firstVisit, scaryLineShown;
    private float repeatElapsed, scaryLineElapsed;
    private bool repeatSearchPaused, repeatScaryPaused;

    public static bool HasVisitedCity { get; private set; }
    public static bool FirstStoryCompleted { get; private set; }
    public bool IsInCity => inVisit;
    public bool IsFirstVisit => inVisit && firstVisit;
    public bool IsRideComplete => rideComplete;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    // Скидаємо ознаки попереднього візиту й завершення історії для нової гри.
    public static void ResetCityProgressForNewGame()
    {
        HasVisitedCity = false;
        FirstStoryCompleted = false;
    }

    public void ResetProgressForNewGame()
    {
        ResetCityProgressForNewGame();
    }

    // Відновлюємо сюжетні ознаки зі збереження до входу в місто.
    public static void RestoreCityProgress(bool visited, bool completed)
    {
        HasVisitedCity = visited || completed;
        FirstStoryCompleted = completed;
    }
    private float outsideTime, playgroundSilenceTime;
    private bool playgroundMusicStarted, wasNearMega;
    private bool megaEnded, noteRead, openingGate;
    private float noteLookTime;
    private Vector3 entryPosition;
    private Quaternion doorOpenRotation;
    private Coroutine doorMotion;
    private Coroutine subtitleRoutine;
    private readonly Queue<string> subtitleQueue = new Queue<string>();
    private AudioSource subtitleTypeSource;
    private Color subtitleColor;
    private bool automaticSubtitle;

    // Готуємо джерела звуку та інтерфейс субтитрів.
    private void Awake()
    {
        windSrc = Source("City Wind", true, effectsMixerGroup);
        searchSrc = Source("Search Music", false, musicMixerGroup);
        playgroundSrc = Source("Playground Music", true, musicMixerGroup);
        scarySrc = Source("Scary Ambience", true, musicMixerGroup);
        megaSrc = Source("Mega Ambience", false, musicMixerGroup);
        cliffSrc = Source("Cliff Wind", true, effectsMixerGroup);
        humSrc = Source("Mega Hum", true, effectsMixerGroup);
        distantSrc = Source("Distant Sound", false, effectsMixerGroup);
        doorSrc = Source("Door Sound", false, effectsMixerGroup);
        doorSrc.volume = 1f;
        if (doorHinge != null) doorOpenRotation = doorHinge.localRotation;
        ConfigureCliffSource(cliffSrc);
        ConfigureCliffSource(humSrc);
        distantSrc.rolloffMode = AudioRolloffMode.Linear;
        distantSrc.minDistance = 2f;
        distantSrc.maxDistance = Mathf.Max(3f, distantRange);
        SetupSubtitles();
        ClearSubtitle();
    }

    private AudioSource Source(string label, bool loop, AudioMixerGroup group)
    {
        GameObject child = new GameObject(label);
        child.transform.SetParent(transform, false);
        AudioSource s = child.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.volume = 0;
        s.spatialBlend = 0;
        s.dopplerLevel = 0;
        s.outputAudioMixerGroup = group;
        return s;
    }

    private void ConfigureCliffSource(AudioSource s)
    {
        s.spatialBlend = 1f;
        s.rolloffMode = AudioRolloffMode.Custom;
        s.minDistance = 0.1f;
        s.maxDistance = Mathf.Max(1f, cliffRadius);
        s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Linear(0f, 1f, 1f, 1f));
    }

    private void FindPlayer()
    {
        if (player != null || Time.unscaledTime < findTimer) return;
        findTimer = Time.unscaledTime + 0.5f;
        GameObject p = GameObject.FindWithTag("Player");
        if (p != null) player = p.transform;
    }

    // У локальних координатах кожної зони перевіряємо, чи гравець усередині.
    private bool IsInside(Vector3 world)
    {
        if (cityAreas == null) return false;
        foreach (BoxCollider area in cityAreas)
        {
            if (area == null || !area.gameObject.activeInHierarchy) continue;
            Vector3 p = area.transform.InverseTransformPoint(world) - area.center;
            Vector3 h = area.size * 0.5f;
            if (Mathf.Abs(p.x) <= h.x && Mathf.Abs(p.y) <= h.y && Mathf.Abs(p.z) <= h.z) return true;
        }
        return false;
    }

    // Для сюжету достатньо сидіти на будь-якій з призначених гойдалок.
    private bool IsRiding()
    {
        if (swings == null) return false;
        foreach (SwingInteraction s in swings)
            if (s != null && s.isActiveAndEnabled && s.IsRiding) return true;
        return false;
    }

    // Перевіряємо, чи є потрібні об’єкти для подальшого відкриття виходу.
    private bool CanLock()
    {
        if (exitPortal == null || playgroundCenter == null || swings == null) return false;
        foreach (SwingInteraction s in swings)
            if (s != null && s.isActiveAndEnabled) return true;
        return false;
    }

    // Розрізняємо перший і наступні візити. Обнуляємо таймери поточного візиту.
    private void BeginVisit()
    {
        inVisit = true;
        firstVisit = !HasVisitedCity;
        HasVisitedCity = true;
        repeatElapsed = scaryLineElapsed = 0f;
        scaryLineShown = false;
        repeatSearchPaused = repeatScaryPaused = false;
        searchSrc.loop = !firstVisit;
        closedOnce = rideComplete = playgroundLatched = false;
        searchStarted = megaPlayed = scaryStarted = swingLineShown = false;
        closedTime = rideTime = 0f;
        megaEnded = noteRead = false;
        noteLookTime = 0f;
        entryPosition = entrancePoint != null ? entrancePoint.position :
            (exitPortal != null ? exitPortal.transform.position : player.position);
        distantTimer = RandomDelay();
        outsideTime = playgroundSilenceTime = 0f;
        playgroundMusicStarted = wasNearMega = false;
        LogStory(firstVisit ? "First city visit started" : "Repeat city visit started");
        StopAll();
        ClearSubtitle();
        if (!firstVisit)
        {
            searchStarted = true;
            StartClip(searchSrc, searchMusic);
        }
    }

    // Беремо керування виходом, лише якщо інша система його ще не заблокувала.
    private void CloseGate()
    {
        closedOnce = true;
        closedTime = 0f;
        if (!CanLock())
        {
            Debug.LogWarning("[CityStoryAmbience] Exit portal, playground center or swings missing. Exit left open.", this);
            return;
        }
        oldLocked = exitPortal.Locked;
        if (oldLocked)
        {
            Debug.LogWarning("[CityStoryAmbience] Exit already locked by another system. Not taking ownership.", this);
            return;
        }
        oldRenderer = portalRenderer != null && portalRenderer.enabled;
        oldVisual = closedVisual != null && closedVisual.activeSelf;
        gateOwned = true;
        exitPortal.Locked = true;
        if (doorHinge != null)
        {
            StopDoorMotion();
            doorMotion = StartCoroutine(AnimateDoor(true));
        }
        else
        {
            if (portalRenderer != null) portalRenderer.enabled = false;
            if (closedVisual != null) closedVisual.SetActive(true);
            OnDoorClosed();
        }
    }

    // Відкриваємо лише власне блокування й уникаємо повторного запуску анімації.
    private void ReleaseGate(bool playSound)
    {
        if (!gateOwned) return;
        if (playSound && openingGate) return;
        StopDoorMotion();
        if (playSound && playDoorOpenSound && doorOpen != null && doorOpen != doorClose)
            doorSrc.PlayOneShot(doorOpen, doorVolume);
        if (playSound && doorHinge != null)
        {
            openingGate = true;
            doorMotion = StartCoroutine(AnimateDoor(false));
        }
        else FinishRelease();
    }

    private void StopDoorMotion()
    {
        if (doorMotion != null) StopCoroutine(doorMotion);
        doorMotion = null;
    }

    // Плавно повертаємо двері навколо шарніра протягом заданого часу.
    private IEnumerator AnimateDoor(bool closing)
    {
        Quaternion from = doorHinge.localRotation;
        Quaternion to = closing ? doorOpenRotation * Quaternion.Euler(doorClosedRotationOffset) : doorOpenRotation;
        float duration = Mathf.Max(0.05f, doorAnimationSeconds);
        float elapsed = 0f;
        while (elapsed < duration && doorHinge != null)
        {
            doorHinge.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
            elapsed += Time.deltaTime;
        }
        if (doorHinge != null) doorHinge.localRotation = to;
        doorMotion = null;
        if (closing)
        {
            if (portalRenderer != null) portalRenderer.enabled = false;
            OnDoorClosed();
        }
        else FinishRelease();
    }

    private void OnDoorClosed()
    {
        closedTime = 0f;
        if (doorClose != null) doorSrc.PlayOneShot(doorClose, doorVolume);
        LogStory("Exit closed (door close sound)");
        Say(closedLine);
    }

    // Повертаємо порталу стан, який він мав до сюжетної події.
    private void FinishRelease()
    {
        gateOwned = false;
        openingGate = false;
        if (doorHinge != null) doorHinge.localRotation = doorOpenRotation;
        if (exitPortal != null) exitPortal.Locked = oldLocked;
        if (portalRenderer != null) portalRenderer.enabled = oldRenderer;
        if (doorHinge == null && closedVisual != null) closedVisual.SetActive(oldVisual);
        LogStory("Exit released");
    }

    // Записка спрацьовує після безперервного погляду з близької відстані.
    private void UpdateNote(float dt)
    {
        if (noteRead || noteCollider == null || !noteCollider.enabled || !noteCollider.gameObject.activeInHierarchy) return;
        Camera cam = Camera.main;
        if (cam == null && player != null) cam = player.GetComponentInChildren<Camera>();
        if (cam == null) return;
        Vector3 origin = cam.transform.position;
        if ((noteCollider.ClosestPoint(origin) - origin).sqrMagnitude > noteLookDistance * noteLookDistance)
        {
            noteLookTime = 0f;
            return;
        }
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        // Стіна перед запискою перекриває промінь. Сторонні тригери ігноруємо.
        RaycastHit[] hits = Physics.RaycastAll(ray, noteLookDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        Collider nearest = null;
        float nearestDistance = float.PositiveInfinity;
        foreach (RaycastHit hit in hits)
        {
            Collider c = hit.collider;
            if (c == null || (c != noteCollider && c.isTrigger)) continue;
            if (player != null && (c.transform == player || c.transform.IsChildOf(player))) continue;
            if (hit.distance < nearestDistance) { nearestDistance = hit.distance; nearest = c; }
        }
        if (nearest != noteCollider) { noteLookTime = 0f; return; }
        noteLookTime += dt;
        if (noteLookTime < noteLookSeconds) return;
        noteRead = true;
        Say(noteLine);
        LogStory("Note read by looking at it");
    }

    // Після переміщень гравця оновлюємо етап візиту, таймери та звуки.
    private void LateUpdate()
    {
        FindPlayer();
        float dt = Time.deltaTime;
        Vector3 pos = player != null ? player.position : Vector3.zero;
        bool inside = player != null && player.gameObject.activeInHierarchy && IsInside(pos);
        if (!inside)
        {
            if (inVisit)
            {
                // Короткий вихід за межі зони ще не завершує візит.
                outsideTime += dt;
                if (outsideTime < cityExitGrace) return;
                inVisit = false;
                if (repeatSearchPaused) { searchSrc.Stop(); repeatSearchPaused = false; }
                if (repeatScaryPaused) { scarySrc.Stop(); repeatScaryPaused = false; }
                ReleaseGate(false);
                ClearSubtitle();
                LogStory("City visit ended");
            }
            FadeAll(dt);
            return;
        }
        outsideTime = 0f;
        if (!inVisit) BeginVisit();
        bool riding = IsRiding();
        bool inPlayground = playgroundCenter != null && FlatDistance(pos, playgroundCenter.position) <= playgroundRadius;
        if (firstVisit)
        {
            // Уперше закриваємо вихід після віддалення від точки входу.
            if (!closedOnce && FlatDistance(pos, entryPosition) >= closeDistance) CloseGate();
            if (closedOnce) closedTime += dt;
            if (!riding) UpdateNote(dt);
            else noteLookTime = 0f;

            if (riding)
            {
                playgroundLatched = true;
                // Рахуємо тривалість безперервної посадки. До завершення завдання злізати зарано.
                rideTime += dt;
                if (!swingLineShown && rideTime >= swingLineDelay)
                {
                    swingLineShown = true;
                    Say(swingLine);
                }
                if (!rideComplete && rideTime >= requiredRideSeconds)
                {
                    rideComplete = true;
                    LogStory("Required swing ride completed");
                }
            }
            else
            {
                rideTime = 0f;
                if (!inPlayground) playgroundLatched = false;
            }

            // Після катання треба також залишити майданчик, щоб почалося відкриття.
            if (rideComplete && !playgroundLatched && closedOnce)
            {
                if (doorMotion == null || openingGate) ReleaseGate(true);
                if (!scaryStarted)
                {
                    scaryStarted = true;
                    scaryLineElapsed = 0f;
                    LogStory("Playground left; scary ambience unlocked");
                }
            }
            if (scaryStarted && !playgroundLatched && !scaryLineShown)
            {
                scaryLineElapsed += dt;
                if (scaryLineElapsed >= scaryLineDelay)
                {
                    scaryLineShown = true;
                    Say(scaryLine);
                }
            }
            // Коли вихід звільнений, один раз повідомляємо про завершення історії.
            if (rideComplete && scaryStarted && !gateOwned && !FirstStoryCompleted)
            {
                FirstStoryCompleted = true;
                LogStory("First city story completed");
                onFirstStoryCompleted?.Invoke();
                if (!isActiveAndEnabled || !inVisit) return;
            }
        }
        else
        {
            // Під час наступних візитів змінюємо фон за таймером без блокування дверей.
            playgroundLatched = riding || inPlayground;
            if (!playgroundLatched && !scaryStarted)
            {
                repeatElapsed += dt;
                if (repeatElapsed >= repeatScaryDelay)
                {
                    scaryStarted = true;
                    LogStory("Repeat visit: scary ambience started");
                }
            }
        }

        // Пересуваємо джерела звуку вздовж краю урвища за гравцем.
        float cliffDist = CliffDistance(pos, out Vector3 cliffPoint);
        if (cliffStart != null)
        {
            cliffSrc.transform.position = cliffPoint;
            humSrc.transform.position = cliffPoint;
        }
        float cliffGain = 1f - Mathf.InverseLerp(Mathf.Min(cliffFullVolumeDistance, cliffRadius - 0.01f), cliffRadius, cliffDist);
        bool megaAllowed = firstVisit && scaryStarted && !playgroundLatched;
        bool nearMega = cliffStart != null && cliffDist <= megaTriggerDistance;
        if (nearMega && !wasNearMega)
            LogStory($"Mega zone entered: distance={cliffDist:F1} m, rideComplete={rideComplete}, playgroundLatched={playgroundLatched}, clip={(megaAmbience != null ? megaAmbience.name : "NONE")}, alreadyPlayed={megaPlayed}");
        wasNearMega = nearMega;
        // Звук мегаструктури запускаємо один раз за перший візит у відповідній фазі.
        if (megaAllowed && !megaPlayed && nearMega && megaAmbience != null)
        {
            megaPlayed = true;
            StartClip(megaSrc, megaAmbience);
            megaSrc.volume = Mathf.Min(megaVolume, 0.05f);
            Say(megaLine);
            LogStory($"Mega ambience started: {megaAmbience.name} ({megaAmbience.length:F1} s)");
        }
        if (megaPlayed && (!nearMega || !megaAllowed)) megaEnded = true;
        bool megaWanted = megaAllowed && nearMega && !megaEnded && megaSrc.isPlaying;

        bool searchWanted;
        // Визначаємо, які звукові шари зараз мають бути чутні.
        bool scaryWanted = scaryStarted && !playgroundLatched && !megaWanted;
        if (firstVisit)
        {
            if (closedOnce && doorMotion == null && !searchStarted && closedTime >= searchDelayAfterClose && !playgroundLatched && !rideComplete)
            {
                searchStarted = true;
                StartClip(searchSrc, searchMusic);
            }
            if (riding || rideComplete) searchStarted = true;
            searchWanted = searchSrc.isPlaying && !swingLineShown && !playgroundLatched && !rideComplete;
            FadeTimed(searchSrc, searchWanted ? searchVolume : 0, dt, true, musicFadeSeconds, searchVolume);
            Loop(scarySrc, scaryAmbience, scaryWanted, scaryVolume, dt);
        }
        else
        {
            searchWanted = !scaryStarted && !playgroundLatched && searchMusic != null;
            UpdateRepeatTrack(searchSrc, searchMusic, !scaryStarted, searchWanted, searchVolume, dt, ref repeatSearchPaused);
            UpdateRepeatTrack(scarySrc, scaryAmbience, scaryStarted, scaryWanted, scaryVolume, dt, ref repeatScaryPaused);
        }
        FadeTimed(megaSrc, megaWanted ? megaVolume : 0, dt, true,
            megaWanted ? megaFadeIn : megaFadeOut, megaVolume);
        bool allowDistant = !playgroundLatched && !megaWanted && !searchWanted;
        Fade(distantSrc, allowDistant ? distantVolume : 0, dt, true);
        UpdatePlaygroundMusic(dt);
        Loop(windSrc, cityWind, true, cityWindVolume * (playgroundLatched ? windDuringPlayground : 1f), dt);
        Loop(cliffSrc, cliffWind, cliffGain > 0, cliffWindVolume * cliffGain, dt);
        Loop(humSrc, megaHum, cliffGain > 0, megaHumVolume * cliffGain, dt);

        if (allowDistant && !distantSrc.isPlaying)
        {
            distantTimer -= dt;
            if (distantTimer <= 0) { distantTimer = RandomDelay(); PlayDistant(); }
        }
    }

    // Після приглушення ставимо трек на паузу, щоб продовжити з того ж місця.
    private void UpdateRepeatTrack(AudioSource source, AudioClip clip, bool phaseActive,
        bool audible, float volume, float dt, ref bool paused)
    {
        if (!phaseActive || clip == null)
        {
            if (paused) { source.Stop(); paused = false; }
            FadeTimed(source, 0f, dt, true, musicFadeSeconds, volume);
            return;
        }
        if (audible)
        {
            if (paused && source.clip == clip)
            {
                source.UnPause();
                paused = false;
            }
            else if (!source.isPlaying || source.clip != clip)
            {
                paused = false;
                StartClip(source, clip);
            }
            FadeTimed(source, volume, dt, false, musicFadeSeconds, volume);
        }
        else
        {
            FadeTimed(source, 0f, dt, false, musicFadeSeconds, volume);
            if (!paused && source.isPlaying && source.volume <= 0f)
            {
                source.Pause();
                paused = true;
            }
        }
    }

    // Перед музикою майданчика чекаємо, поки стихнуть інші сюжетні звуки.
    private void UpdatePlaygroundMusic(float dt)
    {
        if (!playgroundLatched)
        {
            playgroundSilenceTime = 0f;
            playgroundMusicStarted = false;
            FadeTimed(playgroundSrc, 0, dt, true, musicFadeSeconds, playgroundVolume);
            return;
        }

        if (!playgroundMusicStarted)
        {
            if (playgroundSrc.isPlaying) FadeTimed(playgroundSrc, 0, dt, true, musicFadeSeconds, playgroundVolume);
            bool otherMusicSilent = searchSrc.volume <= 0.001f && scarySrc.volume <= 0.001f &&
                megaSrc.volume <= 0.001f && distantSrc.volume <= 0.001f && playgroundSrc.volume <= 0.001f;
            if (otherMusicSilent) playgroundSilenceTime += dt;
            else playgroundSilenceTime = 0f;
            if (!otherMusicSilent || playgroundSilenceTime < playgroundMusicDelay) return;
            playgroundMusicStarted = true;
            if (playgroundMusic != null)
            {
                StartClip(playgroundSrc, playgroundMusic);
                LogStory("Playground music started after silence");
            }
        }
        if (playgroundMusic == null) return;
        if (!playgroundSrc.isPlaying) StartClip(playgroundSrc, playgroundMusic);
        FadeTimed(playgroundSrc, playgroundVolume, dt, false, playgroundFadeIn, playgroundVolume);
    }

    private void FadeTimed(AudioSource s, float target, float dt, bool stopAtZero, float seconds, float referenceVolume)
    {
        if (s == null) return;
        s.volume = Mathf.MoveTowards(s.volume, Mathf.Clamp01(target),
            dt * Mathf.Max(0.001f, referenceVolume) / Mathf.Max(0.1f, seconds));
        if (stopAtZero && target <= 0 && s.volume <= 0 && s.isPlaying) s.Stop();
    }

    private void LogStory(string message)
    {
        if (debugStory) Debug.Log("[CityStoryAmbience] " + message, this);
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    { a.y = b.y; return Vector3.Distance(a, b); }

    // Знаходимо найближчу до гравця точку відрізка урвища в площині XZ.
    private float CliffDistance(Vector3 pos, out Vector3 closest)
    {
        closest = pos;
        if (cliffStart == null) return float.PositiveInfinity;
        Vector3 start = cliffStart.position;
        Vector3 end = cliffEnd != null ? cliffEnd.position : start;
        Vector3 a = start; a.y = pos.y;
        Vector3 b = end; b.y = pos.y;
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(pos - a, ab) / ab.sqrMagnitude) : 0;
        closest = Vector3.Lerp(start, end, t);
        return FlatDistance(pos, closest);
    }

    private void StartClip(AudioSource s, AudioClip clip)
    {
        s.Stop(); s.clip = clip; s.volume = 0;
        if (clip != null) s.Play();
    }

    private void Loop(AudioSource s, AudioClip clip, bool wanted, float gain, float dt)
    {
        if (wanted && clip != null && (!s.isPlaying || s.clip != clip)) StartClip(s, clip);
        Fade(s, wanted && clip != null ? gain : 0, dt, !wanted || clip == null);
    }

    private void Fade(AudioSource s, float target, float dt, bool stopAtZero)
    {
        if (s == null) return;
        s.volume = Mathf.MoveTowards(s.volume, Mathf.Clamp01(target), dt / Mathf.Max(0.1f, musicFadeSeconds));
        if (stopAtZero && target <= 0 && s.volume <= 0 && s.isPlaying) s.Stop();
    }

    private float RandomDelay()
    {
        float min = Mathf.Max(1, Mathf.Min(distantInterval.x, distantInterval.y));
        return Random.Range(min, Mathf.Max(min, Mathf.Max(distantInterval.x, distantInterval.y)));
    }

    // Відтворюємо віддалений звук після випадкової затримки.
    private void PlayDistant()
    {
        AudioClip clip = null; int n = 0;
        if (distantSounds != null)
            foreach (AudioClip c in distantSounds)
                if (c != null && c != doorClose && c != doorOpen && Random.Range(0, ++n) == 0) clip = c;
        if (clip == null) return;
        Transform point = null; n = 0;
        if (distantPoints != null)
            foreach (Transform p in distantPoints)
                if (p != null && Random.Range(0, ++n) == 0) point = p;
        distantSrc.spatialBlend = point != null ? 1 : 0;
        if (point != null) distantSrc.transform.position = point.position;
        StartClip(distantSrc, clip);
        LogStory("Random distant sound: " + clip.name);
    }

    // Готуємо текстовий елемент для реплік.
    private void SetupSubtitles()
    {
        automaticSubtitle = subtitle == null;
        if (automaticSubtitle)
        {
            GameObject canvasObject = new GameObject("Canvas_CitySubtitles", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 55;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject panelObject = new GameObject("SubtitlePanel", typeof(RectTransform));
            panelObject.transform.SetParent(canvasObject.transform, false);
            RectTransform panel = (RectTransform)panelObject.transform;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0f);
            panel.anchoredPosition = new Vector2(0f, 38f);
            panel.sizeDelta = new Vector2(960f, 100f);

            GameObject textObject = new GameObject("SubtitleText", typeof(RectTransform));
            textObject.transform.SetParent(panel, false);
            RectTransform rect = (RectTransform)textObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(18f, 8f);
            rect.offsetMax = new Vector2(-18f, -8f);
            subtitle = textObject.AddComponent<TextMeshProUGUI>();
            subtitle.fontSize = 28f;
            subtitle.color = new Color(0.92f, 0.98f, 0.95f, 1f);
            subtitle.alignment = TextAlignmentOptions.Center;
            subtitle.textWrappingMode = TextWrappingModes.Normal;
            subtitle.raycastTarget = false;
        }
        ApplySubtitleFont();
        subtitleColor = subtitle.color;
        if (subtitleTypeClip == null)
            subtitleTypeClip = Resources.Load<AudioClip>("Audio/sfx_subtitle_type");
        subtitleTypeSource = Source("Subtitle Typing", false, effectsMixerGroup);
        subtitleTypeSource.volume = 1f;
    }

    private void ApplySubtitleFont()
    {
        if (subtitle == null) return;
        if (subtitleFont != null)
        {
            subtitle.font = subtitleFont;
            return;
        }
        if (!automaticSubtitle) return;
        CutsceneSubtitlesUI cutscene = FindFirstObjectByType<CutsceneSubtitlesUI>(FindObjectsInactive.Include);
        if (cutscene != null)
        {
            TMP_Text original = cutscene.GetComponentInChildren<TMP_Text>(true);
            if (original != null && original.font != null)
            {
                subtitle.font = original.font;
                subtitle.fontSharedMaterial = original.fontSharedMaterial;
                return;
            }
        }
        foreach (TMP_FontAsset font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            if (font != null && font.name.IndexOf("Fixedsys", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                subtitle.font = font;
                return;
            }
#if UNITY_EDITOR
        TMP_FontAsset editorFont = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Fonts/Fixedsys_SDF.asset");
        if (editorFont != null) subtitle.font = editorFont;
#endif
    }

    private void Say(string line)
    {
        if (subtitle == null || string.IsNullOrWhiteSpace(line)) return;
        // Репліки потрапляють у чергу й не переривають одна одну.
        subtitleQueue.Enqueue(line);
        if (subtitleRoutine == null) subtitleRoutine = StartCoroutine(PlaySubtitles());
    }

    // Беремо репліку з черги, відкриваємо символи поступово й плавно ховаємо текст.
    private IEnumerator PlaySubtitles()
    {
        ApplySubtitleFont();
        while (subtitleQueue.Count > 0)
        {
            string line = subtitleQueue.Dequeue();
            subtitle.text = line;
            subtitle.color = subtitleColor;
            subtitle.maxVisibleCharacters = 0;
            subtitle.gameObject.SetActive(true);
            subtitle.ForceMeshUpdate();
            int total = subtitle.textInfo.characterCount;
            float elapsed = 0f;
            int visible = 0;
            while (visible < total)
            {
                elapsed += Time.deltaTime;
                int next = Mathf.Min(total, Mathf.FloorToInt(elapsed * Mathf.Max(1f, subtitleCharsPerSecond)) + 1);
                if (next > visible)
                {
                    visible = next;
                    subtitle.maxVisibleCharacters = visible;
                    PlaySubtitleTick(visible, line);
                }
                yield return null;
            }
            subtitle.maxVisibleCharacters = total;
            yield return new WaitForSeconds(Mathf.Max(0.1f, subtitleSeconds));
            elapsed = 0f;
            while (elapsed < subtitleFadeSeconds)
            {
                Color c = subtitleColor;
                c.a *= 1f - Mathf.Clamp01(elapsed / subtitleFadeSeconds);
                subtitle.color = c;
                yield return null;
                elapsed += Time.deltaTime;
            }
            HideSubtitle();
        }
        subtitleRoutine = null;
    }

    private void PlaySubtitleTick(int visible, string line)
    {
        if (subtitleTypeClip == null || subtitleTypeSource == null || line.Length == 0) return;
        if (visible % Mathf.Max(1, subtitleCharsPerSound) != 0) return;
        int index = Mathf.Clamp(visible - 1, 0, line.Length - 1);
        if (char.IsWhiteSpace(line[index])) return;
        subtitleTypeSource.pitch = Random.Range(0.94f, 1.06f);
        subtitleTypeSource.PlayOneShot(subtitleTypeClip, subtitleTypeVolume);
    }

    private void HideSubtitle()
    {
        if (subtitle == null) return;
        subtitle.text = string.Empty;
        subtitle.maxVisibleCharacters = 0;
        subtitle.color = subtitleColor;
        subtitle.gameObject.SetActive(false);
    }

    private void ClearSubtitle()
    {
        if (subtitleRoutine != null) StopCoroutine(subtitleRoutine);
        subtitleRoutine = null;
        subtitleQueue.Clear();
        if (subtitleTypeSource != null) subtitleTypeSource.Stop();
        HideSubtitle();
    }

    private AudioSource[] Layers() => new[] { windSrc, searchSrc, playgroundSrc, scarySrc, megaSrc, cliffSrc, humSrc, distantSrc };
    private void FadeAll(float dt)
    {
        Fade(windSrc, 0, dt, true); Fade(searchSrc, 0, dt, true);
        Fade(playgroundSrc, 0, dt, true); Fade(scarySrc, 0, dt, true);
        Fade(megaSrc, 0, dt, true); Fade(cliffSrc, 0, dt, true);
        Fade(humSrc, 0, dt, true); Fade(distantSrc, 0, dt, true);
        if (doorSrc != null && doorSrc.isPlaying) doorSrc.Stop();
    }
    private void StopAll()
    {
        foreach (AudioSource s in Layers()) if (s != null) { s.Stop(); s.volume = 0; }
        if (doorSrc != null) doorSrc.Stop();
    }
    // При вимкненні припиняємо відтворення й очищаємо стан візиту.
    private void OnDisable()
    {
        ReleaseGate(false); StopDoorMotion(); StopAll(); ClearSubtitle(); inVisit = false;
    }
    private void OnDrawGizmosSelected()
    {
        if (playgroundCenter != null) { Gizmos.color = Color.green; Gizmos.DrawWireSphere(playgroundCenter.position, playgroundRadius); }
        if (entrancePoint != null || exitPortal != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(entrancePoint != null ? entrancePoint.position : exitPortal.transform.position, closeDistance);
        }
        if (cliffStart != null)
        {
            Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(cliffStart.position, cliffRadius);
            if (cliffEnd != null) { Gizmos.DrawLine(cliffStart.position, cliffEnd.position); Gizmos.DrawWireSphere(cliffEnd.position, cliffRadius); }
        }
    }
}
