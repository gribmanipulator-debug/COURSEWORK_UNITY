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
    [SerializeField] private float walkBobFrequency = 1.6f;  // кроків "циклів" за секунду
    [SerializeField] private float walkBobAmount = 0.04f;    // висота гойдання (метри)
    [SerializeField] private float walkSwayAngle = 0.4f;     // нахил вбік (градуси)

    [Header("Біг")]
    [SerializeField] private float sprintBobFrequency = 2.4f;
    [SerializeField] private float sprintBobAmount = 0.07f;
    [SerializeField] private float sprintSwayAngle = 1.0f;

    [Header("Загальне")]
    [SerializeField] private float smoothing = 10f;          // швидкість переходу між станами

    [Header("FOV")]
    [SerializeField] private float normalFOV = 60f;
    [SerializeField] private float sprintFOV = 68f;
    [SerializeField] private float fovChangeSpeed = 6f;

    private Vector3 defaultLocalPos;
    private float cycle; // "фаза кроку" - росте, поки гравець рухається
    private float lastGroundedTime; // коли востаннє стояв на землі (див. Крок 14.2)

    private void Awake()
    {
        defaultLocalPos = transform.localPosition;
    }

    private void Update()
    {
        Vector3 horizontalVelocity = new Vector3(controller.velocity.x, 0f, controller.velocity.z);
        // На сходах isGrounded на долю секунди блимає в false при кожній сходинці. Без запасу гойдання
        // щоразу вмикалось і вимикалось, тому ми вважаємо гравця "на землі" ще 0.2 с після останнього дотику
        if (controller.isGrounded) lastGroundedTime = Time.time;
        bool recentlyGrounded = Time.time - lastGroundedTime < 0.2f;
        bool isMoving = recentlyGrounded && horizontalVelocity.magnitude > 0.1f;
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

            // Вертикально камера піднімається на КОЖЕН крок, тому частота вдвічі вища (cycle * 2)
            // Abs(Sin) дає "відбивання" - різкіший удар кроку замість плавної хвилі
            float vertical = -Mathf.Abs(Mathf.Sin(cycle)) * bobAmount;

            // Легкий рух убік - один повний цикл на два кроки
            float horizontal = Mathf.Cos(cycle) * bobAmount * 0.5f;

            targetPos += new Vector3(horizontal, vertical, 0f);

            // Roll - нахил вбік у такт кроку (лівий-правий)
            targetRoll = Mathf.Cos(cycle) * swayAngle;
        }
        else
        {
            cycle = 0f; // скидаємо фазу, щоб наступний рух починався плавно
        }

        transform.localPosition = Vector3.Lerp(transform.localPosition, targetPos, Time.deltaTime * smoothing);

        Quaternion targetRotation = Quaternion.Euler(0f, 0f, targetRoll);
        transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRotation, Time.deltaTime * smoothing);

        // FOV
        float targetFOV = isSprinting ? sprintFOV : normalFOV;
        playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFOV, Time.deltaTime * fovChangeSpeed);
    }
}