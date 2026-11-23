using UnityEngine;

[DefaultExecutionOrder(100)]
public class PortalCameraSync : MonoBehaviour
{
    [SerializeField] private string sourcePortalAnchorId;
    [SerializeField] private Transform destinationPortal;
    [SerializeField] private Camera portalCamera;

    [Header("Косий near-clip")]
    [SerializeField] private bool useObliqueClip = true;
    [SerializeField] private float clipOffset = 0.02f;
    [SerializeField] private float clipDisableDistance = 0.3f;
    [SerializeField, Range(0f, 0.6f)] private float minFacing = 0.2f;
    [Tooltip("Далі цієї відстані (м) косий near-clip вимикається: на великих відстанях він псує далеку площину і дає помилку Screen position out of view frustum")]
    [SerializeField] private float maxObliqueDistance = 40f;

    [Header("Коли рендерити")]
    [SerializeField] private bool renderOnlyWhenVisible = true;
    [SerializeField] private float maxRenderDistance = 120f;

    private Camera playerCamera;
    private Transform sourcePortal;
    private Renderer sourceRenderer;
    private readonly Plane[] frustumPlanes = new Plane[6];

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
            sourceRenderer = sourcePortal.GetComponent<Renderer>();
        }

        if (renderOnlyWhenVisible && !ShouldRender())
        {
            portalCamera.enabled = false;
            return;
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

        portalCamera.enabled = true;
    }

    private bool ShouldRender()
    {
        Transform pc = playerCamera.transform;

        if ((pc.position - sourcePortal.position).sqrMagnitude > maxRenderDistance * maxRenderDistance)
            return false;

        if (sourceRenderer == null) return true;

        GeometryUtility.CalculateFrustumPlanes(playerCamera, frustumPlanes);
        return GeometryUtility.TestPlanesAABB(frustumPlanes, sourceRenderer.bounds);
    }

    private void UpdateProjection()
    {
        float near = Mathf.Max(portalCamera.nearClipPlane, 0.05f);
        float far = Mathf.Max(portalCamera.farClipPlane, near + 1f);

        portalCamera.projectionMatrix = Matrix4x4.Perspective(
            playerCamera.fieldOfView, playerCamera.aspect, near, far);

        if (!useObliqueClip) return;

        Transform plane = destinationPortal;
        float dot = Vector3.Dot(plane.forward, plane.position - portalCamera.transform.position);
        float absDot = Mathf.Abs(dot);
        if (absDot < clipDisableDistance || absDot > maxObliqueDistance) return;

        Vector3 normal = plane.forward * Mathf.Sign(dot);

        Matrix4x4 worldToCam = portalCamera.worldToCameraMatrix;
        Vector3 camSpacePos = worldToCam.MultiplyPoint(plane.position);
        Vector3 camSpaceNormal = worldToCam.MultiplyVector(normal).normalized;

        // Площина має бути перед камерою (камера дивиться вздовж -Z) і не за далекою площиною
        float planeDepth = -camSpacePos.z;
        if (planeDepth < near + 0.05f || planeDepth > Mathf.Min(maxObliqueDistance, far * 0.5f)) return;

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
            if (float.IsNaN(m[i]) || float.IsInfinity(m[i])) return false;
        return true;
    }
}