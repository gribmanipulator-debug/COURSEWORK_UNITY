using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Блокнот оператора: показує пароли дверей, які гравець уже розшифрував.
// Відкривається клавішею Tab і сам спливає на кілька секунд, коли записано новий пароль.
// Клавіша читається напряму з Keyboard.current, окремої дії в Input Actions не потрібно.
public class NotebookCodesUI : MonoBehaviour
{
    [Tooltip("Панель блокнота (Image зі спрайтом листка) на Canvas")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text text;

    [Header("Які двері показувати (порядок = порядок рядків)")]
    [SerializeField] private string[] doorIds = { "Dreamcore", "Windmills", "Street", "Secret" };
    [SerializeField] private string[] titles = { "ДРІМКОР", "ВІТРЯКИ", "МІСТО", "СЕКРЕТНА" };

    [Header("Поведінка")]
    [Tooltip("Скільки секунд блокнот сам тримається відкритим після нового запису. 0 = не відкриватись")]
    [SerializeField] private float showOnRevealSeconds = 4f;

    [Header("Звук запису (необов'язково)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip writeClip;

    private Coroutine autoHide;
    private bool hooked;

    private void Awake()
    {
        if (panel != null) panel.SetActive(false);
    }

    private void OnEnable() => Hook();

    private void OnDisable()
    {
        if (hooked && DoorCodeManager.Instance != null)
            DoorCodeManager.Instance.OnCodeRevealed -= HandleRevealed;
        hooked = false;
    }

    private void Start()
    {
        Hook();
        Refresh();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame) Toggle();
    }

    // DoorCodeManager може з'явитись пізніше за OnEnable, тому підписка ліниво
    private void Hook()
    {
        if (hooked || DoorCodeManager.Instance == null) return;
        DoorCodeManager.Instance.OnCodeRevealed += HandleRevealed;
        hooked = true;
    }

    private void Toggle()
    {
        if (panel == null) return;

        CancelAutoHide();
        panel.SetActive(!panel.activeSelf);
        if (panel.activeSelf) Refresh();
    }

    private void HandleRevealed(string doorId)
    {
        Refresh();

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

    // Можна викликати й ззовні, якщо у вас уже є свій блокнот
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

        if (!any) sb.AppendLine("...");

        text.text = sb.ToString();
    }
}