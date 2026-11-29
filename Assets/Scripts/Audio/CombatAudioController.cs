using UnityEngine;

[DisallowMultipleComponent]
public sealed class CombatAudioController : MonoBehaviour
{
    public CombatAudioBank bank;
    ZenithAudioVoicePool voices;
    public int PlaybackCount => voices?.PlaybackCount ?? 0;
    public AudioClip LastClip => voices?.LastClip;
    public string LastCue { get; private set; }
    public AudioSource[] Sources => voices?.Sources ?? System.Array.Empty<AudioSource>();

    void Awake() => EnsureVoices();
    void OnEnable() => GameSettingsService.OnSettingsChanged += SyncGain;
    void OnDisable()
    {
        GameSettingsService.OnSettingsChanged -= SyncGain;
        voices?.StopAll();
    }
    void LateUpdate() => SyncGain();
    void OnDestroy() => voices?.Dispose();

    void EnsureVoices()
    {
        voices ??= new ZenithAudioVoicePool(transform, 8, 1);
        SyncGain();
    }
    void SyncGain() => voices?.SyncGain(GameSettingsService.Data?.sfxVolume ?? 1);
    static AudioClip Choose(AudioClip[] clips) => clips != null && clips.Length > 0 ? clips[Random.Range(0, clips.Length)] : null;

    void Play(string cue, AudioClip clip, float gain = 1, int priority = 100)
    {
        if (!isActiveAndEnabled || !clip) return;
        EnsureVoices();
        if (voices.Play(clip, Random.Range(.92f, 1.08f), gain, priority)) LastCue = cue;
    }

    public void PlaySwing() => Play("Swing", bank ? Choose(bank.swings) : null, .7f, 140);
    public void PlayLightHit() => Play("LightHit", bank ? Choose(bank.lightHits) : null, .85f);
    public void PlayHeavyHit() => Play("HeavyHit", bank ? Choose(bank.heavyHits) : null);
    public void PlayCritCounter()
    {
        if (!bank) return;
        Play("CritCounter", Choose(bank.heavyHits), .55f, 64);
        Play("CritCounter", Choose(bank.critCounters), 1, 64);
    }
    public void PlayParry() => Play("Parry", bank ? Choose(bank.parryClangs) : null, 1, 64);
    public void PlayBlock() => Play("Block", bank ? Choose(bank.blocks) : null, .8f);
    public void PlayGuardBreak() => Play("GuardBreak", bank ? bank.guardBreak : null, 1, 64);
    public void PlayDodge() => Play("Dodge", bank ? Choose(bank.dodges) : null, .65f, 140);
    public void PlayHurt() => Play("Hurt", bank ? bank.playerHurt : null, .9f, 80);
}
