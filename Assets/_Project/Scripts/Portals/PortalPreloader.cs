//Завантажує сцену щоб було видно картинку порталу та вивантажуєпри виході з зони для оптимізації
//чіпляється на PortalPreloader_Zone - об'єкт з колайдером, зона в яку гравець входить і бачить картинку в порталі (відбувається завантаження сцени)
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(BoxCollider))]
public class PortalPreloader : MonoBehaviour
{
    [SerializeField] private string destinationSceneName;

    [Tooltip("На скільки зсунути всю геометрію цієї сцени у світі, щоб вона не накладалась на Hub чи інші локації")]
    [SerializeField] private Vector3 destinationWorldOffset;

    [Tooltip("Портальні камери Hub-сторони. Вмикаються лише поки локація завантажена, щоб не рендерити даремно")]
    [SerializeField] private GameObject[] camerasActiveWhileLoaded;

    [Header("Зона завантаження (локальні розміри, менша за BoxCollider)")]
    [SerializeField] private Vector3 loadZoneSize = new Vector3(4f, 4f, 4f);

    [Header("Дозвіл від броньованих дверей")]
    [SerializeField] private bool requireDoorPermission = true;
    private bool loadAllowed;

    private BoxCollider zone;
    private Transform playerInside;
    private bool isSceneLoaded = false;
    private bool ignoreNextExit = false;

    private void Awake()
    {
        zone = GetComponent<BoxCollider>();
        zone.isTrigger = true;
    }

    private void Start()
    {
        SetCamerasActive(false);
    }

    private void OnEnable()
    {
        SceneManager.sceneUnloaded += HandleSceneUnloaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneUnloaded -= HandleSceneUnloaded;
    }

    private void Update()
    {
        if (requireDoorPermission && !loadAllowed) return;
        if (playerInside == null || isSceneLoaded) return;

        Vector3 local = transform.InverseTransformPoint(playerInside.position) - zone.center;
        Vector3 half = loadZoneSize * 0.5f;

        if (Mathf.Abs(local.x) <= half.x &&
            Mathf.Abs(local.y) <= half.y &&
            Mathf.Abs(local.z) <= half.z)
        {
            LoadDestination();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerInside = other.transform;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = null;
        if (!isSceneLoaded) return;

        if (ignoreNextExit)
        {
            ignoreNextExit = false;
            return;
        }

        UnloadDestination();
    }

    private void LoadDestination()
    {
        isSceneLoaded = true;
        AsyncOperation loadOp = SceneManager.LoadSceneAsync(destinationSceneName, LoadSceneMode.Additive);
        loadOp.completed += OnSceneLoaded;
    }

    private void OnSceneLoaded(AsyncOperation op)
    {
        if (requireDoorPermission && !loadAllowed)
        {
            UnloadDestination();   // двері встигли зачинити, поки сцена вантажилась
            return;
        }
        Scene scene = SceneManager.GetSceneByName(destinationSceneName);
        if (!scene.IsValid()) return;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            root.transform.position += destinationWorldOffset;
        }
        Physics.SyncTransforms();
        SetCamerasActive(true);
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
            SetCamerasActive(false);
        }
    }

    private void SetCamerasActive(bool active)
    {
        if (camerasActiveWhileLoaded == null) return;
        foreach (GameObject cam in camerasActiveWhileLoaded)
        {
            if (cam != null) cam.SetActive(active);
        }
    }

    public void SetLoadAllowed(bool allowed)
    {
        loadAllowed = allowed;

        if (allowed)
        {
            if (!isSceneLoaded) LoadDestination();
        }
        else
        {
            UnloadDestination();
        }
    }

    private void UnloadDestination()
    {
        Scene scene = SceneManager.GetSceneByName(destinationSceneName);
        if (scene.IsValid() && scene.isLoaded)
        {
            SceneManager.UnloadSceneAsync(destinationSceneName);
        }
        isSceneLoaded = false;
    }

    private void OnDrawGizmosSelected()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        Vector3 center = box != null ? box.center : Vector3.zero;

        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(center, loadZoneSize);
    }
}