// Зациклення кварталу.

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

    // Якщо сцену завантажили разом із базою, шукаємо гравця за тегом.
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

    // Після руху гравця перевіряємо, чи перетнув він одну з меж.
    private void LateUpdate()
    {
        if (player == null)
            return;

        Vector3 currentPosition = player.position;

        foreach (PortalPair pair in portalPairs)
        {
            if (pair.portalA == null || pair.portalB == null)
                continue;

            // Кожна пара працює в обох напрямках. Після першого переходу завершуємо кадр для цього скрипта.
            if (TryTeleport(pair.portalA, pair.portalB,
                            pair.width, currentPosition) ||
                TryTeleport(pair.portalB, pair.portalA,
                            pair.width, currentPosition))
            {
                // Запам’ятовуємо позицію вже після перенесення.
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
        // У координатах входу площина межі завжди має Z = 0.
        Vector3 previousLocal =
            entrance.InverseTransformPoint(previousPosition);

        Vector3 currentLocal =
            entrance.InverseTransformPoint(currentPosition);

        // Пропускаємо всі випадки, крім переходу з Z ≤ 0 на Z > 0.
        if (previousLocal.z > 0 || currentLocal.z <= 0)
            return false;

        // t показує, яку частину шляху пройдено до перетину площини.
        float t = -previousLocal.z /
                  (currentLocal.z - previousLocal.z);

        Vector3 crossingPoint =
            Vector3.Lerp(previousLocal, currentLocal, t);

        // Порівнюємо X саме в місці перетину з половиною ширини проходу.
        if (Mathf.Abs(crossingPoint.x) > width / 2f)
            return false;

        // Віддзеркалюємо X, зберігаємо Y та відступаємо від виходу щонайменше на exitOffset.
        Vector3 exitLocal = new Vector3(
            -currentLocal.x,
            currentLocal.y,
            -Mathf.Max(currentLocal.z, exitOffset)
        );

        // Переводимо позицію відносно виходу назад у координати світу.
        Vector3 newPosition =
            exit.TransformPoint(exitLocal);

        // Враховуємо різницю поворотів меж і розворот на 180° між ними.
        Quaternion rotationOffset =
            exit.rotation *
            Quaternion.Euler(0, 180, 0) *
            Quaternion.Inverse(entrance.rotation);

        Quaternion newRotation =
            rotationOffset * player.rotation;

        // Тимчасово вимикаємо контролер переміщення та відновлюємо його попередній стан.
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

    // Малюємо межі та напрямки для налаштування сцени в редакторі.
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
