using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class HeldItemController : MonoBehaviour
{
    [SerializeField] private InventorySystem inventory;
    [SerializeField] private CarrySystem carrySystem;

    [Tooltip("Порожній об'єкт, дитина Main Camera. У ньому з'являється предмет")]
    [SerializeField] private Transform handAnchor;
    [SerializeField] private Transform cameraTransform;

    [Header("Поява предмета")]
    [SerializeField] private float raiseSpeed = 12f;
    [SerializeField] private float raiseOffset = 0.3f;

    [Header("Викидання")]
    [SerializeField] private float dropForwardDistance = 0.8f;
    [SerializeField] private float dropSpeed = 2f;
    [SerializeField] private string hubSceneName = "Hub";

    public ItemData HeldItem { get; private set; }
    public event Action<ItemData> HeldChanged;

    private PlayerControls controls;
    private InputAction[] slotActions;
    private Action<InputAction.CallbackContext>[] slotHandlers;

    private GameObject heldInstance;
    private Vector3 heldTargetPos;

    // Руки зайняті великим предметом, або гравець за монітором чи столом
    private bool Blocked =>
        (carrySystem != null && carrySystem.IsHolding) ||
        (PlayerControlLock.Instance != null && PlayerControlLock.Instance.IsLocked);

    private void Awake()
    {
        if (inventory == null) inventory = GetComponent<InventorySystem>();
        if (carrySystem == null) carrySystem = GetComponent<CarrySystem>();
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;

        controls = new PlayerControls();

        slotActions = new[]
        {
            controls.Player.Slot1, controls.Player.Slot2, controls.Player.Slot3,
            controls.Player.Slot4
        };

        slotHandlers = new Action<InputAction.CallbackContext>[slotActions.Length];
        for (int i = 0; i < slotActions.Length; i++)
        {
            int index = i;
            slotHandlers[i] = ctx => OnSlotPressed(index);
        }
    }

    private void OnEnable()
    {
        controls.Player.Enable();

        for (int i = 0; i < slotActions.Length; i++) slotActions[i].performed += slotHandlers[i];
        controls.Player.Scroll.performed += OnScroll;
        controls.Player.Drop.performed += OnDrop;
    }

    private void OnDisable()
    {
        for (int i = 0; i < slotActions.Length; i++) slotActions[i].performed -= slotHandlers[i];
        controls.Player.Scroll.performed -= OnScroll;
        controls.Player.Drop.performed -= OnDrop;

        controls.Player.Disable();
        SetHeld(null);
    }

    private void Update()
    {
        ItemData wanted = Blocked ? null : inventory.SelectedItem;
        if (wanted != HeldItem) SetHeld(wanted);

        if (heldInstance != null)
        {
            Transform t = heldInstance.transform;
            t.localPosition = Vector3.Lerp(t.localPosition, heldTargetPos, Time.deltaTime * raiseSpeed);
        }
    }

    // ---------- Введення ----------

    private void OnSlotPressed(int index)
    {
        if (Blocked) return;
        inventory.SelectSlot(index);
    }

    private void OnScroll(InputAction.CallbackContext ctx)
    {
        if (Blocked) return;

        float y = ctx.ReadValue<Vector2>().y;
        if (Mathf.Abs(y) < 0.01f) return;

        inventory.Cycle(y > 0f ? -1 : 1);
    }

    private void OnDrop(InputAction.CallbackContext ctx)
    {
        if (Blocked || HeldItem == null || cameraTransform == null) return;

        Vector3 origin = cameraTransform.position;
        Vector3 forward = cameraTransform.forward;
        Vector3 pos = origin + forward * dropForwardDistance;

        // Стіна перед обличчям: кладемо предмет перед нею
        if (Physics.Raycast(origin, forward, out RaycastHit wall, dropForwardDistance, ~0, QueryTriggerInteraction.Ignore))
            pos = wall.point - forward * 0.25f;

        // Лише на підлогу Hub: сцени вимірів вивантажуються разом з усім, що в них лежить
        bool onHubFloor =
            Physics.Raycast(pos + Vector3.up * 0.2f, Vector3.down, out RaycastHit ground, 4f, ~0, QueryTriggerInteraction.Ignore) &&
            ground.collider.gameObject.scene.name == hubSceneName;

        if (!onHubFloor)
        {
            Debug.Log("[Held] Тут не можна викинути предмет.");
            return;
        }

        inventory.DropItem(HeldItem, pos, forward * dropSpeed);
    }

    // ---------- Модель у руці ----------

    private void SetHeld(ItemData item)
    {
        if (heldInstance != null)
        {
            Destroy(heldInstance);
            heldInstance = null;
        }

        HeldItem = item;

        if (item != null)
        {
            if (item.heldPrefab == null || handAnchor == null)
            {
                Debug.LogWarning($"[Held] '{item.name}': заповни Held Prefab в ItemData і Hand Anchor тут.", this);
            }
            else
            {
                heldInstance = Instantiate(item.heldPrefab, handAnchor);

                Transform t = heldInstance.transform;
                t.localRotation = Quaternion.identity;
                t.localScale = Vector3.one;

                heldTargetPos = Vector3.zero;                              // поза береться з дочірнього Pose
                t.localPosition = Vector3.down * raiseOffset;              // анімація появи

                PrepareVisual(heldInstance);
            }
        }

        HeldChanged?.Invoke(item);
    }

    private static void PrepareVisual(GameObject go)
    {
        foreach (PickupInteractable p in go.GetComponentsInChildren<PickupInteractable>(true)) Destroy(p);
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) { c.enabled = false; Destroy(c); }
        foreach (Rigidbody rb in go.GetComponentsInChildren<Rigidbody>(true)) { rb.isKinematic = true; Destroy(rb); }

        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}