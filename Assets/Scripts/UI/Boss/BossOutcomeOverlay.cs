using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class BossOutcomeOverlay : MonoBehaviour
{
    public PlayerHealth health;
    public LavaBossController boss;
    public CanvasGroup panel;
    public Button retry, menu;
    public TMP_Text title;

    private bool finished;
    private float revealDelay;
    private bool modalShown;

    public bool Visible => finished;

    private void Start()
    {
        health.OnDied += Lose;
        boss.Defeated += Win;
        retry.onClick.AddListener(() => Leave(SceneManager.GetActiveScene().name));
        menu.onClick.AddListener(() => Leave("MainMenu"));
        CenterSkewLabel(retry);
        CenterSkewLabel(menu);
    }

    private static void CenterSkewLabel(Button btn)
    {
        if (btn == null) return;
        var tmp = btn.GetComponentInChildren<TMP_Text>(true);
        if (tmp == null) return;
        tmp.rectTransform.anchorMin = Vector2.zero;
        tmp.rectTransform.anchorMax = Vector2.one;
        tmp.rectTransform.offsetMin = new Vector2(28f, 4f);
        tmp.rectTransform.offsetMax = new Vector2(-18f, -4f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 15f;
        tmp.fontSizeMax = 22f;
    }

    public BossCinematicDirector cinematic;
    private void Win() => Show("bossWin", cinematic && cinematic.FinisherPlaying ? 0f : .65f);
    private void Lose() => Show("bossLoss", 0.40f);

    private void Show(string key, float dramaticDelay)
    {
        if (finished) return;
        finished = true;
        modalShown = false;
        revealDelay = dramaticDelay;
        title.text = LocalizationService.Get(key);

        if (PauseMenuController.Instance) PauseMenuController.Instance.enabled = false;
        var input = health.GetComponent<PlayerInput>();
        if (input) input.DeactivateInput();
        health.GetComponent<PlayerController>().enabled = false;
        var camera = FindAnyObjectByType<ThirdPersonCamera>();
        if (camera && !(cinematic && cinematic.FinisherPlaying)) camera.enabled = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Brief dramatic slow-motion beat so the Boss collapse & ember burst play out before freezing for Victory/Defeat
        if (!(cinematic && cinematic.FinisherPlaying)) Time.timeScale = .30f;
    }

    private void Update()
    {
        if (!finished) return;

        if (!modalShown)
        {
            if (cinematic && cinematic.FinisherPlaying) return;
            revealDelay -= Time.unscaledDeltaTime;
            if (revealDelay > 0f) return;

            modalShown = true;
            var follow = FindAnyObjectByType<ThirdPersonCamera>();
            if (follow) follow.enabled = false;
            Time.timeScale = 0f;
            panel.gameObject.SetActive(true);
            panel.alpha = 0f;
            return;
        }

        panel.alpha = Mathf.MoveTowards(panel.alpha, 1f, Time.unscaledDeltaTime / 0.32f);
    }

    private void Leave(string scene)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(scene);
    }

    private void OnDestroy()
    {
        if (health) health.OnDied -= Lose;
        if (boss) boss.Defeated -= Win;
        if (finished) Time.timeScale = 1f;
    }
}
