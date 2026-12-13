using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// One-click Editor optimization tools for Zenith open-world stages:
/// - Strips redundant MeshColliders on decorative foliage & unreachable outer mountain props
/// - Disables expensive shadow-casting on tiny ground grass/flowers/pebbles & high outer ridges
/// - Marks static architecture/props for Static Batching & Occlusion Culling
/// - Configures enemy SkinnedMeshRenderers & Animators for offscreen culling
/// - Compresses & caps oversized MapAssets textures to 1024 with mipmaps
/// </summary>
public static class ZenithSceneOptimizerTool
{
    private const float OuterMountainHeightY = 30f;

    [MenuItem("Tools/Zenith/Performance/1. Optimize Current Scene (Colliders, Shadows, Static)")]
    public static void OptimizeCurrentScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid())
        {
            Debug.LogWarning("[ZenithOptimizer] No active scene loaded.");
            return;
        }

        int disabledColliders = 0;
        int disabledShadows = 0;
        int markedStatic = 0;
        int tunedEnemies = 0;

        // 1. Strip redundant MeshColliders on small decorative foliage & unreachable high mountain props
        var meshColliders = Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < meshColliders.Length; i++)
        {
            MeshCollider mc = meshColliders[i];
            if (mc == null || !mc.enabled) continue;
            if (IsProtectedGameplayObject(mc.transform)) continue;
            if (IsWalkableSurface(mc.gameObject.name)) continue;

            bool isSmallFoliage = IsSmallDecorativeName(mc.gameObject.name);
            bool isHighOuterProp = mc.bounds.min.y >= OuterMountainHeightY && IsFoliageOrRockName(mc.gameObject.name);

            if (isSmallFoliage || isHighOuterProp)
            {
                Undo.RecordObject(mc, "Disable Redundant MeshCollider");
                mc.enabled = false;
                disabledColliders++;
            }
        }

        // 2. Disable shadows on tiny ground foliage & high unreachable ridge props + mark static props
        var renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < renderers.Length; i++)
        {
            MeshRenderer mr = renderers[i];
            if (mr == null) continue;
            if (IsProtectedGameplayObject(mr.transform)) continue;

            string n = mr.gameObject.name;
            Vector3 size = mr.bounds.size;
            bool isTinyDecor = IsSmallDecorativeName(n) && size.x <= 3.2f && size.y <= 2.6f && size.z <= 3.2f;
            bool isHighRidgeDecor = mr.bounds.min.y >= OuterMountainHeightY && IsFoliageOrRockName(n);

            if ((isTinyDecor || isHighRidgeDecor) && mr.shadowCastingMode != ShadowCastingMode.Off)
            {
                Undo.RecordObject(mr, "Disable Small Prop Shadows");
                mr.shadowCastingMode = ShadowCastingMode.Off;
                disabledShadows++;
            }

            // Mark static non-moving environment geometry for Static Batching & Occlusion Culling
            if (!mr.gameObject.isStatic && mr.GetComponentInParent<Rigidbody>() == null)
            {
                StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic;
                if (size.magnitude >= 3.5f)
                {
                    flags |= StaticEditorFlags.OccluderStatic;
                }
                Undo.RecordObject(mr.gameObject, "Mark Static For Batching & Occlusion");
                GameObjectUtility.SetStaticEditorFlags(mr.gameObject, flags);
                markedStatic++;
            }
        }

        // 3. Configure enemies for offscreen animation/skinning culling
        var enemies = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < enemies.Length; i++)
        {
            var e = enemies[i];
            if (e == null) continue;
            var anim = e.GetComponentInChildren<Animator>(true);
            if (anim != null && anim.cullingMode != AnimatorCullingMode.CullUpdateTransforms)
            {
                Undo.RecordObject(anim, "Set Animator Culling");
                anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
            var smrs = e.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int s = 0; s < smrs.Length; s++)
            {
                if (smrs[s] != null && smrs[s].updateWhenOffscreen)
                {
                    Undo.RecordObject(smrs[s], "Disable Offscreen Skinning");
                    smrs[s].updateWhenOffscreen = false;
                }
            }
            tunedEnemies++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[ZenithOptimizer] Done on '{scene.name}': disabled {disabledColliders} redundant MeshColliders, disabled {disabledShadows} small/ridge shadows, marked {markedStatic} static meshes, tuned {tunedEnemies} enemies. Remember to save the scene (Ctrl+S)!");
    }

    [MenuItem("Tools/Zenith/Performance/2. Optimize MapAssets Textures (Max 1024 + Mipmaps)")]
    public static void OptimizeMapAssetsTextures()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/MapAssets" });
        int updated = 0;

        try
        {
            AssetDatabase.StartAssetEditing();
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path)) continue;
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                if (importer.textureType == TextureImporterType.Sprite || importer.textureType == TextureImporterType.GUI) continue;

                bool changed = false;
                if (importer.maxTextureSize > 1024)
                {
                    importer.maxTextureSize = 1024;
                    changed = true;
                }
                if (!importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = true;
                    changed = true;
                }
                if (importer.textureCompression == TextureImporterCompression.Uncompressed)
                {
                    importer.textureCompression = TextureImporterCompression.Compressed;
                    changed = true;
                }

                if (changed)
                {
                    importer.SaveAndReimport();
                    updated++;
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            AssetDatabase.Refresh();
        }

        Debug.Log($"[ZenithOptimizer] Optimized {updated} / {guids.Length} MapAssets textures (Max 1024, Mipmaps ON, Compressed).");
    }

    [MenuItem("Tools/Zenith/Performance/3. Bake Occlusion Culling For Active Scene")]
    public static void BakeOcclusionForActiveScene()
    {
        StaticOcclusionCulling.Clear();
        bool ok = StaticOcclusionCulling.Compute();
        Debug.Log(ok
            ? "[ZenithOptimizer] Occlusion Culling baked successfully! Save the scene (Ctrl+S)."
            : "[ZenithOptimizer] Occlusion Culling bake failed or was cancelled.");
    }

    [MenuItem("Tools/Zenith/Performance/4. Revert Scene Optimizations (Restore Colliders, Shadows & Clear Occlusion)")]
    public static void RevertCurrentSceneOptimizations()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        int restoredColliders = 0;
        int restoredShadows = 0;

        var meshColliders = Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < meshColliders.Length; i++)
        {
            MeshCollider mc = meshColliders[i];
            if (mc == null || mc.enabled) continue;
            if (IsProtectedGameplayObject(mc.transform)) continue;
            if (IsSmallDecorativeName(mc.gameObject.name) ||
                (mc.bounds.min.y >= OuterMountainHeightY && IsFoliageOrRockName(mc.gameObject.name)))
            {
                Undo.RecordObject(mc, "Restore MeshCollider");
                mc.enabled = true;
                restoredColliders++;
            }
        }

        var renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < renderers.Length; i++)
        {
            MeshRenderer mr = renderers[i];
            if (mr == null || mr.shadowCastingMode != ShadowCastingMode.Off) continue;
            if (IsProtectedGameplayObject(mr.transform)) continue;
            if (IsSmallDecorativeName(mr.gameObject.name) ||
                (mr.bounds.min.y >= OuterMountainHeightY && IsFoliageOrRockName(mr.gameObject.name)))
            {
                Undo.RecordObject(mr, "Restore Shadows");
                mr.shadowCastingMode = ShadowCastingMode.On;
                restoredShadows++;
            }
        }

        StaticOcclusionCulling.Clear();
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[ZenithOptimizer] Reverted '{scene.name}': restored {restoredColliders} MeshColliders, {restoredShadows} shadow casters, and cleared Occlusion Culling.");
    }

    [MenuItem("Tools/Zenith/Performance/5. Delete ALL Mountain Trees (Slopes & Peaks)")]
    public static void DeleteAllMountainTrees()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        var candidates = new System.Collections.Generic.HashSet<GameObject>();
        var renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        for (int i = 0; i < renderers.Length; i++)
        {
            var mr = renderers[i];
            if (mr == null) continue;
            if (IsProtectedGameplayObject(mr.transform)) continue;

            // Find the tree root object (usually parent of trunk/canopy mesh or the mesh itself)
            Transform treeRoot = ResolveTreeRoot(mr.transform);
            if (treeRoot == null || IsProtectedGameplayObject(treeRoot)) continue;
            if (!IsTreeObject(treeRoot.name) && !IsTreeObject(mr.gameObject.name)) continue;

            Vector3 pos = treeRoot.position;
            bool outsidePlayableValley = !Stage1MountainForestSetup.IsInsidePlayableValley(new Vector2(pos.x, pos.z), 0.75f);
            bool isHighPeak = pos.y >= 26.5f;
            bool isOnSteepMountainSlope = false;

            if (!outsidePlayableValley && !isHighPeak)
            {
                // Raycast terrain/ground beneath tree base to detect unreachable mountain slopes (> 28 deg)
                int mask = ~(1 << SunShadeMeshCaster.ShadeLayer);
                if (Physics.Raycast(pos + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 18f, mask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider != null && (hit.collider is TerrainCollider || hit.collider.name.IndexOf("Terrain", System.StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        float slopeDeg = Vector3.Angle(hit.normal, Vector3.up);
                        if (slopeDeg > 28f) isOnSteepMountainSlope = true;
                    }
                }
            }

            if (outsidePlayableValley || isHighPeak || isOnSteepMountainSlope)
            {
                candidates.Add(treeRoot.gameObject);
            }
        }

        if (candidates.Count == 0)
        {
            Debug.Log("[ZenithOptimizer] No mountain-slope/peak trees found to delete.");
            return;
        }

        Undo.SetCurrentGroupName("Delete Mountain Trees");
        int undoGroup = Undo.GetCurrentGroup();
        int deleted = 0;
        foreach (var go in candidates)
        {
            if (go == null) continue;
            Undo.DestroyObjectImmediate(go);
            deleted++;
        }
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[ZenithOptimizer] Deleted {deleted} mountain trees (peaks Y>=26.5m & slopes >28 deg) in '{scene.name}'. Press Ctrl+Z to undo or Ctrl+S to save!");
    }

    private static Transform ResolveTreeRoot(Transform t)
    {
        Transform cur = t;
        Transform best = t;
        while (cur != null && cur.parent != null)
        {
            string pn = cur.parent.name;
            // Stop before scene zone/category containers
            if (pn.StartsWith("0") || pn.Contains("Zone") || pn.Contains("Trees") || pn.Contains("Forest") ||
                pn.Contains("Stage1") || pn.Contains("POI") || pn.Contains("Foliage"))
            {
                break;
            }
            if (IsTreeObject(pn) || cur.parent.GetComponent<LODGroup>() != null)
            {
                best = cur.parent;
            }
            cur = cur.parent;
        }
        return best;
    }

    private static bool IsTreeObject(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        return name.IndexOf("Tree", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Pine", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Birch", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Oak", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Maple", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Cypress", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Spruce", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Willow", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Crimson", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Giant_", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Hero", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool IsProtectedGameplayObject(Transform t)
    {
        if (t == null) return true;
        if (t.gameObject.layer == SunShadeMeshCaster.ShadeLayer) return true;

        Transform cur = t;
        while (cur != null)
        {
            if (cur.GetComponent<PlayerController>() != null ||
                cur.GetComponent<DesertEnemyController>() != null ||
                cur.GetComponent<LavaBossController>() != null ||
                cur.GetComponent<MasterNpcInteractable>() != null ||
                cur.GetComponent<SunShadeCanopy>() != null ||
                cur.GetComponent<SunShadeMeshCaster>() != null ||
                cur.GetComponent<CanopyRopeAnchor>() != null ||
                cur.GetComponent<LootChest>() != null ||
                cur.GetComponent<WaterJarInteractable>() != null ||
                cur.GetComponent<BonfireWaystoneInteractable>() != null ||
                cur.GetComponent<StageTransitionPortal>() != null ||
                cur.GetComponent<BossArenaPortalInteractable>() != null ||
                cur.GetComponent<Terrain>() != null)
            {
                return true;
            }
            cur = cur.parent;
        }
        return false;
    }

    private static bool IsWalkableSurface(string name)
    {
        return name.IndexOf("Terrain", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Ground", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Road", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Path", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Bridge", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Floor", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Altar", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Dais", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Stair", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Cliff", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Mountain", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool IsSmallDecorativeName(string name)
    {
        return name.IndexOf("Grass", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Bush", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Fern", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Flower", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Weed", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Shrub", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Pebble", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Leaf", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Leaves", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool IsFoliageOrRockName(string name)
    {
        return IsSmallDecorativeName(name) ||
               name.IndexOf("Tree", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Pine", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Rock", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Stone", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Boulder", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
