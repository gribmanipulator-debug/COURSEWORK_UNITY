using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class BucketWorldUpright : MonoBehaviour
{
    [Tooltip("Поворот кореня, при якому відро стоїть рівно (без урахування повороту навколо вертикалі). Зазвичай (0,0,0), або (-90,0,0) для FBX з Blender")]
    [SerializeField] private Vector3 uprightEuler = Vector3.zero;

    private void Awake()
    {
        Rigidbody rb = GetComponent<Rigidbody>();

        float yaw = transform.eulerAngles.y;
        Quaternion upright = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(uprightEuler);

        transform.rotation = upright;
        rb.rotation = upright;
        rb.angularVelocity = Vector3.zero;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
    }
}