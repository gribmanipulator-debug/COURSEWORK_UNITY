// Крутить камеру - прикріпити до CameraHolder у Player
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerLook : MonoBehaviour
{
    [Header("Налаштування")]
    [SerializeField] private float mouseSensitivity = 0.15f;

    public float MouseSensitivity
    {
        get => mouseSensitivity;
        set => mouseSensitivity = Mathf.Clamp(value, 0.02f, 1.5f);
    }

    [Header("Обмеження погляду вгору/вниз")]
    [SerializeField] private float minPitch = -80f;
    [SerializeField] private float maxPitch = 80f;

    [Header("Посилання на об'єкти")]
    [SerializeField] private Transform playerBody;
    [SerializeField] private Transform cameraHolder;

    private PlayerControls controls;
    private Vector2 lookInput;
    private float pitch = 0f;

    private void Awake()
    {
        controls = new PlayerControls();
    }

    private void OnEnable()
    {
        controls.Player.Enable();
        controls.Player.Look.performed += ctx => lookInput = ctx.ReadValue<Vector2>();
        controls.Player.Look.canceled += ctx => lookInput = Vector2.zero;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void OnDisable()
    {
        controls.Player.Disable();
        lookInput = Vector2.zero;
    }

    private void Update()
    {
        float mouseX = lookInput.x * mouseSensitivity;
        float mouseY = lookInput.y * mouseSensitivity;

        playerBody.Rotate(Vector3.up * mouseX);

        pitch -= mouseY;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        cameraHolder.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }
}
