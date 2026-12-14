using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Керує звуками дверей та основними фоновими звуками локацій:
/// - Hub (нафтобаза на воді), Windmills (вітряки), DreamCore (дрімкор).
/// Працює автоматично через Resources/Audio, старі скрипти не змінює.
/// </summary>
public class LocationAudioManager : MonoBehaviour
{
    public static LocationAudioManager Instance { get; private set; }

    private struct DoorState
    {
        public bool isOpen;
        public bool isLocked;
    }

    private class LocationChannel
    {
        public string sceneName;
        public AudioSource source;
        public float targetVolume;
    }

    [Header("Звуки дверей")]
    [SerializeField] private AudioClip doorOpenClip;
    [SerializeField] private AudioClip doorCloseClip;
    [SerializeField] private AudioClip doorUnlockClip;
    [SerializeField] private AudioClip armoredDoorUnlockClip;
    [Range(0f, 1f)]
    [SerializeField] private float doorVolume = 0.75f;
    [SerializeField] private Vector2 pitchVariation = new Vector2(0.95f, 1.05f);

    [Header("Основні фонові звуки локацій")]
    [SerializeField] private AudioClip hubAmbientClip;
    [Range(0f, 1f)]
    [SerializeField] private float hubAmbientVolume = 0.16f;

    [SerializeField] private AudioClip windmillsAmbientClip;
    [Range(0f, 1f)]
    [SerializeField] private float windmillsAmbientVolume = 0.35f;

    [SerializeField] private AudioClip dreamcoreAmbientClip;
    [Range(0f, 1f)]
    [SerializeField] private float dreamcoreAmbientVolume = 0.45f;

    [SerializeField] private float ambientFadeSpeed = 1.8f;

    private AudioSource uiSfxSource;
    private Transform playerTransform;
    private Vector3 lastPlayerPosition;
    private bool hasLastPlayerPos;
    private string currentLocationScene;

    private readonly List<LocationChannel> locationChannels = new List<LocationChannel>();
    private readonly Dictionary<Door, DoorState> trackedDoors = new Dictionary<Door, DoorState>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureAutoInstance()
    {
        if (Instance == null && FindFirstObjectByType<LocationAudioManager>() == null)
        {
            GameObject go = new GameObject("LocationAudioManager");
            go.AddComponent<LocationAudioManager>();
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

        GameObject child = new GameObject("Door_UI_SFX");
        child.transform.SetParent(transform, false);
        uiSfxSource = child.AddComponent<AudioSource>();
        uiSfxSource.loop = false;
        uiSfxSource.playOnAwake = false;
        uiSfxSource.spatialBlend = 0f;

        if (doorOpenClip == null) doorOpenClip = Resources.Load<AudioClip>("Audio/sfx_door_open");
        if (doorCloseClip == null) doorCloseClip = Resources.Load<AudioClip>("Audio/sfx_door_close");
        if (doorUnlockClip == null) doorUnlockClip = Resources.Load<AudioClip>("Audio/sfx_armored_door_unlock");
        if (armoredDoorUnlockClip == null) armoredDoorUnlockClip = Resources.Load<AudioClip>("Audio/sfx_armored_door_unlock");

        if (hubAmbientClip == null) hubAmbientClip = Resources.Load<AudioClip>("Audio/ambient_hub_layer");
        if (windmillsAmbientClip == null) windmillsAmbientClip = Resources.Load<AudioClip>("Audio/ambient_windmills_layer");
        if (dreamcoreAmbientClip == null) dreamcoreAmbientClip = Resources.Load<AudioClip>("Audio/ambient_dreamcore_layer");

        AddLocationChannel("Hub", hubAmbientClip, hubAmbientVolume);
        AddLocationChannel("Windmills", windmillsAmbientClip, windmillsAmbientVolume);
        AddLocationChannel("DreamCore", dreamcoreAmbientClip, dreamcoreAmbientVolume);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        ArmoredDoorController.OnDoorUnlocked += HandleArmoredDoorUnlocked;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        ArmoredDoorController.OnDoorUnlocked -= HandleArmoredDoorUnlocked;
    }

    private void Start()
    {
        RefreshTrackedDoors();
        currentLocationScene = DetectPlayerLocationScene();
    }

    private void Update()
    {
        UpdateDoorSounds();
        UpdateLocationAmbients();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RefreshTrackedDoors();
    }

    private void AddLocationChannel(string sceneName, AudioClip clip, float targetVol)
    {
        if (clip == null) return;

        GameObject chObj = new GameObject("Ambient_" + sceneName);
        chObj.transform.SetParent(transform, false);

        AudioSource src = chObj.AddComponent<AudioSource>();
        src.clip = clip;
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.volume = 0f;

        locationChannels.Add(new LocationChannel
        {
            sceneName = sceneName,
            source = src,
            targetVolume = targetVol
        });
    }

    private void UpdateLocationAmbients()
    {
        if (locationChannels.Count == 0) return;

        if (playerTransform == null)
        {
            PlayerMovement pm = FindFirstObjectByType<PlayerMovement>();
            if (pm != null)
            {
                playerTransform = pm.transform;
                lastPlayerPosition = playerTransform.position;
                hasLastPlayerPos = true;
                currentLocationScene = DetectPlayerLocationScene();
            }
        }
        else if (!hasLastPlayerPos)
        {
            lastPlayerPosition = playerTransform.position;
            hasLastPlayerPos = true;
            currentLocationScene = DetectPlayerLocationScene();
        }
        else
        {
            // Оновлюємо локацію тільки в момент телепортації через портал (різкий стрибок > 6 м за кадр)
            float movedSqr = (playerTransform.position - lastPlayerPosition).sqrMagnitude;
            lastPlayerPosition = playerTransform.position;
            if (movedSqr > 36f)
            {
                currentLocationScene = DetectPlayerLocationScene();
            }
        }

        for (int i = 0; i < locationChannels.Count; i++)
        {
            LocationChannel ch = locationChannels[i];
            if (ch.source == null) continue;

            bool isActiveLocation = string.Equals(ch.sceneName, currentLocationScene, System.StringComparison.OrdinalIgnoreCase);
            float desiredVol = isActiveLocation ? ch.targetVolume : 0f;

            if (desiredVol > 0f && !ch.source.isPlaying)
            {
                ch.source.Play();
            }

            ch.source.volume = Mathf.MoveTowards(ch.source.volume, desiredVol, ambientFadeSpeed * Time.unscaledDeltaTime);

            if (desiredVol <= 0f && ch.source.volume <= 0.001f && ch.source.isPlaying)
            {
                ch.source.Stop();
            }
        }
    }

    private string DetectPlayerLocationScene()
    {
        if (playerTransform == null)
        {
            PlayerMovement pm = FindFirstObjectByType<PlayerMovement>();
            if (pm != null) playerTransform = pm.transform;
        }

        if (playerTransform != null)
        {
            PortalAnchor[] anchors = FindObjectsByType<PortalAnchor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            float bestDistSqr = float.MaxValue;
            string nearestScene = null;

            for (int i = 0; i < anchors.Length; i++)
            {
                PortalAnchor anchor = anchors[i];
                if (anchor == null) continue;

                float dSqr = (anchor.transform.position - playerTransform.position).sqrMagnitude;
                if (dSqr < bestDistSqr)
                {
                    bestDistSqr = dSqr;
                    nearestScene = anchor.gameObject.scene.name;
                }
            }

            if (!string.IsNullOrEmpty(nearestScene))
            {
                return nearestScene;
            }
        }

        return SceneManager.GetActiveScene().name;
    }

    // ---- Двері ----

    private void RefreshTrackedDoors()
    {
        Door[] doors = FindObjectsByType<Door>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < doors.Length; i++)
        {
            Door d = doors[i];
            if (d != null && !trackedDoors.ContainsKey(d))
            {
                trackedDoors[d] = new DoorState { isOpen = d.IsOpen, isLocked = d.IsLocked };
            }
        }
    }

    private void UpdateDoorSounds()
    {
        if (trackedDoors.Count == 0) return;

        List<Door> keys = new List<Door>(trackedDoors.Keys);
        for (int i = 0; i < keys.Count; i++)
        {
            Door door = keys[i];
            if (door == null)
            {
                trackedDoors.Remove(door);
                continue;
            }

            DoorState prev = trackedDoors[door];
            bool isOpenNow = door.IsOpen;
            bool isLockedNow = door.IsLocked;

            if (prev.isLocked && !isLockedNow)
            {
                AudioClip unlockClip = doorUnlockClip != null ? doorUnlockClip : armoredDoorUnlockClip;
                PlaySfxAtPoint(unlockClip, door.transform.position, doorVolume, 18f);
            }

            if (isOpenNow != prev.isOpen)
            {
                AudioClip clip = isOpenNow ? doorOpenClip : doorCloseClip;
                PlaySfxAtPoint(clip, door.transform.position, doorVolume, 18f);
            }

            if (isOpenNow != prev.isOpen || isLockedNow != prev.isLocked)
            {
                trackedDoors[door] = new DoorState { isOpen = isOpenNow, isLocked = isLockedNow };
            }
        }
    }

    private void HandleArmoredDoorUnlocked(string doorId)
    {
        if (armoredDoorUnlockClip != null && uiSfxSource != null)
        {
            uiSfxSource.pitch = Random.Range(pitchVariation.x, pitchVariation.y);
            uiSfxSource.PlayOneShot(armoredDoorUnlockClip, doorVolume);
        }
    }

    private void PlaySfxAtPoint(AudioClip clip, Vector3 position, float volume, float maxDistance)
    {
        if (clip == null) return;

        GameObject tempObj = new GameObject("Temp_DoorAudio3D");
        tempObj.transform.position = position;

        AudioSource src = tempObj.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = Mathf.Clamp01(volume);
        src.pitch = Random.Range(pitchVariation.x, pitchVariation.y);
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.minDistance = 1f;
        src.maxDistance = Mathf.Max(2f, maxDistance);
        src.Play();

        Destroy(tempObj, clip.length / Mathf.Max(0.1f, src.pitch) + 0.1f);
    }
}
