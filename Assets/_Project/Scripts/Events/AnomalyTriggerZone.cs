using UnityEngine;

public class AnomalyTriggerZone : MonoBehaviour
{
    private bool triggered;

    private void OnTriggerEnter(Collider other)
    {
        if (triggered || !other.CompareTag("Player")) return;
        triggered = true;
        PowerController.Instance.TriggerBlackout();
    }
}