//Відповідає за увімкнення/вимкнення ліхтарика на F
//чіпляється на CameraHolder у Player
using UnityEngine;
using UnityEngine.InputSystem;

public class Flashlight : MonoBehaviour
{
    [SerializeField] private Light flashlightLight;
    [SerializeField] private HeldItemController heldItems;
    [SerializeField] private ItemData flashlightItem;

    [Tooltip("Вмикати одразу, коли ліхтарик узяли в руку. F вмикає й вимикає далі")]
    [SerializeField] private bool autoOnWhenEquipped = true;

    private PlayerControls controls;
    private bool isOn;

    private bool Equipped =>
        heldItems != null && flashlightItem != null && heldItems.HeldItem == flashlightItem;

    private void Awake()
    {
        controls = new PlayerControls();
        if (flashlightLight != null) flashlightLight.enabled = false;
    }

    private void OnEnable()
    {
        if (flashlightItem == null)
            Debug.LogWarning("Flashlight: поле Flashlight Item не заповнене в Inspector", this);

        controls.Player.Enable();
        controls.Player.ToggleFlashlight.performed += OnTogglePressed;

        if (heldItems != null) heldItems.HeldChanged += OnHeldChanged;
    }

    private void OnDisable()
    {
        controls.Player.ToggleFlashlight.performed -= OnTogglePressed;
        controls.Player.Disable();

        if (heldItems != null) heldItems.HeldChanged -= OnHeldChanged;
    }

    private void OnTogglePressed(InputAction.CallbackContext ctx)
    {
        if (!Equipped) return;

        isOn = !isOn;
        Apply();
    }

    private void OnHeldChanged(ItemData item)
    {
        bool equippedNow = item != null && item == flashlightItem;
        isOn = equippedNow && autoOnWhenEquipped;
        Apply();
    }

    private void Apply()
    {
        if (flashlightLight != null) flashlightLight.enabled = isOn && Equipped;
    }
}