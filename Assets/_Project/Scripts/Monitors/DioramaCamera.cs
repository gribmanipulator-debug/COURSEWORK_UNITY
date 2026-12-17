using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Камера маленької імітації виміру для вкладки КАМЕРИ в терміналі.
// Не рендерить сама: малює кадр у RenderTexture лише поки відкрита вкладка камер
// і обрано саме цю камеру, з низькою частотою кадрів. В інший час вартість нуль.
// Для малювання вимикає все дороге: тіні, постобробку, MSAA, об'ємні ефекти (Volume).
[RequireComponent(typeof(Camera))]
public class DioramaCamera : MonoBehaviour
{
    [Tooltip("Номер у масиві Camera Feeds терміналу: 1 Вітряки, 2 Коридори, 3 Місто, 4 Секретна")]
    [SerializeField] private int cameraIndex = 1;
    [Tooltip("Та сама RenderTexture, що стоїть у Camera Feeds терміналу під цим номером")]
    [SerializeField] private RenderTexture target;
    [Tooltip("Кадрів за секунду. Для камери спостереження досить 6-8, для майже статичної діорами навіть 3-4")]
    [SerializeField, Range(1f, 30f)] private float fps = 8f;

    [Header("Економія")]
    [Tooltip("Далі цієї відстані (м) діорама не рендериться. Менше = менше об'єктів у кадрі")]
    [SerializeField] private float maxDistance = 120f;
    [Tooltip("Номер Renderer зі списку Renderer List в URP Asset. -1 = лишити як є. Сюди можна поставити легкий Renderer без Full Screen Pass")]
    [SerializeField] private int rendererIndex = -1;

    [Header("Атмосфера виміру (необов'язково)")]
    [Tooltip("Пресет світу, який показує ця діорама (небо, туман). Застосовується лише на час кадру")]
    [SerializeField] private AtmospherePreset preset;

    [Header("Повільний поворот камери (необов'язково)")]
    [SerializeField] private float panDegrees = 12f;
    [SerializeField] private float panSpeed = 0.25f;

    [Header("Діагностика")]
    [SerializeField] private bool logFirstFrame = true;

    private Camera cam;
    private Quaternion baseRotation;
    private float nextFrameTime;
    private bool wasWatching;
    private bool loggedFirstFrame;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        cam.enabled = false; // кадри малюємо вручну
        baseRotation = transform.rotation;

        ConfigureLowCost();

        if (target == null)
            Debug.LogError($"[DioramaCamera] '{name}': не призначено Target (RenderTexture). Кадр нікуди малюватись не буде.", this);
    }

    // Усе, без чого діорама виглядає однаково, а коштує помітно дорожче
    private void ConfigureLowCost()
    {
        cam.allowMSAA = false;
        cam.allowHDR = false;
        cam.allowDynamicResolution = false;
        cam.useOcclusionCulling = false;
        cam.farClipPlane = Mathf.Min(cam.farClipPlane, maxDistance);

        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        data.renderShadows = false;
        data.renderPostProcessing = false;
        data.antialiasing = AntialiasingMode.None;
        data.requiresDepthOption = CameraOverrideOption.Off;
        data.requiresColorOption = CameraOverrideOption.Off;
        data.volumeLayerMask = 0; // без Volume: стрес-ефекти гравця не потрапляють у кадр камери

        if (rendererIndex >= 0) data.SetRenderer(rendererIndex);
    }

    private void Update()
    {
        if (!IsWatched())
        {
            wasWatching = false;
            return;
        }

        // Перший кадр малюємо одразу, щоб не було порожнього екрана
        if (!wasWatching)
        {
            wasWatching = true;
            nextFrameTime = 0f;
        }

        if (Time.unscaledTime < nextFrameTime) return;
        nextFrameTime = Time.unscaledTime + 1f / fps;

        if (panDegrees > 0f)
        {
            float yaw = Mathf.Sin(Time.unscaledTime * panSpeed) * panDegrees;
            transform.rotation = baseRotation * Quaternion.Euler(0f, yaw, 0f);
        }

        RenderFrame();
    }

    private void RenderFrame()
    {
        if (target == null) return;

        if (preset != null) preset.Apply();

        // Рекомендований спосіб ручного рендера в URP; якщо не підтримується, звичайний Camera.Render
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
        if (RenderPipeline.SupportsRenderRequest(cam, request))
        {
            cam.targetTexture = null;
            RenderPipeline.SubmitRenderRequest(cam, request);
        }
        else
        {
            cam.targetTexture = target;
            cam.Render();
        }

        if (preset != null && AtmosphereController.Instance != null)
            AtmosphereController.Instance.ReapplyCurrent();

        if (logFirstFrame && !loggedFirstFrame)
        {
            loggedFirstFrame = true;
            Debug.Log($"[DioramaCamera] '{name}': перший кадр намальовано в {target.name} ({target.width}x{target.height}).", this);
        }
    }

    private bool IsWatched()
    {
        MainTerminalUI t = MainTerminalUI.Instance;
        return t != null
            && t.isActiveAndEnabled
            && t.panelCameras != null
            && t.panelCameras.activeInHierarchy
            && t.currentCameraIndex == cameraIndex;
    }

    // ПКМ на назві компонента в Play Mode, коли вкладка камер відкрита
    [ContextMenu("Debug: чому не малює")]
    private void Diagnose()
    {
        if (!Application.isPlaying) return;

        MainTerminalUI t = MainTerminalUI.Instance;

        string feed = "?";
        if (t != null && t.cameraFeeds != null)
        {
            if (cameraIndex < 0 || cameraIndex >= t.cameraFeeds.Length)
                feed = $"ПОЗА МЕЖАМИ МАСИВУ (розмір {t.cameraFeeds.Length})";
            else if (t.cameraFeeds[cameraIndex] == null)
                feed = "ПОРОЖНЬО";
            else
                feed = t.cameraFeeds[cameraIndex].name + (t.cameraFeeds[cameraIndex] == target ? " (збігається з Target)" : " (НЕ ТА САМА текстура, що в Target!)");
        }

        Debug.Log(
            $"[DioramaCamera] '{name}'\n" +
            $"Target: {(target != null ? target.name + " " + target.width + "x" + target.height : "НЕ ПРИЗНАЧЕНО")}\n" +
            $"Camera Index: {cameraIndex}\n" +
            $"Термінал: {(t != null ? "є" : "немає (ще жодного разу не відкривався)")}, активний: {t != null && t.isActiveAndEnabled}\n" +
            $"panelCameras: {(t != null && t.panelCameras != null ? "є, активна = " + t.panelCameras.activeInHierarchy : "НЕ ПРИЗНАЧЕНО")}\n" +
            $"currentCameraIndex терміналу: {(t != null ? t.currentCameraIndex.ToString() : "?")}\n" +
            $"Camera Feeds[{cameraIndex}]: {feed}\n" +
            $"Culling Mask: {cam.cullingMask}, Near/Far: {cam.nearClipPlane}/{cam.farClipPlane}, позиція: {transform.position}\n" +
            $"Зараз IsWatched = {IsWatched()}", this);
    }
}