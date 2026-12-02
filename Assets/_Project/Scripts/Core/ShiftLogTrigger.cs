using UnityEngine;

// Тригер-зона: коли гравець у ній, у ShiftLog записується ключ.
// Приклади: visit:Street (зона на вході у Місто), angel (кімната ока-ангела в Дрімкорі).
// Став на об'єкт з Collider (Is Trigger вмикається сам). Об'єкт має бути нащадком кореня сцени виміру.
[RequireComponent(typeof(Collider))]
public class ShiftLogTrigger : MonoBehaviour
{
    [Tooltip("Ключ журналу: visit:Street, angel тощо")]
    [SerializeField] private string key = "visit:Street";

    private void Awake() => GetComponent<Collider>().isTrigger = true;

    // Stay, а не Enter: якщо гравець уже стоїть усередині на початку зміни, ключ усе одно запишеться
    private void OnTriggerStay(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        if (ShiftLog.Instance != null) ShiftLog.Instance.Record(key);
    }

    private void OnDrawGizmosSelected()
    {
        Collider c = GetComponent<Collider>();
        if (c == null) return;

        Gizmos.color = new Color(1f, 0.7f, 0f, 0.4f);
        Gizmos.matrix = transform.localToWorldMatrix;
        if (c is BoxCollider box) Gizmos.DrawCube(box.center, box.size);
    }
}