using System.Collections;
using UnityEngine;

public class KeypadButton3D : MonoBehaviour
{
    [Tooltip("Залиш -1, якщо назва об'єкта закінчується цифрою (Button_5)")]
    [SerializeField] private int digit = -1;

    [Header("Анімація натискання")]
    [Tooltip("Рухомий меш кнопки; якщо порожньо, рухається цей об'єкт")]
    [SerializeField] private Transform visual;
    [Tooltip("Напрямок УСЕРЕДИНУ панелі в локальних осях цього об'єкта")]
    [SerializeField] private Vector3 pressDirectionLocal = Vector3.forward;
    [Tooltip("Глибина натискання в метрах")]
    [SerializeField] private float pressDepth = 0.01f;
    [SerializeField] private float pressTime = 0.14f;

    public int Digit => digit;

    private Vector3 restLocalPos;
    private Coroutine routine;

    private void Awake()
    {
        if (visual == null) visual = transform;
        restLocalPos = visual.localPosition;

#if UNITY_EDITOR
        if (visual.gameObject.isStatic)
            Debug.LogWarning($"KeypadButton3D '{name}': об'єкт позначений Static, тому не рухається. Зніми галочку Static.", this);
#endif

        if (digit < 0)
        {
            char last = name.Length > 0 ? name[name.Length - 1] : ' ';
            if (char.IsDigit(last)) digit = last - '0';
            else Debug.LogError($"KeypadButton3D на '{name}': не вдалось визначити цифру. Назви об'єкт Button_0…Button_9 або задай Digit.", this);
        }
    }

    public void Press()
    {
        if (routine != null)
        {
            StopCoroutine(routine);
            visual.localPosition = restLocalPos;
        }
        routine = StartCoroutine(PressRoutine());
    }

    private IEnumerator PressRoutine()
    {
        Vector3 dir = transform.TransformDirection(pressDirectionLocal).normalized;
        Vector3 restWorld = visual.position;
        Vector3 downWorld = restWorld + dir * pressDepth;

        for (float t = 0f; t < 1f; t += Time.deltaTime / (pressTime * 0.4f))
        {
            visual.position = Vector3.Lerp(restWorld, downWorld, t);
            yield return null;
        }

        for (float t = 0f; t < 1f; t += Time.deltaTime / (pressTime * 0.6f))
        {
            visual.position = Vector3.Lerp(downWorld, restWorld, t);
            yield return null;
        }

        visual.localPosition = restLocalPos;
        routine = null;
    }

    private void OnDrawGizmosSelected()
    {
        Transform v = visual != null ? visual : transform;
        Vector3 dir = transform.TransformDirection(pressDirectionLocal).normalized;

        Gizmos.color = Color.red;
        Gizmos.DrawLine(v.position, v.position + dir * Mathf.Max(pressDepth * 4f, 0.03f));
    }
}