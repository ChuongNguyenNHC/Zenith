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
            foreach (var path in new[] { "Assets/ZenithUnity.unity", "Assets/Scenes/MainMenu.unity", "Assets/Scenes/LavaBossArena.unity" })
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
            bool music = extension == ".mp3";
            var settings = importer.defaultSampleSettings;
            bool mono = !music && !assetPath.Contains("/UI/");
            if (settings.loadType == (music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad) &&
                settings.compressionFormat == AudioCompressionFormat.Vorbis &&
                Mathf.Abs(settings.quality - (music ? .70f : .75f)) < .0001f &&
                settings.preloadAudioData == !music && importer.forceToMono == mono && importer.loadInBackground == music)
                continue;
            settings.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = music ? .70f : .75f;
            settings.preloadAudioData = !music;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = mono;
            importer.loadInBackground = music;
            importer.SaveAndReimport();
        }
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
    static AudioClip Combat(string name) => Load<AudioClip>(Root + "Combat/" + name + ".ogg");
    static AudioClip Boss(string name) => Load<AudioClip>(Root + "Bosses/LavaBoss/" + name + ".ogg");

    public static void EnsureBanks()
    {
        var ui = Bank<UIAudioBank>(UIBankPath);
        ui.hover = UI("UI_Hover"); ui.click = UI("UI_Click"); ui.confirm = UI("UI_Confirm"); ui.back = UI("UI_Back");
        ui.tabSwitch = ui.rebindStart = UI("UI_ToggleOn"); ui.sliderTick = ui.hover; ui.rebindComplete = ui.confirm;
        ui.pauseOpen = UI("UI_PauseOpen"); ui.pauseClose = UI("UI_PauseClose"); ui.error = UI("UI_Error");

        var combat = Bank<CombatAudioBank>(CombatBankPath);
        combat.lightHits = new[] { Combat("Combat_HitLight_01"), Combat("Combat_HitLight_02") };
        combat.heavyHits = new[] { Combat("Combat_HitHeavy") };
        combat.critCounters = new[] { Combat("Combat_CritCounter") };
        combat.parryClangs = new[] { Combat("Combat_Parry_01"), Combat("Combat_Parry_02") };
        combat.blocks = new[] { Combat("Combat_Block_01"), Combat("Combat_Block_02") };
        combat.guardBreak = Combat("Combat_GuardBreak");
        combat.dodges = new[] { Combat("Combat_Dodge_01"), Combat("Combat_Dodge_02") };
        combat.swings = new[] { Combat("Combat_Swing_01"), Combat("Combat_Swing_02") };
        combat.playerHurt = Boss("Boss_PlayerHit");

        var boss = Bank<LavaBossAudioBank>(BossBankPath);
        boss.swings = combat.swings;
        boss.slamImpact = boss.aoeExplode = Boss("Boss_Slam");
        boss.aoeCharge = boss.phaseTwoAwaken = boss.defeat = Boss("Boss_PhaseAwaken_Clang");
        boss.pillarShatter = new[] { Boss("Boss_PillarShatter_01"), Boss("Boss_PillarShatter_02") };
        boss.footsteps = new[] { Boss("Boss_Footstep_01"), Boss("Boss_Footstep_02") };
        boss.structureBreak = combat.guardBreak;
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
        EditorUtility.SetDirty(music);
    }

    static AudioSource MusicSource(Transform parent, string name, string clip)
    {
        var child = parent.Find(name);
        if (!child) { child = new GameObject(name).transform; child.SetParent(parent, false); }
        var source = Component<AudioSource>(child.gameObject);
        source.clip = Load<AudioClip>(Root + "BGM/" + clip + ".mp3");
        source.loop = true; source.playOnAwake = false; source.spatialBlend = 0; source.volume = 0;
        EditorUtility.SetDirty(source);
        return source;
    }
}
