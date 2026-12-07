using UnityEngine;

// Камера маленької імітації виміру для вкладки КАМЕРИ в терміналі.
// Не рендерить сама: малює кадр у RenderTexture лише поки відкрита вкладка камер
// і обрано саме цю камеру, з низькою частотою кадрів. В інший час вартість нуль.
[RequireComponent(typeof(Camera))]
public class DioramaCamera : MonoBehaviour
{
    [Tooltip("Номер у масиві Camera Feeds терміналу: 1 Вітряки, 2 Коридори, 3 Місто, 4 Секретна")]
    [SerializeField] private int cameraIndex = 1;
    [SerializeField] private RenderTexture target;
    [Tooltip("Кадрів за секунду: 10-12 дає вигляд камери спостереження")]
    [SerializeField, Range(1f, 30f)] private float fps = 12f;

    [Header("Повільний поворот камери (необов'язково)")]
    [SerializeField] private float panDegrees = 12f;
    [SerializeField] private float panSpeed = 0.25f;

    [Header("Атмосфера виміру")]
    [Tooltip("Пресет світу, який показує ця діорама (небо, туман, ambient)")]
    [SerializeField] private AtmospherePreset preset;

    private Camera cam;
    private Quaternion baseRotation;
    private float nextFrameTime;
    private bool wasWatching;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        cam.enabled = false; // кадри малюємо вручну
        cam.targetTexture = target;
        baseRotation = transform.rotation;
    }

    private void Update()
    {
        if (!IsWatched())
        {
            wasWatching = false;
            return;
        }

        // Перший кадр малюємо одразу, щоб не було чорного екрана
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

        if (preset != null) preset.Apply();
        cam.Render();
        if (preset != null && AtmosphereController.Instance != null) AtmosphereController.Instance.ReapplyCurrent();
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
}