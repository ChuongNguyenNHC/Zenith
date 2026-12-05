using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Bounded audio voices with independent pitch, leading-silence trim, and live category gain.</summary>
public sealed class ZenithAudioVoicePool : IDisposable
{
    static readonly Dictionary<AudioClip, float> onsetCache = new();
    const float SilenceThreshold = 0.035f;
    const float LeadInSeconds = 0.012f;
    const float MinSkipSeconds = 0.035f;
    const float MinRemainingSeconds = 0.15f;
    const float MaxScanSeconds = 1.5f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearOnsetCache() => onsetCache.Clear();

    public static float GetLeadingSilenceOffset(AudioClip clip)
    {
        if (!clip || clip.loadType != AudioClipLoadType.DecompressOnLoad) return 0f;
        if (onsetCache.TryGetValue(clip, out float cached)) return cached;

        float offset = 0f;
        try
        {
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            if (clip.loadState == AudioDataLoadState.Loaded && clip.channels > 0 && clip.frequency > 0)
            {
                int maxFrames = Mathf.Min(clip.samples, Mathf.CeilToInt(clip.frequency * MaxScanSeconds));
                int channels = clip.channels;
                if (maxFrames > 0)
                {
                    // Scan in small 2048-frame chunks to avoid large transient allocations
                    const int chunkFrames = 2048;
                    float[] buffer = new float[chunkFrames * channels];
                    int frameCursor = 0;
                    int firstActiveFrame = -1;
                    while (frameCursor < maxFrames && firstActiveFrame < 0)
                    {
                        int readFrames = Mathf.Min(chunkFrames, maxFrames - frameCursor);
                        if (readFrames < chunkFrames) buffer = new float[readFrames * channels];
                        if (!clip.GetData(buffer, frameCursor)) break;

                        for (int f = 0; f < readFrames; f++)
                        {
                            int baseIdx = f * channels;
                            for (int c = 0; c < channels; c++)
                            {
                                if (Mathf.Abs(buffer[baseIdx + c]) >= SilenceThreshold)
                                {
                                    firstActiveFrame = frameCursor + f;
                                    break;
                                }
                            }
                            if (firstActiveFrame >= 0) break;
                        }
                        frameCursor += readFrames;
                    }

                    if (firstActiveFrame > 0)
                    {
                        float candidate = (firstActiveFrame / (float)clip.frequency) - LeadInSeconds;
                        if (candidate >= MinSkipSeconds && clip.length - candidate >= MinRemainingSeconds)
                        {
                            offset = candidate;
                        }
                    }
                }
            }
        }
        catch
        {
            offset = 0f;
        }

        onsetCache[clip] = offset;
        return offset;
    }

    readonly GameObject root;
    readonly AudioLowPassFilter[] lowPassFilters;
    readonly float[] gains;
    readonly double[] started;
    readonly Vector3[] positions;
    readonly bool[] fixedPositions;
    float categoryGain = 1;
    public AudioSource[] Sources { get; }
    public int PlaybackCount { get; private set; }
    public AudioClip LastClip { get; private set; }

    public ZenithAudioVoicePool(Transform owner, int capacity, float spatialBlend, bool ignoreListenerPause = false)
    {
        capacity = Mathf.Max(1, capacity);
        root = new GameObject("Audio voices");
        root.transform.SetParent(owner, false);
        Sources = new AudioSource[capacity];
        lowPassFilters = new AudioLowPassFilter[capacity];
        gains = new float[capacity];
        started = new double[capacity];
        positions = new Vector3[capacity];
        fixedPositions = new bool[capacity];
        for (int i = 0; i < capacity; i++)
        {
            var voice = new GameObject("Voice " + (i + 1)).AddComponent<AudioSource>();
            voice.transform.SetParent(root.transform, false);
            voice.playOnAwake = false;
            voice.loop = false;
            voice.spatialBlend = Mathf.Clamp01(spatialBlend);
            voice.minDistance = 3;
            voice.maxDistance = 36;
            voice.rolloffMode = AudioRolloffMode.Logarithmic;
            voice.dopplerLevel = 0;
            voice.ignoreListenerPause = ignoreListenerPause;
            Sources[i] = voice;
        }
    }

    public AudioSource Play(AudioClip clip, float pitch = 1, float gain = 1, int priority = 100, Vector3? position = null, float lowPassHz = 22000f)
    {
        if (!clip || !root || !root.activeInHierarchy) return null;
        int index = -1;
        for (int i = 0; i < Sources.Length; i++)
            if (!Sources[i].isPlaying) { index = i; break; }
        if (index < 0)
        {
            // A footstep never cuts off a more important impact. Among equal voices, retire the oldest.
            for (int i = 0; i < Sources.Length; i++)
                if (Sources[i].priority >= priority &&
                    (index < 0 || Sources[i].priority > Sources[index].priority ||
                    Sources[i].priority == Sources[index].priority && started[i] < started[index])) index = i;
            if (index < 0) return null;
        }
        var source = Sources[index];
        source.Stop();
        source.clip = clip;
        source.time = GetLeadingSilenceOffset(clip);
        source.pitch = Mathf.Clamp(pitch, .5f, 2);
        source.priority = Mathf.Clamp(priority, 0, 256);
        gains[index] = Mathf.Clamp01(gain);
        source.volume = categoryGain * gains[index];
        if (lowPassHz < 20000f)
        {
            var lp = lowPassFilters[index];
            if (!lp) lp = lowPassFilters[index] = source.gameObject.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = Mathf.Clamp(lowPassHz, 200f, 22000f);
            lp.lowpassResonanceQ = 1f;
            lp.enabled = true;
        }
        else if (lowPassFilters[index])
        {
            lowPassFilters[index].cutoffFrequency = 22000f;
            lowPassFilters[index].enabled = false;
        }
        fixedPositions[index] = position.HasValue;
        if (position.HasValue)
        {
            positions[index] = position.Value;
            source.transform.position = position.Value;
        }
        else source.transform.localPosition = Vector3.zero;
        started[index] = AudioSettings.dspTime;
        source.Play();
        LastClip = clip;
        PlaybackCount++;
        return source;
    }

    public void SyncGain(float gain)
    {
        categoryGain = Mathf.Clamp01(gain);
        for (int i = 0; i < Sources.Length; i++)
        {
            if (!Sources[i]) continue;
            Sources[i].volume = categoryGain * gains[i];
            if (fixedPositions[i]) Sources[i].transform.position = positions[i];
        }
    }

    public void StopAll()
    {
        foreach (var source in Sources) if (source) source.Stop();
    }

    public void Dispose()
    {
        StopAll();
        if (root) UnityEngine.Object.Destroy(root);
    }
}
