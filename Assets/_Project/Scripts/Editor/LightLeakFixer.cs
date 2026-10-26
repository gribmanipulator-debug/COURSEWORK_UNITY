#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;

public class LightLeakFixer : EditorWindow
{
    [MenuItem("Tools/Виправити просвічування світла крізь стіни (Fix Light Leaking)")]
    public static void FixLightLeaking()
    {
        int wallsUpdated = 0;
        int lightsUpdated = 0;

        // 1. Налаштовуємо Two-Sided Shadows на всіх стінах та мешах оточення у відкритій сцені
        MeshRenderer[] renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
        foreach (var mr in renderers)
        {
            if (mr == null) continue;

            // Пропускаємо UI, гравця, предмети
            if (mr.GetComponentInParent<PlayerMovement>() != null) continue;
            if (mr.GetComponentInParent<InventorySystem>() != null) continue;
            if (mr.GetComponentInParent<PickupInteractable>() != null) continue;

            // Корпус самого світильника не повинен відкидати тінь на власну стелю (інакше над лампою з'являється чорна восьмикутна пляма)
            string objName = mr.gameObject.name.ToLower();
            Transform parent = mr.transform.parent;
            string parentName = parent != null ? parent.name.ToLower() : "";
            if (objName.Contains("lamp") || parentName.Contains("lamp"))
            {
                if (mr.shadowCastingMode != ShadowCastingMode.Off)
                {
                    Undo.RecordObject(mr, "Disable Lamp Housing Shadow");
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
                continue;
            }

            // Для всіх мешів оточення (стіни, підлога, стеля, куби) вмикаємо Two Sided Shadows
            if (mr.shadowCastingMode != ShadowCastingMode.TwoSided)
            {
                Undo.RecordObject(mr, "Set Two Sided Shadows");
                mr.shadowCastingMode = ShadowCastingMode.TwoSided;
                wallsUpdated++;
            }
        }

        // 2. Вмикаємо тіні та налаштовуємо всі джерела світла у сцені проти просвічування стін
        Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        foreach (var l in lights)
        {
            if (l == null) continue;

            if (l.type == LightType.Point || l.type == LightType.Spot)
            {
                Undo.RecordObject(l, "Fix Light Shadows and Bias");

                // Головне: обов'язково вмикаємо м'які тіні (без них світло проходить крізь будь-які стіни!)
                l.shadows = LightShadows.Soft;

                // Оптимальні налаштування для чіткого відсікання світла стінами:
                l.shadowBias = 0.015f;
                l.shadowNormalBias = 0.1f;
                l.shadowNearPlane = 0.05f;

                // Якщо це Point Light з надмірним радіусом (> 5м), обмежуємо до реалістичного
                if (l.type == LightType.Point && l.range > 5f)
                {
                    l.range = 4.5f;
                }

                // Видаляємо оверрайд No Shadows з префабу у сцені, якщо такий був
                PrefabUtility.RecordPrefabInstancePropertyModifications(l);

                lightsUpdated++;
            }
        }

        // 3. Оптимізуємо префаб Lamp.prefab
        string lampPrefabPath = "Assets/_Project/Prefabs/Lamp.prefab";
        GameObject lampPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(lampPrefabPath);
        if (lampPrefab != null)
        {
            // Вимикаємо відкидання тіней на мешах самого світильника (щоб не було чорної плями на стелі)
            MeshRenderer[] lampRenderers = lampPrefab.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var r in lampRenderers)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
            }

            Light lampLight = lampPrefab.GetComponentInChildren<Light>();
            if (lampLight != null)
            {
                lampLight.shadows = LightShadows.Soft;
                lampLight.shadowBias = 0.015f;
                lampLight.shadowNormalBias = 0.1f;
                lampLight.shadowNearPlane = 0.05f;
                lampLight.range = 4.5f;
            }
            EditorUtility.SetDirty(lampPrefab);
            AssetDatabase.SaveAssets();
            Debug.Log("<color=#4AF626>[LightLeakFixer]</color> Префаб Lamp.prefab успішно оновлено!");
        }

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
            UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());

        Debug.Log($"<color=#4AF626>[LightLeakFixer]</color> Готово! Оновлено стін (Two Sided Shadows): {wallsUpdated}, джерел світла (Soft Shadows): {lightsUpdated}.");
    }
}
#endif
