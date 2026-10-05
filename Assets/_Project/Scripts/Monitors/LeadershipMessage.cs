//Дозволяє створювати об'єкти повідомлення від керівництва через Create
using UnityEngine;

[CreateAssetMenu(fileName = "NewMessage", menuName = "Narrative/Leadership Message")]
public class LeadershipMessage : ScriptableObject
{
    [TextArea] public string subject;
    [TextArea(5, 15)] public string body;
    public string dateLabel; // просто текст типу "День 14"
}