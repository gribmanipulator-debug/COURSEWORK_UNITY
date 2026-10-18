using System.Collections;
using UnityEngine;

public class KeypadButton3D : MonoBehaviour
{
    [Tooltip("Залиш -1, якщо назва об'єкта закінчується цифрою (Button_5)")]
    [SerializeField] private int digit = -1;

    [Header("Анімація натискання")]
    [Tooltip("Рухомий меш кнопки; якщо порожньо, рухається цей об'єкт")]
    [SerializeField] private Transform visual;
    [Tooltip("Куди кнопка йде при натисканні (локально). Рухається не в той бік: зміни знак")]
    [SerializeField] private Vector3 pressOffset = new Vector3(0f, 0f, 0.012f);
    [SerializeField] private float pressTime = 0.12f;

    public int Digit => digit;

    private Vector3 restPos;
    private Coroutine routine;

    private void Awake()
    {
        if (visual == null) visual = transform;
        restPos = visual.localPosition;

        if (digit < 0)
        {
            string n = name;
            char last = n.Length > 0 ? n[n.Length - 1] : ' ';
            if (char.IsDigit(last)) digit = last - '0';
            else Debug.LogError($"KeypadButton3D на '{name}': не вдалось визначити цифру. Назви об'єкт Button_0…Button_9 або задай Digit.", this);
        }
    }

    public void Press()
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(PressRoutine());
    }

    private IEnumerator PressRoutine()
    {
        Vector3 down = restPos + pressOffset;

        for (float t = 0f; t < 1f; t += Time.deltaTime / (pressTime * 0.4f))
        {
            visual.localPosition = Vector3.Lerp(restPos, down, t);
            yield return null;
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime / (pressTime * 0.6f))
        {
            visual.localPosition = Vector3.Lerp(down, restPos, t);
            yield return null;
        }

        visual.localPosition = restPos;
        routine = null;
    }
}