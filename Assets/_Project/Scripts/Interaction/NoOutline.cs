using UnityEngine;

/// <summary>
/// Маркерний компонент. Будь-який Renderer на цьому об'єкті або його нащадках
/// ігнорується скриптом ItemOutline і ніколи не отримує виділення контуром (наприклад, скло екрана монітора).
/// </summary>
[DisallowMultipleComponent]
public class NoOutline : MonoBehaviour
{
}
