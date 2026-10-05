//Панель сигналів UI
//Міні-гра налаштування сигналу
using UnityEngine;
using UnityEngine.UI;

public class SignalProcessingPanel : MonoBehaviour
{
    [SerializeField] private Slider frequencySlider;
    [SerializeField] private float targetMin = 0.45f;
    [SerializeField] private float targetMax = 0.55f;
    [SerializeField] private GameObject successIndicator;

    private void Update()
    {
        bool inRange = frequencySlider.value >= targetMin && frequencySlider.value <= targetMax;
        successIndicator.SetActive(inRange);
    }
}