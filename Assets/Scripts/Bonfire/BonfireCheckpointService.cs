using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Runtime Soulslike checkpoint, combat-lockout, in-place revival, Waystone fast-travel,
/// and Boss-door return service for ZENITH.
/// </summary>
public static class BonfireCheckpointService
{
    public const float DesertEnemyNearbyRadius = 10.0f;
    public const float DesertEnemyVerticalTolerance = 4.0f;
    public const float SparringEnemyNearbyRadius = 8.0f;

    private static readonly HashSet<string> UnlockedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public static string ActiveBonfireId { get; private set; } = string.Empty;
    public static string ActiveBonfireScene { get; private set; } = string.Empty;
    public static string PreBossBonfireId { get; private set; } = string.Empty;
    public static string PreBossBonfireScene { get; private set; } = string.Empty;
    public static string LastNonBossScene { get; private set; } = string.Empty;

    private static string pendingSpawnScene;
    private static string pendingSpawnBonfireId;
    private static bool pendingRevivePlayer;

    public static event Action OnBonfireStateChanged;

    // Cached reflection handles for resetting living DesertEnemyController / SparringEnemy
    // without modifying M2-owned DesertEnemyController.cs or SparringEnemy.cs.
    private static bool enemyReflectionInitialized;
    private static MethodInfo desertReleaseTokenMethod;
    private static FieldInfo desertAggroedField;
    private static FieldInfo desertStateField;
    private static FieldInfo desertHomePosField;
    private static FieldInfo desertHomeRotField;
    private static FieldInfo desertStructureField;
    private static FieldInfo desertTimeSinceDamagedField;
    private static FieldInfo desertStateTimerField;
    private static FieldInfo desertKnockbackField;
    private static FieldInfo desertMoveVelField;
    private static FieldInfo sparringStateField;
    private static FieldInfo sparringStructureField;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnSubsystemInit()
    {
        OnBonfireStateChanged = null;
        UnlockedIds.Clear();
        ActiveBonfireId = string.Empty;
        ActiveBonfireScene = string.Empty;
        PreBossBonfireId = string.Empty;
        PreBossBonfireScene = string.Empty;
        LastNonBossScene = string.Empty;
        pendingSpawnScene = null;
        pendingSpawnBonfireId = null;
        pendingRevivePlayer = false;
    }

    public static IReadOnlyCollection<string> UnlockedBonfireIds => UnlockedIds;
    public static int UnlockedCount => UnlockedIds.Count;
    public static bool HasPendingSpawn => !string.IsNullOrEmpty(pendingSpawnScene) && !string.IsNullOrEmpty(pendingSpawnBonfireId);

    public static bool IsUnlocked(string bonfireId)
    {
        return !string.IsNullOrWhiteSpace(bonfireId) && UnlockedIds.Contains(bonfireId.Trim());
    }

    public static bool UnlockBonfire(string bonfireId, bool notify = true)
    {
        if (string.IsNullOrWhiteSpace(bonfireId)) return false;
        string normalized = bonfireId.Trim();
        if (!BonfireCatalog.TryGet(normalized, out _)) return false;

        bool added = UnlockedIds.Add(normalized);
        if (added && notify && ZenithProgressionState.IsCampaignSession)
        {
            OnBonfireStateChanged?.Invoke();
        }
        return true;
    }

    public static void SetActiveCheckpoint(string bonfireId, string sceneName, bool notify = true)
    {
        if (string.IsNullOrWhiteSpace(bonfireId)) return;
        UnlockBonfire(bonfireId, notify: false);
        bool changed = !string.Equals(ActiveBonfireId, bonfireId, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(ActiveBonfireScene, sceneName, StringComparison.OrdinalIgnoreCase);

        ActiveBonfireId = bonfireId;
        ActiveBonfireScene = sceneName ?? string.Empty;
        BonfireWaystoneInteractable.RefreshAllVisuals();

        if (changed && notify && ZenithProgressionState.IsCampaignSession)
        {
            OnBonfireStateChanged?.Invoke();
        }
    }

    public static void TrackSceneEntered(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName)) return;

        if (string.Equals(sceneName, "LavaBossArena", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrEmpty(PreBossBonfireScene) || string.IsNullOrEmpty(PreBossBonfireId))
            {
                string source = !string.IsNullOrEmpty(LastNonBossScene) ? LastNonBossScene : "Stage1_MountainForest";
                NotifyEnteringBossArena(source, BonfireCatalog.GetPreBossBonfireIdForScene(source));
            }
            return;
        }

        if (!string.Equals(sceneName, "MainMenu", StringComparison.OrdinalIgnoreCase))
        {
            LastNonBossScene = sceneName;
            // Clear stale pre-boss override once back outside so next Boss entry records current origin cleanly.
            if (string.Equals(sceneName, "Stage1_MountainForest", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(sceneName, "ZenithUnity", StringComparison.OrdinalIgnoreCase))
            {
                PreBossBonfireScene = sceneName;
                PreBossBonfireId = BonfireCatalog.GetPreBossBonfireIdForScene(sceneName);
            }
        }
    }

    public static void NotifyEnteringBossArena(string sourceScene, string nearestBonfireId)
    {
        string resolvedScene = string.Equals(sourceScene?.Trim(), "ZenithUnity", StringComparison.OrdinalIgnoreCase)
            ? "ZenithUnity" : "Stage1_MountainForest";
        string resolvedId = BonfireCatalog.TryGet(nearestBonfireId, out var nearest)
            && string.Equals(nearest.SceneName, resolvedScene, StringComparison.OrdinalIgnoreCase)
            ? nearest.Id : BonfireCatalog.GetPreBossBonfireIdForScene(resolvedScene);

        PreBossBonfireScene = resolvedScene;
        PreBossBonfireId = resolvedId;
    }

    public static bool IsInteractionBlocked(out string reasonKey)
    {
        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        Vector3 playerPos = player != null ? player.transform.position : Vector3.zero;
        bool hasPlayer = player != null;

        var desertEnemies = UnityEngine.Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude);
        for (int i = 0; i < desertEnemies.Length; i++)
        {
            var enemy = desertEnemies[i];
            if (enemy == null || enemy.IsDead) continue;

            if (enemy.IsAggroed)
            {
                reasonKey = "bonfireLockedAggro";
                return true;
            }

            if (hasPlayer)
            {
                Vector3 delta = enemy.transform.position - playerPos;
                float planarSq = delta.x * delta.x + delta.z * delta.z;
                if (planarSq <= DesertEnemyNearbyRadius * DesertEnemyNearbyRadius &&
                    Mathf.Abs(delta.y) <= DesertEnemyVerticalTolerance)
                {
                    reasonKey = "bonfireLockedNearby";
                    return true;
                }
            }
        }

        var sparringEnemies = UnityEngine.Object.FindObjectsByType<SparringEnemy>(FindObjectsInactive.Exclude);
        for (int i = 0; i < sparringEnemies.Length; i++)
        {
            var sparring = sparringEnemies[i];
            if (sparring == null) continue;
            if (sparring.CurrentState != SparringEnemy.AIState.Idle)
            {
                if (!hasPlayer)
                {
                    reasonKey = "bonfireLockedAggro";
                    return true;
                }

                Vector3 delta = sparring.transform.position - playerPos;
                float planarSq = delta.x * delta.x + delta.z * delta.z;
                if (planarSq <= SparringEnemyNearbyRadius * SparringEnemyNearbyRadius &&
                    Mathf.Abs(delta.y) <= DesertEnemyVerticalTolerance)
                {
                    reasonKey = "bonfireLockedAggro";
                    return true;
                }
            }
        }

        reasonKey = string.Empty;
        return false;
    }

    public static bool ActivateAndRest(BonfireWaystoneInteractable bonfire, bool showToast = true)
    {
        if (bonfire == null) return false;
        if (IsInteractionBlocked(out string reasonKey))
        {
            UIAudioHooks.Play(UISound.Error);
            if (showToast)
            {
                ZoneTitleBannerUI.ShowToast(BonfireLocalization.Get(reasonKey), string.Empty);
            }
            return false;
        }

        bool newlyUnlocked = !IsUnlocked(bonfire.BonfireId);
        UnlockBonfire(bonfire.BonfireId, notify: false);
        SetActiveCheckpoint(bonfire.BonfireId, bonfire.SceneName, notify: false);
        RestorePlayerVitalityInPlace();

        if (ZenithProgressionState.IsCampaignSession)
        {
            OnBonfireStateChanged?.Invoke();
        }

        if (showToast)
        {
            string title = newlyUnlocked
                ? BonfireLocalization.Get("bonfireLitToast")
                : BonfireLocalization.Get("bonfireRestToast");
            string sub = bonfire.Definition != null
                ? bonfire.Definition.GetDisplayName(BonfireLocalization.IsEnglish)
                : string.Empty;
            ZoneTitleBannerUI.ShowToast(title, sub);
        }

        UIAudioHooks.PlayGameplaySfx("SFX_BonfireKindle", 0.88f, 0.96f, 1.04f, UISound.Confirm);
        return true;
    }

    public static bool TryTeleportTo(string targetBonfireId)
    {
        if (!BonfireCatalog.TryGet(targetBonfireId, out BonfireDefinition def)) return false;
        if (!IsUnlocked(def.Id)) return false;

        if (!ZenithProgressionState.IsCampaignSession &&
            !string.Equals(def.SceneName, "ZenithUnity", StringComparison.OrdinalIgnoreCase))
        {
            UIAudioHooks.Play(UISound.Error);
            return false;
        }

        if (IsInteractionBlocked(out string reasonKey))
        {
            UIAudioHooks.Play(UISound.Error);
            ZoneTitleBannerUI.ShowToast(BonfireLocalization.Get(reasonKey), string.Empty);
            return false;
        }

        RestorePlayerVitalityInPlace();
        SetActiveCheckpoint(def.Id, def.SceneName, notify: false);

        if (ZenithProgressionState.IsCampaignSession)
        {
            OnBonfireStateChanged?.Invoke();
        }

        if (WaystoneTeleportUI.Instance != null && WaystoneTeleportUI.IsOpen)
        {
            WaystoneTeleportUI.Instance.Close();
        }

        string activeScene = SceneManager.GetActiveScene().name;
        if (string.Equals(activeScene, def.SceneName, StringComparison.OrdinalIgnoreCase))
        {
            var target = BonfireWaystoneInteractable.FindById(def.Id);
            if (target != null)
            {
                target.GetSafeSpawnPose(out Vector3 spawnPos, out Quaternion spawnRot);
                var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
                if (player != null)
                {
                    player.ResetBonfireState(spawnPos, spawnRot);
                }
                var health = UnityEngine.Object.FindAnyObjectByType<PlayerHealth>();
                health?.ReviveFull();
                var sunburn = UnityEngine.Object.FindAnyObjectByType<PlayerSunburnController>();
                sunburn?.ResetHeat();
                ResetLivingEnemiesInScene();
                BonfireWaystoneInteractable.RefreshAllVisuals();
                ZoneTitleBannerUI.ShowToast(
                    def.GetDisplayName(BonfireLocalization.IsEnglish),
                    def.GetSubtitle(BonfireLocalization.IsEnglish));
                UIAudioHooks.PlayGameplaySfx("SFX_BonfireKindle", 0.88f, 0.96f, 1.04f, UISound.Confirm);
                return true;
            }
        }

        // Cross-scene Waystone fast travel
        pendingSpawnScene = def.SceneName;
        pendingSpawnBonfireId = def.Id;
        pendingRevivePlayer = true;

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        UIAudioHooks.PlayGameplaySfx("SFX_BonfireKindle", 0.88f, 0.96f, 1.04f, UISound.Confirm);
        SceneLoadingScreen.LoadScene(def.SceneName);
        return true;
    }

    public static bool TryRespawnAtNearestBonfireInScene()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        if (player == null) return false;

        BonfireWaystoneInteractable target = FindNearestRespawnBonfireInScene(sceneName, player.transform.position);
        if (target == null) return false;

        if (IsUnlocked(target.BonfireId))
        {
            SetActiveCheckpoint(target.BonfireId, target.SceneName, notify: false);
        }

        target.GetSafeSpawnPose(out Vector3 spawnPos, out Quaternion spawnRot);

        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;

        var health = player.Health != null ? player.Health : player.GetComponent<PlayerHealth>();
        health?.ReviveFull();
        player.ResetBonfireState(spawnPos, spawnRot);
        var sunburn = player.Sunburn != null ? player.Sunburn : player.GetComponent<PlayerSunburnController>();
        sunburn?.ResetHeat();

        ResetLivingEnemiesInScene();
        BonfireWaystoneInteractable.RefreshAllVisuals();
        UnityEngine.Object.FindAnyObjectByType<StagePerformanceOptimizer>()?.EvaluateProximityNow();

        if (ZenithProgressionState.IsCampaignSession)
        {
            OnBonfireStateChanged?.Invoke();
        }

        if (target.Definition != null)
        {
            ZoneTitleBannerUI.ShowToast(
                target.Definition.GetDisplayName(BonfireLocalization.IsEnglish),
                BonfireLocalization.Get("bonfireRestToast"));
        }

        return true;
    }

    public static bool TryRespawnOutsideBossArena()
    {
        string targetScene = !string.IsNullOrWhiteSpace(PreBossBonfireScene)
            ? PreBossBonfireScene
            : (!string.IsNullOrWhiteSpace(LastNonBossScene) ? LastNonBossScene : "Stage1_MountainForest");

        if (BonfireCatalog.GetPreBossBonfireIdForScene(targetScene) == null)
            targetScene = "Stage1_MountainForest";

        string targetId = !string.IsNullOrWhiteSpace(PreBossBonfireId) && BonfireCatalog.TryGet(PreBossBonfireId, out BonfireDefinition def)
            && string.Equals(def.SceneName, targetScene, StringComparison.OrdinalIgnoreCase)
            ? PreBossBonfireId
            : BonfireCatalog.GetPreBossBonfireIdForScene(targetScene);

        // Do NOT auto-unlock the pre-boss waystone if the player hasn't interacted [E] with it yet.
        if (IsUnlocked(targetId))
        {
            ActiveBonfireId = targetId;
            ActiveBonfireScene = targetScene;
        }

        pendingSpawnScene = targetScene;
        pendingSpawnBonfireId = targetId;
        pendingRevivePlayer = true;

        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        UIAudioHooks.Play(UISound.Confirm);
        SceneLoadingScreen.LoadScene(targetScene);
        return true;
    }

    public static bool ApplyPendingSpawnIfAny(string loadedSceneName)
    {
        if (!HasPendingSpawn) return false;
        if (!string.Equals(loadedSceneName, pendingSpawnScene, StringComparison.OrdinalIgnoreCase)) return false;

        string targetId = pendingSpawnBonfireId;
        bool shouldRevive = pendingRevivePlayer;
        pendingSpawnScene = null;
        pendingSpawnBonfireId = null;
        pendingRevivePlayer = false;

        // Guarantee clean time scale after leaving Boss slow-mo / death freeze
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;

        var target = BonfireWaystoneInteractable.FindById(targetId);
        if (target == null) return false;

        // Preserve locked state if the player respawned near a waystone they haven't unlocked with [E].
        if (IsUnlocked(target.BonfireId))
        {
            SetActiveCheckpoint(target.BonfireId, target.SceneName, notify: false);
        }

        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            target.GetSafeSpawnPose(out Vector3 spawnPos, out Quaternion spawnRot);
            if (shouldRevive)
            {
                var health = player.Health != null ? player.Health : player.GetComponent<PlayerHealth>();
                health?.ReviveFull();
                player.ResetBonfireState(spawnPos, spawnRot);
                var sunburn = player.Sunburn != null ? player.Sunburn : player.GetComponent<PlayerSunburnController>();
                sunburn?.ResetHeat();
            }
            else
            {
                player.WarpToBonfire(spawnPos, spawnRot);
            }
        }

        ResetLivingEnemiesInScene();
        BonfireWaystoneInteractable.RefreshAllVisuals();
        UnityEngine.Object.FindAnyObjectByType<StagePerformanceOptimizer>()?.EvaluateProximityNow();
        return true;
    }

    public static void ResetLivingEnemiesInScene()
    {
        EnsureEnemyReflection();

        var desertEnemies = UnityEngine.Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Include);
        bool anyWarped = false;
        for (int i = 0; i < desertEnemies.Length; i++)
        {
            var enemy = desertEnemies[i];
            if (enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy) continue;
            enemy.ResetToHomeState();
            anyWarped = true;
        }

        // Destroy any in-flight enemy projectiles or seismic rings left over from before respawn
        var projectiles = UnityEngine.Object.FindObjectsByType<EnemySkillProjectile>(FindObjectsInactive.Include);
        for (int i = 0; i < projectiles.Length; i++)
        {
            if (projectiles[i] != null) UnityEngine.Object.Destroy(projectiles[i].gameObject);
        }
        var rings = UnityEngine.Object.FindObjectsByType<EnemyShockwaveRingVFX>(FindObjectsInactive.Include);
        for (int i = 0; i < rings.Length; i++)
        {
            if (rings[i] != null) UnityEngine.Object.Destroy(rings[i].gameObject);
        }

        var sparringEnemies = UnityEngine.Object.FindObjectsByType<SparringEnemy>(FindObjectsInactive.Exclude);
        for (int i = 0; i < sparringEnemies.Length; i++)
        {
            var sparring = sparringEnemies[i];
            if (sparring == null) continue;
            try
            {
                sparringStateField?.SetValue(sparring, SparringEnemy.AIState.Idle);
                sparringStructureField?.SetValue(sparring, 0f);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[BonfireCheckpointService] Could not reset sparring enemy: " + ex.Message);
            }
        }

        if (anyWarped) Physics.SyncTransforms();
    }

    public static void ResetForNewCampaign()
    {
        DesertEnemyController.ClearDefeatedEnemyHistory();
        UnlockedIds.Clear();
        ActiveBonfireId = string.Empty;
        ActiveBonfireScene = string.Empty;
        PreBossBonfireId = string.Empty;
        PreBossBonfireScene = string.Empty;
        pendingSpawnScene = null;
        pendingSpawnBonfireId = null;
        pendingRevivePlayer = false;
        BonfireWaystoneInteractable.RefreshAllVisuals();
    }

    public static void ExportTo(ZenithSaveData data)
    {
        if (data == null) return;
        data.unlockedBonfireIds = new List<string>(UnlockedIds);
        data.activeBonfireId = ActiveBonfireId ?? string.Empty;
        data.activeBonfireScene = ActiveBonfireScene ?? string.Empty;
        data.preBossBonfireId = PreBossBonfireId ?? string.Empty;
        data.preBossBonfireScene = PreBossBonfireScene ?? string.Empty;
    }

    public static void ImportFrom(ZenithSaveData data)
    {
        UnlockedIds.Clear();
        ActiveBonfireId = string.Empty;
        ActiveBonfireScene = string.Empty;
        PreBossBonfireId = string.Empty;
        PreBossBonfireScene = string.Empty;

        if (data == null)
        {
            BonfireWaystoneInteractable.RefreshAllVisuals();
            return;
        }

        if (data.unlockedBonfireIds != null)
        {
            for (int i = 0; i < data.unlockedBonfireIds.Count; i++)
            {
                string id = data.unlockedBonfireIds[i];
                if (!string.IsNullOrWhiteSpace(id) && BonfireCatalog.TryGet(id, out _))
                {
                    UnlockedIds.Add(id.Trim());
                }
            }
        }

        if (BonfireCatalog.TryGet(data.activeBonfireId, out var active))
        {
            ActiveBonfireId = active.Id;
            ActiveBonfireScene = active.SceneName;
            UnlockedIds.Add(active.Id);
        }

        if (BonfireCatalog.TryGet(data.preBossBonfireId, out var preBoss))
        {
            PreBossBonfireId = preBoss.Id;
            PreBossBonfireScene = preBoss.SceneName;
        }

        BonfireWaystoneInteractable.RefreshAllVisuals();
    }

    private static void RestorePlayerVitalityInPlace()
    {
        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            var health = player.Health != null ? player.Health : player.GetComponent<PlayerHealth>();
            health?.ReviveFull();
            player.ResetBonfirePosture();
            var sunburn = player.Sunburn != null ? player.Sunburn : player.GetComponent<PlayerSunburnController>();
            sunburn?.ResetHeat();
            return;
        }

        var fallbackHealth = UnityEngine.Object.FindAnyObjectByType<PlayerHealth>();
        fallbackHealth?.ReviveFull();
        var fallbackSunburn = UnityEngine.Object.FindAnyObjectByType<PlayerSunburnController>();
        fallbackSunburn?.ResetHeat();
    }

    private static BonfireWaystoneInteractable FindNearestRespawnBonfireInScene(string sceneName, Vector3 playerPos)
    {
        var all = BonfireWaystoneInteractable.ActiveBonfires;
        BonfireWaystoneInteractable bestUnlocked = null;
        float bestUnlockedSq = float.MaxValue;

        BonfireWaystoneInteractable defaultStarter = null;
        BonfireWaystoneInteractable bestAny = null;
        float bestAnySq = float.MaxValue;

        string starterId = BonfireCatalog.GetDefaultStartBonfireIdForScene(sceneName);

        for (int i = 0; i < all.Count; i++)
        {
            var b = all[i];
            if (b == null || !b.isActiveAndEnabled) continue;
            if (!string.Equals(b.SceneName, sceneName, StringComparison.OrdinalIgnoreCase)) continue;

            Vector3 d = b.transform.position - playerPos;
            float sq = d.x * d.x + d.z * d.z + d.y * d.y * 0.25f;

            if (sq < bestAnySq)
            {
                bestAnySq = sq;
                bestAny = b;
            }
            if (!string.IsNullOrEmpty(starterId) && string.Equals(b.BonfireId, starterId, StringComparison.OrdinalIgnoreCase))
            {
                defaultStarter = b;
            }
            if (IsUnlocked(b.BonfireId) && sq < bestUnlockedSq)
            {
                bestUnlockedSq = sq;
                bestUnlocked = b;
            }
        }

        // Always pick the physically nearest waystone in the scene (even if not yet unlocked),
        // so players who haven't unlocked a zone's waystone still respawn at the closest pillar.
        return bestAny ?? bestUnlocked ?? defaultStarter;
    }

    private static void EnsureEnemyReflection()
    {
        if (enemyReflectionInitialized) return;
        enemyReflectionInitialized = true;

        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var dType = typeof(DesertEnemyController);
        desertReleaseTokenMethod = dType.GetMethod("ReleaseAttackToken", Flags);
        desertAggroedField = dType.GetField("aggroed", Flags);
        desertStateField = dType.GetField("state", Flags);
        desertHomePosField = dType.GetField("homePosition", Flags);
        desertHomeRotField = dType.GetField("homeRotation", Flags);
        desertStructureField = dType.GetField("currentStructure", Flags);
        desertTimeSinceDamagedField = dType.GetField("timeSinceDamaged", Flags);
        desertStateTimerField = dType.GetField("stateTimer", Flags);
        desertKnockbackField = dType.GetField("knockbackVelocity", Flags);
        desertMoveVelField = dType.GetField("currentMoveVelocity", Flags);

        var sType = typeof(SparringEnemy);
        sparringStateField = sType.GetField("state", Flags);
        sparringStructureField = sType.GetField("structureValue", Flags);
    }
}
