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
        var combat = UnityEditor.AssetDatabase.LoadAssetAtPath<CombatAudioBank>("Assets/Audio/Combat/ZenithCombatAudioBank.asset");
        var boss = UnityEditor.AssetDatabase.LoadAssetAtPath<LavaBossAudioBank>("Assets/Audio/Bosses/LavaBoss/ZenithLavaBossAudioBank.asset");
        AssertBank(combat);
        AssertBank(boss);
        Assert.AreEqual("Combat_HitLight", combat.lightHits.Single().name);
        Assert.AreEqual("Combat_CritCounter", combat.critCounters.Single().name);
        Assert.AreSame(combat.heavyHits.Single(), combat.playerHurt);
        Assert.AreEqual("Boss_LavaSlam", boss.slamImpact.name);
        Assert.AreEqual("Boss_PillarShatter", boss.pillarShatter.Single().name);
        Assert.AreEqual("Boss_LavaAmbient", boss.lavaAmbient.name);
        var guids = UnityEditor.AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" });
        Assert.AreEqual(26, guids.Length, "Only the retained UI/footsteps/BGM and 12 curated ElevenLabs clips are imported.");
        foreach (var guid in guids)
        {
            var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            var importer = (UnityEditor.AudioImporter)UnityEditor.AssetImporter.GetAtPath(path);
            var settings = importer.defaultSampleSettings;
            bool bgm = path.StartsWith("Assets/Audio/BGM/", StringComparison.Ordinal);
            bool ambience = path.EndsWith("/Boss_LavaAmbient.mp3", StringComparison.Ordinal);
            bool shortMp3 = path.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) && !bgm && !ambience;
            Assert.AreEqual(bgm || ambience ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad, settings.loadType, path);
            Assert.AreEqual(AudioCompressionFormat.Vorbis, settings.compressionFormat, path);
            Assert.AreEqual(bgm || ambience ? .70f : shortMp3 ? .78f : .75f, settings.quality, .001f, path);
            if (bgm) Assert.IsFalse(importer.forceToMono, path);
            if (path.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase))
                Assert.IsTrue(path.StartsWith("Assets/Audio/UI/", StringComparison.Ordinal) ||
                    path.EndsWith("/Boss_Footstep_01.ogg", StringComparison.Ordinal) ||
                    path.EndsWith("/Boss_Footstep_02.ogg", StringComparison.Ordinal), "Old impact clips must not remain orphaned: " + path);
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
        Assert.AreEqual(.65f * GameSettingsService.Data.bgmVolume, hooks.music.volume, .01f);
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
        Assert.AreEqual(.65f * .23f, hooks.music.volume, .01f);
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
        int beforeCritical = sound.PlaybackCount;
        yield return Until(() => boss.HP < boss.config.maxHP, "The critical melee hit must land.");
        Assert.AreEqual(beforeCritical + 1, sound.PlaybackCount, "A critical hit plays one curated clip, without extra impact layering.");
        AssertAnyPlaying(sound.Sources, sound.bank.critCounters, "The consumed counter reward must emit its curated critical cue.");
        Assert.IsFalse(sound.Sources.Any(source => source && source.isPlaying && sound.bank.heavyHits.Contains(source.clip)),
            "Critical audio must not add the ordinary heavy-hit clip.");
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
    public IEnumerator BossSlamAndPillarShatterPlayTheirAssignedCues()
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
        int beforeShatter = sound.PlaybackCount;
        Assert.IsTrue(pillar.TryShatter(Vector3.forward));
        Assert.AreEqual(beforeShatter + 1, sound.PlaybackCount, "The curated pillar clip must not add a separate slam layer.");
        AssertAnyPlaying(sound.Sources, sound.bank.pillarShatter, "Pillar destruction must emit the curated stone shatter.");
        int after = sound.PlaybackCount;
        Assert.IsFalse(pillar.TryShatter(Vector3.forward));
        Assert.AreEqual(after, sound.PlaybackCount, "An already broken pillar must not replay its crash.");
        sound.PlayAoEExplode();
        Assert.AreEqual(after + 1, sound.PlaybackCount, "The curated AoE detonation also plays once without layering.");
        AssertPlaying(sound.Sources, sound.bank.aoeExplode, "AoE detonation must play its curated volcanic impact.");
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
        Assert.IsNotNull(music.ambientSource);
        Assert.AreEqual("Boss_LavaAmbient", music.ambientSource.clip.name);
        Assert.IsTrue(music.phase1Source.loop && music.phase2Source.loop && music.ambientSource.loop);
        boss.ForceMove(LavaBossController.Move.Haymaker);
        boss.OpenCounterPunishWindow(30);
        yield return Until(() => music.phase1Source.isPlaying && music.phase1Source.volume > .38f && music.ambientSource.isPlaying,
            "Phase 1 BGM and arena ambience must actually start.");
        Assert.AreEqual(.65f * .6f, music.phase1Source.volume, .01f);
        Assert.AreEqual(.30f * .7f, music.ambientSource.volume, .01f);
        float audioTime = music.phase1Source.time;
        float ambientTime = music.ambientSource.time;
        yield return new WaitForSecondsRealtime(.12f);
        Assert.Greater(music.phase1Source.time, audioTime, "The streaming music clock must advance.");
        Assert.Greater(music.ambientSource.time, ambientTime, "The streaming ambience clock must advance.");
        GameSettingsService.Data.bgmVolume = .27f;
        GameSettingsService.Data.masterVolume = .43f;
        GameSettingsService.Apply();
        yield return null;
        Assert.AreEqual(.65f * .27f, music.phase1Source.volume, .01f);
        Assert.AreEqual(.30f * .7f, music.ambientSource.volume, .01f, "Master gain is applied by the listener, not multiplied into ambience again.");
        Assert.AreEqual(.43f, AudioListener.volume, .001f);
        float ambientBeforeAwakening = music.ambientSource.volume;
        boss.TakeCombatHit(Vector3.forward, 0, boss.config.maxHP * .5f, 0, true, false);
        Assert.AreEqual(LavaBossController.Mode.Awakening, boss.State);
        Assert.AreEqual(ambientBeforeAwakening, music.ambientSource.volume, .001f, "The ambient intensity must ramp rather than jump immediately.");
        yield return new WaitForSecondsRealtime(.1f);
        Assert.IsFalse(music.PhaseTwoStarted, "The HP threshold must not prematurely switch the soundtrack.");
        Assert.Greater(music.AmbientPhaseBlend, 0, "Arena ambience starts intensifying while the boss awakens.");
        Assert.Less(music.AmbientPhaseBlend, 1, "The ambience transition must ramp rather than jump to its Phase 2 level.");
        boss.CompletePhaseTwoAwakening();
        Assert.IsTrue(music.PhaseTwoStarted);
        Time.timeScale = 0;
        yield return Until(() => music.PhaseTwoBlend > .1f, "The crossfade must advance on unscaled time.");
        Assert.Greater(music.phase1Source.volume, 0, "The tracks overlap during the transition.");
        Assert.Greater(music.phase2Source.volume, 0);
        yield return new WaitForSecondsRealtime(1.3f);
        Assert.AreEqual(0, music.phase1Source.volume, .01f);
        Assert.AreEqual(.65f * .27f, music.phase2Source.volume, .01f);
        Assert.AreEqual(.48f * .7f, music.ambientSource.volume, .01f);
        Assert.IsTrue(music.phase2Source.isPlaying && music.ambientSource.isPlaying);
        GameSettingsService.Data.sfxVolume = .4f;
        yield return null;
        Assert.AreEqual(.48f * .4f, music.ambientSource.volume, .01f, "Ambience follows live SFX settings independently of BGM.");
        GameSettingsService.Data.sfxVolume = 0;
        yield return null;
        Assert.AreEqual(0, music.ambientSource.volume, .001f);
        Assert.IsTrue(music.ambientSource.isPlaying, "Muting ambience keeps its loop clock running.");
        GameSettingsService.Data.sfxVolume = .4f;
        yield return null;
        Assert.AreEqual(.65f * .27f, music.phase2Source.volume, .01f);
        Time.timeScale = 1;
        PauseMenuController.Instance.Pause();
        yield return Until(() => music.DuckGain <= .36f && music.AmbientDuckGain <= .26f,
            "Pause must duck both beds smoothly on unscaled time.");
        Assert.AreEqual(.65f * .27f * .35f, music.phase2Source.volume, .01f);
        Assert.AreEqual(.48f * .4f * .25f, music.ambientSource.volume, .01f);
        PauseMenuController.Instance.Resume();
        yield return Until(() => music.DuckGain >= .99f && music.AmbientDuckGain >= .99f, "Resuming must restore both bed gains.");
        var settings = GameSettingsService.Data;
        try
        {
            SetSettings(null);
            music.SendMessage("Update", SendMessageOptions.RequireReceiver);
            Assert.AreEqual(.65f * .8f, music.phase2Source.volume, .01f);
            Assert.AreEqual(.48f, music.ambientSource.volume, .01f, "Missing settings use a safe SFX fallback without an exception.");
        }
        finally { SetSettings(settings); GameSettingsService.Apply(); }
        boss.TakeCombatHit(Vector3.forward, 0, boss.config.maxHP * .5f + 1f, 0, true, false);
        yield return Until(() => music.DuckGain <= .36f, "Victory must duck music without stopping the active track.");
        Assert.IsTrue(music.phase2Source.isPlaying && music.ambientSource.isPlaying);
        var previousSource = music.phase2Source;
        var previousAmbience = music.ambientSource;
        yield return Load("MainMenu");
        Assert.IsTrue(music == null && previousSource == null && previousAmbience == null,
            "Leaving the encounter must release both music tracks and ambience.");
        Assert.AreEqual(0, Object.FindObjectsByType<BossMusicController>().Length);
    }
}
