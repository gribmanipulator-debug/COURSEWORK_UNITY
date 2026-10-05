//Зберігає всі предмети зібрані гравцем (максимум 6 видів)
//додає в інвентар, забирає з інвентарю, перевіряє чи достатньо предметів
//повертає список всіх предметів у інвентарі для UI
//чіпляється на Player
using System;
using System.Collections.Generic;
using UnityEngine;

public class InventorySystem : MonoBehaviour
{
    // Dictionary дає одразу і список предметів, і кількість кожного - зручно для stackable речей
    private readonly Dictionary<ItemData, int> items = new();

    // Подія, на яку підпишеться UI-дизайнерський скрипт, щоб перемалювати список інвентарю
    // при кожній зміні - так UI ніколи не "застаріє" і не потребує ручного виклику Refresh()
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
        if (!items.ContainsKey(item) || items[item] < amount)
        {
            return false; // недостатньо предметів - наприклад, гравець намагається використати бензин, якого нема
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
        return items.ContainsKey(item) && items[item] >= amount;
    }

    // UI-скрипт викличе цей метод, щоб дізнатись що намалювати
    public IReadOnlyDictionary<ItemData, int> GetAllItems() => items;
}