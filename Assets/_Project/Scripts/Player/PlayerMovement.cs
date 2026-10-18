//Рух персонажа
//чіпляється на Player
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Швидкість руху")]
    [SerializeField] private float walkSpeed = 4f;
    [SerializeField] private float sprintSpeed = 7f;

    [Header("Гравітація")]
    [SerializeField] private float gravity = -20f; // сильніша за реальну (-9.81), бо в іграх так відчувається "вагоміше" і приємніше

    private CharacterController controller;
    private PlayerControls controls;

    private Vector2 moveInput;
    private bool sprintHeld;

    public bool IsSprinting => sprintHeld; // дозволяє іншим скриптам (ефектам камери тощо) дізнатись, чи гравець зараз біжить

    private Vector3 velocity; // тут зберігаємо вертикальну швидкість (тільки гравітація, стрибка немає)

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        controls = new PlayerControls();
    }

    private void OnEnable()
    {
        controls.Player.Enable();

        // Підписуємось на події вводу
        controls.Player.Move.performed += OnMovePerformed;
        controls.Player.Move.canceled += OnMoveCanceled;

        controls.Player.Sprint.performed += ctx => sprintHeld = true;
        controls.Player.Sprint.canceled += ctx => sprintHeld = false;
    }

    private void OnDisable()
    {
        controls.Player.Move.performed -= OnMovePerformed;
        controls.Player.Move.canceled -= OnMoveCanceled;
        controls.Player.Disable();

        moveInput = Vector2.zero;
        sprintHeld = false;
    }

    private void OnMovePerformed(InputAction.CallbackContext ctx)
    {
        moveInput = ctx.ReadValue<Vector2>();
    }

    private void OnMoveCanceled(InputAction.CallbackContext ctx)
    {
        moveInput = Vector2.zero;
    }

    private void Update()
    {
        HandleGravity(); // рахує вертикальну складову (velocity.y), але ще не рухає персонажа
        HandleMovement(); // об'єднує горизонтальний рух і вертикальну складову в ОДИН виклик Move()
    }

    private void HandleMovement()
    {
        // moveInput.x = вліво/вправо (A/D), moveInput.y = вперед/назад (W/S)
        // transform.right та transform.forward беруть напрямок ВЖЕ з урахуванням повороту персонажа
                Vector2 input = moveInput;
        if (controls != null && input == Vector2.zero)
        {
            try { input = controls.Player.Move.ReadValue<Vector2>(); } catch {}
        }
        Vector3 moveDirection = transform.right * input.x + transform.forward * input.y;

        float currentSpeed = sprintHeld ? sprintSpeed : walkSpeed;

        // Об'єднуємо горизонтальний рух і вертикальну гравітацію (velocity.y, порахована в HandleGravity)
        // в ОДИН виклик controller.Move() - це важливо не лише для чистоти коду, а й функціонально:
        // CharacterController.velocity відображає результат ЛИШЕ останнього виклику Move() за кадр.
        // Якщо викликати Move() двічі окремо (спершу горизонтально, потім вертикально), другий виклик
        // "затирає" видиму velocity майже нульовою горизонтальною складовою - і будь-який інший скрипт
        // (наприклад, ефекти камери), що читає controller.velocity, бачитиме майже 0 навіть під час руху
        Vector3 fullMovement = moveDirection * currentSpeed + Vector3.up * velocity.y;
        controller.Move(fullMovement * Time.deltaTime);
    }

    private void HandleGravity()
    {
        // isGrounded перевіряє CharacterController сам, через невелику сферу знизу капсули
        bool isGrounded = controller.isGrounded;

        if (isGrounded && velocity.y < 0)
        {
            // Невелике постійне "притискання" до землі, щоб isGrounded стабільно спрацьовувало
            // (якщо поставити рівно 0, іноді на нерівностях isGrounded буде "мигати"),
            // і щоб персонаж не "з'їжджав" повільно з невеликих сходинок/нахилів підлоги
            velocity.y = -2f;
        }

        // Стрибка немає навмисно - гравець не повинен мати змогу застрибнути
        // на об'єкти рівня і випадково вийти за межі локації

        velocity.y += gravity * Time.deltaTime;
    }
}
