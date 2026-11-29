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
