//Ефекти камери при ходьбі та бігу
//чіпляється на Main Camera
using UnityEngine;

public class CameraMovementEffects : MonoBehaviour
{
    [Header("Джерела даних")]
    [SerializeField] private CharacterController controller;
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private Camera playerCamera;

    [Header("Ходьба")]
    [SerializeField] private float walkBobFrequency = 1.6f;
    [SerializeField] private float walkBobAmount = 0.04f;
    [SerializeField] private float walkSwayAngle = 0.4f;

    [Header("Біг")]
    [SerializeField] private float sprintBobFrequency = 2.4f;
    [SerializeField] private float sprintBobAmount = 0.07f;
    [SerializeField] private float sprintSwayAngle = 1.0f;

    [Header("Загальне")]
    [SerializeField] private float smoothing = 10f;

    [Header("FOV")]
    [SerializeField] private float normalFOV = 60f;
    [SerializeField] private float sprintFOV = 68f;
    [SerializeField] private float fovChangeSpeed = 6f;

    private Vector3 defaultLocalPos;
    private float cycle;

    private void Awake()
    {
        defaultLocalPos = transform.localPosition;
    }

    private void Update()
    {
        Vector3 horizontalVelocity = new Vector3(controller.velocity.x, 0f, controller.velocity.z);
        bool isMoving = controller.isGrounded && horizontalVelocity.magnitude > 0.1f;
        bool isSprinting = isMoving && playerMovement.IsSprinting;

        Vector3 targetPos = defaultLocalPos;
        float targetRoll = 0f;

        if (isMoving)
        {
            float frequency = isSprinting ? sprintBobFrequency : walkBobFrequency;
            float bobAmount = isSprinting ? sprintBobAmount : walkBobAmount;
            float swayAngle = isSprinting ? sprintSwayAngle : walkSwayAngle;

            // Фаза росте з часом; повний цикл = два кроки (лівий + правий)
            cycle += Time.deltaTime * frequency * Mathf.PI * 2f;

            float vertical = -Mathf.Abs(Mathf.Sin(cycle)) * bobAmount;
            float horizontal = Mathf.Cos(cycle) * bobAmount * 0.5f;

            targetPos += new Vector3(horizontal, vertical, 0f);
            targetRoll = Mathf.Cos(cycle) * swayAngle;
        }
        else
        {
            cycle = 0f;
        }

        transform.localPosition = Vector3.Lerp(transform.localPosition, targetPos, Time.deltaTime * smoothing);

        Quaternion targetRotation = Quaternion.Euler(0f, 0f, targetRoll);
        transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRotation, Time.deltaTime * smoothing);

        float targetFOV = isSprinting ? sprintFOV : normalFOV;
        playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFOV, Time.deltaTime * fovChangeSpeed);
    }
}