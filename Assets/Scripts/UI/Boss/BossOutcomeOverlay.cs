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
    public Button respawnAtBonfire { get; private set; }
    public TMP_Text title;

    private bool finished;
    private bool lastOutcomeVictory;
    private float revealDelay;
    private bool modalShown;
    private bool leavingScene;
    private TMP_Text retryLabel;
    private TMP_Text continueLabel;
    private TMP_Text respawnLabel;
    private Vector2 retryBasePos, retryBaseSize;
    private Vector2 menuBasePos, menuBaseSize;

    public bool Visible => finished;

    private void Start()
    {
        if (health != null) health.OnDied += Lose;
        if (boss != null) boss.Defeated += Win;

        if (retry != null)
        {
            retry.onClick.AddListener(() => Leave(SceneManager.GetActiveScene().name));
            CenterSkewLabel(retry);
        }
        if (menu != null)
        {
            menu.onClick.AddListener(() => Leave("MainMenu"));
            CenterSkewLabel(menu);
        }

        CacheBaseLayout();
        CreateContinueJourneyButton();
        CreateRespawnAtBonfireButton();
        if (retry != null)
        {
            retryLabel = retry.GetComponentInChildren<TMP_Text>(true);
            if (retryLabel != null)
            {
                var localized = retryLabel.GetComponent<LocalizedTMPText>();
                if (localized != null)
                {
                    localized.key = string.Empty;
                    Destroy(localized);
                }
            }
        }

        RefreshLocalizedUI();
        if (panel != null && !panel.gameObject.activeSelf) panel.alpha = 0f;
        GameSettingsService.OnSettingsChanged += RefreshLocalizedUI;
        LocalizationService.OnLanguageChanged += RefreshLocalizedUI;
    }

    private void CacheBaseLayout()
    {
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
        RefreshLocalizedUI();

        if (continueJourney != null)
        {
            continueJourney.onClick.RemoveAllListeners();
            continueJourney.onClick.AddListener(() =>
            {
                if (!leavingScene) StartCoroutine(ContinueJourneyRoutine());
            });
            continueJourney.gameObject.SetActive(false);
        }
    }

    private void CreateRespawnAtBonfireButton()
    {
        if (retry == null) return;
        var parent = retry.transform.parent;
        var go = Instantiate(retry.gameObject, parent, false);
        go.name = "respawnAtBonfire";
        go.transform.SetSiblingIndex(retry.transform.GetSiblingIndex());
        respawnAtBonfire = go.GetComponent<Button>();

        respawnLabel = go.GetComponentInChildren<TMP_Text>(true);
        if (respawnLabel != null)
        {
            var localized = respawnLabel.GetComponent<LocalizedTMPText>();
            if (localized != null)
            {
                localized.key = string.Empty;
                Destroy(localized);
            }
        }

        CenterSkewLabel(respawnAtBonfire);
        RefreshLocalizedUI();

        if (respawnAtBonfire != null)
        {
            respawnAtBonfire.onClick.RemoveAllListeners();
            respawnAtBonfire.onClick.AddListener(LeaveToBonfire);
            respawnAtBonfire.gameObject.SetActive(false);
        }
    }

    private void RefreshLocalizedUI()
    {
        bool isEn = GameSettingsService.Data?.languageCode == "en";
        if (continueLabel != null)
        {
            continueLabel.text = isEn ? "EPILOGUE  ·  TO BE CONTINUED" : "VĨ THANH  ·  CÒN TIẾP";
        }
        if (retryLabel != null)
        {
            retryLabel.text = lastOutcomeVictory
                ? (isEn ? "REMATCH" : "ĐẤU LẠI")
                : LocalizationService.Get("bossRetry");
        }
        if (respawnLabel != null)
        {
            respawnLabel.text = BonfireLocalization.Get("bossReviveAtBonfire");
        }
        if (finished && title != null)
        {
            title.text = LocalizationService.Get(lastOutcomeVictory ? "bossWin" : "bossLoss");
        }
    }

    private void ConfigureButtonsForOutcome(bool isVictory)
    {
        if (continueJourney != null) continueJourney.gameObject.SetActive(isVictory);
        if (respawnAtBonfire != null) respawnAtBonfire.gameObject.SetActive(!isVictory);

        RefreshLocalizedUI();

        if (isVictory)
        {
            if (continueJourney != null && continueJourney.transform is RectTransform cRt)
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
            if (respawnAtBonfire != null && respawnAtBonfire.transform is RectTransform bRt)
            {
                bRt.anchoredPosition = new Vector2(0f, -82f);
                bRt.sizeDelta = new Vector2(420f, 60f);
            }
            if (retry != null && retry.transform is RectTransform rRt)
            {
                rRt.anchoredPosition = new Vector2(retryBasePos.x, respawnAtBonfire != null ? -152f : retryBasePos.y);
                rRt.sizeDelta = new Vector2(retryBaseSize.x, respawnAtBonfire != null ? 58f : retryBaseSize.y);
            }
            if (menu != null && menu.transform is RectTransform mRt)
            {
                mRt.anchoredPosition = new Vector2(menuBasePos.x, respawnAtBonfire != null ? -152f : menuBasePos.y);
                mRt.sizeDelta = new Vector2(menuBaseSize.x, respawnAtBonfire != null ? 58f : menuBaseSize.y);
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
        if (finished) return;
        lastOutcomeVictory = true;
        ZenithProgressionState.MarkLavaBossDefeated();
        ConfigureButtonsForOutcome(true);
        Show("bossWin", cinematic && cinematic.FinisherPlaying ? 0f : .65f);
    }

    private void Lose()
    {
        if (finished) return;
        lastOutcomeVictory = false;
        ConfigureButtonsForOutcome(false);
        Show("bossLoss", 0.40f);
    }

    private void Show(string key, float dramaticDelay)
    {
        if (finished) return;
        finished = true;
        modalShown = false;
        revealDelay = dramaticDelay;
        if (title != null) title.text = LocalizationService.Get(key);

        if (PauseMenuController.Instance) PauseMenuController.Instance.enabled = false;
        if (health != null)
        {
            var input = health.GetComponent<PlayerInput>();
            if (input) input.DeactivateInput();
            var pc = health.GetComponent<PlayerController>();
            if (pc) pc.enabled = false;
        }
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
            if (panel != null)
            {
                panel.gameObject.SetActive(true);
                panel.alpha = 0f;
            }
            return;
        }

        if (panel != null)
        {
            panel.alpha = Mathf.MoveTowards(panel.alpha, 1f, Time.unscaledDeltaTime / 0.32f);
        }
    }

    private IEnumerator ContinueJourneyRoutine()
    {
        if (leavingScene) yield break;
        leavingScene = true;
        if (continueJourney != null) continueJourney.interactable = false;
        if (respawnAtBonfire != null) respawnAtBonfire.interactable = false;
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
            yield return ZenithRealtimeCutsceneDirector.PlayPostBossEpilogueBlocking(this);

        if (ZenithProgressionState.IsCampaignSession)
        {
            ZenithSaveService.SaveCurrentProgress(capturePlayerTransform: false);
        }

        SceneManager.LoadScene("MainMenu");
    }

    private void LeaveToBonfire()
    {
        if (leavingScene) return;
        leavingScene = true;
        if (continueJourney != null) continueJourney.interactable = false;
        if (respawnAtBonfire != null) respawnAtBonfire.interactable = false;
        if (retry != null) retry.interactable = false;
        if (menu != null) menu.interactable = false;
        BonfireCheckpointService.TryRespawnOutsideBossArena();
    }

    private void Leave(string scene)
    {
        if (leavingScene) return;
        leavingScene = true;
        if (continueJourney != null) continueJourney.interactable = false;
        if (respawnAtBonfire != null) respawnAtBonfire.interactable = false;
        if (retry != null) retry.interactable = false;
        if (menu != null) menu.interactable = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(scene);
    }

    private void OnDestroy()
    {
        GameSettingsService.OnSettingsChanged -= RefreshLocalizedUI;
        LocalizationService.OnLanguageChanged -= RefreshLocalizedUI;
        if (health != null) health.OnDied -= Lose;
        if (boss != null) boss.Defeated -= Win;
        if (finished) Time.timeScale = 1f;
    }
}
