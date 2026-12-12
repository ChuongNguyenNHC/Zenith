using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class LavaBossArenaSetup
{
    const string Arena = "Assets/Scenes/LavaBossArena.unity", Prefab = "Assets/Prefabs/Enemies/LavaBoss.prefab";
    const string Mats = "Assets/Boss/VFX/Materials/", Art = "Assets/Boss/UI/Art/", FX = "Assets/Boss/VFX/Textures/";
    const string Controller = "Assets/Animators/LavaBossAnimator.controller";
    const string VolumeProfilePath = "Assets/Boss/VFX/LavaArenaVolumeProfile.asset";
    static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);

    // Explicit animation paths so Run_F/Walk_F ALWAYS use authentic WebMocap FBX (never legacy procedural Custom/Run_F.anim!)
    static readonly Dictionary<string, string> ClipPaths = new()
    {
        ["Fight_Idle"]       = "Assets/Animators/Brawler Animations Sample/Animations/Fight_Idle.fbx",
        ["Walk_F"]           = "Assets/Animators/WebMocap/Walk_F.fbx",
        ["Run_F"]            = "Assets/Animators/WebMocap/Run_F.fbx",
        ["Hit_F"]            = "Assets/Animators/WebMocap/Hit_F.fbx",
        ["Hit_B"]            = "Assets/Animators/WebMocap/Hit_B.fbx",
        ["Atk_P_1"]          = "Assets/Animators/Brawler Animations Sample/Animations/Atk_P_1.fbx",
        ["Atk_P_2"]          = "Assets/Animators/Brawler Animations Sample/Animations/Atk_P_2.fbx",
        ["back fist"]        = "Assets/Animators/AttackVariants/FreeFighterAnimations/Animations/back fist.anim",
        ["front sweep"]      = "Assets/Animators/AttackVariants/FreeFighterAnimations/Animations/front sweep.anim",
        ["charge fist"]      = "Assets/Animators/AttackVariants/FreeFighterAnimations/Animations/charge fist.anim",
        ["spinning elbow"]   = "Assets/Animators/AttackVariants/FreeFighterAnimations/Animations/spinning elbow.anim",
        ["jumping uppercut"] = "Assets/Animators/AttackVariants/FreeFighterAnimations/Animations/jumping uppercut.anim",
        ["super blast"]      = "Assets/Animators/AttackVariants/FreeFighterAnimations/Animations/super blast.anim",
        ["Grab_Start"]       = "Assets/Animators/Brawler Animations Sample/Animations/Grab_Start.fbx",
        ["Grab_Idle_A"]      = "Assets/Animators/Brawler Animations Sample/Animations/Grab_Idle_A.fbx",
        ["Grab_Throw_A"]     = "Assets/Animators/Brawler Animations Sample/Animations/Grab_Throw_A.fbx",
    };

    [MenuItem("Zenith/Play Lava Boss Arena")]
    public static void Play()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(Arena);
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("Zenith/Setup Lava Boss & Arena")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(Mats);
        Directory.CreateDirectory(Path.GetDirectoryName(Prefab));
        AssetDatabase.Refresh();
        ConfigureKayKitImports();

        foreach (string path in Directory.GetFiles(Art, "*.png").Concat(Directory.GetFiles(FX, "*.png")))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
            if (!importer) continue;
            string name = Path.GetFileNameWithoutExtension(path);
            if (path.StartsWith(Art.TrimEnd('/')))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = name switch
                {
                    "UI_BossBar_Frame" => new Vector4(64, 20, 64, 20),
                    "UI_BossStruct_Frame" => new Vector4(32, 8, 32, 8),
                    "UI_PlayerHUD_Frame" => new Vector4(48, 24, 48, 24),
                    _ => Vector4.zero
                };
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
            }
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = name.Contains("Basalt") || name.Contains("Floor");
            importer.wrapMode = (name.Contains("Noise") || name.Contains("Basalt") || name.Contains("Floor"))
                ? TextureWrapMode.Repeat
                : TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        InkEmberVfxSetup.Build();
        ZenithAudioSetup.EnsureBanks();
        MakePrefab();

        // Create the arena copy before editing any training objects.
        scene = EditorSceneManager.OpenScene("Assets/ZenithUnity.unity");
        if (!EditorSceneManager.SaveScene(scene, Arena, true)) throw new IOException(Arena);
        scene = EditorSceneManager.OpenScene(Arena);
        StripMasterNpcObjects(scene);
        StripBossArenaPortalObjects(scene);
        foreach (var e in Object.FindObjectsByType<LootChest>(FindObjectsInactive.Include)) Object.DestroyImmediate(e.gameObject);
        foreach (var e in Object.FindObjectsByType<DummyEnemy>()) Object.DestroyImmediate(e.gameObject);
        foreach (var e in Object.FindObjectsByType<SparringEnemy>()) Object.DestroyImmediate(e.gameObject);
        var oldHud = Object.FindAnyObjectByType<ShowcaseHUD>();
        if (oldHud) Object.DestroyImmediate(oldHud.gameObject);

        var player = Object.FindAnyObjectByType<PlayerController>();
        EnsureVictimAnimations(player);
        ZenithAudioSetup.WirePlayer(player);
        var health = player.GetComponent<PlayerHealth>() ?? player.gameObject.AddComponent<PlayerHealth>();
        player.parryEffect = InkEmberVfxSetup.Effect("Combat_ParryBurst");
        player.hitEffect = InkEmberVfxSetup.Effect("Combat_HitImpact");
        var boss = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Prefab));
        Vector3 approach = Quaternion.AngleAxis(26, Vector3.up) * player.transform.forward;
        var p = player.transform.position + approach * 8f;
        boss.transform.position = new Vector3(p.x, .02f, p.z);
        boss.transform.rotation = Quaternion.LookRotation(-approach);
        PrefabUtility.RecordPrefabInstancePropertyModifications(boss.transform);

        Terrain();
        SetupPostProcessing();
        Hud(player, health, boss.GetComponent<LavaBossController>());
        SetupCinematics(boss.GetComponent<LavaBossController>(), player);
        ZenithAudioSetup.WireArenaMusic(boss.GetComponent<LavaBossController>());

        EditorSceneManager.SaveScene(scene);
        var scenes = EditorBuildSettings.scenes.Where(s => s.path != Arena).ToList();
        scenes.Insert(Mathf.Min(2, scenes.Count), new EditorBuildSettingsScene(Arena, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("Zenith lava arena ready");
    }

    static void StripMasterNpcObjects(UnityEngine.SceneManagement.Scene scene)
    {
        var targets = new HashSet<GameObject>();
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var npc in root.GetComponentsInChildren<MasterNpcInteractable>(true)) targets.Add(npc.gameObject);
            foreach (var dialogue in root.GetComponentsInChildren<MasterNpcDialogueUI>(true)) targets.Add(dialogue.gameObject);
            foreach (var upgrade in root.GetComponentsInChildren<AccessoryUpgradeUI>(true)) targets.Add(upgrade.gameObject);
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == "SuFu" || child.name == "RiggedSuFu") targets.Add(child.gameObject);
        }
        // Each SuFu component owns its UI beneath the same transform. Remove that owner
        // only from the arena copy, including inactive descendants, before any runtime UI is built.
        int removed = 0;
        foreach (var target in targets)
        {
            if (!target) continue; // An ancestor target may already have removed this descendant.
            if (target.GetComponentInChildren<PlayerController>(true))
                throw new InvalidOperationException("Cannot strip a Master NPC sharing the player hierarchy: " + target.name);
            Object.DestroyImmediate(target);
            removed++;
        }
        Debug.Log($"Removed {removed} Master NPC owners from the arena copy.");
    }

    static void StripBossArenaPortalObjects(UnityEngine.SceneManagement.Scene scene)
    {
        var targets = new HashSet<GameObject>();
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var portal in root.GetComponentsInChildren<BossArenaPortalInteractable>(true)) targets.Add(portal.gameObject);
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == "BossArenaPortal") targets.Add(child.gameObject);
        }
        int removed = 0;
        foreach (var target in targets)
        {
            if (!target) continue;
            if (target.GetComponentInChildren<PlayerController>(true))
                throw new InvalidOperationException("Cannot strip a BossArenaPortal sharing the player hierarchy: " + target.name);
            Object.DestroyImmediate(target);
            removed++;
        }
        Debug.Log($"Removed {removed} BossArenaPortal owners from the arena copy.");
    }

    static void SetupCinematics(LavaBossController boss, PlayerController player)
    {
        var director = new GameObject("Boss Cinematic Director").AddComponent<BossCinematicDirector>();
        director.boss = boss;
        director.player = player;
        director.followCamera = Camera.main.GetComponent<ThirdPersonCamera>();
        director.outcome = Object.FindAnyObjectByType<BossOutcomeOverlay>();
        director.outcome.cinematic = director;
        var hud = Object.FindAnyObjectByType<BossHUDController>();
        director.combatHUD = hud.gameObject.AddComponent<CanvasGroup>();
        director.displayFont = Load<TMP_FontAsset>("Assets/UI/Fonts/BarlowCondensed-ExtraBold SDF.asset");
        director.emblem = Load<Sprite>(Art + "UI_Boss_Emblem.png");
        director.seal = Load<Sprite>("Assets/UI/Art/UI_Seal_Vermilion.png");
        string path = "Assets/VFX/Materials/Sumi impact.mat";
        director.impactTemplate = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!director.impactTemplate)
        {
            director.impactTemplate = new Material(Shader.Find("Zenith/VFX/SumiImpact"));
            AssetDatabase.CreateAsset(director.impactTemplate, path);
        }
        if (ShaderUtil.ShaderHasError(director.impactTemplate.shader))
            throw new InvalidOperationException("Sumi impact shader failed.");
        director.wipeTemplate = Load<Material>("Assets/UI/Materials/InkWipe.mat");
        director.trailTemplate = Load<Material>("Assets/VFX/Materials/Sheared sparks.mat");
        director.fireballPrefab = InkEmberVfxSetup.Effect("Boss_Fireball");
        director.magmaFloor = new[] {GameObject.Find("Ground").GetComponent<Renderer>()};
    }

    static Material Mat(string name, string shader)
    {
        string path = Mats + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var sh = Shader.Find(shader);
        if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        else if (m.shader != sh) m.shader = sh;
        if (ShaderUtil.ShaderHasError(m.shader)) throw new InvalidOperationException(shader);
        EditorUtility.SetDirty(m);
        return m;
    }

    static AnimatorController AnimatorAsset()
    {
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
        if (!ac) ac = AnimatorController.CreateAnimatorControllerAtPath(Controller);
        var sm = ac.layers[0].stateMachine;
        foreach (var kv in ClipPaths)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(kv.Value)
                .OfType<AnimationClip>()
                .First(c => !c.name.StartsWith("__"));
            var state = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == kv.Key) ?? sm.AddState(kv.Key);
            state.motion = clip;
            state.iKOnFeet = true;
            if (kv.Key == "Fight_Idle") sm.defaultState = state;
        }
        EditorUtility.SetDirty(ac);
        return ac;
    }

    static void EnsureVictimAnimations(PlayerController player)
    {
        var animator = player.GetComponentInChildren<Animator>();
        var controller = animator ? animator.runtimeAnimatorController as AnimatorController : null;
        if (!controller) throw new InvalidOperationException("The arena player needs its existing AnimatorController.");
        var states = controller.layers[0].stateMachine;
        foreach (string name in new[] { "Grab_Idle_B", "Grab_Throw_B" })
        {
            string path = "Assets/Animators/Brawler Animations Sample/Animations/" + name + ".fbx";
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .First(c => !c.name.StartsWith("__"));
            if (!clip.humanMotion) throw new InvalidOperationException(path + " must be Humanoid.");
            var state = states.states.Select(s => s.state).FirstOrDefault(s => s.name == name) ?? states.AddState(name);
            state.motion = clip;
            state.iKOnFeet = false; // The victim is airborne; floor IK must not pin the paired pose.
        }
        EditorUtility.SetDirty(controller);
    }

    // Upgrade an existing arena without regenerating its dressing, object IDs or UI.
    public static void RefreshGrabBindings()
    {
        var root = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            root.GetComponent<LavaBossController>().animator.runtimeAnimatorController = AnimatorAsset();
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        var scene = EditorSceneManager.OpenScene(Arena);
        EnsureVictimAnimations(Object.FindAnyObjectByType<PlayerController>());
        var director = Object.FindAnyObjectByType<BossCinematicDirector>();
        if (!director) throw new InvalidOperationException("Arena cinematic director missing.");
        director.fireballPrefab = Load<GameObject>("Assets/VFX/Prefabs/VFX_Boss_Fireball.prefab");
        EditorUtility.SetDirty(director);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Zenith grab bindings ready");
    }

    static Renderer Disc(Transform parent, string name, Material mat)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Quad);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = Vector3.up * .06f;
        obj.transform.localRotation = Quaternion.Euler(90, 0, 0);
        Object.DestroyImmediate(obj.GetComponent<Collider>());
        var r = obj.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.enabled = false;
        return r;
    }

    static Material ConfigureEmberParticleMaterial()
    {
        var mat = Mat("Embers", "Universal Render Pipeline/Particles/Unlit");
        mat.SetFloat("_Surface", 1);
        mat.SetFloat("_Blend", 2); // Additive glow
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.One);
        mat.SetFloat("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = 3050;
        mat.SetTexture("_BaseMap", Load<Texture2D>("Assets/UI/Art/FX_Ember_SoftDot.png"));
        mat.SetColor("_BaseColor", new Color(1.6f, 0.9f, 0.45f, 1f));
        return mat;
    }

    static ParticleSystem CreateEmberAura(Transform parent, Material mat)
    {
        var go = new GameObject("Mantle embers");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.up * 1.35f;
        go.transform.localRotation = Quaternion.Euler(-90, 0, 0);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.20f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.65f, 0.16f, 1f), new Color(1f, 0.22f, 0.04f, 1f));
        main.maxParticles = 120;

        var emission = ps.emission;
        emission.rateOverTime = 34f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.65f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.88f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.06f), 0.5f), new GradientColorKey(new Color(0.75f, 0.08f, 0.02f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.14f), new GradientAlphaKey(0.85f, 0.65f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f));

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.55f;
        noise.frequency = 1.4f;

        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mat;
        return ps;
    }

    static ParticleSystem CreateImpactBurst(Transform parent, Material mat)
    {
        var go = new GameObject("Impact embers");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.up * 0.45f;
        go.transform.localRotation = Quaternion.Euler(-90, 0, 0);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 8.0f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
        main.gravityModifier = 0.45f;
        main.maxParticles = 160;

        var emission = ps.emission;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.7f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.92f, 0.55f), 0f), new GradientColorKey(new Color(1f, 0.36f, 0.06f), 0.45f), new GradientColorKey(new Color(0.6f, 0.05f, 0.02f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.55f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1.1f, 1f, 0.1f));

        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mat;
        return ps;
    }

    static void MakePrefab()
    {
        var root = new GameObject("LavaBoss") { tag = "Enemy" };
        var c = root.AddComponent<LavaBossController>();
        var cc = root.GetComponent<CharacterController>();
        cc.height = 2.35f;
        cc.center = Vector3.up * 1.175f;
        cc.radius = .5f;
        cc.minMoveDistance = 0f;

        var model = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>("Assets/Characters/LavaBoss/RiggedBoss_WeightAdjusted.fbx"), root.transform);
        var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
        var rawBounds = skin.bounds;
        float scale = 2.35f / Mathf.Max(0.01f, rawBounds.size.y);
        model.transform.localScale *= scale;
        model.transform.localPosition = new Vector3(0f, -rawBounds.min.y * scale, 0f);

        c.animator = model.GetComponentInChildren<Animator>();
        c.animator.runtimeAnimatorController = AnimatorAsset();
        c.animator.applyRootMotion = false;
        c.crackEmissionMap = Load<Texture2D>(FX + "FX_LavaCrack_Noise.png");
        PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(c.animator);

        // Phase 2 chest firelight that casts warm molten light onto the arena floor & player
        var glowGo = new GameObject("Phase2 FireLight");
        glowGo.transform.SetParent(root.transform, false);
        glowGo.transform.localPosition = new Vector3(0f, 1.45f, 0.35f);
        var pLight = glowGo.AddComponent<Light>();
        pLight.type = LightType.Point;
        pLight.color = new Color(1f, 0.30f, 0.06f);
        pLight.range = 7.5f;
        pLight.intensity = 4.2f;
        pLight.enabled = false;
        c.phaseLight = pLight;

        c.effects = root.AddComponent<BossAoERingVFX>();
        var ring = Mat("Telegraph", "Zenith/Boss/AoETelegraph");
        ring.SetTexture("_RingTex", Load<Texture2D>(FX + "FX_LavaRing_Telegraph.png"));
        ring.SetTexture("_CrackTex", Load<Texture2D>(FX + "FX_LavaCrack_Noise.png"));
        var wave = Mat("Shockwave", "Zenith/Boss/LavaShockwave");
        wave.mainTexture = Load<Texture2D>(FX + "FX_MagmaShockwave.png");
        c.effects.ring = Disc(root.transform, "Eruption radius", ring);
        c.effects.wave = Disc(root.transform, "Shockwave", wave);

        var emberMat = ConfigureEmberParticleMaterial();
        c.embers = CreateEmberAura(root.transform, emberMat);
        c.effects.burstEmbers = CreateImpactBurst(root.transform, emberMat);

        c.slamEffect = InkEmberVfxSetup.Effect("Boss_LavaSlam");
        c.auraEffect = InkEmberVfxSetup.Effect("Boss_Phase2Aura");
        c.swingEffect = InkEmberVfxSetup.Effect("Boss_HeavySwingTrail");
        c.hitEffect = InkEmberVfxSetup.Effect("Combat_HitImpact");
        ZenithAudioSetup.WireBoss(c);
        PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        Object.DestroyImmediate(root);
    }

    static void Terrain()
    {
        var basaltTex = Load<Texture2D>(FX + "FX_BasaltFloor_Albedo.png");
        var floorGlowTex = Load<Texture2D>(FX + "FX_LavaFloor_Emission.png");

        var stone = Mat("Basalt", "Universal Render Pipeline/Lit");
        stone.SetTexture("_BaseMap", basaltTex);
        stone.SetTextureScale("_BaseMap", new Vector2(6, 2));
        stone.color = new Color(.22f, .18f, .19f);
        stone.SetFloat("_Smoothness", 0.18f);

        var crust = Mat("Lava crust", "Universal Render Pipeline/Lit");
        crust.SetTexture("_BaseMap", basaltTex);
        crust.SetTextureScale("_BaseMap", new Vector2(5, 5));
        crust.color = new Color(.22f, .19f, .20f);
        crust.SetFloat("_Smoothness", 0.26f);
        crust.EnableKeyword("_EMISSION");
        crust.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        crust.SetTexture("_EmissionMap", floorGlowTex);
        crust.SetTextureScale("_EmissionMap", new Vector2(5, 5));
        crust.SetColor("_EmissionColor", new Color(3.0f, 0.42f, 0.04f));

        var pillar = Mat("Cinder Pillar", "Universal Render Pipeline/Lit");
        pillar.SetTexture("_BaseMap", basaltTex);
        pillar.SetTextureScale("_BaseMap", new Vector2(1.5f, 4f));
        pillar.color = new Color(.22f, .18f, .19f);
        pillar.SetFloat("_Smoothness", 0.22f);
        pillar.EnableKeyword("_EMISSION");
        pillar.SetTexture("_EmissionMap", floorGlowTex);
        pillar.SetTextureScale("_EmissionMap", new Vector2(1.5f, 4f));
        pillar.SetColor("_EmissionColor", new Color(3.2f, 0.45f, 0.045f));

        var dojoMat = GameObject.Find("DojoMat");
        if (dojoMat) Object.DestroyImmediate(dojoMat);

        var framing = new SerializedObject(Camera.main.GetComponent<ThirdPersonCamera>());
        framing.FindProperty("pivotOffset").vector3Value = new Vector3(.95f, .68f, 0);
        framing.FindProperty("lockOnPivotOffset").vector3Value = new Vector3(1.25f, .75f, 0);
        framing.ApplyModifiedPropertiesWithoutUndo();

        var ground = GameObject.Find("Ground");
        if (ground)
        {
            ground.transform.localScale = new Vector3(26, 1, 26);
            ground.GetComponent<Renderer>().sharedMaterial = crust;
        }

        // Balanced volcanic key light + cool rim fill so Phase 1 dark obsidian armor & legs read clearly
        foreach (var l in Object.FindObjectsByType<Light>())
        {
            if (l.type == LightType.Directional)
            {
                l.color = new Color(1.0f, 0.84f, 0.72f);
                l.intensity = 1.32f;
            }
        }
        var rimGo = new GameObject("Arena Rim Light");
        var rim = rimGo.AddComponent<Light>();
        rim.type = LightType.Directional;
        rim.color = new Color(0.62f, 0.70f, 0.92f);
        rim.intensity = 0.55f;
        rim.shadows = LightShadows.None;
        rimGo.transform.rotation = Quaternion.Euler(28f, 155f, 0f);

        foreach (var r in Object.FindObjectsByType<MeshRenderer>())
        {
            var tr = r.transform;
            if (r.name.StartsWith("Wall_"))
            {
                tr.position = new Vector3(tr.position.x * 13 / 12, tr.position.y, tr.position.z * 13 / 12);
                tr.localScale = new Vector3(tr.localScale.x > 20 ? 26.6f : tr.localScale.x, tr.localScale.y, tr.localScale.z > 20 ? 26.6f : tr.localScale.z);
                r.sharedMaterial = stone;
            }
            if (!r.name.StartsWith("Pillar_")) continue;
            r.sharedMaterial = pillar;
            var light = new GameObject("Cinder glow").AddComponent<Light>();
            light.transform.SetParent(tr, false);
            light.transform.localPosition = new Vector3(0f, 0.4f, 0f);
            light.type = LightType.Point;
            light.color = new Color(1f, .28f, .05f);
            light.range = 15f;
            light.intensity = 7.5f;
        }

        // Ambient rising volcanic embers floating across the entire arena floor
        var arenaEmbers = new GameObject("Arena Ambient Embers");
        arenaEmbers.transform.position = new Vector3(0f, 0.25f, 0f);
        arenaEmbers.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        var aps = arenaEmbers.AddComponent<ParticleSystem>();
        var amain = aps.main;
        amain.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.0f);
        amain.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.25f);
        amain.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        amain.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.58f, 0.16f, 0.85f), new Color(1f, 0.22f, 0.05f, 0.85f));
        amain.maxParticles = 120;
        var aem = aps.emission; aem.rateOverTime = 22f;
        var ash = aps.shape; ash.shapeType = ParticleSystemShapeType.Box; ash.scale = new Vector3(20f, 20f, 0.5f);
        var anoise = aps.noise; anoise.enabled = true; anoise.strength = 0.4f; anoise.frequency = 0.6f;
        aps.GetComponent<ParticleSystemRenderer>().sharedMaterial = ConfigureEmberParticleMaterial();

        DressKayKitArena();
        // Broad, shadow-free bounce fill keeps charcoal props readable below the torch highlights.
        var bounce = new GameObject("Sanctuary bounce fill").AddComponent<Light>();
        bounce.transform.rotation = Quaternion.Euler(58, -35, 0);
        bounce.type = LightType.Directional;
        bounce.color = new Color(.85f, .82f, .76f);
        bounce.intensity = .85f;
        bounce.shadows = LightShadows.None;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.20f, .15f, .15f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(.08f, .04f, .04f);
        RenderSettings.fogDensity = .024f;
        Camera.main.clearFlags = CameraClearFlags.SolidColor;
        Camera.main.backgroundColor = RenderSettings.fogColor;
    }

    const string KayKit = "Assets/Boss/Environment/KayKit/";

    static void ConfigureKayKitImports()
    {
        foreach (var path in Directory.GetFiles(KayKit, "*.fbx"))
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.addCollider = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
        }
        var texture = (TextureImporter)AssetImporter.GetAtPath(KayKit + "dungeon_texture.png");
        texture.textureType = TextureImporterType.Default;
        texture.sRGBTexture = true;
        texture.mipmapEnabled = true;
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.maxTextureSize = 1024;
        texture.SaveAndReimport();
    }

    static Material KayKitMaterial(string name, Color color, float smoothness, float metallic = 0)
    {
        var mat = Mat(name, "Universal Render Pipeline/Lit");
        mat.SetTexture("_BaseMap", Load<Texture2D>(KayKit + "dungeon_texture.png"));
        mat.SetTextureScale("_BaseMap", Vector2.one);
        mat.color = color;
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        return mat;
    }

    static GameObject KayKitProp(Transform parent, string name, string model, Material mat, Vector3 position, float height, float yaw = 0)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, true);
        root.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(KayKit + model + ".fbx"), root.transform);
        var renderers = visual.GetComponentsInChildren<Renderer>();
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
            renderer.sharedMaterials = Enumerable.Repeat(mat, renderer.sharedMaterials.Length).ToArray();
        }
        visual.transform.localScale *= height / Mathf.Max(.001f, bounds.size.y);
        bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        visual.transform.position += new Vector3(position.x - bounds.center.x, position.y - bounds.min.y, position.z - bounds.center.z);
        return root;
    }

    static void DressKayKitArena()
    {
        var stone = KayKitMaterial("KayKit_VolcanicStone", new Color(.30f, .27f, .29f), .18f);
        var banner = KayKitMaterial("KayKit_CrimsonBanner", new Color(.58f, .22f, .20f), .14f);
        var iron = KayKitMaterial("KayKit_TorchIron", new Color(.26f, .24f, .27f), .35f, .45f);
        var dressing = new GameObject("KayKit Volcanic Sanctuary").transform;
        foreach (var renderer in Object.FindObjectsByType<MeshRenderer>())
            if (renderer.name.StartsWith("Pillar_")) Object.DestroyImmediate(renderer.gameObject);

        int index = 0;
        foreach (float x in new[] { -6.2f, 6.2f })
        foreach (float z in new[] { -6.2f, 6.2f })
        {
            var root = new GameObject("BossPillar_" + ++index);
            root.transform.SetParent(dressing);
            root.transform.position = new Vector3(x, 0, z);
            var intact = KayKitProp(root.transform, "Intact", "column", stone, root.transform.position, 3.8f);
            var collider = root.AddComponent<CapsuleCollider>();
            collider.center = Vector3.up * 1.9f;
            collider.radius = .62f;
            collider.height = 3.8f;
            var rubble = new GameObject("Rubble");
            rubble.transform.SetParent(root.transform, false);
            KayKitProp(rubble.transform, "Large rubble", "rubble_large", stone, root.transform.position, .62f, 22);
            KayKitProp(rubble.transform, "Half rubble", "rubble_half", stone, root.transform.position + new Vector3(.65f, 0, .35f), .36f, 117);
            rubble.SetActive(false);
            var pillar = root.AddComponent<BossDestructiblePillar>();
            pillar.intactVisual = intact;
            pillar.intactCollider = collider;
            pillar.brokenRubble = rubble;
            pillar.shatterVfx = InkEmberVfxSetup.Effect("Boss_LavaSlam");
        }
        index = 0;
        foreach (float x in new[] { -10.5f, 10.5f })
        foreach (float z in new[] { -10.5f, 10.5f })
        {
            KayKitProp(dressing, "Pillar_" + ++index, "pillar_decorated", stone, new Vector3(x, 0, z), 5.2f);
            KayKitProp(dressing, "Wall rubble " + index, "rubble_half", stone, new Vector3(x * .9f, 0, z * 1.1f), .48f, index * 71);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            KayKitProp(dressing, "Sanctuary decorated pillar " + side, "pillar_decorated", stone, new Vector3(side * 3.5f, 0, 11.6f), 5.8f);
            KayKitProp(dressing, "Crimson sanctuary banner " + side, "banner_red", banner, new Vector3(side * 1.65f, 1.9f, 12.0f), 2.5f, 180);
            KayKitProp(dressing, "Sanctuary rubble " + side, "rubble_large", stone, new Vector3(side * 7.8f, 0, 11.6f), .65f, side * 39);
        }
        var torchPositions = new[] {
            new Vector3(-12.4f, 1.8f, -8), new Vector3(-12.4f, 1.8f, 0), new Vector3(-12.4f, 1.8f, 8),
            new Vector3(12.4f, 1.8f, -8), new Vector3(12.4f, 1.8f, 0), new Vector3(12.4f, 1.8f, 8),
            new Vector3(-7, 1.8f, 12.3f), new Vector3(7, 1.8f, 12.3f) };
        for (int i = 0; i < torchPositions.Length; i++)
        {
            var position = torchPositions[i];
            var inward = -Vector3.ProjectOnPlane(position, Vector3.up).normalized;
            float yaw = Quaternion.LookRotation(inward).eulerAngles.y;
            var torch = KayKitProp(dressing, "Wall torch " + (i + 1), "torch_mounted", iron, position, 1.3f, yaw);
            var light = new GameObject("Warm flickering flame").AddComponent<Light>();
            light.transform.SetParent(torch.transform, true);
            light.transform.position = position + Vector3.up * 1.05f + inward * .18f;
            light.type = LightType.Point;
            light.color = new Color(1, .42f, .12f);
            light.range = 8.5f;
            light.intensity = 4.2f;
            light.shadows = LightShadows.None;
            light.gameObject.AddComponent<BossArenaTorch>();
            var flame = new GameObject("Small rising flame").AddComponent<ParticleSystem>();
            flame.transform.SetParent(light.transform, false);
            flame.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var main = flame.main;
            main.startLifetime = .7f; main.startSpeed = .6f;
            main.startSize = new ParticleSystem.MinMaxCurve(.12f, .24f);
            main.startColor = new Color(1, .58f, .18f, .8f); main.maxParticles = 20;
            var emission = flame.emission; emission.rateOverTime = 12;
            var shape = flame.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 12; shape.radius = .045f;
            var overLife = flame.colorOverLifetime; overLife.enabled = true;
            overLife.color = new Gradient { colorKeys = new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(.7f,.16f,.04f), 1) },
                alphaKeys = new[] { new GradientAlphaKey(1,0), new GradientAlphaKey(0,1) } };
            flame.GetComponent<ParticleSystemRenderer>().sharedMaterial = Load<Material>("Assets/VFX/Materials/Rising flame.mat");
        }
    }

    static void SetupPostProcessing()
    {
        var camData = Camera.main.GetUniversalAdditionalCameraData();
        camData.requiresColorOption = CameraOverrideOption.On;
        camData.renderPostProcessing = true;

        // Recreate cleanly and persist each VolumeComponent as a proper sub-asset (prevents fileID: 0 on reload!)
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath) != null)
        {
            AssetDatabase.DeleteAsset(VolumeProfilePath);
        }

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "LavaArenaVolumeProfile";
        AssetDatabase.CreateAsset(profile, VolumeProfilePath);

        var bloom = profile.Add<Bloom>(true);
        bloom.name = "Bloom";
        bloom.hideFlags = HideFlags.HideInHierarchy;
        bloom.threshold.Override(0.90f);
        bloom.intensity.Override(0.68f);
        bloom.scatter.Override(0.70f);
        bloom.tint.Override(new Color(1f, 0.90f, 0.80f));
        AssetDatabase.AddObjectToAsset(bloom, profile);

        var tone = profile.Add<Tonemapping>(true);
        tone.name = "Tonemapping";
        tone.hideFlags = HideFlags.HideInHierarchy;
        tone.mode.Override(TonemappingMode.ACES);
        AssetDatabase.AddObjectToAsset(tone, profile);

        var vig = profile.Add<Vignette>(true);
        vig.name = "Vignette";
        vig.hideFlags = HideFlags.HideInHierarchy;
        vig.intensity.Override(0.24f);
        vig.smoothness.Override(0.45f);
        vig.color.Override(new Color(0.05f, 0.01f, 0.01f));
        AssetDatabase.AddObjectToAsset(vig, profile);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        var volGo = new GameObject("LavaArena PostProcess Volume");
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 10;
        vol.sharedProfile = profile;
    }

    static RectTransform Rect(string name, Transform parent, Vector2 anchor, float x, float y, float w, float h)
    {
        var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = anchor;
        r.anchoredPosition = new Vector2(x, y);
        r.sizeDelta = new Vector2(w, h);
        return r;
    }

    static Image Image(RectTransform r, string path, bool fill = false)
    {
        var im = r.gameObject.AddComponent<Image>();
        im.raycastTarget = false;
        im.sprite = Load<Sprite>(path + ".png");
        if (fill) { im.type = UnityEngine.UI.Image.Type.Filled; im.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal; }
        else if (im.sprite.border != Vector4.zero) im.type = UnityEngine.UI.Image.Type.Sliced;
        return im;
    }

    static TextMeshProUGUI Label(RectTransform r, string key, int size, bool display = false)
    {
        var t = r.gameObject.AddComponent<TextMeshProUGUI>();
        t.raycastTarget = false;
        t.font = Load<TMP_FontAsset>("Assets/UI/Fonts/" + (display ? "BarlowCondensed-ExtraBold" : "BeVietnamPro-SemiBold") + " SDF.asset");
        t.fontSize = size;
        t.alignment = TextAlignmentOptions.Center;
        t.color = new Color32(239, 233, 221, 255);
        if (key != null) { r.gameObject.AddComponent<LocalizedTMPText>().key = key; t.text = LocalizationService.Get(key); }
        return t;
    }

    static readonly Vector2 Center = new(.5f, .5f);

    static void Hud(PlayerController player, PlayerHealth health, LavaBossController boss)
    {
        var canvas = new GameObject("Boss HUD", typeof(RectTransform)).AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -1;
        var scale = canvas.gameObject.AddComponent<CanvasScaler>();
        scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scale.referenceResolution = new Vector2(1920, 1080);
        scale.matchWidthOrHeight = .5f;
        canvas.gameObject.AddComponent<GraphicRaycaster>();

        var h = canvas.gameObject.AddComponent<BossHUDController>();
        h.player = player;
        h.health = health;
        h.boss = boss;

        var top = new Vector2(.5f, 1);
        var root = canvas.transform;
        Label(Rect("Name", root, top, 0, -44, 640, 56), "bossName", 44, true);
        Label(Rect("Title", root, top, 0, -84, 600, 28), "bossTitle", 18);
        Image(Rect("Emblem", root, top, -464, -114, 84, 84), Art + "UI_Boss_Emblem").preserveAspect = true;

        var frame = Rect("Boss vitality", root, top, 0, -124, 860, 50);
        Image(Rect("Border", frame, Center, 0, 0, 860, 50), Art + "UI_BossBar_Frame");
        // Sized cleanly inside the 14-deg slanted blade caps so fill never pokes past the corners
        h.trail = Image(Rect("Trail", frame, Center, 0, 0, 756, 22), Art + "UI_BossBar_DelayFill", true);
        h.hp = Image(Rect("HP", frame, Center, 0, 0, 756, 22), Art + "UI_BossBar_Fill", true);
        var threshold = Rect("Phase threshold", frame, Center, 0, 0, 9, 9);
        threshold.localRotation = Quaternion.Euler(0, 0, 45);
        var marker = threshold.gameObject.AddComponent<Image>();
        marker.color = new Color32(229, 169, 60, 255);
        marker.raycastTarget = false;

        Image(Rect("Structure frame", root, top, 0, -168, 640, 24), Art + "UI_BossStruct_Frame");
        h.structure = Image(Rect("Structure", root, top, 0, -168, 594, 12), Art + "UI_BossStruct_Fill", true);
        h.banner = Label(Rect("Alert", root, top, 0, -242, 1400, 82), null, 42, true);
        h.banner.color = new Color32(255, 224, 150, 255);

        var lower = Rect("Player vitality", root, Vector2.zero, 246, 82, 408, 86);
        Image(lower, Art + "UI_PlayerHUD_Frame");
        h.playerHP = Image(Rect("Life", lower, Center, 0, 10, 324, 22), Art + "UI_BossBar_Fill", true);
        h.playerStructure = Image(Rect("Posture", lower, Center, 0, -16, 324, 11), Art + "UI_BossStruct_Fill", true);

        // Fullscreen outcome dimmer + beveled modal matching Ink & Ember UI Bible
        var o = canvas.gameObject.AddComponent<BossOutcomeOverlay>();
        o.health = health;
        o.boss = boss;
        var backdrop = Rect("OutcomeBackdrop", root, Center, 0, 0, 0, 0);
        backdrop.anchorMin = Vector2.zero;
        backdrop.anchorMax = Vector2.one;
        backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
        var dim = backdrop.gameObject.AddComponent<Image>();
        dim.color = new Color32(8, 7, 10, 195);
        dim.raycastTarget = true;
        o.panel = backdrop.gameObject.AddComponent<CanvasGroup>();

        var panel = Rect("Outcome", backdrop, Center, 0, 0, 770, 420);
        Image(panel, "Assets/UI/Art/UI_Panel_BevelFrame");
        Image(Rect("Seal", panel, Center, 0, 114, 92, 92), Art + "UI_Boss_Emblem").preserveAspect = true;
        o.title = Label(Rect("Outcome title", panel, Center, 0, 24, 680, 86), null, 60, true);
        o.title.characterSpacing = 6;
        var div = Image(Rect("Divider", panel, Center, 0, -32, 360, 12), "Assets/UI/Art/UI_Brush_Divider");
        div.color = new Color32(229, 169, 60, 255);

        Button Action(string key, int x)
        {
            var r = Rect(key, panel, Center, x, -112, 295, 65);
            var img = Image(r, "Assets/UI/Art/UI_Button_SkewFrame");
            img.raycastTarget = true;
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cols = b.colors;
            cols.highlightedColor = new Color(1.16f, 1.02f, 0.88f, 1f);
            cols.pressedColor = new Color(0.88f, 0.68f, 0.52f, 1f);
            b.colors = cols;
            Label(Rect("Text", r, Center, 0, 0, 272, 61), key, 22);
            return b;
        }
        o.retry = Action("bossRetry", -158);
        o.menu = Action("menu", 158);
        backdrop.gameObject.SetActive(false);
    }
}
