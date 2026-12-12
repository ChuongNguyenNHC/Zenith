using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class Stage1SunburnOptimizationAndSifuUIPlayModeTests
{
    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (InventoryPanelUI.IsVisible && InventoryPanelUI.Instance != null)
        {
            InventoryPanelUI.Instance.SetOpen(null, false);
        }
        if (PauseMenuController.IsPaused && PauseMenuController.Instance != null)
        {
            PauseMenuController.Instance.Resume();
        }
        Time.timeScale = 1f;
        yield return null;
    }

    private static IEnumerator LoadStage1AndWait()
    {
        Time.timeScale = 1f;
        PlayerInventoryService.ResetToDefaults(notify: false);
        yield return SceneManager.LoadSceneAsync("Stage1_MountainForest");

        float timeout = 15f;
        while ((ZenithGameplayHUD.Instance == null || Object.FindAnyObjectByType<PlayerController>() == null) && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        yield return null;
        yield return null;
    }

    [UnityTest]
    public IEnumerator Stage1_PlayerHasActiveSunburn_AndZeroEnemiesHaveSunburn()
    {
        yield return LoadStage1AndWait();

        var player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player, "PlayerController missing in Stage1_MountainForest.");
        Assert.IsNotNull(player.Sunburn, "PlayerSunburnController must be active on Player in Stage 1.");
        Assert.IsTrue(player.Sunburn.IsActive, "PlayerSunburnController must be enabled/active in Stage 1.");
        Assert.IsNotNull(player.GetComponent<SunExposureSensor>(), "SunExposureSensor missing on Stage 1 Player.");

        var flare = Object.FindAnyObjectByType<SolarFlareController>();
        Assert.IsNotNull(flare, "SolarFlareController must exist in Stage 1.");

        // HUD automatically reveals the Sunburn gauge when PlayerSunburnController is active
        Assert.IsTrue(ZenithGameplayHUD.Instance.IsSunburnBarVisible,
            "ZenithGameplayHUD must show the Sunburn gauge in Stage 1.");

        // Strictly Player-Only invariant: 0 enemies have Sunburn components
        var enemies = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Include);
        Assert.GreaterOrEqual(enemies.Length, 20);
        foreach (var e in enemies)
        {
            Assert.IsNull(e.GetComponent<PlayerSunburnController>(), $"Enemy '{e.name}' must not have Sunburn.");
            Assert.IsNull(e.GetComponent<SunExposureSensor>(), $"Enemy '{e.name}' must not have SunExposureSensor.");
        }
    }

    [UnityTest]
    public IEnumerator Stage1_SpawnAndSuFuAreShaded_WhileOpenClearingBuildsSunburn()
    {
        yield return LoadStage1AndWait();

        var player = Object.FindAnyObjectByType<PlayerController>();
        var sunburn = player.Sunburn;
        var sensor = player.GetComponent<SunExposureSensor>();
        var cc = player.GetComponent<CharacterController>();

        // 1. Spawn is safely shaded under the Spawn Shade Pergola
        Physics.SyncTransforms();
        sensor.EvaluateImmediate();
        Assert.IsFalse(sensor.IsExposedToSun,
            $"Player Spawn {player.transform.position} must be shaded under the Spawn pergola!");

        // 2. Master SuFu courtyard is safely shaded
        if (cc != null) cc.enabled = false;
        player.transform.position = new Vector3(-8.2f, player.transform.position.y, -153.8f);
        if (cc != null) cc.enabled = true;
        Physics.SyncTransforms();
        sensor.EvaluateImmediate();
        Assert.IsFalse(sensor.IsExposedToSun, "Master SuFu courtyard must be shaded.");

        // 3. Teleport into open sunlit road/clearing (no canopy directly overhead) -> builds Sunburn heat!
        Vector3 sunlitProbe = new Vector3(10.0f, 10.0f, -134.0f);
        if (Physics.Raycast(new Vector3(sunlitProbe.x, 80f, sunlitProbe.z), Vector3.down, out RaycastHit hit, 140f, ~0, QueryTriggerInteraction.Ignore))
        {
            sunlitProbe.y = hit.point.y + 1.0f;
        }
        if (cc != null) cc.enabled = false;
        player.transform.position = sunlitProbe;
        if (cc != null) cc.enabled = true;
        Physics.SyncTransforms();
        sensor.EvaluateImmediate();

        // If a tree happens to shade (10,-134), probe a small grid in open clearing Z1/Z4
        if (!sensor.IsExposedToSun)
        {
            Vector2[] fallbacks =
            {
                new Vector2(20f, -118f),
                new Vector2(0f, 38f),
                new Vector2(0f, 168f),
                new Vector2(6f, -138f)
            };
            foreach (var fb in fallbacks)
            {
                float gy = 3f;
                if (Physics.Raycast(new Vector3(fb.x, 80f, fb.y), Vector3.down, out RaycastHit h2, 140f, ~0, QueryTriggerInteraction.Ignore))
                    gy = h2.point.y;
                if (cc != null) cc.enabled = false;
                player.transform.position = new Vector3(fb.x, gy + 1.0f, fb.y);
                if (cc != null) cc.enabled = true;
                Physics.SyncTransforms();
                sensor.EvaluateImmediate();
                if (sensor.IsExposedToSun) break;
            }
        }

        Assert.IsTrue(sensor.IsExposedToSun, "Open Stage 1 sunlit clearing must expose Player to direct sunlight.");
        sunburn.ResetState();
        sunburn.Step(5.0f);
        Assert.GreaterOrEqual(sunburn.SunburnValue, 25f, "Standing 5s in open Stage 1 sunlight must build >= 25 Sunburn heat.");
    }

    [UnityTest]
    public IEnumerator Stage1_WaterJars_KunaiCanopies_AndSunburnRelicChests_ExistAndFunction()
    {
        yield return LoadStage1AndWait();

        // 1. Cooling Water Jars shatter into CooledPuddles
        var jars = Object.FindObjectsByType<WaterJarInteractable>(FindObjectsInactive.Exclude);
        Assert.GreaterOrEqual(jars.Length, 12, "Stage 1 must have >= 12 Ceramic Cooling Water Jars.");
        var puddle = jars[0].Shatter();
        Assert.IsNotNull(puddle, "Shattering a Stage 1 Water Jar must spawn a CooledPuddle.");
        Assert.IsTrue(jars[0].IsBroken);

        // 2. Kunai-Releasable Shade Canopies deploy cleanly on rope-anchor hit
        var canopies = Object.FindObjectsByType<SunShadeCanopy>(FindObjectsInactive.Exclude);
        var rolledCanopies = canopies.Where(c => !c.IsDeployed).ToArray();
        Assert.GreaterOrEqual(rolledCanopies.Length, 6, "Stage 1 must have >= 6 rolled Kunai Shade Canopies.");
        var targetCanopy = rolledCanopies[0];
        Assert.IsNotNull(targetCanopy.RopeAnchor, "Rolled Stage 1 canopy must have a CanopyRopeAnchor.");
        targetCanopy.RopeAnchor.TakeHit(Vector3.forward, 4f);
        Assert.IsTrue(targetCanopy.IsDeployed, "Striking CanopyRopeAnchor must deploy Stage 1 SunShadeCanopy.");

        // 3. Both Sunburn Relics (jade_sun_fan + solar_crown_ring) are obtainable in Stage 1 chests!
        var chests = Object.FindObjectsByType<LootChest>(FindObjectsInactive.Include);
        bool hasJadeFan = chests.Any(c => c.ChestId == "stage1_sunburn_jade_fan");
        bool hasSolarRing = chests.Any(c => c.ChestId == "stage1_sunburn_solar_ring");
        Assert.IsTrue(hasJadeFan, "Stage 1 must include the Jade Sun Fan Sunburn relic chest.");
        Assert.IsTrue(hasSolarRing, "Stage 1 must include the Solar Crown Ring Sunburn relic chest.");
    }

    [UnityTest]
    public IEnumerator Stage1_MapBoundaryBarriers_AndClamp_PreventEscapingMap()
    {
        yield return LoadStage1AndWait();

        var barrierRoot = GameObject.Find("Stage1_MapBoundaryBarriers");
        Assert.IsNotNull(barrierRoot, "Stage1_MapBoundaryBarriers root missing in Stage 1.");

        var wallColliders = barrierRoot.GetComponentsInChildren<BoxCollider>(false);
        Assert.GreaterOrEqual(wallColliders.Length, 4, "Stage 1 must have 4 solid perimeter boundary walls.");

        var clamp = barrierRoot.GetComponent<MapBoundaryClamp>();
        Assert.IsNotNull(clamp, "MapBoundaryClamp failsafe missing on Stage1_MapBoundaryBarriers.");

        // Push player outside map bounds and verify MapBoundaryClamp brings them right back in on LateUpdate
        var player = Object.FindAnyObjectByType<PlayerController>();
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.position = new Vector3(310f, 8f, -310f);
        if (cc != null) cc.enabled = true;

        yield return null;
        yield return null;

        Vector3 clamped = player.transform.position;
        Assert.LessOrEqual(Mathf.Abs(clamped.x), 232f, $"Player X ({clamped.x}) was not clamped inside Stage 1 bounds.");
        Assert.LessOrEqual(Mathf.Abs(clamped.z), 232f, $"Player Z ({clamped.z}) was not clamped inside Stage 1 bounds.");
    }

    [UnityTest]
    public IEnumerator Stage1_PerformanceOptimizer_CapsActivePointLightsAndFarClip()
    {
        yield return LoadStage1AndWait();

        var optimizer = Object.FindAnyObjectByType<StagePerformanceOptimizer>();
        Assert.IsNotNull(optimizer, "StagePerformanceOptimizer missing in Stage 1.");
        optimizer.EvaluateProximityNow();
        yield return null;

        Assert.LessOrEqual(optimizer.ActiveManagedLights, optimizer.MaxActivePointLights,
            "Active managed point lights must not exceed MaxActivePointLights.");

        int activeNonDirLights = 0;
        int shadowCastingPointLights = 0;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
        {
            if (l == null || !l.enabled || l.type == LightType.Directional) continue;
            activeNonDirLights++;
            if (l.shadows != LightShadows.None) shadowCastingPointLights++;
        }

        Assert.LessOrEqual(activeNonDirLights, 18,
            $"Too many simultaneous active point lights in Stage 1 ({activeNonDirLights}); expected <= 18 after proximity culling (down from 135).");
        Assert.AreEqual(0, shadowCastingPointLights, "Point lights in Stage 1 must not cast shadows.");
        Assert.LessOrEqual(Camera.main.farClipPlane, 280f, "Camera farClipPlane must be tightened for open-valley performance.");
    }

    [UnityTest]
    public IEnumerator SifuUI_InventoryPanel_HasCrispOpaqueBackdrop_AndBarlowCondensedFont()
    {
        yield return LoadStage1AndWait();

        var player = Object.FindAnyObjectByType<PlayerController>();
        var inv = InventoryPanelUI.EnsureInstance();
        Assert.IsNotNull(inv, "InventoryPanelUI missing in Stage 1.");
        inv.SetOpen(player, true);
        yield return null;
        yield return null;

        // Verify Inventory backdrop & window are crisp and solid (zero blurry translucent see-through!)
        var backdropTf = inv.transform.Find("InventoryCanvas/Backdrop");
        Assert.IsNotNull(backdropTf, "InventoryCanvas/Backdrop missing after InventoryPanelUI.SetOpen(true).");
        var backdropImg = backdropTf.GetComponent<Image>();
        Assert.IsNotNull(backdropImg, "Inventory Backdrop Image missing.");
        Assert.GreaterOrEqual(backdropImg.color.a, 0.90f,
            $"Inventory Backdrop alpha ({backdropImg.color.a:0.00}) must be >= 0.90 so background doesn't blur through.");

        // Verify zero legacy CormorantGaramond remains in the entire loaded Stage 1 UI, and BarlowCondensed is live!
        var allTexts = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include);
        int barlowCount = 0;
        foreach (var t in allTexts)
        {
            if (t == null || t.font == null) continue;
            Assert.IsFalse(t.font.name.IndexOf("CormorantGaramond", StringComparison.OrdinalIgnoreCase) >= 0,
                $"Legacy font '{t.font.name}' still found on '{t.gameObject.name}'.");
            if (t.font.name.IndexOf("BarlowCondensed", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                barlowCount++;
            }
        }
        Assert.Greater(barlowCount, 0, "Expected BarlowCondensed-ExtraBold SDF to be actively used in UI.");

        inv.SetOpen(player, false);
        yield return null;
    }
}
