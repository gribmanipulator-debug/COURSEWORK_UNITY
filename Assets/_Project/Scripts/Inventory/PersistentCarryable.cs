using System.Collections.Generic;
using UnityEngine;

// Ставиться на переносні предмети виміру (кубики, м'яч) разом із CarryableItem.
// Якщо предмет посунули, після вивантаження й повторного завантаження виміру він лежить там, де його лишили.
// Якщо його забрали в Hub (Persist Across Scenes), нова копія у виміру не з'являється.
[RequireComponent(typeof(CarryableItem), typeof(Rigidbody))]
public class PersistentCarryable : MonoBehaviour
{
    [Tooltip("Необов'язково: власний унікальний ключ. Порожньо = ключ береться зі шляху в ієрархії")]
    [SerializeField] private string customKey;
    [SerializeField] private float saveInterval = 0.25f;
    [Tooltip("Яке зміщення (м) вважається рухом, який варто зберегти")]
    [SerializeField] private float minMove = 0.02f;

    private CarryableItem item;
    private Rigidbody rb;
    private Transform frame; // корінь сцени виміру: відносно нього зберігається поза
    private string key;
    private Vector3 lastLocalPos;
    private Quaternion lastLocalRot;
    private float nextSave;
    private bool ready;

    private void Awake()
    {
        item = GetComponent<CarryableItem>();
        rb = GetComponent<Rigidbody>();

        frame = transform.root;
        if (frame == transform)
        {
            Debug.LogWarning($"[PersistentCarryable] '{name}' лежить у корені сцени. Зроби його дитиною кореня сцени виміру, інакше позиція не збережеться.", this);
            frame = null;
        }

        key = BuildKey();
    }

    private void OnEnable()
    {
        item.Grabbed += HandleGrabbed;
        item.Released += HandleReleased;
    }

    private void OnDisable()
    {
        item.Grabbed -= HandleGrabbed;
        item.Released -= HandleReleased;
    }

    private void Start()
    {
        if (frame == null) return;

        if (DimensionObjectState.TryGet(key, out DimensionObjectState.Entry entry))
        {
            if (entry.takenToHub)
            {
                Destroy(gameObject);
                return;
            }

            transform.SetPositionAndRotation(
                frame.TransformPoint(entry.localPosition),
                frame.rotation * entry.localRotation);

            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        lastLocalPos = frame.InverseTransformPoint(transform.position);
        lastLocalRot = Quaternion.Inverse(frame.rotation) * transform.rotation;
        ready = true;
    }

    private void Update()
    {
        if (!ready || item.IsBeingHeld || item.PersistAcrossScenes || Time.time < nextSave) return;

        nextSave = Time.time + saveInterval;
        SaveIfMoved();
    }

    private void HandleGrabbed(CarryableItem _)
    {
        // Предмет, який переходить у Hub, у виміру вдруге створюватись не повинен
        if (item.PersistAcrossScenes && frame != null)
            DimensionObjectState.Set(key, new DimensionObjectState.Entry { takenToHub = true });
    }

    private void HandleReleased(CarryableItem _)
    {
        if (ready && !item.PersistAcrossScenes) SaveIfMoved();
    }

    private void SaveIfMoved()
    {
        Vector3 localPos = frame.InverseTransformPoint(transform.position);
        Quaternion localRot = Quaternion.Inverse(frame.rotation) * transform.rotation;

        bool moved = (localPos - lastLocalPos).sqrMagnitude > minMove * minMove
                  || Quaternion.Angle(localRot, lastLocalRot) > 2f;
        if (!moved) return;

        lastLocalPos = localPos;
        lastLocalRot = localRot;

        DimensionObjectState.Set(key, new DimensionObjectState.Entry
        {
            localPosition = localPos,
            localRotation = localRot,
            takenToHub = false
        });
    }

    // Ключ: назва сцени + шлях з іменами й порядковими номерами. Корінь без номера, бо кількість коренів сцени може змінюватись
    private string BuildKey()
    {
        if (!string.IsNullOrWhiteSpace(customKey)) return customKey.Trim();

        var parts = new List<string>();
        for (Transform t = transform; t != null; t = t.parent)
            parts.Add(t.parent == null ? t.name : $"{t.name}[{t.GetSiblingIndex()}]");
        parts.Reverse();

        return gameObject.scene.name + "/" + string.Join("/", parts);
    }
}