using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerControlLock : MonoBehaviour
{
    public static PlayerControlLock Instance { get; private set; }

    [Header("Що вимикати під час взаємодії")]
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private PlayerLook playerLook;
    [SerializeField] private PlayerInteractor playerInteractor;
    [SerializeField] private CarrySystem carrySystem;
    [SerializeField] private CameraMovementEffects cameraEffects;

    [Header("Камера")]
    [SerializeField] private Transform cameraHolder;

    // власник -> чи потрібен йому курсор
    private readonly Dictionary<object, bool> owners = new();
    private readonly List<object> deadBuffer = new();

    private Vector3 savedLocalPos;
    private Quaternion savedLocalRot;
    private bool hasSavedPose;

    public bool IsLocked => owners.Count > 0;

    private void Awake() => Instance = this;

    // Повторний Lock від того самого власника лише оновлює, чи потрібен курсор
    public void Lock(object owner, bool showCursor = false)
    {
        if (owner == null) return;
        owners[owner] = showCursor;
        Apply();
    }

    public void Unlock(object owner)
    {
        if (owner != null && owners.Remove(owner)) Apply();
    }

    // Псевдоніми (використовують двері з минулих повідомлень)
    public void Acquire(object owner, bool showCursor = false) => Lock(owner, showCursor);
    public void Release(object owner) => Unlock(owner);

    private void Update()
    {
        // Власник знищений без Unlock (наприклад, вивантажилась сцена): не залишаємо гравця заблокованим
        if (owners.Count > 0 && PruneDeadOwners()) Apply();
    }

    private bool PruneDeadOwners()
    {
        deadBuffer.Clear();
        foreach (object o in owners.Keys)
        {
            if (o is UnityEngine.Object u && u == null) deadBuffer.Add(o);
        }
        foreach (object d in deadBuffer) owners.Remove(d);
        return deadBuffer.Count > 0;
    }

    private void Apply()
    {
        bool free = owners.Count == 0;
        bool showCursor = false;
        foreach (bool v in owners.Values) showCursor |= v;

        SetEnabled(playerMovement, free);
        SetEnabled(playerLook, free);
        SetEnabled(playerInteractor, free);
        SetEnabled(carrySystem, free);
        SetEnabled(cameraEffects, free);

        // Після SetEnabled: PlayerLook.OnEnable сам блокує курсор
        Cursor.lockState = showCursor ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = showCursor;
    }

    private static void SetEnabled(Behaviour b, bool value)
    {
        if (b != null) b.enabled = value;
    }

    // ---- Рух камери до точки й назад (використовують двері й папірець) ----

    public IEnumerator FocusRoutine(object owner, Transform viewPoint, float duration, bool showCursorAfter)
    {
        if (!hasSavedPose)
        {
            savedLocalPos = cameraHolder.localPosition;
            savedLocalRot = cameraHolder.localRotation;
            hasSavedPose = true;
        }

        Lock(owner, false);

        Vector3 p0 = cameraHolder.position;
        Quaternion r0 = cameraHolder.rotation;

        for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            cameraHolder.SetPositionAndRotation(
                Vector3.Lerp(p0, viewPoint.position, k),
                Quaternion.Slerp(r0, viewPoint.rotation, k));
            yield return null;
        }

        cameraHolder.SetPositionAndRotation(viewPoint.position, viewPoint.rotation);

        if (showCursorAfter) Lock(owner, true);
    }

    public IEnumerator ReleaseRoutine(object owner, float duration)
    {
        if (!hasSavedPose)
        {
            Unlock(owner);
            yield break;
        }

        Lock(owner, false);

        Transform parent = cameraHolder.parent;
        Vector3 p0 = cameraHolder.position;
        Quaternion r0 = cameraHolder.rotation;

        for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            cameraHolder.SetPositionAndRotation(
                Vector3.Lerp(p0, parent.TransformPoint(savedLocalPos), k),
                Quaternion.Slerp(r0, parent.rotation * savedLocalRot, k));
            yield return null;
        }

        cameraHolder.localPosition = savedLocalPos;
        cameraHolder.localRotation = savedLocalRot;
        hasSavedPose = false;

        Unlock(owner);
    }
}