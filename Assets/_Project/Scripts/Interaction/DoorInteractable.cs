using UnityEngine;

public class DoorInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private Door door;
    [SerializeField] private ItemOutline frameOutline;

    private void Awake()
    {
        if (door == null)
            door = GetComponentInParent<Door>();

        if (door == null)
        {
            Debug.LogError(
                $"DoorInteractable на '{name}' не знайшов компонент Door у себе чи в батьках.", this);
        }

        SetupFrameOutline();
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

        // Шукаємо спільний корінь дверей (Door або його батько)
        Transform doorRoot = null;
        if (door != null && door.transform.parent != null)
            doorRoot = door.transform.parent;
        else if (transform.parent != null)
            doorRoot = transform.parent;
        else
            doorRoot = transform;

        Transform pivotTransform = door != null ? door.transform : transform;

        // Шукаємо рендерер рамки: це рендерер під doorRoot, який НЕ є дитиною DoorPivot (рухомої частини)
        Renderer[] renderers = doorRoot.GetComponentsInChildren<Renderer>(true);
        Renderer frameRenderer = null;

        foreach (var r in renderers)
        {
            if (r == null) continue;
            // Рамка не повинна належати обертовій частині (DoorPivot)
            if (!r.transform.IsChildOf(pivotTransform))
            {
                frameRenderer = r;
                break;
            }
        }

        // Якщо окрему рамку не знайшли, беремо рендерер самого кореня чи перший доступний
        if (frameRenderer == null && renderers.Length > 0)
        {
            frameRenderer = renderers[0];
        }

        if (frameRenderer != null)
        {
            frameOutline = frameRenderer.GetComponent<ItemOutline>();
            if (frameOutline == null)
            {
                frameOutline = frameRenderer.gameObject.AddComponent<ItemOutline>();
            }

            // Додаємо колайдер на рамку, якщо немає, щоб наведення на саму рамку теж відкривало двері і підсвічувало її
            if (frameRenderer.GetComponent<Collider>() == null)
            {
                MeshCollider mc = frameRenderer.gameObject.AddComponent<MeshCollider>();
                mc.convex = false;
                frameRenderer.gameObject.layer = 7; // Interactable

                DoorInteractable frameInt = frameRenderer.GetComponent<DoorInteractable>();
                if (frameInt == null)
                {
                    frameInt = frameRenderer.gameObject.AddComponent<DoorInteractable>();
                    frameInt.door = door;
                    frameInt.frameOutline = frameOutline;
                }
            }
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
}