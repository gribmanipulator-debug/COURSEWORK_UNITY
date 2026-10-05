//Дозволяє об'єктам записувати себе в реєстр (щоб знаходити об'єкти з різних сцен)
//чіпляється на точки спавну в інших сценах та на об'єкти Quad на яких рендериться зображення порталу з камер
using UnityEngine;

public class PortalAnchor : MonoBehaviour
{
    [Tooltip("Унікальний ID, за яким цю точку знаходять з іншої сцени")]
    public string anchorId;

    private void OnEnable() => PortalRegistry.Register(anchorId, transform);
    private void OnDisable() => PortalRegistry.Unregister(anchorId);
}