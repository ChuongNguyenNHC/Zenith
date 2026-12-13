using UnityEngine;

/// <summary>
/// Sound-designer psychoacoustic audio driver for Sunburn & Shade Sanctuary:
/// - NEVER uses cliché stock campfire crackle or generic pouring water.
/// - Sun exposure buildup: narrow, oppressive solar mirage pressure + subtle muffled heartbeat pulse
///   that intensifies smoothly from 35% -> 100% heat, and vanishes immediately upon entering shade.
/// - Sunburned (100%) trigger: dry ceramic-parched thermal snap + inward vacuum gasp.
/// - Shade entry / Cooldown relief: wide-stereo descending cool mountain draft + calm exhale release
///   (governed by the psychoacoustic Contrast Rule — relief is felt when solar pressure drops away).
/// Loads studio-mastered real-foley OGGs from Resources/SunburnAudio/ without altering Assets/Audio's 26-clip layout.
/// </summary>
public sealed class ZenithSunburnAudioDriver : MonoBehaviour
{
    private const string PressureLoopPath = "SunburnAudio/Sunburn_SolarPressure_Loop";
    private const string OverheatSnapPath = "SunburnAudio/Sunburn_OverheatSnap";
    private const string ShadeSanctuaryPath = "SunburnAudio/Sunburn_ShadeSanctuary";
    private const string JarShatterPath = "SunburnAudio/Sunburn_JarShatter";

    public string LastTriggeredCue { get; private set; } = string.Empty;
    public float SolarPressureVolume => pressureLoopSource != null ? pressureLoopSource.volume : 0f;
    public bool HasLoadedStudioClips => pressureLoopClip != null && overheatSnapClip != null && shadeSanctuaryClip != null;

    private AudioSource pressureLoopSource;
    private AudioSource oneShotSource;
    private AudioClip pressureLoopClip;
    private AudioClip overheatSnapClip;
    private AudioClip shadeSanctuaryClip;
    private AudioClip jarShatterClip;
    private float lastShadeCueTime = -10f;
    private float lastOverheatCueTime = -10f;
    private bool initialized;

    public void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        pressureLoopClip = Resources.Load<AudioClip>(PressureLoopPath);
        overheatSnapClip = Resources.Load<AudioClip>(OverheatSnapPath);
        shadeSanctuaryClip = Resources.Load<AudioClip>(ShadeSanctuaryPath);
        jarShatterClip = Resources.Load<AudioClip>(JarShatterPath);

        pressureLoopSource = gameObject.AddComponent<AudioSource>();
        pressureLoopSource.playOnAwake = false;
        pressureLoopSource.loop = true;
        pressureLoopSource.spatialBlend = 0f;
        pressureLoopSource.priority = 96;
        pressureLoopSource.volume = 0f;
        pressureLoopSource.clip = pressureLoopClip;

        oneShotSource = gameObject.AddComponent<AudioSource>();
        oneShotSource.playOnAwake = false;
        oneShotSource.loop = false;
        oneShotSource.spatialBlend = 0f;
        oneShotSource.priority = 64;
        oneShotSource.volume = 1f;
    }

    public void UpdateContinuousHeatAudio(bool isActive, float sunburnNormalized, SunburnTier tier, bool isExposed, float dt)
    {
        if (!initialized) EnsureInitialized();
        if (pressureLoopSource == null || pressureLoopClip == null) return;

        float sfxGain = ResolveSfxGain();
        float targetVol = 0f;
        float targetPitch = 0.94f;

        if (isActive && isExposed && Time.timeScale > 0.01f && sunburnNormalized >= 0.32f)
        {
            float t = Mathf.InverseLerp(0.32f, 1.0f, sunburnNormalized);
            targetVol = (tier == SunburnTier.Sunburned ? 0.44f : Mathf.Lerp(0.06f, 0.30f, t)) * sfxGain;
            targetPitch = Mathf.Lerp(0.92f, 1.14f, t);
        }

        // Psychoacoustic Contrast Rule: heat pressure climbs gradually, but DROPS AWAY FAST on shade entry!
        float rate = targetVol < pressureLoopSource.volume ? 7.5f : 2.6f;
        pressureLoopSource.volume = Mathf.MoveTowards(pressureLoopSource.volume, targetVol, dt * rate);
        pressureLoopSource.pitch = Mathf.MoveTowards(pressureLoopSource.pitch, targetPitch, dt * 1.8f);

        if (pressureLoopSource.volume > 0.004f)
        {
            if (!pressureLoopSource.isPlaying) pressureLoopSource.Play();
        }
        else if (pressureLoopSource.isPlaying)
        {
            pressureLoopSource.Pause();
        }
    }

    public void PlayOverheatSnap()
    {
        if (!initialized) EnsureInitialized();
        if (Time.unscaledTime - lastOverheatCueTime < 1.2f) return;
        lastOverheatCueTime = Time.unscaledTime;

        LastTriggeredCue = "OverheatSnap";
        if (oneShotSource != null && overheatSnapClip != null)
        {
            oneShotSource.pitch = Random.Range(0.97f, 1.03f);
            oneShotSource.PlayOneShot(overheatSnapClip, 0.78f * ResolveSfxGain());
        }
    }

    public void PlayShadeSanctuaryRelief(float intensity01 = 1f)
    {
        if (!initialized) EnsureInitialized();
        if (Time.unscaledTime - lastShadeCueTime < 0.85f) return;
        lastShadeCueTime = Time.unscaledTime;

        LastTriggeredCue = "ShadeSanctuary";
        if (oneShotSource != null && shadeSanctuaryClip != null)
        {
            oneShotSource.pitch = Random.Range(0.96f, 1.04f);
            oneShotSource.PlayOneShot(shadeSanctuaryClip, Mathf.Lerp(0.38f, 0.74f, Mathf.Clamp01(intensity01)) * ResolveSfxGain());
        }
    }

    public void PlayWaterJarShatter()
    {
        if (!initialized) EnsureInitialized();
        LastTriggeredCue = "JarShatter";
        if (oneShotSource != null && jarShatterClip != null)
        {
            oneShotSource.pitch = Random.Range(0.94f, 1.07f);
            oneShotSource.PlayOneShot(jarShatterClip, 0.82f * ResolveSfxGain());
        }
    }

    private static float ResolveSfxGain()
    {
        float sfx = GameSettingsService.Data != null ? GameSettingsService.Data.sfxVolume : 0.85f;
        return Mathf.Clamp01(sfx);
    }
}
