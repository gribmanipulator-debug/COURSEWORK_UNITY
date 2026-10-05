//Панель повідомлень від керівництва UI
using UnityEngine;
using TMPro;

public class MessagesPanel : MonoBehaviour
{
    [SerializeField] private LeadershipMessage[] messages;
    [SerializeField] private TextMeshProUGUI subjectText;
    [SerializeField] private TextMeshProUGUI bodyText;
    [SerializeField] private TextMeshProUGUI dateText;

    private int currentIndex;

    private void OnEnable()
    {
        currentIndex = 0;
        ShowCurrent();
    }

    private void ShowCurrent()
    {
        if (messages.Length == 0) return;

        LeadershipMessage msg = messages[currentIndex];
        subjectText.text = msg.subject;
        bodyText.text = msg.body;
        dateText.text = msg.dateLabel;
    }

    public void NextMessage()
    {
        currentIndex = Mathf.Min(currentIndex + 1, messages.Length - 1);
        ShowCurrent();
    }

    public void PreviousMessage()
    {
        currentIndex = Mathf.Max(currentIndex - 1, 0);
        ShowCurrent();
    }
}