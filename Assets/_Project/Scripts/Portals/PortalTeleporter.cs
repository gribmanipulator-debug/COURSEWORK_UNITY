//“елепортуЇ гравц€ в нову сцену при переход≥ кр≥зь портал 
//ч≥пл€Їтьс€ на PortalTeleporter з box колайдером всередин≥ проходу порталу
using UnityEngine;

public class PortalTeleporter : MonoBehaviour
{
    [SerializeField] private string destinationSpawnAnchorId;

    [Tooltip("«аповнюЇтьс€ “≤Ћ№ » на двер€х, що ¬’ќƒя“№ у локац≥ю (де поруч Ї PortalPreloader) - " +
             "щоб попередити його про телепортац≥ю й не дати хибно вивантажити сцену одразу п≥сл€ входу")]
    [SerializeField] private PortalPreloader pairedPreloader;

    [SerializeField] private float cooldown = 0.5f;

    private static float lastTeleportTime = -100f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => lastTeleportTime = -100f;
    private void OnTriggerEnter(Collider other) => TryTeleport(other);
    private void OnTriggerStay(Collider other) => TryTeleport(other);

    [SerializeField] private AtmospherePreset atmosphereOnArrival;
    public bool Locked { get; set; }
    private void TryTeleport(Collider other)
    {
        if (Locked) return;
        if (!other.CompareTag("Player")) return;
        if (Time.time - lastTeleportTime < cooldown) return;

        Transform targetSpawn = PortalRegistry.Get(destinationSpawnAnchorId);
        if (targetSpawn == null) return; // сцена ще вантажитьс€, спробуЇмо наступного кадру

        lastTeleportTime = Time.time;
        pairedPreloader?.SuppressNextExit();

        CharacterController cc = other.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        other.transform.SetPositionAndRotation(targetSpawn.position, targetSpawn.rotation);

        if (cc != null) cc.enabled = true;

        if (AtmosphereController.Instance != null)
        {
            if (atmosphereOnArrival != null) AtmosphereController.Instance.Set(atmosphereOnArrival);
            else AtmosphereController.Instance.SetHub();
        }

        other.GetComponent<CarrySystem>()?.HandlePortalTeleport();
    }
}