using System.Collections.Generic;
using System.Reflection;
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

    private class ValveAudioState
    {
        public ArmoredDoorController door;
        public Transform leafSoundAnchor;
        public AudioSource source;
        public float lastValveProgress;
        public float stopGraceTimer;
        public bool wasLeafTargetOpen;
    }

    [Header("Звуки дверей, предметів та кодового замка")]
    [SerializeField] private AudioClip doorOpenClip;
    [SerializeField] private AudioClip doorCloseClip;
    [SerializeField] private AudioClip doorUnlockClip;
    [SerializeField] private AudioClip armoredDoorUnlockClip;
    [SerializeField] private AudioClip armoredDoorOpenClip;
    [SerializeField] private AudioClip armoredDoorCloseClip;
    [SerializeField] private AudioClip wrongPasswordClip;
    [SerializeField] private AudioClip valveTurnClip;
    [SerializeField] private AudioClip itemPickupClip;
    [SerializeField] private AudioClip mopWashClip;
    [SerializeField] private AudioClip flashlightBurnoutClip;
    [SerializeField] private AudioClip shiftFailClip;
    [SerializeField] private AudioClip blackoutClip;
    [Range(0f, 1f)]
    [SerializeField] private float doorVolume = 0.75f;
    [Range(0f, 1f)]
    [SerializeField] private float wrongPasswordVolume = 0.7f;
    [Range(0f, 1f)]
    [SerializeField] private float valveVolume = 0.6f;
    [Range(0f, 1f)]
    [SerializeField] private float pickupVolume = 0.7f;
    [Range(0f, 1f)]
    [SerializeField] private float mopVolume = 0.55f;
    [Range(0f, 1f)]
    [SerializeField] private float flashlightBurnoutVolume = 0.75f;
    [Range(0f, 1f)]
    [SerializeField] private float shiftFailVolume = 0.85f;
    [Range(0f, 1f)]
    [SerializeField] private float blackoutVolume = 0.85f;
    [SerializeField] private Vector2 pitchVariation = new Vector2(0.95f, 1.05f);

    [Header("Основні фонові звуки та музика локацій")]
    [SerializeField] private AudioClip hubAmbientClip;
    [Range(0f, 1f)]
    [SerializeField] private float hubAmbientVolume = 0.16f;
    [SerializeField] private AudioClip hubMusicClip;
    [Range(0f, 1f)]
    [SerializeField] private float hubMusicVolume = 0.24f;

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
    private readonly List<ValveAudioState> trackedValves = new List<ValveAudioState>();
    private volatile bool pendingWrongPasswordSfx;
    private float lastWrongPasswordTime = -10f;

    private InventorySystem trackedInventory;
    private int lastInventoryTotalCount;
    private CarrySystem trackedCarrySystem;
    private bool wasHoldingCarryable;
    private float lastPickupSfxTime = -10f;

    private AudioSource mopSfxSource;
    private Flashlight trackedFlashlight;
    private bool wasBreakingDown;
    private bool wasBlackoutActive;
    private FieldInfo armoredLeafTargetField;
    private FieldInfo shiftBreakingDownField;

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
        if (armoredDoorOpenClip == null) armoredDoorOpenClip = Resources.Load<AudioClip>("Audio/sfx_armored_door_open");
        if (armoredDoorCloseClip == null) armoredDoorCloseClip = Resources.Load<AudioClip>("Audio/sfx_armored_door_close");
        if (wrongPasswordClip == null) wrongPasswordClip = Resources.Load<AudioClip>("Audio/sfx_wrong_password");
        if (valveTurnClip == null) valveTurnClip = Resources.Load<AudioClip>("Audio/sfx_valve_turn");
        if (itemPickupClip == null) itemPickupClip = Resources.Load<AudioClip>("Audio/sfx_item_pickup");
        if (mopWashClip == null) mopWashClip = Resources.Load<AudioClip>("Audio/sfx_mop_wash");
        if (flashlightBurnoutClip == null) flashlightBurnoutClip = Resources.Load<AudioClip>("Audio/sfx_flashlight_burnout");
        if (shiftFailClip == null) shiftFailClip = Resources.Load<AudioClip>("Audio/sfx_shift_fail");
        if (blackoutClip == null) blackoutClip = Resources.Load<AudioClip>("Audio/sfx_blackout");

        armoredLeafTargetField = typeof(ArmoredDoorController).GetField("leafTarget", BindingFlags.NonPublic | BindingFlags.Instance);
        shiftBreakingDownField = typeof(ShiftManager).GetField("breakingDown", BindingFlags.NonPublic | BindingFlags.Instance);

        if (mopWashClip != null)
        {
            GameObject mopObj = new GameObject("Mop_Loop_SFX");
            mopObj.transform.SetParent(transform, false);
            mopSfxSource = mopObj.AddComponent<AudioSource>();
            mopSfxSource.clip = mopWashClip;
            mopSfxSource.loop = true;
            mopSfxSource.playOnAwake = false;
            mopSfxSource.spatialBlend = 0f;
            mopSfxSource.volume = 0f;
        }

        if (hubAmbientClip == null) hubAmbientClip = Resources.Load<AudioClip>("Audio/ambient_hub_layer");
        if (hubMusicClip == null) hubMusicClip = Resources.Load<AudioClip>("Audio/music_hub_ambient");
        if (windmillsAmbientClip == null) windmillsAmbientClip = Resources.Load<AudioClip>("Audio/ambient_windmills_layer");
        if (dreamcoreAmbientClip == null) dreamcoreAmbientClip = Resources.Load<AudioClip>("Audio/ambient_dreamcore_layer");

        AddLocationChannel("Hub", hubAmbientClip, hubAmbientVolume, "Ambient_Hub");
        AddLocationChannel("Hub", hubMusicClip, hubMusicVolume, "Music_Hub");
        AddLocationChannel("Windmills", windmillsAmbientClip, windmillsAmbientVolume, "Ambient_Windmills");
        AddLocationChannel("DreamCore", dreamcoreAmbientClip, dreamcoreAmbientVolume, "Ambient_DreamCore");
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        ArmoredDoorController.OnDoorUnlocked += HandleArmoredDoorUnlocked;
        PaperPickup.OnCollected += HandlePaperCollected;
        Application.logMessageReceived += HandleLogMessage;
        BindPlayerPickupSystems();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        ArmoredDoorController.OnDoorUnlocked -= HandleArmoredDoorUnlocked;
        PaperPickup.OnCollected -= HandlePaperCollected;
        Application.logMessageReceived -= HandleLogMessage;
        UnbindPlayerPickupSystems();
    }

    private void Start()
    {
        RefreshTrackedDoors();
        RefreshTrackedValves();
        BindPlayerPickupSystems();
        currentLocationScene = DetectPlayerLocationScene();
    }

    private void Update()
    {
        UpdatePendingKeypadSfx();
        UpdateCarryPickupSound();
        UpdateMopWashSound();
        UpdateShiftFailSound();
        UpdateBlackoutSound();
        UpdateDoorSounds();
        UpdateValveSounds();
        UpdateLocationAmbients();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RefreshTrackedDoors();
        RefreshTrackedValves();
        BindPlayerPickupSystems();
    }

    private void AddLocationChannel(string sceneName, AudioClip clip, float targetVol, string channelName = null)
    {
        if (clip == null) return;

        GameObject chObj = new GameObject(string.IsNullOrEmpty(channelName) ? "Ambient_" + sceneName : channelName);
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

    private void HandleLogMessage(string condition, string stackTrace, LogType type)
    {
        if (!string.IsNullOrEmpty(condition) &&
            condition.Contains("[Keypad ") &&
            condition.Contains("Неправильний код:"))
        {
            pendingWrongPasswordSfx = true;
        }
    }

    private void UpdatePendingKeypadSfx()
    {
        if (!pendingWrongPasswordSfx) return;
        pendingWrongPasswordSfx = false;

        if (Time.unscaledTime - lastWrongPasswordTime < 0.25f) return;
        lastWrongPasswordTime = Time.unscaledTime;

        if (wrongPasswordClip != null && uiSfxSource != null)
        {
            uiSfxSource.pitch = 1f;
            uiSfxSource.PlayOneShot(wrongPasswordClip, wrongPasswordVolume);
        }
    }

    private void RefreshTrackedValves()
    {
        if (valveTurnClip == null) return;

        ArmoredDoorController[] armoredDoors = FindObjectsByType<ArmoredDoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < armoredDoors.Length; i++)
        {
            ArmoredDoorController door = armoredDoors[i];
            if (door == null) continue;

            bool alreadyTracked = false;
            for (int j = 0; j < trackedValves.Count; j++)
            {
                if (trackedValves[j].door == door)
                {
                    alreadyTracked = true;
                    break;
                }
            }
            if (alreadyTracked) continue;

            ArmoredDoorValve valve = door.GetComponentInChildren<ArmoredDoorValve>(true);
            ArmoredDoorLeafInteractable leaf = door.GetComponentInChildren<ArmoredDoorLeafInteractable>(true);
            Vector3 soundPos = valve != null ? valve.transform.position : door.transform.position;
            Transform leafAnchor = leaf != null ? leaf.transform : (valve != null ? valve.transform : door.transform);

            GameObject valveSfxObj = new GameObject($"ValveAudio_{door.DoorId}");
            valveSfxObj.transform.SetParent(transform, false);
            valveSfxObj.transform.position = soundPos;

            AudioSource src = valveSfxObj.AddComponent<AudioSource>();
            src.clip = valveTurnClip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 1.5f;
            src.maxDistance = 18f;
            src.volume = 0f;

            trackedValves.Add(new ValveAudioState
            {
                door = door,
                leafSoundAnchor = leafAnchor,
                source = src,
                lastValveProgress = door.ValveProgress,
                stopGraceTimer = 0f,
                wasLeafTargetOpen = ReadArmoredLeafTargetOpen(door)
            });
        }
    }

    private bool ReadArmoredLeafTargetOpen(ArmoredDoorController door)
    {
        if (door == null) return false;
        if (armoredLeafTargetField != null)
        {
            object val = armoredLeafTargetField.GetValue(door);
            if (val is float f) return f > 0.5f;
        }
        return door.LeafOpenOrMoving;
    }

    private void UpdateValveSounds()
    {
        if (trackedValves.Count == 0) return;

        for (int i = trackedValves.Count - 1; i >= 0; i--)
        {
            ValveAudioState state = trackedValves[i];
            if (state.door == null || state.source == null)
            {
                if (state.source != null) Destroy(state.source.gameObject);
                trackedValves.RemoveAt(i);
                continue;
            }

            bool isLeafTargetOpen = ReadArmoredLeafTargetOpen(state.door);
            if (isLeafTargetOpen != state.wasLeafTargetOpen)
            {
                state.wasLeafTargetOpen = isLeafTargetOpen;
                AudioClip leafClip = isLeafTargetOpen ? armoredDoorOpenClip : armoredDoorCloseClip;
                Vector3 pos = state.leafSoundAnchor != null ? state.leafSoundAnchor.position : state.door.transform.position;
                PlaySfxAtPoint(leafClip, pos, 0.68f, 28f, 0.6f, 4f);
            }

            if (valveTurnClip == null) continue;

            float currentProgress = state.door.ValveProgress;
            float delta = Mathf.Abs(currentProgress - state.lastValveProgress);
            state.lastValveProgress = currentProgress;

            if (delta > 0.0005f)
            {
                state.stopGraceTimer = 0.14f;
            }
            else if (state.stopGraceTimer > 0f)
            {
                state.stopGraceTimer -= Time.deltaTime;
            }

            bool isTurning = state.stopGraceTimer > 0f;
            float targetVol = isTurning ? valveVolume : 0f;

            if (isTurning && !state.source.isPlaying)
            {
                state.source.Play();
            }

            state.source.volume = Mathf.MoveTowards(state.source.volume, targetVol, Time.deltaTime * 8f);
            state.source.pitch = Mathf.Lerp(0.95f, 1.06f, Mathf.Clamp01(delta * 120f));

            if (!isTurning && state.source.volume <= 0.001f && state.source.isPlaying)
            {
                state.source.Pause();
            }
        }
    }

    // ---- Підбирання предметів та сміття ----

    private void BindPlayerPickupSystems()
    {
        if (trackedInventory == null)
        {
            trackedInventory = FindFirstObjectByType<InventorySystem>();
            if (trackedInventory != null)
            {
                lastInventoryTotalCount = GetTotalInventoryAmount(trackedInventory);
                trackedInventory.OnInventoryChanged += HandleInventoryChanged;
            }
        }

        if (trackedCarrySystem == null)
        {
            trackedCarrySystem = FindFirstObjectByType<CarrySystem>();
            if (trackedCarrySystem != null)
            {
                wasHoldingCarryable = trackedCarrySystem.IsHolding;
            }
        }

        if (trackedFlashlight == null)
        {
            trackedFlashlight = FindFirstObjectByType<Flashlight>();
            if (trackedFlashlight != null)
            {
                trackedFlashlight.OverheatChanged += HandleFlashlightOverheatChanged;
            }
        }
    }

    private void UnbindPlayerPickupSystems()
    {
        if (trackedInventory != null)
        {
            trackedInventory.OnInventoryChanged -= HandleInventoryChanged;
            trackedInventory = null;
        }
        if (trackedFlashlight != null)
        {
            trackedFlashlight.OverheatChanged -= HandleFlashlightOverheatChanged;
            trackedFlashlight = null;
        }
        trackedCarrySystem = null;
    }

    private void HandleFlashlightOverheatChanged(bool isOverheated)
    {
        if (!isOverheated || flashlightBurnoutClip == null || uiSfxSource == null) return;

        uiSfxSource.pitch = 1f;
        uiSfxSource.PlayOneShot(flashlightBurnoutClip, flashlightBurnoutVolume);
    }

    private void UpdateMopWashSound()
    {
        if (mopSfxSource == null || mopWashClip == null) return;

        bool isMopping = MopTool.Instance != null && MopTool.Instance.IsMopping;
        if (isMopping && !mopSfxSource.isPlaying)
        {
            mopSfxSource.Play();
        }

        float targetVol = isMopping ? mopVolume : 0f;
        mopSfxSource.volume = Mathf.MoveTowards(mopSfxSource.volume, targetVol, Time.deltaTime * 10f);

        if (!isMopping && mopSfxSource.volume <= 0.001f && mopSfxSource.isPlaying)
        {
            mopSfxSource.Pause();
        }
    }

    private void UpdateShiftFailSound()
    {
        bool isBreakingDown = false;
        if (ShiftManager.Instance != null)
        {
            if (shiftBreakingDownField != null)
            {
                object val = shiftBreakingDownField.GetValue(ShiftManager.Instance);
                if (val is bool b) isBreakingDown = b;
            }
            else if (ShiftTransitionUI.Instance != null &&
                     ShiftTransitionUI.Instance.IsPlaying &&
                     PlayerStress.Instance != null &&
                     PlayerStress.Instance.currentStress >= 0.95f)
            {
                isBreakingDown = true;
            }
        }

        if (!wasBreakingDown && isBreakingDown)
        {
            if (shiftFailClip != null && uiSfxSource != null)
            {
                uiSfxSource.pitch = 1f;
                uiSfxSource.PlayOneShot(shiftFailClip, shiftFailVolume);
            }
        }

        wasBreakingDown = isBreakingDown;
    }

    private void UpdateBlackoutSound()
    {
        bool isBlackoutNow = MonitorPowerGate.PowerOut;
        if (!wasBlackoutActive && isBlackoutNow)
        {
            if (blackoutClip != null && uiSfxSource != null)
            {
                uiSfxSource.pitch = 1f;
                uiSfxSource.PlayOneShot(blackoutClip, blackoutVolume);
            }
        }
        wasBlackoutActive = isBlackoutNow;
    }

    private void HandleInventoryChanged()
    {
        if (trackedInventory == null) return;

        int newTotal = GetTotalInventoryAmount(trackedInventory);
        if (newTotal > lastInventoryTotalCount)
        {
            PlayItemPickupSound();
        }
        lastInventoryTotalCount = newTotal;
    }

    private static int GetTotalInventoryAmount(InventorySystem inventory)
    {
        if (inventory == null) return 0;

        int total = 0;
        for (int i = 0; i < inventory.SlotCount; i++)
        {
            InventorySystem.Slot slot = inventory.GetSlot(i);
            if (slot.item != null) total += slot.amount;
        }
        return total;
    }

    private void HandlePaperCollected(PaperPickup paper)
    {
        PlayItemPickupSound();
    }

    private void UpdateCarryPickupSound()
    {
        if (trackedCarrySystem == null)
        {
            trackedCarrySystem = FindFirstObjectByType<CarrySystem>();
            if (trackedCarrySystem == null) return;
            wasHoldingCarryable = trackedCarrySystem.IsHolding;
            return;
        }

        bool isHoldingNow = trackedCarrySystem.IsHolding;
        if (!wasHoldingCarryable && isHoldingNow)
        {
            PlayItemPickupSound();
        }
        wasHoldingCarryable = isHoldingNow;
    }

    private void PlayItemPickupSound()
    {
        if (itemPickupClip == null || uiSfxSource == null) return;
        if (Time.unscaledTime - lastPickupSfxTime < 0.08f) return;

        lastPickupSfxTime = Time.unscaledTime;
        uiSfxSource.pitch = Random.Range(pitchVariation.x, pitchVariation.y);
        uiSfxSource.PlayOneShot(itemPickupClip, pickupVolume);
    }

    private void PlaySfxAtPoint(AudioClip clip, Vector3 position, float volume, float maxDistance, float spatialBlend = 1f, float minDistance = 1f)
    {
        if (clip == null) return;

        GameObject tempObj = new GameObject("Temp_DoorAudio3D");
        tempObj.transform.position = position;

        AudioSource src = tempObj.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = Mathf.Clamp01(volume);
        src.pitch = Random.Range(pitchVariation.x, pitchVariation.y);
        src.spatialBlend = Mathf.Clamp01(spatialBlend);
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.minDistance = Mathf.Max(0.5f, minDistance);
        src.maxDistance = Mathf.Max(2f, maxDistance);
        src.Play();

        Destroy(tempObj, clip.length / Mathf.Max(0.1f, src.pitch) + 0.1f);
    }
}
