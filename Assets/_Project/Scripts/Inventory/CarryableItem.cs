//Прикріплює/відпускає предмет до гравця коли його брати
//чіпляється на предмети з layer Carryable які гравець може нести мишкою
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Rigidbody))]
public class CarryableItem : MonoBehaviour
{
    private Rigidbody rb;
    private Collider itemCollider;
    private bool isBeingHeld = false;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        itemCollider = GetComponent<Collider>();

        // Interpolation згладжує видиму позицію МІЖ фізичними кроками (FixedUpdate рідший за кадри рендеру) -
        // без цього швидкий рух Rigidbody виглядає "сходинками"/тремтінням/розмиттям
        rb.interpolation = RigidbodyInterpolation.Interpolate;
    }

    private void OnEnable()
    {
        SceneManager.sceneUnloaded += HandleAnySceneUnloaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneUnloaded -= HandleAnySceneUnloaded;
    }

    private void HandleAnySceneUnloaded(Scene scene)
    {
        if (!isBeingHeld && rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }
    }

    public void StartHold(Collider playerCollider)
    {
        isBeingHeld = true;
        rb.isKinematic = false;
        rb.useGravity = false;
        rb.freezeRotation = true;

        // Collider лишається УВІМКНЕНИМ - предмет фізично не повинен провалюватись
        if (playerCollider != null && itemCollider != null)
        {
            Physics.IgnoreCollision(itemCollider, playerCollider, true);
        }

        Scene hubScene = SceneManager.GetSceneByName("Hub");
        if (hubScene.IsValid())
        {
            SceneManager.MoveGameObjectToScene(gameObject, hubScene);
        }
    }

    public void MoveTowards(Vector3 targetPosition, float followSpeed, float maxSpeed)
    {
        Vector3 toTarget = targetPosition - rb.position;
        Vector3 desiredVelocity = toTarget * followSpeed;

        // Обмежуємо максимальну швидкість - без цього великий стрибок цілі (наприклад одразу
        // після захоплення, коли предмет ще далеко від точки утримання) дає величезну
        // миттєву швидкість, яка проскакує повз ціль і викликає коливання/тремтіння
        if (desiredVelocity.magnitude > maxSpeed)
        {
            desiredVelocity = desiredVelocity.normalized * maxSpeed;
        }

        // Згладжуємо ЗМІНУ швидкості замість різкого стрибка до нового значення щокадру
        rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, desiredVelocity, 0.5f);
    }

    public void EndHold(Collider playerCollider)
    {
        isBeingHeld = false;
        rb.useGravity = true;
        rb.freezeRotation = false; // дозволяємо природно перекинутись/впасти під час падіння

        if (playerCollider != null && itemCollider != null)
        {
            Physics.IgnoreCollision(itemCollider, playerCollider, false);
        }
    }

    // ---- Перенесення через портал ----

    // "Режим привида": на час переходу предмет не має колізій і не підкоряється фізиці -
    // тож нічого (портал, дверна рамка, геометрія на тому боці) не може його заблокувати чи виштовхнути
    public void SetTransitGhost(bool ghost, Collider playerCollider)
    {
        if (itemCollider != null) itemCollider.enabled = !ghost;

        // Interpolation "розмазує" стрибок на тисячі одиниць по кадру - на час переходу вимикаємо
        rb.interpolation = ghost ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
        rb.isKinematic = ghost;

        if (!ghost)
        {
            rb.linearVelocity = Vector3.zero;
            rb.useGravity = !isBeingHeld; // якщо гравець устиг відпустити предмет під час переходу - він падає

            // Вимкнення/вмикання колайдера (і CharacterController під час телепорту) скидає
            // Physics.IgnoreCollision - тому виставляємо його знову
            if (isBeingHeld && playerCollider != null && itemCollider != null)
            {
                Physics.IgnoreCollision(itemCollider, playerCollider, true);
            }
        }
    }

    // Миттєво ставить предмет у точку (без фізичного "доганяння")
    public void SnapTo(Vector3 position)
    {
        transform.position = position;
        Physics.SyncTransforms();
    }
}