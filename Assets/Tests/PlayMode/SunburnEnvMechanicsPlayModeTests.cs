using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class SunburnEnvMechanicsPlayModeTests
{
    private GameObject testRoot;
    private Light sunLight;
    private PlayerController player;
    private PlayerSunburnController sunburn;
    private SunExposureSensor sensor;

    private static readonly Vector3 ArenaOrigin = new Vector3(0f, 320f, 0f);

    private IEnumerator SetupOpenSunTestBed()
    {
        Time.timeScale = 1f;
        PlayerInventoryService.ResetToDefaults(notify: false);
        testRoot = new GameObject("SunburnEnvTestRoot");
        testRoot.transform.position = ArenaOrigin;

        var sunGo = new GameObject("EnvTestSun");
        sunGo.transform.SetParent(testRoot.transform, false);
        // High noon overhead angled slightly so shadow falls directly under overhead objects
        sunGo.transform.rotation = Quaternion.Euler(85f, 0f, 0f);
        sunLight = sunGo.AddComponent<Light>();
        sunLight.type = LightType.Directional;
        sunLight.intensity = 1.6f;

        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "EnvTestFloor";
        floor.transform.SetParent(testRoot.transform, false);
        floor.transform.localPosition = Vector3.zero;
        floor.transform.localScale = new Vector3(8f, 1f, 8f);

        var playerGo = new GameObject("EnvTestPlayer");
        playerGo.transform.SetParent(testRoot.transform, false);
        playerGo.transform.localPosition = new Vector3(0f, 0.2f, 0f);
        var cc = playerGo.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        playerGo.AddComponent<PlayerHealth>();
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
        foreach (var p in Object.FindObjectsByType<CooledPuddle>(FindObjectsInactive.Include))
        {
            if (p != null) Object.Destroy(p.gameObject);
        }
        foreach (var k in Object.FindObjectsByType<ThrowingKunaiProjectile>(FindObjectsInactive.Include))
        {
            if (k != null) Object.Destroy(k.gameObject);
        }
        if (testRoot != null)
        {
            Object.Destroy(testRoot);
            testRoot = null;
        }
        SolarFlareBannerBridge.Clear(null);
        yield return null;
    }

    [UnityTest]
    public IEnumerator SolarFlareController_CyclesAndAppliesExposureMultiplier()
    {
        yield return SetupOpenSunTestBed();

        var flareGo = new GameObject("SolarFlare");
        flareGo.transform.SetParent(testRoot.transform);
        var flare = flareGo.AddComponent<SolarFlareController>();
        flare.SetAutoRun(false);
        flare.SetSunLight(sunLight);
        flare.ConfigureTimings(calmSec: 2f, telegraphSec: 1f, activeSec: 2f, exposureMul: 2.5f);

        Assert.AreEqual(SolarFlarePhase.Calm, flare.CurrentPhase);
        Assert.That(flare.CurrentMultiplier, Is.EqualTo(1.0f).Within(0.01f));

        // Advance into Telegraph
        flare.Step(2.2f);
        Assert.AreEqual(SolarFlarePhase.Telegraph, flare.CurrentPhase);
        Assert.IsTrue(SolarFlareBannerBridge.TryGetActiveFlare(out var bridgedPhase, out _));
        Assert.AreEqual(SolarFlarePhase.Telegraph, bridgedPhase);

        // Advance into Active -> must apply x2.5 multiplier to player sunburn
        flare.Step(1.1f);
        Assert.AreEqual(SolarFlarePhase.Active, flare.CurrentPhase);
        Assert.That(sunburn.EffectiveExposureMultiplier, Is.EqualTo(2.5f).Within(0.05f));

        // Advance back to Calm -> multiplier resets to 1.0
        flare.Step(2.1f);
        Assert.AreEqual(SolarFlarePhase.Calm, flare.CurrentPhase);
        Assert.That(sunburn.EffectiveExposureMultiplier, Is.EqualTo(1.0f).Within(0.05f));
    }

    [UnityTest]
    public IEnumerator KunaiProjectile_ReleasesRolledCanopy_AndShadesPlayer()
    {
        yield return SetupOpenSunTestBed();

        var canopyGo = new GameObject("RolledCanopy");
        canopyGo.transform.SetParent(testRoot.transform, false);
        canopyGo.transform.localPosition = Vector3.zero;
        var canopy = canopyGo.AddComponent<SunShadeCanopy>();
        canopy.Configure(deployedOnStart: false, new Vector2(6f, 6f), 3.6f, withPosts: true);

        yield return null;
        Physics.SyncTransforms();

        // Rolled up -> player beneath is still in direct sun
        Assert.IsFalse(canopy.IsDeployed);
        sensor.EvaluateImmediate();
        Assert.IsTrue(sensor.IsExposedToSun, "Player under rolled-up canopy must still be exposed to sun.");

        // Throw real 3D ThrowingKunaiProjectile directly at CanopyRopeAnchor
        Assert.IsNotNull(canopy.RopeAnchor);
        Vector3 anchorPos = canopy.RopeAnchor.transform.position;
        Vector3 spawnPos = anchorPos + Vector3.back * 5.0f;
        Vector3 aimDir = (anchorPos - spawnPos).normalized;
        ThrowingKunaiProjectile.Spawn(
            null, spawnPos, aimDir, player.transform, null,
            34f, 20f, 0f, false, null, null, null);

        float deadline = Time.realtimeSinceStartup + 2.0f;
        while (!canopy.IsDeployed && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }

        Assert.IsTrue(canopy.IsDeployed, "ThrowingKunaiProjectile hitting CanopyRopeAnchor must deploy canopy.");
        Assert.IsTrue(canopy.RopeAnchor.IsReleased);

        // Let unfurl animation finish and verify real shade via SunExposureSensor
        yield return new WaitForSeconds(0.42f);
        Physics.SyncTransforms();
        sensor.EvaluateImmediate();
        Assert.IsFalse(sensor.IsExposedToSun, "Deployed SunShadeCanopy must shade player directly underneath.");
    }

    [UnityTest]
    public IEnumerator WaterJar_ShattersByKunai_SpawnsCooledPuddle_AndBoostsThunderRadius()
    {
        yield return SetupOpenSunTestBed();
        sunburn.SetSunburnForTests(75f);

        var jarGo = new GameObject("WaterJar");
        jarGo.transform.SetParent(testRoot.transform, false);
        jarGo.transform.localPosition = new Vector3(0f, 0f, 1.4f); // within puddle radius 2.8m of player at local (0,0,0)
        var jar = jarGo.AddComponent<WaterJarInteractable>();

        yield return null;
        Physics.SyncTransforms();

        // Launch Kunai at jar
        Vector3 jarCenter = jar.transform.position + Vector3.up * 0.55f;
        Vector3 spawnPos = jarCenter + Vector3.right * 4.5f;
        ThrowingKunaiProjectile.Spawn(
            null, spawnPos, (jarCenter - spawnPos).normalized, player.transform, null,
            34f, 20f, 0f, false, null, null, null);

        float deadline = Time.realtimeSinceStartup + 2.0f;
        while (!jar.IsBroken && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }

        Assert.IsTrue(jar.IsBroken, "Kunai must shatter WaterJarInteractable.");
        Assert.IsNotNull(jar.LastSpawnedPuddle, "Shattered water jar must spawn a CooledPuddle.");

        // Puddle contact immediately cools -50 Sunburn and applies 4s Cooled buff
        yield return null;
        jar.LastSpawnedPuddle.CheckPlayerContact();
        Assert.That(sunburn.SunburnValue, Is.LessThanOrEqualTo(26f), "CooledPuddle must cool at least 50 Sunburn.");
        Assert.IsTrue(sunburn.IsCooled, "CooledPuddle must apply Cooled immunity buff.");
        Assert.That(sunburn.CooledTimeRemaining, Is.GreaterThanOrEqualTo(3.5f));

        // Thunder Ring Tier 2 wet shockwave synergy boosts 3.2m -> 5.4m
        bool wetBoost = CooledPuddle.TryGetWetShockwaveBonus(player.transform.position, 3.2f, out float boostedRadius);
        Assert.IsTrue(wetBoost, "Standing near active CooledPuddle must activate Thunder Ring wet synergy.");
        Assert.That(boostedRadius, Is.EqualTo(CooledPuddle.WetThunderBoostedRadius).Within(0.01f));
    }

    [UnityTest]
    public IEnumerator BronzeSunMirror_AlignedBeamUnlocksSunSealGate()
    {
        yield return SetupOpenSunTestBed();

        var mirrorGo = new GameObject("BronzeMirror");
        mirrorGo.transform.SetParent(testRoot.transform, false);
        mirrorGo.transform.localPosition = new Vector3(0f, 0f, 4f);
        var mirror = mirrorGo.AddComponent<BronzeSunMirror>();
        mirror.SetSunLight(sunLight);
        mirror.Configure(startYawDeg: 90f, stepDeg: 45f, maxDist: 30f); // initially aimed +X (away from gate at +Z)

        var gateGo = new GameObject("SolarSealGate");
        gateGo.transform.SetParent(testRoot.transform, false);
        gateGo.transform.localPosition = new Vector3(0f, 0f, 14f);
        var gate = gateGo.AddComponent<SunSealGate>();
        gate.Configure(new Vector3(3.4f, 3.6f, 0.7f), chargeDuration: 1.2f);

        yield return null;
        Physics.SyncTransforms();

        // Misaligned -> gate remains locked
        mirror.UpdateBeam(0.5f);
        Assert.IsTrue(mirror.IsSunlit, "Open-sky BronzeSunMirror must detect sunlight.");
        Assert.IsFalse(gate.IsUnlocked);

        // Rotate mirror to face +Z (yaw 0°) -> beam hits gate and unlocks after 1.2s
        mirror.SetYawImmediate(0f);
        Physics.SyncTransforms();
        mirror.UpdateBeam(0.7f);
        Assert.AreEqual(gate, mirror.CurrentHitGate);
        Assert.IsFalse(gate.IsUnlocked);

        mirror.UpdateBeam(0.6f);
        Assert.IsTrue(gate.IsUnlocked, "Holding mirror sunbeam for 1.2s must unlock SunSealGate.");
        Assert.IsFalse(gate.GetComponentInChildren<Collider>().enabled, "Unlocked SunSealGate blocker collider must disable.");
    }

    [UnityTest]
    public IEnumerator SundialGnomonRotator_SweepsRealShadeAcrossStationaryPlayer()
    {
        yield return SetupOpenSunTestBed();

        // Place stationary player at local (0, 0.2, 8) cleanly with CharacterController disabled
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.localPosition = new Vector3(0f, 0.2f, 8f);
        if (cc != null) cc.enabled = true;

        var sundialGo = new GameObject("Zone6Sundial");
        sundialGo.transform.SetParent(testRoot.transform, false);
        sundialGo.transform.localPosition = Vector3.zero;
        var sundial = sundialGo.AddComponent<SundialGnomonRotator>();
        sundial.Configure(degPerSec: 18f, length: 16f, width: 4.5f, heightY: 4.5f, obeliskH: 18f, buildGeo: true);

        yield return null;
        Physics.SyncTransforms();

        // Aim blade away from player (yaw 180° -> blade extends along -Z) -> player in direct sun
        sundial.SetYawImmediate(180f);
        sensor.EvaluateImmediate();
        Assert.IsTrue(sensor.IsExposedToSun, $"Player outside sundial blade must be sunlit (blocker={sensor.LastShadeBlocker?.name}).");

        // Rotate blade overhead (yaw 0° -> blade extends along +Z over player at z=8) -> player shaded!
        sundial.SetYawImmediate(0f);
        sensor.EvaluateImmediate();
        Assert.IsFalse(sensor.IsExposedToSun, "Rotating SundialGnomon blade passing overhead must shade player.");
    }
}
