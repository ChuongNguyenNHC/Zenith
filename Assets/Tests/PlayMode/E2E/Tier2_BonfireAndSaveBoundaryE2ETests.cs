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
    /// Tier 2 Boundary Value Analysis (BVA) &amp; Corner Case E2E Tests for Features 1–6:
    /// 5 boundary/edge-case tests per feature (30 tests total).
    /// </summary>
    [TestFixture]
    public sealed class Tier2_BonfireAndSaveBoundaryE2ETests : E2ETestBase
    {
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
        // F1 BVA: 3D Model & Ink & Ember VFX Boundaries (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F1_BVA_01_LitVsUnlitBonfire_LightIntensityAndRangeRemainValid()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            GameObject southPine = FindNamedObjectInScene("SouthPine_StoneCampfire");
            Assert.IsNotNull(southPine);
            ClearLivingEnemiesNear(southPine.transform.position, 16f);

            Component spBonfire = FindBonfireComponentNear(southPine.transform.position, 6f);
            Assert.IsNotNull(spBonfire);

            Light lightUnlit = spBonfire.GetComponentsInChildren<Light>(false).FirstOrDefault(l => l.type == LightType.Point);
            Assert.IsNotNull(lightUnlit);
            float unlitIntensity = lightUnlit.intensity;
            Assert.Greater(unlitIntensity, 0f, "Even an unlit Bonfire should emit subtle ember light.");
            Assert.Greater(lightUnlit.range, 0f);

            PlayerController player = FindPlayer();
            yield return InteractWithBonfireAsync(player, spBonfire.gameObject);
            CloseWaystoneUiIfOpen();
            yield return null;

            float litIntensity = lightUnlit.intensity;
            Assert.Greater(litIntensity, unlitIntensity,
                "Lighting a Bonfire must increase its point light intensity.");
            Assert.IsFalse(float.IsNaN(litIntensity) || float.IsInfinity(litIntensity));
        }

        [UnityTest]
        public IEnumerator F1_BVA_02_MultipleBonfiresActiveSimultaneously_AllMaintainIndependentVisuals()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            List<Component> bonfires = FindAllBonfiresInScene();
            Assert.GreaterOrEqual(bonfires.Count, 9,
                "Stage1_MountainForest must host Master's Hermitage + 7 campfires/brazier + Boss door (>= 9 Bonfires).");

            var seenLights = new HashSet<Light>();
            var seenParticles = new HashSet<ParticleSystem>();
            for (int i = 0; i < bonfires.Count; i++)
            {
                GameObject go = bonfires[i].gameObject;
                Assert.IsTrue(HasInkAndEmberBonfireVisuals(go),
                    $"Bonfire '{go.name}' failed concurrent visual integrity check.");

                Light l = go.GetComponentInChildren<Light>(false);
                ParticleSystem ps = go.GetComponentInChildren<ParticleSystem>(false);
                Assert.IsNotNull(l);
                Assert.IsNotNull(ps);
                Assert.IsTrue(seenLights.Add(l), $"Shared Light instance on '{go.name}'.");
                Assert.IsTrue(seenParticles.Add(ps), $"Shared ParticleSystem instance on '{go.name}'.");
            }
        }

        [UnityTest]
        public IEnumerator F1_BVA_03_BonfireVfx_SurvivesPauseAndResumeTimeScale()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component bonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            Assert.IsNotNull(bonfire);

            Time.timeScale = 0f;
            yield return null;
            yield return null;
            Time.timeScale = 1f;
            yield return null;

            Assert.IsTrue(HasInkAndEmberBonfireVisuals(bonfire.gameObject),
                "Bonfire mesh, particles, and light must survive Time.timeScale = 0 -> 1 transitions.");
            Light pointLight = bonfire.GetComponentInChildren<Light>(false);
            Assert.IsNotNull(pointLight);
            Assert.Greater(pointLight.intensity, 0f);
            Assert.IsFalse(float.IsNaN(pointLight.intensity));
        }

        [UnityTest]
        public IEnumerator F1_BVA_04_BonfireVfx_SurvivesSceneReload()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");
            int firstCount = FindAllBonfiresInScene().Count;
            Assert.GreaterOrEqual(firstCount, 9);

            yield return LoadSceneAndWaitAsync("ZenithUnity");
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            List<Component> reloadedBonfires = FindAllBonfiresInScene();
            Assert.AreEqual(firstCount, reloadedBonfires.Count,
                "Reloading Stage1_MountainForest must produce the exact same Bonfire count without duplicates.");
            foreach (Component b in reloadedBonfires)
            {
                Assert.IsTrue(HasInkAndEmberBonfireVisuals(b.gameObject),
                    $"Bonfire '{b.gameObject.name}' lost 3D/VFX after scene reload.");
            }
        }

        [UnityTest]
        public IEnumerator F1_BVA_05_BonfireTransformsAndBounds_AreFiniteAndGrounded()
        {
            string[] scenes = { "Stage1_MountainForest", "Stage2_SunburnRidge" };
            for (int s = 0; s < scenes.Length; s++)
            {
                yield return LoadSceneAndWaitAsync(scenes[s]);
                List<Component> bonfires = FindAllBonfiresInScene();
                Assert.Greater(bonfires.Count, 0);

                for (int i = 0; i < bonfires.Count; i++)
                {
                    Vector3 p = bonfires[i].transform.position;
                    Assert.IsFalse(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z),
                        $"Bonfire '{bonfires[i].gameObject.name}' has NaN position.");
                    Assert.IsFalse(float.IsInfinity(p.x) || float.IsInfinity(p.y) || float.IsInfinity(p.z),
                        $"Bonfire '{bonfires[i].gameObject.name}' has Infinite position.");
                    Assert.That(p.y, Is.InRange(-20f, 150f),
                        $"Bonfire '{bonfires[i].gameObject.name}' height {p.y} out of playable terrain bounds.");

                    var renderers = bonfires[i].GetComponentsInChildren<MeshRenderer>(false);
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        Bounds b = renderers[r].bounds;
                        Assert.IsFalse(float.IsNaN(b.extents.x) || float.IsInfinity(b.extents.x),
                            $"Renderer '{renderers[r].name}' has non-finite bounds.");
                    }
                }
            }
        }

        // =====================================================================
        // F2 BVA: Runtime Bonfire Anchor Boundaries (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F2_BVA_01_Stage1BoundaryCampfire_GrottoShrineBrazierEdgeAttachment()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            GameObject grotto = FindNamedObjectInScene("Grotto_ShrineBrazier");
            Assert.IsNotNull(grotto, "Grotto_ShrineBrazier not found in Stage1_MountainForest.");

            Component bonfire = FindBonfireComponentNear(grotto.transform.position, 5f);
            Assert.IsNotNull(bonfire, "Western boundary Grotto_ShrineBrazier must have a Bonfire attached.");
            Assert.IsTrue(HasInkAndEmberBonfireVisuals(bonfire.gameObject));
        }

        [UnityTest]
        public IEnumerator F2_BVA_02_Stage1BoundaryCampfire_WatchtowerEdgeAttachment()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            GameObject watchtower = FindNamedObjectInScene("Watchtower_StoneCampfire");
            Assert.IsNotNull(watchtower, "Watchtower_StoneCampfire not found in Stage1_MountainForest.");

            Component bonfire = FindBonfireComponentNear(watchtower.transform.position, 5f);
            Assert.IsNotNull(bonfire, "Eastern boundary Watchtower_StoneCampfire must have a Bonfire attached.");
            Assert.IsTrue(HasInkAndEmberBonfireVisuals(bonfire.gameObject));
        }

        [UnityTest]
        public IEnumerator F2_BVA_03_Stage2BoundaryZone1_SunGateNotAtContainerOrigin()
        {
            yield return LoadSceneAndWaitAsync("Stage2_SunburnRidge");

            Vector3 z1Pos = GetStage2ZoneWorldPos(1);
            Component z1Bonfire = FindBonfireComponentNear(z1Pos, 28f);
            Assert.IsNotNull(z1Bonfire, $"Expected Stage 2 Zone 1 Bonfire near {z1Pos} (z ~ -162).");

            Component originBonfire = FindBonfireComponentNear(Vector3.zero, 5f);
            Assert.IsNull(originBonfire,
                "Stage 2 Zone* container Transforms sit at (0,0,0); no Bonfire may attach at (0,0,0).");
        }

        [UnityTest]
        public IEnumerator F2_BVA_04_Stage2BoundaryZone6_SundialSummitAndBossThreshold()
        {
            yield return LoadSceneAndWaitAsync("Stage2_SunburnRidge");

            Vector3 z6Pos = GetStage2ZoneWorldPos(6);
            Component z6Bonfire = FindBonfireComponentNear(z6Pos, 28f);
            Assert.IsNotNull(z6Bonfire, $"Expected Stage 2 Zone 6 Sundial Summit Bonfire near {z6Pos}.");

            GameObject bossPortal = FindNamedObjectInScene("Portal_S2_ToLavaBossArena");
            Assert.IsNotNull(bossPortal);
            Component bossBonfire = FindBonfireComponentNear(bossPortal.transform.position, 12f);
            Assert.IsNotNull(bossBonfire, "Expected Stage 2 Boss Threshold Bonfire near Portal_S2_ToLavaBossArena.");

            Assert.AreNotSame(z6Bonfire.gameObject, bossBonfire.gameObject,
                "Zone 6 Sundial Summit Bonfire and Boss Threshold Bonfire must be distinct anchors.");
        }

        [UnityTest]
        public IEnumerator F2_BVA_05_ZenithUnityDojo_NonCampaignBoundaryHasOnlyDojoBonfire()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");

            List<Component> dojoBonfires = FindAllBonfiresInScene();
            Assert.AreEqual(1, dojoBonfires.Count,
                "ZenithUnity Dojo should host exactly 1 Bonfire (Master's Dojo), not campaign Stage 1/2 Bonfires.");

            GameObject masterNpc = FindNamedObjectInScene("RiggedSuFu")
                ?? Object.FindAnyObjectByType<MasterNpcInteractable>()?.gameObject;
            Assert.IsNotNull(masterNpc);
            Assert.Less(Vector3.Distance(dojoBonfires[0].transform.position, masterNpc.transform.position), 10f);
        }

        // =====================================================================
        // F3 BVA: Waystone Teleport UI Boundaries (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F3_BVA_01_LockedWaystone_CannotBeTeleportedTo()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            yield return InteractWithBonfireAsync(player, hermBonfire.gameObject);

            GameObject ui = FindWaystoneTeleportUI();
            Assert.IsNotNull(ui);

            Button lockedRow = FindDestinationRowButton(ui, "s1_grotto", "West Grotto", "Hang Tây");
            Assert.IsNotNull(lockedRow, "Locked Grotto row should be listed in Waystone UI.");
            Assert.IsFalse(lockedRow.interactable, "Unvisited Waystone row must NOT be interactable.");

            Vector3 posBefore = player.transform.position;
            bool teleportResult = TryInvokeBonfireServiceMethod("TryTeleportTo", out object resObj, "s1_grotto")
                && resObj is bool ok && ok;
            Assert.IsFalse(teleportResult, "TryTeleportTo must reject locked Bonfire 's1_grotto'.");
            Assert.Less(Vector3.Distance(player.transform.position, posBefore), 0.5f,
                "Player must not move when attempting to teleport to a locked Bonfire.");
        }

        [UnityTest]
        public IEnumerator F3_BVA_02_ZeroVsOneVsMultipleUnlockedWaystones_UpdatesSelectableCount()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);

            // Reset to 0 unlocked, then open Waystone UI or verify count increments 0 -> 1 -> 2 -> 3
            TryInvokeBonfireServiceMethod("ResetForNewCampaign", out _);
            int count0 = GetUnlockedBonfireCount();
            Assert.AreEqual(0, count0, "Fresh reset must have 0 unlocked Bonfires.");

            // Unlock 1st (Hermitage)
            yield return InteractWithBonfireAsync(player, hermBonfire.gameObject);
            GameObject ui = FindWaystoneTeleportUI();
            Assert.IsNotNull(ui);
            int interactable1 = CountInteractableDestinationRows(ui);
            Assert.AreEqual(1, interactable1, "Exactly 1 unlocked Waystone row expected after lighting Hermitage.");
            CloseWaystoneUiIfOpen();

            // Unlock 2nd (SouthPine)
            GameObject southPine = FindNamedObjectInScene("SouthPine_StoneCampfire");
            ClearLivingEnemiesNear(southPine.transform.position, 16f);
            Component spBonfire = FindBonfireComponentNear(southPine.transform.position, 6f);
            yield return InteractWithBonfireAsync(player, spBonfire.gameObject);
            ui = FindWaystoneTeleportUI();
            int interactable2 = CountInteractableDestinationRows(ui);
            Assert.AreEqual(2, interactable2, "Exactly 2 unlocked Waystone rows expected after lighting SouthPine.");
            CloseWaystoneUiIfOpen();

            // Unlock 3rd (Riverside)
            GameObject riverside = FindNamedObjectInScene("Riverside_StoneCampfire");
            ClearLivingEnemiesNear(riverside.transform.position, 16f);
            Component rsBonfire = FindBonfireComponentNear(riverside.transform.position, 6f);
            yield return InteractWithBonfireAsync(player, rsBonfire.gameObject);
            ui = FindWaystoneTeleportUI();
            int interactable3 = CountInteractableDestinationRows(ui);
            Assert.AreEqual(3, interactable3, "Exactly 3 unlocked Waystone rows expected after lighting Riverside.");
        }

        [UnityTest]
        public IEnumerator F3_BVA_03_TeleportingToCurrentlyOccupiedBonfire_IsSafeNoOp()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            yield return InteractWithBonfireAsync(player, hermBonfire.gameObject);

            GameObject ui = FindWaystoneTeleportUI();
            Assert.IsNotNull(ui);

            Button currentRow = FindDestinationRowButton(ui, "s1_master_hermitage", "Hermitage", "Am Sư Phụ");
            Assert.IsNotNull(currentRow);
            currentRow.onClick.Invoke();
            yield return null;

            Button teleportBtn = FindActionButtonByNameOrLabel(ui, "BtnTeleport", "Teleport", "Dịch chuyển");
            Assert.IsNotNull(teleportBtn);
            if (teleportBtn.interactable)
            {
                teleportBtn.onClick.Invoke();
                yield return null;
                yield return null;
            }
            else
            {
                CloseWaystoneUiIfOpen();
                yield return null;
            }

            Assert.IsNull(FindWaystoneTeleportUI(), "Waystone UI should be closed after self-teleport or close.");
            Assert.Less(Vector3.Distance(player.transform.position, hermBonfire.transform.position), 6.0f,
                "Player must remain safely near the occupied Hermitage Bonfire.");
            Assert.That(Time.timeScale, Is.EqualTo(1f).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator F3_BVA_04_RapidRepeatedWaystoneOpenAndClose_LeavesCleanState()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);

            for (int cycle = 0; cycle < 3; cycle++)
            {
                yield return InteractWithBonfireAsync(player, hermBonfire.gameObject);
                GameObject ui = FindWaystoneTeleportUI();
                Assert.IsNotNull(ui, $"Cycle {cycle}: Waystone UI failed to open.");

                yield return PressKeyAsync(Key.Escape, 0.05f);
                yield return null;
                CloseWaystoneUiIfOpen();
                yield return null;
                Assert.IsNull(FindWaystoneTeleportUI(), $"Cycle {cycle}: Waystone UI failed to close cleanly.");
            }

            Assert.That(Time.timeScale, Is.EqualTo(1f).Within(0.01f));
            Assert.IsTrue(player.enabled);
        }

        [UnityTest]
        public IEnumerator F3_BVA_05_WaystoneUI_CleanTextAndNoFallbackInBothViAndEn()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);

            string[] langs = { "vi", "en" };
            for (int l = 0; l < langs.Length; l++)
            {
                SetLanguage(langs[l]);
                yield return InteractWithBonfireAsync(player, hermBonfire.gameObject);
                GameObject ui = FindWaystoneTeleportUI();
                Assert.IsNotNull(ui);
                yield return null;

                var texts = ui.GetComponentsInChildren<TMP_Text>(false);
                Assert.Greater(texts.Length, 0);
                for (int i = 0; i < texts.Length; i++)
                {
                    AssertTmpCleanAndNoFallback(texts[i], $"WaystoneUI[{langs[l]}]");
                    Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(texts[i].text),
                        $"WaystoneUI[{langs[l]}] leaked forbidden Stage label: '{texts[i].text}'.");
                }

                CloseWaystoneUiIfOpen();
                yield return null;
            }
        }

        // =====================================================================
        // F4 BVA: Rest, Posture & Combat Lockout Boundaries (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F4_BVA_01_RestAtFullHpAndZeroStructure_IsSafeIdempotent()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            Assert.That(player.Health.HP, Is.EqualTo(player.Health.MaxHP).Within(0.01f));
            Assert.That(player.Structure, Is.EqualTo(0f).Within(0.01f));

            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            yield return InteractWithBonfireAsync(player, hermBonfire.gameObject);

            Assert.That(player.Health.HP, Is.EqualTo(player.Health.MaxHP).Within(0.01f));
            Assert.That(player.Structure, Is.EqualTo(0f).Within(0.01f));
            Assert.IsFalse(player.Health.IsDead);
        }

        [UnityTest]
        public IEnumerator F4_BVA_02_RestAtOneHpHighStructureAndSunburned_RestoresAllThree()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage2_SunburnRidge");

            PlayerController player = FindPlayer();
            PlayerSunburnController sunburn = player.Sunburn ?? player.GetComponent<PlayerSunburnController>();
            Assert.IsNotNull(sunburn);

            player.Health.TakeDamage(player.Health.MaxHP - 1f);
            Assert.That(player.Health.HP, Is.EqualTo(1f).Within(0.05f));

            yield return BuildPlayerStructureAsync(player, 3);
            Assert.Greater(player.Structure, 60f);

            sunburn.SetSunburnForTests(100f, SunburnTier.Sunburned);
            Assert.AreEqual(SunburnTier.Sunburned, sunburn.CurrentTier);

            Component z1Bonfire = FindBonfireComponentNear(GetStage2ZoneWorldPos(1), 28f);
            Assert.IsNotNull(z1Bonfire);
            ClearLivingEnemiesNear(z1Bonfire.transform.position, 16f);

            yield return InteractWithBonfireAsync(player, z1Bonfire.gameObject);

            Assert.That(player.Health.HP, Is.EqualTo(player.Health.MaxHP).Within(0.01f),
                "Resting at 1 HP must restore full HP.");
            Assert.That(player.Structure, Is.EqualTo(0f).Within(0.01f),
                "Resting at high Structure must reset Structure to 0.");
            Assert.That(sunburn.SunburnValue, Is.EqualTo(0f).Within(0.01f),
                "Resting while Sunburned must reset SunburnValue to 0.");
            Assert.AreEqual(SunburnTier.Stable, sunburn.CurrentTier);
        }

        [UnityTest]
        public IEnumerator F4_BVA_03_EnemyJustInsideVsJustOutsideProximityLockoutRadius()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            Assert.IsNotNull(hermBonfire);

            DesertEnemyController enemy = FindNearestLivingEnemy(hermBonfire.transform.position, 250f);
            Assert.IsNotNull(enemy);

            WarpPlayer(player, hermBonfire.transform.position + Vector3.back * 1.4f);
            player.Health.TakeDamage(35f);
            float damagedHp = player.Health.HP;

            // Just inside 10m proximity lockout radius (8.0m)
            WarpEnemy(enemy, player.transform.position + Vector3.forward * 8.0f);
            yield return null;

            yield return InteractWithBonfireAsync(player, hermBonfire.gameObject);
            Assert.That(player.Health.HP, Is.EqualTo(damagedHp).Within(0.01f),
                "Enemy at 8m (just inside 10m lockout radius) must block rest/heal.");
            Assert.IsNull(FindWaystoneTeleportUI());

            // Just outside 10m proximity lockout radius (15.0m) and un-aggroed
            WarpEnemy(enemy, player.transform.position + Vector3.forward * 15.0f);
            yield return null;
            if (!enemy.IsAggroed)
            {
                yield return InteractWithBonfireAsync(player, hermBonfire.gameObject);
                Assert.That(player.Health.HP, Is.EqualTo(player.Health.MaxHP).Within(0.01f),
                    "Un-aggroed enemy at 15m (outside 10m lockout radius) must allow Bonfire rest/heal.");
            }
        }

        [UnityTest]
        public IEnumerator F4_BVA_04_AggroedEnemyKilled_ClearsLockoutImmediately()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            DesertEnemyController enemy = FindNearestLivingEnemy(hermBonfire.transform.position, 250f);
            Assert.IsNotNull(enemy);

            WarpPlayer(player, hermBonfire.transform.position + Vector3.back * 1.4f);
            WarpEnemy(enemy, hermBonfire.transform.position + Vector3.forward * 7.0f);
            enemy.AlertFromZone(player);
            yield return null;

            Assert.IsTrue(enemy.IsAggroed);
            object[] args = { null };
            Assert.IsTrue(TryInvokeBonfireServiceMethod("IsInteractionBlocked", out object b1, args) && b1 is bool blocked1 && blocked1);

            KillEnemy(enemy);
            yield return null;
            Assert.IsTrue(enemy.IsDead);

            Assert.IsTrue(TryInvokeBonfireServiceMethod("IsInteractionBlocked", out object b2, args) && b2 is bool blocked2 && !blocked2,
                "Killing the aggroed enemy must clear Bonfire combat lockout immediately.");

            player.Health.TakeDamage(30f);
            yield return InteractWithBonfireAsync(player, hermBonfire.gameObject);
            Assert.That(player.Health.HP, Is.EqualTo(player.Health.MaxHP).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator F4_BVA_05_LivingEnemyFarAway_DoesNotBlockRest()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            ClearLivingEnemiesNear(hermBonfire.transform.position, 45f);

            var enemies = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude);
            bool hasDistantLiving = enemies.Any(e =>
                e != null && !e.IsDead && Vector3.Distance(e.transform.position, hermBonfire.transform.position) > 50f);
            Assert.IsTrue(hasDistantLiving, "Expected living enemies > 50m away in Stage1_MountainForest.");

            player.Health.TakeDamage(40f);
            yield return InteractWithBonfireAsync(player, hermBonfire.gameObject);

            Assert.That(player.Health.HP, Is.EqualTo(player.Health.MaxHP).Within(0.01f),
                "Living enemies > 50m away must NOT block resting at Zone1_MasterHermitage.");
            Assert.IsNotNull(FindWaystoneTeleportUI());
        }

        // =====================================================================
        // F5 BVA: Soulslike Death Respawn Boundaries (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F5_BVA_01_DyingWithZeroManuallyActivatedBonfires_FallsBackToSceneDefaultStart()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            // Explicitly clear Bonfires to 0 unlocked
            TryInvokeBonfireServiceMethod("ResetForNewCampaign", out _);
            Assert.AreEqual(0, GetUnlockedBonfireCount());

            PlayerController player = FindPlayer();
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            Assert.IsNotNull(hermBonfire);

            // Move player far from starter Bonfire and trigger lethal damage
            WarpPlayer(player, hermBonfire.transform.position + new Vector3(45f, 1f, 35f));
            yield return null;

            player.Health.TakeDamage(9999f);
            yield return WaitRealtimeUntil(
                () => PlayerDeathOverlayUI.Instance != null && PlayerDeathOverlayUI.Instance.IsModalVisible,
                5f, "Death overlay did not appear.");

            PlayerDeathOverlayUI.Instance.RetryCurrentStage();
            yield return null;
            yield return null;

            float distToStarter = Vector3.Distance(player.transform.position, hermBonfire.transform.position);
            Assert.Less(distToStarter, 6.0f,
                $"Dying with 0 activated Bonfires must fall back to scene starter Bonfire (dist={distToStarter:0.00}m).");
            Assert.IsFalse(player.Health.IsDead);
        }

        [UnityTest]
        public IEnumerator F5_BVA_02_DyingWithMultipleActivatedBonfires_PicksNearestActivatedNotLatest()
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
            Assert.IsNotNull(spBonfire);
            Assert.IsNotNull(erBonfire);

            // Activate SouthPine FIRST, then EastRuins SECOND (latest)
            yield return InteractWithBonfireAsync(player, spBonfire.gameObject);
            CloseWaystoneUiIfOpen();
            yield return InteractWithBonfireAsync(player, erBonfire.gameObject);
            CloseWaystoneUiIfOpen();

            // Warp player closer to SouthPine than EastRuins and die
            WarpPlayer(player, spBonfire.transform.position + new Vector3(12f, 1f, 0f));
            yield return null;

            player.Health.TakeDamage(9999f);
            yield return WaitRealtimeUntil(
                () => PlayerDeathOverlayUI.Instance != null && PlayerDeathOverlayUI.Instance.IsModalVisible,
                5f, "Death overlay did not appear.");

            PlayerDeathOverlayUI.Instance.RetryCurrentStage();
            yield return null;
            yield return null;

            float distToSp = Vector3.Distance(player.transform.position, spBonfire.transform.position);
            float distToEr = Vector3.Distance(player.transform.position, erBonfire.transform.position);
            Assert.Less(distToSp, 6.0f,
                $"Death respawn must choose NEAREST activated Bonfire (SouthPine, dist={distToSp:0.00}m), not latest (EastRuins, dist={distToEr:0.00}m).");
        }

        [UnityTest]
        public IEnumerator F5_BVA_03_DyingInLavaBossArena_FromStage1VsStage2_RoutesToCorrectOrigin()
        {
            ZenithSaveService.StartNewCampaign();

            // Case A: Stage 1 entry -> LavaBossArena defeat -> returns to Stage1_MountainForest
            TryInvokeBonfireServiceMethod("NotifyEnteringBossArena", out _, "Stage1_MountainForest", "s1_boss_door");
            yield return LoadSceneAndWaitAsync("LavaBossArena");

            PlayerController p1 = FindPlayer();
            BossOutcomeOverlay o1 = Object.FindAnyObjectByType<BossOutcomeOverlay>(FindObjectsInactive.Include);
            Assert.IsNotNull(o1);
            p1.Health.TakeDamage(9999f);

            yield return WaitRealtimeUntil(
                () => o1.Visible && o1.panel != null && o1.panel.gameObject.activeInHierarchy && o1.panel.alpha > 0.5f,
                5f, "BossOutcomeOverlay did not appear (Case A).");
            o1.retry.onClick.Invoke();

            yield return WaitRealtimeUntil(
                () => string.Equals(SceneManager.GetActiveScene().name, "Stage1_MountainForest", StringComparison.OrdinalIgnoreCase),
                15f, "Stage 1 Boss entry defeat must return to Stage1_MountainForest.");

            // Case B: Stage 2 entry -> LavaBossArena defeat -> returns to Stage2_SunburnRidge
            TryInvokeBonfireServiceMethod("NotifyEnteringBossArena", out _, "Stage2_SunburnRidge", "s2_z6_boss_door");
            yield return LoadSceneAndWaitAsync("LavaBossArena");

            PlayerController p2 = FindPlayer();
            BossOutcomeOverlay o2 = Object.FindAnyObjectByType<BossOutcomeOverlay>(FindObjectsInactive.Include);
            Assert.IsNotNull(o2);
            p2.Health.TakeDamage(9999f);

            yield return WaitRealtimeUntil(
                () => o2.Visible && o2.panel != null && o2.panel.gameObject.activeInHierarchy && o2.panel.alpha > 0.5f,
                5f, "BossOutcomeOverlay did not appear (Case B).");
            o2.retry.onClick.Invoke();

            yield return WaitRealtimeUntil(
                () => string.Equals(SceneManager.GetActiveScene().name, "Stage2_SunburnRidge", StringComparison.OrdinalIgnoreCase),
                15f, "Stage 2 Boss entry defeat must return to Stage2_SunburnRidge.");
        }

        [UnityTest]
        public IEnumerator F5_BVA_04_DyingAtExactOneHpWithBrokenStructure_RevivesCleanly()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            player.Health.TakeDamage(player.Health.MaxHP - 1f);
            Assert.That(player.Health.HP, Is.EqualTo(1f).Within(0.01f));

            // Trigger Guard Break (5 guard hits >= 100 Structure)
            yield return BuildPlayerStructureAsync(player, 5);
            Assert.IsTrue(player.IsStructureBroken, "Expected IsStructureBroken == true before lethal 1 HP blow.");

            player.Health.TakeDamage(1f);
            Assert.IsTrue(player.Health.IsDead, "Exact 1 HP lethal blow must kill player.");

            yield return WaitRealtimeUntil(
                () => PlayerDeathOverlayUI.Instance != null && PlayerDeathOverlayUI.Instance.IsModalVisible,
                5f, "Death overlay did not appear.");

            PlayerDeathOverlayUI.Instance.RetryCurrentStage();
            yield return null;
            yield return null;

            Assert.That(player.Health.HP, Is.EqualTo(player.Health.MaxHP).Within(0.01f));
            Assert.That(player.Structure, Is.EqualTo(0f).Within(0.01f));
            Assert.IsFalse(player.IsStructureBroken);
            Assert.IsFalse(player.Health.IsDead);
        }

        [UnityTest]
        public IEnumerator F5_BVA_05_DyingInStage2WithActiveSunburn_ResetsHeatOnRevive()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage2_SunburnRidge");

            PlayerController player = FindPlayer();
            PlayerSunburnController sunburn = player.Sunburn ?? player.GetComponent<PlayerSunburnController>();
            Assert.IsNotNull(sunburn);

            sunburn.SetSunburnForTests(100f, SunburnTier.Sunburned);
            Assert.AreEqual(SunburnTier.Sunburned, sunburn.CurrentTier);

            player.Health.TakeDamage(9999f);
            yield return WaitRealtimeUntil(
                () => PlayerDeathOverlayUI.Instance != null && PlayerDeathOverlayUI.Instance.IsModalVisible,
                5f, "Death overlay did not appear in Stage2_SunburnRidge.");

            PlayerDeathOverlayUI.Instance.RetryCurrentStage();
            yield return null;
            yield return null;

            Assert.That(sunburn.SunburnValue, Is.EqualTo(0f).Within(0.01f),
                "Sunburn gauge must reset to 0 upon Bonfire death revival.");
            Assert.AreEqual(SunburnTier.Stable, sunburn.CurrentTier);
            Assert.IsFalse(player.Health.IsDead);
        }

        // =====================================================================
        // F6 BVA: Additive Save Persistence Boundaries (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F6_BVA_01_SaveLoadWithEmptyUnlockedBonfires_RoundTripsCleanly()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            TryInvokeBonfireServiceMethod("ResetForNewCampaign", out _);
            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());

            ZenithSaveData summary = ZenithSaveService.PeekSaveSummary();
            Assert.IsNotNull(summary);
            Assert.IsNotNull(summary.unlockedBonfireIds);
            Assert.AreEqual(0, summary.unlockedBonfireIds.Count);

            Assert.IsTrue(ZenithSaveService.LoadSavedProgress(out string targetScene));
            Assert.AreEqual("Stage1_MountainForest", targetScene);
            Assert.AreEqual(0, GetUnlockedBonfireCount());
        }

        [UnityTest]
        public IEnumerator F6_BVA_02_SaveLoadWithAllBonfiresUnlocked_PreservesEntireSet()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            string[] allExpectedIds =
            {
                "dojo_master", "s1_master_hermitage",
                "s1_south_pine", "s1_riverside", "s1_orchard", "s1_watchtower",
                "s1_east_ruins", "s1_north_pass", "s1_grotto", "s1_boss_door",
                "s2_z1_sun_gate", "s2_z2_waystation", "s2_z3_solar_canyon",
                "s2_z4_mirror_ruins", "s2_z5_dry_lakebed", "s2_z6_sundial_summit",
                "s2_z6_boss_door"
            };

            for (int i = 0; i < allExpectedIds.Length; i++)
            {
                Assert.IsTrue(
                    TryInvokeBonfireServiceMethod("UnlockBonfire", out object ok, allExpectedIds[i], false) && ok is bool b && b,
                    $"Expected UnlockBonfire('{allExpectedIds[i]}') to succeed.");
            }

            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());
            TryInvokeBonfireServiceMethod("ResetForNewCampaign", out _);
            Assert.AreEqual(0, GetUnlockedBonfireCount());

            Assert.IsTrue(ZenithSaveService.LoadSavedProgress(out _));
            Assert.AreEqual(allExpectedIds.Length, GetUnlockedBonfireCount(),
                "All 17 campaign Bonfires must round-trip across save/load.");

            ZenithSaveData loaded = ZenithSaveService.PeekSaveSummary();
            for (int i = 0; i < allExpectedIds.Length; i++)
            {
                Assert.Contains(allExpectedIds[i], loaded.unlockedBonfireIds);
            }
        }

        [UnityTest]
        public IEnumerator F6_BVA_03_CorruptPrimarySave_FallsBackToBackupPreservingBonfireCheckpoint()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            TryInvokeBonfireServiceMethod("SetActiveCheckpoint", out _, "s1_south_pine", "Stage1_MountainForest", false);
            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());

            TryInvokeBonfireServiceMethod("SetActiveCheckpoint", out _, "s1_east_ruins", "Stage1_MountainForest", false);
            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());

            // Corrupt primary file
            File.WriteAllText(ZenithSaveService.SavePath, "{corrupt-primary-bonfire-json");

            Assert.IsTrue(ZenithSaveService.HasSaveFile, "Valid .bak must keep Continue available.");
            Assert.IsTrue(ZenithSaveService.LoadSavedProgress(out _));

            ZenithSaveData recovered = ZenithSaveService.PeekSaveSummary();
            Assert.IsNotNull(recovered);
            Assert.AreEqual("s1_south_pine", recovered.activeBonfireId,
                "Backup recovery must preserve the previous valid Bonfire checkpoint 's1_south_pine'.");
        }

        [UnityTest]
        public IEnumerator F6_BVA_04_MissingSaveFile_StartsFreshWithNoBonfires()
        {
            ZenithSaveService.DeleteSaveForTests();
            Assert.IsFalse(ZenithSaveService.HasSaveFile);
            Assert.IsNull(ZenithSaveService.PeekSaveSummary());

            ZenithSaveService.StartNewCampaign();
            Assert.AreEqual(0, GetUnlockedBonfireCount(),
                "Starting a new campaign with missing save file must begin with 0 unlocked Bonfires.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator F6_BVA_05_SaveRejectsNaNAndInvalidScene_PreservesValidBonfireOnBackup()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            TryInvokeBonfireServiceMethod("SetActiveCheckpoint", out _, "s1_riverside", "Stage1_MountainForest", false);
            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());

            TryInvokeBonfireServiceMethod("SetActiveCheckpoint", out _, "s1_orchard", "Stage1_MountainForest", false);
            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());

            // Overwrite primary with invalid sceneName + NaN coordinates
            string badPrimary = @"{
  ""version"": 1,
  ""savedAtUtc"": ""2026-12-12T00:00:00Z"",
  ""sceneName"": ""InvalidScene_NotCampaign"",
  ""hasPlayerPosition"": true,
  ""posX"": NaN,
  ""posY"": 0.0,
  ""posZ"": 0.0,
  ""rotY"": 0.0,
  ""consumableCounts"": [2, 1, 1, 2],
  ""accessories"": [],
  ""openedChestIds"": [],
  ""learnedSkillIds"": [],
  ""equippedSkillSlots"": ["""", """", """", """", """", """", """", """"],
  ""unlockedBonfireIds"": [""s1_orchard""],
  ""activeBonfireId"": ""s1_orchard""
}";
            File.WriteAllText(ZenithSaveService.SavePath, badPrimary);

            ZenithSaveData fallback = ZenithSaveService.PeekSaveSummary();
            Assert.IsNotNull(fallback, "Should fall back to valid .bak when primary has invalid scene/NaN.");
            Assert.AreEqual("Stage1_MountainForest", fallback.sceneName);
            Assert.AreEqual("s1_riverside", fallback.activeBonfireId,
                "Backup must preserve valid 's1_riverside' Bonfire checkpoint.");
        }

        // =====================================================================
        // Local Test Helpers
        // =====================================================================

        private static int GetUnlockedBonfireCount()
        {
            Type svc = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("BonfireCheckpointService", false))
                .FirstOrDefault(t => t != null);
            if (svc != null && TryGetMemberValue(svc, "UnlockedCount", out object countObj) && countObj is int count)
            {
                return count;
            }
            return -1;
        }

        private static int CountInteractableDestinationRows(GameObject waystoneUi)
        {
            if (waystoneUi == null) return 0;
            int count = 0;
            var buttons = waystoneUi.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                Button b = buttons[i];
                if (b != null && b.gameObject.name.StartsWith("WaystoneRow_", StringComparison.OrdinalIgnoreCase) && b.interactable)
                {
                    count++;
                }
            }
            return count;
        }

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
                        if (txt.IndexOf(labelNeedles[n], StringComparison.OrdinalIgnoreCase) >= 0)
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
