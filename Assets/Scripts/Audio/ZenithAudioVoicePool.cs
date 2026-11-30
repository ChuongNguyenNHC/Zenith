using System;
using UnityEngine;

/// <summary>Bounded audio voices with independent pitch and a live category gain.</summary>
public sealed class ZenithAudioVoicePool : IDisposable
{
    readonly GameObject root;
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

    public AudioSource Play(AudioClip clip, float pitch = 1, float gain = 1, int priority = 100, Vector3? position = null)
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
        source.pitch = Mathf.Clamp(pitch, .5f, 2);
        source.priority = Mathf.Clamp(priority, 0, 256);
        gains[index] = Mathf.Clamp01(gain);
        source.volume = categoryGain * gains[index];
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
