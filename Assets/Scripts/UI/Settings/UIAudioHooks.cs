using System;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class UIAudioHooks : MonoBehaviour
{
    public UIAudioBank bank;
    [Tooltip("Optional background music source for this scene.")]
    public AudioSource music;
    public static event Action<UISound> Played;
    public static void Play(UISound sound) => Played?.Invoke(sound);
    void OnEnable()
    {
        Played += OnSound;
        GameSettingsService.OnSettingsChanged += UpdateMusic;
        UpdateMusic();
    }
    void OnDisable()
    {
        Played -= OnSound;
        GameSettingsService.OnSettingsChanged -= UpdateMusic;
    }
    void UpdateMusic()
    {
        if (music && GameSettingsService.Data != null) music.volume = GameSettingsService.Data.bgmVolume;
    }
    void OnSound(UISound sound)
    {
        var clip = bank ? bank.Clip(sound) : null;
        if (clip) GetComponent<AudioSource>().PlayOneShot(clip, GameSettingsService.Data.sfxVolume);
    }
}
