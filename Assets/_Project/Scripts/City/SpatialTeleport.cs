
using UnityEngine;

public class SpatialTeleport : MonoBehaviour
{
    [System.Serializable]
    public class PortalPair
    {
        public Transform portalA;
        public Transform portalB;
        public float width = 4f;
    }

    [SerializeField] private Transform player;
    [SerializeField] private PortalPair[] portalPairs;
    [SerializeField] private float exitOffset = 0.5f;

    private CharacterController controller;
    private Vector3 previousPosition;

    private void Start()
    {
        if (player == null)
        {
            GameObject playerObject =
                GameObject.FindGameObjectWithTag("Player");

            if (playerObject != null)
                player = playerObject.transform;
        }

        if (player == null)
        {
            Debug.LogError("SpatialTeleport: Player not found!");
            return;
        }

        controller = player.GetComponent<CharacterController>();
        previousPosition = player.position;
    }

    private void LateUpdate()
    {
        if (player == null)
            return;

        Vector3 currentPosition = player.position;

        foreach (PortalPair pair in portalPairs)
        {
            if (pair.portalA == null || pair.portalB == null)
                continue;

            if (TryTeleport(pair.portalA, pair.portalB,
                            pair.width, currentPosition) ||
                TryTeleport(pair.portalB, pair.portalA,
                            pair.width, currentPosition))
            {
                previousPosition = player.position;
                return;
            }
        }

        previousPosition = player.position;
    }

    private bool TryTeleport(
        Transform entrance,
        Transform exit,
        float width,
        Vector3 currentPosition)
    {
        Vector3 previousLocal =
            entrance.InverseTransformPoint(previousPosition);

        Vector3 currentLocal =
            entrance.InverseTransformPoint(currentPosition);

        // Перетин площини лише назовні
        if (previousLocal.z > 0 || currentLocal.z <= 0)
            return false;

        // Точне місце перетину площини
        float t = -previousLocal.z /
                  (currentLocal.z - previousLocal.z);

        Vector3 crossingPoint =
            Vector3.Lerp(previousLocal, currentLocal, t);

        // Перевірка ширини порталу
        if (Mathf.Abs(crossingPoint.x) > width / 2f)
            return false;

        // Розрахунок позиції на іншому боці
        Vector3 exitLocal = new Vector3(
            -currentLocal.x,
            currentLocal.y,
            -Mathf.Max(currentLocal.z, exitOffset)
        );

        Vector3 newPosition =
            exit.TransformPoint(exitLocal);

        // Автоматичний поворот гравця
        Quaternion rotationOffset =
            exit.rotation *
            Quaternion.Euler(0, 180, 0) *
            Quaternion.Inverse(entrance.rotation);

        Quaternion newRotation =
            rotationOffset * player.rotation;

        bool wasEnabled =
            controller != null && controller.enabled;

        if (wasEnabled)
            controller.enabled = false;

        player.SetPositionAndRotation(
            newPosition, newRotation);

        if (wasEnabled)
            controller.enabled = true;

        return true;
    }

    private void OnDrawGizmos()
    {
        if (portalPairs == null)
            return;

        foreach (PortalPair pair in portalPairs)
        {
            DrawPortal(pair.portalA, pair.width);
            DrawPortal(pair.portalB, pair.width);
        }
    }

    private void DrawPortal(Transform portal, float width)
    {
        if (portal == null)
            return;

        Gizmos.matrix = portal.localToWorldMatrix;

        // Площина порталу
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireCube(
            new Vector3(0, 1.5f, 0),
            new Vector3(width, 3f, 0.05f));

        // Напрямок активації
        Gizmos.color = Color.blue;
        Gizmos.DrawLine(Vector3.zero, Vector3.forward * 2f);

        // Місце появи гравця по глибині
        Gizmos.color = Color.green;
        Gizmos.DrawSphere(
            Vector3.back * exitOffset, 0.15f);

        Gizmos.matrix = Matrix4x4.identity;
    }
}
