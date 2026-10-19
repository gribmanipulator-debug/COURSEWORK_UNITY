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
    [Tooltip("Вимкни, якщо з'являється помилка 'Screen position out of view frustum'")]
    [SerializeField] private bool useObliqueClip = true;
    [SerializeField] private float clipOffset = 0.02f;
    [Tooltip("Ближче до площини порталу косе відсікання вимикається")]
    [SerializeField] private float clipDisableDistance = 0.3f;
    [Tooltip("Якщо площина дивиться на камеру під дуже малим кутом, косе відсікання вимикається")]
    [SerializeField, Range(0f, 0.6f)] private float minFacing = 0.2f;

    private Camera playerCamera;
    private Transform sourcePortal;

    private void LateUpdate()
    {
        if (portalCamera == null || destinationPortal == null) return;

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

        Vector3 pos = result.GetColumn(3);
        if (!IsFinite(pos)) return;

        portalCamera.transform.SetPositionAndRotation(pos, result.rotation);

        UpdateProjection();
    }

    private void UpdateProjection()
    {
        // FOV і пропорції беремо в гравця, а near/far у самої портальної камери
        float near = Mathf.Max(portalCamera.nearClipPlane, 0.05f);
        float far = Mathf.Max(portalCamera.farClipPlane, near + 1f);

        Matrix4x4 baseProjection = Matrix4x4.Perspective(
            playerCamera.fieldOfView, playerCamera.aspect, near, far);

        portalCamera.projectionMatrix = baseProjection;

        if (!useObliqueClip) return;

        Transform plane = destinationPortal;
        Vector3 camPos = portalCamera.transform.position;

        // Відстань від камери до площини порталу вздовж її нормалі
        float dot = Vector3.Dot(plane.forward, plane.position - camPos);
        if (Mathf.Abs(dot) < clipDisableDistance) return;          // камера майже в площині

        Vector3 normal = plane.forward * Mathf.Sign(dot);          // нормаль дивиться від камери

        Matrix4x4 worldToCam = portalCamera.worldToCameraMatrix;
        Vector3 camSpacePos = worldToCam.MultiplyPoint(plane.position);
        Vector3 camSpaceNormal = worldToCam.MultiplyVector(normal).normalized;

        // Дивимось на площину майже збоку: косе відсікання нестабільне
        if (Mathf.Abs(camSpaceNormal.z) < minFacing) return;

        float camSpaceDist = -Vector3.Dot(camSpacePos, camSpaceNormal) + clipOffset;

        Vector4 clipPlane = new Vector4(camSpaceNormal.x, camSpaceNormal.y, camSpaceNormal.z, camSpaceDist);
        Matrix4x4 oblique = portalCamera.CalculateObliqueMatrix(clipPlane);

        if (!IsFinite(oblique) || Mathf.Abs(oblique.determinant) < 1e-12f) return;

        portalCamera.projectionMatrix = oblique;
    }

    private static bool IsFinite(Vector3 v) =>
        !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
          float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

    private static bool IsFinite(Matrix4x4 m)
    {
        for (int i = 0; i < 16; i++)
        {
            if (float.IsNaN(m[i]) || float.IsInfinity(m[i])) return false;
        }
        return true;
    }
}