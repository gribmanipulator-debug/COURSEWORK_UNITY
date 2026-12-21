using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Керує початковою кат-сценою:
/// 1) Може чекати натискання кнопки Play у твоєму готовому меню (камера кружляє на фоні, субтитри приховані).
/// 2) Після натискання Play: вмикаються субтитри, камера по спіралі/орбіті наближається навколо локації.
/// 3) У кінці камера плавно перетікає точно в позицію та поворот камери гравця без різкого переходу.
/// </summary>
public class IntroCutsceneController : MonoBehaviour
{
    [Header("Камери")]
    [Tooltip("Окрема камера для початкової кат-сцени.")]
    [SerializeField] private Camera cutsceneCamera;
    [Tooltip("Основна камера гравця, на яку плавно перейде керування після кат-сцени.")]
    [SerializeField] private Camera playerCamera;

    [Header("Точки руху, орбіта та нахил")]
    [Tooltip("Початкова точка (далеко над водою, з виглядом на нафтобазу).")]
    [SerializeField] private Transform startPoint;
    [Tooltip("Проміжна кінцева точка біля локації перед плавним переходом у камеру гравця. Якщо не задано, камера підлетить прямо до камери гравця.")]
    [SerializeField] private Transform endPoint;
    [Tooltip("Центр локації (нафтобаза або човен), навколо якого камера облітатиме при наближенні.")]
    [SerializeField] private Transform lookAtTarget;

    [Tooltip("На скільки градусів камера облетить навколо локації під час наближення (0 = по дузі, 180 = півкола, 360 = повне коло).")]
    [SerializeField] private float orbitDegrees = 180f;
    [Tooltip("Додатковий нахил камери вниз на локацію (у градусах).")]
    [SerializeField] private float tiltDownDegrees = 4f;
    [Tooltip("Швидкість повільного обертання камери на фоні, поки відкрите меню (градусів/сек).")]
    [SerializeField] private float menuIdleOrbitSpeed = 4f;

    [Header("Прив'язка до існуючого меню")]
    [Tooltip("Якщо увімкнено — гра чекає натискання кнопки Play у твоєму готовому меню.")]
    [SerializeField] private bool waitForMenuPlay = true;
    [Tooltip("Кнопка Play / Почати з твого готового меню.")]
    [SerializeField] private Button externalPlayButton;
    [Tooltip("Кореневий об'єкт або панель твого меню, яку треба сховати після натискання Play.")]
    [SerializeField] private GameObject externalMenuRoot;

    [Header("Таймінги та плавність")]
    [Tooltip("Пауза після натискання Play перед початком руху камери.")]
    [SerializeField] private float startDelay = 0.4f;
    [Tooltip("Тривалість обльоту та наближення камери до локації (у секундах).")]
    [SerializeField] private float moveDuration = 43f;
    [Tooltip("Тривалість фінального плавного переходу точно в позицію та кут камери гравця (у секундах).")]
    [SerializeField] private float blendToPlayerDuration = 2.5f;
    [Tooltip("Крива плавності руху камери.")]
    [SerializeField] private AnimationCurve movementCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Субтитри та UI")]
    [SerializeField] private CutsceneSubtitlesUI subtitlesUI;
    [Tooltip("Якщо увімкнено, перехід на гравця зачекає завершення субтитрів, якщо вони довші за рух камери.")]
    [SerializeField] private bool waitForSubtitlesToFinish = true;
    [Tooltip("Об'єкти інтерфейсу гравця (приціл, інвентар тощо), які ховаються на час меню та кат-сцени.")]
    [SerializeField] private GameObject[] hideDuringCutscene;

    [Header("Пропуск кат-сцени")]
    [SerializeField] private bool allowSkip = true;
    [SerializeField] private Key skipKey = Key.Space;

    [Header("Події")]
    public UnityEvent onCutsceneStarted;
    public UnityEvent onCutsceneFinished;

    private Coroutine cutsceneRoutine;
    private bool isInMenu;
    private bool isPlaying;
    private float currentMenuAngleOffset;
    private float catchUpTargetElapsed = -1f;
    private float catchUpVelocity;

    private AudioListener cutsceneAudioListener;
    private AudioListener playerAudioListener;

    private void Awake()
    {
        if (cutsceneCamera != null)
        {
            cutsceneAudioListener = cutsceneCamera.GetComponent<AudioListener>();
        }

        if (playerCamera != null)
        {
            playerAudioListener = playerCamera.GetComponent<AudioListener>();
            SyncCameraEffectsFromPlayer();
        }

        if (externalPlayButton != null)
        {
            externalPlayButton.onClick.AddListener(OnExternalPlayClicked);
        }
    }

    private void OnDestroy()
    {
        if (externalPlayButton != null)
        {
            externalPlayButton.onClick.RemoveListener(OnExternalPlayClicked);
        }
    }

    private void Start()
    {
        if (RunState.Restarting)
        {
            // Після зриву без меню й вступу, одразу в гру
            SetCutsceneCameraActive(false);
            SetHiddenObjectsActive(true);
            return;
        }
        if (waitForMenuPlay)
        {
            EnterMenuBackgroundMode();
        }
        else
        {
            StartCutscene();
        }
    }

    private void Update()
    {
        if (isInMenu)
        {
            if (PauseMenuController.Instance != null && !PauseMenuController.Instance.IsPaused && externalPlayButton != null)
            {
                BeginCutsceneFromMenu();
                return;
            }

            if (cutsceneCamera != null && startPoint != null)
            {
                UpdateMenuIdleCamera();
            }
            return;
        }

        if (!isPlaying || !allowSkip)
        {
            return;
        }

        if (Keyboard.current != null && Keyboard.current[skipKey].wasPressedThisFrame)
        {
            if (subtitlesUI != null && subtitlesUI.IsPlaying)
            {
                float nextProgress = subtitlesUI.GetNextLineNormalizedProgress();
                if (subtitlesUI.SkipCurrentLine())
                {
                    catchUpTargetElapsed = Mathf.Max(catchUpTargetElapsed, nextProgress * Mathf.Max(0.01f, moveDuration));
                }
            }
        }
    }

    private void OnExternalPlayClicked()
    {
        if (!isInMenu)
        {
            return;
        }

        if (externalMenuRoot != null)
        {
            externalMenuRoot.SetActive(false);
        }

        BeginCutsceneFromMenu();
    }

    /// <summary>
    /// Вмикає фоновий режим для меню: камера показує локацію, субтитри приховані, курсор видимий.
    /// </summary>
    public void EnterMenuBackgroundMode()
    {
        if (cutsceneCamera == null || playerCamera == null || startPoint == null)
        {
            Debug.LogWarning("[IntroCutsceneController] Не призначено камери або StartPoint.", this);
            return;
        }

        isInMenu = true;
        isPlaying = false;
        currentMenuAngleOffset = 0f;

        if (externalMenuRoot != null)
        {
            externalMenuRoot.SetActive(true);
        }

        if (PlayerControlLock.Instance != null)
        {
            PlayerControlLock.Instance.Lock(this, showCursor: true);
        }

        if (subtitlesUI != null)
        {
            subtitlesUI.Stop();
        }

        SetHiddenObjectsActive(false);
        SetCutsceneCameraActive(true);

        cutsceneCamera.transform.position = startPoint.position;
        cutsceneCamera.transform.rotation = GetLookRotationFrom(startPoint.position, startPoint.rotation);

        if (PauseMenuController.Instance != null && !PauseMenuController.Instance.IsPaused)
        {
            PauseMenuController.Instance.Pause();
        }
    }

    /// <summary>
    /// Викликається кнопкою Play у готовому меню: ховає курсор, запускає субтитри та наближення камери.
    /// </summary>
    public void BeginCutsceneFromMenu()
    {
        if (isPlaying)
        {
            return;
        }

        if (externalMenuRoot != null && externalMenuRoot.activeSelf)
        {
            externalMenuRoot.SetActive(false);
        }

        isInMenu = false;
        StartCutscene();
    }

    /// <summary>
    /// Запускає початкову кат-сцену.
    /// </summary>
    public void StartCutscene()
    {
        if (isPlaying)
        {
            return;
        }

        if (cutsceneCamera == null || playerCamera == null || startPoint == null)
        {
            Debug.LogWarning("[IntroCutsceneController] Не призначено cutsceneCamera, playerCamera або startPoint. Кат-сцена пропущена.", this);
            FinishCutscene();
            return;
        }

        cutsceneRoutine = StartCoroutine(CutsceneRoutine());
    }

    /// <summary>
    /// Достроково завершує кат-сцену та передає керування гравцеві.
    /// </summary>
    public void SkipCutscene()
    {
        if (!isPlaying)
        {
            return;
        }

        if (cutsceneRoutine != null)
        {
            StopCoroutine(cutsceneRoutine);
            cutsceneRoutine = null;
        }

        FinishCutscene();
    }

    private void UpdateMenuIdleCamera()
    {
        if (lookAtTarget == null || Mathf.Approximately(menuIdleOrbitSpeed, 0f))
        {
            return;
        }

        currentMenuAngleOffset += menuIdleOrbitSpeed * Time.unscaledDeltaTime;
        Vector3 pivot = lookAtTarget.position;
        Vector3 offset = Quaternion.AngleAxis(currentMenuAngleOffset, Vector3.up) * (startPoint.position - pivot);

        cutsceneCamera.transform.position = pivot + offset;
        cutsceneCamera.transform.rotation = GetLookRotationFrom(cutsceneCamera.transform.position, startPoint.rotation);
    }

    private IEnumerator CutsceneRoutine()
    {
        isPlaying = true;
        isInMenu = false;
        catchUpTargetElapsed = -1f;
        catchUpVelocity = 0f;
        onCutsceneStarted?.Invoke();

        if (PlayerControlLock.Instance != null)
        {
            PlayerControlLock.Instance.Lock(this, showCursor: false);
        }

        SetHiddenObjectsActive(false);
        SetCutsceneCameraActive(true);

        Vector3 flightStartPos = cutsceneCamera.transform.position;
        Quaternion flightStartRot = cutsceneCamera.transform.rotation;

        if (subtitlesUI != null)
        {
            subtitlesUI.Play();
        }

        if (startDelay > 0f)
        {
            yield return new WaitForSeconds(startDelay);
        }

        // Фаза 1: Обліт та плавне наближення по спіралі навколо локації
        Vector3 approachTargetPos = endPoint != null ? endPoint.position : playerCamera.transform.position;
        Quaternion approachTargetRot = endPoint != null ? endPoint.rotation : playerCamera.transform.rotation;

        float elapsed = 0f;
        float safeDuration = Mathf.Max(0.01f, moveDuration);

        while (elapsed < safeDuration)
        {
            elapsed += Time.deltaTime;
            if (catchUpTargetElapsed > elapsed)
            {
                elapsed = Mathf.SmoothDamp(elapsed, catchUpTargetElapsed, ref catchUpVelocity, 0.35f);
            }
            else
            {
                catchUpVelocity = 0f;
            }

            float t = Mathf.Clamp01(elapsed / safeDuration);
            float k = movementCurve != null ? movementCurve.Evaluate(t) : t;

            cutsceneCamera.transform.position = EvaluateOrbitalPosition(flightStartPos, approachTargetPos, k);

            if (lookAtTarget != null)
            {
                cutsceneCamera.transform.rotation = GetLookRotationFrom(cutsceneCamera.transform.position, approachTargetRot);
            }
            else
            {
                cutsceneCamera.transform.rotation = Quaternion.SlerpUnclamped(flightStartRot, approachTargetRot, k);
            }

            yield return null;
        }

        if (waitForSubtitlesToFinish && subtitlesUI != null)
        {
            while (subtitlesUI.IsPlaying)
            {
                yield return null;
            }
        }

        // Фаза 2: Плавний, непомітний перехід точно в позицію, кут та FOV камери гравця
        if (blendToPlayerDuration > 0.01f)
        {
            Vector3 blendStartPos = cutsceneCamera.transform.position;
            Quaternion blendStartRot = cutsceneCamera.transform.rotation;
            float blendStartFov = cutsceneCamera.fieldOfView;

            float blendElapsed = 0f;
            while (blendElapsed < blendToPlayerDuration)
            {
                blendElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(blendElapsed / blendToPlayerDuration);
                float smooth = Mathf.SmoothStep(0f, 1f, t);

                cutsceneCamera.transform.position = Vector3.Lerp(blendStartPos, playerCamera.transform.position, smooth);
                cutsceneCamera.transform.rotation = Quaternion.Slerp(blendStartRot, playerCamera.transform.rotation, smooth);
                cutsceneCamera.fieldOfView = Mathf.Lerp(blendStartFov, playerCamera.fieldOfView, smooth);

                yield return null;
            }
        }

        FinishCutscene();
    }

    private Vector3 EvaluateOrbitalPosition(Vector3 fromPos, Vector3 toPos, float k)
    {
        if (lookAtTarget == null)
        {
            return Vector3.LerpUnclamped(fromPos, toPos, k);
        }

        Vector3 pivot = lookAtTarget.position;
        Vector3 fromOffset = fromPos - pivot;
        Vector3 toOffset = toPos - pivot;

        Vector2 fromXZ = new Vector2(fromOffset.x, fromOffset.z);
        Vector2 toXZ = new Vector2(toOffset.x, toOffset.z);

        float fromRadius = fromXZ.magnitude;
        float toRadius = toXZ.magnitude;
        float radius = Mathf.LerpUnclamped(fromRadius, toRadius, k);

        float fromAngle = Mathf.Atan2(fromXZ.y, fromXZ.x) * Mathf.Rad2Deg;
        float toAngle = Mathf.Atan2(toXZ.y, toXZ.x) * Mathf.Rad2Deg;

        float shortestDelta = Mathf.DeltaAngle(fromAngle, toAngle);
        float totalDelta = shortestDelta + orbitDegrees;
        float currentAngle = (fromAngle + totalDelta * k) * Mathf.Deg2Rad;

        float x = Mathf.Cos(currentAngle) * radius;
        float z = Mathf.Sin(currentAngle) * radius;
        float y = Mathf.LerpUnclamped(fromOffset.y, toOffset.y, k);

        return pivot + new Vector3(x, y, z);
    }

    private void FinishCutscene()
    {
        isPlaying = false;
        isInMenu = false;
        cutsceneRoutine = null;

        if (subtitlesUI != null)
        {
            subtitlesUI.Stop();
        }

        SetCutsceneCameraActive(false);
        SetHiddenObjectsActive(true);

        if (PlayerControlLock.Instance != null)
        {
            PlayerControlLock.Instance.Unlock(this);
        }

        if (subtitlesUI != null)
        {
            subtitlesUI.PlayPostIntroHints();
        }

        onCutsceneFinished?.Invoke();
    }

    private Quaternion GetLookRotationFrom(Vector3 fromPosition, Quaternion fallback)
    {
        if (lookAtTarget != null)
        {
            Vector3 direction = lookAtTarget.position - fromPosition;
            if (direction.sqrMagnitude > 0.0001f)
            {
                Quaternion lookRot = Quaternion.LookRotation(direction);
                return lookRot * Quaternion.Euler(tiltDownDegrees, 0f, 0f);
            }
        }

        return fallback * Quaternion.Euler(tiltDownDegrees, 0f, 0f);
    }

    private void SyncCameraEffectsFromPlayer()
    {
        if (cutsceneCamera == null || playerCamera == null)
        {
            return;
        }

        UniversalAdditionalCameraData playerUrp = playerCamera.GetUniversalAdditionalCameraData();
        UniversalAdditionalCameraData cutsceneUrp = cutsceneCamera.GetUniversalAdditionalCameraData();

        if (playerUrp != null && cutsceneUrp != null)
        {
            cutsceneUrp.renderPostProcessing = playerUrp.renderPostProcessing;
            cutsceneUrp.volumeLayerMask = playerUrp.volumeLayerMask;
            cutsceneUrp.volumeTrigger = playerUrp.volumeTrigger;
            cutsceneUrp.antialiasing = playerUrp.antialiasing;
            cutsceneUrp.antialiasingQuality = playerUrp.antialiasingQuality;
            cutsceneUrp.renderShadows = playerUrp.renderShadows;
            cutsceneUrp.dithering = playerUrp.dithering;
        }
    }

    private void SetCutsceneCameraActive(bool active)
    {
        if (cutsceneCamera != null)
        {
            cutsceneCamera.gameObject.SetActive(active);
        }

        if (playerCamera != null)
        {
            playerCamera.enabled = !active;
        }

        if (cutsceneAudioListener != null)
        {
            cutsceneAudioListener.enabled = active;
        }

        if (playerAudioListener != null)
        {
            playerAudioListener.enabled = !active;
        }
    }

    private void SetHiddenObjectsActive(bool active)
    {
        if (hideDuringCutscene == null)
        {
            return;
        }

        for (int i = 0; i < hideDuringCutscene.Length; i++)
        {
            if (hideDuringCutscene[i] != null)
            {
                hideDuringCutscene[i].SetActive(active);
            }
        }
    }
}
