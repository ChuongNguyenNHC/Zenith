using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class ZenithAudioSetup
{
    const string Root = "Assets/Audio/";
    public const string UIBankPath = Root + "UI/ZenithUIAudioBank.asset";
    public const string CombatBankPath = Root + "Combat/ZenithCombatAudioBank.asset";
    public const string BossBankPath = Root + "Bosses/LavaBoss/ZenithLavaBossAudioBank.asset";

    [MenuItem("Zenith/Setup Audio System")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var previous = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            AssetDatabase.Refresh();
            ConfigureImporters();
            EnsureBanks();
            AssetDatabase.SaveAssets();
            RemoveLegacyClips();
            const string pausePath = "Assets/UI/Prefabs/PauseMenu.prefab";
            var pause = PrefabUtility.LoadPrefabContents(pausePath);
            try
            {
                foreach (var hook in pause.GetComponentsInChildren<UIAudioHooks>(true)) WireUI(hook);
                PrefabUtility.SaveAsPrefabAsset(pause, pausePath);
            }
            finally { PrefabUtility.UnloadPrefabContents(pause); }
            const string bossPath = "Assets/Prefabs/Enemies/LavaBoss.prefab";
            var bossRoot = PrefabUtility.LoadPrefabContents(bossPath);
            try
            {
                WireBoss(bossRoot.GetComponent<LavaBossController>());
                PrefabUtility.SaveAsPrefabAsset(bossRoot, bossPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(bossRoot); }
            foreach (var path in new[] { "Assets/ZenithUnity.unity", "Assets/Scenes/MainMenu.unity", "Assets/Scenes/Stage1_MountainForest.unity", "Assets/Scenes/LavaBossArena.unity" })
            {
                if (!File.Exists(path)) continue;
                var scene = EditorSceneManager.OpenScene(path);
                foreach (var hook in Object.FindObjectsByType<UIAudioHooks>(FindObjectsInactive.Include))
                    WireUI(hook, path.EndsWith("MainMenu.unity") && !hook.GetComponent<PauseMenuController>());
                foreach (var player in Object.FindObjectsByType<PlayerController>()) WirePlayer(player);
                foreach (var enemy in Object.FindObjectsByType<SparringEnemy>()) WireSparring(enemy);
                foreach (var boss in Object.FindObjectsByType<LavaBossController>())
                {
                    WireBoss(boss);
                    WireArenaMusic(boss);
                }
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Zenith audio system ready");
        }
        finally { if (!Application.isBatchMode) EditorSceneManager.RestoreSceneManagerSetup(previous); }
    }

    // CI runs the same menu utilities in a single Editor lifecycle.
    public static void RunAll()
    {
        Run();
        MainMenuSceneSetup.Run();
        LavaBossArenaSetup.Run();
    }

    static void ConfigureImporters()
    {
        foreach (var path in Directory.GetFiles(Root, "*", SearchOption.AllDirectories))
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension != ".mp3" && extension != ".ogg") continue;
            string assetPath = path.Replace('\\', '/');
            var importer = (AudioImporter)AssetImporter.GetAtPath(assetPath);
            bool streaming = assetPath.StartsWith(Root + "BGM/", StringComparison.Ordinal) ||
                assetPath.EndsWith("/Boss_LavaAmbient.mp3", StringComparison.Ordinal);
            float quality = streaming ? .70f : extension == ".mp3" ? .78f : .75f;
            var settings = importer.defaultSampleSettings;
            bool mono = !streaming && !assetPath.Contains("/UI/");
            if (settings.loadType == (streaming ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad) &&
                settings.compressionFormat == AudioCompressionFormat.Vorbis &&
                Mathf.Abs(settings.quality - quality) < .0001f &&
                settings.preloadAudioData == !streaming && importer.forceToMono == mono && importer.loadInBackground == streaming)
                continue;
            settings.loadType = streaming ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = quality;
            settings.preloadAudioData = !streaming;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = mono;
            importer.loadInBackground = streaming;
            importer.SaveAndReimport();
        }
    }

    static void RemoveLegacyClips()
    {
        // Rewire and save the banks first, then delete only the explicitly replaced assets through Unity.
        string[] combat = { "Combat_Block_01", "Combat_Block_02", "Combat_CritCounter", "Combat_Dodge_01", "Combat_Dodge_02",
            "Combat_GuardBreak", "Combat_HitHeavy", "Combat_HitLight_01", "Combat_HitLight_02", "Combat_Parry_01", "Combat_Parry_02", "Combat_Swing_01", "Combat_Swing_02" };
        string[] boss = { "Boss_Slam", "Boss_PillarShatter_01", "Boss_PillarShatter_02", "Boss_PhaseAwaken_Clang", "Boss_PlayerHit" };
        foreach (string name in combat) DeleteReplacedClip(Root + "Combat/" + name + ".ogg");
        foreach (string name in boss) DeleteReplacedClip(Root + "Bosses/LavaBoss/" + name + ".ogg");
    }

    static void DeleteReplacedClip(string path)
    {
        if (File.Exists(path) && !AssetDatabase.DeleteAsset(path)) throw new IOException("Could not remove replaced clip: " + path);
    }

    static T Load<T>(string path) where T : Object =>
        AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);

    static T Bank<T>(string path) where T : ScriptableObject
    {
        var bank = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!bank) { bank = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(bank, path); }
        EditorUtility.SetDirty(bank);
        return bank;
    }

    static AudioClip UI(string name) => Load<AudioClip>(Root + "UI/" + name + ".ogg");
    static AudioClip Combat(string name) => Load<AudioClip>(Root + "Combat/" + name + ".mp3");
    static AudioClip Boss(string name) => Load<AudioClip>(Root + "Bosses/LavaBoss/" + name + (name.StartsWith("Boss_Footstep_") ? ".ogg" : ".mp3"));

    public static void EnsureBanks()
    {
        var ui = Bank<UIAudioBank>(UIBankPath);
        ui.hover = UI("UI_Hover"); ui.click = UI("UI_Click"); ui.confirm = UI("UI_Confirm"); ui.back = UI("UI_Back");
        ui.tabSwitch = UI("UI_Click"); ui.rebindStart = UI("UI_ToggleOn"); ui.sliderTick = ui.hover; ui.rebindComplete = ui.confirm;
        ui.pauseOpen = UI("UI_PauseOpen"); ui.pauseClose = UI("UI_PauseOpen"); ui.error = UI("UI_Error");
        ui.equip = UI("UI_ToggleOn"); ui.unequip = UI("UI_ToggleOff");
        ui.itemPickup = Combat("PickupSound");

        var combat = Bank<CombatAudioBank>(CombatBankPath);
        combat.lightHits = new[] { Combat("Combat_HitLight") };
        combat.heavyHits = new[] { Combat("Combat_HitHeavy") };
        combat.critCounters = new[] { Combat("Combat_CritCounter") };
        combat.parryClangs = new[] { Combat("Combat_Parry") };
        combat.blocks = new[] { Combat("Combat_Block") };
        combat.guardBreak = Combat("Combat_GuardBreak");
        combat.dodges = new[] { Combat("Combat_Dodge") };
        combat.swings = new[] { Combat("Combat_Swing") };
        combat.playerHurt = Combat("Combat_HitHeavy");
        combat.runFootstepLoop = Combat("spinopel-running-on-dirt-road-345729");

        var boss = Bank<LavaBossAudioBank>(BossBankPath);
        boss.swings = combat.swings;
        boss.slamImpact = boss.aoeExplode = Boss("Boss_LavaSlam");
        boss.aoeCharge = boss.phaseTwoAwaken = boss.defeat = Boss("Boss_Phase2Roar");
        boss.pillarShatter = new[] { Boss("Boss_PillarShatter") };
        boss.footsteps = new[] { Boss("Boss_Footstep_01"), Boss("Boss_Footstep_02") };
        boss.structureBreak = combat.guardBreak;
        boss.lavaAmbient = Boss("Boss_LavaAmbient");
    }

    static T Component<T>(GameObject root) where T : Component
    {
        var component = root.GetComponent<T>();
        return component ? component : root.AddComponent<T>();
    }

    public static void WireUI(UIAudioHooks hook, bool menuMusic = false)
    {
        hook.bank = Load<UIAudioBank>(UIBankPath);
        var source = Component<AudioSource>(hook.gameObject);
        source.playOnAwake = false; source.spatialBlend = 0;
        if (menuMusic)
        {
            var child = hook.transform.Find("Menu music");
            if (!child) { child = new GameObject("Menu music").transform; child.SetParent(hook.transform, false); }
            hook.music = Component<AudioSource>(child.gameObject);
            hook.music.clip = Load<AudioClip>(Root + "BGM/BGM_MainMenu.mp3");
            hook.music.loop = true; hook.music.playOnAwake = false; hook.music.spatialBlend = 0; hook.music.volume = 0;
            EditorUtility.SetDirty(hook.music);
        }
        EditorUtility.SetDirty(hook);
        if (PrefabUtility.IsPartOfPrefabInstance(hook)) PrefabUtility.RecordPrefabInstancePropertyModifications(hook);
    }

    public static void WirePlayer(PlayerController player)
    {
        var audio = Component<CombatAudioController>(player.gameObject);
        audio.bank = Load<CombatAudioBank>(CombatBankPath);
        EditorUtility.SetDirty(audio);
    }

    public static void WireSparring(SparringEnemy enemy)
    {
        var audio = Component<CombatAudioController>(enemy.gameObject);
        audio.bank = Load<CombatAudioBank>(CombatBankPath);
        EditorUtility.SetDirty(audio);
    }

    public static void WireBoss(LavaBossController boss)
    {
        var audio = Component<BossAudioController>(boss.gameObject);
        audio.bank = Load<LavaBossAudioBank>(BossBankPath);
        audio.boss = boss;
        audio.hooks = boss.GetComponent<BossAudioHooks>();
        EditorUtility.SetDirty(audio);
        if (PrefabUtility.IsPartOfPrefabInstance(audio)) PrefabUtility.RecordPrefabInstancePropertyModifications(audio);
    }

    public static void WireArenaMusic(LavaBossController boss)
    {
        var music = Object.FindAnyObjectByType<BossMusicController>();
        if (!music) music = new GameObject("Boss Music").AddComponent<BossMusicController>();
        music.boss = boss;
        music.playerHealth = Object.FindAnyObjectByType<PlayerHealth>();
        music.phase1Source = MusicSource(music.transform, "Phase 1", "BGM_Boss_Phase1");
        music.phase2Source = MusicSource(music.transform, "Phase 2", "BGM_Boss_Phase2");
        music.ambientSource = LoopSource(music.transform, "Volcanic ambience", Root + "Bosses/LavaBoss/Boss_LavaAmbient.mp3");
        EditorUtility.SetDirty(music);
    }

    static AudioSource MusicSource(Transform parent, string name, string clip)
        => LoopSource(parent, name, Root + "BGM/" + clip + ".mp3");

    static AudioSource LoopSource(Transform parent, string name, string clipPath)
    {
        var child = parent.Find(name);
        if (!child) { child = new GameObject(name).transform; child.SetParent(parent, false); }
        var source = Component<AudioSource>(child.gameObject);
        source.clip = Load<AudioClip>(clipPath);
        source.loop = true; source.playOnAwake = false; source.spatialBlend = 0; source.volume = 0;
        EditorUtility.SetDirty(source);
        return source;
    }
}
