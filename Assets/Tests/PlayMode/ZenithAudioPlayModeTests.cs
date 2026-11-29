using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class ZenithAudioPlayModeTests
{
    string previousSettingsJson;
    GameSettingsData previousSettings;
    string previousSavePath;
    float previousScale, previousListenerVolume;

    [SetUp]
    public void PreserveSettings()
    {
        previousSettings = GameSettingsService.Data;
        previousSettingsJson = previousSettings != null ? JsonUtility.ToJson(previousSettings) : null;
#if UNITY_EDITOR
        previousSavePath = GameSettingsService.EditorTestSavePath;
        GameSettingsService.EditorTestSavePath = System.IO.Path.Combine(Application.temporaryCachePath, "zenith-audio-tests-no-save.json");
#endif
        previousScale = Time.timeScale;
        previousListenerVolume = AudioListener.volume;
        Time.timeScale = 1;
        if (GameSettingsService.Data == null) GameSettingsService.Initialize();
        GameSettingsService.Data.bgmVolume = .6f;
        GameSettingsService.Data.sfxVolume = .7f;
        GameSettingsService.Data.masterVolume = .85f;
        GameSettingsService.Apply();
    }

    [TearDown]
    public void RestoreSettings()
    {
        if (PauseMenuController.IsPaused) PauseMenuController.Instance.Resume();
        SetSettings(previousSettings);
        if (previousSettings != null)
        {
            JsonUtility.FromJsonOverwrite(previousSettingsJson, previousSettings);
            GameSettingsService.Apply();
        }
#if UNITY_EDITOR
        GameSettingsService.EditorTestSavePath = previousSavePath;
#endif
        AudioListener.volume = previousListenerVolume;
        Time.timeScale = previousScale;
    }

    static void SetSettings(GameSettingsData data)
    {
        typeof(GameSettingsService).GetProperty(nameof(GameSettingsService.Data), BindingFlags.Static | BindingFlags.Public)
            .SetValue(null, data);
    }

    static IEnumerator Until(Func<bool> condition, string message, float timeout = 8)
    {
        float deadline = Time.realtimeSinceStartup + timeout;
        while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsTrue(condition(), message);
    }

    static IEnumerator Load(string scene)
    {
        Time.timeScale = 1;
        yield return SceneManager.LoadSceneAsync(scene);
        yield return null;
        Object.FindAnyObjectByType<BossCinematicDirector>()?.BypassForCombatTests();
    }

    static void AssertBank(ScriptableObject bank)
    {
        Assert.IsNotNull(bank);
        foreach (var field in bank.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
        {
            if (field.FieldType == typeof(AudioClip)) AssertClip((AudioClip)field.GetValue(bank), field.Name);
            else if (field.FieldType == typeof(AudioClip[]))
            {
                var clips = (AudioClip[])field.GetValue(bank);
                Assert.IsNotNull(clips, field.Name);
                Assert.IsNotEmpty(clips, field.Name);
                foreach (var clip in clips) AssertClip(clip, field.Name);
            }
        }
    }

    static void AssertClip(AudioClip clip, string label)
    {
        Assert.IsNotNull(clip, label);
        Assert.Greater(clip.length, 0, label);
    }

    static void AssertPlaying(AudioSource[] sources, AudioClip clip, string message)
    {
        Assert.IsNotNull(clip, message);
        Assert.IsTrue(sources.Any(source => source && source.clip == clip && source.isPlaying), message);
    }

    static void AssertAnyPlaying(AudioSource[] sources, AudioClip[] clips, string message)
    {
        Assert.IsTrue(sources.Any(source => source && source.isPlaying && clips.Contains(source.clip)), message);
    }

#if UNITY_EDITOR
    [Test]
    public void AudioBanksAndImportSettingsMatchTheStudioLayout()
    {
        AssertBank(UnityEditor.AssetDatabase.LoadAssetAtPath<UIAudioBank>("Assets/Audio/UI/ZenithUIAudioBank.asset"));
        AssertBank(UnityEditor.AssetDatabase.LoadAssetAtPath<CombatAudioBank>("Assets/Audio/Combat/ZenithCombatAudioBank.asset"));
        AssertBank(UnityEditor.AssetDatabase.LoadAssetAtPath<LavaBossAudioBank>("Assets/Audio/Bosses/LavaBoss/ZenithLavaBossAudioBank.asset"));
        var guids = UnityEditor.AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" });
        Assert.AreEqual(32, guids.Length, "Only the three staged tracks and 29 staged short clips are imported.");
        foreach (var guid in guids)
        {
            var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            var importer = (UnityEditor.AudioImporter)UnityEditor.AssetImporter.GetAtPath(path);
            var settings = importer.defaultSampleSettings;
            bool bgm = path.StartsWith("Assets/Audio/BGM/", StringComparison.Ordinal);
            Assert.AreEqual(bgm ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad, settings.loadType, path);
            Assert.AreEqual(AudioCompressionFormat.Vorbis, settings.compressionFormat, path);
            Assert.AreEqual(bgm ? .70f : .75f, settings.quality, .001f, path);
            if (bgm) Assert.IsFalse(importer.forceToMono, path);
        }
    }
#endif

    [UnityTest]
    public IEnumerator MainMenuMusicAndUICuesPlayAndRespectLiveSettings()
    {
        yield return Load("MainMenu");
        var hooks = Object.FindObjectsByType<UIAudioHooks>().FirstOrDefault(candidate => candidate.music);
        Assert.IsNotNull(hooks);
        AssertBank(hooks.bank);
        Assert.AreEqual("BGM_MainMenu", hooks.music.clip.name);
        Assert.IsTrue(hooks.music.loop);
        yield return Until(() => hooks.music.isPlaying, "Main menu music must actually start.");
        Assert.AreEqual(GameSettingsService.Data.bgmVolume, hooks.music.volume, .01f);
        float musicTime = hooks.music.time;
        yield return new WaitForSecondsRealtime(.12f);
        Assert.Greater(hooks.music.time, musicTime, "The audio clock must advance, not merely have an assigned clip.");

        foreach (var sound in new[] { UISound.Click, UISound.Hover, UISound.Confirm, UISound.Back })
        {
            int before = hooks.PlaybackCount;
            UIAudioHooks.Play(sound);
            Assert.AreEqual(before + 1, hooks.PlaybackCount);
            Assert.AreEqual(hooks.bank.Clip(sound), hooks.LastClip);
            Assert.IsTrue(hooks.LastSource.isPlaying, sound.ToString());
            Assert.AreEqual(0, hooks.LastSource.spatialBlend);
            if (sound == UISound.Hover) Assert.That(hooks.LastSource.pitch, Is.InRange(.96f, 1.04f));
        }
        GameSettingsService.Data.bgmVolume = .23f;
        GameSettingsService.Data.sfxVolume = 0;
        GameSettingsService.Data.masterVolume = .41f;
        GameSettingsService.Apply();
        yield return null;
        Assert.AreEqual(.23f, hooks.music.volume, .01f);
        Assert.AreEqual(.41f, AudioListener.volume, .001f);
        foreach (var source in hooks.Voices) if (source) Assert.AreEqual(0, source.volume, .001f);

        var settings = GameSettingsService.Data;
        try
        {
            SetSettings(null);
            UIAudioHooks.Play(UISound.Click);
            Assert.IsNotNull(hooks.LastClip, "An early UI cue remains safe before settings initialization.");
        }
        finally { SetSettings(settings); GameSettingsService.Apply(); }
    }

    [UnityTest]
    public IEnumerator PauseOpenAndCloseAudioWorksInBothGameplayScenes()
    {
        foreach (var scene in new[] { "ZenithUnity", "LavaBossArena" })
        {
            yield return Load(scene);
            var pause = PauseMenuController.Instance;
            Assert.IsNotNull(pause, scene);
            var hooks = pause.GetComponent<UIAudioHooks>();
            Assert.IsNotNull(hooks);
            AssertBank(hooks.bank);
            int before = hooks.PlaybackCount;
            pause.Pause();
            Assert.IsTrue(PauseMenuController.IsPaused);
            Assert.AreEqual(before + 1, hooks.PlaybackCount);
            Assert.AreEqual(hooks.bank.pauseOpen, hooks.LastClip);
            Assert.IsTrue(hooks.LastSource.isPlaying, "Opening pause must remain audible at timeScale zero.");
            pause.Pause();
            Assert.AreEqual(before + 1, hooks.PlaybackCount, "Repeated Pause is idempotent.");
            pause.Resume();
            Assert.AreEqual(hooks.bank.pauseClose, hooks.LastClip);
            Assert.IsTrue(hooks.LastSource.isPlaying);
            pause.Resume();
            Assert.AreEqual(before + 2, hooks.PlaybackCount);
        }
    }

    [UnityTest]
    public IEnumerator SharedCombatAudioIsWiredToTheTeamGameplayPlayer()
    {
        yield return Load("ZenithUnity");
        var player = Object.FindAnyObjectByType<PlayerController>();
        var sound = player.GetComponent<CombatAudioController>();
        Assert.IsNotNull(sound);
        AssertBank(sound.bank);
        player.SetTestInputs(Vector2.zero, false, false);
        int before = sound.PlaybackCount;
        player.TriggerLightAttack();
        Assert.Greater(sound.PlaybackCount, before);
        AssertAnyPlaying(sound.Sources, sound.bank.swings, "An actual player swing must emit shared combat audio.");
        var sparring = Object.FindAnyObjectByType<SparringEnemy>();
        Assert.IsNotNull(sparring);
        var enemySound = sparring.GetComponent<CombatAudioController>();
        Assert.IsNotNull(enemySound);
        sparring.TakeHit(Vector3.forward, 0);
        AssertAnyPlaying(enemySound.Sources, enemySound.bank.lightHits, "An external sparring hit emits the shared light impact.");
        var settings = GameSettingsService.Data;
        try
        {
            SetSettings(null);
            sound.PlayHeavyHit();
            AssertAnyPlaying(sound.Sources, sound.bank.heavyHits, "Combat audio remains safe before settings initialization.");
        }
        finally { SetSettings(settings); GameSettingsService.Apply(); }
    }

    [UnityTest]
    public IEnumerator PlayerDefenseCriticalCounterDodgeAndHurtDriveTheirAudio()
    {
        yield return Load("LavaBossArena");
        var boss = Object.FindAnyObjectByType<LavaBossController>();
        var player = Object.FindAnyObjectByType<PlayerController>();
        var sound = player.GetComponent<CombatAudioController>();
        Assert.IsNotNull(sound);
        AssertBank(sound.bank);
        boss.enabled = false;
        var controller = boss.GetComponent<CharacterController>();
        controller.enabled = false;
        var direction = Quaternion.AngleAxis(26, Vector3.up) * player.transform.forward;
        var position = player.transform.position + direction * 1.55f;
        position.y = .02f;
        boss.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-direction));
        controller.enabled = true;
        Physics.SyncTransforms();

        player.SetTestInputs(Vector2.zero, false, true);
        int before = sound.PlaybackCount;
        player.ReceiveEnemyAttack(boss.transform, 0, null, AttackHeight.HighMid, 0);
        Assert.Greater(sound.PlaybackCount, before);
        AssertAnyPlaying(sound.Sources, sound.bank.parryClangs, "Perfect parry must emit a clang.");
        player.SetTestInputs(Vector2.zero, false, false);
        player.TriggerLightAttack();
        yield return Until(() => boss.HP < 1000, "The critical melee hit must land.");
        AssertAnyPlaying(sound.Sources, sound.bank.critCounters, "The consumed counter reward must emit its critical layer.");
        AssertAnyPlaying(sound.Sources, sound.bank.heavyHits, "Critical audio also carries a heavy impact layer.");
        Assert.IsFalse(player.HasCritCounterBuff);
        yield return Until(() => !player.IsAttacking, "The player must recover before the dodge.");
        player.TriggerDodge();
        AssertAnyPlaying(sound.Sources, sound.bank.dodges, "Dodge input must emit the shared dodge cue.");
        yield return Until(() => !player.IsInvulnerable && !player.IsDodging, "Dodge immunity must finish before testing hurt.");
        player.ReceiveEnemyAttack(boss.transform, 0, null, AttackHeight.HighMid, 2);
        AssertPlaying(sound.Sources, sound.bank.playerHurt, "An unblocked incoming hit must emit hurt audio.");
        GameSettingsService.Data.sfxVolume = 0;
        yield return null;
        foreach (var source in sound.Sources) if (source) Assert.AreEqual(0, source.volume, .001f);
    }

    [UnityTest]
    public IEnumerator BossSlamAndPillarShatterPlayTheirAssignedLayers()
    {
        yield return Load("LavaBossArena");
        var boss = Object.FindAnyObjectByType<LavaBossController>();
        var sound = boss.GetComponent<BossAudioController>();
        Assert.IsNotNull(sound);
        AssertBank(sound.bank);
        int before = sound.PlaybackCount;
        boss.ForceMove(LavaBossController.Move.Slam);
        yield return Until(() => sound.Sources.Any(source => source && source.isPlaying && source.clip == sound.bank.slamImpact),
            "The boss slam event must actually start its impact clip.");
        Assert.Greater(sound.PlaybackCount, before);
        var pillar = Object.FindObjectsByType<BossDestructiblePillar>().First();
        Assert.IsTrue(pillar.TryShatter(Vector3.forward));
        AssertAnyPlaying(sound.Sources, sound.bank.pillarShatter, "Pillar destruction must emit one of its stone layers.");
        AssertPlaying(sound.Sources, sound.bank.slamImpact, "Pillar destruction layers the deep boss impact.");
        int after = sound.PlaybackCount;
        Assert.IsFalse(pillar.TryShatter(Vector3.forward));
        Assert.AreEqual(after, sound.PlaybackCount, "An already broken pillar must not replay its crash.");
        GameSettingsService.Data.sfxVolume = 0;
        yield return null;
        foreach (var source in sound.Sources) if (source) Assert.AreEqual(0, source.volume, .001f);
    }

    [UnityTest]
    public IEnumerator BossMusicCrossfadesOnlyOnDetonationAndDucksAcrossPauseAndVictory()
    {
        yield return Load("LavaBossArena");
        var boss = Object.FindAnyObjectByType<LavaBossController>();
        var music = Object.FindAnyObjectByType<BossMusicController>();
        Assert.IsNotNull(music);
        Assert.AreEqual("BGM_Boss_Phase1", music.phase1Source.clip.name);
        Assert.AreEqual("BGM_Boss_Phase2", music.phase2Source.clip.name);
        Assert.IsTrue(music.phase1Source.loop && music.phase2Source.loop);
        boss.ForceMove(LavaBossController.Move.Haymaker);
        boss.OpenCounterPunishWindow(30);
        yield return Until(() => music.phase1Source.isPlaying && music.phase1Source.volume > .59f, "Phase 1 BGM must fade in.");
        float audioTime = music.phase1Source.time;
        yield return new WaitForSecondsRealtime(.12f);
        Assert.Greater(music.phase1Source.time, audioTime, "The streaming music clock must advance.");
        GameSettingsService.Data.bgmVolume = .27f;
        GameSettingsService.Data.masterVolume = .43f;
        GameSettingsService.Apply();
        yield return null;
        Assert.AreEqual(.27f, music.phase1Source.volume, .01f);
        Assert.AreEqual(.43f, AudioListener.volume, .001f);
        boss.TakeCombatHit(Vector3.forward, 0, 500, 0, true, false);
        Assert.AreEqual(LavaBossController.Mode.Awakening, boss.State);
        yield return new WaitForSecondsRealtime(.1f);
        Assert.IsFalse(music.PhaseTwoStarted, "The HP threshold must not prematurely switch the soundtrack.");
        boss.CompletePhaseTwoAwakening();
        Assert.IsTrue(music.PhaseTwoStarted);
        Time.timeScale = 0;
        yield return Until(() => music.PhaseTwoBlend > .1f, "The crossfade must advance on unscaled time.");
        Assert.Greater(music.phase1Source.volume, 0, "The tracks overlap during the transition.");
        Assert.Greater(music.phase2Source.volume, 0);
        yield return new WaitForSecondsRealtime(1.3f);
        Assert.AreEqual(0, music.phase1Source.volume, .01f);
        Assert.AreEqual(.27f, music.phase2Source.volume, .01f);
        Assert.IsTrue(music.phase2Source.isPlaying);
        Time.timeScale = 1;
        PauseMenuController.Instance.Pause();
        yield return Until(() => music.DuckGain <= .36f, "Pause must duck the music smoothly on unscaled time.");
        Assert.AreEqual(.27f * .35f, music.phase2Source.volume, .01f);
        PauseMenuController.Instance.Resume();
        yield return Until(() => music.DuckGain >= .99f, "Resuming must restore music gain.");
        boss.TakeCombatHit(Vector3.forward, 0, 501, 0, true, false);
        yield return Until(() => music.DuckGain <= .36f, "Victory must duck music without stopping the active track.");
        Assert.IsTrue(music.phase2Source.isPlaying);
        var previousSource = music.phase2Source;
        yield return Load("MainMenu");
        Assert.IsTrue(music == null && previousSource == null, "Leaving the encounter must release both music sources.");
        Assert.AreEqual(0, Object.FindObjectsByType<BossMusicController>().Length);
    }
}
