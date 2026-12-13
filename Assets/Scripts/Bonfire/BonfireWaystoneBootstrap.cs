using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Non-invasive runtime bootstrap that attaches Bonfire / Waystone shrines & campfires
/// to all verified anchors across ZenithUnity, Stage1_MountainForest, and Stage2_SunburnRidge
/// without modifying any .unity scene file.
/// </summary>
public static class BonfireWaystoneBootstrap
{
    private const float MinInteractableClearance = 3.85f;
    private const float NudgeClearance = 4.25f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterBootstrap()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        AttachForScene(SceneManager.GetActiveScene());
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AttachForScene(scene);
    }

    public static void AttachForScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        string sceneName = scene.name ?? string.Empty;

        BonfireCheckpointService.TrackSceneEntered(sceneName);

        List<BonfireDefinition> defs = BonfireCatalog.GetForScene(sceneName);
        if (defs.Count == 0) return;

        // Collect existing interactables once for clearance verification on standalone shrines
        List<Vector3> obstaclePositions = null;

        for (int i = 0; i < defs.Count; i++)
        {
            BonfireDefinition def = defs[i];
            if (BonfireWaystoneInteractable.FindById(def.Id) != null) continue;

            GameObject anchor = FindAnchorInScene(scene, def);
            if (anchor == null) continue;

            Vector3 spawnPos = def.UsePreferredWorldPosition
                ? def.PreferredWorldPosition
                : anchor.transform.position + def.AnchorLocalOffset;

            if (def.IsStandaloneShrine)
            {
                if (obstaclePositions == null) obstaclePositions = CollectInteractablePositions();
                spawnPos = ResolveClearPosition(spawnPos, obstaclePositions);
            }

            spawnPos.y = SnapGroundY(spawnPos, def.UsePreferredWorldPosition ? spawnPos.y : anchor.transform.position.y);

            var go = new GameObject($"BonfireWaystone_{def.Id}");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetPositionAndRotation(spawnPos, Quaternion.Euler(0f, def.FacingYaw, 0f));

            var interactable = go.AddComponent<BonfireWaystoneInteractable>();
            interactable.Initialize(def);

            if (def.AutoUnlockedOnEntry)
            {
                BonfireCheckpointService.UnlockBonfire(def.Id, notify: false);
                if (string.IsNullOrEmpty(BonfireCheckpointService.ActiveBonfireId))
                {
                    BonfireCheckpointService.SetActiveCheckpoint(def.Id, def.SceneName, notify: false);
                }
            }

            interactable.RefreshVisualState();
        }

        BonfireCheckpointService.ApplyPendingSpawnIfAny(sceneName);
    }

    private static GameObject FindAnchorInScene(Scene scene, BonfireDefinition def)
    {
        var roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Transform found = FindRecursive(roots[i].transform, def.AnchorObjectName);
            if (found != null) return found.gameObject;
        }

        if (string.Equals(def.Id, BonfireCatalog.DojoMasterId, System.StringComparison.OrdinalIgnoreCase))
        {
            var npc = Object.FindAnyObjectByType<MasterNpcInteractable>();
            if (npc != null && npc.gameObject.scene == scene) return npc.gameObject;
        }

        return null;
    }

    private static Transform FindRecursive(Transform current, string targetName)
    {
        if (current == null) return null;
        if (current.name == targetName) return current;
        for (int i = 0; i < current.childCount; i++)
        {
            Transform match = FindRecursive(current.GetChild(i), targetName);
            if (match != null) return match;
        }
        return null;
    }

    private static List<Vector3> CollectInteractablePositions()
    {
        var list = new List<Vector3>();

        var npcs = Object.FindObjectsByType<MasterNpcInteractable>(FindObjectsInactive.Exclude);
        for (int i = 0; i < npcs.Length; i++) list.Add(npcs[i].transform.position);

        var portals = Object.FindObjectsByType<StageTransitionPortal>(FindObjectsInactive.Exclude);
        for (int i = 0; i < portals.Length; i++) list.Add(portals[i].transform.position);

        var bossPortals = Object.FindObjectsByType<BossArenaPortalInteractable>(FindObjectsInactive.Exclude);
        for (int i = 0; i < bossPortals.Length; i++) list.Add(bossPortals[i].transform.position);

        var chests = Object.FindObjectsByType<LootChest>(FindObjectsInactive.Exclude);
        for (int i = 0; i < chests.Length; i++) list.Add(chests[i].transform.position);

        var mirrors = Object.FindObjectsByType<BronzeSunMirror>(FindObjectsInactive.Exclude);
        for (int i = 0; i < mirrors.Length; i++) list.Add(mirrors[i].transform.position);

        var jars = Object.FindObjectsByType<WaterJarInteractable>(FindObjectsInactive.Exclude);
        for (int i = 0; i < jars.Length; i++) list.Add(jars[i].transform.position);

        return list;
    }

    private static Vector3 ResolveClearPosition(Vector3 candidate, List<Vector3> obstacles)
    {
        Vector3 pos = candidate;
        for (int pass = 0; pass < 3; pass++)
        {
            bool adjusted = false;
            for (int i = 0; i < obstacles.Count; i++)
            {
                Vector3 delta = pos - obstacles[i];
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist < MinInteractableClearance)
                {
                    Vector3 pushDir = dist > 0.05f ? delta / dist : new Vector3(-0.707f, 0f, -0.707f);
                    pos.x = obstacles[i].x + pushDir.x * NudgeClearance;
                    pos.z = obstacles[i].z + pushDir.z * NudgeClearance;
                    adjusted = true;
                }
            }
            if (!adjusted) break;
        }
        return pos;
    }

    private static float SnapGroundY(Vector3 worldXZ, float fallbackY)
    {
        Ray ray = new Ray(new Vector3(worldXZ.x, fallbackY + 4.5f, worldXZ.z), Vector3.down);
        var hits = Physics.RaycastAll(ray, 14f, SunShadeMeshCaster.NonShadeMask, QueryTriggerInteraction.Ignore);
        float bestDiff = float.MaxValue;
        float bestY = fallbackY;
        bool found = false;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;
            if (col.CompareTag("Player") || col.CompareTag("Enemy")) continue;
            if (hits[i].normal.y < 0.60f) continue;
            float diff = Mathf.Abs(hits[i].point.y - fallbackY);
            if (!found || diff < bestDiff)
            {
                bestDiff = diff;
                bestY = hits[i].point.y;
                found = true;
            }
        }
        if (found) return bestY;

        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null && terrain.terrainData != null)
        {
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = terrain.terrainData.size;
            if (worldXZ.x >= tPos.x && worldXZ.x <= tPos.x + tSize.x &&
                worldXZ.z >= tPos.z && worldXZ.z <= tPos.z + tSize.z)
            {
                return terrain.SampleHeight(worldXZ) + tPos.y;
            }
        }
        return fallbackY;
    }
}
