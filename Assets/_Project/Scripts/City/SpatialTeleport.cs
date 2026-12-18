
using UnityEngine;

public class SpatialTeleport : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private Transform exitPoint;
    [SerializeField] private float exitOffset = 0.8f;
    [SerializeField] private float rotationAngle = 0f;

    private void OnTriggerEnter(Collider other)
    {
        if (player == null || exitPoint == null)
            return;

        if (other.transform != player &&
            !other.transform.IsChildOf(player))
            return;

        CharacterController controller =
            player.GetComponent<CharacterController>();

        Vector3 localPosition =
            transform.InverseTransformPoint(player.position);

        Vector3 newPosition =
            exitPoint.TransformPoint(new Vector3(
                -localPosition.x,
                localPosition.y,
                -exitOffset
            ));

        Quaternion rotationOffset =
            Quaternion.Euler(0, rotationAngle, 0);

        Quaternion newRotation =
            rotationOffset * player.rotation;

        if (controller != null)
            controller.enabled = false;

        player.SetPositionAndRotation(
            newPosition, newRotation);

        if (controller != null)
            controller.enabled = true;
    }
}
