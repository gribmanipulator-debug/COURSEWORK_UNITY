//чіпляється на Managers
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Єдине місце, яке блокує керування гравцем (рух, камера, взаємодія, перенесення предметів)
/// </summary>
public class PlayerControlLock : MonoBehaviour
{
    public static PlayerControlLock Instance { get; private set; }

    [Header("Що блокується")]
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private PlayerLook playerLook;
    [SerializeField] private PlayerInteractor playerInteractor;
    [SerializeField] private CarrySystem carrySystem;

    [Tooltip("Додаткові компоненти, які теж вимикаються на час блокування: CameraMovementEffects, CameraStepSmoother")]
    [SerializeField] private Behaviour[] extraBehaviours;

    // власник блокування -> чи потрібен йому вільний курсор.
    // Власники (стілець, монітори) живуть у Hub, тому не зникають під час гри
    private readonly Dictionary<Object, bool> locks = new();

    public bool IsLocked => locks.Count > 0;

    private void Awake()
    {
        Instance = this;

        // Якщо поле не заповнене в Inspector - пробуємо знайти самі
        if (playerMovement == null) playerMovement = FindFirstObjectByType<PlayerMovement>();
        if (playerLook == null) playerLook = FindFirstObjectByType<PlayerLook>();
        if (playerInteractor == null) playerInteractor = FindFirstObjectByType<PlayerInteractor>();
        if (carrySystem == null) carrySystem = FindFirstObjectByType<CarrySystem>();
    }

    public void Lock(Object owner, bool freeCursor)
    {
        locks[owner] = freeCursor; // повторний виклик того ж власника просто міняє режим курсора
        Apply();
    }

    public void Unlock(Object owner)
    {
        if (locks.Remove(owner)) Apply();
    }

    private void Apply()
    {
        bool controlsEnabled = locks.Count == 0;

        if (playerMovement != null) playerMovement.enabled = controlsEnabled;
        if (playerLook != null) playerLook.enabled = controlsEnabled;
        if (playerInteractor != null) playerInteractor.enabled = controlsEnabled;
        if (carrySystem != null) carrySystem.enabled = controlsEnabled;

        foreach (Behaviour b in extraBehaviours)
        {
            if (b != null) b.enabled = controlsEnabled;
        }

        bool freeCursor = false;
        foreach (bool wantsFree in locks.Values) freeCursor |= wantsFree;

        Cursor.lockState = freeCursor ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = freeCursor;
    }
}