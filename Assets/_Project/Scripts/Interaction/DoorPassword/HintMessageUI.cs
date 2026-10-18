using System.Collections;
using TMPro;
using UnityEngine;

public class HintMessageUI : MonoBehaviour
{
    [SerializeField] private TMP_Text label;
    [SerializeField] private float showTime = 2.5f;

    private Coroutine routine;

    private void OnEnable() => ArmoredDoorController.OnMessage += Show;
    private void OnDisable() => ArmoredDoorController.OnMessage -= Show;

    private void Show(string message)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Routine(message));
    }

    private IEnumerator Routine(string message)
    {
        label.text = message;
        label.gameObject.SetActive(true);
        yield return new WaitForSeconds(showTime);
        label.gameObject.SetActive(false);
    }
}