using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class SunburnCorePlayModeTests
{
    private GameObject testRoot;
    private Light sunLight;
    private PlayerController player;
    private PlayerHealth health;
    private PlayerSunburnController sunburn;
    private SunExposureSensor sensor;

    private IEnumerator SetupMinimalSunArena(bool withOverheadRoof = false)
    {
        Time.timeScale = 1f;
        PlayerInventoryService.ResetToDefaults(notify: false);
        PlayerSkillService.ResetToDefaults(notify: false);

        testRoot = new GameObject("SunburnCoreTestRoot");

        var sunGo = new GameObject("TestSun");
        sunGo.transform.SetParent(testRoot.transform);
        sunGo.transform.rotation = Quaternion.Euler(55f, 35f, 0f);
        sunLight = sunGo.AddComponent<Light>();
        sunLight.type = LightType.Directional;
        sunLight.intensity = 1.6f;

        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "TestFloor";
        floor.transform.SetParent(testRoot.transform);
        floor.transform.position = Vector3.zero;
        floor.transform.localScale = new Vector3(4f, 1f, 4f);

        if (withOverheadRoof)
        {
            var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.name = "TestShadeRoof";
            roof.transform.SetParent(testRoot.transform);
            roof.transform.position = new Vector3(0f, 4.5f, 0f);
            roof.transform.localScale = new Vector3(12f, 0.4f, 12f);
        }

        var playerGo = new GameObject("TestPlayer");
        playerGo.transform.SetParent(testRoot.transform);
        playerGo.transform.position = new Vector3(0f, 0.2f, 0f);
        var cc = playerGo.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        health = playerGo.AddComponent<PlayerHealth>();
        player = playerGo.AddComponent<PlayerController>();
        sensor = playerGo.AddComponent<SunExposureSensor>();
        sunburn = playerGo.AddComponent<PlayerSunburnController>();
        sensor.SetSunLight(sunLight);

        yield return null;
        Physics.SyncTransforms();
        sensor.EvaluateImmediate();
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (testRoot != null)
        {
            Object.Destroy(testRoot);
            testRoot = null;
        }
        SolarFlareBannerBridge.Clear(null);
        PlayerInventoryService.ResetToDefaults(notify: false);
        yield return null;
    }

    [UnityTest]
    public IEnumerator SunExposureSensor_DetectsDirectSunAndOverheadShade()
    {
        yield return SetupMinimalSunArena(withOverheadRoof: false);
        Assert.IsTrue(sensor.IsExposedToSun, "Player standing under open directional sunlight should be exposed.");

        var shade = GameObject.CreatePrimitive(PrimitiveType.Cube);
        shade.name = "DynamicShadeBlocker";
        shade.transform.SetParent(testRoot.transform);
        // Position directly along ray from player chest toward sun (-sunLight.transform.forward)
        Vector3 toSun = -sunLight.transform.forward.normalized;
        shade.transform.position = player.transform.position + Vector3.up * 1.2f + toSun * 4.0f;
        shade.transform.localScale = new Vector3(3.5f, 0.5f, 3.5f);
        Physics.SyncTransforms();

        sensor.EvaluateImmediate();
        Assert.IsFalse(sensor.IsExposedToSun, "Overhead solid collider along -sunLight.forward must shade player.");
        Assert.AreEqual(shade.GetComponent<Collider>(), sensor.LastShadeBlocker);

        Object.Destroy(shade);
        yield return null;
        Physics.SyncTransforms();

        sensor.EvaluateImmediate();
        Assert.IsTrue(sensor.IsExposedToSun, "Removing shade blocker must restore direct sun exposure.");
    }

    [UnityTest]
    public IEnumerator SunburnRates_AndExternalMultiplier_WorkDeterministically()
    {
        yield return SetupMinimalSunArena(withOverheadRoof: false);
        sunburn.ResetState();

        // 5 seconds in base sun (+6/s = 30)
        sunburn.Step(5.0f);
        Assert.That(sunburn.SunburnValue, Is.EqualTo(30f).Within(0.15f));
        Assert.AreEqual(SunburnTier.Stable, sunburn.CurrentTier);

        // Apply Solar Flare x2.5 multiplier for 2 seconds (+6 * 2.5 * 2 = +30 -> 60 -> ScorchedEdge)
        sunburn.SetExternalExposureMultiplier("test_flare", 2.5f);
        sunburn.Step(2.0f);
        Assert.That(sunburn.SunburnValue, Is.EqualTo(60f).Within(0.2f));
        Assert.AreEqual(SunburnTier.ScorchedEdge, sunburn.CurrentTier);
        sunburn.ClearExternalExposureMultiplier("test_flare");

        // Move into shade -> cools at -22/s (2 seconds -> 60 - 44 = 16 -> Stable)
        object shadeToken = new object();
        sunburn.RegisterShadeVolume(shadeToken);
        sunburn.Step(2.0f);
        Assert.That(sunburn.SunburnValue, Is.EqualTo(16f).Within(0.2f));
        Assert.AreEqual(SunburnTier.Stable, sunburn.CurrentTier);
        sunburn.UnregisterShadeVolume(shadeToken);
    }

    [UnityTest]
    public IEnumerator ScorchedEdge_GrantsExactRiskRewardMultipliers()
    {
        yield return SetupMinimalSunArena(withOverheadRoof: false);
        sunburn.SetSunburnForTests(70f);

        Assert.AreEqual(SunburnTier.ScorchedEdge, sunburn.CurrentTier);
        Assert.That(sunburn.DamageMultiplier, Is.EqualTo(1.15f).Within(0.001f));
        Assert.That(sunburn.PostureBreakMultiplier, Is.EqualTo(1.10f).Within(0.001f));
        Assert.That(sunburn.StructureRecoveryMultiplier, Is.EqualTo(0.50f).Within(0.001f));
        Assert.That(player.EffectivePostureBreakMultiplier, Is.EqualTo(1.10f).Within(0.001f));
        Assert.That(player.EffectiveStructureRecoveryMultiplier, Is.EqualTo(0.50f).Within(0.001f));
    }

    [UnityTest]
    public IEnumerator Sunburned_LocksStructureRegen_AndNonLethalBurnNeverKillsPlayer()
    {
        yield return SetupMinimalSunArena(withOverheadRoof: false);

        // Drop player HP low to verify non-lethal floor at 1 HP
        health.TakeDamage(96f); // HP = 4
        Assert.That(health.HP, Is.EqualTo(4f).Within(0.01f));

        sunburn.SetSunburnForTests(100f);
        Assert.AreEqual(SunburnTier.Sunburned, sunburn.CurrentTier);
        Assert.That(sunburn.StructureRecoveryMultiplier, Is.EqualTo(0f).Within(0.001f));
        Assert.That(player.EffectiveStructureRecoveryMultiplier, Is.EqualTo(0f).Within(0.001f));

        // Simulate 3 seconds of burn (4 HP/s * 3 = 12 dmg attempted, must clamp at 1 HP!)
        sunburn.Step(3.0f);
        Assert.IsFalse(health.IsDead, "Sunburn heat burn must NEVER kill player directly.");
        Assert.That(health.HP, Is.EqualTo(1f).Within(0.01f), "Sunburn burn floor must be 1 HP.");

        // Finish remaining 1.2s of 4.0s Sunburned duration -> exits cleanly to ScorchedEdge (~72)
        sunburn.Step(1.2f);
        Assert.AreEqual(SunburnTier.ScorchedEdge, sunburn.CurrentTier);
        Assert.That(sunburn.SunburnValue, Is.LessThan(80f));
    }

    [UnityTest]
    public IEnumerator CombatSkillHooks_ParryAvoidCoolAndPassiveBlockAddsHeat()
    {
        yield return SetupMinimalSunArena(withOverheadRoof: false);
        sunburn.SetSunburnForTests(60f);

        // Parry cools -15 and pauses heat for 1.5s
        sunburn.NotifyPerfectParry();
        Assert.That(sunburn.SunburnValue, Is.EqualTo(45f).Within(0.1f));
        Assert.That(sunburn.HeatPauseTimeRemaining, Is.GreaterThanOrEqualTo(1.45f));

        // During 1.0s in sun, heat must NOT rise because pause is active
        sunburn.Step(1.0f);
        Assert.That(sunburn.SunburnValue, Is.EqualTo(45f).Within(0.1f));

        // Avoid also cools -15
        sunburn.NotifyPerfectAvoid();
        Assert.That(sunburn.SunburnValue, Is.EqualTo(30f).Within(0.1f));

        // Passive block in sunlight adds +8
        sunburn.NotifyPassiveBlock();
        Assert.That(sunburn.SunburnValue, Is.EqualTo(38f).Within(0.1f));
    }

    [UnityTest]
    public IEnumerator Consumables_PoulticeFocusTeaIronSkin_InteractWithSunburn()
    {
        yield return SetupMinimalSunArena(withOverheadRoof: false);
        sunburn.SetSunburnForTests(80f);

        // [1] Herbal Poultice cools -35
        sunburn.NotifyConsumableUsed(0);
        Assert.That(sunburn.SunburnValue, Is.EqualTo(45f).Within(0.1f));

        // [2] Focus Tea grants 5s Cooled immunity (no gain in direct sun)
        sunburn.NotifyConsumableUsed(1);
        Assert.IsTrue(sunburn.IsCooled);
        Assert.That(sunburn.CooledTimeRemaining, Is.EqualTo(5.0f).Within(0.05f));
        sunburn.Step(3.0f);
        Assert.That(sunburn.SunburnValue, Is.EqualTo(45f).Within(0.1f), "Cooled buff must block sun accumulation.");

        // Expire Cooled buff, then use [3] Iron Skin Tonic -> pauses gain for 1.5s
        sunburn.Step(2.5f);
        float beforeIron = sunburn.SunburnValue;
        sunburn.NotifyConsumableUsed(2);
        sunburn.Step(1.2f);
        Assert.That(sunburn.SunburnValue, Is.EqualTo(beforeIron).Within(0.1f), "Iron Skin must pause sun gain.");
    }

    [UnityTest]
    public IEnumerator ExistingDojoScene_HasNoSunburnAndBaselineMultipliersStayOne()
    {
        yield return SceneManager.LoadSceneAsync("ZenithUnity");
        yield return null;

        var dojoPlayer = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(dojoPlayer);
        Assert.IsNull(dojoPlayer.GetComponent<PlayerSunburnController>(), "ZenithUnity must remain free of Sunburn.");
        Assert.That(dojoPlayer.EffectivePostureBreakMultiplier, Is.EqualTo(1.0f).Within(0.001f));
        Assert.That(dojoPlayer.EffectiveStructureRecoveryMultiplier, Is.EqualTo(1.0f).Within(0.001f));

        var hud = Object.FindAnyObjectByType<ZenithGameplayHUD>();
        if (hud != null)
        {
            yield return null;
            Assert.IsFalse(hud.IsSunburnBarVisible, "Sunburn HUD bar must stay hidden in non-Sunburn scenes.");
        }
    }
}
