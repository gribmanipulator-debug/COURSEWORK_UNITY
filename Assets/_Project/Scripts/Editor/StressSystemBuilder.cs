#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;

public class StressSystemBuilder : EditorWindow
{
    private const string PROFILE_DIR = "Assets/_Project/Settings/";
    private const string PROFILE_PATH = PROFILE_DIR + "Stress_Volume_Profile.asset";

    [MenuItem("Tools/Налаштувати систему стресу та фільтр жаху (Setup Stress System & Filter)")]
    public static void SetupStressSystem()
    {
        // 1. Знаходимо гравця
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Player");

        if (player == null)
        {
            Debug.LogError("[StressSystemBuilder] Не знайдено об'єкт Player у сцені!");
            return;
        }

        // 2. Додаємо або налаштовуємо PlayerStress
        PlayerStress stress = player.GetComponent<PlayerStress>();
        if (stress == null) stress = player.AddComponent<PlayerStress>();

        // Камера та дефолтні налаштування тремору
        Camera cam = Camera.main;
        if (cam != null)
        {
            stress.cameraTransform = cam.transform;
        }
        stress.maxTremorAngle = 0.55f;
        stress.maxTremorOffset = 0.003f;
        stress.tremorFrequency = 18f;
        stress.panicBreathingAmount = 0.25f;
        stress.minVignette = 0.0f;
        stress.maxVignette = 0.88f;

        // 3. Створюємо профіль для ефекту стресу (якщо ще немає)
        if (!AssetDatabase.IsValidFolder("Assets/_Project/Settings"))
        {
            AssetDatabase.CreateFolder("Assets/_Project", "Settings");
        }

        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PROFILE_PATH);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();

            // Віньєтка (темніє в очах)
            Vignette vig = profile.Add<Vignette>(true);
            vig.intensity.overrideState = true;
            vig.intensity.value = 0.65f;
            vig.smoothness.overrideState = true;
            vig.smoothness.value = 0.5f;
            vig.color.overrideState = true;
            vig.color.value = Color.black;

            // Хроматична аберація (розпливаються контури при паніці)
            ChromaticAberration ca = profile.Add<ChromaticAberration>(true);
            ca.intensity.overrideState = true;
            ca.intensity.value = 0.75f;

            // Зернистість / Шум (мурашки в очах)
            FilmGrain grain = profile.Add<FilmGrain>(true);
            grain.intensity.overrideState = true;
            grain.intensity.value = 0.7f;
            grain.response.overrideState = true;
            grain.response.value = 0.8f;

            // Знебарвлення та затемнення (Color Adjustments)
            ColorAdjustments caAdj = profile.Add<ColorAdjustments>(true);
            caAdj.saturation.overrideState = true;
            caAdj.saturation.value = -35f;
            caAdj.postExposure.overrideState = true;
            caAdj.postExposure.value = -0.4f;

            AssetDatabase.CreateAsset(profile, PROFILE_PATH);
            AssetDatabase.SaveAssets();
            Debug.Log("<color=#4AF626>[StressSystemBuilder]</color> Створено новий профіль: " + PROFILE_PATH);
        }

        // 4. Створюємо об'єкт Stress_Volume у сцені
        GameObject volumeGo = GameObject.Find("Stress_Volume");
        if (volumeGo == null)
        {
            volumeGo = new GameObject("Stress_Volume");
        }

        Volume vol = volumeGo.GetComponent<Volume>();
        if (vol == null) vol = volumeGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 10f; // Вищий пріоритет за звичайний Global Volume
        vol.weight = 0f;    // За замовчуванням 0 (немає стресу)
        vol.sharedProfile = profile;

        stress.stressVolume = vol;

        EditorUtility.SetDirty(player);
        EditorUtility.SetDirty(volumeGo);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(player.scene);

        Debug.Log("<color=#4AF626>[StressSystemBuilder]</color> Систему стресу успішно налаштовано! Спробуйте порухати повзунок Current Stress під час Play Mode.");
    }
}
#endif
