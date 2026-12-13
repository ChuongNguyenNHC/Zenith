#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// All PlayMode fixtures inherit this temporary default; individual fixtures may override it.
// Tests which load campaign scenes must never write the developer's actual campaign save.
[SetUpFixture]
public sealed class CampaignSaveTestIsolation
{
#if UNITY_EDITOR
    private string previousPath;
    private string isolatedPath;

    [OneTimeSetUp]
    public void IsolateCampaignSave()
    {
        previousPath = ZenithSaveService.EditorTestSavePath;
        isolatedPath = Path.Combine(Application.temporaryCachePath, "zenith-suite-" + Guid.NewGuid() + ".json");
        ZenithSaveService.EditorTestSavePath = isolatedPath;
    }

    [OneTimeTearDown]
    public void RestoreCampaignSavePath()
    {
        ZenithSaveService.SuppressAutoSaveForTests = true;
        ZenithProgressionState.IsCampaignSession = false;
        ZenithSaveService.EditorTestSavePath = isolatedPath;
        ZenithSaveService.DeleteSaveForTests();
        ZenithSaveService.EditorTestSavePath = previousPath;
        ZenithSaveService.SuppressAutoSaveForTests = false;
    }
#endif
}

public sealed class SaveReliabilityPlayModeTests
{
    private string previousPath;
    private string testPath;
    private Scene previousScene;
    private Scene campaignScene;
    private Scene trainingScene;
    private bool ownsTrainingScene;

    [SetUp]
    public void SetUp()
    {
        previousPath = ZenithSaveService.EditorTestSavePath;
        testPath = Path.Combine(Application.temporaryCachePath, "zenith-reliability-" + Guid.NewGuid() + ".json");
        ZenithSaveService.EditorTestSavePath = testPath;
        ZenithSaveService.SuppressAutoSaveForTests = true;
        Time.timeScale = 1f;
        trainingScene = default;
        ownsTrainingScene = false;
        previousScene = SceneManager.GetActiveScene();
        // Empty campaign-named scene exercises the real hooks without importing a whole map.
        string sceneName = new[] { "Stage1_MountainForest", "LavaBossArena" }
            .FirstOrDefault(name => !SceneManager.GetSceneByName(name).isLoaded);
        Assert.IsNotNull(sceneName, "At least one campaign scene must be unloaded for the isolated test.");
        campaignScene = SceneManager.CreateScene(sceneName);
        SceneManager.SetActiveScene(campaignScene);
        ZenithSaveService.StartNewCampaign();
        ZenithSaveService.SuppressAutoSaveForTests = false;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        ZenithSaveService.SuppressAutoSaveForTests = true;
        ZenithProgressionState.IsCampaignSession = false;
        Time.timeScale = 1f;
        // The write-failure test intentionally occupies the temp-file name with an empty directory.
        if (Directory.Exists(testPath + ".tmp")) Directory.Delete(testPath + ".tmp");
        ZenithSaveService.DeleteSaveForTests();
        ZenithSaveService.EditorTestSavePath = previousPath;
        PlayerInventoryService.ResetToDefaults(notify: false);
        PlayerSkillService.ResetToDefaults(notify: false);
        ZenithProgressionState.Reset(notify: false);
        if (previousScene.IsValid() && previousScene.isLoaded) SceneManager.SetActiveScene(previousScene);
        if (ownsTrainingScene && trainingScene.IsValid() && trainingScene.isLoaded) yield return SceneManager.UnloadSceneAsync(trainingScene);
        if (campaignScene.IsValid() && campaignScene.isLoaded) yield return SceneManager.UnloadSceneAsync(campaignScene);
        ZenithSaveService.SuppressAutoSaveForTests = false;
    }

    [TestCase("Stage2_SunburnRidge")]
    [TestCase("Stage2_SunburnGym")]
    public void RetiredMapSave_PreservesProgressAndDiscardsInvalidSpawn(string oldScene)
    {
        Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());
        var data = ZenithSaveService.PeekSaveSummary();
        data.sceneName = data.activeBonfireScene = data.preBossBonfireScene = oldScene;
        data.activeBonfireId = "s2_z1_sun_gate";
        data.preBossBonfireId = "s2_z6_boss_door";
        data.unlockedBonfireIds.Add(data.activeBonfireId);
        data.unlockedBonfireIds.Add("s1_riverside");
        data.hasPlayerPosition = true;
        data.posX = 185f;
        data.hasDefeatedLavaBoss = true;
        data.gold = 762;
        File.WriteAllText(testPath, JsonUtility.ToJson(data));

        var migrated = ZenithSaveService.PeekSaveSummary();
        Assert.IsFalse(migrated.hasPlayerPosition);
        Assert.IsTrue(ZenithSaveService.LoadSavedProgress(out var scene));
        Assert.AreEqual("Stage1_MountainForest", scene);
        Assert.AreEqual(762, PlayerInventoryService.Gold);
        Assert.IsTrue(ZenithProgressionState.HasDefeatedLavaBoss);
        Assert.IsFalse(BonfireCheckpointService.IsUnlocked(data.activeBonfireId));
        Assert.IsTrue(BonfireCheckpointService.IsUnlocked("s1_riverside"));
        Assert.AreEqual(BonfireCatalog.S1MasterHermitageId, BonfireCheckpointService.ActiveBonfireId);
        Assert.AreEqual(BonfireCatalog.S1BossDoorId, BonfireCheckpointService.PreBossBonfireId);
        Assert.AreEqual(scene, BonfireCheckpointService.PreBossBonfireScene);
    }

    [Test]
    public void AtomicReplacement_RetainsPreviousGoodSave_AndRemovesTemporaryFile()
    {
        Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());
        PlayerInventoryService.AddResources(100);
        Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());

        Assert.AreEqual(450, ZenithSaveService.PeekSaveSummary().gold);
        Assert.AreEqual(350, JsonUtility.FromJson<ZenithSaveData>(File.ReadAllText(testPath + ".bak")).gold);
        Assert.IsFalse(File.Exists(testPath + ".tmp"));
    }

    [Test]
    public void FailedWrite_PreservesPrimaryAndBackup()
    {
        Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());
        PlayerInventoryService.AddResources(100);
        Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());
        string primary = File.ReadAllText(testPath);
        string backup = File.ReadAllText(testPath + ".bak");
        Directory.CreateDirectory(testPath + ".tmp");
        PlayerInventoryService.AddResources(100);
        LogAssert.Expect(LogType.Error, new Regex(@"\[ZenithSaveService\] SaveCurrentProgress failed:"));

        Assert.IsFalse(ZenithSaveService.SaveCurrentProgress());
        Assert.AreEqual(primary, File.ReadAllText(testPath));
        Assert.AreEqual(backup, File.ReadAllText(testPath + ".bak"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void MissingOrCorruptPrimary_LoadsBackup_AndRecoveryKeepsGoodBackup(bool missing)
    {
        Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());
        PlayerInventoryService.AddResources(100);
        Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());
        if (missing) File.Delete(testPath);
        else File.WriteAllText(testPath, "{interrupted-write");

        Assert.IsTrue(ZenithSaveService.HasSaveFile, "Continue should still be available from the good backup.");
        Assert.IsTrue(ZenithSaveService.LoadSavedProgress(out string scene));
        Assert.AreEqual(campaignScene.name, scene);
        Assert.AreEqual(350, PlayerInventoryService.Gold);

        PlayerInventoryService.AddResources(25);
        Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());
        Assert.AreEqual(375, ZenithSaveService.PeekSaveSummary().gold);
        Assert.AreEqual(350, JsonUtility.FromJson<ZenithSaveData>(File.ReadAllText(testPath + ".bak")).gold);
    }

    [TestCase("")]
    [TestCase("{broken")]
    [TestCase("{}")]
    [TestCase("null")]
    public void InvalidSaveWithoutBackup_DoesNotOfferContinueOrReplaceSession(string json)
    {
        File.WriteAllText(testPath, json);
        PlayerInventoryService.AddResources(77);
        Assert.IsFalse(ZenithSaveService.HasSaveFile);
        Assert.IsFalse(ZenithSaveService.LoadSavedProgress(out _));
        Assert.AreEqual(427, PlayerInventoryService.Gold);
        Assert.AreEqual(json, File.ReadAllText(testPath));
    }

    [Test]
    public void FutureSaveVersion_IsRejectedWithoutChangingIt()
    {
        Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());
        var future = ZenithSaveService.PeekSaveSummary();
        future.version = 99;
        string json = JsonUtility.ToJson(future);
        File.WriteAllText(testPath, json);
        Assert.IsFalse(ZenithSaveService.HasSaveFile);
        Assert.IsFalse(ZenithSaveService.LoadSavedProgress(out _));
        Assert.AreEqual(json, File.ReadAllText(testPath));
    }

    [UnityTest]
    public IEnumerator InventoryTransactions_AutoSaveOncePerFrame_EvenWhilePaused()
    {
        int writes = 0;
        Action<bool> countWrites = ok => { if (ok) writes++; };
        ZenithSaveService.OnGameSaved += countWrites;
        try
        {
            PlayerInventoryService.TryUnlockAccessory("jade_pendant");
            PlayerInventoryService.AddResources(5000, 20, 20, 20);
            Assert.IsTrue(PlayerInventoryService.TryEquipAccessory("jade_pendant", out _));
            Assert.IsTrue(PlayerInventoryService.TryUpgradeAccessory("jade_pendant", out _));
            Assert.IsTrue(PlayerInventoryService.TryConsumeItem(0));
            // Chest code may mark ownership after the loot event; end-of-frame saving
            // must include it so Continue cannot award the same chest a second time.
            PlayerInventoryService.MarkChestOpened("save-reliability-chest");
            int expectedGold = PlayerInventoryService.Gold;
            int expectedStone = PlayerInventoryService.StoneTier1;
            int expectedLevel = PlayerInventoryService.FindAccessory("jade_pendant").level;
            Time.timeScale = 0f;
            Assert.AreEqual(0, writes, "No intermediate transaction should reach disk.");
            yield return null;
            yield return null;

            var saved = ZenithSaveService.PeekSaveSummary();
            Assert.IsNotNull(saved);
            Assert.AreEqual(1, writes);
            Assert.AreEqual(expectedGold, saved.gold);
            Assert.AreEqual(expectedStone, saved.stoneTier1);
            Assert.AreEqual(1, saved.consumableCounts[0]);
            Assert.Contains("save-reliability-chest", saved.openedChestIds);
            var pendant = saved.accessories.Single(a => a.id == "jade_pendant");
            Assert.IsTrue(pendant.isEquipped);
            Assert.AreEqual(expectedLevel, pendant.level);

            Assert.IsTrue(PlayerInventoryService.TryUnequipAccessory("jade_pendant", out _));
            yield return null;
            yield return null;
            Assert.AreEqual(2, writes);
            Assert.IsFalse(ZenithSaveService.PeekSaveSummary().accessories.Single(a => a.id == "jade_pendant").isEquipped);
        }
        finally
        {
            ZenithSaveService.OnGameSaved -= countWrites;
        }
    }

    [UnityTest]
    public IEnumerator LearningSkill_CommitsCostAndLearnedSkillTogether()
    {
        PlayerInventoryService.AddResources(5000);
        Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());
        int writes = 0;
        Action<bool> countWrites = ok => { if (ok) writes++; };
        ZenithSaveService.OnGameSaved += countWrites;
        try
        {
            Assert.IsTrue(PlayerSkillService.TryLearnSkill("five_inch_punch", out _));
            Assert.AreEqual(0, writes);
            yield return null;
            yield return null;
            Assert.AreEqual(1, writes);
            var saved = ZenithSaveService.PeekSaveSummary();
            Assert.Contains("five_inch_punch", saved.learnedSkillIds);
            Assert.AreEqual(PlayerInventoryService.Gold, saved.gold);
            Assert.AreEqual(5350, JsonUtility.FromJson<ZenithSaveData>(File.ReadAllText(testPath + ".bak")).gold);
        }
        finally
        {
            ZenithSaveService.OnGameSaved -= countWrites;
        }
    }

    [UnityTest]
    public IEnumerator TrainingSession_DoesNotOverwriteCampaignSave()
    {
        Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());
        string original = File.ReadAllText(testPath);
        trainingScene = SceneManager.GetSceneByName("ZenithUnity");
        if (!trainingScene.isLoaded)
        {
            trainingScene = SceneManager.CreateScene("ZenithUnity");
            ownsTrainingScene = true;
        }
        SceneManager.SetActiveScene(trainingScene);
        ZenithSaveService.PrepareTrainingSession();
        PlayerInventoryService.AddResources(2000);
        PlayerInventoryService.TryConsumeItem(0);
        yield return null;
        yield return null;
        Assert.AreEqual(original, File.ReadAllText(testPath));
    }

    [Test]
    public void ApplicationPause_FlushesPendingInventoryBeforeNextFrame()
    {
        PlayerInventoryService.AddResources(91);
        var lifecycle = UnityEngine.Object.FindAnyObjectByType<ZenithSaveLifecycle>();
        Assert.IsNotNull(lifecycle);
        lifecycle.SendMessage("OnApplicationPause", true);
        Assert.AreEqual(441, ZenithSaveService.PeekSaveSummary().gold);
    }
}
#endif
