using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public sealed class SavedAccessoryState
{
    public string id;
    public bool isOwned;
    public bool isEquipped;
    public int level;
}

[Serializable]
public sealed class ZenithSaveData
{
    public int version = 1;
    public string savedAtUtc;
    public string sceneName = "Stage1_MountainForest";
    public bool hasPlayerPosition;
    public float posX;
    public float posY;
    public float posZ;
    public float rotY;

    // Campaign progression & quests
    public bool hasSpokenToMasterStory;
    public bool hasDefeatedLavaBoss;
    public string trackedQuestId = ZenithProgressionState.QuestMainZenith;
    public List<string> keyItemIds = new List<string>();

    // Inventory & resources
    public int gold = 350;
    public int stoneTier1 = 2;
    public int stoneTier2;
    public int stoneTier3;
    public int[] consumableCounts = { 2, 1, 1, 2 };
    public List<SavedAccessoryState> accessories = new List<SavedAccessoryState>();
    public List<string> openedChestIds = new List<string>();

    // Martial skills
    public List<string> learnedSkillIds = new List<string>();
    public string[] equippedSkillSlots = new string[PlayerSkillService.TotalHotbarSlots];

    // Bonfire & Waystone checkpoints (additive v1-compatible)
    public List<string> unlockedBonfireIds = new List<string>();
    public string activeBonfireId = string.Empty;
    public string activeBonfireScene = string.Empty;
    public string preBossBonfireId = string.Empty;
    public string preBossBonfireScene = string.Empty;
}

/// <summary>
/// Atomic JSON save/load persistence service for ZENITH campaign progress, inventory,
/// skills, quests, and player transform across sessions.
/// </summary>
public static class ZenithSaveService
{
#if UNITY_EDITOR
    public static string EditorTestSavePath;
#endif
    public static bool SuppressAutoSaveForTests { get; set; }

    public static string SavePath
    {
        get
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(EditorTestSavePath))
            {
                return EditorTestSavePath;
            }
            return Path.Combine(Application.persistentDataPath, "zenith_save_editor_v1.json");
#else
            return Path.Combine(Application.persistentDataPath, "zenith_save_build_v1.json");
#endif
        }
    }

    public static bool HasSaveFile
    {
        get
        {
            return PeekSaveSummary() != null;
        }
    }

    public static event Action<bool> OnGameSaved;

    private static bool hasExplicitSessionBoot;
    private static bool hasPendingSpawn;
    private static string pendingSpawnScene;
    private static Vector3 pendingSpawnPos;
    private static float pendingSpawnRotY;
    private static bool isSavingInternal;
    private static bool isLoadingInternal;
    private static bool autoSavePending;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnSubsystemInit()
    {
        OnGameSaved = null;
        SuppressAutoSaveForTests = false;
        hasExplicitSessionBoot = false;
        hasPendingSpawn = false;
        pendingSpawnScene = null;
        isSavingInternal = false;
        isLoadingInternal = false;
        autoSavePending = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterAutoSaveHooks()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;

        PlayerInventoryService.OnInventoryChanged -= RequestAutoSave;
        PlayerInventoryService.OnInventoryChanged += RequestAutoSave;

        PlayerSkillService.OnSkillsChanged -= RequestAutoSave;
        PlayerSkillService.OnSkillsChanged += RequestAutoSave;

        ZenithProgressionState.OnProgressionChanged -= RequestAutoSave;
        ZenithProgressionState.OnProgressionChanged += RequestAutoSave;

        BonfireCheckpointService.OnBonfireStateChanged -= RequestAutoSave;
        BonfireCheckpointService.OnBonfireStateChanged += RequestAutoSave;

        if (UnityEngine.Object.FindAnyObjectByType<ZenithSaveLifecycle>() == null)
        {
            var lifecycle = new GameObject("ZenithSaveLifecycle");
            lifecycle.AddComponent<ZenithSaveLifecycle>();
            UnityEngine.Object.DontDestroyOnLoad(lifecycle);
        }

        HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static bool CanAutoSave => !SuppressAutoSaveForTests && !isSavingInternal &&
        !isLoadingInternal && ZenithProgressionState.IsCampaignSession;

    private static void RequestAutoSave()
    {
        // Inventory and skill transactions can emit several events before they are complete.
        // Commit their final state together, after gameplay/UI updates have finished.
        if (CanAutoSave) autoSavePending = true;
    }

    internal static void FlushPendingAutoSave()
    {
        if (!autoSavePending) return;
        autoSavePending = false;
        SaveBeforeApplicationSuspends();
    }

    internal static void SaveBeforeApplicationSuspends()
    {
        if (!CanAutoSave || !IsCampaignScene(SceneManager.GetActiveScene().name)) return;
        SaveCurrentProgress(capturePlayerTransform: true);
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        string sceneName = scene.name ?? string.Empty;
        bool justAutoBooted = false;

        // Direct Play inside Stage1 in the Editor starts a clean 0-relic campaign state unless booted explicitly.
        if (!hasExplicitSessionBoot && !SuppressAutoSaveForTests &&
            string.Equals(sceneName, "Stage1_MountainForest", StringComparison.OrdinalIgnoreCase))
        {
            hasExplicitSessionBoot = true;
            justAutoBooted = true;
            ZenithProgressionState.IsCampaignSession = true;
            PlayerInventoryService.ResetForNewCampaign(notify: false);
            PlayerSkillService.ResetToDefaults(notify: false);
            ZenithProgressionState.Reset(notify: false);
            BonfireCheckpointService.ResetForNewCampaign();
        }

        if (hasPendingSpawn && string.Equals(sceneName, pendingSpawnScene, StringComparison.OrdinalIgnoreCase))
        {
            hasPendingSpawn = false;
            var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            if (player != null)
            {
                var cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.position = pendingSpawnPos;
                player.transform.rotation = Quaternion.Euler(0f, pendingSpawnRotY, 0f);
                if (cc != null) cc.enabled = true;
            }
        }

        if (!justAutoBooted && ZenithProgressionState.IsCampaignSession && !SuppressAutoSaveForTests && IsPositionSaveScene(sceneName))
        {
            // Wait for Start/teleport setup; saving without a transform here erased the
            // restored checkpoint as soon as Continue finished loading the scene.
            RequestAutoSave();
        }
    }

    public static ZenithSaveData PeekSaveSummary()
    {
        string path = SavePath;
        if (TryReadSaveFile(path, out ZenithSaveData data)) return data;
        if (TryReadSaveFile(path + ".bak", out data)) return data;
        return null;
    }

    private static bool TryReadSaveFile(string path, out ZenithSaveData data)
    {
        data = null;
        try
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return false;
            data = JsonUtility.FromJson<ZenithSaveData>(json);
            if (data != null) MigrateRetiredCheckpoints(data);
            if (data == null || data.version != 1 || string.IsNullOrWhiteSpace(data.savedAtUtc) ||
                !IsCampaignScene(data.sceneName) || data.consumableCounts == null ||
                data.consumableCounts.Length != 4 || data.accessories == null ||
                data.openedChestIds == null || data.learnedSkillIds == null ||
                data.equippedSkillSlots == null || data.equippedSkillSlots.Length != PlayerSkillService.TotalHotbarSlots)
            {
                data = null;
                return false;
            }

            if (data.hasPlayerPosition && (!IsFinite(data.posX) || !IsFinite(data.posY) ||
                !IsFinite(data.posZ) || !IsFinite(data.rotY)))
            {
                data = null;
                return false;
            }

            data.activeBonfireId ??= string.Empty;
            data.activeBonfireScene ??= string.Empty;
            data.preBossBonfireId ??= string.Empty;
            data.preBossBonfireScene ??= string.Empty;
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
        {
            data = null;
            return false;
        }
    }

    // V1 saves may point into a retired map. Never apply its world coordinates in the forest.
    private static void MigrateRetiredCheckpoints(ZenithSaveData data)
    {
        static bool Retired(string scene) =>
            string.Equals(scene, "Stage2_SunburnRidge", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(scene, "Stage2_SunburnGym", StringComparison.OrdinalIgnoreCase);

        bool relocate = Retired(data.sceneName);
        if (relocate)
        {
            data.sceneName = "Stage1_MountainForest";
            data.hasPlayerPosition = false;
            data.posX = data.posY = data.posZ = data.rotY = 0f;
        }

        data.unlockedBonfireIds ??= new List<string>();
        data.unlockedBonfireIds.RemoveAll(id => !BonfireCatalog.TryGet(id, out _));
        if (relocate || Retired(data.activeBonfireScene) || IsRetiredId(data.activeBonfireId))
        {
            data.activeBonfireId = BonfireCatalog.S1MasterHermitageId;
            data.activeBonfireScene = "Stage1_MountainForest";
            if (!data.unlockedBonfireIds.Contains(data.activeBonfireId))
                data.unlockedBonfireIds.Add(data.activeBonfireId);
        }
        if (Retired(data.preBossBonfireScene) || IsRetiredId(data.preBossBonfireId))
        {
            data.preBossBonfireId = BonfireCatalog.S1BossDoorId;
            data.preBossBonfireScene = "Stage1_MountainForest";
        }

        static bool IsRetiredId(string id) => id?.StartsWith("s2_", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    public static bool SaveCurrentProgress(bool capturePlayerTransform = true)
    {
        if (isSavingInternal) return false;
        isSavingInternal = true;
        try
        {
            string activeScene = SceneManager.GetActiveScene().name ?? string.Empty;
            ZenithSaveData existing = PeekSaveSummary();

            var data = new ZenithSaveData
            {
                version = 1,
                savedAtUtc = DateTime.UtcNow.ToString("O")
            };

            if (IsCampaignScene(activeScene))
            {
                data.sceneName = activeScene;
                if (capturePlayerTransform && IsPositionSaveScene(activeScene))
                {
                    var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
                    if (player != null)
                    {
                        Vector3 p = player.transform.position;
                        data.hasPlayerPosition = true;
                        data.posX = p.x;
                        data.posY = p.y;
                        data.posZ = p.z;
                        data.rotY = player.transform.eulerAngles.y;
                    }
                }
            }
            else if (existing != null && IsCampaignScene(existing.sceneName))
            {
                // Preserve existing campaign scene & spawn point if player trains in ZenithUnity Dojo
                data.sceneName = existing.sceneName;
                data.hasPlayerPosition = existing.hasPlayerPosition;
                data.posX = existing.posX;
                data.posY = existing.posY;
                data.posZ = existing.posZ;
                data.rotY = existing.rotY;
            }
            else
            {
                data.sceneName = "Stage1_MountainForest";
                data.hasPlayerPosition = false;
            }

            ZenithProgressionState.ExportTo(data);
            PlayerInventoryService.ExportSaveState(data);
            PlayerSkillService.ExportSaveState(data);
            BonfireCheckpointService.ExportTo(data);

            WriteSaveFileAtomic(data);
            autoSavePending = false;
            OnGameSaved?.Invoke(true);
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("[ZenithSaveService] SaveCurrentProgress failed: " + ex.Message);
            OnGameSaved?.Invoke(false);
            return false;
        }
        finally
        {
            isSavingInternal = false;
        }
    }

    public static bool LoadSavedProgress(out string targetScene)
    {
        targetScene = "Stage1_MountainForest";
        ZenithSaveData data = PeekSaveSummary();
        if (data == null) return false;

        autoSavePending = false;
        targetScene = IsCampaignScene(data.sceneName) ? data.sceneName : "Stage1_MountainForest";
        hasExplicitSessionBoot = true;
        ZenithProgressionState.IsCampaignSession = true;

        isLoadingInternal = true;
        try
        {
            PlayerInventoryService.ApplySaveState(data, notify: true);
            PlayerSkillService.ApplySaveState(data, notify: true);
            ZenithProgressionState.ImportFrom(data, notify: true);
            BonfireCheckpointService.ImportFrom(data);
        }
        finally
        {
            isLoadingInternal = false;
        }

        if (data.hasPlayerPosition && IsPositionSaveScene(targetScene))
        {
            pendingSpawnScene = targetScene;
            pendingSpawnPos = new Vector3(data.posX, data.posY, data.posZ);
            pendingSpawnRotY = data.rotY;
            hasPendingSpawn = true;
        }
        else
        {
            hasPendingSpawn = false;
        }

        return true;
    }

    public static void StartNewCampaign()
    {
        autoSavePending = false;
        hasExplicitSessionBoot = true;
        hasPendingSpawn = false;
        ZenithProgressionState.IsCampaignSession = true;

        isLoadingInternal = true;
        try
        {
            PlayerInventoryService.ResetForNewCampaign(notify: true);
            PlayerSkillService.ResetToDefaults(notify: true);
            ZenithProgressionState.Reset(notify: true);
            BonfireCheckpointService.ResetForNewCampaign();
        }
        finally
        {
            isLoadingInternal = false;
        }
    }

    public static void PrepareTrainingSession()
    {
        autoSavePending = false;
        hasExplicitSessionBoot = true;
        hasPendingSpawn = false;

        ZenithSaveData saved = PeekSaveSummary();
        isLoadingInternal = true;
        try
        {
            if (saved != null)
            {
                ZenithProgressionState.IsCampaignSession = false;
                PlayerInventoryService.ApplySaveState(saved, notify: true);
                PlayerSkillService.ApplySaveState(saved, notify: true);
                ZenithProgressionState.ImportFrom(saved, notify: true);
                BonfireCheckpointService.ImportFrom(saved);
            }
            else
            {
                ZenithProgressionState.IsCampaignSession = false;
                PlayerInventoryService.ResetForNewCampaign(notify: true);
                PlayerSkillService.ResetToDefaults(notify: true);
                ZenithProgressionState.Reset(notify: true);
                BonfireCheckpointService.ResetForNewCampaign();
            }
        }
        finally
        {
            isLoadingInternal = false;
        }
    }

    public static void DeleteSaveForTests()
    {
        autoSavePending = false;
        string path = SavePath;
        if (string.IsNullOrEmpty(path)) return;
        foreach (string file in new[] { path, path + ".bak", path + ".tmp" })
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }

    private static void WriteSaveFileAtomic(ZenithSaveData data)
    {
        string path = SavePath;
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string json = JsonUtility.ToJson(data, prettyPrint: true);
        string tmpPath = path + ".tmp";
        try
        {
            using (var stream = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
            {
                writer.Write(json);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(path))
            {
                // Preserve the last distinct backup when an explicit save flushes immediately after an auto-save
                // of the same progression state, while never rotating a corrupt primary over .bak.
                string backupPath = null;
                if (TryReadSaveFile(path, out ZenithSaveData previous))
                {
                    if (!File.Exists(path + ".bak") || !HasEquivalentProgressionSnapshot(previous, data))
                    {
                        backupPath = path + ".bak";
                    }
                }

                File.Replace(tmpPath, path, backupPath);
            }
            else
            {
                // Same-directory rename for the first save. Never fall back to destructive copy.
                File.Move(tmpPath, path);
            }
        }
        finally
        {
            if (File.Exists(tmpPath)) File.Delete(tmpPath);
        }
    }

    private static bool HasEquivalentProgressionSnapshot(ZenithSaveData a, ZenithSaveData b)
    {
        if (a == null || b == null) return false;
        if (!string.Equals(a.sceneName, b.sceneName, StringComparison.Ordinal) ||
            !string.Equals(a.activeBonfireId, b.activeBonfireId, StringComparison.Ordinal) ||
            !string.Equals(a.activeBonfireScene, b.activeBonfireScene, StringComparison.Ordinal) ||
            !string.Equals(a.preBossBonfireId, b.preBossBonfireId, StringComparison.Ordinal) ||
            !string.Equals(a.preBossBonfireScene, b.preBossBonfireScene, StringComparison.Ordinal) ||
            !string.Equals(a.trackedQuestId, b.trackedQuestId, StringComparison.Ordinal) ||
            a.hasSpokenToMasterStory != b.hasSpokenToMasterStory ||
            a.hasDefeatedLavaBoss != b.hasDefeatedLavaBoss ||
            a.gold != b.gold ||
            a.stoneTier1 != b.stoneTier1 ||
            a.stoneTier2 != b.stoneTier2 ||
            a.stoneTier3 != b.stoneTier3 ||
            (a.unlockedBonfireIds?.Count ?? 0) != (b.unlockedBonfireIds?.Count ?? 0) ||
            (a.learnedSkillIds?.Count ?? 0) != (b.learnedSkillIds?.Count ?? 0) ||
            (a.openedChestIds?.Count ?? 0) != (b.openedChestIds?.Count ?? 0) ||
            (a.keyItemIds?.Count ?? 0) != (b.keyItemIds?.Count ?? 0))
        {
            return false;
        }

        if (a.hasPlayerPosition && b.hasPlayerPosition)
        {
            Vector3 pa = new Vector3(a.posX, a.posY, a.posZ);
            Vector3 pb = new Vector3(b.posX, b.posY, b.posZ);
            if ((pa - pb).sqrMagnitude > 1.0f) return false;
        }

        return true;
    }

    private static bool IsCampaignScene(string sceneName)
    {
        return string.Equals(sceneName, "Stage1_MountainForest", StringComparison.OrdinalIgnoreCase)
            || string.Equals(sceneName, "LavaBossArena", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsPositionSaveScene(string sceneName)
    {
        return string.Equals(sceneName, "Stage1_MountainForest", StringComparison.OrdinalIgnoreCase);
    }
}
