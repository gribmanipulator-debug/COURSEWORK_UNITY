//Читає стан з GameStateManager та змінює об'єкти у сцені Вітряки відповідно до події
//(ще не дороблено!!!)
using UnityEngine;

public class WindmillController : MonoBehaviour
{
    [SerializeField] private string locationId = "Vitryaky";
    [SerializeField] private GameObject brokenVisualState;

    private void Start()
    {
        LocationState state = GameStateManager.Instance.GetState(locationId);
        if (state != null && state.needsRepair)
        {
            brokenVisualState.SetActive(true);
        }
    }
}