// Вибір і перетягування штекера.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-50)]
public class WirePlugDrag : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform startAnchor;
    [SerializeField] private Transform dragPlaneTransform;
    [SerializeField] private Camera puzzleCamera;
    [SerializeField] private Collider plugCollider;
    [SerializeField] private WirePuzzleController puzzleController;

    [Header("Dragging")]
    [SerializeField] private float maxReach = 1.5f;
    [SerializeField] private float dragSpeed = 3f;
    [SerializeField] private float resistance = 0.5f;
    [SerializeField] private float pickupPixels = 14f;

    [Header("Testing")]
    [SerializeField] private bool unlockCursorForTesting = true;

    [Header("Connection")]
    [SerializeField] private int wireId;
    [SerializeField] private WireSocket[] availableSockets = new WireSocket[6];
    [SerializeField] private float snapDistance = 0.03f;

    [Header("Ground And Retraction")]
    [SerializeField] private float groundPause = 0.2f;
    [SerializeField] private float maxFallTime = 1.5f;
    [SerializeField] private float retractSpeed = 0.25f;

    [Header("Plug Collisions")]
    [SerializeField] private LayerMask obstacleMask;
    [SerializeField] private float plugRadius = 0.0125f;
    [SerializeField] private float collisionSkin = 0.001f;

    private static readonly List<WirePlugDrag> activePlugs = new List<WirePlugDrag>();
    private static WirePlugDrag dragOwner;
    private VerletWire wire;
    private RepairPanelInput panelInput;
    public static bool HasActiveDrag => dragOwner != null;
    private bool isConnected;
    private WireSocket connectedSocket;
    private bool isDragging;
    private Vector3 grabOffset;
    public bool IsConnected => isConnected;
    public bool IsRetracting => wire != null && wire.IsRetracting;

    [Header("Diagnostics")]
    [SerializeField] private bool logSnapDiagnostics = true;
    [SerializeField] private bool logPickupDiagnostics = false;
    private bool loggedBlockedMovement;

    private void Awake()
    {
        if (puzzleCamera == null) puzzleCamera = Camera.main;
        if (plugCollider == null) plugCollider = GetComponent<Collider>();
        wire = GetComponentInParent<VerletWire>();
        panelInput = GetComponentInParent<RepairPanelInput>();
        if (puzzleController == null)
            puzzleController = GetComponentInParent<WirePuzzleController>();
    }

    // Реєструємо активний штекер у спільному списку для вибору мишею.
    private void OnEnable()
    {
        if (!activePlugs.Contains(this)) activePlugs.Add(this);
    }

    private void Start()
    {
        if (wire != null) wire.ConfigurePlugCollisions(obstacleMask, plugRadius, collisionSkin);
#if UNITY_EDITOR
        if (unlockCursorForTesting)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
#endif
    }

    private void OnDisable()
    {
        activePlugs.Remove(this);
        if (dragOwner == this) dragOwner = null;
        if (isDragging && wire != null && !isConnected)
            wire.BeginReturn(groundPause, retractSpeed, maxFallTime);
        isDragging = false;
    }

    // За заблокованого доступу припиняємо поточне перетягування.
    private void Update()
    {
        if (isConnected || wire == null || !wire.isActiveAndEnabled) return;
        if ((puzzleController != null && !puzzleController.IsInteractionEnabled) ||
            (panelInput != null && !panelInput.InteractionEnabled))
        {
            CancelActiveDrag();
            return;
        }
        Mouse mouse = Mouse.current;
        if (mouse == null || puzzleCamera == null || startAnchor == null ||
            plugCollider == null || dragPlaneTransform == null) return;
        Vector2 mousePosition = mouse.position.ReadValue();
        Ray ray = puzzleCamera.ScreenPointToRay(mousePosition);

        // Спільний dragOwner дозволяє миші тягнути лише один штекер за раз.
        if (mouse.leftButton.wasPressedThisFrame && dragOwner == null)
        {
            Physics.SyncTransforms();
            if (FindPlug(ray, mousePosition) == this && TryGetMousePoint(ray, out Vector3 point))
            {
                dragOwner = this;
                isDragging = true;
                loggedBlockedMovement = false;
                if (logPickupDiagnostics) Debug.Log("[WirePickup] Picked up " + name, this);
                // Зберігаємо зміщення від місця захоплення, щоб штекер не стрибнув до курсора.
                grabOffset = transform.position - point;
                wire.SetDragging(true); // Зупиняємо падіння чи втягування.
            }
        }

        if (!isDragging || dragOwner != this) return;
        if (mouse.leftButton.isPressed) DragPlug(ray);
        else
        {
            isDragging = false;
            dragOwner = null;
            // Після відпускання пробуємо під’єднати штекер, інакше починаємо повернення.
            TryConnectSocket();
            if (!isConnected && !wire.IsReturning)
                wire.BeginReturn(groundPause, retractSpeed, maxFallTime);
        }
    }

    // Спочатку беремо найближчий доступний колайдер під променем.
    private WirePlugDrag FindPlug(Ray ray, Vector2 mousePosition)
    {
        WirePlugDrag best = null;
        float bestDepth = float.PositiveInfinity;
        foreach (WirePlugDrag candidate in activePlugs)
        {
            if (candidate == null || candidate.isConnected || candidate.wire == null ||
                (candidate.puzzleController != null && !candidate.puzzleController.IsInteractionEnabled) ||
                !candidate.wire.isActiveAndEnabled || candidate.puzzleCamera != puzzleCamera ||
                candidate.plugCollider == null || !candidate.plugCollider.enabled) continue;
            if (candidate.plugCollider.Raycast(ray, out RaycastHit hit, 100f) && hit.distance < bestDepth &&
                !candidate.IsPickupBlocked(ray, hit.distance))
            {
                best = candidate;
                bestDepth = hit.distance;
            }
        }
        if (best != null) return best;
        // Якщо прямого влучання немає, шукаємо близький до курсора штекер у пікселях.
        float bestPixels = float.PositiveInfinity;
        foreach (WirePlugDrag candidate in activePlugs)
        {
            if (candidate == null || candidate.isConnected || candidate.wire == null ||
                (candidate.puzzleController != null && !candidate.puzzleController.IsInteractionEnabled) ||
                !candidate.wire.isActiveAndEnabled || !candidate.wire.IsReturning ||
                candidate.puzzleCamera != puzzleCamera || candidate.plugCollider == null ||
                !candidate.plugCollider.enabled) continue;
            Vector3 screen = puzzleCamera.WorldToScreenPoint(candidate.transform.position);
            if (screen.z <= 0f) continue;
            float pixels = Vector2.Distance(mousePosition, new Vector2(screen.x, screen.y));
            Vector3 toPlug = candidate.transform.position - ray.origin;
            if (pixels <= candidate.pickupPixels && pixels < bestPixels &&
                !candidate.IsPickupBlocked(new Ray(ray.origin, toPlug.normalized), toPlug.magnitude))
            {
                best = candidate;
                bestPixels = pixels;
            }
        }
        return best;
    }

    private bool IsPickupBlocked(Ray ray, float distance)
    {
        return panelInput != null && panelInput.BlocksWirePickup(ray, distance);
    }

    [ContextMenu("DEBUG / Pickup status")]
    private void LogPickupStatus()
    {
        Debug.Log($"[WirePickup] {name}: controllerEnabled={(puzzleController == null || puzzleController.IsInteractionEnabled)}, " +
            $"cursor={Cursor.lockState}, camera={puzzleCamera != null}, anchor={startAnchor != null}, " +
            $"plane={dragPlaneTransform != null}, collider={(plugCollider != null && plugCollider.enabled)}, " +
            $"wire={(wire != null && wire.isActiveAndEnabled)}, connected={isConnected}, maxReach={maxReach:F3}", this);
    }

    // Перетин променя з площиною переводить позицію курсора в координати сцени.
    private bool TryGetMousePoint(Ray ray, out Vector3 point)
    {
        Plane plane = new Plane(dragPlaneTransform.forward, startAnchor.position);
        if (plane.Raycast(ray, out float distance))
        {
            point = ray.GetPoint(distance);
            return true;
        }
        point = Vector3.zero;
        return false;
    }

    private void DragPlug(Ray ray)
    {
        if (!TryGetMousePoint(ray, out Vector3 mousePoint)) return;
        Plane plane = new Plane(dragPlaneTransform.forward, startAnchor.position);
        // Тримаємо ціль у площині щитка та обмежуємо рух довжиною дроту.
        Vector3 target = plane.ClosestPointOnPlane(mousePoint + grabOffset);
        Vector3 direction = target - startAnchor.position;
        if (direction.magnitude > maxReach)
            target = startAnchor.position + direction.normalized * maxReach;
        // Що сильніше витягнуто дріт, то більшим може бути опір.
        float ratio = Mathf.Clamp01(Vector3.Distance(transform.position, startAnchor.position) /
            Mathf.Max(maxReach, 0.001f));
        float speed = dragSpeed * Mathf.Lerp(1f, Mathf.Max(0.05f, 1f - resistance), ratio);
        Vector3 next = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
        Vector3 before = transform.position;
        wire.MoveDraggedPlug(next);
        if (logPickupDiagnostics && !loggedBlockedMovement &&
            Vector3.Distance(before, next) > 0.002f &&
            Vector3.Distance(before, transform.position) < 0.0001f)
        {
            loggedBlockedMovement = true;
            Debug.Log("[WirePickup] Picked up, but physical movement blocked: check anchor and obstacle colliders.", this);
        }
    }

    public void CancelActiveDrag()
    {
        if (!isDragging && dragOwner != this) return;
        if (dragOwner == this) dragOwner = null;
        isDragging = false;
        grabOffset = Vector3.zero;
        if (wire != null && !isConnected)
            wire.BeginReturn(groundPause, retractSpeed, maxFallTime);
    }

    public void SetPuzzleCamera(Camera cameraToUse)
    {
        CancelActiveDrag();
        puzzleCamera = cameraToUse != null ? cameraToUse : Camera.main;
    }

    public void SetMaxReach(float length) => maxReach = Mathf.Max(0.001f, length);

    // Вибираємо найближчий роз’єм, потім перевіряємо відстань, зайнятість і шлях.
    private void TryConnectSocket()
    {
        if (isConnected || availableSockets == null) return;
        WireSocket nearestSocket = null;
        float nearestDistance = float.PositiveInfinity;
        foreach (WireSocket socket in availableSockets)
        {
            if (socket == null) continue;
            float distance = Vector3.Distance(transform.position, socket.ConnectionPosition);
            if (distance <= nearestDistance)
            {
                nearestDistance = distance;
                nearestSocket = socket;
            }
        }
        if (nearestSocket == null) return;
        if (nearestDistance > snapDistance)
        {
            LogSnapRejection(nearestSocket, $"outside snap range: gap={nearestDistance:F4}, snapDistance={snapDistance:F4}");
            return;
        }
        if (nearestSocket.IsOccupied)
        {
            LogSnapRejection(nearestSocket, "socket occupied");
            return;
        }

        Vector3 target = nearestSocket.ConnectionPosition;
        float requiredLength = Vector3.Distance(startAnchor.position, target);
        if (requiredLength > maxReach + 0.0001f)
        {
            LogSnapRejection(nearestSocket, $"out of reach: required={requiredLength:F4}, maxReach={maxReach:F4}");
            return;
        }
        // CanSnap перевіряє, чи фізично можливий останній рух штекера.
        if (!wire.CanSnap(target))
        {
            LogSnapRejection(nearestSocket, $"CanSnap blocked (collision or wire length): gap={nearestDistance:F4}, required={requiredLength:F4}, maxReach={maxReach:F4}. Check TargetAnchor and obstacle colliders.");
            return;
        }
        // Лише тепер звіряємо номер дроту. Правильний штекер фіксуємо в роз’ємі.
        if (nearestSocket.TryConnect(wireId))
        {
            isConnected = true;
            connectedSocket = nearestSocket;
            wire.PinConnected(target);
            if (puzzleController != null) puzzleController.PlayConnectionSound();
            Debug.Log($"[WirePuzzle] {name} connected to {nearestSocket.name}");
        }
        else
        {
            Debug.LogWarning($"BOOM! Wire {wireId + 1:00} - WRONG CONNECTION!");
            if (puzzleController != null)
                // Помилка номера запускає від’єднання всіх дротів.
                puzzleController.HandleWrongConnection();
            else
                Debug.LogWarning("[WirePuzzle] Assign Puzzle Controller on " + name, this);
        }
    }

    private void LogSnapRejection(WireSocket socket, string reason)
    {
        if (logSnapDiagnostics)
            Debug.Log($"[WireSnap] Wire {wireId + 1:00} -> {socket.name}: {reason}", this);
    }

    // Знімаємо фіксацію та повертаємо дріт за допомогою симуляції.
    public void ReleaseAfterWrongConnection()
    {
        if (dragOwner == this) dragOwner = null;
        isDragging = false;
        bool wasConnected = isConnected;
        isConnected = false;
        grabOffset = Vector3.zero;
        if (connectedSocket != null)
        {
            connectedSocket.ResetSocket();
            connectedSocket = null;
        }
        if (wire == null) wire = GetComponentInParent<VerletWire>();
        if (wire == null) return;
        if (wire.IsReturning && !wasConnected) return;
        wire.SetDragging(true);
        wire.BeginReturn(groundPause, retractSpeed, maxFallTime);
    }

    // Для повного скидання одразу повертаємо дріт у вихідний стан.
    public void ResetPlug()
    {
        if (dragOwner == this) dragOwner = null;
        isDragging = false;
        isConnected = false;
        grabOffset = Vector3.zero;
        if (connectedSocket != null)
        {
            connectedSocket.ResetSocket();
            connectedSocket = null;
        }
        if (wire == null) wire = GetComponentInParent<VerletWire>();
        if (wire != null) wire.ResetWire();
        else if (startAnchor != null) transform.position = startAnchor.position;
    }
}
