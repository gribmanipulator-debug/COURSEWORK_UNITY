//Зберігає всі предмети зібрані гравцем (максимум 6 видів)
//додає в інвентар, забирає з інвентарю, перевіряє чи достатньо предметів
//повертає список всіх предметів у інвентарі для UI
//чіпляється на Player
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class InventorySystem : MonoBehaviour
{
    [Serializable]
    public struct Slot
    {
        public ItemData item;
        public int amount;
    }

    [SerializeField, Range(1, 5)] private int slotCount = 4;
    [SerializeField] private string hubSceneName = "Hub";

    private Slot[] slots;

    public event Action OnInventoryChanged;
    public event Action OnSelectionChanged;

    public int SelectedIndex { get; private set; } = -1;

    private Slot[] Slots => slots ??= new Slot[slotCount];

    public int SlotCount => Slots.Length;

    public ItemData SelectedItem =>
        SelectedIndex >= 0 && SelectedIndex < Slots.Length ? Slots[SelectedIndex].item : null;

    public Slot GetSlot(int index) =>
        index >= 0 && index < Slots.Length ? Slots[index] : default;

    // ---------- Предмети ----------

    public int Count(ItemData item)
    {
        if (item == null) return 0;

        int total = 0;
        foreach (Slot s in Slots)
        {
            if (s.item == item) total += s.amount;
        }
        return total;
    }

    public bool HasItem(ItemData item, int amount = 1) => item != null && Count(item) >= amount;

    // false, якщо місця немає
    public bool AddItem(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0) return false;

        Slot[] s = Slots;

        if (item.isStackable)
        {
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i].item == item)
                {
                    s[i].amount += amount;
                    OnInventoryChanged?.Invoke();
                    return true;
                }
            }
        }

        for (int i = 0; i < s.Length; i++)
        {
            if (s[i].item == null)
            {
                s[i].item = item;
                s[i].amount = amount;
                OnInventoryChanged?.Invoke();
                return true;
            }
        }

        return false;
    }

    public bool RemoveItem(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0 || Count(item) < amount) return false;

        Slot[] s = Slots;
        for (int i = s.Length - 1; i >= 0 && amount > 0; i--)
        {
            if (s[i].item != item) continue;

            int take = Mathf.Min(amount, s[i].amount);
            s[i].amount -= take;
            amount -= take;

            if (s[i].amount <= 0) s[i] = default;
        }

        OnInventoryChanged?.Invoke();
        return true;
    }

    // ---------- Вибір ----------

    // Повторне натискання на вибраний слот ховає предмет
    public void SelectSlot(int index)
    {
        if (index < 0 || index >= Slots.Length) return;
        if (Slots[index].item == null) return;

        SetSelected(SelectedIndex == index ? -1 : index);
    }

    public void Deselect() => SetSelected(-1);

    // Колесо миші: наступний (+1) або попередній (-1) зайнятий слот
    public void Cycle(int direction)
    {
        int n = Slots.Length;
        int start = SelectedIndex >= 0 ? SelectedIndex : (direction > 0 ? -1 : 0);

        for (int step = 1; step <= n; step++)
        {
            int idx = ((start + direction * step) % n + n) % n;
            if (Slots[idx].item != null)
            {
                SetSelected(idx);
                return;
            }
        }
    }

    private void SetSelected(int index)
    {
        if (SelectedIndex == index) return;

        SelectedIndex = index;
        OnSelectionChanged?.Invoke();
    }

    // ---------- Викидання ----------

    public bool DropItem(ItemData item, Vector3 position, Vector3 velocity)
    {
        if (item == null || item.worldPrefab == null)
        {
            Debug.LogWarning("[Inventory] У предмета не заповнений World Prefab, викинути не можна.");
            return false;
        }

        if (!RemoveItem(item, 1)) return false;

        Quaternion rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        GameObject dropped = Instantiate(item.worldPrefab, position, rotation);
        dropped.SetActive(true);

        Scene hub = SceneManager.GetSceneByName(hubSceneName);
        if (hub.IsValid()) SceneManager.MoveGameObjectToScene(dropped, hub);

        if (dropped.TryGetComponent(out Rigidbody rb)) rb.linearVelocity = velocity;

        return true;
    }
}