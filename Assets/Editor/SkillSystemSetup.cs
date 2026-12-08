using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Generates/updates the 6 Master NPC SkillDefinitionSO assets under Assets/Resources/Skills/
/// and wires their corresponding Humanoid animation states into Assets/Animators/PlayerAnimator.controller.
/// Safe and idempotent to re-run (e.g. after SkillIcons are generated).
/// </summary>
[InitializeOnLoad]
public static class SkillSystemSetup
{
    private const string ResourcesDir = "Assets/Resources";
    private const string SkillsDir = "Assets/Resources/Skills";
    private const string ControllerPath = "Assets/Animators/PlayerAnimator.controller";
    private const string AnimRoot = "Assets/Animators/AttackVariants/FreeFighterAnimations/Animations/";
    private const string IconRoot = "Assets/UI/Art/SkillIcons/";

    private static readonly string[] RequiredSkillIds =
    {
        "five_inch_punch",
        "crescent_kick",
        "charge_fist",
        "jumping_uppercut",
        "webster_side_kick",
        "super_blast"
    };

    private static readonly string[] RequiredClipNames =
    {
        "5 inch punch",
        "cressent kick",
        "charge fist",
        "jumping uppercut",
        "webster side kick",
        "super blast"
    };

    static SkillSystemSetup()
    {
        EditorApplication.delayCall += EnsureSetupIfNeeded;
    }

    private static void EnsureSetupIfNeeded()
    {
        if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (IsSetupNeeded())
        {
            RunSetup();
        }
    }

    private static bool IsSetupNeeded()
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller != null && controller.layers.Length > 0)
        {
            AnimatorStateMachine rootSm = controller.layers[0].stateMachine;
            for (int i = 0; i < RequiredClipNames.Length; i++)
            {
                if (FindState(rootSm, RequiredClipNames[i]) == null) return true;
            }
        }

        for (int i = 0; i < RequiredSkillIds.Length; i++)
        {
            string id = RequiredSkillIds[i];
            SkillDefinitionSO so = AssetDatabase.LoadAssetAtPath<SkillDefinitionSO>($"{SkillsDir}/{id}.asset");
            if (so == null || so.recommendedSlotIndex != i) return true;
            if (id == "crescent_kick" && so.HitCount != 4) return true;
            if (id == "super_blast" && so.HitCount != 3) return true;
            if (so.icon == null && AssetDatabase.LoadAssetAtPath<Sprite>($"{IconRoot}Icon_Skill_{id}.png") != null)
            {
                return true;
            }
        }
        return false;
    }

    [MenuItem("Zenith/Setup Master NPC Skill System")]
    public static void SetupMenu()
    {
        RunSetup();
    }

    public static void RunFromBatchmode()
    {
        RunSetup();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SkillSystemSetup] Batchmode setup completed successfully.");
    }

    public static void RunSetup()
    {
        EnsureFolder("Assets", "Resources");
        EnsureFolder(ResourcesDir, "Skills");

        WireAnimatorStates();
        CreateOrUpdateSkillAssets();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SkillSystemSetup] Wired 6 SkillDefinitionSO assets and PlayerAnimator states.");
    }

    private static void WireAnimatorStates()
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            Debug.LogError($"[SkillSystemSetup] Could not load {ControllerPath}");
            return;
        }

        AnimatorStateMachine rootSm = controller.layers[0].stateMachine;
        AnimatorState locomotionState = FindState(rootSm, "Locomotion");

        string[] clipNames =
        {
            "5 inch punch",
            "cressent kick",
            "charge fist",
            "jumping uppercut",
            "webster side kick",
            "super blast"
        };

        for (int i = 0; i < clipNames.Length; i++)
        {
            string stateName = clipNames[i];
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimRoot + stateName + ".anim");
            if (clip == null)
            {
                Debug.LogWarning($"[SkillSystemSetup] Missing AnimationClip: {AnimRoot}{stateName}.anim");
                continue;
            }

            AnimatorState state = FindState(rootSm, stateName);
            if (state == null)
            {
                state = rootSm.AddState(stateName, new Vector3(540f, 120f + i * 65f, 0f));
            }
            state.motion = clip;
            state.writeDefaultValues = true;
            state.speed = 1f;

            if (locomotionState != null)
            {
                AnimatorStateTransition exitTrans = FindTransitionTo(state, locomotionState);
                if (exitTrans == null)
                {
                    exitTrans = state.AddTransition(locomotionState);
                }
                exitTrans.hasExitTime = true;
                exitTrans.exitTime = 0.95f;
                exitTrans.duration = 0.10f;
                exitTrans.hasFixedDuration = true;
            }
        }

        EditorUtility.SetDirty(controller);
    }

    private static AnimatorState FindState(AnimatorStateMachine sm, string name)
    {
        foreach (ChildAnimatorState child in sm.states)
        {
            if (child.state != null && child.state.name == name)
            {
                return child.state;
            }
        }
        return null;
    }

    private static AnimatorStateTransition FindTransitionTo(AnimatorState from, AnimatorState dest)
    {
        foreach (AnimatorStateTransition t in from.transitions)
        {
            if (t.destinationState == dest) return t;
        }
        return null;
    }

    private static void CreateOrUpdateSkillAssets()
    {
        GameObject hitImpact = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VFX/Prefabs/VFX_Combat_HitImpact.prefab");
        GameObject parryBurst = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VFX/Prefabs/VFX_Combat_ParryBurst.prefab");
        GameObject lavaSlam = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VFX/Prefabs/VFX_Boss_LavaSlam.prefab");

        AudioClip swingSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Combat/Combat_Swing.mp3");
        AudioClip heavyHitSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Combat/Combat_HitHeavy.mp3");
        AudioClip guardBreakSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Combat/Combat_GuardBreak.mp3");
        AudioClip critCounterSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Combat/Combat_CritCounter.mp3");
        AudioClip dodgeSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Combat/Combat_Dodge.mp3");
        AudioClip bossRoarSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Bosses/LavaBoss/Boss_Phase2Roar.mp3");

        UpsertSkill("five_inch_punch", s =>
        {
            s.displayName = "NHẤT THỐN KÌNH";
            s.tierTag = "Võ học  •  Nhập Môn";
            s.masterQuote = "Khoảng cách một tấc, lực phát từ đan điền — đánh thẳng vào tâm mạch đối thủ.";
            s.description = "Cận chiến phá giáp cực mạnh ở cự ly gần, dồn nội kình làm choáng và đẩy lùi mục tiêu.";
            s.effectSummary = "42 Sát thương  •  48 Phá thế  •  Xuyên thủ";
            s.goldCost = 250;
            s.prerequisiteSkillIds = new string[0];
            s.recommendedSlotIndex = 0;
            s.animStateName = "5 inch punch";
            s.cooldown = 5.0f;
            s.hpDamage = 42f;
            s.postureDamage = 48f;
            s.knockbackForce = 15f;
            s.lungeRange = 2.6f;
            s.stopDistance = 1.0f;
            s.aoeRadius = 0f;
            s.hitTimingRatio = 0.76f;
            s.hitTimingRatios = new[] { 0.76f };
            s.hitDamageWeights = new float[0];
            s.multiHitNonFinalKnockbackScale = 0.20f;
            s.attackSpeedScale = 1.35f;
            s.startupInvulnDuration = 0f;
            s.structureRestoreOnHit = 0f;
            s.structureRestoreOnCast = 0f;
            s.avoidCounterBonusPct = 0f;
            s.tempoSlowMultiplier = 1f;
            s.tempoSlowDuration = 0f;
            s.grantsHyperArmor = false;
            s.piercesGuard = true;
            s.vfxStyle = SkillVfxStyle.FiveInchPunch;
            s.customImpactPrefab = hitImpact;
            s.castSfx = swingSfx;
            s.impactSfx = guardBreakSfx;
        });

        UpsertSkill("crescent_kick", s =>
        {
            s.displayName = "BÁN NGUYỆT CƯỚC";
            s.tierTag = "Võ học  •  Nhập Môn";
            s.masterQuote = "Cước pháp vẽ thành trăng khuyết, quét sạch mọi kẻ địch áp sát quanh thân.";
            s.description = "Liên hoàn 4 đòn đá xoay 360° quét toàn bộ kẻ địch trong bán kính 3.2m.";
            s.effectSummary = "48 Sát thương (4 đòn • AoE 3.2m)  •  36 Phá thế";
            s.goldCost = 400;
            s.prerequisiteSkillIds = new string[0];
            s.recommendedSlotIndex = 1;
            s.animStateName = "cressent kick";
            s.cooldown = 6.0f;
            s.hpDamage = 48f;
            s.postureDamage = 36f;
            s.knockbackForce = 11f;
            s.lungeRange = 3.2f;
            s.stopDistance = 1.25f;
            s.aoeRadius = 3.2f;
            s.hitTimingRatio = 0.18f;
            s.hitTimingRatios = new[] { 0.18f, 0.31f, 0.47f, 0.67f };
            s.hitDamageWeights = new[] { 0.20f, 0.22f, 0.26f, 0.32f };
            s.multiHitNonFinalKnockbackScale = 0.18f;
            s.attackSpeedScale = 1.25f;
            s.startupInvulnDuration = 0f;
            s.structureRestoreOnHit = 0f;
            s.structureRestoreOnCast = 0f;
            s.avoidCounterBonusPct = 0f;
            s.tempoSlowMultiplier = 1f;
            s.tempoSlowDuration = 0f;
            s.grantsHyperArmor = false;
            s.piercesGuard = false;
            s.vfxStyle = SkillVfxStyle.CrescentKick;
            s.customImpactPrefab = null;
            s.castSfx = swingSfx;
            s.impactSfx = heavyHitSfx;
        });

        UpsertSkill("charge_fist", s =>
        {
            s.displayName = "PHÁ SƠN QUYỀN";
            s.tierTag = "Võ học  •  Tinh Thông";
            s.masterQuote = "Tích kình vào hữu quyền rồi phóng người như tên bắn, chấn nát cả núi đá.";
            s.description = "Lướt áp sát tung trọng quyền uy lực cao, phá thế mạnh và làm chậm 35% nhịp đánh địch trong 1.5s.";
            s.effectSummary = "60 Sát thương  •  44 Phá thế  •  Làm chậm 35% (1.5s)";
            s.goldCost = 550;
            s.prerequisiteSkillIds = new string[0];
            s.recommendedSlotIndex = 2;
            s.animStateName = "charge fist";
            s.cooldown = 7.0f;
            s.hpDamage = 60f;
            s.postureDamage = 44f;
            s.knockbackForce = 17f;
            s.lungeRange = 4.8f;
            s.stopDistance = 1.15f;
            s.aoeRadius = 0f;
            s.hitTimingRatio = 0.61f;
            s.hitTimingRatios = new[] { 0.61f };
            s.hitDamageWeights = new float[0];
            s.multiHitNonFinalKnockbackScale = 0.20f;
            s.attackSpeedScale = 1.25f;
            s.startupInvulnDuration = 0f;
            s.structureRestoreOnHit = 0f;
            s.structureRestoreOnCast = 0f;
            s.avoidCounterBonusPct = 0f;
            s.tempoSlowMultiplier = 0.65f;
            s.tempoSlowDuration = 1.5f;
            s.grantsHyperArmor = false;
            s.piercesGuard = false;
            s.vfxStyle = SkillVfxStyle.ChargeFist;
            s.customImpactPrefab = hitImpact;
            s.castSfx = swingSfx;
            s.impactSfx = heavyHitSfx;
        });

        UpsertSkill("jumping_uppercut", s =>
        {
            s.displayName = "THĂNG LONG QUYỀN";
            s.tierTag = "Võ học  •  Tinh Thông";
            s.masterQuote = "Thân pháp như giao long vươn mình, chuyển thủ thành công ngay trong sát na.";
            s.description = "Móc ngược tầm trung hồi 18 Tư Thế khi trúng đòn; tăng +25% sát thương khi phản kích sau Né hoặc Parry.";
            s.effectSummary = "52 Sát thương (+25% Phản kích)  •  Hồi 18 Tư Thế";
            s.goldCost = 650;
            s.prerequisiteSkillIds = new string[0];
            s.recommendedSlotIndex = 3;
            s.animStateName = "jumping uppercut";
            s.cooldown = 6.5f;
            s.hpDamage = 52f;
            s.postureDamage = 32f;
            s.knockbackForce = 13f;
            s.lungeRange = 4.5f;
            s.stopDistance = 1.1f;
            s.aoeRadius = 0f;
            s.hitTimingRatio = 0.45f;
            s.hitTimingRatios = new[] { 0.45f };
            s.hitDamageWeights = new float[0];
            s.multiHitNonFinalKnockbackScale = 0.20f;
            s.attackSpeedScale = 1.15f;
            s.startupInvulnDuration = 0f;
            s.structureRestoreOnHit = 18f;
            s.structureRestoreOnCast = 0f;
            s.avoidCounterBonusPct = 25f;
            s.tempoSlowMultiplier = 1f;
            s.tempoSlowDuration = 0f;
            s.grantsHyperArmor = false;
            s.piercesGuard = false;
            s.vfxStyle = SkillVfxStyle.JumpingUppercut;
            s.customImpactPrefab = parryBurst;
            s.castSfx = dodgeSfx;
            s.impactSfx = critCounterSfx;
        });

        UpsertSkill("webster_side_kick", s =>
        {
            s.displayName = "PHI VÂN LIÊN CƯỚC";
            s.tierTag = "Võ học  •  Tuyệt Kỹ";
            s.masterQuote = "Lộn người đạp mây tránh mũi nhọn, thân ảnh thoắt ẩn thoắt hiện rồi tung cước xuyên tâm.";
            s.description = "Khởi chiêu lộn người né đòn (0.35s bất tử), lao tới tầm xa 5.5m tung cước gây choáng nặng.";
            s.effectSummary = "56 Sát thương  •  0.35s Bất tử khởi chiêu  •  Tầm 5.5m";
            s.goldCost = 900;
            s.prerequisiteSkillIds = new[] { "crescent_kick" };
            s.recommendedSlotIndex = 4;
            s.animStateName = "webster side kick";
            s.cooldown = 7.5f;
            s.hpDamage = 56f;
            s.postureDamage = 36f;
            s.knockbackForce = 16f;
            s.lungeRange = 5.5f;
            s.stopDistance = 1.25f;
            s.aoeRadius = 0f;
            s.hitTimingRatio = 0.42f;
            s.hitTimingRatios = new[] { 0.42f };
            s.hitDamageWeights = new float[0];
            s.multiHitNonFinalKnockbackScale = 0.20f;
            s.attackSpeedScale = 1.15f;
            s.startupInvulnDuration = 0.35f;
            s.structureRestoreOnHit = 0f;
            s.structureRestoreOnCast = 0f;
            s.avoidCounterBonusPct = 0f;
            s.tempoSlowMultiplier = 1f;
            s.tempoSlowDuration = 0f;
            s.grantsHyperArmor = false;
            s.piercesGuard = false;
            s.vfxStyle = SkillVfxStyle.WebsterSideKick;
            s.customImpactPrefab = parryBurst;
            s.castSfx = dodgeSfx;
            s.impactSfx = heavyHitSfx;
        });

        UpsertSkill("super_blast", s =>
        {
            s.displayName = "CỬU DƯƠNG CHÂN KHÍ";
            s.tierTag = "Võ học  •  Tuyệt Thế";
            s.masterQuote = "Thu liễm chân nguyên vào đan điền rồi bộc phát dương khí — một chiêu định càn khôn.";
            s.description = "Tuyệt kỹ trấn phái: miễn khống chế (1.5s Bá Thể) và hồi 25 Tư Thế khi tụ khí, kích nổ sóng chân khí diện rộng 4.5m.";
            s.effectSummary = "82 Sát thương (3 đợt sóng • AoE 4.5m)  •  55 Phá thế  •  Bá thể";
            s.goldCost = 1400;
            s.prerequisiteSkillIds = new[] { "charge_fist" };
            s.recommendedSlotIndex = 5;
            s.animStateName = "super blast";
            s.cooldown = 12.0f;
            s.hpDamage = 82f;
            s.postureDamage = 55f;
            s.knockbackForce = 18f;
            s.lungeRange = 4.0f;
            s.stopDistance = 1.4f;
            s.aoeRadius = 4.5f;
            s.hitTimingRatio = 0.78f;
            s.hitTimingRatios = new[] { 0.78f, 0.85f, 0.92f };
            s.hitDamageWeights = new[] { 0.28f, 0.32f, 0.40f };
            s.multiHitNonFinalKnockbackScale = 0.18f;
            s.attackSpeedScale = 1.40f;
            s.startupInvulnDuration = 0f;
            s.structureRestoreOnHit = 0f;
            s.structureRestoreOnCast = 25f;
            s.avoidCounterBonusPct = 0f;
            s.tempoSlowMultiplier = 1f;
            s.tempoSlowDuration = 0f;
            s.grantsHyperArmor = true;
            s.piercesGuard = true;
            s.vfxStyle = SkillVfxStyle.SuperBlast;
            s.customImpactPrefab = lavaSlam;
            s.castSfx = bossRoarSfx;
            s.impactSfx = critCounterSfx;
        });
    }

    private static void UpsertSkill(string skillId, System.Action<SkillDefinitionSO> configure)
    {
        string assetPath = $"{SkillsDir}/{skillId}.asset";
        SkillDefinitionSO so = AssetDatabase.LoadAssetAtPath<SkillDefinitionSO>(assetPath);
        if (so == null)
        {
            so = ScriptableObject.CreateInstance<SkillDefinitionSO>();
            AssetDatabase.CreateAsset(so, assetPath);
        }

        so.skillId = skillId;
        configure(so);

        string iconPath = $"{IconRoot}Icon_Skill_{skillId}.png";
        Sprite iconSprite = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
        if (iconSprite != null)
        {
            so.icon = iconSprite;
        }

        EditorUtility.SetDirty(so);
    }

    private static void EnsureFolder(string parent, string child)
    {
        string combined = $"{parent}/{child}";
        if (!AssetDatabase.IsValidFolder(combined))
        {
            AssetDatabase.CreateFolder(parent, child);
        }
    }

    private sealed class SkillIconPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            for (int i = 0; i < importedAssets.Length; i++)
            {
                if (importedAssets[i].StartsWith(IconRoot))
                {
                    EditorApplication.delayCall += () =>
                    {
                        if (!EditorApplication.isPlayingOrWillChangePlaymode && IsSetupNeeded())
                        {
                            RunSetup();
                        }
                    };
                    return;
                }
            }
        }
    }
}
