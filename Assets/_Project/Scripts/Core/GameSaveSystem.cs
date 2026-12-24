using UnityEngine;

/// <summary>
/// Проста система збереження та завантаження прогресу гри через PlayerPrefs.
/// Зберігає номер зміни, рівень стресу та позицію/поворот гравця в Hub.
/// </summary>
public static class GameSaveSystem
{
    public const string KeyHasSave = "Saved_HasSave";
    public const string KeyShift = "Saved_Shift";
    public const string KeyStress = "Saved_Stress";
    public const string KeyPosX = "Saved_PlayerPosX";
    public const string KeyPosY = "Saved_PlayerPosY";
    public const string KeyPosZ = "Saved_PlayerPosZ";
    public const string KeyRotY = "Saved_PlayerRotY";
    public const string KeyHasPos = "Saved_HasPlayerPos";

    public static bool HasSave => PlayerPrefs.GetInt(KeyHasSave, 0) == 1;

    /// <summary>
    /// Зберігає поточний стан гри (зміна, стрес, позиція/поворот гравця).
    /// </summary>
    public static void SaveCurrentGame()
    {
        PlayerPrefs.SetInt(KeyHasSave, 1);

        if (ShiftManager.Instance != null)
        {
            PlayerPrefs.SetInt(KeyShift, Mathf.Max(1, ShiftManager.Instance.CurrentShift));
        }

        if (PlayerStress.Instance != null)
        {
            PlayerPrefs.SetFloat(KeyStress, Mathf.Clamp01(PlayerStress.Instance.currentStress));
        }

        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            Vector3 pos = player.transform.position;
            PlayerPrefs.SetFloat(KeyPosX, pos.x);
            PlayerPrefs.SetFloat(KeyPosY, pos.y);
            PlayerPrefs.SetFloat(KeyPosZ, pos.z);
            PlayerPrefs.SetFloat(KeyRotY, player.transform.eulerAngles.y);
            PlayerPrefs.SetInt(KeyHasPos, 1);
        }

        PlayerPrefs.Save();
        Debug.Log($"[GameSaveSystem] Гру збережено (Зміна {PlayerPrefs.GetInt(KeyShift, 1)}).");
    }

    /// <summary>
    /// Завантажує збережений прогрес у поточну сцену Hub.
    /// Повертає true, якщо збереження існувало та було застосовано.
    /// </summary>
    public static bool LoadIntoScene(bool restorePlayerPosition = true)
    {
        if (!HasSave) return false;

        int savedShift = Mathf.Max(1, PlayerPrefs.GetInt(KeyShift, 1));
        if (ShiftManager.Instance != null)
        {
            int maxShift = Mathf.Max(1, ShiftManager.Instance.ShiftCount);
            savedShift = Mathf.Clamp(savedShift, 1, maxShift);

            if (ShiftManager.Instance.CurrentShift != savedShift)
            {
                ShiftManager.Instance.BeginShift(savedShift);
            }
        }

        if (PlayerStress.Instance != null && PlayerPrefs.HasKey(KeyStress))
        {
            PlayerStress.Instance.SetStress(PlayerPrefs.GetFloat(KeyStress, 0f));
        }

        if (restorePlayerPosition && PlayerPrefs.GetInt(KeyHasPos, 0) == 1)
        {
            if (ShiftManager.Instance != null)
            {
                ShiftManager.Instance.CancelPlaceAtDesk();
            }

            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                Vector3 pos = new Vector3(
                    PlayerPrefs.GetFloat(KeyPosX, player.transform.position.x),
                    PlayerPrefs.GetFloat(KeyPosY, player.transform.position.y),
                    PlayerPrefs.GetFloat(KeyPosZ, player.transform.position.z));
                Quaternion rot = Quaternion.Euler(0f, PlayerPrefs.GetFloat(KeyRotY, player.transform.eulerAngles.y), 0f);

                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.SetPositionAndRotation(pos, rot);
                if (cc != null) cc.enabled = true;
            }
        }

        Debug.Log($"[GameSaveSystem] Завантажено збереження (Зміна {savedShift}).");
        return true;
    }

    public static void ClearSave()
    {
        PlayerPrefs.DeleteKey(KeyHasSave);
        PlayerPrefs.DeleteKey(KeyShift);
        PlayerPrefs.DeleteKey(KeyStress);
        PlayerPrefs.DeleteKey(KeyPosX);
        PlayerPrefs.DeleteKey(KeyPosY);
        PlayerPrefs.DeleteKey(KeyPosZ);
        PlayerPrefs.DeleteKey(KeyRotY);
        PlayerPrefs.DeleteKey(KeyHasPos);
        PlayerPrefs.Save();
    }
}
