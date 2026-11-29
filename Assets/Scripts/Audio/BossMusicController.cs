using UnityEngine;

[DisallowMultipleComponent]
public sealed class BossMusicController : MonoBehaviour
{
    public LavaBossController boss;
    public PlayerHealth playerHealth;
    public AudioSource phase1Source, phase2Source, ambientSource;
    [Min(.01f)] public float CrossfadeDuration = 1.2f;
    public bool PhaseTwoStarted { get; private set; }
    public float PhaseTwoBlend { get; private set; }
    public float DuckGain { get; private set; } = 1;
    public float AmbientPhaseBlend { get; private set; }
    public float AmbientDuckGain { get; private set; } = 1;
    float introGain;
    bool started;

    void Awake()
    {
        if (!boss) boss = FindAnyObjectByType<LavaBossController>();
        if (!playerHealth) playerHealth = FindAnyObjectByType<PlayerHealth>();
        Configure(phase1Source);
        Configure(phase2Source);
        Configure(ambientSource);
    }
    static void Configure(AudioSource source)
    {
        if (!source) return;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0;
        source.dopplerLevel = 0;
        source.ignoreListenerPause = true;
        source.volume = 0;
    }
    void OnEnable()
    {
        if (!boss) boss = FindAnyObjectByType<LavaBossController>();
        if (boss) boss.OnPhaseTwoDetonate += BeginPhaseTwo;
        GameSettingsService.OnSettingsChanged += ApplyVolumes;
        if (started) ResumeMusic();
    }
    void Start()
    {
        started = true;
        ResumeMusic();
        if (boss && boss.PhaseTwo && boss.State != LavaBossController.Mode.Awakening && boss.State != LavaBossController.Mode.Dead)
            BeginPhaseTwo();
    }
    void ResumeMusic()
    {
        if (phase1Source && phase1Source.clip && PhaseTwoBlend < 1 && !phase1Source.isPlaying) phase1Source.Play();
        if (PhaseTwoStarted && phase2Source && phase2Source.clip && !phase2Source.isPlaying) phase2Source.Play();
        if (ambientSource && ambientSource.clip && !ambientSource.isPlaying) ambientSource.Play();
        ApplyVolumes();
    }
    public void BeginPhaseTwo()
    {
        if (PhaseTwoStarted) return;
        PhaseTwoStarted = true;
        if (phase2Source && phase2Source.clip) phase2Source.Play();
        ApplyVolumes();
    }
    void Update()
    {
        // The state fallback only repairs a late-enabled controller, never switches during Awakening.
        if (!PhaseTwoStarted && boss && boss.PhaseTwo && boss.State != LavaBossController.Mode.Awakening && boss.State != LavaBossController.Mode.Dead)
            BeginPhaseTwo();
        float dt = Time.unscaledDeltaTime;
        introGain = Mathf.MoveTowards(introGain, 1, dt / .6f);
        AmbientPhaseBlend = Mathf.MoveTowards(AmbientPhaseBlend, boss && boss.PhaseTwo ? 1 : 0, dt / 1.2f);
        AmbientDuckGain = Mathf.MoveTowards(AmbientDuckGain, PauseMenuController.IsPaused ? .25f : 1, dt * .75f / .25f);
        if (PhaseTwoStarted) PhaseTwoBlend = Mathf.MoveTowards(PhaseTwoBlend, 1, dt / Mathf.Max(.01f, CrossfadeDuration));
        bool duck = PauseMenuController.IsPaused || boss && boss.State == LavaBossController.Mode.Dead || playerHealth && playerHealth.IsDead;
        DuckGain = Mathf.MoveTowards(DuckGain, duck ? .35f : 1, dt * .65f / .25f);
        ApplyVolumes();
        if (PhaseTwoBlend >= 1 && phase1Source && phase1Source.isPlaying) phase1Source.Stop();
    }
    void ApplyVolumes()
    {
        float volume = .65f * Mathf.Clamp01(GameSettingsService.Data?.bgmVolume ?? .8f) * introGain * DuckGain;
        if (phase1Source) phase1Source.volume = volume * (1 - PhaseTwoBlend);
        if (phase2Source) phase2Source.volume = volume * PhaseTwoBlend;
        if (ambientSource)
            ambientSource.volume = Mathf.Lerp(.30f, .48f, AmbientPhaseBlend) *
                Mathf.Clamp01(GameSettingsService.Data?.sfxVolume ?? 1) * AmbientDuckGain;
    }
    void OnDisable()
    {
        if (boss) boss.OnPhaseTwoDetonate -= BeginPhaseTwo;
        GameSettingsService.OnSettingsChanged -= ApplyVolumes;
        if (phase1Source) phase1Source.Stop();
        if (phase2Source) phase2Source.Stop();
        if (ambientSource) ambientSource.Stop();
    }
}
