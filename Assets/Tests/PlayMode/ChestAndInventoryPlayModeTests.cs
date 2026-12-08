using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class ChestAndInventoryPlayModeTests
{
    private InputSettings.BackgroundBehavior previousBackgroundBehavior;
#if UNITY_EDITOR
    private InputSettings.EditorInputBehaviorInPlayMode previousEditorInputBehavior;
#endif

    [SetUp]
    public void SetUp()
    {
        previousBackgroundBehavior = InputSystem.settings.backgroundBehavior;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        previousEditorInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        PlayerInventoryService.ResetToDefaults(notify: false);
        PlayerSkillService.ResetToDefaults(notify: false);
        Time.timeScale = 1f;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        foreach (var upgrade in Object.FindObjectsByType<AccessoryUpgradeUI>(FindObjectsInactive.Include)) upgrade.Close();
        foreach (var dialogue in Object.FindObjectsByType<MasterNpcDialogueUI>(FindObjectsInactive.Include)) dialogue.CloseDialogue();
        PlayerController.CloseActiveInventory();
        if (PauseMenuController.IsPaused) PauseMenuController.Instance.Resume();
        PlayerSkillService.ResetToDefaults(notify: false);
        PlayerInventoryService.ResetToDefaults(notify: false);
        InputSystem.settings.backgroundBehavior = previousBackgroundBehavior;
#if UNITY_EDITOR
        InputSystem.settings.editorInputBehaviorInPlayMode = previousEditorInputBehavior;
#endif
        Time.timeScale = 1f;
        yield return null;
    }

    private static IEnumerator Load(string sceneName)
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync(sceneName);
        yield return null;
    }

    private static IEnumerator Until(Func<bool> cond, float timeout = 5f, string label = "condition")
    {
        float deadline = Time.realtimeSinceStartup + timeout;
        while (!cond() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsTrue(cond(), "Timed out waiting for: " + label);
    }

    private static void TeleportCharacter(Transform target, Vector3 worldPos)
    {
        var cc = target.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        target.position = worldPos;
        if (cc != null) cc.enabled = true;
    }

    [UnityTest]
    public IEnumerator ZenithUnity_HasFourChestsAndWiredInventoryUI_WithCleanDefaults()
    {
        yield return Load("ZenithUnity");

        var chests = Object.FindObjectsByType<LootChest>();
        Assert.AreEqual(4, chests.Length, "ZenithUnity should contain 4 placed LootChests.");
        Assert.AreEqual(4, chests.Select(c => c.ChestId).Distinct().Count(), "Each chest must have a unique ChestId.");

        string[] expectedUnlocks = { "iron_gourd", "thunder_ring", "tiger_beads", "void_sigil" };
        CollectionAssert.AreEquivalent(expectedUnlocks, chests.Select(c => c.Loot.unlockAccessoryId).ToArray());

        var sufu = Object.FindAnyObjectByType<MasterNpcInteractable>();
        Assert.IsNotNull(sufu);
        foreach (var chest in chests)
        {
            Assert.IsFalse(chest.IsOpened, chest.name + " should start closed.");
            Assert.IsFalse(chest.IsLocked, chest.name + " in dojo should start unlocked.");
            Assert.IsNotNull(chest.LidPivot, chest.name + " must have a hinge LidPivot.");
            Assert.IsNotNull(chest.GetComponent<Collider>(), chest.name + " must have a Collider.");
            float distToSufu = Vector3.Distance(
                new Vector3(chest.transform.position.x, 0f, chest.transform.position.z),
                new Vector3(sufu.transform.position.x, 0f, sufu.transform.position.z));
            Assert.GreaterOrEqual(distToSufu, 3.6f, chest.name + " must not overlap SuFu's interact radius.");
        }

        Assert.IsNotNull(Object.FindAnyObjectByType<InventoryPanelUI>(), "InventoryPanelUI must be wired in ZenithUnity.");
        Assert.IsNotNull(Object.FindAnyObjectByType<LootToastUI>(), "LootToastUI must be wired in ZenithUnity.");

        Assert.AreEqual(2, PlayerInventoryService.OwnedAccessoryCount, "Player starts with 2 starter accessories owned.");
        Assert.AreEqual(0, PlayerInventoryService.EquippedCount, "Baseline starts with 0 equipped accessories.");
        Assert.IsFalse(PlayerInventoryService.GetCombatModifiers().HasAnyBonus, "Baseline combat modifiers must be neutral.");
        var player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player.Health, "Player in ZenithUnity must have a live PlayerHealth component for HP stats.");
        Assert.AreEqual(PlayerHealth.Maximum, player.Health.MaxHP, 0.01f);

        // Verify demo HUD starts uncluttered and combat swing trims leading MP3 silence
        var hud = Object.FindAnyObjectByType<ShowcaseHUD>();
        Assert.IsNotNull(hud);
        Assert.IsFalse(hud.ShowShowcasePanels, "Demo scene should keep debug ShowcaseHUD panels hidden until F1 is pressed.");

        var combatAudio = Object.FindAnyObjectByType<PlayerController>().GetComponent<CombatAudioController>();
        Assert.IsNotNull(combatAudio);
        float swingOffset = ZenithAudioVoicePool.GetLeadingSilenceOffset(combatAudio.bank.swings[0]);
        Assert.Greater(swingOffset, 0.85f, "Combat_Swing leading silence (~1.0s) must be auto-skipped so swings sound instant.");
        float parryOffset = ZenithAudioVoicePool.GetLeadingSilenceOffset(combatAudio.bank.parryClangs[0]);
        Assert.AreEqual(0f, parryOffset, 0.001f, "Already-snappy Combat_Parry clip should stay at 0s offset.");
    }

    [UnityTest]
    public IEnumerator OpeningChest_GrantsLootShowsToastPreventsDoubleOpenAndPersistsAcrossScenes()
    {
        yield return Load("ZenithUnity");

        var player = Object.FindAnyObjectByType<PlayerController>();
        var chest = Object.FindObjectsByType<LootChest>().First(c => c.Loot.unlockAccessoryId == "tiger_beads");
        Assert.IsFalse(PlayerInventoryService.FindAccessory("tiger_beads").isOwned);

        int goldBefore = PlayerInventoryService.Gold;
        int t1Before = PlayerInventoryService.StoneTier1;
        int herbBefore = player.GetItemSlot(0).Count;

        // Move player inside chest interact radius and press Interact [E]
        var sparring = Object.FindAnyObjectByType<SparringEnemy>();
        if (sparring != null) sparring.enabled = false;
        player.ClearTestInputOverride();
        TeleportCharacter(player.transform, chest.transform.position + chest.transform.forward * 1.4f + Vector3.up * 0.1f);

        var keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            keyboard.MakeCurrent();
            KeybindRebindService.Reset();
            yield return null;
            Assert.IsTrue(chest.IsPlayerInRange, "Player standing right in front of chest should be in range.");

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
        }

        Assert.IsTrue(chest.IsOpened, "Pressing [E] should open the chest.");
        Assert.IsTrue(PlayerInventoryService.FindAccessory("tiger_beads").isOwned, "Opening chest must unlock tiger_beads.");
        Assert.AreEqual(goldBefore + chest.Loot.gold, PlayerInventoryService.Gold);
        Assert.AreEqual(t1Before + chest.Loot.stoneTier1, PlayerInventoryService.StoneTier1);
        Assert.AreEqual(Mathf.Min(player.GetItemSlot(0).MaxCount, herbBefore + chest.Loot.herbalPoultice), player.GetItemSlot(0).Count);
        Assert.IsNotNull(LootToastUI.Instance);
        Assert.IsNotNull(LootToastUI.Instance.LastDisplayedSummary);
        Assert.AreEqual("tiger_beads", LootToastUI.Instance.LastDisplayedSummary.UnlockedAccessoryId);
        Assert.GreaterOrEqual(LootToastUI.Instance.LastDisplayedTileCount, 4, "Loot toast must render framed visual item tiles, not plain text.");

        // No double loot
        int goldAfter = PlayerInventoryService.Gold;
        Assert.IsFalse(chest.TryOpen(), "Already opened chest must refuse second open.");
        Assert.AreEqual(goldAfter, PlayerInventoryService.Gold);

        // Duplicate accessory converts to bonus gold & stones
        var dupSummary = PlayerInventoryService.GrantLoot(new LootPayload { unlockAccessoryId = "tiger_beads" }, "Test Dup", ChestTier.Rare);
        Assert.IsTrue(dupSummary.ConvertedDuplicateAccessory);
        Assert.AreEqual(goldAfter + PlayerInventoryService.DuplicateAccessoryGoldBonus, PlayerInventoryService.Gold);

        // Locked chest blocks opening until Unlock()
        var lockedGo = new GameObject("LockedBossChest");
        var lockedChest = lockedGo.AddComponent<LootChest>();
        lockedChest.Configure("chest_test_locked", "Rương Boss", ChestTier.Boss, new LootPayload { gold = 777 }, locked: true);
        yield return null;
        Assert.IsFalse(lockedChest.TryOpen(), "Locked chest must refuse open.");
        lockedChest.Unlock();
        Assert.IsTrue(lockedChest.TryOpen(), "Unlocked chest should open cleanly.");
        Object.Destroy(lockedGo);

        int expectedGoldAcrossScenes = PlayerInventoryService.Gold;

        // Transition to LavaBossArena -> inventory & unlocked accessory persist in session
        yield return Load("LavaBossArena");
        Assert.AreEqual(expectedGoldAcrossScenes, PlayerInventoryService.Gold);
        Assert.IsTrue(PlayerInventoryService.FindAccessory("tiger_beads").isOwned);

        // Return to ZenithUnity -> chest stays open in same session
        yield return Load("ZenithUnity");
        var reloadedChest = Object.FindObjectsByType<LootChest>().First(c => c.ChestId == "chest_dojo_tiger_beads");
        Assert.IsTrue(reloadedChest.IsOpened, "Opened chest must remain open when returning within the same session.");
    }

    [UnityTest]
    public IEnumerator TabInventoryUI_And_SuFuUpgradeUI_StaySyncedAndEnforceMaxTwoEquipped()
    {
        yield return Load("ZenithUnity");

        var player = Object.FindAnyObjectByType<PlayerController>();
        var upgrade = Object.FindAnyObjectByType<AccessoryUpgradeUI>();
        var invUi = Object.FindAnyObjectByType<InventoryPanelUI>();
        Assert.IsNotNull(upgrade);
        Assert.IsNotNull(invUi);

        // Tab opens Ink & Ember InventoryPanelUI
        player.SetInventoryOpen(true);
        yield return null;
        Assert.IsTrue(InventoryPanelUI.IsVisible, "Opening player inventory must show Ink & Ember InventoryPanelUI.");

        // Cannot equip locked accessory
        int tigerIdx = PlayerInventoryService.FindAccessoryIndex("tiger_beads");
        invUi.SelectAccessory(tigerIdx);
        Assert.IsFalse(invUi.TryToggleEquipSelected(), "Locked accessory cannot be equipped.");

        // Equip 2 starter accessories (jade_pendant, ember_bracer)
        invUi.SelectAccessory(PlayerInventoryService.FindAccessoryIndex("jade_pendant"));
        Assert.IsTrue(invUi.TryToggleEquipSelected());
        invUi.SelectAccessory(PlayerInventoryService.FindAccessoryIndex("ember_bracer"));
        Assert.IsTrue(invUi.TryToggleEquipSelected());
        Assert.AreEqual(2, PlayerInventoryService.EquippedCount);

        // Unlock tiger_beads via chest -> 3rd equip must fail until unequipping one
        var tigerChest = Object.FindObjectsByType<LootChest>().First(c => c.Loot.unlockAccessoryId == "tiger_beads");
        Assert.IsTrue(tigerChest.TryOpen());
        invUi.SelectAccessory(tigerIdx);
        Assert.IsFalse(invUi.TryToggleEquipSelected(), "Cannot equip more than 2 accessories simultaneously.");

        player.SetInventoryOpen(false);
        yield return null;
        Assert.IsFalse(InventoryPanelUI.IsVisible);

        // Switch to SuFu Upgrade UI -> unequip ember_bracer, equip tiger_beads, upgrade jade_pendant
        upgrade.Open();
        Assert.AreEqual(PlayerInventoryService.Gold, upgrade.PlayerGold);
        upgrade.SelectAccessory(PlayerInventoryService.FindAccessoryIndex("ember_bracer"));
        Assert.IsTrue(upgrade.TryToggleEquipSelected(), "Should unequip ember_bracer from SuFu UI.");
        upgrade.SelectAccessory(tigerIdx);
        Assert.IsTrue(upgrade.TryToggleEquipSelected(), "Should equip tiger_beads from SuFu UI.");

        // Upgrade jade_pendant 0 -> 1 using shared gold/stones
        int goldBeforeUpgrade = PlayerInventoryService.Gold;
        upgrade.SelectAccessory(PlayerInventoryService.FindAccessoryIndex("jade_pendant"));
        Assert.IsTrue(upgrade.TryUpgradeSelected(), "Should upgrade owned jade_pendant via shared inventory.");
        Assert.AreEqual(1, PlayerInventoryService.FindAccessory("jade_pendant").level);
        Assert.Less(PlayerInventoryService.Gold, goldBeforeUpgrade);
        Assert.AreEqual(PlayerInventoryService.Gold, upgrade.PlayerGold);

        // Verify PlayerHealth.MaxHP bonus updates immediately when wearing tiger_beads (Lv2: +20 + 2*12 = +44)
        var ph = player.GetComponent<PlayerHealth>();
        if (ph != null)
        {
            Assert.AreEqual(144f, ph.MaxHP, 0.01f);
        }

        upgrade.Close();
    }

    [UnityTest]
    public IEnumerator Accessories_DualStatsAndAll12Passives_ApplyRealCombatEffects()
    {
        yield return Load("LavaBossArena");
        Object.FindAnyObjectByType<BossCinematicDirector>()?.BypassForCombatTests();

        var hud = Object.FindAnyObjectByType<BossHUDController>();
        var boss = hud.boss;
        var player = hud.player;
        var health = hud.health;

        void PlaceBossInFront()
        {
            Vector3 dir = player.transform.forward;
            Vector3 pos = player.transform.position + dir * 1.45f;
            TeleportCharacter(boss.transform, new Vector3(pos.x, 0.02f, pos.z));
            boss.transform.rotation = Quaternion.LookRotation(-dir);
        }

        // Unlock all 4 chest accessories so we can verify every single accessory & passive
        PlayerInventoryService.TryUnlockAccessory("tiger_beads");
        PlayerInventoryService.TryUnlockAccessory("void_sigil");
        PlayerInventoryService.TryUnlockAccessory("thunder_ring");
        PlayerInventoryService.TryUnlockAccessory("iron_gourd");

        // 1. Jade Pendant Lv5: Damage +30%, Posture +18.5%, T1 Thanh Tam Quyet (+12% light), T2 Tinh Khi Quy Nguyen (finisher -14 Structure)
        PlayerInventoryService.SetAccessoryLevelForTests("jade_pendant", 5);
        Assert.IsTrue(PlayerInventoryService.TryEquipAccessory("jade_pendant", out _));
        Assert.IsTrue(player.ActiveAccessoryModifiers.JadeTier1NormalFinisherDmg);
        Assert.IsTrue(player.ActiveAccessoryModifiers.JadeTier2FinisherStructure);

        PlaceBossInFront();
        float hpBefore = boss.HP;
        float stBefore = boss.Structure;
        player.TriggerLightAttack();
        yield return Until(() => boss.HP < hpBefore, 5f, "Jade light hit damage");
        float jadeLightDmg = hpBefore - boss.HP;
        float expectedJadeDmg = 28f * 1.30f * 1.12f; // 40.768
        Assert.AreEqual(expectedJadeDmg, jadeLightDmg, 0.25f, "Jade Pendant Lv5 should boost light dmg by +30% and T1 +12%.");
        Assert.Greater(boss.Structure - stBefore, 11.5f, "Jade Pendant Lv5 should boost posture break (+18.5%).");
        Assert.IsTrue(PlayerInventoryService.TryUnequipAccessory("jade_pendant", out _));

        // 2. Ember Bracer Lv5: Parry +45%, Defense +23%, T1 Hoa An Chan (+12 posture), T2 Liet Diem Phan Kich (+30% next hit)
        PlayerInventoryService.SetAccessoryLevelForTests("ember_bracer", 5);
        Assert.IsTrue(PlayerInventoryService.TryEquipAccessory("ember_bracer", out _));
        Assert.IsTrue(player.ActiveAccessoryModifiers.EmberTier1ParryPosture);
        Assert.IsTrue(player.ActiveAccessoryModifiers.EmberTier2FireCounter);

        yield return Until(() => !player.IsAttacking, 5f, "End Jade attack");
        PlaceBossInFront();
        yield return Until(() => boss.State == LavaBossController.Mode.Windup, 6f, "Boss windup for Ember parry");
        float bossStructBeforeParry = boss.Structure;
        player.SetTestInputs(Vector2.zero, false, true);
        player.ReceiveEnemyAttack(boss.transform, 5f, boss, AttackHeight.HighMid, 16f);
        float expectedBaseParry = boss.CurrentMove == LavaBossController.Move.Slam ? 38f : 28f;
        float expectedParryGain = expectedBaseParry * 1.45f + 12f;
        if (boss.State != LavaBossController.Mode.Staggered)
        {
            Assert.AreEqual(bossStructBeforeParry + expectedParryGain, boss.Structure, 0.8f, "Ember Bracer Lv5 parry posture + T1 must apply.");
        }
        Assert.IsTrue(player.HasEmberParryCounterBuff, "Ember Bracer T2 must prime fire counter after Parry.");
        player.SetTestInputs(Vector2.zero, false, false);

        // Check incoming HP damage reduction (Kháng đòn = 8 + 5*3 = 23%)
        float playerHpBefore = health.HP;
        boss.enabled = false;
        player.ReceiveUnblockableAoE(boss.transform.position, 20f, 0f);
        Assert.AreEqual(playerHpBefore - 20f * 0.77f, health.HP, 0.1f, "Ember Bracer Lv5 should mitigate incoming damage by 23%.");

        // Wait for player hitReactionTimer (0.42s) + hitstop (0.08s) to clear while boss is paused
        yield return new WaitForSeconds(0.62f);
        boss.enabled = true;
        PlaceBossInFront();
        float bossHpBeforeFire = boss.HP;
        bool wasStaggered = boss.State == LavaBossController.Mode.Staggered;
        player.TriggerLightAttack();
        yield return Until(() => boss.HP < bossHpBeforeFire, 5f, $"Ember T2 fire counter hit (bossState={boss.State}, isAttacking={player.IsAttacking})");
        Assert.IsFalse(player.HasEmberParryCounterBuff, "Ember T2 buff must be consumed on hit.");
        if (!wasStaggered)
        {
            Assert.Greater(bossHpBeforeFire - boss.HP, 28f * 1.6f * 1.25f, "Ember T2 should add +30% fire bonus damage.");
        }
        Assert.IsTrue(PlayerInventoryService.TryUnequipAccessory("ember_bracer", out _));

        // 3. Tiger Beads Lv6: MaxHP +92 (192 total), T1 faster regen delay (-35%), T2 shield at >=80% Structure (-35% dmg)
        boss.enabled = false;
        PlayerInventoryService.SetAccessoryLevelForTests("tiger_beads", 6);
        Assert.IsTrue(PlayerInventoryService.TryEquipAccessory("tiger_beads", out _));
        Assert.AreEqual(192f, health.MaxHP, 0.01f, "Tiger Beads Lv6 should increase MaxHP to 192.");
        Assert.IsTrue(player.ActiveAccessoryModifiers.TigerTier1FasterRegenDelay);
        Assert.IsTrue(player.ActiveAccessoryModifiers.TigerTier2HighStructShield);
        Assert.AreEqual(0.65f, player.ActiveAccessoryModifiers.StructureRecoveryDelayMultiplier, 0.001f);

        yield return Until(() => !player.IsAttacking, 5f, "End Ember attack");
        // Guard 4 hits (past parry window) to push Structure >= 80 and trigger Bach Ho Tran Tam
        player.SetTestInputs(Vector2.zero, false, true);
        yield return new WaitForSeconds(0.28f); // expire parry window so hits are blocked
        for (int i = 0; i < 4 && !player.IsTigerShieldActive; i++)
        {
            player.ReceiveEnemyAttack(boss.transform, 2f, boss, AttackHeight.HighMid, 10f);
        }
        Assert.IsTrue(player.IsTigerShieldActive, "Tiger Beads T2 shield should activate once Structure reaches >= 80%.");
        player.SetTestInputs(Vector2.zero, false, false);
        float hpShieldBefore = health.HP;
        player.ReceiveUnblockableAoE(boss.transform.position, 20f, 0f);
        Assert.AreEqual(hpShieldBefore - 20f * 0.65f, health.HP, 0.1f, "Tiger Beads T2 shield must reduce incoming damage by 35%.");
        Assert.IsTrue(PlayerInventoryService.TryUnequipAccessory("tiger_beads", out _));
        Assert.AreEqual(100f, health.MaxHP, 0.01f, "Unequipping HP accessory restores base 100 MaxHP.");

        // 4. Void Sigil Lv8: Avoid counter +52% + T1 +25%, Crit 21%, T2 Hu Khong Tram tempo slow (0.60x)
        PlayerInventoryService.SetAccessoryLevelForTests("void_sigil", 8);
        Assert.IsTrue(PlayerInventoryService.TryEquipAccessory("void_sigil", out _));
        Assert.IsTrue(player.ActiveAccessoryModifiers.VoidTier1AvoidCounterDmg);
        Assert.IsTrue(player.ActiveAccessoryModifiers.VoidTier2AfterimageSlow);

        yield return new WaitForSeconds(0.55f); // clear hitReactionTimer (0.42s)
        player.TriggerAvoid(AvoidDirection.Down);
        player.ReceiveEnemyAttack(boss.transform, 5f, boss, AttackHeight.HighMid, 16f);
        Assert.IsTrue(boss.IsTempoSlowed, "Void Sigil T2 must slow attacker tempo on perfect Avoid.");
        Assert.AreEqual(0.60f, boss.TempoSlowMultiplier, 0.01f);

        // Wait past Avoid hitstop (0.06s) then verify deterministic Crit roll triggers 1.35x accessory crit
        yield return new WaitForSeconds(0.18f);
        boss.enabled = true;
        player.CritRollOverrideForTests = 0.01f;
        player.ConsumeCritCounter();
        PlaceBossInFront();
        float beforeVoidHit = boss.HP;
        if (boss.CanReceiveCombatHit)
        {
            player.TriggerLightAttack();
            yield return Until(() => boss.HP < beforeVoidHit, 5f, $"Void Sigil crit hit (bossState={boss.State}, isAttacking={player.IsAttacking}, isAvoiding={player.IsAvoiding})");
            Assert.IsTrue(player.LastHitWasAccessoryCrit, "Void Sigil crit chance should trigger with low roll override.");
        }
        player.CritRollOverrideForTests = -1f;
        Assert.IsTrue(PlayerInventoryService.TryUnequipAccessory("void_sigil", out _));

        // 5. Thunder Ring Lv6: Attack speed +16% + T1 +8%, Damage +24%, T2 5th light hit shockwave
        PlayerInventoryService.SetAccessoryLevelForTests("thunder_ring", 6);
        Assert.IsTrue(PlayerInventoryService.TryEquipAccessory("thunder_ring", out _));
        Assert.IsTrue(player.ActiveAccessoryModifiers.ThunderTier1LightComboSpeed);
        Assert.IsTrue(player.ActiveAccessoryModifiers.ThunderTier2FifthHitShock);
        Assert.AreEqual(1.16f, player.ActiveAccessoryModifiers.AttackSpeedMultiplier, 0.001f);
        Assert.AreEqual(1.24f, player.ActiveAccessoryModifiers.DamageMultiplier, 0.001f);
        Assert.IsTrue(PlayerInventoryService.TryUnequipAccessory("thunder_ring", out _));

        // 6. Iron Gourd Lv7: Guard loss -38% * T1 0.80, MaxHP +135 (235 total), T2 heavy guard reflect 15% + 0 knockback
        PlayerInventoryService.SetAccessoryLevelForTests("iron_gourd", 7);
        Assert.IsTrue(PlayerInventoryService.TryEquipAccessory("iron_gourd", out _));
        Assert.AreEqual(235f, health.MaxHP, 0.01f, "Iron Gourd Lv7 should boost MaxHP to 235.");
        Assert.IsTrue(player.ActiveAccessoryModifiers.IronTier1GuardLossReduction);
        Assert.IsTrue(player.ActiveAccessoryModifiers.IronTier2HeavyGuardReflect);

        yield return Load("ZenithUnity");
        var dojoPlayer = Object.FindAnyObjectByType<PlayerController>();
        var sparring = Object.FindAnyObjectByType<SparringEnemy>();
        Assert.IsNotNull(dojoPlayer);
        Assert.IsNotNull(sparring);

        dojoPlayer.SetTestInputs(Vector2.zero, false, true);
        yield return new WaitForSeconds(0.28f); // past parry window -> regular guard
        float playerStructBefore = dojoPlayer.Structure;
        float enemyStructBefore = sparring.Structure;
        Vector3 posBefore = dojoPlayer.transform.position;
        dojoPlayer.ReceiveEnemyAttack(sparring.transform, 9f, sparring, AttackHeight.HighMid, 22f);
        float structAdded = dojoPlayer.Structure - playerStructBefore;
        Assert.Less(structAdded, 14f, "Iron Gourd Lv7 + T1 should heavily reduce guard Structure gain (vs base 24).");
        Assert.Greater(sparring.Structure, enemyStructBefore + 3.0f, "Iron Gourd T2 must reflect 15% Structure damage on heavy block.");
        yield return new WaitForSeconds(0.12f);
        float knockedDist = Vector3.ProjectOnPlane(dojoPlayer.transform.position - posBefore, Vector3.up).magnitude;
        Assert.Less(knockedDist, 0.05f, "Iron Gourd T2 must negate knockback when blocking heavy attack.");
        dojoPlayer.SetTestInputs(Vector2.zero, false, false);
    }

    [UnityTest]
    public IEnumerator ThunderRingTier2_And_JadePendantTier2_TriggerOnLightFifthHitFinisher()
    {
        yield return Load("ZenithUnity");
        var player = Object.FindAnyObjectByType<PlayerController>();
        var sparring = Object.FindAnyObjectByType<SparringEnemy>();
        Assert.IsNotNull(player);
        Assert.IsNotNull(sparring);

        PlayerInventoryService.TryUnlockAccessory("thunder_ring");
        PlayerInventoryService.SetAccessoryLevelForTests("jade_pendant", 5);
        PlayerInventoryService.SetAccessoryLevelForTests("thunder_ring", 6);
        Assert.IsTrue(PlayerInventoryService.TryEquipAccessory("jade_pendant", out _));
        Assert.IsTrue(PlayerInventoryService.TryEquipAccessory("thunder_ring", out _));

        // Build some player structure first so we can observe Jade T2 restoring 14 Structure on finisher
        player.SetTestInputs(Vector2.zero, false, true);
        yield return new WaitForSeconds(0.28f);
        player.ReceiveEnemyAttack(sparring.transform, 3f, sparring, AttackHeight.HighMid, 0f);
        player.ReceiveEnemyAttack(sparring.transform, 3f, sparring, AttackHeight.HighMid, 0f);
        player.SetTestInputs(Vector2.zero, false, false);
        float structBeforeCombo = player.Structure;
        Assert.Greater(structBeforeCombo, 20f);

        // Keep sparring close and chain through to 5th light finisher
        Vector3 dir = player.transform.forward;
        TeleportCharacter(sparring.transform, player.transform.position + dir * 1.15f);
        int shockwaveSeen = 0;
        for (int step = 0; step < 5; step++)
        {
            TeleportCharacter(sparring.transform, player.transform.position + player.transform.forward * 1.15f);
            player.TriggerLightAttack();
            float waitEnd = Time.realtimeSinceStartup + 2.2f;
            while (player.ComboStep < step + 1 && Time.realtimeSinceStartup < waitEnd) yield return null;
            if (step < 4)
            {
                yield return new WaitForSeconds(0.24f);
            }
            else
            {
                yield return Until(() => player.LastShockwaveHits > 0, 2.5f);
                shockwaveSeen = player.LastShockwaveHits;
            }
        }

        Assert.GreaterOrEqual(shockwaveSeen, 1, "Thunder Ring T2 5th light hit must trigger shockwave hit.");
        Assert.Less(player.Structure, structBeforeCombo - 10f, "Jade Pendant T2 finisher must restore 14 Structure.");
    }

    [UnityTest]
    public IEnumerator Consumables_SpawnReal3DKunaiProjectileDiegeticVFXAndProductionHUD()
    {
        yield return Load("ZenithUnity");
        var player = Object.FindAnyObjectByType<PlayerController>();
        var sparring = Object.FindAnyObjectByType<SparringEnemy>();
        Assert.IsNotNull(player);
        Assert.IsNotNull(sparring);
        Assert.IsNotNull(player.Health);
        Assert.IsNotNull(player.ActionVFX);
        Assert.IsNotNull(player.hitEffect, "Player.hitEffect should be wired in ZenithUnity.");
        Assert.IsNotNull(player.parryEffect, "Player.parryEffect should be wired in ZenithUnity.");
        Assert.IsNotNull(player.kunaiProjectilePrefab, "Player.kunaiProjectilePrefab should be wired in ZenithUnity.");

        Assert.IsNotNull(ZenithGameplayHUD.Instance, "Production Ink & Ember ZenithGameplayHUD must be active.");
        Assert.IsTrue(ZenithGameplayHUD.Instance.IsCanvasActive);
        Assert.AreEqual(4, ZenithGameplayHUD.Instance.QuickSlotCount);
        Assert.AreEqual(2, ZenithGameplayHUD.Instance.RelicSocketCount);

        sparring.enabled = false;
        player.SetTestInputs(Vector2.zero, false, false);

        // [1] Herbal Poultice: heals HP + triggers jade VFX
        player.Health.TakeDamage(35f);
        int fxBefore = player.ActionVFX.EffectsPlayedCount;
        Assert.IsTrue(player.UseItem(0));
        Assert.AreEqual(90f, player.Health.HP, 0.01f);
        Assert.Greater(player.ActionVFX.EffectsPlayedCount, fxBefore, "Herbal Poultice must play 3D healing VFX.");

        // [2] Focus Tea: resets skill cooldown + triggers Qi ring VFX
        Assert.IsTrue(PlayerSkillService.TryLearnSkill("five_inch_punch", out _));
        Assert.IsTrue(player.UseSkill(0));
        Assert.Greater(player.GetSkillSlot(0).CooldownRemaining, 0.5f);
        fxBefore = player.ActionVFX.EffectsPlayedCount;
        Assert.IsTrue(player.UseItem(1));
        Assert.AreEqual(0f, player.GetSkillSlot(0).CooldownRemaining, 0.001f);
        Assert.Greater(player.ActionVFX.EffectsPlayedCount, fxBefore, "Focus Tea must play 3D Qi pulse VFX.");
        yield return Until(() => !player.IsAttacking, 3f, "Finish skill animation");

        // [3] Iron Skin Tonic: enables 3D Golden Bell ward for 1.5s and deflects incoming hit
        Assert.IsTrue(player.UseItem(2));
        Assert.IsTrue(player.IsIronSkinActive);
        Assert.IsTrue(player.IsInvulnerable);
        Assert.IsTrue(player.ActionVFX.IsIronSkinVisualActive, "Iron Skin Tonic must activate visible 3D ward.");
        float hpBeforeHit = player.Health.HP;
        player.ReceiveEnemyAttack(sparring.transform, 5f, sparring, AttackHeight.HighMid, 25f);
        Assert.AreEqual(hpBeforeHit, player.Health.HP, 0.01f, "Iron Skin must negate incoming damage.");
        yield return new WaitForSeconds(1.65f);
        Assert.IsFalse(player.IsIronSkinActive, "Iron Skin must expire after 1.5s.");
        Assert.IsFalse(player.ActionVFX.IsIronSkinVisualActive, "3D Golden Bell ward must turn off on expiry.");

        // [4] Throwing Kunai -> Enemy: physically flies through 3D space and impacts target!
        TeleportCharacter(player.transform, new Vector3(0f, 0.1f, 0f));
        player.transform.rotation = Quaternion.LookRotation(Vector3.forward);
        if (Camera.main != null) Camera.main.transform.SetPositionAndRotation(new Vector3(0f, 2.2f, -3.5f), Quaternion.LookRotation(Vector3.forward));
        TeleportCharacter(sparring.transform, new Vector3(0f, 0.05f, 5.5f));
        float enemyStructBefore = sparring.Structure;
        Assert.IsTrue(player.UseItem(3));
        var kunaiToEnemy = player.LastThrownKunai;
        Assert.IsNotNull(kunaiToEnemy, "Throwing Kunai must spawn a real 3D projectile.");
        Assert.AreEqual(ThrowingKunaiProjectile.FlightState.Flying, kunaiToEnemy.State);
        yield return Until(() => kunaiToEnemy == null || kunaiToEnemy.HitEnemy, 2.0f, "Kunai flight hit enemy");
        Assert.IsTrue(kunaiToEnemy == null || kunaiToEnemy.HitEnemy);
        Assert.Greater(sparring.Structure, enemyStructBefore, "Kunai impact must deal real stagger/posture damage on arrival.");

        // [4] Throwing Kunai -> Wall (no enemies nearby): flies and embeds into arena perimeter wall!
        TeleportCharacter(sparring.transform, new Vector3(9.5f, 0.05f, 9.5f));
        TeleportCharacter(player.transform, new Vector3(0f, 0.1f, -5.0f));
        player.transform.rotation = Quaternion.LookRotation(Vector3.back);
        if (Camera.main != null) Camera.main.transform.SetPositionAndRotation(new Vector3(0f, 2.0f, -2.5f), Quaternion.LookRotation(Vector3.back));
        Assert.IsTrue(player.UseItem(3));
        var kunaiToWall = player.LastThrownKunai;
        Assert.IsNotNull(kunaiToWall);
        yield return Until(() => kunaiToWall == null || kunaiToWall.HitSurface, 2.0f, "Kunai free-aim embeds in wall");
        Assert.IsTrue(kunaiToWall != null && kunaiToWall.HitSurface && kunaiToWall.State == ThrowingKunaiProjectile.FlightState.Embedded,
            "Missed Kunai should physically embed into wall/floor instead of vanishing.");
    }

    [UnityTest]
    public IEnumerator SekiroCombatVFXAndSFX_ContrastParryBlockDodgeSwingAndGuardBreak()
    {
        yield return Load("ZenithUnity");
        var player = Object.FindAnyObjectByType<PlayerController>();
        var sparring = Object.FindAnyObjectByType<SparringEnemy>();
        var audio = player.GetComponent<CombatAudioController>();
        Assert.IsNotNull(player.ActionVFX);
        Assert.IsNotNull(audio);
        sparring.enabled = false;

        // Foot anchor must resolve to actual floor (~0.0) even though Player root pivot in ZenithUnity is waist (~0.97)
        Assert.Less(Mathf.Abs(player.ActionVFX.GetFootPosition().y), 0.18f, "GetFootPosition() must anchor ground VFX flush on dojo floor.");
        Assert.Greater(player.ActionVFX.GetChestPosition().y, player.ActionVFX.GetFootPosition().y + 0.75f);

        float enemyY = sparring.transform.position.y;
        TeleportCharacter(sparring.transform, new Vector3(player.transform.position.x, enemyY, player.transform.position.z) + player.transform.forward * 1.45f);

        // Consecutive Parry climbs deflect streak & stays bright full-spectrum (no active low-pass)
        int fxCount = player.ActionVFX.EffectsPlayedCount;
        player.SetTestInputs(Vector2.zero, false, true);
        player.ReceiveEnemyAttack(sparring.transform, 2f, null, AttackHeight.HighMid, 0f);
        Assert.AreEqual(1, audio.DeflectStreak);
        float firstParryPitch = audio.Sources.First(s => s && s.isPlaying && audio.bank.parryClangs.Contains(s.clip)).pitch;
        Assert.Greater(player.ActionVFX.EffectsPlayedCount, fxCount, "Parry must trigger Sekiro deflect VFX.");

        player.ReceiveEnemyAttack(sparring.transform, 2f, null, AttackHeight.HighMid, 0f);
        Assert.AreEqual(2, audio.DeflectStreak, "Consecutive parry within window must climb DeflectStreak.");
        float secondParryPitch = audio.Sources.Where(s => s && s.isPlaying && audio.bank.parryClangs.Contains(s.clip)).Max(s => s.pitch);
        Assert.Greater(secondParryPitch, firstParryPitch + 0.02f, "Consecutive deflect clang pitch should ascend melodically.");

        // Passive Block past parry window resets streak, lowers pitch, applies low-pass muffle & plays muted block VFX
        yield return new WaitForSeconds(0.28f);
        fxCount = player.ActionVFX.EffectsPlayedCount;
        player.ReceiveEnemyAttack(sparring.transform, 2f, null, AttackHeight.HighMid, 0f);
        Assert.AreEqual(0, audio.DeflectStreak, "Passive block must break deflect streak.");
        var blockSrc = audio.Sources.First(s => s && s.isPlaying && audio.bank.blocks.Contains(s.clip));
        Assert.Less(blockSrc.pitch, 0.85f, "Block thud should be noticeably lower-pitched than Parry.");
        var lp = blockSrc.GetComponent<AudioLowPassFilter>();
        Assert.IsNotNull(lp);
        Assert.IsTrue(lp.enabled && lp.cutoffFrequency < 3000f, "Block should engage low-pass filter for dull muffled contrast.");
        Assert.Greater(player.ActionVFX.EffectsPlayedCount, fxCount, "Block must trigger muted friction spark VFX.");
        player.SetTestInputs(Vector2.zero, false, false);

        // Step-Dodge triggers foot dust & velocity streak VFX
        fxCount = player.ActionVFX.EffectsPlayedCount;
        player.TriggerDodge();
        Assert.Greater(player.ActionVFX.EffectsPlayedCount, fxCount, "Dodge must emit Sekiro skid/wind VFX.");
        yield return Until(() => !player.IsDodging, 2f, "Dodge finish");

        // Re-place sparring right in punching reach since neutral TriggerDodge quicksteps backward!
        Vector3 strikeSpot = new Vector3(player.transform.position.x, enemyY, player.transform.position.z) + player.transform.forward * 1.15f;
        TeleportCharacter(sparring.transform, strikeSpot);
        Physics.SyncTransforms();

        // Attack Swing emits crescent arc VFX & melee hit spawns Sekiro impact/deathblow VFX on SparringEnemy
        fxCount = player.ActionVFX.EffectsPlayedCount;
        player.TriggerLightAttack();
        Assert.Greater(player.ActionVFX.EffectsPlayedCount, fxCount, "Swing must emit curved arc VFX.");
        int afterSwingFx = player.ActionVFX.EffectsPlayedCount;
        yield return Until(() => player.ActionVFX.EffectsPlayedCount > afterSwingFx, 2.5f, "Melee hit impact VFX on SparringEnemy");
    }

    [UnityTest]
    public IEnumerator CaptureShowcaseFrames_WhenFlagged()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-zenithVfxCaptures") < 0) yield break;

        float prevCapture = Time.captureDeltaTime;
        Time.captureDeltaTime = 1f / 60f;
        try
        {
            yield return Load("ZenithUnity");
            var player = Object.FindAnyObjectByType<PlayerController>();
            var sparring = Object.FindAnyObjectByType<SparringEnemy>();
            if (sparring) sparring.enabled = false;
            var cam = Camera.main;
            var camRig = cam.GetComponent<ThirdPersonCamera>();
            if (camRig) camRig.enabled = false;

            // Preserve original spawn Y (ZenithUnity Player root pivot is waist ~0.97, NOT feet 0.0!)
            float playerGroundY = player.transform.position.y;
            float enemyGroundY = sparring != null ? sparring.transform.position.y : 0f;

            player.SetTestInputs(Vector2.zero, false, false);
            TeleportCharacter(player.transform, new Vector3(0f, playerGroundY, 0f));
            player.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            if (sparring) TeleportCharacter(sparring.transform, new Vector3(7.2f, enemyGroundY, 7.8f));
            Physics.SyncTransforms();

            // Cinematic 3/4 hero angle anchored to TRUE feet so full body + floor VFX + drinking arm frame cleanly
            void FrameHero(float dist = 3.45f, float height = 1.52f, float yawOffset = 28f, float lookHeight = 0.96f)
            {
                Vector3 foot = player.ActionVFX.GetFootPosition();
                Vector3 dir = Quaternion.Euler(0f, yawOffset, 0f) * player.transform.forward;
                cam.transform.position = foot + dir * dist + Vector3.up * height;
                cam.transform.LookAt(foot + Vector3.up * lookHeight);
            }

            // 1. [1] Herbal Poultice mid-sip climax (standing fighter lifting sculpted Jade Gourd!)
            FrameHero(3.35f, 1.54f, 30f, 0.96f);
            player.Health.TakeDamage(35f);
            player.UseItem(0);
            yield return new WaitForSeconds(0.26f);
            SaveFrame(cam, "01_herbal_poultice.png");
            yield return new WaitForSeconds(1.25f);

            // 2. [2] Focus Tea clarity burst
            FrameHero(3.60f, 1.58f, 24f, 0.98f);
            player.UseItem(1);
            yield return new WaitForSeconds(0.14f);
            SaveFrame(cam, "02_focus_tea.png");
            yield return new WaitForSeconds(0.95f);

            // 3. [3] Iron Skin Tonic (Kim Chung Trao Fresnel Bell Ward flush on floor + single-line buff badge)
            FrameHero(3.55f, 1.55f, 32f, 0.98f);
            player.UseItem(2);
            yield return new WaitForSeconds(0.30f);
            SaveFrame(cam, "03_iron_skin_ward.png");
            yield return new WaitForSeconds(1.45f);

            // 4. [4] Sculpted 3D Kunai mid-flight with ember trail
            TeleportCharacter(sparring.transform, new Vector3(0f, enemyGroundY, 6.2f));
            player.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            cam.transform.position = new Vector3(2.15f, 1.72f, 2.25f);
            cam.transform.LookAt(new Vector3(0f, 1.18f, 2.85f));
            player.UseItem(3);
            yield return new WaitForSeconds(0.085f);
            SaveFrame(cam, "04_kunai_flight.png");
            yield return new WaitForSeconds(0.45f);

            // 5. Open Rare Chest (wait for staggered 6-tile pop-in to finish cleanly)
            var rareChest = Object.FindObjectsByType<LootChest>().First(c => c.Loot.unlockAccessoryId == "iron_gourd");
            Vector3 cFwd = rareChest.transform.forward;
            Vector3 nearChest = rareChest.transform.position + cFwd * 1.65f + rareChest.transform.right * -0.95f;
            TeleportCharacter(player.transform, new Vector3(nearChest.x, playerGroundY, nearChest.z));
            player.transform.LookAt(new Vector3(rareChest.transform.position.x, playerGroundY, rareChest.transform.position.z));
            cam.transform.position = rareChest.transform.position + cFwd * 3.85f + Vector3.up * 1.95f + rareChest.transform.right * 0.65f;
            cam.transform.LookAt(rareChest.transform.position + Vector3.up * 0.98f);
            rareChest.TryOpen();
            yield return new WaitForSeconds(0.75f);
            SaveFrame(cam, "05_chest_open.png");

            // 6. [Tab] Ink & Ember Inventory with 2-column 10-stat sheet (LootToast MUST stay auto-hidden!)
            PlayerInventoryService.TryEquipAccessory("jade_pendant", out _);
            PlayerInventoryService.TryEquipAccessory("iron_gourd", out _);
            player.SetInventoryOpen(true);
            yield return null;
            yield return null;
            SaveFrame(cam, "06_inventory_tab.png");
            player.SetInventoryOpen(false);
            PlayerInventoryService.TryUnequipAccessory("jade_pendant", out _);
            PlayerInventoryService.TryUnequipAccessory("iron_gourd", out _);
            // Hide only LootToastCanvas child (keep shared ZenithGameplayHUD active!) before clean combat showcase shots
            var toastCanvas = LootToastUI.Instance != null ? LootToastUI.Instance.transform.Find("LootToastCanvas") : null;
            if (toastCanvas != null) toastCanvas.gameObject.SetActive(false);
            yield return new WaitForSeconds(0.25f);

            // --- SEKIRO COMBAT VFX SHOWCASE ---
            TeleportCharacter(player.transform, new Vector3(0f, playerGroundY, 0f));
            player.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            TeleportCharacter(sparring.transform, new Vector3(0f, enemyGroundY, 1.85f));
            sparring.transform.rotation = Quaternion.LookRotation(Vector3.back);
            Physics.SyncTransforms();

            void FrameDuel(float sideX = 2.9f, float height = 1.62f, float zPos = 0.65f, float lookZ = 0.85f)
            {
                cam.transform.position = new Vector3(sideX, height, zPos);
                cam.transform.LookAt(new Vector3(0f, 1.10f, lookZ));
            }

            // 7. Sekiro Parry / Deflect — blinding white-gold 8-ray sunburst + circular shockwave ring + hot sparks!
            FrameDuel(2.85f, 1.60f, 0.55f, 0.72f);
            player.SetTestInputs(Vector2.zero, false, true);
            player.ReceiveEnemyAttack(sparring.transform, 1f, null, AttackHeight.HighMid, 0f);
            yield return new WaitForSeconds(0.055f);
            SaveFrame(cam, "07_sekiro_parry.png");
            yield return new WaitForSeconds(0.55f);

            // 8. Sekiro Passive Block — stark dull bronze friction sparks sputtering downward (NO shock ring!)
            FrameDuel(2.85f, 1.60f, 0.55f, 0.72f);
            player.ReceiveEnemyAttack(sparring.transform, 1f, null, AttackHeight.HighMid, 0f);
            yield return new WaitForSeconds(0.055f);
            SaveFrame(cam, "08_sekiro_block.png");
            player.SetTestInputs(Vector2.zero, false, false);
            yield return new WaitForSeconds(0.45f);

            // 9. Sekiro Step-Dodge — tatami skid dust + air streaks + subtle slate-ivory ghost afterimage
            TeleportCharacter(player.transform, new Vector3(0f, playerGroundY, 0f));
            player.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            TeleportCharacter(sparring.transform, new Vector3(7.2f, enemyGroundY, 7.8f));
            cam.transform.position = new Vector3(3.15f, 1.48f, 0.45f);
            cam.transform.LookAt(new Vector3(0f, 0.82f, -0.45f));
            player.TriggerDodge();
            yield return new WaitForSeconds(0.09f);
            SaveFrame(cam, "09_sekiro_dodge.png");
            yield return new WaitForSeconds(0.65f);

            // 10. Sekiro Heavy Swing Arc — elevated 3/4 view showing full curved Ink & Ember SlashArc crescent
            TeleportCharacter(player.transform, new Vector3(0f, playerGroundY, 0f));
            player.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            FrameHero(3.30f, 2.35f, 36f, 0.98f);
            player.TriggerHeavyAttack();
            yield return new WaitForSeconds(0.085f);
            SaveFrame(cam, "10_sekiro_swing_heavy.png");
            yield return Until(() => !player.IsAttacking, 2.5f, "End heavy swing");

            // 11. Sekiro Deathblow Crit Counter — blazing crimson-gold explosion + sumi splatter + lens edge pulse
            TeleportCharacter(player.transform, new Vector3(0f, playerGroundY, 0f));
            player.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            TeleportCharacter(sparring.transform, new Vector3(0f, enemyGroundY, 1.40f));
            sparring.transform.rotation = Quaternion.LookRotation(Vector3.back);
            FrameDuel(3.25f, 1.68f, 0.72f, 1.05f);
            // Prime crit counter via direct VFX burst after parry so timing lands dead-on frame climax
            player.ActionVFX.PlayMeleeHitVFX(new Vector3(0f, 1.18f, 1.12f), Vector3.forward, true, true, isCritCounter: true);
            yield return new WaitForSeconds(0.065f);
            SaveFrame(cam, "11_sekiro_crit_deathblow.png");
            yield return new WaitForSeconds(0.65f);

            // 12. Sekiro Posture / Guard Break — crimson fracture shockwave + PHÁ THẾ seal
            TeleportCharacter(player.transform, new Vector3(0f, playerGroundY, 0f));
            player.SetTestInputs(Vector2.zero, false, true);
            yield return new WaitForSeconds(0.28f);
            FrameDuel(3.45f, 1.72f, 0.55f, 0.55f);
            for (int k = 0; k < 8 && !player.IsStructureBroken; k++)
            {
                player.ReceiveEnemyAttack(sparring.transform, 1f, null, AttackHeight.HighMid, 0f);
            }
            yield return new WaitForSeconds(0.075f);
            SaveFrame(cam, "12_sekiro_guard_break.png");
            player.SetTestInputs(Vector2.zero, false, false);
        }
        finally
        {
            Time.captureDeltaTime = prevCapture;
        }
    }

    private static void SaveFrame(Camera cam, string fileName)
    {
        var overlays = new System.Collections.Generic.List<(Canvas c, RenderMode mode, Camera prevCam, float dist)>();
        foreach (var c in Object.FindObjectsByType<Canvas>())
        {
            if (c.isActiveAndEnabled && c.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                overlays.Add((c, c.renderMode, c.worldCamera, c.planeDistance));
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.15f;
            }
        }

        var rt = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
        var prevActive = RenderTexture.active;
        var prevTarget = cam.targetTexture;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            string dir = System.IO.Path.GetFullPath("Logs/ItemVFX-Captures");
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, fileName), tex.EncodeToPNG());
        }
        finally
        {
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(tex);
            foreach (var o in overlays)
            {
                if (o.c == null) continue;
                o.c.renderMode = o.mode;
                o.c.worldCamera = o.prevCam;
                o.c.planeDistance = o.dist;
            }
        }
    }
}
