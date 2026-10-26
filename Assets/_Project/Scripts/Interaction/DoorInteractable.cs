using UnityEngine;

public class DoorInteractable : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [SerializeField] private Door door;
    [SerializeField] private ItemOutline frameOutline;

    private void Awake()
    {
        if (door == null)
            door = GetComponentInParent<Door>();

        if (door == null && transform.parent != null)
            door = transform.parent.GetComponentInChildren<Door>();
    }

    private void Start()
    {
        if (door == null)
            door = GetComponentInParent<Door>();

        if (door == null && transform.parent != null)
            door = transform.parent.GetComponentInChildren<Door>();

        if (door == null)
        {
            Debug.LogError(
                $"DoorInteractable на '{name}' не може знайти компонент Door ні на собі, ні вище в ієрархії.", this);
            return;
        }

        SetupFrameOutline();
    }

    public void Initialize(Door targetDoor, ItemOutline outline)
    {
        door = targetDoor;
        frameOutline = outline;
    }

    public ItemOutline GetOutline()
    {
        if (frameOutline == null)
            SetupFrameOutline();
        return frameOutline;
    }

    private void SetupFrameOutline()
    {
        if (frameOutline != null) return;

        // Шукаємо кореневий об'єкт дверей (Door або його батька)
        Transform doorRoot = null;
        if (door != null && door.transform.parent != null)
            doorRoot = door.transform.parent;
        else if (transform.parent != null)
            doorRoot = transform.parent;
        else
            doorRoot = transform;

        Transform pivotTransform = door != null ? door.transform : transform;

        // Шукаємо меш рамки: перший Renderer під doorRoot, який НЕ є нащадком DoorPivot (рухомого полотна)
        Renderer[] renderers = doorRoot.GetComponentsInChildren<Renderer>(true);
        Renderer frameRenderer = null;

        foreach (var r in renderers)
        {
            if (r == null) continue;
            // Рамка - це рендерер, який НЕ є всередині рухомої стулки (DoorPivot)
            if (!r.transform.IsChildOf(pivotTransform))
            {
                frameRenderer = r;
                break;
            }
        }

        // Якщо окремої рамки немає, беремо перший рендерер взагалі
        if (frameRenderer == null && renderers.Length > 0)
        {
            frameRenderer = renderers[0];
        }

        if (frameRenderer != null && frameRenderer.gameObject != gameObject)
        {
            frameOutline = frameRenderer.GetComponent<ItemOutline>();
            if (frameOutline == null)
            {
                frameOutline = frameRenderer.gameObject.AddComponent<ItemOutline>();
            }

            // Додаємо коллайдер на рамку, якщо немає, щоб наведення на рамку теж підсвічувало її і дозволяло взаємодію
            if (frameRenderer.GetComponent<Collider>() == null)
            {
                MeshCollider mc = frameRenderer.gameObject.AddComponent<MeshCollider>();
                mc.convex = false;
                frameRenderer.gameObject.layer = 7; // Interactable
            }

            DoorInteractable frameInt = frameRenderer.GetComponent<DoorInteractable>();
            if (frameInt == null)
            {
                frameInt = frameRenderer.gameObject.AddComponent<DoorInteractable>();
            }
            frameInt.Initialize(door, frameOutline);
        }
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (door == null) return;
        door.Toggle();
    }

    public CursorIconType GetCursorIconType()
    {
        if (door == null) return CursorIconType.Default;
        return door.IsLocked ? CursorIconType.LockedDoor : CursorIconType.Door;
    }

    public string GetInteractionPrompt()
    {
        if (door == null) return "[E] ВЗАЄМОДІЯ";
        if (door.IsLocked) return "[ЗАБЛОКОВАНО]";
        return door.IsOpen ? "[E] ЗАЧИНИТИ" : "[E] ВІДЧИНИТИ";
    }
}