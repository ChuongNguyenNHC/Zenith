using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class SkillLearningPlayModeTests
{
    private static IEnumerator Load(string scene)
    {
        Time.timeScale = 1f;
        PlayerInventoryService.ResetToDefaults(notify: false);
        PlayerSkillService.ResetToDefaults(notify: false);
        yield return SceneManager.LoadSceneAsync(scene);
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        PlayerSkillService.ResetToDefaults(notify: false);
        PlayerInventoryService.ResetToDefaults(notify: false);
        Time.timeScale = 1f;
        yield return null;
    }

    [UnityTest]
    public IEnumerator SkillCatalogAndDefaultsStartWithEightEmptySlots()
    {
        yield return Load("ZenithUnity");

        Assert.AreEqual(6, PlayerSkillService.AllSkills.Count, "Expected 6 learnable Master NPC skills.");
        Assert.AreEqual(0, PlayerSkillService.LearnedCount, "No Master skills should be learned on default reset.");

        PlayerController player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player);
        Assert.AreEqual(8, player.SkillCount);
        for (int i = 0; i < player.SkillCount; i++)
        {
            var slot = player.GetSkillSlot(i);
            Assert.IsTrue(string.IsNullOrEmpty(slot.SkillId), $"Slot {i} should start with empty SkillId.");
            Assert.IsTrue(string.IsNullOrEmpty(slot.AnimStateName), $"Slot {i} should start with empty AnimStateName.");
            Assert.IsTrue(string.IsNullOrEmpty(slot.DisplayName), $"Slot {i} should start with empty DisplayName.");
        }
        Assert.IsFalse(player.UseSkill(0), "Empty Skill1 slot must not fire when nothing is learned/equipped.");
        Assert.IsFalse(player.UseSkill(7), "Empty Skill8 slot must not fire when nothing is learned/equipped.");
        Assert.IsFalse(player.IsAttacking);
    }

    [UnityTest]
    public IEnumerator LearnPrerequisiteAndEquipWorkflowSyncsPlayerController()
    {
        yield return Load("ZenithUnity");

        PlayerController player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player);

        // Prerequisite gate: webster_side_kick requires crescent_kick
        PlayerInventoryService.AddResources(2000);
        Assert.IsFalse(PlayerSkillService.CanLearn("webster_side_kick", out _),
            "webster_side_kick must require crescent_kick first.");
        Assert.IsFalse(PlayerSkillService.TryLearnSkill("webster_side_kick", out _));

        // Learn five_inch_punch (250G) -> auto-equips to slot 0 (Skill1 / Q)
        int goldBefore = PlayerInventoryService.Gold;
        int changedCount = 0;
        PlayerSkillService.OnSkillsChanged += () => changedCount++;

        Assert.IsTrue(PlayerSkillService.TryLearnSkill("five_inch_punch", out _));
        Assert.AreEqual(goldBefore - 250, PlayerInventoryService.Gold);
        Assert.IsTrue(PlayerSkillService.IsLearned("five_inch_punch"));
        Assert.AreEqual(0, PlayerSkillService.GetEquippedSlotIndex("five_inch_punch"));
        Assert.AreEqual("five_inch_punch", player.GetSkillSlot(0).SkillId);
        Assert.AreEqual("5 inch punch", player.GetSkillSlot(0).AnimStateName);
        Assert.GreaterOrEqual(changedCount, 1);

        Assert.IsTrue(player.UseSkill(0), "Equipped Master Skill in Slot 0 should execute cleanly.");
        Assert.IsTrue(player.IsAttacking);
        Assert.AreEqual("5 inch punch", player.CurrentMoveName);
        while (player.IsAttacking) yield return null;

        // Re-equip to slot 1 (Skill2 / F) and unequip back to empty
        Assert.IsTrue(PlayerSkillService.TryEquipSkillToSlot("five_inch_punch", 1, out _));
        Assert.AreEqual(1, PlayerSkillService.GetEquippedSlotIndex("five_inch_punch"));
        Assert.AreEqual("five_inch_punch", player.GetSkillSlot(1).SkillId);
        Assert.IsTrue(string.IsNullOrEmpty(player.GetSkillSlot(0).SkillId));

        Assert.IsTrue(PlayerSkillService.TryUnequipSlot(1, out _));
        Assert.AreEqual(-1, PlayerSkillService.GetEquippedSlotIndex("five_inch_punch"));
        Assert.IsTrue(string.IsNullOrEmpty(player.GetSkillSlot(1).SkillId));
        Assert.IsTrue(string.IsNullOrEmpty(player.GetSkillSlot(1).AnimStateName));
    }

    [UnityTest]
    public IEnumerator MasterSkillsExecuteAnimationsVfxAndDamageInTraining()
    {
        yield return Load("ZenithUnity");

        PlayerController player = Object.FindAnyObjectByType<PlayerController>();
        SparringEnemy sparring = Object.FindAnyObjectByType<SparringEnemy>();
        Assert.IsNotNull(player);
        Assert.IsNotNull(sparring);

        Animator anim = player.GetComponentInChildren<Animator>();
        Assert.IsNotNull(anim);
        foreach (SkillDefinitionSO skill in PlayerSkillService.AllSkills)
        {
            Assert.IsTrue(anim.HasState(0, Animator.StringToHash(skill.animStateName)),
                $"PlayerAnimator missing state '{skill.animStateName}' for skill '{skill.skillId}'.");
        }

        // Position player right in front of sparring enemy (disable AI attacks during test)
        sparring.enabled = false;
        CharacterController pcc = player.GetComponent<CharacterController>();
        CharacterController ecc = sparring.GetComponent<CharacterController>();
        if (pcc) pcc.enabled = false;
        if (ecc) ecc.enabled = false;
        player.transform.position = new Vector3(0f, 0.1f, 0f);
        player.transform.rotation = Quaternion.LookRotation(Vector3.forward);
        sparring.transform.position = new Vector3(0f, 0.1f, 1.8f);
        if (pcc) pcc.enabled = true;
        if (ecc) ecc.enabled = true;

        PlayerSkillService.GrantSkillForTests("crescent_kick", 4);
        PlayerSkillService.GrantSkillForTests("webster_side_kick", 5);
        PlayerSkillService.GrantSkillForTests("super_blast", 6);

        int hitsBefore = sparring.HitCount;
        int fxBefore = player.ActionVFX.EffectsPlayedCount;

        // Cast Crescent Kick (AoE 3.2m)
        Assert.IsTrue(player.UseSkill(4));
        Assert.AreEqual("cressent kick", player.CurrentMoveName);
        float timeout = 3.5f;
        while (player.IsAttacking && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }
        Assert.Greater(sparring.HitCount, hitsBefore, "Crescent Kick should hit nearby SparringEnemy.");
        Assert.Greater(player.ActionVFX.EffectsPlayedCount, fxBefore, "Crescent Kick should trigger Master Skill VFX.");

        // Cast Webster Side Kick -> grants startup i-frames
        Assert.IsTrue(player.UseSkill(5));
        Assert.IsTrue(player.IsInvulnerable, "Webster Side Kick should grant startup evasion i-frames.");
        timeout = 3.5f;
        while (player.IsAttacking && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }

        // Cast Super Blast -> grants Hyper-Armor
        Assert.IsTrue(player.UseSkill(6));
        Assert.IsTrue(player.HasHyperArmor, "Super Blast should grant Hyper-Armor on cast.");
        timeout = 4.0f;
        while (player.IsAttacking && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator MultiHitSkills_DeliverExactFourAndThreeHitsToDummyInRange()
    {
        yield return Load("ZenithUnity");

        PlayerController player = Object.FindAnyObjectByType<PlayerController>();
        DummyEnemy dummy = Object.FindAnyObjectByType<DummyEnemy>();
        Assert.IsNotNull(player);
        Assert.IsNotNull(dummy);

        CharacterController pcc = player.GetComponent<CharacterController>();
        if (pcc) pcc.enabled = false;
        player.transform.position = Vector3.zero;
        player.transform.rotation = Quaternion.identity;
        if (pcc) pcc.enabled = true;

        CharacterController dcc = dummy.GetComponent<CharacterController>();
        if (dcc) dcc.enabled = false;
        dummy.transform.position = new Vector3(0f, 0.1f, 1.4f);
        if (dcc) dcc.enabled = true;

        PlayerSkillService.GrantSkillForTests("crescent_kick", 0);
        PlayerSkillService.GrantSkillForTests("super_blast", 1);
        PlayerSkillService.GrantSkillForTests("five_inch_punch", 2);

        // 1. Crescent Kick: 4 spinning kicks -> 4 hits on DummyEnemy
        int dummyHitsBefore = dummy.HitCount;
        Assert.IsTrue(player.UseSkill(0));
        float timeout = 4.0f;
        while (player.IsAttacking && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }
        Assert.AreEqual(dummyHitsBefore + 4, dummy.HitCount, "Crescent Kick 4-kick combo should deal exactly 4 hits to DummyEnemy.");

        // Move dummy back close for Super Blast (3-pulse eruption)
        if (dcc) dcc.enabled = false;
        dummy.transform.position = player.transform.position + player.transform.forward * 1.5f;
        if (dcc) dcc.enabled = true;

        dummyHitsBefore = dummy.HitCount;
        Assert.IsTrue(player.UseSkill(1));
        timeout = 4.5f;
        while (player.IsAttacking && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }
        Assert.AreEqual(dummyHitsBefore + 3, dummy.HitCount, "Super Blast 3-pulse Qi wave should deal exactly 3 hits to DummyEnemy.");

        // 3. Five Inch Punch: single-hit finisher -> 1 hit on DummyEnemy
        if (dcc) dcc.enabled = false;
        dummy.transform.position = player.transform.position + player.transform.forward * 1.15f;
        if (dcc) dcc.enabled = true;

        dummyHitsBefore = dummy.HitCount;
        Assert.IsTrue(player.UseSkill(2));
        timeout = 3.5f;
        while (player.IsAttacking && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }
        Assert.AreEqual(dummyHitsBefore + 1, dummy.HitCount, "Five Inch Punch should deal exactly 1 hit to DummyEnemy.");
    }

    [UnityTest]
    public IEnumerator BossArenaExcludesMasterNpcWhileRetainingLearnedSkills()
    {
        yield return Load("ZenithUnity");
        PlayerInventoryService.AddResources(1000);
        Assert.IsTrue(PlayerSkillService.TryLearnSkill("five_inch_punch", out _));
        Assert.IsTrue(PlayerSkillService.TryEquipSkillToSlot("five_inch_punch", 4, out _));

        yield return SceneManager.LoadSceneAsync("LavaBossArena");
        yield return null;

        Object.FindAnyObjectByType<BossCinematicDirector>()?.BypassForCombatTests();
        Assert.AreEqual(0, Object.FindObjectsByType<MasterNpcInteractable>(FindObjectsInactive.Include).Length);

        PlayerController arenaPlayer = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(arenaPlayer);
        Assert.IsTrue(PlayerSkillService.IsLearned("five_inch_punch"));
        Assert.AreEqual("five_inch_punch", arenaPlayer.GetSkillSlot(4).SkillId);
    }
}
