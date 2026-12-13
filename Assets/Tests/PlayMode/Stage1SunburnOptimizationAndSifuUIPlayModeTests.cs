using System;
using System.Collections;
using System.IO;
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
    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        // Leave clean MainMenu scene loaded so subsequent minimal-arena tests (e.g., SunburnCorePlayModeTests at (0,0,0))
        // do not inherit Stage 1's mountain terrain overhead at world origin!
        if (SceneManager.GetActiveScene().name == "Stage1_MountainForest")
        {
            SceneManager.LoadScene("MainMenu");
        }
    }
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

    [UnityTest]
    public IEnumerator BonfireRespawn_ResetsMidAttackEnemyToIdleLocomotion_ZeroAttackSpam()
    {
        yield return LoadStage1AndWait();

        var player = Object.FindAnyObjectByType<PlayerController>();
        // Move player right beside a grounded Stage 1 enemy (within aggro/leash range, invulnerable during setup)
        var enemy = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude)
            .Where(e => e != null && !e.IsDead)
            .OrderBy(e => Vector3.Distance(e.transform.position, player.transform.position))
            .FirstOrDefault();
        Assert.IsNotNull(enemy, "Expected a living DesertEnemyController in Stage 1.");

        player.Health.ReviveFull();
        player.Health.CinematicInvulnerable = true;
        Vector3 standPos = enemy.transform.position + enemy.transform.forward * 2.2f;
        if (Physics.Raycast(new Vector3(standPos.x, standPos.y + 8f, standPos.z), Vector3.down, out RaycastHit gh, 20f, ~0, QueryTriggerInteraction.Ignore))
        {
            standPos.y = gh.point.y + 0.15f;
        }
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.position = standPos;
        if (cc != null) cc.enabled = true;
        Physics.SyncTransforms();

        // Force enemy straight into an active attack animation
        enemy.AlertFromZone(player);
        enemy.ForceTriggerSkillNow(player);

        float wait = 1.6f;
        while (wait > 0f && enemy.CurrentState != DesertEnemyController.AIState.Attack)
        {
            wait -= Time.deltaTime;
            yield return null;
        }
        player.Health.CinematicInvulnerable = false;
        Assert.AreEqual(DesertEnemyController.AIState.Attack, enemy.CurrentState,
            $"Enemy '{enemy.name}' should be mid-Attack before testing respawn reset (dist={Vector3.Distance(player.transform.position, enemy.transform.position):0.1f}, playerAlive={!player.Health.IsDead}).");

        // Respawn player at nearest Bonfire
        bool respawned = BonfireCheckpointService.TryRespawnAtNearestBonfireInScene();
        Assert.IsTrue(respawned, "BonfireCheckpointService.TryRespawnAtNearestBonfireInScene must succeed in Stage 1.");

        for (int i = 0; i < 6; i++) yield return null;

        Assert.AreEqual(DesertEnemyController.AIState.Patrol, enemy.CurrentState,
            "Living enemy must cleanly return to AIState.Patrol on player respawn.");
        Assert.IsFalse(enemy.IsAggroed, "Living enemy must lose aggro on player respawn.");
        Assert.IsEmpty(enemy.CurrentPatternId, "Living enemy must clear active attack pattern on respawn.");
        Assert.IsFalse(enemy.WeaponRig != null && enemy.WeaponRig.HasActiveTrail,
            "Enemy weapon trail must shut off on respawn.");

        var anim = enemy.GetComponentInChildren<Animator>();
        Assert.IsNotNull(anim);
        int stateHash = anim.GetCurrentAnimatorStateInfo(0).shortNameHash;
        int combatLoco = Animator.StringToHash("CombatLocomotion");
        int baseLoco = Animator.StringToHash("Locomotion");
        Assert.IsTrue(stateHash == combatLoco || stateHash == baseLoco,
            "Enemy Animator must return cleanly to CombatLocomotion/Locomotion after respawn (zero stuck attack loop!).");
    }

    [UnityTest]
    public IEnumerator PlayerMeleeSweep_BreaksExistingStage1WaterJar_AndImmediatelyCoolsSunburn()
    {
        yield return LoadStage1AndWait();

        var player = Object.FindAnyObjectByType<PlayerController>();
        var sunburn = player.Sunburn;
        Assert.IsNotNull(sunburn);

        // Verify existing Stage 1 decorative jar (Training_WaterJar near Spawn) is now breakable!
        var existingJarGo = GameObject.Find("Training_WaterJar");
        Assert.IsNotNull(existingJarGo, "Expected Stage 1 Training_WaterJar near Spawn.");
        var jar = existingJarGo.GetComponent<WaterJarInteractable>();
        Assert.IsNotNull(jar, "Existing Stage 1 Training_WaterJar must have WaterJarInteractable attached.");
        Assert.IsFalse(jar.IsBroken);

        // Move player right beside the jar with high Sunburn heat (75) and sweep melee breakables
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        Vector3 dirToJar = Vector3.forward;
        player.transform.position = jar.transform.position - dirToJar * 1.15f + Vector3.up * 0.9f;
        player.transform.rotation = Quaternion.LookRotation(dirToJar, Vector3.up);
        if (cc != null) cc.enabled = true;
        Physics.SyncTransforms();

        sunburn.SetSunburnForTests(75f);
        int broken = player.BreakNearbyEnvironmentalInteractables(
            player.transform.position + Vector3.up * 0.5f, player.transform.forward, 2.6f, 0.05f, 7.0f);

        Assert.GreaterOrEqual(broken, 1, "Player melee sweep must break nearby WaterJarInteractable.");
        Assert.IsTrue(jar.IsBroken, "Training_WaterJar must shatter on melee hit.");
        Assert.IsNotNull(jar.LastSpawnedPuddle, "Shattering jar must spawn a CooledPuddle.");
        Assert.LessOrEqual(sunburn.SunburnValue, 30f, "Shattering water jar beside player must immediately drop Sunburn by -50.");
        Assert.IsTrue(sunburn.IsCooled, "Shattering water jar beside player must immediately apply Cooled buff.");
    }

    [UnityTest]
    public IEnumerator EldenRingInventoryAudio_AndGroundedEnemyDeathCue_FireSemantically()
    {
        yield return LoadStage1AndWait();

        var player = Object.FindAnyObjectByType<PlayerController>();
        var inv = InventoryPanelUI.EnsureInstance();

        UISound lastPlayed = UISound.Hover;
        int playCount = 0;
        Action<UISound> listener = s => { lastPlayed = s; playCount++; };
        UIAudioHooks.Played += listener;
        try
        {
            // 1. Open Inventory through real PlayerController path -> PauseOpen (Elden Ring leather folio open)
            player.SetInventoryOpen(true);
            yield return null;
            Assert.AreEqual(UISound.PauseOpen, lastPlayed, "Opening Inventory must play UISound.PauseOpen.");

            // 2. Equip Relic -> Equip (forged-iron latch + leather/stone lock-in)
            inv.SelectAccessory(0);
            Assert.IsTrue(inv.TryToggleEquipSelected(), "Equipping starter owned relic must succeed.");
            Assert.AreEqual(UISound.Equip, lastPlayed, "Equipping relic must play UISound.Equip.");

            // 3. Unequip Relic -> Unequip (dull leather/iron unlatch)
            Assert.IsTrue(inv.TryToggleEquipSelected(), "Unequipping relic must succeed.");
            Assert.AreEqual(UISound.Unequip, lastPlayed, "Unequipping relic must play UISound.Unequip.");

            // 4. Close Inventory through real PlayerController path -> PauseOpen (same SFX as opening inventory)
            player.SetInventoryOpen(false);
            yield return null;
            Assert.AreEqual(UISound.PauseOpen, lastPlayed, "Closing Inventory must play UISound.PauseOpen.");
        }
        finally
        {
            player.SetInventoryOpen(false);
            UIAudioHooks.Played -= listener;
        }
        Assert.GreaterOrEqual(playCount, 4);

        // 5. Killing enemy must play dedicated Combat_EnemyDeath studio clip (NEVER GuardBreak or reused HeavyHit!)
        var enemy = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude)
            .FirstOrDefault(e => e != null && !e.IsDead);
        Assert.IsNotNull(enemy);
        var enemyAudio = enemy.GetComponent<CombatAudioController>();
        Assert.IsNotNull(enemyAudio);

        enemy.TakeCombatHit(Vector3.forward, 8f, 9999f, 0f, isHeavy: true, isAvoidCounter: false);
        yield return null;
        Assert.IsTrue(enemy.IsDead);
        Assert.AreEqual("EnemyDeath", enemyAudio.LastCue,
            "Enemy death must play grounded CombatAudioController.PlayEnemyDeath (never screechy GuardBreak).");
        Assert.IsNotNull(enemyAudio.LastClip);
        Assert.AreEqual("Combat_EnemyDeath", enemyAudio.LastClip.name,
            "Enemy death must play its own dedicated Combat_EnemyDeath clip (distinct from Combat_HitHeavy).");

        // 6. Verify all 9 core UIAudioBank slots are 9 distinct AudioClips (zero recycled single clip!)
        var hooks = Object.FindAnyObjectByType<UIAudioHooks>();
        Assert.IsNotNull(hooks);
        Assert.IsNotNull(hooks.bank);
        UISound[] coreUiSlots =
        {
            UISound.Hover, UISound.Click, UISound.Back, UISound.Confirm, UISound.Error,
            UISound.PauseOpen, UISound.Equip, UISound.Unequip
        };
        var distinctUiClips = new System.Collections.Generic.HashSet<AudioClip>();
        foreach (var slot in coreUiSlots)
        {
            var clip = hooks.bank.Clip(slot);
            Assert.IsNotNull(clip, $"UIAudioBank clip missing for {slot}.");
            Assert.IsTrue(distinctUiClips.Add(clip),
                $"UIAudioBank slot {slot} reuses duplicate clip '{clip.name}' — every UI action must have its own distinct SFX.");
        }
        Assert.AreEqual(hooks.bank.Clip(UISound.PauseOpen), hooks.bank.Clip(UISound.PauseClose),
            "Menu close (PauseClose) must share the PauseOpen clip.");

        // 7. Verify all 11 dedicated Gameplay / Sunburn / CombatDeath studio clips load distinctly in Resources/SunburnAudio
        string[] dedicatedClips =
        {
            "SFX_ItemPickup", "SFX_PotionDrink", "SFX_IronSkin", "SFX_ChestOpen",
            "SFX_BonfireKindle", "SFX_PortalEnter", "Combat_EnemyDeath",
            "Sunburn_SolarPressure_Loop", "Sunburn_OverheatSnap", "Sunburn_ShadeSanctuary", "Sunburn_JarShatter"
        };
        foreach (string resName in dedicatedClips)
        {
            var c = Resources.Load<AudioClip>("SunburnAudio/" + resName);
            Assert.IsNotNull(c, $"Missing dedicated studio SFX clip Resources/SunburnAudio/{resName}.");
            Assert.Greater(c.length, 0.10f, $"Dedicated studio SFX '{resName}' length too short.");
        }

        // 8. Verify PlayItemPickup uses Combat/PickupSound (NOT UI_Confirm!)
        UIAudioHooks.PlayItemPickup();
        Assert.IsNotNull(hooks.LastClip);
        Assert.AreEqual("PickupSound", hooks.LastClip.name,
            "World item pickup must play Assets/Audio/Combat/PickupSound.mp3.");
    }

    [UnityTest]
    public IEnumerator SunburnAuraShader_AndPsychoacousticAudio_RespondToSunAndShade()
    {
        yield return LoadStage1AndWait();

        var player = Object.FindAnyObjectByType<PlayerController>();
        var sunburn = player.Sunburn;
        var sensor = player.GetComponent<SunExposureSensor>();
        var cc = player.GetComponent<CharacterController>();

        Assert.IsNotNull(sunburn.AuraVisual, "SunburnAuraVisualController must be attached on Player.");
        Assert.IsTrue(sunburn.AuraVisual.HasValidOverlayShader, "Custom Zenith/URP/SunburnAuraOverlay shader must compile cleanly.");
        Assert.Greater(sunburn.AuraVisual.ActiveOverlayShellCount, 0, "Expected mirrored overlay shell on Player SkinnedMeshRenderer.");

        Assert.IsNotNull(sunburn.SunburnAudio, "ZenithSunburnAudioDriver must be attached on Player.");
        Assert.IsTrue(sunburn.SunburnAudio.HasLoadedStudioClips, "Resources/SunburnAudio studio foley clips must load cleanly.");

        // 1. Place player in open sunlit road clearing and drive Sunburned (100%)
        Vector3 sunlitPos = FindOpenSunlitPosition(sensor, player, cc);
        Assert.IsTrue(sensor.IsExposedToSun, "Expected open sunlit clearing in Stage 1.");

        sunburn.SetSunburnForTests(100f, SunburnTier.Sunburned);
        for (int i = 0; i < 24; i++)
        {
            sunburn.Step(0.05f);
            yield return null;
        }
        // Let live ParticleSystems bloom naturally for 0.45s so rising flame licks & sparks are visible in screenshot
        float bloomWait = 0.45f;
        while (bloomWait > 0f)
        {
            sunburn.SetSunburnForTests(100f, SunburnTier.Sunburned);
            bloomWait -= Time.deltaTime;
            yield return null;
        }

        Assert.GreaterOrEqual(sunburn.AuraVisual.CurrentHeatOverlayIntensity, 0.85f,
            "Fiery outline & molten ember crack shader intensity must ignite >= 0.85 when Sunburned in direct sun.");
        Assert.Greater(sunburn.SunburnAudio.SolarPressureVolume, 0.05f,
            "Psychoacoustic solar pressure loop must rise smoothly when Sunburned in sunlight.");

        // Optional visual capture #1: Burning Player with Fiery Outline & Ember Cracks!
        bool captureVisuals = Environment.GetCommandLineArgs().Contains("-sunburnVisualCaptures");
        string capDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "UI-Polish", "Sunburn");
        var cam = Camera.main;
        var tpc = cam != null ? cam.GetComponent<ThirdPersonCamera>() : null;
        if (captureVisuals && cam != null)
        {
            Directory.CreateDirectory(capDir);
            if (tpc != null) tpc.enabled = false;
            Vector3 pFwd = player.transform.forward;
            cam.transform.position = player.transform.position + pFwd * 2.55f + player.transform.right * 0.75f + Vector3.up * 1.35f;
            cam.transform.LookAt(player.transform.position + Vector3.up * 0.95f);
            yield return null;
            RenderCamToPng(cam, capDir, "Sunburn_01_FieryOutline_And_EmberCracks");
        }

        // Verify zero enemy patterns use goofy backflip/aerial-flip 'webster side kick'
        foreach (EnemyArchetypeId arch in Enum.GetValues(typeof(EnemyArchetypeId)))
        {
            foreach (var pat in EnemyMovesetCatalog.GetPatterns(arch))
            {
                foreach (var st in pat.Steps)
                {
                    Assert.AreNotEqual("webster side kick", st.AnimStateName,
                        $"Enemy archetype {arch} pattern '{pat.PatternId}' must not use goofy flip clip 'webster side kick'.");
                }
            }
        }

        // 2. Step back into Spawn Shade Pergola -> fiery outline quenches cleanly, zero annoying shade SFX!
        if (cc != null) cc.enabled = false;
        player.transform.position = new Vector3(0f, 3.9f, -162f);
        if (cc != null) cc.enabled = true;
        Physics.SyncTransforms();
        sensor.EvaluateImmediate();
        Assert.IsFalse(sensor.IsExposedToSun, "Spawn pergola must shade player along exact live sun direction.");

        float heatBeforeShade = sunburn.SunburnValue;
        for (int i = 0; i < 16; i++)
        {
            sunburn.Step(0.05f);
            yield return null;
        }
        Assert.Less(sunburn.SunburnValue, heatBeforeShade - 5f,
            "Standing inside real shade must immediately cool Sunburn down.");
        Assert.LessOrEqual(sunburn.AuraVisual.CurrentHeatOverlayIntensity, 0.25f,
            "Fiery heat outline must quench rapidly upon entering shade.");
        Assert.AreNotEqual("ShadeSanctuary", sunburn.SunburnAudio.LastTriggeredCue,
            "Entering shade must stay silent (zero annoying shade SFX spam!).");

        // Water Jar drench / explicit Cooled buff still triggers cool water sheen
        sunburn.ApplyCooling(20f, 3.0f);
        for (int i = 0; i < 12; i++)
        {
            sunburn.Step(0.05f);
            yield return null;
        }
        Assert.GreaterOrEqual(sunburn.AuraVisual.CurrentCoolOverlayIntensity, 0.35f,
            "Water-drenched IsCooled buff must show subtle cool water sheen.");

        if (captureVisuals && cam != null)
        {
            Vector3 pFwd = player.transform.forward;
            cam.transform.position = player.transform.position + pFwd * 2.65f + player.transform.right * 0.85f + Vector3.up * 1.38f;
            cam.transform.LookAt(player.transform.position + Vector3.up * 0.95f);
            yield return null;
            RenderCamToPng(cam, capDir, "Sunburn_02_ShadeCooling_JadeMistAura");
            if (tpc != null) tpc.enabled = true;
        }
    }

    [UnityTest]
    public IEnumerator DynamicSunCycle_SweepsDirectionalShadows_WithExact1to1MeshShadeCasters()
    {
        yield return LoadStage1AndWait();

        var sunCycle = Object.FindAnyObjectByType<DynamicSunCycleController>();
        Assert.IsNotNull(sunCycle, "DynamicSunCycleController must exist in Stage 1 for live dynamic shadows.");

        sunCycle.SetPhaseForTests(0.10f);
        Vector3 dirA = sunCycle.CurrentSunForward;
        sunCycle.Step(40f);
        Vector3 dirB = sunCycle.CurrentSunForward;
        Assert.Greater(Vector3.Angle(dirA, dirB), 10f,
            "DynamicSunCycleController must smoothly rotate Stage 1 directional shadows over time.");

        var meshCasters = Object.FindObjectsByType<SunShadeMeshCaster>(FindObjectsInactive.Exclude);
        Assert.GreaterOrEqual(meshCasters.Length, 100,
            "Stage 1 must contain exact 1:1 non-blocking SunShadeMeshCaster triangle meshes for trees, roofs, and landmarks.");
        var player = Object.FindAnyObjectByType<PlayerController>();
        int playerLayer = player != null ? player.gameObject.layer : 0;
        Assert.IsTrue(Physics.GetIgnoreLayerCollision(SunShadeMeshCaster.ShadeLayer, playerLayer),
            "SunShadeMeshCaster Layer 30 must ignore all physical collisions with Player.");
        for (int i = 0; i < Mathf.Min(40, meshCasters.Length); i++)
        {
            var col = meshCasters[i].GetComponent<Collider>();
            Assert.IsNotNull(col);
            Assert.AreEqual(SunShadeMeshCaster.ShadeLayer, meshCasters[i].gameObject.layer,
                $"SunShadeMeshCaster '{meshCasters[i].name}' must live on non-colliding ShadeLayer (30).");
            if (col is MeshCollider mc)
            {
                Assert.IsFalse(mc.convex, $"SunShadeMeshCaster '{meshCasters[i].name}' must be exact triangle-accurate non-convex MeshCollider.");
            }
        }
    }

    [UnityTest]
    public IEnumerator WaterSlashVfx_NaturalRiverCooling_NonBlockingCanopies_AndCleanHud()
    {
        yield return LoadStage1AndWait();

        var player = Object.FindAnyObjectByType<PlayerController>();
        var sunburn = player.Sunburn;
        var cc = player.GetComponent<CharacterController>();

        // 1. Verify ALL SunShadeCanopy support posts have ZERO blocking colliders and none sit on GateRoad (15.5, -115.5)
        var canopies = Object.FindObjectsByType<SunShadeCanopy>(FindObjectsInactive.Exclude);
        Assert.GreaterOrEqual(canopies.Length, 6);
        foreach (var c in canopies)
        {
            float distOldBlocker = Vector2.Distance(new Vector2(c.transform.position.x, c.transform.position.z), new Vector2(15.5f, -115.5f));
            Assert.Greater(distOldBlocker, 8.0f, $"Canopy '{c.name}' must not block the GateRoad / BrookBridge intersection.");
            foreach (Transform child in c.transform)
            {
                if (child.name.StartsWith("TimberPost_") || child.name.StartsWith("StonePlinth_") || child.name.StartsWith("CrossBeam_"))
                {
                    Assert.AreEqual(0, child.GetComponentsInChildren<Collider>(true).Length,
                        $"Canopy decorative member '{c.name}/{child.name}' must have zero blocking colliders.");
                }
            }
        }

        // 2. Verify Stage 1 natural rivers/streams have NaturalWaterCoolingZone wired & actively cool Sunburn + trigger cooling visual!
        var waterZones = Object.FindObjectsByType<NaturalWaterCoolingZone>(FindObjectsInactive.Exclude);
        Assert.GreaterOrEqual(waterZones.Length, 1, "Stage 1 rivers/brooks must have NaturalWaterCoolingZone attached.");
        var waterZone = waterZones
            .Where(z => z != null && z.GetComponent<Renderer>() != null)
            .OrderBy(z => z.GetComponent<Renderer>().bounds.size.y)
            .First();
        var waterRend = waterZone.GetComponent<Renderer>();
        Assert.IsNotNull(waterRend);

        // Step into real river water with Sunburn heat -> cools down immediately & turns on visible cooling sheen!
        sunburn.SetSunburnForTests(80f, SunburnTier.ScorchedEdge);
        Vector3 wCenter = waterRend.bounds.center;
        if (cc != null) cc.enabled = false;
        player.transform.position = new Vector3(wCenter.x, waterRend.bounds.max.y + 0.85f, wCenter.z);
        if (cc != null) cc.enabled = true;
        Physics.SyncTransforms();

        for (int i = 0; i < 18; i++) yield return null;
        Assert.IsTrue(sunburn.IsInWater, "Player standing inside Stage 1 natural stream water must report IsInWater == true.");
        Assert.IsTrue(sunburn.IsCooled, "Standing in Stage 1 stream water must activate Cooled state.");
        Assert.Less(sunburn.SunburnValue, 78f, "Standing in Stage 1 stream water must visibly cool Sunburn heat down.");
        Assert.GreaterOrEqual(sunburn.AuraVisual.CurrentCoolOverlayIntensity, 0.55f,
            "Player in water must show clearly visible water-cooling body sheen.");

        bool captureVisuals = Environment.GetCommandLineArgs().Contains("-sunburnVisualCaptures");
        if (captureVisuals && Camera.main != null)
        {
            string capDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "UI-Polish", "WaterAndUI");
            Directory.CreateDirectory(capDir);
            var cam = Camera.main;
            var tpc = cam.GetComponent<ThirdPersonCamera>();
            if (tpc != null) tpc.enabled = false;

            // Shot 1: Player IN REAL RIVER WATER showing visible water-cooling sheen + droplets + clean Top-Left HUD!
            cam.transform.position = player.transform.position + player.transform.forward * 2.75f + player.transform.right * 0.85f + Vector3.up * 0.65f;
            cam.transform.LookAt(player.transform.position + Vector3.up * 0.05f);
            yield return null;
            RenderCamWithOverlayUiToPng(cam, capDir, "01_InWaterCooling_AndCleanTopLeftHUD");

            // Shot 2: Shatter a real D04_Water_Jar mid-burst showing 3D Water Slash Ribbons + droplets + translucent WaterRipple!
            var jar = Object.FindObjectsByType<WaterJarInteractable>(FindObjectsInactive.Exclude).FirstOrDefault(j => j != null && !j.IsBroken);
            if (jar != null)
            {
                Vector3 jp = jar.transform.position;
                cam.transform.position = jp + new Vector3(2.8f, 1.85f, -2.8f);
                cam.transform.LookAt(jp + Vector3.up * 0.75f);
                jar.Shatter(Vector3.forward);
                for (int f = 0; f < 5; f++) yield return null; // Mid-swing peak of curved 3D Water Slash Ribbons!
                RenderCamWithOverlayUiToPng(cam, capDir, "02_WaterSlashBurst_MidAnimation");

                for (int f = 0; f < 22; f++) yield return null; // After splash settles: subtle WaterRipple (NO flat baby-blue cylinder!)
                RenderCamWithOverlayUiToPng(cam, capDir, "03_WaterRippleGround_NoFlatDisc");
            }

            // Shot 3: Upgraded Chinese Teahouse roadside awning (real columns, stone plinths, hanging lantern, OFF road!)
            var kunaiCanopy = canopies.FirstOrDefault(c => c.name.Contains("GateRoad"));
            if (kunaiCanopy != null)
            {
                Vector3 cp = kunaiCanopy.transform.position;
                cam.transform.position = cp + new Vector3(4.8f, 2.3f, -5.8f);
                cam.transform.LookAt(cp + Vector3.up * 1.9f);
                yield return null;
                RenderCamWithOverlayUiToPng(cam, capDir, "04_UpgradedRoadsideCanopy_NonBlocking");
            }

            if (tpc != null) tpc.enabled = true;
        }
    }

    [UnityTest]
    public IEnumerator Stage1_Zone1GateRoad_HasZeroInvisibleBlockers_AndZeroDetachedPropColliders()
    {
        yield return LoadStage1AndWait();

        var player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player);
        var cc = player.GetComponent<CharacterController>();
        Assert.IsNotNull(cc);

        // 1. Domain-Reload-Off regression check: resetting Layer 30 matrix and calling EnsureLayerCollisionsIgnored MUST re-ignore Layer 30!
        Physics.IgnoreLayerCollision(SunShadeMeshCaster.ShadeLayer, 0, false);
        SunShadeMeshCaster.EnsureLayerCollisionsIgnored();
        Assert.IsTrue(Physics.GetIgnoreLayerCollision(SunShadeMeshCaster.ShadeLayer, 0),
            "Layer 30 (SunShadeMeshCaster.ShadeLayer) must ALWAYS ignore Layer 0 even across DisableDomainReload Play sessions!");
        Assert.AreNotEqual(0, cc.excludeLayers.value & SunShadeMeshCaster.ShadeLayerMask,
            "Player CharacterController.excludeLayers must explicitly exclude ShadeLayer (Layer 30).");

        // 2. Zero active Sunbeam quad ShadeMesh proxies & zero shadow-casting Sunbeam RayPlanes
        foreach (var caster in Object.FindObjectsByType<SunShadeMeshCaster>(FindObjectsInactive.Exclude))
        {
            var mc = caster.GetComponent<MeshCollider>();
            if (mc != null && mc.enabled && mc.sharedMesh != null && mc.sharedMesh.name == "Quad")
            {
                Vector3 s = caster.transform.lossyScale;
                Assert.IsFalse(Mathf.Abs(s.y) > 25f && Mathf.Abs(s.z) <= 1.5f,
                    $"Erroneous Sunbeam Quad ShadeMesh '{caster.name}' at {caster.transform.position} must be disabled/removed!");
            }
        }
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (SunShadeMeshCaster.IsAtmosphericSunbeamTransform(r.transform))
            {
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode,
                    $"Atmospheric Sunbeam '{r.name}' must never cast shadows!");
            }
        }

        // 3. Zero detached static prop BoxColliders anywhere in Stage 1 (especially Waystone_Zone1Plaza/Rubble!)
        Physics.SyncTransforms();
        foreach (var box in Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude))
        {
            if (box == null || !box.enabled || box.isTrigger || box.gameObject.layer == SunShadeMeshCaster.ShadeLayer) continue;
            if (box.GetComponent<Renderer>() != null) continue;
            if (box.GetComponentInParent<PlayerController>() != null ||
                box.GetComponentInParent<DesertEnemyController>() != null ||
                box.GetComponentInParent<SunShadeCanopy>() != null ||
                box.GetComponentInParent<MapBoundaryClamp>() != null ||
                box.GetComponentInParent<WaterJarInteractable>() != null ||
                box.GetComponentInParent<LootChest>() != null ||
                box.GetComponentInParent<BonfireWaystoneInteractable>() != null)
            {
                continue;
            }

            var childRends = box.GetComponentsInChildren<Renderer>(false);
            Bounds vb = default;
            bool any = false;
            foreach (var cr in childRends)
            {
                if (cr == null || !cr.enabled || cr is ParticleSystemRenderer || cr is TrailRenderer) continue;
                if (!any) { vb = cr.bounds; any = true; }
                else vb.Encapsulate(cr.bounds);
            }
            if (!any) continue;

            float offsetXZ = Vector2.Distance(
                new Vector2(box.bounds.center.x, box.bounds.center.z),
                new Vector2(vb.center.x, vb.center.z));
            Assert.LessOrEqual(offsetXZ, 0.35f,
                $"Static prop '{box.gameObject.name}' has a DETACHED invisible BoxCollider ({offsetXZ:F2}m from visual mesh: col={box.bounds.center}, vis={vb.center})!");
        }

        // 4. Live CharacterController walk-through right through (16.34, y, -115.03) — the EXACT spot next to Waystone_Zone1Plaza!
        // Temporarily disable nearby Zone 1 enemies so only static world colliders are tested.
        foreach (var enemy in Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude))
        {
            if (Vector3.Distance(enemy.transform.position, new Vector3(16.5f, 2.6f, -114.5f)) < 15f)
            {
                enemy.gameObject.SetActive(false);
            }
        }

        Vector3 startPos = new Vector3(17.2f, 3.0f, -118.2f);
        if (Physics.Raycast(new Vector3(startPos.x, 40f, startPos.z), Vector3.down, out RaycastHit gHit, 80f, SunShadeMeshCaster.NonShadeMask, QueryTriggerInteraction.Ignore))
        {
            startPos.y = gHit.point.y + 0.15f;
        }
        cc.enabled = false;
        player.transform.position = startPos;
        cc.enabled = true;
        Physics.SyncTransforms();

        Vector3[] waypoints =
        {
            new Vector3(16.34f, startPos.y, -115.03f), // Exact former detached Rubble collider spot!
            new Vector3(17.50f, startPos.y, -110.50f), // Open dirt road approaching Water Jar
            new Vector3(23.00f, startPos.y, -104.50f)  // Straight through former Sunbeam_02 ShadeMesh wall!
        };

        foreach (var wp in waypoints)
        {
            for (int step = 0; step < 60; step++)
            {
                Vector3 toWp = new Vector3(wp.x - player.transform.position.x, 0f, wp.z - player.transform.position.z);
                if (toWp.magnitude <= 0.45f) break;
                Vector3 move = toWp.normalized * 0.25f + Vector3.down * 0.12f;
                cc.Move(move);
            }
            float rem = Vector2.Distance(
                new Vector2(player.transform.position.x, player.transform.position.z),
                new Vector2(wp.x, wp.z));
            Assert.LessOrEqual(rem, 0.85f,
                $"Player CharacterController was blocked walking to waypoint {wp} (stopped at {player.transform.position}, remaining={rem:F2}m)!");
        }
    }

    private static void RenderCamWithOverlayUiToPng(Camera cam, string folder, string fileBase)
    {
        var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude);
        var overlayCanvases = new System.Collections.Generic.List<(Canvas c, RenderMode mode, Camera prevCam, float dist)>();
        foreach (var c in canvases)
        {
            if (c != null && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                overlayCanvases.Add((c, c.renderMode, c.worldCamera, c.planeDistance));
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = 1.0f;
            }
        }
        try
        {
            Canvas.ForceUpdateCanvases();
            RenderCamToPng(cam, folder, fileBase);
        }
        finally
        {
            foreach (var item in overlayCanvases)
            {
                if (item.c == null) continue;
                item.c.renderMode = item.mode;
                item.c.worldCamera = item.prevCam;
                item.c.planeDistance = item.dist;
            }
        }
    }

    private static Vector3 FindOpenSunlitPosition(SunExposureSensor sensor, PlayerController player, CharacterController cc)
    {
        Vector2[] probes =
        {
            new Vector2(6f, -138f),
            new Vector2(20f, -118f),
            new Vector2(0f, 38f),
            new Vector2(0f, 168f),
            new Vector2(12f, -130f)
        };
        foreach (var fb in probes)
        {
            float gy = 3f;
            if (Physics.Raycast(new Vector3(fb.x, 80f, fb.y), Vector3.down, out RaycastHit h, 140f, ~0, QueryTriggerInteraction.Ignore))
                gy = h.point.y;
            Vector3 pos = new Vector3(fb.x, gy + 1.0f, fb.y);
            if (cc != null) cc.enabled = false;
            player.transform.position = pos;
            if (cc != null) cc.enabled = true;
            Physics.SyncTransforms();
            sensor.EvaluateImmediate();
            if (sensor.IsExposedToSun) return pos;
        }
        return player.transform.position;
    }

    private static void RenderCamToPng(Camera cam, string folder, string fileBase)
    {
        const int w = 1920, h = 1080;
        var priorTarget = cam.targetTexture;
        var priorActive = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        try
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(folder, fileBase + ".png"), tex.EncodeToPNG());
        }
        finally
        {
            cam.targetTexture = priorTarget;
            RenderTexture.active = priorActive;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(tex);
        }
    }
}
