//Відповідає за увімкнення/вимкнення ліхтарика на F
//чіпляється на CameraHolder у Player
using UnityEngine;
using UnityEngine.InputSystem;

public class Flashlight : MonoBehaviour
{
    [SerializeField] private Light flashlightLight;
    [SerializeField] private InventorySystem inventory;
    [SerializeField] private ItemData flashlightItem; // той самий asset що лежить на складі

    private PlayerControls controls;
    private bool isOn;

    private void Awake()
    {
        controls = new PlayerControls();
        flashlightLight.enabled = false;
    }

    private void OnEnable()
    {
        controls.Player.Enable();
        controls.Player.ToggleFlashlight.performed += OnTogglePressed;
        inventory.OnInventoryChanged += OnInventoryChanged;
    }

    private void OnDisable()
    {
        controls.Player.ToggleFlashlight.performed -= OnTogglePressed;
        controls.Player.Disable();
        inventory.OnInventoryChanged -= OnInventoryChanged;
    }

    private void OnTogglePressed(InputAction.CallbackContext ctx)
    {
        if (flashlightItem == null)
        {
            Debug.LogWarning("Flashlight: поле Flashlight Item не заповнене в Inspector");
            return;
        }

        // Без ліхтарика в інвентарі кнопка F просто нічого не робить
        if (!inventory.HasItem(flashlightItem)) return;

        isOn = !isOn;
        flashlightLight.enabled = isOn;
    }

    private void OnInventoryChanged()
    {
        // Ліхтарик забрали з інвентарю (викинули) поки світив - вимикаємо
        if (isOn && !inventory.HasItem(flashlightItem))
        {
            isOn = false;
            flashlightLight.enabled = false;
        }
    }
}