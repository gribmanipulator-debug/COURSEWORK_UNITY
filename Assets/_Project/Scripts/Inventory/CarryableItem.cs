//Прикріплює/відпускає предмет до гравця коли його брати
//чіпляється на предмети з layer Carryable які гравець може нести мишкою
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Rigidbody))]
public class CarryableItem : MonoBehaviour
{
    [Header("Сцени")]
    [Tooltip("true: при підйомі предмет переходить у Hub і живе далі. false: лишається у своїй сцені й зникає разом із нею (іграшки Дрімкору)")]
    [SerializeField] private bool persistAcrossScenes = true;

    [Header("Кидок (ПКМ під час утримання)")]
    [SerializeField] private bool canBeThrown = true;
    [SerializeField] private float throwSpeed = 8f;
    [SerializeField] private float throwSpin = 6f;

    public bool IsBeingHeld => isBeingHeld;
    public bool PersistAcrossScenes => persistAcrossScenes;
    public bool CanBeThrown => canBeThrown;
    public float LastReleaseTime { get; private set; } = -100f;

    public event Action<CarryableItem> Grabbed;
    public event Action<CarryableItem> Released;
    public event Action<CarryableItem> Thrown;

    private Rigidbody rb;
    private Collider[] itemColliders;
    private bool isBeingHeld = false;
    private string originSceneName;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        itemColliders = GetComponentsInChildren<Collider>();
        originSceneName = gameObject.scene.name;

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
        if (isBeingHeld || rb == null) return;

        // Нас цікавить лише вивантаження РІДНОЇ сцени предмета, коли він уже живе в іншій (переніс у Hub)
        if (scene.name != originSceneName) return;
        if (gameObject.scene.name == originSceneName) return;

        // Якщо під предметом є підлога (наприклад Hub), нічого не робимо
        foreach (RaycastHit h in Physics.RaycastAll(transform.position + Vector3.up * 0.1f, Vector3.down, 5f,
                     ~0, QueryTriggerInteraction.Ignore))
        {
            if (!h.collider.transform.IsChildOf(transform)) return;
        }

        // Висить над порожнечею вивантаженого виміру: заморожуємо
        rb.isKinematic = true;
        rb.useGravity = false;
    }

    public void StartHold(Collider playerCollider)
    {
        isBeingHeld = true;
        Grabbed?.Invoke(this);   // кільця на палці відчіпляються ще до зміни фізики

        rb.isKinematic = false;
        rb.useGravity = false;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // Collider лишається УВІМКНЕНИМ - предмет фізично не повинен провалюватись
        SetIgnorePlayer(playerCollider, true);

        if (persistAcrossScenes)
        {
            Scene hubScene = SceneManager.GetSceneByName("Hub");
            if (hubScene.IsValid() && gameObject.scene != hubScene)
            {
                if (transform.parent != null) transform.SetParent(null, true);
                SceneManager.MoveGameObjectToScene(gameObject, hubScene);
            }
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
        LastReleaseTime = Time.time;

        SetIgnorePlayer(playerCollider, false);
        Released?.Invoke(this);
    }

    // Відпускає предмет із розгоном уздовж напрямку (викликає CarrySystem по ПКМ)
    public void Throw(Vector3 direction, Collider playerCollider)
    {
        EndHold(playerCollider);

        rb.linearVelocity = direction.normalized * throwSpeed;
        rb.angularVelocity = UnityEngine.Random.onUnitSphere * throwSpin;
        Thrown?.Invoke(this);
    }

    private void SetIgnorePlayer(Collider playerCollider, bool ignore)
    {
        if (playerCollider == null || itemColliders == null) return;

        foreach (Collider c in itemColliders)
            if (c != null) Physics.IgnoreCollision(c, playerCollider, ignore);
    }

    // ---- Перенесення через портал ----

    // "Режим привида": на час переходу предмет не має колізій і не підкоряється фізиці -
    // тож нічого (портал, дверна рамка, геометрія на тому боці) не може його заблокувати чи виштовхнути
    public void SetTransitGhost(bool ghost, Collider playerCollider)
    {
        foreach (Collider c in itemColliders)
            if (c != null && !c.isTrigger) c.enabled = !ghost;

        // Interpolation "розмазує" стрибок на тисячі одиниць по кадру - на час переходу вимикаємо
        rb.interpolation = ghost ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
        rb.isKinematic = ghost;

        if (!ghost)
        {
            rb.linearVelocity = Vector3.zero;
            rb.useGravity = !isBeingHeld; // якщо гравець устиг відпустити предмет під час переходу - він падає

            // Вимкнення/вмикання колайдера (і CharacterController під час телепорту) скидає
            // Physics.IgnoreCollision - тому виставляємо його знову
            if (isBeingHeld) SetIgnorePlayer(playerCollider, true);
        }
    }

    // Миттєво ставить предмет у точку (без фізичного "доганяння")
    public void SnapTo(Vector3 position)
    {
        transform.position = position;
        Physics.SyncTransforms();
    }
}