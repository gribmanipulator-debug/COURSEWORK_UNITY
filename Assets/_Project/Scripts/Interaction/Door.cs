//Звичайні двері що відкриваються натисканням Е
using UnityEngine;

public class Door : MonoBehaviour
{
    [SerializeField] private bool isOpen = false;
    [SerializeField] private float openAngle = 90f;
    [SerializeField] private float animSpeed = 2f;

    [Header("Замок")]
    [SerializeField] private bool isLocked = false; // майбутній код-замок (Крок 9) виставлятиме false після вводу пароля

    private Quaternion closedRotation;
    private Quaternion openRotation;

    public bool IsLocked => isLocked;
    public bool IsOpen => isOpen;

    private void Start()
    {
        closedRotation = transform.rotation;
        openRotation = closedRotation * Quaternion.Euler(0, openAngle, 0);
    }

    private void Update()
    {
        Quaternion target = isOpen ? openRotation : closedRotation;
        transform.rotation = Quaternion.Slerp(transform.rotation, target, Time.deltaTime * animSpeed);
    }

    public void Toggle()
    {
        if (isLocked) return; // замкнені двері не відкриваються поки не введений код
        isOpen = !isOpen;
    }

    public void Unlock()
    {
        isLocked = false;
    }
}