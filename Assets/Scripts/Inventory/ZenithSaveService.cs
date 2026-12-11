using System;
using System.Collections.Generic;
using System.IO;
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
    public bool hasVisitedStage2;
    public bool hasExperiencedStage2Shade;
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
#endif
            return Path.Combine(Application.persistentDataPath, "zenith_save_v1.json");
        }
    }

    public static bool HasSaveFile
    {
        get
        {
            string path = SavePath;
            return !string.IsNullOrEmpty(path) && File.Exists(path);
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
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterAutoSaveHooks()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;

        PlayerInventoryService.OnLootGranted -= HandleLootGrantedAutoSave;
        PlayerInventoryService.OnLootGranted += HandleLootGrantedAutoSave;

        PlayerSkillService.OnSkillLearned -= HandleSkillLearnedAutoSave;
        PlayerSkillService.OnSkillLearned += HandleSkillLearnedAutoSave;

        PlayerSkillService.OnSkillSlotEquipped -= HandleSkillSlotAutoSave;
        PlayerSkillService.OnSkillSlotEquipped += HandleSkillSlotAutoSave;

        ZenithProgressionState.OnProgressionChanged -= HandleProgressionAutoSave;
        ZenithProgressionState.OnProgressionChanged += HandleProgressionAutoSave;

        HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void HandleLootGrantedAutoSave(LootGrantSummary _)
    {
        TryAutoSave();
    }

    private static void HandleSkillLearnedAutoSave(SkillDefinitionSO _)
    {
        TryAutoSave();
    }

    private static void HandleSkillSlotAutoSave(int _, SkillDefinitionSO __)
    {
        TryAutoSave();
    }

    private static void HandleProgressionAutoSave()
    {
        TryAutoSave();
    }

    private static void TryAutoSave()
    {
        if (SuppressAutoSaveForTests || isSavingInternal || isLoadingInternal || !ZenithProgressionState.IsCampaignSession) return;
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

        if (string.Equals(sceneName, "Stage2_SunburnRidge", StringComparison.OrdinalIgnoreCase))
        {
            ZenithProgressionState.MarkVisitedStage2(notify: false);
        }

        if (!justAutoBooted && ZenithProgressionState.IsCampaignSession && !SuppressAutoSaveForTests && IsPositionSaveScene(sceneName))
        {
            SaveCurrentProgress(capturePlayerTransform: false);
        }
    }

    public static ZenithSaveData PeekSaveSummary()
    {
        if (!HasSaveFile) return null;
        try
        {
            string json = File.ReadAllText(SavePath);
            if (string.IsNullOrWhiteSpace(json)) return null;
            return JsonUtility.FromJson<ZenithSaveData>(json);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[ZenithSaveService] Failed to read save file: " + ex.Message);
            return null;
        }
    }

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

            WriteSaveFileAtomic(data);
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

        targetScene = IsCampaignScene(data.sceneName) ? data.sceneName : "Stage1_MountainForest";
        hasExplicitSessionBoot = true;
        ZenithProgressionState.IsCampaignSession = true;

        isLoadingInternal = true;
        try
        {
            PlayerInventoryService.ApplySaveState(data, notify: true);
            PlayerSkillService.ApplySaveState(data, notify: true);
            ZenithProgressionState.ImportFrom(data, notify: true);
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
        hasExplicitSessionBoot = true;
        hasPendingSpawn = false;
        ZenithProgressionState.IsCampaignSession = true;

        isLoadingInternal = true;
        try
        {
            PlayerInventoryService.ResetForNewCampaign(notify: true);
            PlayerSkillService.ResetToDefaults(notify: true);
            ZenithProgressionState.Reset(notify: true);
        }
        finally
        {
            isLoadingInternal = false;
        }
    }

    public static void PrepareTrainingSession()
    {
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
            }
            else
            {
                ZenithProgressionState.IsCampaignSession = false;
                PlayerInventoryService.ResetForNewCampaign(notify: true);
                PlayerSkillService.ResetToDefaults(notify: true);
                ZenithProgressionState.Reset(notify: true);
            }
        }
        finally
        {
            isLoadingInternal = false;
        }
    }

    public static void DeleteSaveForTests()
    {
        string path = SavePath;
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            File.Delete(path);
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
        File.WriteAllText(tmpPath, json);
        File.Copy(tmpPath, path, overwrite: true);
        if (File.Exists(tmpPath))
        {
            File.Delete(tmpPath);
        }
    }

    private static bool IsCampaignScene(string sceneName)
    {
        return string.Equals(sceneName, "Stage1_MountainForest", StringComparison.OrdinalIgnoreCase)
            || string.Equals(sceneName, "LavaBossArena", StringComparison.OrdinalIgnoreCase)
            || string.Equals(sceneName, "Stage2_SunburnRidge", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsPositionSaveScene(string sceneName)
    {
        return string.Equals(sceneName, "Stage1_MountainForest", StringComparison.OrdinalIgnoreCase)
            || string.Equals(sceneName, "Stage2_SunburnRidge", StringComparison.OrdinalIgnoreCase);
    }
}
