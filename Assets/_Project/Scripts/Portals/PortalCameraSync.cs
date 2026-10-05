// Створює ефект паралаксу картинки порталу - щокадру ставить портальну камеру так
// ніби вона дзеркальне відображення головної камери гравця відносно дверей
// чіпляється на портальні камери з яких видно те що буде видно з порталів
using UnityEngine;

public class PortalCameraSync : MonoBehaviour
{
    [Tooltip("ID дверей по ТОЙ бік (в іншій сцені), звідки гравець заходить - шукається через PortalRegistry")]
    [SerializeField] private string sourcePortalAnchorId;

    [Tooltip("Двері по ЦЕЙ бік - у тій самій сцені, що й ця камера, тому перетягується прямо в Inspector")]
    [SerializeField] private Transform destinationPortal;

    [SerializeField] private Camera portalCamera;

    private Transform playerCamera;
    private Transform sourcePortal;

    private void LateUpdate()
    {
        if (playerCamera == null)
        {
            Camera main = Camera.main;
            if (main == null) return;
            playerCamera = main.transform;
        }

        if (sourcePortal == null)
        {
            sourcePortal = PortalRegistry.Get(sourcePortalAnchorId);
            if (sourcePortal == null) return;
        }

        Vector3 relativePos = sourcePortal.InverseTransformPoint(playerCamera.position);
        relativePos = new Vector3(-relativePos.x, relativePos.y, -relativePos.z);
        portalCamera.transform.position = destinationPortal.TransformPoint(relativePos);

        Quaternion relativeRot = Quaternion.Inverse(sourcePortal.rotation) * playerCamera.rotation;
        relativeRot = Quaternion.Euler(relativeRot.eulerAngles.x, relativeRot.eulerAngles.y + 180f, relativeRot.eulerAngles.z);
        portalCamera.transform.rotation = destinationPortal.rotation * relativeRot;
    }
}