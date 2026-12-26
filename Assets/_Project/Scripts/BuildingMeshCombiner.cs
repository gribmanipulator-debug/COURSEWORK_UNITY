// Об’єднання статичних сіток.
using UnityEngine;
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
#endif

[DisallowMultipleComponent]
[AddComponentMenu("")]
// Компонент зберігає посилання на оригінальні рендерери для відновлення.
public sealed class BuildingMeshCombiner : MonoBehaviour
{
    [HideInInspector] public MeshRenderer[] originalRenderers;
}

// Команди меню доступні в редакторі. Під час гри об’єднання не виконується.
#if UNITY_EDITOR
internal static class BuildingMeshCombinerEditor
{
    private const string Menu = "Tools/Building Optimizer/";
    private const string AssetFolder = "Assets/GeneratedBuildingMeshes";
    private const string CombinedName = "__CombinedBuilding";
    private const float ChunkSize = 12f; // Розмір ділянки на площині XZ в одиницях світу.
    private const StaticEditorFlags RenderFlags = StaticEditorFlags.OccluderStatic |
        StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI |
        StaticEditorFlags.ReflectionProbeStatic;

    private sealed class Group
    {
        public MeshRenderer example;
        public Material material;
        public StaticEditorFlags flags;
        public readonly List<CombineInstance> pieces = new List<CombineInstance>();
        public long indexCount;
        public Mesh result;
    }

    // Два режими групування за простором — по ділянках або для всього вибраного об’єкта.
    [MenuItem(Menu + "Combine by chunks (12m)")]
    private static void CombineChunks() { CombineSelection(false); }

    [MenuItem(Menu + "Combine whole building")]
    private static void CombineWhole() { CombineSelection(true); }

    // Знову вмикаємо оригінали та прибираємо об’єднаний контейнер зі сцени.
    [MenuItem(Menu + "Restore originals")]
    private static void RestoreSelection()
    {
        GameObject root = GetRoot();
        if (!root) return;
        var marker = FindMarker(root);
        if (!marker)
        {
            EditorUtility.DisplayDialog("Building Optimizer", "No combined building found. Select the original building root.", "OK");
            return;
        }
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Restore building meshes");
        foreach (var r in marker.originalRenderers ?? Array.Empty<MeshRenderer>())
        {
            if (!r) continue;
            Undo.RecordObject(r, "Restore renderer");
            r.enabled = true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }
        Undo.DestroyObjectImmediate(marker.gameObject);
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("Building Optimizer: original renderers restored. Generated mesh assets are retained for Undo.", root);
    }

    // Дозволяємо обробку одного об’єкта сцени поза режимом гри.
    private static GameObject GetRoot()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Selection.gameObjects.Length != 1 ||
            !Selection.activeGameObject || EditorUtility.IsPersistent(Selection.activeGameObject) ||
            !Selection.activeGameObject.scene.IsValid() || PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            EditorUtility.DisplayDialog("Building Optimizer", "Exit Play and Prefab Mode, then select exactly one building in the scene Hierarchy.", "OK");
            return null;
        }
        return Selection.activeGameObject;
    }

    private static BuildingMeshCombiner FindMarker(GameObject root)
    {
        foreach (Transform child in root.transform)
        {
            var marker = child.GetComponent<BuildingMeshCombiner>();
            if (marker) return marker;
        }
        return null;
    }

    // Пропускаємо гілки з анімацією, фізикою, LOD чи додатковими скриптами.
    private static bool HasSpecialAncestor(Transform t, Transform root)
    {
        for (; t != null; t = t.parent)
        {
            if (t.GetComponent<Animator>() || t.GetComponent<Animation>() ||
                t.GetComponent<Rigidbody>() || t.GetComponent<LODGroup>() ||
                t.GetComponents<MonoBehaviour>().Any(b => b != null && !(b is BuildingMeshCombiner)))
                return true;
            if (t == root) break;
        }
        return false;
    }

    private static bool ValidLightmap(int index) { return index >= 0 && index < 65534; }

    private static void CombineSelection(bool whole)
    {
        GameObject root = GetRoot();
        if (!root) return;
        if (root.GetComponentInChildren<BuildingMeshCombiner>(true) || root.GetComponentInParent<BuildingMeshCombiner>())
        {
            EditorUtility.DisplayDialog("Building Optimizer", "Restore the existing combined meshes first. Do not combine overlapping selections.", "OK");
            return;
        }
        if (root.transform.Find(CombinedName))
        {
            EditorUtility.DisplayDialog("Building Optimizer", "An object named " + CombinedName + " already exists under this building.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Building Optimizer",
            "Combine static architectural renderers of '" + root.name + "'?\n\n" +
            "Only MeshRenderers marked Batching Static are eligible. Keep doors and moving objects non-static. " +
            "Original renderers will be disabled, not deleted. Colliders and scripts are not modified.",
            "Combine", "Cancel")) return;

        // Ключ словника відокремлює частини з різними матеріалами та параметрами рендерингу.
        var groups = new Dictionary<(Vector2Int, Material, int, uint, ShadowCastingMode, bool,
            LightProbeUsage, ReflectionProbeUsage, Transform, MotionVectorGenerationMode,
            int, int, bool, StaticEditorFlags), Group>();
        var originals = new List<MeshRenderer>();
        int skipped = 0;
        Matrix4x4 worldToRoot = root.transform.worldToLocalMatrix;
        string assetPath = null;
        int undoGroup = -1;
        try
        {
            var renderers = root.GetComponentsInChildren<MeshRenderer>(false);
            foreach (var r in renderers)
            {
                if (!r.enabled) continue;
                var filter = r.GetComponent<MeshFilter>();
                var mesh = filter ? filter.sharedMesh : null;
                var mats = r.sharedMaterials;
                var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                // Переводимо вершини кожної деталі в спільні координати кореневого об’єкта.
                var matrix = worldToRoot * r.transform.localToWorldMatrix;

                // Відбираємо сумісні сітки з прапорцем Batching Static.
                if (!mesh || mesh.vertexCount == 0 || mesh.subMeshCount == 0 ||
                    (flags & StaticEditorFlags.BatchingStatic) == 0 ||
                    mats.Length != mesh.subMeshCount || mats.Any(m => !m || m.renderQueue > 2500) ||
                    matrix.determinant <= 0f || r.forceRenderingOff || r.HasPropertyBlock() ||
                    r.additionalVertexStreams || r.lightProbeUsage == LightProbeUsage.UseProxyVolume ||
                    ValidLightmap(r.lightmapIndex) || ValidLightmap(r.realtimeLightmapIndex) ||
                    HasSpecialAncestor(r.transform, root.transform))
                {
                    skipped++;
                    continue;
                }
                bool supported = true;
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    if (mesh.GetTopology(i) != MeshTopology.Triangles || mesh.GetIndexCount(i) == 0)
                    { supported = false; break; }
                }
                if (!supported) { skipped++; continue; }

                Vector3 p = r.bounds.center - root.transform.position;
                // У режимі ділянок визначаємо комірку 12 × 12 за центром меж рендерера.
                Vector2Int chunk = whole ? Vector2Int.zero : new Vector2Int(
                    Mathf.FloorToInt(p.x / ChunkSize), Mathf.FloorToInt(p.z / ChunkSize));
                flags &= RenderFlags;
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    var key = (chunk, mats[i], r.gameObject.layer, r.renderingLayerMask,
                        r.shadowCastingMode, r.receiveShadows, r.lightProbeUsage,
                        r.reflectionProbeUsage, r.probeAnchor, r.motionVectorGenerationMode,
                        r.sortingLayerID, r.sortingOrder, r.allowOcclusionWhenDynamic, flags);
                    if (!groups.TryGetValue(key, out var group))
                    {
                        group = new Group { example = r, material = mats[i], flags = flags };
                        groups.Add(key, group);
                    }
                    group.pieces.Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = matrix });
                    group.indexCount += mesh.GetIndexCount(i);
                }
                originals.Add(r);
            }
            // Скасовуємо об’єднання, якщо кількість рендерерів не зменшиться.
            if (originals.Count == 0 || groups.Count >= originals.Count)
            {
                EditorUtility.DisplayDialog("Building Optimizer",
                    "No useful reduction found. Eligible renderers: " + originals.Count +
                    ", resulting groups: " + groups.Count + ", skipped: " + skipped +
                    ". Check Batching Static, material slots and scripted branches.", "OK");
                return;
            }

            int n = 0;
            foreach (var g in groups.Values)
            {
                EditorUtility.DisplayProgressBar("Building Optimizer", "Combining meshes...", (float)n / groups.Count);
                g.result = new Mesh { name = "Combined_" + (++n).ToString("D3"), indexFormat = IndexFormat.UInt32 };
                // Складаємо сітку групи й перевіряємо, чи збереглася кількість індексів.
                g.result.CombineMeshes(g.pieces.ToArray(), true, true, false);
                g.result.RecalculateBounds();
                if (g.result.vertexCount == 0 || g.result.subMeshCount != 1 ||
                    (long)g.result.GetIndexCount(0) != g.indexCount)
                    throw new InvalidOperationException("Combined geometry failed validation. Check source mesh readability and the Console.");
            }

            // Зберігаємо створені сітки в окремому ресурсі проєкту.
            if (!AssetDatabase.IsValidFolder(AssetFolder)) AssetDatabase.CreateFolder("Assets", "GeneratedBuildingMeshes");
            string safeName = new string(root.name.Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_').ToArray());
            assetPath = AssetDatabase.GenerateUniqueAssetPath(AssetFolder + "/" + safeName + ".asset");
            bool first = true;
            foreach (var g in groups.Values)
            {
                if (first) { AssetDatabase.CreateAsset(g.result, assetPath); first = false; }
                else AssetDatabase.AddObjectToAsset(g.result, assetPath);
            }
            AssetDatabase.SaveAssets();

            Undo.IncrementCurrentGroup();
            undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Combine building meshes");
            var container = new GameObject(CombinedName);
            Undo.RegisterCreatedObjectUndo(container, "Create combined building");
            Undo.SetTransformParent(container.transform, root.transform, "Parent combined building");
            Undo.RecordObject(container.transform, "Reset local transform");
            container.transform.localPosition = Vector3.zero;
            container.transform.localRotation = Quaternion.identity;
            container.transform.localScale = Vector3.one;
            var marker = Undo.AddComponent<BuildingMeshCombiner>(container);

            // Для кожної групи створюємо об’єкт із потрібним матеріалом і налаштуваннями.
            foreach (var g in groups.Values)
            {
                var source = g.example;
                var child = new GameObject(g.result.name + "_" + g.material.name);
                Undo.RegisterCreatedObjectUndo(child, "Create combined mesh object");
                Undo.SetTransformParent(child.transform, container.transform, "Parent combined mesh object");
                Undo.RecordObject(child.transform, "Reset local transform");
                child.transform.localPosition = Vector3.zero;
                child.transform.localRotation = Quaternion.identity;
                child.transform.localScale = Vector3.one;
                child.layer = source.gameObject.layer;
                var mf = Undo.AddComponent<MeshFilter>(child);
                var mr = Undo.AddComponent<MeshRenderer>(child);
                Undo.RecordObject(mf, "Assign combined mesh");
                mf.sharedMesh = g.result;
                Undo.RecordObject(mr, "Assign renderer settings");
                mr.sharedMaterial = g.material;
                mr.renderingLayerMask = source.renderingLayerMask;
                mr.shadowCastingMode = source.shadowCastingMode;
                mr.receiveShadows = source.receiveShadows;
                mr.lightProbeUsage = source.lightProbeUsage;
                mr.reflectionProbeUsage = source.reflectionProbeUsage;
                mr.probeAnchor = source.probeAnchor;
                mr.motionVectorGenerationMode = source.motionVectorGenerationMode;
                mr.sortingLayerID = source.sortingLayerID;
                mr.sortingOrder = source.sortingOrder;
                mr.allowOcclusionWhenDynamic = source.allowOcclusionWhenDynamic;
                GameObjectUtility.SetStaticEditorFlags(child, g.flags);
            }
            Undo.RecordObject(marker, "Store original renderers");
            // Зберігаємо посилання та вимикаємо лише відображення оригіналів.
            marker.originalRenderers = originals.ToArray();
            foreach (var r in originals)
            {
                Undo.RecordObject(r, "Disable original renderer");
                r.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
            Debug.Log("Building Optimizer: " + originals.Count + " original renderers -> " + groups.Count +
                " combined renderers. Skipped: " + skipped + ". Mesh asset: " + assetPath, root);
            EditorUtility.DisplayDialog("Building Optimizer", originals.Count + " renderers -> " + groups.Count +
                " combined renderers\nSkipped: " + skipped + " (left unchanged).\n\nSave scene and rebake occlusion data before testing.", "OK");
        }
        // У разі помилки скасовуємо зміни та прибираємо незавершені ресурси.
        catch (Exception ex)
        {
            if (undoGroup >= 0) Undo.RevertAllDownToGroup(undoGroup);
            foreach (var g in groups.Values)
                if (g.result && !AssetDatabase.Contains(g.result)) UnityEngine.Object.DestroyImmediate(g.result);
            if (!string.IsNullOrEmpty(assetPath)) AssetDatabase.DeleteAsset(assetPath);
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("Building Optimizer", "Combination failed. Original renderers should be unchanged. See Console.\n" + ex.Message, "OK");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }
}
#endif
