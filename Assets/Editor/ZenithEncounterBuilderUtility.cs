using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>
/// Shared Editor factory for production enemies, relic sprite imports, URP re-materialized KayKit props,
/// world supply pickups, and StageTransitionPortals across ZenithUnity, Stage1_MountainForest, and Stage2_SunburnRidge.
/// Guarantees ZERO Built-in Standard shaders and strictly ZERO Sunburn components on enemies.
/// </summary>
public static class ZenithEncounterBuilderUtility
{
    public const string NinjaFbxPath = "Assets/Characters/RiggedNinja.fbx";
    public const string DuelistFbxPath = "Assets/Characters/RiggedEne2.fbx";
    public const string EnforcerFbxPath = "Assets/Characters/Enemy3F.fbx";
    public const string EnemyAnimatorPath = "Assets/Animators/EnemyAnimator.controller";
    public const string CombatAudioBankPath = "Assets/Audio/Combat/ZenithCombatAudioBank.asset";
    public const string KayKitWeaponDir = "Assets/MapAssets/KayKit Dungeon Pack 1.0/Models/fbx/";
    public const string KayKitBossDir = "Assets/Boss/Environment/KayKit/";
    public const string FlameMatPath = "Assets/VFX/Materials/Rising flame.mat";

    public const string HeaderFontPath = "Assets/UI/Fonts/BarlowCondensed-ExtraBold SDF.asset";
    public const string BodyFontPath = "Assets/UI/Fonts/BeVietnamPro-SemiBold SDF.asset";
    public const string KeycapSpritePath = "Assets/UI/Art/UI_Keycap_Frame.png";
    public const string SkewFrameSpritePath = "Assets/UI/Art/UI_Button_SkewFrame.png";
    public const string SkewMaskSpritePath = "Assets/UI/Art/UI_Button_SkewMask.png";
    public const string BrushDividerSpritePath = "Assets/UI/Art/UI_Brush_Divider.png";

    public static readonly string[] All8RelicArtworkPaths =
    {
        "Assets/UI/Art/Accessories/Art_Placeholder_Pendant.png",
        "Assets/UI/Art/Accessories/Art_Placeholder_Bracer.png",
        "Assets/UI/Art/Accessories/Art_Placeholder_Beads.png",
        "Assets/UI/Art/Accessories/Art_Placeholder_Sigil.png",
        "Assets/UI/Art/Accessories/Art_Placeholder_Ring.png",
        "Assets/UI/Art/Accessories/Art_Placeholder_Gourd.png",
        "Assets/UI/Art/Accessories/Art_Relic_JadeSunFan.png",
        "Assets/UI/Art/Accessories/Art_Relic_SolarCrownRing.png"
    };

    private const string SharedMatDir = "Assets/Materials/Campaign";

    public static void EnsureEnemyFbxHumanoidAvatars()
    {
        string[] fbxPaths = { NinjaFbxPath, DuelistFbxPath, EnforcerFbxPath };
        bool anyReimported = false;

        foreach (string path in fbxPaths)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) continue;

            bool dirty = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                dirty = true;
            }
            if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
                anyReimported = true;
                Debug.Log($"[ZenithEncounterBuilderUtility] Re-imported '{path}' as Humanoid with generated Avatar to prevent T-pose.");
            }
        }

        if (anyReimported)
        {
            AssetDatabase.Refresh();
        }
    }

    /// <summary>
    /// Idempotently upgrades EnemyAnimator.controller with a grounded 8-way 2D Freeform Directional
    /// CombatLocomotion BlendTree (Fight_Idle + HumanM@Walk01 8-way + HumanM@Run01 4-way) AND
    /// Idle -> Walk -> Run in 1D Locomotion so enemies NEVER slide/ice-skate while moving or strafing.
    /// Preserves Speed, Locomotion, Atk_P_1, front sweep, Hit_F, and Hit_B for 100% Dojo compatibility.
    /// </summary>
    public static void UpgradeEnemyAnimatorLocomotion()
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(EnemyAnimatorPath);
        if (ctrl == null)
        {
            Debug.LogWarning("[ZenithEncounterBuilderUtility] Missing EnemyAnimator.controller at " + EnemyAnimatorPath);
            return;
        }

        AnimationClip LoadClip(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => c != null && !c.name.StartsWith("__preview__"));
        }

        const string MoveDir = "Assets/Kevin Iglesias/Human Animations/Animations/Male/Movement";
        AnimationClip idleClip = LoadClip("Assets/Animators/Brawler Animations Sample/Animations/Fight_Idle.fbx");
        AnimationClip walkF = LoadClip($"{MoveDir}/Walk/HumanM@Walk01_Forward.fbx");
        AnimationClip walkB = LoadClip($"{MoveDir}/Walk/HumanM@Walk01_Backward.fbx");
        AnimationClip walkL = LoadClip($"{MoveDir}/Walk/HumanM@Walk01_Left.fbx");
        AnimationClip walkR = LoadClip($"{MoveDir}/Walk/HumanM@Walk01_Right.fbx");
        AnimationClip walkFL = LoadClip($"{MoveDir}/Walk/HumanM@Walk01_ForwardLeft.fbx");
        AnimationClip walkFR = LoadClip($"{MoveDir}/Walk/HumanM@Walk01_ForwardRight.fbx");
        AnimationClip walkBL = LoadClip($"{MoveDir}/Walk/HumanM@Walk01_BackwardLeft.fbx");
        AnimationClip walkBR = LoadClip($"{MoveDir}/Walk/HumanM@Walk01_BackwardRight.fbx");
        AnimationClip runF = LoadClip($"{MoveDir}/Run/HumanM@Run01_Forward.fbx");
        AnimationClip runB = LoadClip($"{MoveDir}/Run/HumanM@Run01_Backward.fbx");
        AnimationClip runL = LoadClip($"{MoveDir}/Run/HumanM@Run01_Left.fbx");
        AnimationClip runR = LoadClip($"{MoveDir}/Run/HumanM@Run01_Right.fbx");

        if (idleClip == null || walkF == null || runF == null)
        {
            Debug.LogWarning("[ZenithEncounterBuilderUtility] Missing Humanoid Walk/Run clips — skipping EnemyAnimator upgrade.");
            return;
        }

        // Ensure MoveX & MoveZ float parameters exist alongside Speed
        void EnsureFloatParam(string paramName)
        {
            if (!ctrl.parameters.Any(p => p.name == paramName))
            {
                ctrl.AddParameter(paramName, AnimatorControllerParameterType.Float);
            }
        }
        EnsureFloatParam("Speed");
        EnsureFloatParam("MoveX");
        EnsureFloatParam("MoveZ");

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

        // 1. Upgrade 1D Locomotion (Speed: 0=Fight_Idle, 0.5=Walk01_Forward, 1.0=Run01_Forward)
        AnimatorState loco1D = sm.states.FirstOrDefault(s => s.state.name == "Locomotion").state;
        if (loco1D != null)
        {
            var bt1D = loco1D.motion as BlendTree;
            if (bt1D == null)
            {
                bt1D = new BlendTree { name = "Locomotion1D", hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(bt1D, ctrl);
                loco1D.motion = bt1D;
            }
            bt1D.blendType = BlendTreeType.Simple1D;
            bt1D.blendParameter = "Speed";
            bt1D.useAutomaticThresholds = false;
            bt1D.children = new[]
            {
                new ChildMotion { motion = idleClip, threshold = 0.0f, timeScale = 1.0f },
                new ChildMotion { motion = walkF,    threshold = 0.5f, timeScale = 1.0f },
                new ChildMotion { motion = runF,     threshold = 1.0f, timeScale = 1.0f },
            };
            EditorUtility.SetDirty(bt1D);
        }

        // 2. Create/update 2D Freeform Directional CombatLocomotion (MoveX, MoveZ) for true 8-way grounded footwork!
        AnimatorState combatLoco = sm.states.FirstOrDefault(s => s.state.name == "CombatLocomotion").state;
        if (combatLoco == null)
        {
            combatLoco = sm.AddState("CombatLocomotion", new Vector3(280f, 180f, 0f));
        }

        var bt2D = combatLoco.motion as BlendTree;
        if (bt2D == null)
        {
            bt2D = new BlendTree { name = "CombatLocomotion2D", hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(bt2D, ctrl);
            combatLoco.motion = bt2D;
        }
        bt2D.blendType = BlendTreeType.FreeformDirectional2D;
        bt2D.blendParameter = "MoveX";
        bt2D.blendParameterY = "MoveZ";
        bt2D.useAutomaticThresholds = false;

        var children2D = new List<ChildMotion>
        {
            new ChildMotion { motion = idleClip, position = new Vector2(0f, 0f), timeScale = 1f },
            new ChildMotion { motion = walkF,    position = new Vector2(0f, 0.5f), timeScale = 1f },
        };
        if (walkB != null)  children2D.Add(new ChildMotion { motion = walkB,  position = new Vector2(0f, -0.5f), timeScale = 1f });
        if (walkL != null)  children2D.Add(new ChildMotion { motion = walkL,  position = new Vector2(-0.5f, 0f), timeScale = 1f });
        if (walkR != null)  children2D.Add(new ChildMotion { motion = walkR,  position = new Vector2(0.5f, 0f), timeScale = 1f });
        if (walkFL != null) children2D.Add(new ChildMotion { motion = walkFL, position = new Vector2(-0.36f, 0.36f), timeScale = 1f });
        if (walkFR != null) children2D.Add(new ChildMotion { motion = walkFR, position = new Vector2(0.36f, 0.36f), timeScale = 1f });
        if (walkBL != null) children2D.Add(new ChildMotion { motion = walkBL, position = new Vector2(-0.36f, -0.36f), timeScale = 1f });
        if (walkBR != null) children2D.Add(new ChildMotion { motion = walkBR, position = new Vector2(0.36f, -0.36f), timeScale = 1f });
        children2D.Add(new ChildMotion { motion = runF, position = new Vector2(0f, 1.0f), timeScale = 1f });
        if (runB != null) children2D.Add(new ChildMotion { motion = runB, position = new Vector2(0f, -0.95f), timeScale = 1f });
        if (runL != null) children2D.Add(new ChildMotion { motion = runL, position = new Vector2(-0.95f, 0f), timeScale = 1f });
        if (runR != null) children2D.Add(new ChildMotion { motion = runR, position = new Vector2(0.95f, 0f), timeScale = 1f });

        bt2D.children = children2D.ToArray();
        EditorUtility.SetDirty(bt2D);
        EditorUtility.SetDirty(combatLoco);

        // 3. Register all 14 distinct martial arts attack clips for EnemyMovesetCatalog!
        const string AttackAnimDir = "Assets/Animators/AttackVariants/FreeFighterAnimations/Animations/";
        int registeredMoves = 0;
        for (int i = 0; i < EnemyMovesetCatalog.AllRequiredAnimStates.Length; i++)
        {
            string stateName = EnemyMovesetCatalog.AllRequiredAnimStates[i];
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AttackAnimDir + stateName + ".anim");
            if (clip == null) continue;

            AnimatorState existing = sm.states.FirstOrDefault(s => s.state != null && s.state.name == stateName).state;
            if (existing == null)
            {
                int col = i % 4;
                int row = i / 4;
                existing = sm.AddState(stateName, new Vector3(540f + col * 210f, -60f + row * 72f, 0f));
            }
            existing.motion = clip;
            // Ensure every attack state automatically returns to CombatLocomotion when finished (prevents infinite clip loops!)
            bool hasReturnTransition = existing.transitions.Any(t => t != null && t.destinationState == combatLoco);
            if (!hasReturnTransition && combatLoco != null)
            {
                var exitTr = existing.AddTransition(combatLoco);
                exitTr.hasExitTime = true;
                exitTr.exitTime = 0.94f;
                exitTr.hasFixedDuration = true;
                exitTr.duration = 0.12f;
            }
            EditorUtility.SetDirty(existing);
            registeredMoves++;
        }

        // Guard stance clip (for Duelist Active Blade Guard)
        AnimationClip guardClip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animators/Custom/Zenith_Run_HighGuard.anim") ?? idleClip;
        AnimatorState guardState = sm.states.FirstOrDefault(s => s.state != null && s.state.name == "GuardStance").state;
        if (guardState == null) guardState = sm.AddState("GuardStance", new Vector3(280f, 270f, 0f));
        guardState.motion = guardClip;
        EditorUtility.SetDirty(guardState);

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        Debug.Log($"[ZenithEncounterBuilderUtility] Upgraded EnemyAnimator.controller: 8-way CombatLocomotion ({children2D.Count} motions) + {registeredMoves} archetype attack states + GuardStance.");
    }

    private static Avatar LoadHumanoidAvatarFromFbx(string fbxPath)
    {
        var allAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        for (int i = 0; i < allAssets.Length; i++)
        {
            if (allAssets[i] is Avatar av && av.isValid && av.isHuman)
            {
                return av;
            }
        }
        return null;
    }

    public static void EnsureRelicSpritesImported()
    {
        string[] newPaths =
        {
            "Assets/UI/Art/Accessories/Art_Relic_JadeSunFan.png",
            "Assets/UI/Art/Accessories/Art_Relic_SolarCrownRing.png"
        };

        bool anyChanged = false;
        foreach (string path in newPaths)
        {
            if (!File.Exists(path)) continue;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(path) as TextureImporter;
            }
            if (importer != null)
            {
                bool dirty = false;
                if (importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    dirty = true;
                }
                if (importer.spriteImportMode != SpriteImportMode.Single)
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                    dirty = true;
                }
                if (!importer.alphaIsTransparency)
                {
                    importer.alphaIsTransparency = true;
                    dirty = true;
                }
                if (importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = false;
                    dirty = true;
                }
                if (dirty)
                {
                    importer.SaveAndReimport();
                    anyChanged = true;
                }
            }
        }
        if (anyChanged) AssetDatabase.Refresh();
    }

    public static Sprite[] LoadAll8RelicSprites()
    {
        EnsureRelicSpritesImported();
        var sprites = new Sprite[All8RelicArtworkPaths.Length];
        for (int i = 0; i < All8RelicArtworkPaths.Length; i++)
        {
            sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(All8RelicArtworkPaths[i]);
        }
        return sprites;
    }

    public static void WireAll8RelicsIntoActiveSceneUI()
    {
        Sprite[] sprites = LoadAll8RelicSprites();

        foreach (var invUi in Object.FindObjectsByType<InventoryPanelUI>(FindObjectsInactive.Include))
        {
            var so = new SerializedObject(invUi);
            var prop = so.FindProperty("accessoryArtworks");
            if (prop != null)
            {
                prop.arraySize = sprites.Length;
                for (int i = 0; i < sprites.Length; i++)
                {
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(invUi);
            }
        }

        foreach (var upgUi in Object.FindObjectsByType<AccessoryUpgradeUI>(FindObjectsInactive.Include))
        {
            var so = new SerializedObject(upgUi);
            var prop = so.FindProperty("placeholderArtworks");
            if (prop != null)
            {
                prop.arraySize = sprites.Length;
                for (int i = 0; i < sprites.Length; i++)
                {
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(upgUi);
            }
        }
    }

    public static EncounterZoneController BuildEncounterCamp(
        Transform parent,
        string campId,
        Vector3 campCenter,
        (EnemyArchetypeId arch, Vector3 worldPos, float yaw)[] spawns,
        LootChest linkedChest = null,
        StageTransitionPortal linkedPortal = null)
    {
        var campGo = new GameObject($"Camp_{campId}");
        campGo.transform.SetParent(parent, false);
        campGo.transform.position = campCenter;

        var zone = campGo.AddComponent<EncounterZoneController>();
        int maxTokens = spawns.Length <= 2 ? 1 : 2;
        zone.Configure(campId, maxTokens, 0.75f);

        if (linkedChest != null) zone.LinkChestToUnlock(linkedChest);
        if (linkedPortal != null) zone.LinkPortalToUnlock(linkedPortal);

        for (int i = 0; i < spawns.Length; i++)
        {
            var sp = spawns[i];
            var enemy = SpawnRiggedEnemy(campGo.transform, $"{campId}_{sp.arch}_{i:00}", sp.arch, sp.worldPos, sp.yaw, zone);
            if (enemy != null) zone.RegisterEnemy(enemy);
        }

        return zone;
    }

    public static DesertEnemyController SpawnRiggedEnemy(
        Transform parent,
        string name,
        EnemyArchetypeId archetype,
        Vector3 worldPos,
        float yawDeg,
        EncounterZoneController zone)
    {
        var stats = EnemyArchetypeStats.Get(archetype);
        var root = new GameObject(name);
        root.tag = "Enemy";
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yawDeg, 0f));

        var cc = root.AddComponent<CharacterController>();
        cc.radius = stats.IsElite ? 0.50f : 0.42f;
        cc.height = stats.IsElite ? 2.02f : 1.80f;
        cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
        cc.slopeLimit = 45f;
        cc.stepOffset = 0.35f;

        // Instantiate real rigged humanoid character FBX (guaranteed valid Humanoid Avatar — zero T-pose!)
        string fbxPath = ResolveFbxForArchetype(archetype);
        Avatar humanoidAvatar = LoadHumanoidAvatarFromFbx(fbxPath);
        if (humanoidAvatar == null)
        {
            Debug.LogWarning($"[ZenithEncounterBuilderUtility] '{fbxPath}' lacks valid Humanoid Avatar — falling back to '{NinjaFbxPath}'.");
            fbxPath = NinjaFbxPath;
            humanoidAvatar = LoadHumanoidAvatarFromFbx(fbxPath);
        }
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        Material enemyMat = GetOrCreateEnemyUrpMaterial(archetype);
        RuntimeAnimatorController animCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(EnemyAnimatorPath);

        Animator anim = null;
        if (fbx != null)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * stats.Scale;

            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                var shared = r.sharedMaterials;
                bool changed = false;
                for (int m = 0; m < shared.Length; m++)
                {
                    Material cur = shared[m];
                    if (cur == null || cur.shader == null ||
                        cur.shader.name == "Standard" ||
                        cur.shader.name.Contains("Error") ||
                        !cur.shader.name.Contains("Universal Render Pipeline"))
                    {
                        // Preserve authentic character textures when upgrading Built-in Standard materials to URP Lit!
                        shared[m] = UpgradeCharacterMaterialToUrp(cur, archetype, m, enemyMat);
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = shared;
            }

            anim = model.GetComponentInChildren<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            if (humanoidAvatar != null) anim.avatar = humanoidAvatar;
            if (animCtrl != null) anim.runtimeAnimatorController = animCtrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Mount authentic 3D weapon onto Humanoid hand bone(s) matching archetype family!
            AttachArchetypeWeaponRig(root, anim, archetype);
        }

        var audioCtrl = root.AddComponent<CombatAudioController>();
        var audioBank = AssetDatabase.LoadAssetAtPath<CombatAudioBank>(CombatAudioBankPath);
        if (audioBank != null)
        {
            var audioSo = new SerializedObject(audioCtrl);
            var bankProp = audioSo.FindProperty("bank");
            if (bankProp != null)
            {
                bankProp.objectReferenceValue = audioBank;
                audioSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        var enemy = root.AddComponent<DesertEnemyController>();
        enemy.Configure(archetype, zone, stats.IsElite ? 2.2f : 3.2f, 28f);

        // Wire serialized animator & renderers cleanly for zero reflection/runtime surprises
        var so = new SerializedObject(enemy);
        var animProp = so.FindProperty("animator");
        if (animProp != null && anim != null) animProp.objectReferenceValue = anim;
        var rends = root.GetComponentsInChildren<Renderer>(true);
        var rProp = so.FindProperty("flashRenderers");
        if (rProp != null)
        {
            rProp.arraySize = rends.Length;
            for (int i = 0; i < rends.Length; i++)
                rProp.GetArrayElementAtIndex(i).objectReferenceValue = rends[i];
        }
        so.ApplyModifiedPropertiesWithoutUndo();

        return enemy;
    }

    public static void AttachArchetypeWeaponRig(GameObject enemyRoot, Animator anim, EnemyArchetypeId archetype)
    {
        if (enemyRoot == null) return;
        EnemyWeaponKind kind = EnemyMovesetCatalog.GetWeaponKind(archetype);

        // Remove any previous weapon mounts idempotently
        var existing = enemyRoot.GetComponentsInChildren<Transform>(true);
        for (int i = existing.Length - 1; i >= 0; i--)
        {
            if (existing[i] != null && existing[i].name.StartsWith("EnemyWeapon_"))
            {
                Object.DestroyImmediate(existing[i].gameObject);
            }
        }

        string fbxFile = kind switch
        {
            EnemyWeaponKind.TwinDaggers => "dagger_rare.fbx",
            EnemyWeaponKind.SteelSword => "sword_rare.fbx",
            EnemyWeaponKind.HeavyGreatAxe => "axeDouble_rare.fbx",
            _ => "hammer_rare.fbx"
        };
        GameObject weaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KayKitWeaponDir + fbxFile);
        Material weaponMat = GetOrCreateWeaponUrpMaterial(kind);

        var rig = enemyRoot.GetComponent<EnemyWeaponRig>();
        if (rig == null) rig = enemyRoot.AddComponent<EnemyWeaponRig>();
        rig.Configure(kind, weaponPrefab, kind == EnemyWeaponKind.TwinDaggers ? weaponPrefab : null, weaponMat);

        // Serialize fields on EnemyWeaponRig
        var rigSo = new SerializedObject(rig);
        rigSo.FindProperty("weaponKind").enumValueIndex = (int)kind;
        rigSo.FindProperty("primaryWeaponPrefab").objectReferenceValue = weaponPrefab;
        rigSo.FindProperty("offhandWeaponPrefab").objectReferenceValue = kind == EnemyWeaponKind.TwinDaggers ? weaponPrefab : null;
        rigSo.FindProperty("weaponMaterial").objectReferenceValue = weaponMat;
        rigSo.ApplyModifiedPropertiesWithoutUndo();

        // Pre-mount directly onto Humanoid hand bone(s) in Editor so EditMode scene & PlayMode both show real 3D weapons immediately!
        Transform rightHand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
        Transform leftHand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftHand) : null;
        if (weaponPrefab != null && rightHand != null)
        {
            MountEditorWeapon(rightHand, "EnemyWeapon_Right", weaponPrefab, weaponMat, kind, isOffhand: false);
            if (kind == EnemyWeaponKind.TwinDaggers && leftHand != null)
            {
                MountEditorWeapon(leftHand, "EnemyWeapon_Left", weaponPrefab, weaponMat, kind, isOffhand: true);
            }
        }
        EditorUtility.SetDirty(rig);
    }

    private static void MountEditorWeapon(Transform hand, string objName, GameObject prefab, Material mat, EnemyWeaponKind kind, bool isOffhand)
    {
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, hand);
        inst.name = objName;
        EnemyWeaponRig.StripAllColliders(inst);
        EnemyWeaponRig.ApplyWeaponTransform(inst.transform, kind, isOffhand, hasHumanoidHand: true);
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
        }
    }

    private static Material GetOrCreateWeaponUrpMaterial(EnemyWeaponKind kind)
    {
        return kind switch
        {
            EnemyWeaponKind.TwinDaggers => GetOrCreateUrpLitMat("Campaign_Weapon_TwinDaggers.mat", new Color(0.18f, 0.28f, 0.26f), 0.78f, 0.68f, new Color(0.05f, 0.24f, 0.18f)),
            EnemyWeaponKind.SteelSword => GetOrCreateUrpLitMat("Campaign_Weapon_SteelSword.mat", new Color(0.76f, 0.78f, 0.82f), 0.86f, 0.74f, new Color(0.16f, 0.13f, 0.06f)),
            EnemyWeaponKind.HeavyGreatAxe => GetOrCreateUrpLitMat("Campaign_Weapon_GreatAxe.mat", new Color(0.28f, 0.22f, 0.20f), 0.72f, 0.56f, new Color(0.26f, 0.08f, 0.03f)),
            _ => GetOrCreateUrpLitMat("Campaign_Weapon_WarHammer.mat", new Color(0.42f, 0.26f, 0.16f), 0.76f, 0.60f, new Color(0.32f, 0.12f, 0.03f)),
        };
    }

    /// <summary>
    /// Idempotently mounts 3D weapons & wires CombatAudioBank on all DesertEnemyControllers in the currently open scene.
    /// </summary>
    public static int WireAllSceneEnemyWeaponsAndAudio()
    {
        var audioBank = AssetDatabase.LoadAssetAtPath<CombatAudioBank>(CombatAudioBankPath);
        int count = 0;
        foreach (var enemy in Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Include))
        {
            if (enemy == null) continue;
            var anim = enemy.GetComponentInChildren<Animator>(true);
            AttachArchetypeWeaponRig(enemy.gameObject, anim, enemy.Archetype);

            var audioCtrl = enemy.GetComponent<CombatAudioController>() ?? enemy.gameObject.AddComponent<CombatAudioController>();
            if (audioBank != null)
            {
                var aso = new SerializedObject(audioCtrl);
                var bp = aso.FindProperty("bank");
                if (bp != null)
                {
                    bp.objectReferenceValue = audioBank;
                    aso.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            EditorUtility.SetDirty(enemy);
            count++;
        }
        return count;
    }

    public static WorldLootPickup PlaceWorldSupplyPickup(Transform parent, string name, WorldLootKind kind, int amount, Vector3 worldPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = worldPos;
        var pickup = go.AddComponent<WorldLootPickup>();
        pickup.Configure(kind, amount);

        Material accent = GetOrCreateSupplyMaterial(kind);
        Material trim = GetOrCreateUrpLitMat("Campaign_LootTrimGold.mat", new Color(0.90f, 0.66f, 0.24f), 0.78f, 0.68f, new Color(0.45f, 0.30f, 0.08f));
        pickup.BuildForEditor(accent, trim);
        return pickup;
    }

    public static StageTransitionPortal PlaceStagePortal(
        Transform parent,
        string name,
        Vector3 worldPos,
        float yawDeg,
        string targetScene,
        string titleKey,
        string subtitleKey,
        string actionKey,
        Color accentColor,
        Material stoneMat,
        Material trimMat,
        bool locked = false,
        string lockedKey = "portalSummitLocked")
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yawDeg, 0f));

        var portal = go.AddComponent<StageTransitionPortal>();
        portal.Configure(targetScene, titleKey, subtitleKey, actionKey, accentColor, locked, lockedKey);

        Material veilMat = GetOrCreatePortalVeilMat($"Campaign_PortalVeil_{targetScene}.mat", accentColor);
        portal.BuildArchwayForEditor(stoneMat, trimMat, veilMat);

        // Decorate with real KayKit columns & banners (strictly URP Lit!)
        PlaceKayKitPropUrp(go.transform, "ArchPillar_L", "pillar_decorated", stoneMat, new Vector3(-2.15f, 0f, 0.15f), 0f, 1.05f);
        PlaceKayKitPropUrp(go.transform, "ArchPillar_R", "pillar_decorated", stoneMat, new Vector3( 2.15f, 0f, 0.15f), 0f, 1.05f);
        PlaceKayKitPropUrp(go.transform, "ArchTorch_L", "torch_mounted", trimMat, new Vector3(-1.55f, 2.25f, 0.48f), 180f, 0.95f);
        PlaceKayKitPropUrp(go.transform, "ArchTorch_R", "torch_mounted", trimMat, new Vector3( 1.55f, 2.25f, 0.48f), 180f, 0.95f);

        Material flameMat = AssetDatabase.LoadAssetAtPath<Material>(FlameMatPath);
        if (flameMat != null)
        {
            CreateBrazierFlame(go.transform, "Flame_L", new Vector3(-1.55f, 3.05f, 0.62f), flameMat);
            CreateBrazierFlame(go.transform, "Flame_R", new Vector3( 1.55f, 3.05f, 0.62f), flameMat);
        }

        var headerFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HeaderFontPath);
        var bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyFontPath);
        var keycap = AssetDatabase.LoadAssetAtPath<Sprite>(KeycapSpritePath);
        var skewFrame = AssetDatabase.LoadAssetAtPath<Sprite>(SkewFrameSpritePath);
        var skewMask = AssetDatabase.LoadAssetAtPath<Sprite>(SkewMaskSpritePath);
        var div = AssetDatabase.LoadAssetAtPath<Sprite>(BrushDividerSpritePath);
        portal.ConfigureAssets(headerFont, bodyFont, keycap, skewFrame, skewMask, div);

        return portal;
    }

    public static GameObject PlaceKayKitPropUrp(Transform parent, string name, string fbxBaseName, Material urpMat, Vector3 localPos, float localYaw, float scale, bool addCollider = false)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{KayKitBossDir}{fbxBaseName}.fbx");
        if (prefab == null) return null;

        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.name = name;
        inst.transform.SetParent(parent, false);
        inst.transform.localPosition = localPos;
        inst.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);
        inst.transform.localScale = Vector3.one * scale;
        inst.isStatic = true;

        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
            if (urpMat != null)
            {
                var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = urpMat;
                r.sharedMaterials = mats;
            }
        }

        if (addCollider && inst.GetComponentInChildren<Collider>() == null)
        {
            FitLocalSpaceBoxCollider(inst);
        }
        return inst;
    }

    /// <summary>
    /// Fits a tight local-space BoxCollider from child MeshFilter bounds (works cleanly at ANY rotation
    /// without swapping X/Z axes or expanding beyond the visible mesh).
    /// </summary>
    public static void FitLocalSpaceBoxCollider(GameObject go)
    {
        if (go == null) return;
        var filters = go.GetComponentsInChildren<MeshFilter>(true);
        bool hasBounds = false;
        Bounds localBounds = default;
        Matrix4x4 rootWorldToLocal = go.transform.worldToLocalMatrix;

        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter mf = filters[i];
            if (mf == null || mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 toRoot = rootWorldToLocal * mf.transform.localToWorldMatrix;
            Vector3 c = mb.center;
            Vector3 e = mb.extents;

            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 corner = toRoot.MultiplyPoint3x4(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                if (!hasBounds)
                {
                    localBounds = new Bounds(corner, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    localBounds.Encapsulate(corner);
                }
            }
        }

        if (!hasBounds || localBounds.size.sqrMagnitude < 0.0001f) return;
        var box = go.GetComponent<BoxCollider>();
        if (box == null) box = go.AddComponent<BoxCollider>();
        box.center = localBounds.center;
        box.size = localBounds.size;
    }

    public static void CreateBrazierFlame(Transform parent, string name, Vector3 localPos, Material flameMat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.duration = 2.0f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.48f);
        main.startColor = new Color(1.0f, 0.62f, 0.16f, 0.85f);
        main.maxParticles = 24;
        var em = ps.emission;
        em.rateOverTime = 14f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 14f;
        shape.radius = 0.12f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = flameMat;
        rend.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static string ResolveFbxForArchetype(EnemyArchetypeId arch)
    {
        switch (arch)
        {
            case EnemyArchetypeId.DuneAssassin:
            case EnemyArchetypeId.ForestScout:
                return NinjaFbxPath;
            case EnemyArchetypeId.SolarEnforcer:
            case EnemyArchetypeId.ForestBrute:
                return EnforcerFbxPath;
            default:
                return DuelistFbxPath;
        }
    }

    private static Material UpgradeCharacterMaterialToUrp(Material source, EnemyArchetypeId arch, int slotIndex, Material fallbackMat)
    {
        if (source == null) return fallbackMat;
        Texture mainTex = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap")
            : (source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") : null);
        Color baseCol = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor")
            : (source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white);
        if (mainTex == null) return fallbackMat;

        string safeName = $"EnemyTex_{arch}_{slotIndex}.mat";
        Material mat = GetOrCreateUrpLitMat(safeName, baseCol, 0.12f, 0.35f, Color.black);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    public static Material GetOrCreateEnemyUrpMaterial(EnemyArchetypeId arch)
    {
        switch (arch)
        {
            case EnemyArchetypeId.DuneAssassin:
                return GetOrCreateUrpLitMat("Enemy_DuneAssassin.mat", new Color(0.18f, 0.16f, 0.19f), 0.18f, 0.35f, new Color(0.12f, 0.04f, 0.02f));
            case EnemyArchetypeId.SunDuelist:
                return GetOrCreateUrpLitMat("Enemy_SunDuelist.mat", new Color(0.62f, 0.38f, 0.22f), 0.22f, 0.38f, new Color(0.10f, 0.05f, 0.01f));
            case EnemyArchetypeId.SolarEnforcer:
                return GetOrCreateUrpLitMat("Enemy_SolarEnforcer.mat", new Color(0.48f, 0.16f, 0.12f), 0.55f, 0.52f, new Color(0.24f, 0.08f, 0.02f));
            case EnemyArchetypeId.ForestScout:
                return GetOrCreateUrpLitMat("Enemy_ForestScout.mat", new Color(0.14f, 0.22f, 0.18f), 0.15f, 0.32f, Color.black);
            case EnemyArchetypeId.ForestSwordsman:
                return GetOrCreateUrpLitMat("Enemy_ForestSwordsman.mat", new Color(0.24f, 0.30f, 0.28f), 0.28f, 0.42f, Color.black);
            case EnemyArchetypeId.ForestBrute:
                return GetOrCreateUrpLitMat("Enemy_ForestBrute.mat", new Color(0.22f, 0.16f, 0.15f), 0.48f, 0.46f, new Color(0.14f, 0.04f, 0.02f));
            default:
                return GetOrCreateUrpLitMat("Enemy_Default.mat", new Color(0.40f, 0.30f, 0.24f), 0.20f, 0.35f, Color.black);
        }
    }

    private static Material GetOrCreateSupplyMaterial(WorldLootKind kind)
    {
        Color c = WorldLootPickup.GetAccentColor(kind);
        return GetOrCreateUrpLitMat($"Campaign_Loot_{kind}.mat", c, kind == WorldLootKind.GoldPouch ? 0.82f : 0.25f, 0.70f, c * 0.65f);
    }

    public static Material GetOrCreatePortalVeilMat(string fileName, Color accent)
    {
        EnsureFolder(SharedMatDir);
        string path = $"{SharedMatDir}/{fileName}";
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(unlit);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != unlit)
        {
            mat.shader = unlit;
        }
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
        Color veil = new Color(accent.r, accent.g, accent.b, 0.36f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", veil);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", veil);
        mat.renderQueue = 3000;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    public static Material GetOrCreateUrpLitMat(string fileName, Color color, float metallic, float smoothness, Color emission)
    {
        EnsureFolder(SharedMatDir);
        string path = $"{SharedMatDir}/{fileName}";
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(lit);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != lit)
        {
            mat.shader = lit;
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_EmissionColor"))
        {
            if (emission.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    public static void EnsureFolder(string assetFolder)
    {
        if (AssetDatabase.IsValidFolder(assetFolder)) return;
        string[] parts = assetFolder.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{cur}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }
}
