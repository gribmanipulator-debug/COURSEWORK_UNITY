using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class NotebookCodesUI : MonoBehaviour
{
    [Tooltip("Панель блокнота (Image зі спрайтом листка) на Canvas")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text text;

    [Header("Предмет блокнот")]
    [Tooltip("InventorySystem з об'єкта Player")]
    [SerializeField] private InventorySystem inventory;
    [Tooltip("Асет ItemData блокнота")]
    [SerializeField] private ItemData notebookItem;

    [Header("Які двері показувати (порядок = порядок рядків)")]
    [SerializeField] private string[] doorIds = { "Dreamcore", "Windmills", "Street" };
    [SerializeField] private string[] titles = { "ДРІМКОР", "ВІТРЯКИ", "МІСТО" };

    [Header("Поведінка")]
    [Tooltip("Скільки секунд блокнот сам тримається відкритим після нового запису. 0 = не відкриватись")]
    [SerializeField] private float showOnRevealSeconds = 4f;

    [Header("Звук запису (необов'язково)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip writeClip;

    private static readonly List<NotebookCodesUI> Instances = new List<NotebookCodesUI>();
    private static int lastTabFrame = -1;

    private Coroutine autoHide;
    private bool hooked;

    private bool HasNotebook => inventory != null && inventory.HasItem(notebookItem);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instances.Clear();
        lastTabFrame = -1;
    }

    private void Awake()
    {
        if (panel != null) panel.SetActive(false);

        if (inventory == null || notebookItem == null)
            Debug.LogError("[Notebook] Не призначено Inventory або Notebook Item.", this);
    }

    private void OnEnable()
    {
        if (!Instances.Contains(this)) Instances.Add(this);
        if (inventory != null) inventory.OnInventoryChanged += HandleInventoryChanged;
        Hook();
    }

    private void OnDisable()
    {
        Instances.Remove(this);
        if (inventory != null) inventory.OnInventoryChanged -= HandleInventoryChanged;

        if (hooked && DoorCodeManager.Instance != null)
            DoorCodeManager.Instance.OnCodeRevealed -= HandleRevealed;
        hooked = false;
    }

    private void Start()
    {
        //Hook();
        Refresh();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
        {
            if (lastTabFrame == Time.frameCount) return;
            lastTabFrame = Time.frameCount;
            HandleTabCycle();
        }
    }

    private int GetInventorySlotIndex()
    {
        if (inventory == null || notebookItem == null) return -1;
        for (int i = 0; i < inventory.SlotCount; i++)
        {
            if (inventory.GetSlot(i).item == notebookItem) return i;
        }
        return -1;
    }

    private static List<(NotebookCodesUI ui, int slot)> GetSortedAvailable()
    {
        var available = new List<(NotebookCodesUI ui, int slot)>();
        for (int i = 0; i < Instances.Count; i++)
        {
            NotebookCodesUI ui = Instances[i];
            if (ui == null || ui.panel == null) continue;

            int slot = ui.GetInventorySlotIndex();
            if (slot >= 0) available.Add((ui, slot));
        }

        available.Sort((a, b) =>
        {
            int cmp = a.slot.CompareTo(b.slot);
            return cmp != 0 ? cmp : a.ui.GetInstanceID().CompareTo(b.ui.GetInstanceID());
        });

        return available;
    }

    public static string GetTabHintText()
    {
        List<(NotebookCodesUI ui, int slot)> available = GetSortedAvailable();
        if (available.Count == 0) return null;

        int openIdx = -1;
        for (int i = 0; i < available.Count; i++)
        {
            if (available[i].ui.panel.activeSelf)
            {
                openIdx = i;
                break;
            }
        }

        int nextIdx = openIdx + 1;
        if (nextIdx < available.Count)
        {
            ItemData item = available[nextIdx].ui.notebookItem;
            string name = item != null && !string.IsNullOrWhiteSpace(item.itemName)
                ? item.itemName
                : "панель";
            return $"[Tab] Відкрити {name}";
        }

        return "[Tab] Закрити";
    }

    private static void HandleTabCycle()
    {
        List<(NotebookCodesUI ui, int slot)> available = GetSortedAvailable();

        int openIdx = -1;
        for (int i = 0; i < available.Count; i++)
        {
            if (available[i].ui.panel.activeSelf)
            {
                openIdx = i;
                break;
            }
        }

        for (int i = 0; i < Instances.Count; i++)
        {
            NotebookCodesUI ui = Instances[i];
            if (ui == null || ui.panel == null) continue;
            ui.CancelAutoHide();
            ui.panel.SetActive(false);
        }

        int nextIdx = openIdx + 1;
        if (nextIdx >= 0 && nextIdx < available.Count)
        {
            NotebookCodesUI target = available[nextIdx].ui;
            target.panel.SetActive(true);
            target.Refresh();
        }
    }

    private void Hook()
    {
        if (hooked || DoorCodeManager.Instance == null) return;
        DoorCodeManager.Instance.OnCodeRevealed += HandleRevealed;
        hooked = true;
    }

    // Якщо блокнот викинули, панель закривається
    private void HandleInventoryChanged()
    {
        if (HasNotebook || panel == null) return;

        CancelAutoHide();
        panel.SetActive(false);
    }

    private void HandleRevealed(string doorId)
    {
        Refresh();

        // Без блокнота або без текстового поля (наприклад, таблиця ASCII) не показуємо панель і не граємо звук
        if (!HasNotebook || text == null) return;

        if (audioSource != null && writeClip != null) audioSource.PlayOneShot(writeClip);

        if (panel != null && showOnRevealSeconds > 0f)
        {
            CancelAutoHide();
            panel.SetActive(true);
            autoHide = StartCoroutine(HideAfter(showOnRevealSeconds));
        }
    }

    private IEnumerator HideAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        if (panel != null) panel.SetActive(false);
        autoHide = null;
    }

    private void CancelAutoHide()
    {
        if (autoHide == null) return;
        StopCoroutine(autoHide);
        autoHide = null;
    }

    public void Refresh()
    {
        if (text == null) return;

        var sb = new StringBuilder();
        sb.AppendLine("ЗАПИСНИК ОПЕРАТОРА");
        sb.AppendLine();

        bool any = false;
        DoorCodeManager codes = DoorCodeManager.Instance;

        if (codes != null && doorIds != null)
        {
            for (int i = 0; i < doorIds.Length; i++)
            {
                if (!codes.TryGetRevealedCode(doorIds[i], out string code)) continue;

                any = true;
                string title = titles != null && i < titles.Length ? titles[i] : doorIds[i];
                sb.AppendLine($"{title}:  {string.Join("  ", code.ToCharArray())}");
            }
        }

        text.text = sb.ToString();
    }
}