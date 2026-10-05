//Менеджер станів - зберігає у якому стані повинні знаходитися об'єкти у інших сценах (наприклад чи зламаний вітряк)
//(ще не дороблено!!!)
//чіпляється на об'єкт в сцені Hub
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class LocationState
{
    public string locationId;
    public bool hasAnomaly;
    public bool needsRepair;
    public float timeSinceLastEvent;
}

public class GameStateManager : MonoBehaviour
{
    public static GameStateManager Instance { get; private set; }

    [SerializeField] private List<string> trackedLocationIds;

    private readonly Dictionary<string, LocationState> states = new();

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        foreach (string id in trackedLocationIds)
        {
            states[id] = new LocationState { locationId = id };
        }
    }

    private void Update()
    {
        foreach (LocationState state in states.Values)
        {
            state.timeSinceLastEvent += Time.deltaTime;

            if (!state.hasAnomaly && state.timeSinceLastEvent > 60f)
            {
                if (UnityEngine.Random.value < 0.02f) 
                {
                    state.hasAnomaly = true;
                    state.timeSinceLastEvent = 0f;
                }
            }
        }
    }

    public LocationState GetState(string locationId)
    {
        return states.TryGetValue(locationId, out LocationState state) ? state : null;
    }
}