using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Плавно підіймає та опускає модель ока з крилами (angel_seraph2) на місці,
/// а також додає легкий помах крил без зміни префабів і сцен.
/// </summary>
public class SeraphFloatAnimation : MonoBehaviour
{
    private struct WingData
    {
        public Transform transform;
        public Quaternion baseLocalRotation;
        public float speed;
        public float phase;
        public float angle;
        public float sideSign;
    }

    [Header("Левітація вгору-вниз")]
    [SerializeField] private float floatAmplitude = 0.22f;
    [SerializeField] private float floatSpeed = 1.6f;
    [SerializeField] private float baseHeightOffset = 0.35f;

    [Header("Легкий рух крил")]
    [SerializeField] private bool animateWings = true;

    private Vector3 startLocalPosition;
    private bool initialized;
    private float timer;
    private readonly List<WingData> wings = new List<WingData>();

    private void Start()
    {
        startLocalPosition = transform.localPosition;
        timer = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        CacheWings();
        initialized = true;
    }

    private void CacheWings()
    {
        wings.Clear();
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform t = children[i];
            if (t == null || t == transform) continue;

            string n = t.name;
            if (!n.StartsWith("Wing_", StringComparison.OrdinalIgnoreCase)) continue;

            float side = n.EndsWith("_L", StringComparison.OrdinalIgnoreCase) ? 1f : -1f;
            float speed;
            float phase;
            float angle;

            if (n.Contains("Top"))
            {
                speed = 2.0f;
                phase = side > 0f ? 0f : 0.2f;
                angle = 12f;
            }
            else if (n.Contains("Mid"))
            {
                speed = 1.55f;
                phase = side > 0f ? 1.1f : 1.35f;
                angle = 15f;
            }
            else
            {
                speed = 2.4f;
                phase = side > 0f ? 2.2f : 2.45f;
                angle = 10f;
            }

            wings.Add(new WingData
            {
                transform = t,
                baseLocalRotation = t.localRotation,
                speed = speed,
                phase = phase,
                angle = angle,
                sideSign = side
            });
        }
    }

    private void Update()
    {
        if (!initialized) return;

        timer += Time.deltaTime;

        float offsetY = baseHeightOffset + Mathf.Sin(timer * floatSpeed) * floatAmplitude;
        transform.localPosition = startLocalPosition + Vector3.up * offsetY;

        if (animateWings)
        {
            for (int i = 0; i < wings.Count; i++)
            {
                WingData w = wings[i];
                if (w.transform == null) continue;

                float wave = Mathf.Sin(timer * w.speed + w.phase);
                float yaw = wave * w.angle * w.sideSign;
                float roll = wave * (w.angle * 0.25f) * w.sideSign;

                Quaternion flap = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(roll, Vector3.forward);
                w.transform.localRotation = flap * w.baseLocalRotation;
            }
        }
    }
}

internal static class SeraphFloatRuntimeBootstrap
{
    private static bool registered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => registered = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (!registered)
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            registered = true;
        }
        AttachToAllSeraphs();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AttachToAllSeraphs();
    }

    private static void AttachToAllSeraphs()
    {
        Transform[] all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null) continue;

            if (t.name.StartsWith("angel_seraph2", StringComparison.OrdinalIgnoreCase) &&
                t.GetComponent<SeraphFloatAnimation>() == null)
            {
                t.gameObject.AddComponent<SeraphFloatAnimation>();
            }
        }
    }
}
