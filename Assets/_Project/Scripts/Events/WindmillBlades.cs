//Обертання/зупинка лопастей вітряка
using UnityEngine;

public class WindmillBlades : MonoBehaviour
{
    [SerializeField] private float rotationSpeed = 60f; // градусів за секунду
    [SerializeField] private Vector3 rotationAxis = Vector3.forward;

    private float currentSpeedMultiplier = 1f; // 1 = нормально крутиться, 0 = зупинено

    private void Update()
    {
        transform.Rotate(rotationAxis, rotationSpeed * currentSpeedMultiplier * Time.deltaTime);
    }

    // Викликати коли вітряк зупиняється через поломку
    public void SetSpinning(bool spinning)
    {
        currentSpeedMultiplier = spinning ? 1f : 0f;
    }
}