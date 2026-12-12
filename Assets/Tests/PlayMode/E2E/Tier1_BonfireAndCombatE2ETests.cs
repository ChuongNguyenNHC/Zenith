using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Zenith.E2E
{
    /// <summary>
    /// Tier 1 Opaque-Box Feature Coverage E2E Tests for Features 1–6:
    /// F1 Bonfire/Waystone 3D Model &amp; Ink &amp; Ember VFX,
    /// F2 Runtime Bonfire Anchor Attachment,
    /// F3 Minecraft-Style Waystone Teleport UI,
    /// F4 Rest, Full Heal/Posture, No Enemy Respawn &amp; Combat Lockout,
    /// F5 Soulslike Death Respawn &amp; Boss-Door Reset,
    /// F6 Additive Bonfire Save Persistence.
    /// </summary>
    [TestFixture]
    public sealed class Tier1_BonfireAndCombatE2ETests : E2ETestBase
    {
        private static readonly string[] Stage1SevenNamedAnchors =
        {
            "SouthPine_StoneCampfire",
            "Riverside_StoneCampfire",
            "Orchard_StoneCampfire",
            "Watchtower_StoneCampfire",
            "EastRuins_StoneCampfire",
            "NorthPass_Campfire",
            "Grotto_ShrineBrazier"
        };

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            CloseWaystoneUiIfOpen();
            TryInvokeBonfireServiceMethod("ResetForNewCampaign", out _);
        }

        [TearDown]
        public override void TearDown()
        {
            CloseWaystoneUiIfOpen();
            TryInvokeBonfireServiceMethod("ResetForNewCampaign", out _);
            base.TearDown();
        }

        // =====================================================================
        // F1: Bonfire / Waystone 3D Model & Ink & Ember VFX (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F1_01_BonfireAnchors_HaveNonEmpty3DMeshGeometry()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");

            GameObject dojoAnchor = FindNamedObjectInScene("RiggedSuFu")
                ?? Object.FindAnyObjectByType<MasterNpcInteractable>()?.gameObject;
            Assert.IsNotNull(dojoAnchor, "Expected Master NPC anchor in ZenithUnity.");
            Component dojoBonfire = FindBonfireComponentNear(dojoAnchor.transform.position, 10f);
            Assert.IsNotNull(dojoBonfire, "Expected runtime Bonfire near Master NPC in ZenithUnity.");
            AssertHasValidMesh(dojoBonfire.gameObject, "ZenithUnity Dojo Bonfire");

            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");
            GameObject southPine = FindNamedObjectInScene("SouthPine_StoneCampfire");
            Assert.IsNotNull(southPine, "Expected SouthPine_StoneCampfire in Stage1_MountainForest.");
            Component s1Bonfire = FindBonfireComponentNear(southPine.transform.position, 6f);
            Assert.IsNotNull(s1Bonfire, "Expected runtime Bonfire attached near SouthPine_StoneCampfire.");
            AssertHasValidMesh(s1Bonfire.gameObject, "Stage1 SouthPine Bonfire");
        }

        [UnityTest]
        public IEnumerator F1_02_BonfireAnchor_HasActiveInkAndEmberParticleSystems()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Assert.IsNotNull(hermitage, "Expected Zone1_MasterHermitage in Stage1_MountainForest.");
            Component bonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            Assert.IsNotNull(bonfire, "Expected Bonfire near Zone1_MasterHermitage.");

            var particles = bonfire.GetComponentsInChildren<ParticleSystem>(false);
            Assert.Greater(particles.Length, 0, "Bonfire should have at least one active ParticleSystem for Ink & Ember VFX.");

            bool anyPlayingOrEmitting = particles.Any(ps =>
                ps != null && ps.gameObject.activeInHierarchy && (ps.isPlaying || ps.isEmitting || ps.emission.enabled));
            Assert.IsTrue(anyPlayingOrEmitting, "Expected Bonfire Ink & Ember particle systems to be playing/emitting.");
        }

        [UnityTest]
        public IEnumerator F1_03_BonfireAnchor_HasWarmCrimsonAmberPointLight()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Assert.IsNotNull(hermitage);
            Component bonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            Assert.IsNotNull(bonfire);

            var lights = bonfire.GetComponentsInChildren<Light>(false);
            Light pointLight = lights.FirstOrDefault(l => l != null && l.enabled && l.type == LightType.Point);
            Assert.IsNotNull(pointLight, "Bonfire must include an enabled PointLight for Ink & Ember illumination.");
            Assert.Greater(pointLight.intensity, 0f, "Bonfire point light intensity must be positive.");
            Assert.Greater(pointLight.range, 0f, "Bonfire point light range must be positive.");
            Assert.Greater(pointLight.color.r, pointLight.color.b,
                $"Bonfire point light should be warm crimson-amber (got {pointLight.color}).");
        }

        [UnityTest]
        public IEnumerator F1_04_BonfireMaterials_HaveValidNonErrorShadersAcrossScenes()
        {
            string[] scenes = { "ZenithUnity", "Stage1_MountainForest" };
            for (int s = 0; s < scenes.Length; s++)
            {
                yield return LoadSceneAndWaitAsync(scenes[s]);
                List<Component> bonfires = FindAllBonfiresInScene();
                Assert.Greater(bonfires.Count, 0, $"Expected runtime Bonfires in scene '{scenes[s]}'.");

                for (int i = 0; i < bonfires.Count; i++)
                {
                    var renderers = bonfires[i].GetComponentsInChildren<Renderer>(false);
                    Assert.Greater(renderers.Length, 0, $"Bonfire '{bonfires[i].gameObject.name}' has no Renderers.");
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        Material mat = renderers[r].sharedMaterial;
                        Assert.IsNotNull(mat, $"Renderer '{renderers[r].name}' on Bonfire has null material.");
                        Assert.IsNotNull(mat.shader, $"Material '{mat.name}' has null shader.");
                        Assert.AreNotEqual("Hidden/InternalErrorShader", mat.shader.name,
                            $"Material '{mat.name}' resolved to Hidden/InternalErrorShader in '{scenes[s]}'.");
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator F1_05_Bonfire3DAndVfx_AttachAtRuntimeAcrossAllStagesWithoutSceneMutation()
        {
            string[] scenes = { "ZenithUnity", "Stage1_MountainForest", "Stage2_SunburnRidge" };
            for (int s = 0; s < scenes.Length; s++)
            {
                yield return LoadSceneAndWaitAsync(scenes[s]);
                List<Component> bonfires = FindAllBonfiresInScene();
                Assert.Greater(bonfires.Count, 0, $"Expected runtime-attached Bonfires in '{scenes[s]}'.");

                int validVisuals = bonfires.Count(b => HasInkAndEmberBonfireVisuals(b.gameObject));
                Assert.AreEqual(bonfires.Count, validVisuals,
                    $"Every Bonfire in '{scenes[s]}' must pass HasInkAndEmberBonfireVisuals (mesh + particles + light).");
            }
        }

        // =====================================================================
        // F2: Runtime Bonfire Anchor Attachment (7 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F2_01_ZenithUnityDojo_AttachesMasterSanctumBonfireNearMasterNpc()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");

            GameObject masterNpc = FindNamedObjectInScene("RiggedSuFu")
                ?? Object.FindAnyObjectByType<MasterNpcInteractable>()?.gameObject;
            Assert.IsNotNull(masterNpc, "Master NPC not found in ZenithUnity.");

            Component dojoBonfire = FindBonfireComponentNear(masterNpc.transform.position, 10f);
            Assert.IsNotNull(dojoBonfire, "Master's Dojo Bonfire must attach near RiggedSuFu at runtime.");
            Assert.Greater(dojoBonfire.transform.position.sqrMagnitude, 0.25f,
                "Dojo Bonfire should not sit orphaned at world origin (0,0,0).");
        }

        [UnityTest]
        public IEnumerator F2_02_Stage1MountainForest_AttachesMasterHermitageBonfire()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Assert.IsNotNull(hermitage, "Zone1_MasterHermitage not found in Stage1_MountainForest.");

            Component hermitageBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            Assert.IsNotNull(hermitageBonfire, "Master's Hermitage Bonfire must attach near Zone1_MasterHermitage.");
            Assert.IsTrue(HasInkAndEmberBonfireVisuals(hermitageBonfire.gameObject),
                "Master's Hermitage Bonfire must render full 3D + Ink & Ember visuals.");
        }

        [UnityTest]
        public IEnumerator F2_03_Stage1MountainForest_AttachesAllSevenNamedCampfiresAndBrazier()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            for (int i = 0; i < Stage1SevenNamedAnchors.Length; i++)
            {
                string anchorName = Stage1SevenNamedAnchors[i];
                GameObject anchor = FindNamedObjectInScene(anchorName);
                Assert.IsNotNull(anchor, $"Stage 1 anchor '{anchorName}' not found.");

                Component bonfire = FindBonfireComponentNear(anchor.transform.position, 5f);
                Assert.IsNotNull(bonfire,
                    $"Expected runtime Bonfire attached within 5m of '{anchorName}' ({anchor.transform.position}).");
                Assert.IsTrue(HasInkAndEmberBonfireVisuals(bonfire.gameObject),
                    $"Bonfire at '{anchorName}' is missing 3D/VFX/Light components.");
            }
        }

        [UnityTest]
        public IEnumerator F2_04_Stage1MountainForest_AttachesBossDoorBonfireNearBossPortal()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            GameObject bossPortal = FindNamedObjectInScene("BossArenaPortal");
            Assert.IsNotNull(bossPortal, "BossArenaPortal not found in Stage1_MountainForest.");

            Component bossDoorBonfire = FindBonfireComponentNear(bossPortal.transform.position, 12f);
            Assert.IsNotNull(bossDoorBonfire,
                $"Expected pre-Boss Bonfire attached near Stage 1 BossArenaPortal ({bossPortal.transform.position}).");
        }

        [UnityTest]
        public IEnumerator F2_05_Stage2SunburnRidge_AttachesAllSixZoneBonfiresAtManifestCoordinates()
        {
            yield return LoadSceneAndWaitAsync("Stage2_SunburnRidge");

            for (int z = 1; z <= 6; z++)
            {
                Vector3 zonePos = GetStage2ZoneWorldPos(z);
                Component zoneBonfire = FindBonfireComponentNear(zonePos, 28f);
                Assert.IsNotNull(zoneBonfire,
                    $"Expected runtime Bonfire for Stage 2 Zone {z} near {zonePos}.");
                Assert.IsTrue(HasInkAndEmberBonfireVisuals(zoneBonfire.gameObject),
                    $"Stage 2 Zone {z} Bonfire must have Ink & Ember 3D/VFX/Light.");
            }
        }

        [UnityTest]
        public IEnumerator F2_06_Stage2SunburnRidge_AttachesBossDoorBonfireNearLavaBossPortal()
        {
            yield return LoadSceneAndWaitAsync("Stage2_SunburnRidge");

            GameObject bossPortal = FindNamedObjectInScene("Portal_S2_ToLavaBossArena");
            Assert.IsNotNull(bossPortal, "Portal_S2_ToLavaBossArena not found in Stage2_SunburnRidge.");

            Component bossDoorBonfire = FindBonfireComponentNear(bossPortal.transform.position, 12f);
            Assert.IsNotNull(bossDoorBonfire,
                $"Expected Stage 2 pre-Boss Bonfire near Portal_S2_ToLavaBossArena ({bossPortal.transform.position}).");
        }

        [UnityTest]
        public IEnumerator F2_07_Stage2SunburnRidge_HasZeroDuplicateOrOrphanBonfiresAtOrigin()
        {
            yield return LoadSceneAndWaitAsync("Stage2_SunburnRidge");

            List<Component> bonfires = FindAllBonfiresInScene();
            Assert.GreaterOrEqual(bonfires.Count, 7,
                "Stage2_SunburnRidge should have at least 7 Bonfires (Zones 1–6 + Boss threshold).");

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < bonfires.Count; i++)
            {
                Component b = bonfires[i];
                Vector3 pos = b.transform.position;
                float distFromOriginXZ = new Vector2(pos.x, pos.z).magnitude;
                Assert.Greater(distFromOriginXZ, 2f,
                    $"Bonfire '{b.gameObject.name}' at {pos} looks orphaned at container origin (0,0,0).");

                if (TryGetMemberValue(b, "BonfireId", out object idObj) && idObj is string id && !string.IsNullOrEmpty(id))
                {
                    Assert.IsTrue(seenIds.Add(id), $"Duplicate BonfireId '{id}' found in Stage2_SunburnRidge.");
                }

                for (int j = i + 1; j < bonfires.Count; j++)
                {
                    float sep = Vector3.Distance(pos, bonfires[j].transform.position);
                    Assert.Greater(sep, 2.0f,
                        $"Duplicate overlapping Bonfires '{b.gameObject.name}' and '{bonfires[j].gameObject.name}' at {pos}.");
                }
            }
        }

        // =====================================================================
        // F3: Minecraft-Style Waystone Teleport UI (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F3_01_InteractingWithBonfire_OpensWaystoneTeleportUI()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component bonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            Assert.IsNotNull(bonfire);

            yield return InteractWithBonfireAsync(player, bonfire.gameObject);

            GameObject waystoneUi = FindWaystoneTeleportUI();
            Assert.IsNotNull(waystoneUi, "Interacting with an unlocked Bonfire must open the Waystone Teleport UI.");
        }

        [UnityTest]
        public IEnumerator F3_02_WaystoneUI_DisplaysMastersHouseAndUnlockedBonfires()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject southPine = FindNamedObjectInScene("SouthPine_StoneCampfire");
            Assert.IsNotNull(southPine);
            ClearLivingEnemiesNear(southPine.transform.position, 16f);

            Component spBonfire = FindBonfireComponentNear(southPine.transform.position, 6f);
            Assert.IsNotNull(spBonfire);
            yield return InteractWithBonfireAsync(player, spBonfire.gameObject);

            GameObject ui = FindWaystoneTeleportUI();
            Assert.IsNotNull(ui, "Waystone UI must open when interacting with SouthPine Bonfire.");

            Button hermitageBtn = FindDestinationRowButton(ui, "s1_master_hermitage", "Hermitage", "Am Sư Phụ");
            Button southPineBtn = FindDestinationRowButton(ui, "s1_south_pine", "South Pine", "Rừng Thông Nam");
            Assert.IsNotNull(hermitageBtn, "Waystone UI must list Master's Hermitage.");
            Assert.IsNotNull(southPineBtn, "Waystone UI must list South Pine Campfire.");
            Assert.IsTrue(hermitageBtn.interactable, "Master's Hermitage row should be unlocked & interactable.");
            Assert.IsTrue(southPineBtn.interactable, "South Pine row should be unlocked & interactable after lighting.");
        }

        [UnityTest]
        public IEnumerator F3_03_SelectingUnlockedDestination_TeleportsPlayerToTargetCoordinates()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject southPine = FindNamedObjectInScene("SouthPine_StoneCampfire");
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Assert.IsNotNull(southPine);
            Assert.IsNotNull(hermitage);

            ClearLivingEnemiesNear(southPine.transform.position, 16f);
            Component spBonfire = FindBonfireComponentNear(southPine.transform.position, 6f);
            Assert.IsNotNull(spBonfire);
            yield return InteractWithBonfireAsync(player, spBonfire.gameObject);
            CloseWaystoneUiIfOpen();
            yield return null;

            // Return to Master's Hermitage and interact there to open Waystone UI
            ClearLivingEnemiesNear(hermitage.transform.position, 16f);
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            Assert.IsNotNull(hermBonfire);
            yield return InteractWithBonfireAsync(player, hermBonfire.gameObject);

            GameObject ui = FindWaystoneTeleportUI();
            Assert.IsNotNull(ui, "Waystone UI must be open at Master's Hermitage.");

            Button southPineRow = FindDestinationRowButton(ui, "s1_south_pine", "South Pine", "Rừng Thông Nam");
            Assert.IsNotNull(southPineRow, "Expected South Pine destination button in Waystone UI.");
            southPineRow.onClick.Invoke();
            yield return null;

            Button teleportBtn = FindActionButtonByNameOrLabel(ui, "BtnTeleport", "Teleport", "Dịch chuyển");
            Assert.IsNotNull(teleportBtn, "Expected Teleport action button in Waystone UI.");
            Assert.IsTrue(teleportBtn.interactable, "Teleport button must be interactable for unlocked destination.");
            teleportBtn.onClick.Invoke();
            yield return null;
            yield return null;

            float distToTarget = Vector3.Distance(player.transform.position, spBonfire.transform.position);
            Assert.Less(distToTarget, 5.0f,
                $"Player should teleport within 5m of SouthPine Bonfire (actual distance {distToTarget:0.00}m).");
            Assert.IsNull(FindWaystoneTeleportUI(), "Waystone UI should close after teleporting.");
        }

        [UnityTest]
        public IEnumerator F3_04_CrossSceneWaystoneTeleport_WorksBetweenStage1DojoAndStage2()
        {
            ZenithSaveService.StartNewCampaign();

            // Unlock Dojo Bonfire first
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController dojoPlayer = FindPlayer();
            GameObject dojoNpc = FindNamedObjectInScene("RiggedSuFu")
                ?? Object.FindAnyObjectByType<MasterNpcInteractable>()?.gameObject;
            Component dojoBonfire = FindBonfireComponentNear(dojoNpc.transform.position, 10f);
            Assert.IsNotNull(dojoBonfire);
            yield return InteractWithBonfireAsync(dojoPlayer, dojoBonfire.gameObject);
            CloseWaystoneUiIfOpen();

            // Enter Stage 1, open Waystone UI, cross-scene teleport back to ZenithUnity Dojo
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");
            PlayerController s1Player = FindPlayer();
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            Assert.IsNotNull(hermBonfire);
            yield return InteractWithBonfireAsync(s1Player, hermBonfire.gameObject);

            GameObject ui = FindWaystoneTeleportUI();
            Assert.IsNotNull(ui);
            Button dojoRow = FindDestinationRowButton(ui, "dojo_master", "Master's Dojo", "Đạo Quán Sư Phụ");
            Assert.IsNotNull(dojoRow, "Dojo Bonfire must appear in Waystone UI.");
            Assert.IsTrue(dojoRow.interactable, "Dojo Bonfire must be selectable for cross-scene travel.");
            dojoRow.onClick.Invoke();
            yield return null;

            Button teleportBtn = FindActionButtonByNameOrLabel(ui, "BtnTeleport", "Teleport", "Dịch chuyển");
            Assert.IsNotNull(teleportBtn);
            teleportBtn.onClick.Invoke();

            yield return WaitRealtimeUntil(
                () => string.Equals(SceneManager.GetActiveScene().name, "ZenithUnity", StringComparison.OrdinalIgnoreCase),
                15f, "Cross-scene Waystone teleport from Stage1 to ZenithUnity Dojo did not load ZenithUnity.");
            yield return null;
            yield return null;

            // Now unlock Stage 2 Zone 1 and cross-scene teleport from Dojo -> Stage2_SunburnRidge
            yield return LoadSceneAndWaitAsync("Stage2_SunburnRidge");
            PlayerController s2Player = FindPlayer();
            Component s2Z1Bonfire = FindBonfireComponentNear(GetStage2ZoneWorldPos(1), 28f);
            Assert.IsNotNull(s2Z1Bonfire);
            ClearLivingEnemiesNear(s2Z1Bonfire.transform.position, 16f);
            yield return InteractWithBonfireAsync(s2Player, s2Z1Bonfire.gameObject);
            CloseWaystoneUiIfOpen();

            yield return LoadSceneAndWaitAsync("ZenithUnity");
            dojoPlayer = FindPlayer();
            dojoNpc = FindNamedObjectInScene("RiggedSuFu")
                ?? Object.FindAnyObjectByType<MasterNpcInteractable>()?.gameObject;
            dojoBonfire = FindBonfireComponentNear(dojoNpc.transform.position, 10f);
            yield return InteractWithBonfireAsync(dojoPlayer, dojoBonfire.gameObject);

            ui = FindWaystoneTeleportUI();
            Assert.IsNotNull(ui);
            Button s2Row = FindDestinationRowButton(ui, "s2_z1_sun_gate", "Sun Gate", "Cổng Hẻm Nắng");
            Assert.IsNotNull(s2Row, "Stage 2 Zone 1 Waystone must appear after unlocking.");
            Assert.IsTrue(s2Row.interactable, "Stage 2 Zone 1 Waystone must be interactable in campaign.");
            s2Row.onClick.Invoke();
            yield return null;

            teleportBtn = FindActionButtonByNameOrLabel(ui, "BtnTeleport", "Teleport", "Dịch chuyển");
            teleportBtn.onClick.Invoke();

            yield return WaitRealtimeUntil(
                () => string.Equals(SceneManager.GetActiveScene().name, "Stage2_SunburnRidge", StringComparison.OrdinalIgnoreCase),
                15f, "Cross-scene Waystone teleport from Dojo to Stage2_SunburnRidge did not load Stage2_SunburnRidge.");
        }

        [UnityTest]
        public IEnumerator F3_05_ClosingWaystoneUI_RestoresTimeScaleAndGameplayInput()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component bonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            Assert.IsNotNull(bonfire);

            yield return InteractWithBonfireAsync(player, bonfire.gameObject);
            GameObject ui = FindWaystoneTeleportUI();
            Assert.IsNotNull(ui, "Waystone UI should be open before testing close restoration.");

            Button closeBtn = FindActionButtonByNameOrLabel(ui, "BtnClose", "Close", "Đóng");
            Assert.IsNotNull(closeBtn, "Waystone UI must have a Close button.");
            closeBtn.onClick.Invoke();
            yield return null;
            yield return null;

            Assert.IsNull(FindWaystoneTeleportUI(), "Waystone UI must be closed after clicking Close.");
            Assert.That(Time.timeScale, Is.EqualTo(1f).Within(0.01f), "Time.timeScale must return to 1f after closing.");
            Assert.IsTrue(player.enabled, "PlayerController must remain enabled after closing Waystone UI.");
            var pInput = player.GetComponent<PlayerInput>();
            if (pInput != null)
            {
                Assert.IsTrue(pInput.inputIsActive, "PlayerInput must be active after closing Waystone UI.");
            }
        }

        // =====================================================================
        // F4: Rest, Full Heal/Posture, No Enemy Respawn & Combat Lockout (6 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F4_01_RestingAtBonfire_RestoresFullHP()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            Assert.IsNotNull(player.Health);
            player.Health.TakeDamage(65f);
            Assert.That(player.Health.HP, Is.EqualTo(player.Health.MaxHP - 65f).Within(0.1f));

            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component bonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            Assert.IsNotNull(bonfire);

            yield return InteractWithBonfireAsync(player, bonfire.gameObject);
            Assert.That(player.Health.HP, Is.EqualTo(player.Health.MaxHP).Within(0.01f),
                "Resting at Bonfire must restore PlayerHealth.HP to MaxHP.");
        }

        [UnityTest]
        public IEnumerator F4_02_RestingAtBonfire_ResetsPlayerStructureToZero()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            yield return BuildPlayerStructureAsync(player, 3);
            Assert.Greater(player.Structure, 35f, "Test setup expected player Structure > 35 before resting.");

            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component bonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            Assert.IsNotNull(bonfire);

            yield return InteractWithBonfireAsync(player, bonfire.gameObject);
            Assert.That(player.Structure, Is.EqualTo(0f).Within(0.01f),
                "Resting at Bonfire must reset PlayerController.Structure to 0.");
        }

        [UnityTest]
        public IEnumerator F4_03_RestingAtStage2Bonfire_CoolsSunburnHeatToZero()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage2_SunburnRidge");

            PlayerController player = FindPlayer();
            PlayerSunburnController sunburn = player.Sunburn ?? player.GetComponent<PlayerSunburnController>();
            Assert.IsNotNull(sunburn, "Expected PlayerSunburnController in Stage2_SunburnRidge.");

            sunburn.SetSunburnForTests(78f, SunburnTier.ScorchedEdge);
            Assert.Greater(sunburn.SunburnValue, 50f);

            Component z1Bonfire = FindBonfireComponentNear(GetStage2ZoneWorldPos(1), 28f);
            Assert.IsNotNull(z1Bonfire);
            ClearLivingEnemiesNear(z1Bonfire.transform.position, 16f);

            yield return InteractWithBonfireAsync(player, z1Bonfire.gameObject);

            Assert.That(sunburn.SunburnValue, Is.EqualTo(0f).Within(0.01f),
                "Resting at a Stage 2 Bonfire must cool SunburnValue to 0.");
            Assert.AreEqual(SunburnTier.Stable, sunburn.CurrentTier,
                "Resting at a Stage 2 Bonfire must restore SunburnTier.Stable.");
        }

        [UnityTest]
        public IEnumerator F4_04_RestingAtBonfire_DoesNotRespawnDeadEnemiesOrResetClearedCamp()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject southPine = FindNamedObjectInScene("SouthPine_StoneCampfire");
            Assert.IsNotNull(southPine);
            Component spBonfire = FindBonfireComponentNear(southPine.transform.position, 6f);
            Assert.IsNotNull(spBonfire);

            DesertEnemyController targetEnemy = FindNearestLivingEnemy(southPine.transform.position, 45f);
            Assert.IsNotNull(targetEnemy, "Expected at least one DesertEnemyController near SouthPine in Stage1.");

            EncounterZoneController camp = targetEnemy.GetComponentInParent<EncounterZoneController>();
            if (camp != null)
            {
                var campEnemies = camp.GetComponentsInChildren<DesertEnemyController>(true);
                for (int i = 0; i < campEnemies.Length; i++)
                {
                    KillEnemy(campEnemies[i]);
                }
            }
            else
            {
                KillEnemy(targetEnemy);
            }

            // Ensure no other living enemy sits within proximity lockout radius of SouthPine
            ClearLivingEnemiesNear(spBonfire.transform.position, 16f);
            yield return null;

            Assert.IsTrue(targetEnemy.IsDead, "Killed enemy must be dead before Bonfire rest.");
            if (camp != null)
            {
                Assert.IsTrue(camp.IsCleared, "Cleared camp should report IsCleared == true.");
                Assert.AreEqual(0, camp.AliveEnemyCount, "Cleared camp must have 0 alive enemies.");
            }

            player.Health.TakeDamage(30f);
            yield return InteractWithBonfireAsync(player, spBonfire.gameObject);

            Assert.That(player.Health.HP, Is.EqualTo(player.Health.MaxHP).Within(0.01f),
                "Bonfire rest must heal player.");
            Assert.IsTrue(targetEnemy.IsDead,
                "Bonfire rest MUST NOT respawn dead DesertEnemyController (no enemy respawn requirement).");
            if (camp != null)
            {
                Assert.IsTrue(camp.IsCleared, "Cleared EncounterZoneController must remain cleared after Bonfire rest.");
                Assert.AreEqual(0, camp.AliveEnemyCount, "Cleared camp AliveEnemyCount must remain 0 after rest.");
            }
        }

        [UnityTest]
        public IEnumerator F4_05_CombatLockout_BlocksRestHealAndTeleportWhenEnemyIsAggroed()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject southPine = FindNamedObjectInScene("SouthPine_StoneCampfire");
            Assert.IsNotNull(southPine);
            Component spBonfire = FindBonfireComponentNear(southPine.transform.position, 6f);
            Assert.IsNotNull(spBonfire);

            // Unlock SouthPine first while peaceful
            DesertEnemyController nearbyEnemy = FindNearestLivingEnemy(southPine.transform.position, 45f);
            Assert.IsNotNull(nearbyEnemy, "Expected a living DesertEnemyController in Stage1 for aggro lockout test.");

            // Warp enemy far temporarily? No, alert enemy after moving it outside lockout, OR use Hermitage & warp enemy to aggro!
            // Keep Hermitage clean first, unlock SouthPine only if peaceful; simpler: aggro nearbyEnemy right after warping player to Hermitage?
            // Wait: Hermitage is auto-unlocked! So warp nearbyEnemy within sight/aggro near Hermitage OR warp player to SouthPine's enemy.
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            Assert.IsNotNull(hermBonfire);

            WarpPlayer(player, hermBonfire.transform.position + Vector3.back * 1.4f);
            yield return null;

            // Place a living enemy 14m away and explicitly aggro it onto the player
            WarpEnemy(nearbyEnemy, hermBonfire.transform.position + Vector3.forward * 14f);
            nearbyEnemy.AlertFromZone(player);
            yield return null;

            Assert.IsTrue(nearbyEnemy.IsAggroed, "Enemy must be aggroed for combat lockout verification.");

            player.Health.TakeDamage(45f);
            float damagedHp = player.Health.HP;

            yield return InteractWithBonfireAsync(player, hermBonfire.gameObject);

            Assert.IsNull(FindWaystoneTeleportUI(),
                "Waystone Teleport UI must NOT open when an enemy is aggroed.");
            Assert.That(player.Health.HP, Is.EqualTo(damagedHp).Within(0.01f),
                "Bonfire must NOT heal player while enemy IsAggroed == true.");

            object[] args = { null };
            bool invoked = TryInvokeBonfireServiceMethod("IsInteractionBlocked", out object blockedObj, args);
            Assert.IsTrue(invoked && blockedObj is bool blocked && blocked,
                "BonfireCheckpointService.IsInteractionBlocked must return true while enemy IsAggroed.");
        }

        [UnityTest]
        public IEnumerator F4_06_CombatLockout_BlocksRestAndTeleportWhenUnaggroedEnemyIsWithinProximity()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            Assert.IsNotNull(hermBonfire);

            DesertEnemyController enemy = FindNearestLivingEnemy(hermBonfire.transform.position, 250f);
            Assert.IsNotNull(enemy, "Expected a living DesertEnemyController in Stage1.");

            // Place un-aggroed living enemy within proximity lockout radius (5m)
            WarpPlayer(player, hermBonfire.transform.position + Vector3.back * 1.4f);
            WarpEnemy(enemy, hermBonfire.transform.position + Vector3.forward * 4.5f);
            yield return null;

            Assert.IsFalse(enemy.IsDead);
            player.Health.TakeDamage(40f);
            float hpBefore = player.Health.HP;

            yield return InteractWithBonfireAsync(player, hermBonfire.gameObject);

            Assert.IsNull(FindWaystoneTeleportUI(),
                "Waystone Teleport UI must remain locked when a living enemy is within proximity lockout radius.");
            Assert.That(player.Health.HP, Is.EqualTo(hpBefore).Within(0.01f),
                "Bonfire must NOT heal player when a living enemy is within proximity lockout radius.");
        }

        // =====================================================================
        // F5: Soulslike Death Respawn & Boss-Door Reset (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F5_01_OutsideDeath_RevivesAtNearestActivatedBonfireAndPreservesDeadEnemies()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject southPine = FindNamedObjectInScene("SouthPine_StoneCampfire");
            Assert.IsNotNull(southPine);
            Component spBonfire = FindBonfireComponentNear(southPine.transform.position, 6f);
            Assert.IsNotNull(spBonfire);

            DesertEnemyController fallenEnemy = FindNearestLivingEnemy(southPine.transform.position, 45f);
            Assert.IsNotNull(fallenEnemy);
            KillEnemy(fallenEnemy);
            ClearLivingEnemiesNear(spBonfire.transform.position, 16f);

            // Activate SouthPine Bonfire
            yield return InteractWithBonfireAsync(player, spBonfire.gameObject);
            CloseWaystoneUiIfOpen();

            // Move 30m away from SouthPine (still closer to SouthPine than Hermitage) and die
            WarpPlayer(player, spBonfire.transform.position + new Vector3(24f, 1f, 0f));
            yield return null;

            player.Health.TakeDamage(9999f);
            Assert.IsTrue(player.Health.IsDead);

            yield return WaitRealtimeUntil(
                () => PlayerDeathOverlayUI.Instance != null && PlayerDeathOverlayUI.Instance.IsModalVisible,
                5f, "PlayerDeathOverlayUI modal did not become visible after outside death.");

            PlayerDeathOverlayUI.Instance.RetryCurrentStage();
            yield return null;
            yield return null;

            float distToSouthPine = Vector3.Distance(player.transform.position, spBonfire.transform.position);
            Assert.Less(distToSouthPine, 6.0f,
                $"Player should revive at nearest activated Bonfire (SouthPine), actual distance {distToSouthPine:0.00}m.");
            Assert.IsFalse(player.Health.IsDead, "Player must be alive after Bonfire respawn.");
            Assert.IsTrue(fallenEnemy.IsDead, "Dead enemies must remain dead after Soulslike Bonfire respawn.");
        }

        [UnityTest]
        public IEnumerator F5_02_LavaBossArenaDeath_AfterStage2Entry_RespawnsAtStage2PreBossBonfire()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage2_SunburnRidge");

            GameObject s2BossPortal = FindNamedObjectInScene("Portal_S2_ToLavaBossArena");
            Assert.IsNotNull(s2BossPortal, "Expected Portal_S2_ToLavaBossArena in Stage2_SunburnRidge.");
            Component s2BossDoorBonfire = FindBonfireComponentNear(s2BossPortal.transform.position, 12f);
            Assert.IsNotNull(s2BossDoorBonfire, "Expected Stage 2 pre-Boss Bonfire.");

            TryInvokeBonfireServiceMethod("NotifyEnteringBossArena", out _, "Stage2_SunburnRidge", "s2_z6_boss_door");
            yield return LoadSceneAndWaitAsync("LavaBossArena");

            PlayerController player = FindPlayer();
            BossOutcomeOverlay overlay = Object.FindAnyObjectByType<BossOutcomeOverlay>(FindObjectsInactive.Include);
            Assert.IsNotNull(overlay, "Expected BossOutcomeOverlay in LavaBossArena.");

            player.Health.TakeDamage(9999f);
            Assert.IsTrue(player.Health.IsDead);

            yield return WaitRealtimeUntil(
                () => overlay.Visible && overlay.panel != null && overlay.panel.gameObject.activeInHierarchy && overlay.panel.alpha > 0.5f,
                5f, "BossOutcomeOverlay defeat panel did not reveal after death in LavaBossArena.");

            Assert.IsNotNull(overlay.retry, "BossOutcomeOverlay retry/respawn button must exist.");
            overlay.retry.onClick.Invoke();

            yield return WaitRealtimeUntil(
                () => string.Equals(SceneManager.GetActiveScene().name, "Stage2_SunburnRidge", StringComparison.OrdinalIgnoreCase),
                15f, "Defeat in LavaBossArena after entering from Stage 2 must respawn player outside at Stage2_SunburnRidge pre-Boss Bonfire.");
            yield return null;
            yield return null;

            PlayerController revivedPlayer = FindPlayer();
            GameObject respawnPortal = FindNamedObjectInScene("Portal_S2_ToLavaBossArena");
            Assert.IsNotNull(revivedPlayer);
            Assert.IsNotNull(respawnPortal);
            float dist = Vector3.Distance(revivedPlayer.transform.position, respawnPortal.transform.position);
            Assert.Less(dist, 14f,
                $"Respawned player should appear at Stage 2 pre-Boss Bonfire near Portal_S2_ToLavaBossArena (dist={dist:0.00}m).");
            Assert.IsFalse(revivedPlayer.Health.IsDead);
        }

        [UnityTest]
        public IEnumerator F5_03_LavaBossArenaDeath_AfterStage1Entry_RespawnsAtStage1PreBossBonfire()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            TryInvokeBonfireServiceMethod("NotifyEnteringBossArena", out _, "Stage1_MountainForest", "s1_boss_door");
            yield return LoadSceneAndWaitAsync("LavaBossArena");

            PlayerController player = FindPlayer();
            BossOutcomeOverlay overlay = Object.FindAnyObjectByType<BossOutcomeOverlay>(FindObjectsInactive.Include);
            Assert.IsNotNull(overlay);

            player.Health.TakeDamage(9999f);
            yield return WaitRealtimeUntil(
                () => overlay.Visible && overlay.panel != null && overlay.panel.gameObject.activeInHierarchy && overlay.panel.alpha > 0.5f,
                5f, "BossOutcomeOverlay defeat panel did not reveal.");

            overlay.retry.onClick.Invoke();

            yield return WaitRealtimeUntil(
                () => string.Equals(SceneManager.GetActiveScene().name, "Stage1_MountainForest", StringComparison.OrdinalIgnoreCase),
                15f, "Defeat in LavaBossArena after entering from Stage 1 must respawn at Stage1_MountainForest pre-Boss Bonfire.");
            yield return null;

            PlayerController revived = FindPlayer();
            GameObject s1BossPortal = FindNamedObjectInScene("BossArenaPortal");
            Assert.IsNotNull(revived);
            Assert.IsNotNull(s1BossPortal);
            float dist = Vector3.Distance(revived.transform.position, s1BossPortal.transform.position);
            Assert.Less(dist, 14f,
                $"Player should respawn at Stage 1 pre-Boss Bonfire near BossArenaPortal (dist={dist:0.00}m).");
        }

        [UnityTest]
        public IEnumerator F5_04_ReenteringLavaBossArenaAfterDeath_ResetsBossHPAndState()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage2_SunburnRidge");
            TryInvokeBonfireServiceMethod("NotifyEnteringBossArena", out _, "Stage2_SunburnRidge", "s2_z6_boss_door");
            yield return LoadSceneAndWaitAsync("LavaBossArena");

            LavaBossController boss = Object.FindAnyObjectByType<LavaBossController>();
            PlayerController player = FindPlayer();
            BossOutcomeOverlay overlay = Object.FindAnyObjectByType<BossOutcomeOverlay>(FindObjectsInactive.Include);
            Assert.IsNotNull(boss);
            Assert.IsNotNull(player);
            Assert.IsNotNull(overlay);

            // Push Boss below 50% HP into PhaseTwo
            float dmgToPhaseTwo = boss.config.maxHP * 0.60f;
            boss.TakeCombatHit(Vector3.forward, 2f, dmgToPhaseTwo, 10f, true, false, false);
            Assert.Less(boss.HP, boss.config.maxHP * 0.5f, "Boss HP should drop below 50% before player death.");

            player.Health.TakeDamage(9999f);
            yield return WaitRealtimeUntil(
                () => overlay.Visible && overlay.panel != null && overlay.panel.gameObject.activeInHierarchy && overlay.panel.alpha > 0.5f,
                5f, "BossOutcomeOverlay did not appear.");

            overlay.retry.onClick.Invoke();
            yield return WaitRealtimeUntil(
                () => string.Equals(SceneManager.GetActiveScene().name, "Stage2_SunburnRidge", StringComparison.OrdinalIgnoreCase),
                15f, "Expected respawn outside Boss room before re-entry.");

            // Re-enter LavaBossArena
            yield return LoadSceneAndWaitAsync("LavaBossArena");
            LavaBossController resetBoss = Object.FindAnyObjectByType<LavaBossController>();
            Assert.IsNotNull(resetBoss);
            Assert.That(resetBoss.HP, Is.EqualTo(resetBoss.config.maxHP).Within(0.1f),
                "Re-entering LavaBossArena after defeat must reset Boss HP to full.");
            Assert.IsFalse(resetBoss.PhaseTwo, "Boss PhaseTwo must reset on re-entry.");
            Assert.AreNotEqual(LavaBossController.Mode.Dead, resetBoss.State, "Boss must not remain Dead on re-entry.");
        }

        [UnityTest]
        public IEnumerator F5_05_DeathRespawn_RestoresFullHPZeroStructureAndNormalTimeScale()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            yield return BuildPlayerStructureAsync(player, 3);
            Assert.Greater(player.Structure, 35f);

            player.Health.TakeDamage(9999f);
            yield return WaitRealtimeUntil(
                () => PlayerDeathOverlayUI.Instance != null && PlayerDeathOverlayUI.Instance.IsModalVisible,
                5f, "PlayerDeathOverlayUI modal did not appear.");

            PlayerDeathOverlayUI.Instance.RetryCurrentStage();
            yield return null;
            yield return null;

            Assert.That(player.Health.HP, Is.EqualTo(player.Health.MaxHP).Within(0.01f),
                "Death respawn must restore HP to MaxHP.");
            Assert.That(player.Structure, Is.EqualTo(0f).Within(0.01f),
                "Death respawn must reset Structure to 0.");
            Assert.That(Time.timeScale, Is.EqualTo(1f).Within(0.01f),
                "Death respawn must restore Time.timeScale to 1.");
            Assert.IsFalse(player.IsStructureBroken, "Death respawn must clear guard-broken stun.");
        }

        // =====================================================================
        // F6: Additive Bonfire Save Persistence (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F6_01_SaveCurrentProgress_PersistsUnlockedBonfiresAndActiveCheckpoint()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject southPine = FindNamedObjectInScene("SouthPine_StoneCampfire");
            GameObject riverside = FindNamedObjectInScene("Riverside_StoneCampfire");
            Assert.IsNotNull(southPine);
            Assert.IsNotNull(riverside);

            ClearLivingEnemiesNear(southPine.transform.position, 16f);
            ClearLivingEnemiesNear(riverside.transform.position, 16f);

            Component spBonfire = FindBonfireComponentNear(southPine.transform.position, 6f);
            Component rsBonfire = FindBonfireComponentNear(riverside.transform.position, 6f);
            Assert.IsNotNull(spBonfire);
            Assert.IsNotNull(rsBonfire);

            yield return InteractWithBonfireAsync(player, spBonfire.gameObject);
            CloseWaystoneUiIfOpen();
            yield return InteractWithBonfireAsync(player, rsBonfire.gameObject);
            CloseWaystoneUiIfOpen();

            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress(capturePlayerTransform: true),
                "ZenithSaveService.SaveCurrentProgress must succeed.");

            ZenithSaveData summary = ZenithSaveService.PeekSaveSummary();
            Assert.IsNotNull(summary);
            Assert.IsNotNull(summary.unlockedBonfireIds);
            Assert.IsTrue(summary.unlockedBonfireIds.Contains("s1_south_pine"), "Saved data must contain s1_south_pine.");
            Assert.IsTrue(summary.unlockedBonfireIds.Contains("s1_riverside"), "Saved data must contain s1_riverside.");
            Assert.AreEqual("s1_riverside", summary.activeBonfireId,
                "Active checkpoint Bonfire ID must match the most recently rested Bonfire.");
        }

        [UnityTest]
        public IEnumerator F6_02_LoadSavedProgress_RestoresUnlockedBonfiresAcrossReload()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject southPine = FindNamedObjectInScene("SouthPine_StoneCampfire");
            ClearLivingEnemiesNear(southPine.transform.position, 16f);
            Component spBonfire = FindBonfireComponentNear(southPine.transform.position, 6f);
            Assert.IsNotNull(spBonfire);

            yield return InteractWithBonfireAsync(player, spBonfire.gameObject);
            CloseWaystoneUiIfOpen();
            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());

            // Simulate fresh boot / reset in-memory Bonfire state
            TryInvokeBonfireServiceMethod("ResetForNewCampaign", out _);
            Assert.IsTrue(ZenithSaveService.LoadSavedProgress(out string targetScene));
            Assert.AreEqual("Stage1_MountainForest", targetScene);

            yield return LoadSceneAndWaitAsync(targetScene);
            PlayerController reloadedPlayer = FindPlayer();
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            yield return InteractWithBonfireAsync(reloadedPlayer, hermBonfire.gameObject);

            GameObject ui = FindWaystoneTeleportUI();
            Assert.IsNotNull(ui);
            Button spRow = FindDestinationRowButton(ui, "s1_south_pine", "South Pine", "Rừng Thông Nam");
            Assert.IsNotNull(spRow);
            Assert.IsTrue(spRow.interactable, "Unlocked SouthPine Bonfire must remain unlocked after save/load.");
        }

        [UnityTest]
        public IEnumerator F6_03_AtomicTmpAndBakReliability_PreservedWithBonfireSaveFields()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject southPine = FindNamedObjectInScene("SouthPine_StoneCampfire");
            GameObject eastRuins = FindNamedObjectInScene("EastRuins_StoneCampfire");
            ClearLivingEnemiesNear(southPine.transform.position, 16f);
            ClearLivingEnemiesNear(eastRuins.transform.position, 16f);

            Component spBonfire = FindBonfireComponentNear(southPine.transform.position, 6f);
            Component erBonfire = FindBonfireComponentNear(eastRuins.transform.position, 6f);

            yield return InteractWithBonfireAsync(player, spBonfire.gameObject);
            CloseWaystoneUiIfOpen();
            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());

            yield return InteractWithBonfireAsync(player, erBonfire.gameObject);
            CloseWaystoneUiIfOpen();
            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());

            string savePath = ZenithSaveService.SavePath;
            Assert.IsFalse(File.Exists(savePath + ".tmp"), "Atomic save must never leave a dangling .tmp file.");
            Assert.IsTrue(File.Exists(savePath + ".bak"), "Second save must retain previous valid save in .bak.");

            ZenithSaveData primary = JsonUtility.FromJson<ZenithSaveData>(File.ReadAllText(savePath));
            ZenithSaveData backup = JsonUtility.FromJson<ZenithSaveData>(File.ReadAllText(savePath + ".bak"));
            Assert.AreEqual("s1_east_ruins", primary.activeBonfireId);
            Assert.AreEqual("s1_south_pine", backup.activeBonfireId);
        }

        [UnityTest]
        public IEnumerator F6_04_PrepareTrainingSession_DoesNotClobberCampaignBonfireProgress()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject southPine = FindNamedObjectInScene("SouthPine_StoneCampfire");
            ClearLivingEnemiesNear(southPine.transform.position, 16f);
            Component spBonfire = FindBonfireComponentNear(southPine.transform.position, 6f);

            yield return InteractWithBonfireAsync(player, spBonfire.gameObject);
            CloseWaystoneUiIfOpen();
            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());

            string beforeJson = File.ReadAllText(ZenithSaveService.SavePath);

            // Enter Dojo training session and interact with Dojo Bonfire
            ZenithSaveService.PrepareTrainingSession();
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            Assert.IsFalse(ZenithProgressionState.IsCampaignSession,
                "PrepareTrainingSession must keep IsCampaignSession = false.");

            PlayerController dojoPlayer = FindPlayer();
            GameObject dojoNpc = FindNamedObjectInScene("RiggedSuFu")
                ?? Object.FindAnyObjectByType<MasterNpcInteractable>()?.gameObject;
            Component dojoBonfire = FindBonfireComponentNear(dojoNpc.transform.position, 10f);
            yield return InteractWithBonfireAsync(dojoPlayer, dojoBonfire.gameObject);
            CloseWaystoneUiIfOpen();
            yield return null;
            yield return null;

            string afterJson = File.ReadAllText(ZenithSaveService.SavePath);
            Assert.AreEqual(beforeJson, afterJson,
                "Training session in ZenithUnity must NOT overwrite campaign Bonfire save file.");
        }

        [UnityTest]
        public IEnumerator F6_05_LegacyV1JsonWithoutBonfireFields_LoadsCleanlyWithSafeDefaults()
        {
            string legacyJson = @"{
  ""version"": 1,
  ""savedAtUtc"": ""2026-12-01T10:00:00.0000000Z"",
  ""sceneName"": ""Stage1_MountainForest"",
  ""hasPlayerPosition"": true,
  ""posX"": 12.5,
  ""posY"": 3.0,
  ""posZ"": -150.0,
  ""rotY"": 90.0,
  ""hasSpokenToMasterStory"": true,
  ""hasDefeatedLavaBoss"": false,
  ""hasVisitedStage2"": false,
  ""hasExperiencedStage2Shade"": false,
  ""trackedQuestId"": ""main_zenith"",
  ""keyItemIds"": [],
  ""gold"": 500,
  ""stoneTier1"": 3,
  ""stoneTier2"": 1,
  ""stoneTier3"": 0,
  ""consumableCounts"": [2, 1, 1, 2],
  ""accessories"": [],
  ""openedChestIds"": [],
  ""learnedSkillIds"": [],
  ""equippedSkillSlots"": ["""", """", """", """", """", """", """", """"]
}";
            string savePath = ZenithSaveService.SavePath;
            string dir = Path.GetDirectoryName(savePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(savePath, legacyJson);

            Assert.IsTrue(ZenithSaveService.HasSaveFile, "Legacy v1 JSON without Bonfire fields must be recognized.");
            ZenithSaveData summary = ZenithSaveService.PeekSaveSummary();
            Assert.IsNotNull(summary);
            Assert.IsNotNull(summary.unlockedBonfireIds, "unlockedBonfireIds must default to non-null list.");
            Assert.AreEqual(0, summary.unlockedBonfireIds.Count);
            Assert.IsNotNull(summary.activeBonfireId);

            Assert.IsTrue(ZenithSaveService.LoadSavedProgress(out string targetScene),
                "LoadSavedProgress must load legacy v1 JSON cleanly.");
            Assert.AreEqual("Stage1_MountainForest", targetScene);
            Assert.AreEqual(500, PlayerInventoryService.Gold);
            yield return null;
        }

        // =====================================================================
        // Local Test Helpers
        // =====================================================================

        private static GameObject FindNamedObjectInScene(string objectName)
        {
            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid()) return null;
            var roots = active.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform found = FindTransformRecursive(roots[i].transform, objectName);
                if (found != null) return found.gameObject;
            }
            return GameObject.Find(objectName);
        }

        private static Transform FindTransformRecursive(Transform current, string name)
        {
            if (current == null) return null;
            if (string.Equals(current.name, name, StringComparison.Ordinal)) return current;
            for (int i = 0; i < current.childCount; i++)
            {
                Transform hit = FindTransformRecursive(current.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
        }

        private static void AssertHasValidMesh(GameObject go, string label)
        {
            var meshRenderers = go.GetComponentsInChildren<MeshRenderer>(false);
            bool foundMesh = false;
            for (int i = 0; i < meshRenderers.Length; i++)
            {
                MeshRenderer mr = meshRenderers[i];
                if (mr == null || !mr.enabled) continue;
                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0)
                {
                    Bounds b = mr.bounds;
                    Assert.IsFalse(float.IsNaN(b.size.x) || float.IsInfinity(b.size.x),
                        $"{label}: MeshRenderer '{mr.name}' has non-finite bounds.");
                    foundMesh = true;
                    break;
                }
            }
            Assert.IsTrue(foundMesh, $"{label}: Expected at least one enabled MeshRenderer with non-empty Mesh.");
        }

        private static void CloseWaystoneUiIfOpen()
        {
            GameObject ui = FindWaystoneTeleportUI();
            if (ui == null) return;

            Button closeBtn = FindActionButtonByNameOrLabel(ui, "BtnClose", "Close", "Đóng");
            if (closeBtn != null)
            {
                closeBtn.onClick.Invoke();
                return;
            }

            var comp = ui.GetComponent<MonoBehaviour>();
            if (comp != null)
            {
                var closeMethod = comp.GetType().GetMethod("Close");
                closeMethod?.Invoke(comp, null);
            }
        }

        private static Button FindDestinationRowButton(GameObject waystoneUi, string idNeedle, params string[] labelNeedles)
        {
            if (waystoneUi == null) return null;
            var buttons = waystoneUi.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                Button btn = buttons[i];
                if (btn == null) continue;
                if (!string.IsNullOrEmpty(idNeedle) &&
                    btn.gameObject.name.IndexOf(idNeedle, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return btn;
                }

                var texts = btn.GetComponentsInChildren<TMP_Text>(true);
                for (int t = 0; t < texts.Length; t++)
                {
                    string txt = texts[t] != null ? texts[t].text : null;
                    if (string.IsNullOrEmpty(txt)) continue;
                    for (int n = 0; n < labelNeedles.Length; n++)
                    {
                        if (!string.IsNullOrEmpty(labelNeedles[n]) &&
                            txt.IndexOf(labelNeedles[n], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return btn;
                        }
                    }
                }
            }
            return null;
        }

        private static Button FindActionButtonByNameOrLabel(GameObject root, string goName, params string[] labelNeedles)
        {
            if (root == null) return null;
            var buttons = root.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                Button btn = buttons[i];
                if (btn == null) continue;
                if (string.Equals(btn.gameObject.name, goName, StringComparison.OrdinalIgnoreCase))
                {
                    return btn;
                }

                var tmp = btn.GetComponentInChildren<TMP_Text>(true);
                if (tmp != null && !string.IsNullOrEmpty(tmp.text))
                {
                    for (int n = 0; n < labelNeedles.Length; n++)
                    {
                        if (tmp.text.IndexOf(labelNeedles[n], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return btn;
                        }
                    }
                }
            }
            return null;
        }

        private static IEnumerator BuildPlayerStructureAsync(PlayerController player, int hits)
        {
            player.SetTestInputs(Vector2.zero, false, true);
            yield return null;
            while (player.IsParryWindowActive)
            {
                yield return null;
            }

            for (int i = 0; i < hits; i++)
            {
                player.ReceiveEnemyAttack(player.transform, 0f, null, AttackHeight.HighMid, 0f);
            }

            player.ClearTestInputOverride();
            yield return null;
        }

        private static DesertEnemyController FindNearestLivingEnemy(Vector3 pos, float maxRadius)
        {
            var enemies = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude);
            DesertEnemyController best = null;
            float bestSq = maxRadius * maxRadius;
            for (int i = 0; i < enemies.Length; i++)
            {
                var e = enemies[i];
                if (e == null || e.IsDead) continue;
                float sq = (e.transform.position - pos).sqrMagnitude;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    best = e;
                }
            }
            return best;
        }

        private static void ClearLivingEnemiesNear(Vector3 pos, float radius)
        {
            var enemies = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude);
            float rSq = radius * radius;
            for (int i = 0; i < enemies.Length; i++)
            {
                var e = enemies[i];
                if (e == null || e.IsDead) continue;
                if ((e.transform.position - pos).sqrMagnitude <= rSq)
                {
                    KillEnemy(e);
                }
            }
        }

        private static void KillEnemy(DesertEnemyController enemy)
        {
            if (enemy == null || enemy.IsDead) return;
            enemy.TakeCombatHit(Vector3.forward, 0f, enemy.MaxHP + 500f, 0f, true, false, false);
        }

        private static void WarpEnemy(DesertEnemyController enemy, Vector3 pos)
        {
            if (enemy == null) return;
            var cc = enemy.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            enemy.transform.position = pos;
            if (cc != null) cc.enabled = true;

            const System.Reflection.BindingFlags Flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            System.Type enemyType = typeof(DesertEnemyController);
            System.Reflection.FieldInfo homeField = enemyType.GetField("homePosition", Flags);
            if (homeField != null)
            {
                Vector3 oldHome = (Vector3)homeField.GetValue(enemy);
                homeField.SetValue(enemy, pos);
                if ((pos - oldHome).sqrMagnitude > 2500f)
                {
                    enemyType.GetField("encounterZone", Flags)?.SetValue(enemy, null);
                }
            }

            Physics.SyncTransforms();
        }
    }
}
