//Дає можливісь створювати події через Create в Project без коду
using UnityEngine;

[CreateAssetMenu(fileName = "NewEvent", menuName = "Events/Game Event")]
public class GameEventDefinition : ScriptableObject
{
    public string eventId;
    public string locationId;

    [Header("Темп")]
    [Tooltip("Мінімальний і максимальний час (сек) до наступного разу цієї події")]
    public float minInterval = 120f;
    public float maxInterval = 300f;

    [Header("Попередження")]
    [Tooltip("Скільки триває фаза попередження до того, як подія реально станеться")]
    public float warningDuration = 15f;

    [Header("Час на реакцію")]
    [Tooltip("Скільки є часу на виправлення ПІСЛЯ того, як подія почалась")]
    public float resolutionWindow = 180f;
}