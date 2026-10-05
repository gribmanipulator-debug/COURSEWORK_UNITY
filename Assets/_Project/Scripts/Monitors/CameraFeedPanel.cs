//Панель на якій показуються аномальні виміри з камер
//Зробити окремі маленькі моделі аномальних вимірів у сцені Hub(саме того що буде видно на камері) для оптимізації
using UnityEngine;
using UnityEngine.UI;

public class CameraFeedPanel : MonoBehaviour
{
    [System.Serializable]
    public struct LocationFeed
    {
        public string locationId;
        public RawImage displayImage;   // Raw Image на панелі, куди виводиться картинка
        public RenderTexture feedTexture; // текстура від камери діорами цієї локації
    }

    [SerializeField] private LocationFeed[] feeds;

    public void ShowLocation(string locationId)
    {
        foreach (LocationFeed feed in feeds)
        {
            bool isThisOne = feed.locationId == locationId;
            feed.displayImage.gameObject.SetActive(isThisOne);
            if (isThisOne) feed.displayImage.texture = feed.feedTexture;
        }
    }
}