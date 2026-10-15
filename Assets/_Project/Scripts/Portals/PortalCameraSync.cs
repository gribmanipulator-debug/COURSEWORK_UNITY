// Створює ефект паралаксу картинки порталу - щокадру ставить портальну камеру так
// ніби вона дзеркальне відображення головної камери гравця відносно дверей
// чіпляється на портальні камери з яких видно те що буде видно з порталів
using UnityEngine;

[DefaultExecutionOrder(100)]
public class PortalCameraSync : MonoBehaviour
{
    [Tooltip("ID дверей по ТОЙ бік (в іншій сцені), звідки гравець заходить - шукається через PortalRegistry")]
    [SerializeField] private string sourcePortalAnchorId;

    [Tooltip("Двері по ЦЕЙ бік - у тій самій сцені, що й ця камера")]
    [SerializeField] private Transform destinationPortal;

    [SerializeField] private Camera portalCamera;

    [Header("Косий near-clip")]
    [SerializeField] private float clipOffset = 0.02f;
    [SerializeField] private float clipDisableDistance = 0.1f;

    private Camera playerCamera;
    private Transform sourcePortal;

    private void LateUpdate()
    {
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
            if (playerCamera == null) return;
        }

        if (sourcePortal == null)
        {
            sourcePortal = PortalRegistry.Get(sourcePortalAnchorId);
            if (sourcePortal == null) return;
        }

        Transform pc = playerCamera.transform;

        Matrix4x4 src = Matrix4x4.TRS(sourcePortal.position, sourcePortal.rotation, Vector3.one);
        Matrix4x4 dst = Matrix4x4.TRS(destinationPortal.position, destinationPortal.rotation, Vector3.one);
        Matrix4x4 cam = Matrix4x4.TRS(pc.position, pc.rotation, Vector3.one);
        Matrix4x4 flip = Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f));

        Matrix4x4 result = dst * flip * src.inverse * cam;
        portalCamera.transform.SetPositionAndRotation(result.GetColumn(3), result.rotation);

        UpdateProjection();
    }

    private void UpdateProjection()
    {
        // Проєкція береться з камери гравця: збігаються FOV і пропорції екрана
        Matrix4x4 baseProjection = playerCamera.projectionMatrix;
        portalCamera.projectionMatrix = baseProjection;

        Transform plane = destinationPortal;
        Vector3 toPlane = plane.position - portalCamera.transform.position;
        float side = Mathf.Sign(Vector3.Dot(plane.forward, toPlane));
        Vector3 normal = plane.forward * side; // нормаль дивиться від камери

        Matrix4x4 worldToCam = portalCamera.worldToCameraMatrix;
        Vector3 camSpacePos = worldToCam.MultiplyPoint(plane.position);
        Vector3 camSpaceNormal = worldToCam.MultiplyVector(normal).normalized;
        float camSpaceDist = -Vector3.Dot(camSpacePos, camSpaceNormal) + clipOffset;

        // Дуже близько до площини косе відсікання дає артефакти, тому вимикаємо
        if (Mathf.Abs(camSpaceDist) > clipDisableDistance)
        {
            Vector4 clipPlane = new Vector4(camSpaceNormal.x, camSpaceNormal.y, camSpaceNormal.z, camSpaceDist);
            portalCamera.projectionMatrix = portalCamera.CalculateObliqueMatrix(clipPlane);
        }
    }
}