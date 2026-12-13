using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
[RequireComponent(typeof(BossAudioHooks))]
public sealed class BossAudioController : MonoBehaviour
{
    public LavaBossAudioBank bank;
    public LavaBossController boss;
    public BossAudioHooks hooks;
    ZenithAudioVoicePool voices;
    Vector3 previousPosition;
    float footstepDistance;
    float lastAwakening = -10;
    bool subscribed;
    public int PlaybackCount => voices?.PlaybackCount ?? 0;
    public AudioClip LastClip => voices?.LastClip;
    public string LastCue { get; private set; }
    public AudioSource[] Sources => voices?.Sources ?? System.Array.Empty<AudioSource>();

    void Awake()
    {
        if (!boss) boss = GetComponent<LavaBossController>();
        if (!hooks) hooks = GetComponent<BossAudioHooks>();
        EnsureVoices();
    }

    void OnEnable()
    {
        if (!boss) boss = GetComponent<LavaBossController>();
        if (!hooks) hooks = GetComponent<BossAudioHooks>();
        previousPosition = transform.position;
        footstepDistance = 0;
        hooks.OnSwing.AddListener(PlaySwing);
        hooks.OnSlamImpact.AddListener(PlaySlamImpact);
        hooks.OnAoECharge.AddListener(PlayAoECharge);
        hooks.OnAoEExplode.AddListener(PlayAoEExplode);
        hooks.OnPhase2.AddListener(PlayPhaseTwoAwaken);
        hooks.OnStructureBreak.AddListener(PlayStructureBreak);
        hooks.OnDefeat.AddListener(PlayDefeat);
        hooks.OnRoar.AddListener(PlayRoar);
        if (boss)
        {
            boss.OnEntranceBeat += PlayRoar;
            boss.OnPhaseTwoDetonate += PlayAoEExplode;
            boss.OnGrabWindup += PlayGrabWarning;
        }
        BossDestructiblePillar.Shattered += OnPillarShattered;
        GameSettingsService.OnSettingsChanged += SyncGain;
        subscribed = true;
    }

    void OnDisable()
    {
        if (subscribed)
        {
            if (hooks)
            {
                hooks.OnSwing.RemoveListener(PlaySwing);
                hooks.OnSlamImpact.RemoveListener(PlaySlamImpact);
                hooks.OnAoECharge.RemoveListener(PlayAoECharge);
                hooks.OnAoEExplode.RemoveListener(PlayAoEExplode);
                hooks.OnPhase2.RemoveListener(PlayPhaseTwoAwaken);
                hooks.OnStructureBreak.RemoveListener(PlayStructureBreak);
                hooks.OnDefeat.RemoveListener(PlayDefeat);
                hooks.OnRoar.RemoveListener(PlayRoar);
            }
            if (boss)
            {
                boss.OnEntranceBeat -= PlayRoar;
                boss.OnPhaseTwoDetonate -= PlayAoEExplode;
                boss.OnGrabWindup -= PlayGrabWarning;
            }
            BossDestructiblePillar.Shattered -= OnPillarShattered;
            GameSettingsService.OnSettingsChanged -= SyncGain;
            subscribed = false;
        }
        voices?.StopAll();
    }

    void OnDestroy() => voices?.Dispose();
    void LateUpdate()
    {
        SyncGain();
        var displacement = Vector3.ProjectOnPlane(transform.position - previousPosition, Vector3.up).magnitude;
        previousPosition = transform.position;
        if (!boss || boss.CinematicPaused || PauseMenuController.IsPaused || Time.deltaTime <= 0 ||
            boss.State != LavaBossController.Mode.Approach && boss.State != LavaBossController.Mode.Charging || displacement > 2.5f)
        {
            footstepDistance = 0;
            return;
        }
        if (displacement < .002f) return;
        footstepDistance += displacement;
        float stride = boss.State == LavaBossController.Mode.Charging ? 2.4f : .95f;
        if (footstepDistance >= stride)
        {
            footstepDistance %= stride;
            PlayFootstep();
        }
    }

    void EnsureVoices()
    {
        voices ??= new ZenithAudioVoicePool(transform, 10, 1);
        SyncGain();
    }
    void SyncGain() => voices?.SyncGain(GameSettingsService.Data?.sfxVolume ?? 1);
    static AudioClip Choose(AudioClip[] clips) => clips != null && clips.Length > 0 ? clips[Random.Range(0, clips.Length)] : null;
    void Play(string cue, AudioClip clip, float minPitch = .78f, float maxPitch = .88f, float gain = 1, int priority = 100, Vector3? position = null)
    {
        if (!isActiveAndEnabled || !clip) return;
        EnsureVoices();
        // The curated roar has a sustained tail. A new warning/roar replaces that voice,
        // rather than stacking the same long recording over itself during a fast phase change.
        if (bank && (clip == bank.phaseTwoAwaken || clip == bank.aoeCharge || clip == bank.defeat))
            foreach (var source in voices.Sources)
                if (source && source.clip == clip && source.isPlaying) source.Stop();
        if (voices.Play(clip, Random.Range(minPitch, maxPitch), gain * 0.55f, priority, position)) LastCue = cue;
    }

    void OnPillarShattered(Vector3 position)
    {
        if (gameObject.scene != SceneManager.GetActiveScene()) return;
        // Additive encounters can have several bosses; the nearest owner plays this world impact once.
        float distance = (transform.position - position).sqrMagnitude;
        foreach (var other in FindObjectsByType<BossAudioController>())
            if (other != this && other.gameObject.scene == gameObject.scene)
            {
                float otherDistance = (other.transform.position - position).sqrMagnitude;
                if (otherDistance < distance || Mathf.Approximately(otherDistance, distance) &&
                    string.CompareOrdinal(other.GetEntityId().ToString(), GetEntityId().ToString()) < 0) return;
            }
        PlayPillarShatter(position);
    }

    public void PlaySwing() => Play("Swing", bank ? Choose(bank.swings) : null, .76f, .84f, .85f, 130);
    public void PlaySlamImpact() => Play("SlamImpact", bank ? bank.slamImpact : null, .93f, 1, 1, 72);
    public void PlayGrabWarning() => Play("GrabWarning", bank ? bank.phaseTwoAwaken : null, 1.15f, 1.15f, .8f, 64);
    public void PlayGrabFireballImpact() => Play("GrabFireballImpact", bank ? bank.slamImpact : null, 1.1f, 1.1f, .8f, 64);
    public void PlayAoECharge() => Play("AoECharge", bank ? bank.aoeCharge : null, .90f, .95f, .65f, 80);
    public void PlayAoEExplode() => Play("AoEExplode", bank ? bank.aoeExplode : null, .90f, .90f, 1, 64);
    public void PlayPillarShatter(Vector3 position)
    {
        if (!bank) return;
        Play("PillarShatter", Choose(bank.pillarShatter), 1, 1, 1, 64, position);
    }
    public void PlayPhaseTwoAwaken()
    {
        if (Time.unscaledTime - lastAwakening < .1f) return;
        lastAwakening = Time.unscaledTime;
        Play("PhaseTwoAwaken", bank ? bank.phaseTwoAwaken : null, .95f, 1, 1, 56);
    }
    public void PlayRoar()
    {
        if (boss && boss.PhaseTwo) { PlayPhaseTwoAwaken(); return; }
        Play("Roar", bank ? bank.phaseTwoAwaken : null, .90f, .94f, .8f, 80);
    }
    public void PlayStructureBreak() => Play("StructureBreak", bank ? bank.structureBreak : null, .95f, 1, 1, 64);
    public void PlayFootstep() => Play("Footstep", bank ? Choose(bank.footsteps) : null, .86f, 1, .35f, 190);
    public void PlayDefeat() => Play("Defeat", bank ? bank.defeat : null, .72f, .72f, .9f, 56);
}
