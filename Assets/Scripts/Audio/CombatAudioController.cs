using UnityEngine;

/// <summary>
/// Combat audio driver with Sekiro-inspired acoustic psychology:
/// - Block: dull, low-pitched, low-pass muffled heavy thud (resets deflect streak).
/// - Parry / Deflect: piercing, bright, full-spectrum ringing clang whose pitch climbs melodically
///   across consecutive deflect chains within 1.85s.
/// - Swings: progressive combo cadence (rising pitch through light hits, booming drop on finisher/heavy).
/// - Dodge vs Avoid: crisp cloth/skid snap on step-dodge vs deeper sleek air-slip on weave/avoid.
/// - Crit Counter: single curated high-priority voice (preserves exact PlaybackCount contract).
/// </summary>
[DisallowMultipleComponent]
public sealed class CombatAudioController : MonoBehaviour
{
    private const float DeflectStreakWindow = 1.85f;
    private static readonly float[] LightSwingPitches = { 0.95f, 1.01f, 1.07f, 1.13f, 0.86f };
    private static readonly float[] HeavySwingPitches = { 0.84f, 0.88f, 0.79f };

    public CombatAudioBank bank;
    ZenithAudioVoicePool voices;
    AudioSource footstepSource;
    float footstepStrideAccum;
    bool wasGroundedMoving;
    bool leftFootDescending;
    bool rightFootDescending;
    float prevLeftRelY;
    float prevRightRelY;
    float leftPeakRelY;
    float rightPeakRelY;
    float lastFootstepTime = -10f;
    int lastFootstepSliceIndex = -1;
    static AudioClip cachedFootstepSourceClip;
    static AudioClip[] cachedFootstepSlices;
    static AudioClip cachedEnemyDeathClip;
    static bool enemyDeathClipLoaded;
    int deflectStreak;
    float lastParryTime = -10f;

    public int PlaybackCount => voices?.PlaybackCount ?? 0;
    public AudioClip LastClip => voices?.LastClip;
    public string LastCue { get; private set; }
    public AudioSource[] Sources => voices?.Sources ?? System.Array.Empty<AudioSource>();
    public int DeflectStreak => (Time.unscaledTime - lastParryTime) <= DeflectStreakWindow ? deflectStreak : 0;

    void Awake() => EnsureVoices();
    void OnEnable() => GameSettingsService.OnSettingsChanged += SyncGain;
    void OnDisable()
    {
        GameSettingsService.OnSettingsChanged -= SyncGain;
        voices?.StopAll();
        if (footstepSource != null && footstepSource.isPlaying) footstepSource.Stop();
        footstepStrideAccum = 0f;
        wasGroundedMoving = false;
        deflectStreak = 0;
    }
    void LateUpdate() => SyncGain();
    void OnDestroy() => voices?.Dispose();

    void EnsureFootstepSource()
    {
        if (footstepSource != null) return;
        footstepSource = gameObject.AddComponent<AudioSource>();
        footstepSource.playOnAwake = false;
        footstepSource.loop = false;
        footstepSource.spatialBlend = 0f;
        footstepSource.priority = 160;
        footstepSource.volume = 1f;
    }

    static AudioClip[] ResolveFootstepSlices(AudioClip sourceClip)
    {
        if (sourceClip == null) return null;
        if (cachedFootstepSourceClip == sourceClip && cachedFootstepSlices != null && cachedFootstepSlices.Length > 0)
        {
            return cachedFootstepSlices;
        }

        if (sourceClip.loadState == AudioDataLoadState.Unloaded)
        {
            sourceClip.LoadAudioData();
        }
        if (sourceClip.loadState != AudioDataLoadState.Loaded)
        {
            return null;
        }

        int channels = Mathf.Max(1, sourceClip.channels);
        int freq = Mathf.Max(8000, sourceClip.frequency);
        int totalFrames = sourceClip.samples;
        if (totalFrames < freq / 4) return null;

        float[] raw = new float[totalFrames * channels];
        if (!sourceClip.GetData(raw, 0)) return null;

        // Build 15ms RMS energy envelope to detect clean individual dirt footfalls
        int win = Mathf.Max(1, (int)(freq * 0.015f));
        int numBins = totalFrames / win;
        if (numBins < 4) return null;

        float[] rms = new float[numBins];
        float maxRms = 0f;
        for (int b = 0; b < numBins; b++)
        {
            double sum = 0.0;
            int startSample = b * win * channels;
            int count = win * channels;
            for (int i = 0; i < count; i++)
            {
                float s = raw[startSample + i];
                sum += s * s;
            }
            float val = Mathf.Sqrt((float)(sum / count));
            rms[b] = val;
            if (val > maxRms) maxRms = val;
        }
        if (maxRms <= 0.0005f) return null;

        float threshold = maxRms * 0.34f;
        int minGapBins = Mathf.Max(2, (int)(0.24f / 0.015f));
        var peaks = new System.Collections.Generic.List<int>(8);
        int lastPeakBin = -minGapBins;
        for (int b = 1; b < numBins - 1; b++)
        {
            if (rms[b] >= threshold && rms[b] >= rms[b - 1] && rms[b] >= rms[b + 1] && (b - lastPeakBin) >= minGapBins)
            {
                peaks.Add(b * win);
                lastPeakBin = b;
                if (peaks.Count >= 6) break;
            }
        }

        if (peaks.Count == 0)
        {
            peaks.Add(totalFrames / 4);
        }

        int preFrames = (int)(freq * 0.014f);
        int postFrames = (int)(freq * 0.125f);
        int sliceFrames = preFrames + postFrames;
        int fadeInFrames = Mathf.Max(1, (int)(freq * 0.005f));
        int fadeOutFrames = Mathf.Max(1, (int)(freq * 0.028f));

        var slices = new System.Collections.Generic.List<AudioClip>(peaks.Count);
        for (int p = 0; p < peaks.Count; p++)
        {
            int startFrame = Mathf.Clamp(peaks[p] - preFrames, 0, Mathf.Max(0, totalFrames - sliceFrames));
            int actualFrames = Mathf.Min(sliceFrames, totalFrames - startFrame);
            if (actualFrames < freq / 12) continue;

            float[] buf = new float[actualFrames * channels];
            for (int f = 0; f < actualFrames; f++)
            {
                float env = 1f;
                if (f < fadeInFrames) env = f / (float)fadeInFrames;
                else if (f > actualFrames - fadeOutFrames) env = (actualFrames - f) / (float)fadeOutFrames;

                int srcIdx = (startFrame + f) * channels;
                int dstIdx = f * channels;
                for (int c = 0; c < channels; c++)
                {
                    buf[dstIdx + c] = raw[srcIdx + c] * env;
                }
            }

            var sliceClip = AudioClip.Create($"DirtStep_{p}", actualFrames, channels, freq, false);
            sliceClip.SetData(buf, 0);
            slices.Add(sliceClip);
        }

        if (slices.Count == 0) return null;
        cachedFootstepSourceClip = sourceClip;
        cachedFootstepSlices = slices.ToArray();
        return cachedFootstepSlices;
    }

    public void UpdateRunFootsteps(
        bool isGroundedMoving,
        bool isSprinting,
        float planarSpeed,
        float dt,
        Animator animator = null,
        Transform rootTransform = null)
    {
        if (!isActiveAndEnabled || bank == null || bank.runFootstepLoop == null || Time.timeScale <= 0.01f)
        {
            wasGroundedMoving = false;
            leftFootDescending = false;
            rightFootDescending = false;
            return;
        }

        if (!isGroundedMoving || planarSpeed <= 0.65f)
        {
            wasGroundedMoving = false;
            footstepStrideAccum = 0f;
            leftFootDescending = false;
            rightFootDescending = false;
            return;
        }

        AudioClip[] slices = ResolveFootstepSlices(bank.runFootstepLoop);
        if (slices == null || slices.Length == 0) return;

        // Exact frame-accurate foot-plant sync using each foot bone's downward-to-ground local minimum
        // (independent of rig ankle height!)
        if (animator != null && animator.isHuman && rootTransform != null)
        {
            Transform lf = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rf = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (lf != null && rf != null)
            {
                float rootY = rootTransform.position.y;
                float leftRelY = lf.position.y - rootY;
                float rightRelY = rf.position.y - rootY;

                if (!wasGroundedMoving)
                {
                    prevLeftRelY = leftPeakRelY = leftRelY;
                    prevRightRelY = rightPeakRelY = rightRelY;
                    leftFootDescending = false;
                    rightFootDescending = false;
                    wasGroundedMoving = true;
                    return;
                }

                float leftDy = leftRelY - prevLeftRelY;
                float rightDy = rightRelY - prevRightRelY;
                const float minDrop = 0.035f;
                const float minStepGap = 0.16f;
                float now = Time.time;

                // Left foot: track peak height, detect descent, fire at bottom-of-arc contact
                if (leftDy > 0.001f)
                {
                    if (leftFootDescending && (leftPeakRelY - prevLeftRelY) >= minDrop && (now - lastFootstepTime) >= minStepGap)
                    {
                        lastFootstepTime = now;
                        PlaySingleDirtFootstep(slices, isSprinting);
                    }
                    leftFootDescending = false;
                    leftPeakRelY = Mathf.Max(leftPeakRelY, leftRelY);
                }
                else if (leftDy < -0.001f)
                {
                    if (!leftFootDescending) leftPeakRelY = prevLeftRelY;
                    leftFootDescending = true;
                }

                // Right foot: track peak height, detect descent, fire at bottom-of-arc contact
                if (rightDy > 0.001f)
                {
                    if (rightFootDescending && (rightPeakRelY - prevRightRelY) >= minDrop && (now - lastFootstepTime) >= minStepGap)
                    {
                        lastFootstepTime = now;
                        PlaySingleDirtFootstep(slices, isSprinting);
                    }
                    rightFootDescending = false;
                    rightPeakRelY = Mathf.Max(rightPeakRelY, rightRelY);
                }
                else if (rightDy < -0.001f)
                {
                    if (!rightFootDescending) rightPeakRelY = prevRightRelY;
                    rightFootDescending = true;
                }

                prevLeftRelY = leftRelY;
                prevRightRelY = rightRelY;
                return;
            }
        }

        // Fallback stride sync for non-humanoid characters
        float stride = isSprinting ? 2.35f : 1.35f;
        if (!wasGroundedMoving)
        {
            footstepStrideAccum = stride * 0.55f;
            wasGroundedMoving = true;
        }

        footstepStrideAccum += planarSpeed * dt;
        if (footstepStrideAccum >= stride)
        {
            footstepStrideAccum %= stride;
            PlaySingleDirtFootstep(slices, isSprinting);
        }
    }

    void PlaySingleDirtFootstep(AudioClip[] slices, bool isSprinting)
    {
        EnsureFootstepSource();
        if (footstepSource == null || slices == null || slices.Length == 0) return;

        int idx = slices.Length == 1 ? 0 : Random.Range(0, slices.Length);
        if (slices.Length > 1 && idx == lastFootstepSliceIndex)
        {
            idx = (idx + 1) % slices.Length;
        }
        lastFootstepSliceIndex = idx;

        float sfxGain = Mathf.Clamp01(GameSettingsService.Data?.sfxVolume ?? 1f);
        float vol = (isSprinting ? 0.22f : 0.13f) * sfxGain;
        footstepSource.pitch = (isSprinting ? 1.04f : 0.94f) + Random.Range(-0.06f, 0.06f);
        footstepSource.PlayOneShot(slices[idx], vol);
    }

    void EnsureVoices()
    {
        voices ??= new ZenithAudioVoicePool(transform, 8, 1);
        SyncGain();
    }
    void SyncGain() => voices?.SyncGain(GameSettingsService.Data?.sfxVolume ?? 1);
    static AudioClip Choose(AudioClip[] clips) => clips != null && clips.Length > 0 ? clips[Random.Range(0, clips.Length)] : null;

    void Play(string cue, AudioClip clip, float gain = 1, int priority = 100, float? pitch = null, float lowPassHz = 22000f)
    {
        if (!isActiveAndEnabled || !clip) return;
        EnsureVoices();
        if (voices.Play(clip, pitch ?? Random.Range(.93f, 1.08f), gain, priority, null, lowPassHz)) LastCue = cue;
    }

    public void PlaySwing() => PlaySwing(1, false);

    public void PlaySwing(int comboStep, bool isHeavy)
    {
        AudioClip clip = bank ? Choose(bank.swings) : null;
        float basePitch;
        if (isHeavy)
        {
            int idx = Mathf.Clamp(comboStep - 1, 0, HeavySwingPitches.Length - 1);
            basePitch = HeavySwingPitches[idx];
            Play("Swing", clip, 0.84f, 130, basePitch + Random.Range(-0.025f, 0.025f), 7800f);
        }
        else
        {
            int idx = Mathf.Clamp(comboStep - 1, 0, LightSwingPitches.Length - 1);
            basePitch = LightSwingPitches[idx];
            Play("Swing", clip, comboStep >= 5 ? 0.78f : 0.68f, 140, basePitch + Random.Range(-0.025f, 0.025f), comboStep >= 5 ? 11500f : 18500f);
        }
    }

    public void PlayLightHit() =>
        Play("LightHit", bank ? Choose(bank.lightHits) : null, 0.32f, 92, Random.Range(1.04f, 1.14f), 22000f);

    public void PlayHeavyHit() =>
        Play("HeavyHit", bank ? Choose(bank.heavyHits) : null, 0.38f, 76, Random.Range(0.79f, 0.89f), 9600f);

    public void PlayCritCounter()
    {
        if (!bank) return;
        // Single curated voice only (exact PlaybackCount +1 contract in ZenithAudioPlayModeTests)
        Play("CritCounter", Choose(bank.critCounters), 0.40f, 32, 0.96f, 22000f);
    }

    public void PlayParry()
    {
        float now = Time.unscaledTime;
        deflectStreak = (now - lastParryTime) <= DeflectStreakWindow ? Mathf.Min(deflectStreak + 1, 8) : 1;
        lastParryTime = now;
        float pitch = Mathf.Min(1.30f, 1.00f + (deflectStreak - 1) * 0.065f) + Random.Range(-0.015f, 0.015f);
        Play("Parry", bank ? Choose(bank.parryClangs) : null, 0.55f, 48, pitch, 22000f);
    }

    public void PlayBlock()
    {
        // Passive guard breaks the melodic deflect chain and sounds distinctly muffled & heavy
        deflectStreak = 0;
        Play("Block", bank ? Choose(bank.blocks) : null, 0.42f, 96, Random.Range(0.74f, 0.82f), 1650f);
    }

    public void PlayGuardBreak()
    {
        deflectStreak = 0;
        Play("GuardBreak", bank ? bank.guardBreak : null, 0.92f, 32, 0.96f, 16000f);
    }

    /// <summary>
    /// Grounded AAA martial-arts enemy defeat / body-collapse impact (dedicated studio clip
    /// in Resources/SunburnAudio/Combat_EnemyDeath, preserving the exact 26-clip Assets/Audio contract).
    /// </summary>
    public void PlayEnemyDeath()
    {
        if (!enemyDeathClipLoaded)
        {
            enemyDeathClipLoaded = true;
            cachedEnemyDeathClip = Resources.Load<AudioClip>("SunburnAudio/Combat_EnemyDeath");
        }
        if (cachedEnemyDeathClip != null)
        {
            Play("EnemyDeath", cachedEnemyDeathClip, 0.94f, 44, Random.Range(0.96f, 1.04f), 18500f);
            return;
        }
        AudioClip heavy = bank ? Choose(bank.heavyHits) : null;
        if (heavy != null)
        {
            Play("EnemyDeath", heavy, 0.78f, 52, Random.Range(0.76f, 0.84f), 2600f);
        }
    }

    /// <summary>
    /// Crisp physical crack for shattering clay water jars or breakable environmental props.
    /// </summary>
    public void PlayPropShatter()
    {
        AudioClip lightHit = bank ? Choose(bank.lightHits) : null;
        if (lightHit != null)
        {
            Play("PropShatter", lightHit, 0.78f, 64, Random.Range(1.18f, 1.32f), 6800f);
        }
    }

    public void PlayDodge() => PlayDodge(false);

    public void PlayDodge(bool isAvoid)
    {
        AudioClip clip = bank ? Choose(bank.dodges) : null;
        if (isAvoid)
            Play("Dodge", clip, 0.62f, 136, Random.Range(0.84f, 0.92f), 3800f);
        else
            Play("Dodge", clip, 0.68f, 140, Random.Range(1.06f, 1.16f), 16500f);
    }

    public void PlayHurt()
    {
        deflectStreak = 0;
        Play("Hurt", bank ? bank.playerHurt : null, 0.35f, 72, Random.Range(0.82f, 0.90f), 6800f);
    }

    public void PlayCustomClip(string cue, AudioClip clip, float gain = 0.95f, int priority = 56, float pitch = 1f, float lowPassHz = 22000f)
    {
        Play(string.IsNullOrEmpty(cue) ? "Skill" : cue, clip, gain, priority, pitch, lowPassHz);
    }
}
