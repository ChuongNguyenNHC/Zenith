using TMPro;
using UnityEngine;
using UnityEngine.UI;
public sealed class BossHUDController : MonoBehaviour
{
    public LavaBossController boss;
    public PlayerController player;
    public PlayerHealth health;
    public Image hp, trail, structure, playerHP, playerStructure;
    public TMP_Text banner;
    float remaining, trailStart, trailTime, previous=1;
    string message;
    Color ordinaryBannerColor;
    RectTransform playerVitalityRect;
    bool playerVitalityPivotAnchored;
    void Awake()
    {
        ordinaryBannerColor = banner.color;
        ApplyHudScale();
    }
    void ShowCritical() => Display("critCounter");
    void OnEnable()
    {
        boss.Banner += Display;
        player.CritCounterLanded += ShowCritical;
        GameSettingsService.OnSettingsChanged += ApplyHudScale;
        ApplyHudScale();
    }
    void OnDisable()
    {
        boss.Banner -= Display;
        player.CritCounterLanded -= ShowCritical;
        GameSettingsService.OnSettingsChanged -= ApplyHudScale;
    }
    public RectTransform PlayerVitalityRect => ResolvePlayerVitalityRect();
    RectTransform ResolvePlayerVitalityRect()
    {
        if (playerVitalityRect == null && playerHP != null)
        {
            playerVitalityRect = playerHP.rectTransform.parent as RectTransform;
        }
        if (playerVitalityRect != null && !playerVitalityPivotAnchored)
        {
            playerVitalityPivotAnchored = true;
            Vector2 p = playerVitalityRect.pivot;
            if (p != Vector2.zero)
            {
                playerVitalityRect.anchoredPosition -= new Vector2(
                    playerVitalityRect.sizeDelta.x * p.x,
                    playerVitalityRect.sizeDelta.y * p.y);
                playerVitalityRect.pivot = Vector2.zero;
            }
        }
        return playerVitalityRect;
    }
    public void ApplyHudScale()
    {
        var rect = ResolvePlayerVitalityRect();
        if (rect == null) return;
        float raw = GameSettingsService.Data != null ? GameSettingsService.Data.hudScale : 1f;
        float scale = Mathf.Clamp(raw <= 0.01f ? 1f : raw, 0.7f, 1.35f);
        rect.localScale = Vector3.one * scale;
    }
    void Display(string key)
    {
        if (key == "bossPhase")
        {
            var cinematic = FindAnyObjectByType<BossCinematicDirector>();
            if (cinematic && cinematic.HandlesPhaseBanner) return;
        }
        banner.color = key == "critCounter" ? ZenithInkTheme.Vermilion : ordinaryBannerColor;
        message = key;
        remaining = key == "critCounter" ? 1.0f : key == "bossPhase" ? 3.8f : 2.6f;
    }
    void Update()
    {
        float ratio=boss.HP/boss.config.maxHP;
        if(ratio!=previous) { trailStart=trail.fillAmount; trailTime=0; previous=ratio; }
        trailTime+=PauseMenuController.IsPaused ? 0 : Time.unscaledDeltaTime;
        trail.fillAmount=Mathf.Lerp(trailStart,ratio,Mathf.Clamp01(trailTime/.35f));
        hp.fillAmount=ratio; structure.fillAmount=boss.Structure/boss.config.maxStructure;
        if (playerHP != null) playerHP.fillAmount = health.HP / Mathf.Max(1f, health.MaxHP);
        if (playerStructure != null) playerStructure.fillAmount = player.Structure / player.MaxStructure;
        remaining-=Time.deltaTime;
        bool ended = boss.State == LavaBossController.Mode.Dead || (health && health.IsDead);
        banner.text = (!ended && remaining > 0) ? LocalizationService.Get(message) : "";
    }
    void Start()
    {
        trailStart = 1;
        ApplyHudScale();
        // Hide legacy Boss-scene player HP/Structure bars so ZenithGameplayHUD renders
        // the unified Elden Ring-style HP bar + diegetic guard shield consistently everywhere.
        var vitals = ResolvePlayerVitalityRect();
        if (vitals != null) vitals.gameObject.SetActive(false);
    }
}
