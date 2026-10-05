//Дозволяє створювати предмети в Create в Project window, через ПКМ без коду
using UnityEngine;

[CreateAssetMenu(fileName = "NewItem", menuName = "Inventory/Item")]
public class ItemData : ScriptableObject
{
    [Header("Основна інформація")]
    public string itemName;
    [TextArea] public string description;
    public Sprite icon;

    [Header("Поведінка")]
    public bool isStackable = true;

    [Header("Для викидання назад у світ")]
    public GameObject worldPrefab;
}