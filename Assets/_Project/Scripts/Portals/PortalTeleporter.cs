//Телепортує гравця в нову сцену при переході крізь портал 
//чіпляється на PortalTeleporter з box колайдером всередині проходу порталу
using UnityEngine;

public class PortalTeleporter : MonoBehaviour
{
    [SerializeField] private string destinationSpawnAnchorId;

    [Tooltip("Заповнюється ТІЛЬКИ на дверях, що ВХОДЯТЬ у локацію (де поруч є PortalPreloader) - " +
             "щоб попередити його про телепортацію й не дати хибно вивантажити сцену одразу після входу")]
    [SerializeField] private PortalPreloader pairedPreloader;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        Transform targetSpawn = PortalRegistry.Get(destinationSpawnAnchorId);
        if (targetSpawn == null)
        {
            Debug.LogWarning($"Точку спавну '{destinationSpawnAnchorId}' не знайдено в реєстрі. Можливо сцена ще не встигла завантажитись.");
            return;
        }

        // Попереджаємо "свій" preloader ДО зміни позиції - щоб він встиг виставити прапорець
        pairedPreloader?.SuppressNextExit();

        // CharacterController треба вимкнути на момент різкої зміни позиції -
        // інакше Unity сприймає телепортацію як "застрягання в стіні" і не дає персонажу зрушити з місця
        CharacterController cc = other.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        other.transform.SetPositionAndRotation(targetSpawn.position, targetSpawn.rotation);

        if (cc != null) cc.enabled = true;

        // Якщо гравець щось несе - предмет їде разом з ним (CarrySystem.HandlePortalTeleport).
        // Викликаємо ПІСЛЯ зміни позиції гравця, щоб камера вже стояла на новому місці
        other.GetComponent<CarrySystem>()?.HandlePortalTeleport();
    }
}