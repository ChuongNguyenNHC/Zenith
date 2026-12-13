using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(AudioSource))]
public class UIAudioHooks : MonoBehaviour
{
    public UIAudioBank bank;
    [Tooltip("Optional background music source for this scene.")]
    public AudioSource music;
    public static event Action<UISound> Played;
    public static void Play(UISound sound) => Played?.Invoke(sound);

    public static void PlayScaled(UISound sound, float gainScale)
    {
        var receiver = PrimaryReceiver();
        if (receiver == null || receiver.voices == null || receiver.bank == null) return;
        var clip = receiver.bank.Clip(sound);
        if (!clip) return;
        receiver.UpdateMusic();
        float pitch = sound == UISound.SliderTick ? UnityEngine.Random.Range(.95f, 1.05f)
            : sound == UISound.Hover ? UnityEngine.Random.Range(.96f, 1.04f) : 1f;
        float baseGain = sound == UISound.SliderTick ? .35f : sound == UISound.Hover ? .6f : 1f;
        receiver.LastSource = receiver.voices.Play(clip, pitch, baseGain * Mathf.Clamp01(gainScale), 48);
        receiver.LastSound = sound;
    }

    private static float lastPickupAudioTime = -10f;
    private static int pickupCascadeStep;
    private static readonly Dictionary<string, AudioClip> gameplaySfxCache = new Dictionary<string, AudioClip>(8);

    private static AudioClip LoadGameplaySfx(string clipName)
    {
        if (string.IsNullOrEmpty(clipName)) return null;
        if (gameplaySfxCache.TryGetValue(clipName, out AudioClip cached)) return cached;
        AudioClip loaded = Resources.Load<AudioClip>("SunburnAudio/" + clipName);
        gameplaySfxCache[clipName] = loaded;
        return loaded;
    }

    /// <summary>
    /// Plays a dedicated gameplay interaction SFX from Resources/SunburnAudio/ (potion gulp,
    /// iron skin armor, chest lock+creak, bonfire kindle, portal sweep, relic pickup) so every
    /// interaction has its own unmistakable studio sound instead of sharing UI_Confirm.
    /// </summary>
    public static void PlayGameplaySfx(string clipName, float gain = 0.88f, float pitchMin = 0.96f, float pitchMax = 1.04f, UISound fallback = UISound.Confirm)
    {
        var receiver = PrimaryReceiver();
        if (receiver == null || receiver.voices == null)
        {
            Play(fallback);
            return;
        }

        AudioClip clip = LoadGameplaySfx(clipName);
        if (clip == null)
        {
            clip = receiver.bank != null ? receiver.bank.Clip(fallback) : null;
        }
        if (clip == null) return;

        receiver.UpdateMusic();
        float pitch = Mathf.Approximately(pitchMin, pitchMax) ? pitchMin : UnityEngine.Random.Range(pitchMin, pitchMax);
        receiver.LastSource = receiver.voices.Play(clip, pitch, gain, 36);
        receiver.LastSound = fallback;
    }

    /// <summary>
    /// AAA debounced multi-loot pickup cue (dedicated SFX_ItemPickup clip with 75ms anti-stacking
    /// guard and gentle ascending pitch cascade — zero bubble/bell tones, distinct from UI Confirm).
    /// </summary>
    public static void PlayItemPickup()
    {
        float now = Time.unscaledTime;
        if ((now - lastPickupAudioTime) < 0.075f) return;
        pickupCascadeStep = (now - lastPickupAudioTime) < 0.65f ? Mathf.Min(pickupCascadeStep + 1, 4) : 0;
        lastPickupAudioTime = now;

        var receiver = PrimaryReceiver();
        if (receiver == null || receiver.voices == null)
        {
            Play(UISound.Confirm);
            return;
        }
        AudioClip clip = (receiver.bank != null ? receiver.bank.itemPickup : null)
            ?? LoadGameplaySfx("SFX_ItemPickup")
            ?? (receiver.bank != null ? receiver.bank.Clip(UISound.Confirm) : null);
        if (clip == null) return;
        receiver.UpdateMusic();
        float pitch = 0.98f + pickupCascadeStep * 0.045f + UnityEngine.Random.Range(-0.01f, 0.01f);
        receiver.LastSource = receiver.voices.Play(clip, pitch, 0.80f, 40);
        receiver.LastSound = UISound.Confirm;
    }
    static readonly List<UIAudioHooks> receivers = new();
    ZenithAudioVoicePool voices;
    public int PlaybackCount => voices?.PlaybackCount ?? 0;
    public AudioClip LastClip => voices?.LastClip;
    public UISound LastSound { get; private set; }
    public AudioSource LastSource { get; private set; }
    public AudioSource[] Voices => voices?.Sources ?? Array.Empty<AudioSource>();

    void Awake() => voices = new ZenithAudioVoicePool(transform, 8, 0, true);
    void OnEnable()
    {
        receivers.Add(this);
        Played += OnSound;
        GameSettingsService.OnSettingsChanged += UpdateMusic;
        UpdateMusic();
    }
    void Start()
    {
        UpdateMusic();
        if (music && music.clip)
        {
            music.loop = true;
            music.spatialBlend = 0;
            music.ignoreListenerPause = true;
            if (!music.isPlaying) music.Play();
        }
    }
    void OnDisable()
    {
        receivers.Remove(this);
        Played -= OnSound;
        GameSettingsService.OnSettingsChanged -= UpdateMusic;
        voices?.StopAll();
    }
    void Update() => UpdateMusic();
    void UpdateMusic()
    {
        if (music) music.volume = .65f * Mathf.Clamp01(GameSettingsService.Data?.bgmVolume ?? .8f);
        voices?.SyncGain(Mathf.Clamp01(GameSettingsService.Data?.sfxVolume ?? 1));
    }
    void OnSound(UISound sound)
    {
        if (PrimaryReceiver() != this) return;
        var clip = bank ? bank.Clip(sound) : null;
        if (!clip || voices == null) return;
        UpdateMusic();
        float pitch = sound == UISound.SliderTick ? UnityEngine.Random.Range(.95f, 1.05f)
            : sound == UISound.Hover ? UnityEngine.Random.Range(.96f, 1.04f) : 1;
        float gain = sound == UISound.SliderTick ? .35f : sound == UISound.Hover ? .6f : 1;
        LastSource = voices.Play(clip, pitch, gain, 32);
        LastSound = sound;
    }

    static UIAudioHooks PrimaryReceiver()
    {
        UIAudioHooks fallback = null;
        var scene = SceneManager.GetActiveScene();
        foreach (var receiver in receivers)
        {
            if (!receiver || !receiver.isActiveAndEnabled || !receiver.bank) continue;
            if (!fallback) fallback = receiver;
            if (receiver.gameObject.scene == scene) return receiver;
        }
        return fallback;
    }

    void OnDestroy() => voices?.Dispose();
}
