//Завантажує сцену щоб було видно картинку порталу та вивантажуєпри виході з зони для оптимізації
//чіпляється на PortalPreloader_Zone - об'єкт з колайдером, зона в яку гравець входить і бачить картинку в порталі (відбувається завантаження сцени)
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(SphereCollider))]
public class PortalPreloader : MonoBehaviour
{
    [SerializeField] private string destinationSceneName;

    [Tooltip("На скільки зсунути всю геометрію цієї сцени у світі, щоб вона не накладалась на Hub чи інші локації")]
    [SerializeField] private Vector3 destinationWorldOffset;

    private bool isSceneLoaded = false;
    private bool ignoreNextExit = false;

    private void OnEnable()
    {
        SceneManager.sceneUnloaded += HandleSceneUnloaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneUnloaded -= HandleSceneUnloaded;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player") || isSceneLoaded) return;

        isSceneLoaded = true;
        AsyncOperation loadOp = SceneManager.LoadSceneAsync(destinationSceneName, LoadSceneMode.Additive);
        loadOp.completed += OnSceneLoaded;
    }

    private void OnSceneLoaded(AsyncOperation op)
    {
        Scene scene = SceneManager.GetSceneByName(destinationSceneName);
        if (!scene.IsValid()) return;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            root.transform.position += destinationWorldOffset;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player") || !isSceneLoaded) return;

        if (ignoreNextExit)
        {
            ignoreNextExit = false;
            return;
        }

        Scene scene = SceneManager.GetSceneByName(destinationSceneName);
        if (scene.IsValid() && scene.isLoaded)
        {
            SceneManager.UnloadSceneAsync(destinationSceneName);
        }
        isSceneLoaded = false;
    }

    public void SuppressNextExit()
    {
        ignoreNextExit = true;
    }

    private void HandleSceneUnloaded(Scene scene)
    {
        if (scene.name == destinationSceneName)
        {
            isSceneLoaded = false;
        }
    }
}