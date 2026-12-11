using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class Stage2SunburnMapPlayModeTests
{
    [UnityTearDown]
    public IEnumerator TearDown()
    {
        SolarFlareBannerBridge.Clear(null);
        Time.timeScale = 1f;
        yield return null;
    }

    [UnityTest]
    public IEnumerator Stage2SunburnRidge_LoadsCleanly_PlayerSunburnHudAndEnvMechanicsWorkEndToEnd()
    {
        yield return SceneManager.LoadSceneAsync("Stage2_SunburnRidge");
        yield return null;
        Physics.SyncTransforms();

        // Core actors & environment systems exist
        var terrain = Object.FindAnyObjectByType<Terrain>();
        Assert.IsNotNull(terrain, "Terrain missing in Stage2_SunburnRidge.");
        Assert.AreEqual(Stage2ZoneManifest.HeightmapResolution, terrain.terrainData.heightmapResolution);

        var player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player, "PlayerController missing in Stage2_SunburnRidge.");

        var sunburn = player.GetComponent<PlayerSunburnController>();
        var sensor = player.GetComponent<SunExposureSensor>();
        Assert.IsNotNull(sunburn, "PlayerSunburnController missing on Player in Stage2_SunburnRidge.");
        Assert.IsNotNull(sensor, "SunExposureSensor missing on Player in Stage2_SunburnRidge.");
        Assert.IsTrue(sunburn.IsActive, "Sunburn must be active in Stage2_SunburnRidge.");

        // Strictly player-only Sunburn
        Assert.AreEqual(1, Object.FindObjectsByType<PlayerSunburnController>(FindObjectsInactive.Include).Length);

        // Verify environmental systems present across all 6 zones
        var flare = Object.FindAnyObjectByType<SolarFlareController>();
        Assert.IsNotNull(flare, "SolarFlareController missing in Stage2_SunburnRidge.");

        var canopies = Object.FindObjectsByType<SunShadeCanopy>(FindObjectsInactive.Exclude);
        Assert.GreaterOrEqual(canopies.Length, 8, "Stage 2 must contain deployed & Kunai-releasable shade canopies.");

        var jars = Object.FindObjectsByType<WaterJarInteractable>(FindObjectsInactive.Exclude);
        Assert.GreaterOrEqual(jars.Length, 16, "Stage 2 must contain breakable water jars across all zones.");

        var mirrors = Object.FindObjectsByType<BronzeSunMirror>(FindObjectsInactive.Exclude);
        Assert.GreaterOrEqual(mirrors.Length, 2, "Zone 4 must contain Bronze Sun Mirrors.");

        var gates = Object.FindObjectsByType<SunSealGate>(FindObjectsInactive.Exclude);
        Assert.GreaterOrEqual(gates.Length, 1, "Zone 4 must contain a Solar Seal Gate.");

        var sundials = Object.FindObjectsByType<SundialGnomonRotator>(FindObjectsInactive.Exclude);
        Assert.GreaterOrEqual(sundials.Length, 2, "Zone 5 Wind Tower and Zone 6 Sundial Arena must exist.");

        var chests = Object.FindObjectsByType<LootChest>(FindObjectsInactive.Exclude);
        Assert.GreaterOrEqual(chests.Length, 6, "Stage 2 must contain loot chests across zones.");

        // Verify real-world Sun -> Shade sensing using actual Zone 1 terrain & deployed pergola!
        sensor.EvaluateImmediate();
        Assert.IsTrue(sensor.IsExposedToSun, "Player at Zone 1 open Spawn should start in direct sunlight.");

        // Walk/teleport player directly underneath Zone 1 West Pergola shade shadow
        SunShadeCanopy z1Pergola = null;
        foreach (var c in canopies)
        {
            if (c.name.Contains("Z1_Pergola_West")) { z1Pergola = c; break; }
        }
        Assert.IsNotNull(z1Pergola, "Z1_Pergola_West_5x5m missing.");
        Assert.IsTrue(z1Pergola.IsDeployed);

        // Compute shadow center on ground directly cast by overhead canopy along sun forward
        Vector3 canopyCenter = z1Pergola.transform.position + Vector3.up * z1Pergola.CanopyHeight;
        Vector3 sunFwd = RenderSettings.sun.transform.forward.normalized;
        float tGround = (z1Pergola.transform.position.y + 1.2f - canopyCenter.y) / sunFwd.y;
        Vector3 shadowChestPos = canopyCenter + sunFwd * tGround;
        float groundY = terrain.SampleHeight(shadowChestPos) + terrain.transform.position.y;

        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.position = new Vector3(shadowChestPos.x, groundY + 0.2f, shadowChestPos.z);
        if (cc != null) cc.enabled = true;
        Physics.SyncTransforms();

        sensor.EvaluateImmediate();
        Assert.IsFalse(sensor.IsExposedToSun, "Standing inside the real directional shadow of Z1_Pergola_West must shade player!");

        // Verify HUD Sunburn bar activates cleanly on Stage 2
        yield return null;
        var hud = Object.FindAnyObjectByType<ZenithGameplayHUD>();
        Assert.IsNotNull(hud, "ZenithGameplayHUD missing in Stage2_SunburnRidge.");
        Assert.IsTrue(hud.IsSunburnBarVisible, "Sunburn HUD bar must be visible in Stage2_SunburnRidge.");
    }
}
