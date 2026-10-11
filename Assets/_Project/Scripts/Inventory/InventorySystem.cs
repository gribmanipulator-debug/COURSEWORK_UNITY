//Зберігає всі предмети зібрані гравцем (максимум 6 видів)
//додає в інвентар, забирає з інвентарю, перевіряє чи достатньо предметів
//повертає список всіх предметів у інвентарі для UI
//чіпляється на Player
using System;
using System.Collections.Generic;
using UnityEngine;

public class InventorySystem : MonoBehaviour
{
    private readonly Dictionary<ItemData, int> items = new();

    // Подія на яку підпишеться UI-дизайнерський скрипт щоб перемалювати список інвентарю
    public event Action OnInventoryChanged;

    public void AddItem(ItemData item, int amount = 1)
    {
        if (item == null) return;

        if (items.ContainsKey(item))
        {
            items[item] += amount;
        }
        else
        {
            items[item] = amount;
        }

        OnInventoryChanged?.Invoke();
    }

    public bool RemoveItem(ItemData item, int amount = 1)
    {
        if (item == null) return false;
        if (!items.ContainsKey(item) || items[item] < amount)
        {
            return false; // недостатньо предметів
        }

        items[item] -= amount;
        if (items[item] <= 0)
        {
            items.Remove(item);
        }

        OnInventoryChanged?.Invoke();
        return true;
    }

    public bool HasItem(ItemData item, int amount = 1)
    {
        if (item == null) return false;
        return items.ContainsKey(item) && items[item] >= amount;
    }

    // UI-скрипт викличе цей метод, щоб дізнатись що намалювати
    public IReadOnlyDictionary<ItemData, int> GetAllItems() => items;
}