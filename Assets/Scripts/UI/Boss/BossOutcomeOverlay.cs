using System.Collections;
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
    public Button continueJourney { get; private set; }
    public TMP_Text title;

    private bool finished;
    private float revealDelay;
    private bool modalShown;
    private bool leavingScene;
    private TMP_Text continueLabel;
    private Vector2 retryBasePos, retryBaseSize;
    private Vector2 menuBasePos, menuBaseSize;

    public bool Visible => finished;

    private void Start()
    {
        health.OnDied += Lose;
        boss.Defeated += Win;
        retry.onClick.AddListener(() => Leave(SceneManager.GetActiveScene().name));
        menu.onClick.AddListener(() => Leave("MainMenu"));
        CenterSkewLabel(retry);
        CenterSkewLabel(menu);

        if (retry != null && retry.transform is RectTransform rRt)
        {
            retryBasePos = rRt.anchoredPosition;
            retryBaseSize = rRt.sizeDelta;
        }
        if (menu != null && menu.transform is RectTransform mRt)
        {
            menuBasePos = mRt.anchoredPosition;
            menuBaseSize = mRt.sizeDelta;
        }

        CreateContinueJourneyButton();
        GameSettingsService.OnSettingsChanged += RefreshContinueLabel;
    }

    private void CreateContinueJourneyButton()
    {
        if (retry == null) return;
        var parent = retry.transform.parent;
        var go = Instantiate(retry.gameObject, parent, false);
        go.name = "continueJourney";
        go.transform.SetSiblingIndex(retry.transform.GetSiblingIndex());
        continueJourney = go.GetComponent<Button>();

        continueLabel = go.GetComponentInChildren<TMP_Text>(true);
        if (continueLabel != null)
        {
            var localized = continueLabel.GetComponent<LocalizedTMPText>();
            if (localized != null)
            {
                localized.key = string.Empty;
                Destroy(localized);
            }
        }

        CenterSkewLabel(continueJourney);
        RefreshContinueLabel();

        if (continueJourney != null)
        {
            continueJourney.onClick.AddListener(() =>
            {
                if (!leavingScene) StartCoroutine(ContinueJourneyRoutine());
            });
            continueJourney.gameObject.SetActive(false);
        }
    }

    private void RefreshContinueLabel()
    {
        if (continueLabel == null) return;
        bool isEn = GameSettingsService.Data?.languageCode == "en";
        continueLabel.text = isEn ? "CONTINUE JOURNEY" : "TIẾP TỤC HÀNH TRÌNH";
    }

    private void ConfigureButtonsForOutcome(bool isVictory)
    {
        if (continueJourney == null) return;

        continueJourney.gameObject.SetActive(isVictory);
        if (isVictory)
        {
            RefreshContinueLabel();
            if (continueJourney.transform is RectTransform cRt)
            {
                cRt.anchoredPosition = new Vector2(0f, -82f);
                cRt.sizeDelta = new Vector2(420f, 60f);
            }
            if (retry != null && retry.transform is RectTransform rRt)
            {
                rRt.anchoredPosition = new Vector2(retryBasePos.x, -152f);
                rRt.sizeDelta = new Vector2(retryBaseSize.x, 58f);
            }
            if (menu != null && menu.transform is RectTransform mRt)
            {
                mRt.anchoredPosition = new Vector2(menuBasePos.x, -152f);
                mRt.sizeDelta = new Vector2(menuBaseSize.x, 58f);
            }
        }
        else
        {
            if (retry != null && retry.transform is RectTransform rRt)
            {
                rRt.anchoredPosition = retryBasePos;
                rRt.sizeDelta = retryBaseSize;
            }
            if (menu != null && menu.transform is RectTransform mRt)
            {
                mRt.anchoredPosition = menuBasePos;
                mRt.sizeDelta = menuBaseSize;
            }
        }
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
    private void Win()
    {
        ZenithProgressionState.MarkLavaBossDefeated();
        ConfigureButtonsForOutcome(true);
        Show("bossWin", cinematic && cinematic.FinisherPlaying ? 0f : .65f);
    }

    private void Lose()
    {
        ConfigureButtonsForOutcome(false);
        Show("bossLoss", 0.40f);
    }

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
        if (!finished || leavingScene) return;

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

    private IEnumerator ContinueJourneyRoutine()
    {
        leavingScene = true;
        if (continueJourney != null) continueJourney.interactable = false;
        if (retry != null) retry.interactable = false;
        if (menu != null) menu.interactable = false;
        if (panel != null)
        {
            panel.interactable = false;
            panel.blocksRaycasts = false;
            panel.alpha = 0f;
            panel.gameObject.SetActive(false);
        }

        Time.timeScale = 1f;

        if (!IntroCutscenePlayer.SkipAutoPlayForTests)
            yield return IntroCutscenePlayer.PlayPostBossInterludeBlocking(this);

        SceneManager.LoadScene("Stage2_SunburnRidge");
    }

    private void Leave(string scene)
    {
        if (leavingScene) return;
        leavingScene = true;
        if (continueJourney != null) continueJourney.interactable = false;
        if (retry != null) retry.interactable = false;
        if (menu != null) menu.interactable = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(scene);
    }

    private void OnDestroy()
    {
        GameSettingsService.OnSettingsChanged -= RefreshContinueLabel;
        if (health) health.OnDied -= Lose;
        if (boss) boss.Defeated -= Win;
        if (finished) Time.timeScale = 1f;
    }
}
