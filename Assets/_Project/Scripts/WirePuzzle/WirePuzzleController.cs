// Завершення або повторна спроба.

using UnityEngine;
using UnityEngine.Events;

public class WirePuzzleController : MonoBehaviour
{
    [Header("Wires")]
    [SerializeField]
    private WirePlugDrag[] plugs =
        new WirePlugDrag[6];
    [Header("Sockets")]
    [SerializeField]
    private WireSocket[] sockets =
        new WireSocket[6];

    [Header("Events")]
    [SerializeField] private UnityEvent onSolved = new UnityEvent();

    [Header("Sounds")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip connectionSound;
    [SerializeField] private AudioClip wrongConnectionSound;
    [SerializeField] private AudioClip solvedSound;

    [Header("Sound Volumes")]
    [SerializeField, Range(0f, 1f)] private float connectionVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float wrongConnectionVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float solvedVolume = 1f;

    [Header("Retraction Audio")]
    [SerializeField] private AudioSource retractAudioSource;
    [SerializeField] private AudioClip retractSound;
    private bool retractLoopPlaying;

    [Header("Testing")]
    [SerializeField] private bool interactionEnabledForTesting = true;
    private bool interactionEnabled;

    public bool IsInteractionEnabled => interactionEnabled;

    // Дозволяємо або блокуємо взаємодію з усіма штекерами цієї панелі.
    public void SetInteractionEnabled(bool enabled)
    {
        interactionEnabled = enabled;
    }

    private bool isSolved = false;
    private int lastConnectedCount = -1;

    public bool IsSolved => isSolved;

    private void Awake()
    {
        interactionEnabled = interactionEnabledForTesting;
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
    }

    private void PlaySound(AudioClip clip, float volume)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip, volume);
    }

    public void PlayConnectionSound()
    {
        PlaySound(connectionSound, connectionVolume);
    }

    // Після помилки звільняємо штекери та роз’єми, залишаючи поточну схему.
    public void HandleWrongConnection()
    {
        CancelInvoke(nameof(PlaySolvedSound));
        PlaySound(wrongConnectionSound, wrongConnectionVolume);

        foreach (WirePlugDrag plug in plugs)
        {
            if (plug != null) plug.ReleaseAfterWrongConnection();
        }
        foreach (WireSocket socket in sockets)
        {
            if (socket != null && socket.IsOccupied) socket.ResetSocket();
        }
        isSolved = false;
        lastConnectedCount = -1;
    }

    // Один спільний звук втягування працює, поки втягується хоча б один дріт.
    private void UpdateRetractionSound()
    {
        if (retractAudioSource == null || retractAudioSource == audioSource || retractSound == null)
        {
            StopRetractionSound();
            return;
        }

        bool anyRetracting = false;
        if (plugs != null)
        {
            foreach (WirePlugDrag plug in plugs)
            {
                if (plug != null && plug.isActiveAndEnabled && plug.IsRetracting)
                {
                    anyRetracting = true;
                    break;
                }
            }
        }
        if (!anyRetracting)
        {
            StopRetractionSound();
            return;
        }
        if (!retractLoopPlaying)
        {
            retractAudioSource.clip = retractSound;
            retractAudioSource.loop = true;
            retractAudioSource.Play();
            retractLoopPlaying = true;
        }
    }

    private void StopRetractionSound()
    {
        if (retractLoopPlaying && retractAudioSource != null)
            retractAudioSource.Stop();
        retractLoopPlaying = false;
    }

    private void OnDisable()
    {
        CancelInvoke(nameof(PlaySolvedSound));
        StopRetractionSound();
    }

    // Перевіряємо, скільки з шести штекерів уже підключено.
    private void Update()
    {
        UpdateRetractionSound();
        if (isSolved || plugs == null || plugs.Length != 6)
            return;

        int connectedCount = 0;

        foreach (WirePlugDrag plug in plugs)
        {
            if (plug == null)
                return;

            if (plug.IsConnected)
                connectedCount++;
        }

        // Виводимо прогрес лише при зміні кількості підключень.
        if (connectedCount != lastConnectedCount)
        {
            lastConnectedCount = connectedCount;

            Debug.Log(
                $"[WirePuzzle] Connected: {connectedCount}/6"
            );
        }

        // Усі шість успішно зафіксовано. Можна завершити головоломку.
        if (connectedCount == plugs.Length)
        {
            CompletePuzzle();
        }
    }

    // Захищаємо подію перемоги від повторного виклику.
    private void CompletePuzzle()
    {
        if (isSolved)
            return;

        isSolved = true;

        Debug.Log("[WirePuzzle] PUZZLE SOLVED!");

        Invoke(nameof(PlaySolvedSound), 0.5f);
        onSolved.Invoke();
    }


    private void PlaySolvedSound()
    {
        if (isSolved) PlaySound(solvedSound, solvedVolume);
    }

    // Очищаємо зайнятість роз’ємів, стан штекерів і ознаку перемоги.
    [ContextMenu("DEBUG / Reset Wire Puzzle")]
    public void ResetPuzzle()
    {
        CancelInvoke(nameof(PlaySolvedSound));
        StopRetractionSound();
        foreach (WireSocket socket in sockets)
        {
            if (socket != null)
                socket.ResetSocket();
        }

        foreach (WirePlugDrag plug in plugs)
        {
            if (plug != null)
                plug.ResetPlug();
        }

        isSolved = false;
        lastConnectedCount = -1;

        Debug.Log("[WirePuzzle] Puzzle fully reset!");
    }
}
