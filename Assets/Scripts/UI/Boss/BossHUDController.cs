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
    void OnEnable() { boss.Banner+=Display; }
    void OnDisable() { boss.Banner-=Display; }
    void Display(string key)
    {
        if (key == "bossPhase")
        {
            var cinematic = FindAnyObjectByType<BossCinematicDirector>();
            if (cinematic && cinematic.HandlesPhaseBanner) return;
        }
        message = key;
        remaining = key == "bossPhase" ? 3.8f : 2.6f;
    }
    void Update()
    {
        float ratio=boss.HP/boss.config.maxHP;
        if(ratio!=previous) { trailStart=trail.fillAmount; trailTime=0; previous=ratio; }
        trailTime+=PauseMenuController.IsPaused ? 0 : Time.unscaledDeltaTime;
        trail.fillAmount=Mathf.Lerp(trailStart,ratio,Mathf.Clamp01(trailTime/.35f));
        hp.fillAmount=ratio; structure.fillAmount=boss.Structure/boss.config.maxStructure;
        playerHP.fillAmount=health.HP/PlayerHealth.Maximum;
        playerStructure.fillAmount=player.Structure/player.MaxStructure;
        remaining-=Time.deltaTime;
        bool ended = boss.State == LavaBossController.Mode.Dead || (health && health.IsDead);
        banner.text = (!ended && remaining > 0) ? LocalizationService.Get(message) : "";
    }
    void Start() { trailStart=1; }
}
