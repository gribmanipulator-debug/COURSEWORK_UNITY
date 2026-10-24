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
    [Tooltip("Префаб предмета в світі: потрібні колайдер, Rigidbody і PickupInteractable")]
    public GameObject worldPrefab;

    [Header("У руці")]
    [Tooltip("Корінь, Pose (порожній, задає позицію й поворот), Model. Лише модель, без колайдерів і скриптів")]
    public GameObject heldPrefab;

}