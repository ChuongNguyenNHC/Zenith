using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class BossOutcomeOverlay : MonoBehaviour
{
    private static readonly Color RankAGold = new Color32(229, 169, 60, 255);

    public PlayerHealth health;
    public LavaBossController boss;
    public CanvasGroup panel;
    public Button retry, menu;
    public Button continueJourney { get; private set; }
    public Button respawnAtBonfire { get; private set; }
    public TMP_Text title;

    public float FightDurationSeconds { get; private set; }
    public int PerfectParryCount { get; private set; }
    public int PerfectAvoidCount { get; private set; }
    public int StructureBreakCount { get; private set; }
    public string ComputedRank => ComputeRank(FightDurationSeconds, PerfectParryCount, PerfectAvoidCount, StructureBreakCount);
    public RectTransform StatsPanelRoot { get; private set; }
    public TMP_Text StatsSummaryText { get; private set; }

    private PlayerController player;
    private bool finished;
    private bool lastOutcomeVictory;
    private float revealDelay;
    private bool modalShown;
    private bool leavingScene;
    private TMP_Text retryLabel;
    private TMP_Text continueLabel;
    private TMP_Text respawnLabel;
    private TMP_Text statsHeaderText;
    private TMP_Text rankCaptionText;
    private TMP_Text rankValueText;
    private Image rankAccentBar;
    private RectTransform outcomeCardRect;
    private RectTransform sealRect;
    private RectTransform dividerRect;
    private Vector2 outcomeBaseSize;
    private Vector2 sealBasePos, sealBaseSize;
    private Vector2 titleBasePos, titleBaseSize;
    private Vector2 dividerBasePos;
    private Vector2 retryBasePos, retryBaseSize;
    private Vector2 menuBasePos, menuBaseSize;

    public bool Visible => finished;

    public static string ComputeRank(float elapsedSeconds, int parries, int avoids, int structureBreaks)
    {
        int defenseActions = parries + avoids;
        if ((defenseActions >= 6 && elapsedSeconds <= 180f) || (structureBreaks >= 2 && defenseActions >= 4))
            return "S";
        if (defenseActions >= 3 || structureBreaks >= 1)
            return "A";
        return "B";
    }

    public static string FormatDuration(float elapsedSeconds)
    {
        int totalSeconds = Mathf.Max(0, Mathf.FloorToInt(elapsedSeconds));
        return $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }

    private void Start()
    {
        player = health != null ? health.GetComponent<PlayerController>() : null;
        if (player == null) player = FindAnyObjectByType<PlayerController>();

        if (health != null) health.OnDied += Lose;
        if (boss != null)
        {
            boss.Defeated += Win;
            boss.OnStructureBreak += HandleStructureBreak;
        }
        if (player != null)
        {
            player.OnParryVisual += HandleParryVisual;
            player.OnPerfectAvoidVisual += HandlePerfectAvoidVisual;
        }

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
        EnsureVictoryStatsCard();
        if (StatsPanelRoot != null) StatsPanelRoot.gameObject.SetActive(false);

        RefreshLocalizedUI();
        if (panel != null && !panel.gameObject.activeSelf) panel.alpha = 0f;
        GameSettingsService.OnSettingsChanged += RefreshLocalizedUI;
        LocalizationService.OnLanguageChanged += RefreshLocalizedUI;
    }

    private void CacheBaseLayout()
    {
        outcomeCardRect = ResolveCardContainer();
        if (outcomeCardRect != null)
        {
            outcomeBaseSize = outcomeCardRect.sizeDelta;
            sealRect = outcomeCardRect.Find("Seal") as RectTransform;
            dividerRect = outcomeCardRect.Find("Divider") as RectTransform;
            if (sealRect != null)
            {
                sealBasePos = sealRect.anchoredPosition;
                sealBaseSize = sealRect.sizeDelta;
            }
            if (dividerRect != null)
            {
                dividerBasePos = dividerRect.anchoredPosition;
            }
        }
        if (title != null)
        {
            titleBasePos = title.rectTransform.anchoredPosition;
            titleBaseSize = title.rectTransform.sizeDelta;
        }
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

    private RectTransform ResolveCardContainer()
    {
        if (title != null && title.transform.parent is RectTransform titleParent)
            return titleParent;
        if (retry != null && retry.transform.parent is RectTransform retryParent)
            return retryParent;
        return panel != null ? panel.transform as RectTransform : null;
    }

    private void HandleParryVisual()
    {
        if (!finished) PerfectParryCount++;
    }

    private void HandlePerfectAvoidVisual()
    {
        if (!finished) PerfectAvoidCount++;
    }

    private void HandleStructureBreak()
    {
        if (!finished) StructureBreakCount++;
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
            respawnAtBonfire.onClick.AddListener(LeaveToBonfire);
            respawnAtBonfire.gameObject.SetActive(false);
        }
    }

    private void EnsureVictoryStatsCard()
    {
        if (StatsPanelRoot != null) return;
        var container = ResolveCardContainer();
        if (container == null) return;

        var cardGo = new GameObject("VictoryStatsCard", typeof(RectTransform), typeof(Image));
        cardGo.transform.SetParent(container, false);
        StatsPanelRoot = cardGo.GetComponent<RectTransform>();
        StatsPanelRoot.anchorMin = new Vector2(0.5f, 0.5f);
        StatsPanelRoot.anchorMax = new Vector2(0.5f, 0.5f);
        StatsPanelRoot.pivot = new Vector2(0.5f, 0.5f);
        StatsPanelRoot.anchoredPosition = new Vector2(0f, -24f);
        StatsPanelRoot.sizeDelta = new Vector2(660f, 136f);

        var cardBg = cardGo.GetComponent<Image>();
        ZenithInkTheme.ApplyInkCard(cardBg, ZenithInkTheme.ObsidianSurface);
        cardBg.raycastTarget = false;

        ZenithInkTheme.AddInkSplashAccent(StatsPanelRoot, ZenithInkTheme.Vermilion, 6f);

        // Subtle top & bottom ink borders
        CreateCardHairline(StatsPanelRoot, "TopBorder", 1f, 0f, -1f, ZenithInkTheme.InkBorderSubtle);
        CreateCardHairline(StatsPanelRoot, "BottomBorder", 0f, 1f, 0f, ZenithInkTheme.InkBorderSubtle);

        // Header label (top-left)
        var headerGo = new GameObject("VictoryStatsHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
        headerGo.transform.SetParent(StatsPanelRoot, false);
        var headerRt = headerGo.GetComponent<RectTransform>();
        headerRt.anchorMin = new Vector2(0f, 1f);
        headerRt.anchorMax = new Vector2(1f, 1f);
        headerRt.pivot = new Vector2(0f, 1f);
        headerRt.offsetMin = new Vector2(24f, -34f);
        headerRt.offsetMax = new Vector2(-148f, -10f);
        statsHeaderText = headerGo.GetComponent<TextMeshProUGUI>();
        ZenithInkTheme.ApplyFont(statsHeaderText, heading: true);
        statsHeaderText.fontSize = 16f;
        statsHeaderText.characterSpacing = 3f;
        statsHeaderText.color = ZenithInkTheme.Vermilion;
        statsHeaderText.alignment = TextAlignmentOptions.Left;
        statsHeaderText.raycastTarget = false;

        // Summary metrics text (left body)
        var summaryGo = new GameObject("VictoryStatsSummary", typeof(RectTransform), typeof(TextMeshProUGUI));
        summaryGo.transform.SetParent(StatsPanelRoot, false);
        var summaryRt = summaryGo.GetComponent<RectTransform>();
        summaryRt.anchorMin = new Vector2(0f, 0f);
        summaryRt.anchorMax = new Vector2(1f, 1f);
        summaryRt.pivot = new Vector2(0f, 0.5f);
        summaryRt.offsetMin = new Vector2(24f, 12f);
        summaryRt.offsetMax = new Vector2(-148f, -36f);
        StatsSummaryText = summaryGo.GetComponent<TextMeshProUGUI>();
        ZenithInkTheme.ApplyFont(StatsSummaryText, heading: false);
        StatsSummaryText.fontSize = 20f;
        StatsSummaryText.enableAutoSizing = true;
        StatsSummaryText.fontSizeMin = 14f;
        StatsSummaryText.fontSizeMax = 21f;
        StatsSummaryText.lineSpacing = 12f;
        StatsSummaryText.color = ZenithInkTheme.BoneIvory;
        StatsSummaryText.alignment = TextAlignmentOptions.MidlineLeft;
        StatsSummaryText.richText = true;
        StatsSummaryText.raycastTarget = false;

        // Rank badge (right side)
        var rankGo = new GameObject("RankBadge", typeof(RectTransform), typeof(Image));
        rankGo.transform.SetParent(StatsPanelRoot, false);
        var rankRt = rankGo.GetComponent<RectTransform>();
        rankRt.anchorMin = new Vector2(1f, 0.5f);
        rankRt.anchorMax = new Vector2(1f, 0.5f);
        rankRt.pivot = new Vector2(1f, 0.5f);
        rankRt.anchoredPosition = new Vector2(-18f, 0f);
        rankRt.sizeDelta = new Vector2(114f, 104f);
        var rankBg = rankGo.GetComponent<Image>();
        ZenithInkTheme.ApplyInkCard(rankBg, ZenithInkTheme.ObsidianSlot);
        rankBg.raycastTarget = false;

        rankAccentBar = CreateCardHairline(rankRt, "RankAccent", 1f, 0f, -3f, ZenithInkTheme.Vermilion);

        var rankCapGo = new GameObject("RankCaption", typeof(RectTransform), typeof(TextMeshProUGUI));
        rankCapGo.transform.SetParent(rankRt, false);
        var rankCapRt = rankCapGo.GetComponent<RectTransform>();
        rankCapRt.anchorMin = new Vector2(0f, 1f);
        rankCapRt.anchorMax = new Vector2(1f, 1f);
        rankCapRt.pivot = new Vector2(0.5f, 1f);
        rankCapRt.offsetMin = new Vector2(4f, -30f);
        rankCapRt.offsetMax = new Vector2(-4f, -8f);
        rankCaptionText = rankCapGo.GetComponent<TextMeshProUGUI>();
        ZenithInkTheme.ApplyFont(rankCaptionText, heading: false);
        rankCaptionText.fontSize = 13f;
        rankCaptionText.characterSpacing = 2f;
        rankCaptionText.color = ZenithInkTheme.AshMuted;
        rankCaptionText.alignment = TextAlignmentOptions.Center;
        rankCaptionText.raycastTarget = false;

        var rankValGo = new GameObject("RankValue", typeof(RectTransform), typeof(TextMeshProUGUI));
        rankValGo.transform.SetParent(rankRt, false);
        var rankValRt = rankValGo.GetComponent<RectTransform>();
        rankValRt.anchorMin = new Vector2(0f, 0f);
        rankValRt.anchorMax = new Vector2(1f, 1f);
        rankValRt.pivot = new Vector2(0.5f, 0.5f);
        rankValRt.offsetMin = new Vector2(4f, 6f);
        rankValRt.offsetMax = new Vector2(-4f, -26f);
        rankValueText = rankValGo.GetComponent<TextMeshProUGUI>();
        ZenithInkTheme.ApplyFont(rankValueText, heading: true);
        rankValueText.fontSize = 52f;
        rankValueText.color = ZenithInkTheme.Vermilion;
        rankValueText.alignment = TextAlignmentOptions.Center;
        rankValueText.raycastTarget = false;
    }

    private static Image CreateCardHairline(RectTransform parent, string name, float anchorY, float minOffsetY, float maxOffsetY, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, anchorY);
        rt.anchorMax = new Vector2(1f, anchorY);
        rt.pivot = new Vector2(0.5f, anchorY);
        rt.offsetMin = new Vector2(0f, minOffsetY);
        rt.offsetMax = new Vector2(0f, maxOffsetY);
        var img = go.GetComponent<Image>();
        img.sprite = ZenithInkTheme.GetSolidSprite();
        img.color = color;
        img.raycastTarget = false;
        return img;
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
        if (lastOutcomeVictory && StatsPanelRoot != null)
        {
            RefreshVictoryStatsText();
        }
    }

    private void RefreshVictoryStatsText()
    {
        bool isEn = GameSettingsService.Data?.languageCode == "en";
        string duration = FormatDuration(FightDurationSeconds);
        string rank = ComputedRank;

        if (statsHeaderText != null)
        {
            statsHeaderText.text = isEn ? "COMBAT RECORD" : "CHIẾN TÍCH GIAO PHONG";
        }
        if (StatsSummaryText != null)
        {
            StatsSummaryText.text = isEn
                ? $"<color={ZenithInkTheme.HexAsh}>FIGHT TIME</color>  <b>{duration}</b>     <color={ZenithInkTheme.HexAsh}>PERFECT PARRY</color>  <b>{PerfectParryCount}</b>\n" +
                  $"<color={ZenithInkTheme.HexAsh}>PERFECT AVOID</color>  <b>{PerfectAvoidCount}</b>     <color={ZenithInkTheme.HexAsh}>STRUCTURE BREAK</color>  <b>{StructureBreakCount}</b>"
                : $"<color={ZenithInkTheme.HexAsh}>THỜI GIAN</color>  <b>{duration}</b>     <color={ZenithInkTheme.HexAsh}>PHẢN ĐÒN CHUẨN</color>  <b>{PerfectParryCount}</b>\n" +
                  $"<color={ZenithInkTheme.HexAsh}>NÉ HOÀN HẢO</color>  <b>{PerfectAvoidCount}</b>     <color={ZenithInkTheme.HexAsh}>PHÁ TƯ THẾ</color>  <b>{StructureBreakCount}</b>";
        }
        if (rankCaptionText != null)
        {
            rankCaptionText.text = isEn ? "RANK" : "XẾP HẠNG";
        }
        if (rankValueText != null)
        {
            rankValueText.text = rank;
            Color rankColor = rank == "S" ? ZenithInkTheme.Vermilion : (rank == "A" ? RankAGold : ZenithInkTheme.BoneIvory);
            rankValueText.color = rankColor;
            if (rankAccentBar != null) rankAccentBar.color = rankColor;
        }
    }

    private void ConfigureButtonsForOutcome(bool isVictory)
    {
        if (continueJourney != null) continueJourney.gameObject.SetActive(isVictory);
        if (respawnAtBonfire != null) respawnAtBonfire.gameObject.SetActive(!isVictory);

        RefreshLocalizedUI();

        if (isVictory)
        {
            if (outcomeCardRect != null && (panel == null || outcomeCardRect != panel.transform))
            {
                outcomeCardRect.sizeDelta = new Vector2(Mathf.Max(outcomeBaseSize.x, 770f), Mathf.Max(outcomeBaseSize.y, 560f));
            }
            if (sealRect != null)
            {
                sealRect.anchoredPosition = new Vector2(0f, 198f);
                sealRect.sizeDelta = new Vector2(86f, 86f);
            }
            if (title != null)
            {
                title.rectTransform.anchoredPosition = new Vector2(0f, 108f);
                title.rectTransform.sizeDelta = new Vector2(titleBaseSize.x > 0f ? titleBaseSize.x : 680f, 78f);
            }
            if (dividerRect != null)
            {
                dividerRect.anchoredPosition = new Vector2(0f, 60f);
            }

            EnsureVictoryStatsCard();
            if (StatsPanelRoot != null)
            {
                StatsPanelRoot.anchoredPosition = new Vector2(0f, -24f);
                StatsPanelRoot.sizeDelta = new Vector2(660f, 136f);
                StatsPanelRoot.gameObject.SetActive(true);
            }
            RefreshVictoryStatsText();

            if (continueJourney != null && continueJourney.transform is RectTransform cRt)
            {
                cRt.anchoredPosition = new Vector2(0f, -138f);
                cRt.sizeDelta = new Vector2(420f, 56f);
            }
            if (retry != null && retry.transform is RectTransform rRt)
            {
                rRt.anchoredPosition = new Vector2(retryBasePos.x, -208f);
                rRt.sizeDelta = new Vector2(retryBaseSize.x, 56f);
            }
            if (menu != null && menu.transform is RectTransform mRt)
            {
                mRt.anchoredPosition = new Vector2(menuBasePos.x, -208f);
                mRt.sizeDelta = new Vector2(menuBaseSize.x, 56f);
            }
        }
        else
        {
            if (outcomeCardRect != null && (panel == null || outcomeCardRect != panel.transform) && outcomeBaseSize != Vector2.zero)
            {
                outcomeCardRect.sizeDelta = outcomeBaseSize;
            }
            if (sealRect != null && sealBaseSize != Vector2.zero)
            {
                sealRect.anchoredPosition = sealBasePos;
                sealRect.sizeDelta = sealBaseSize;
            }
            if (title != null && titleBaseSize != Vector2.zero)
            {
                title.rectTransform.anchoredPosition = titleBasePos;
                title.rectTransform.sizeDelta = titleBaseSize;
            }
            if (dividerRect != null)
            {
                dividerRect.anchoredPosition = dividerBasePos;
            }
            if (StatsPanelRoot != null)
            {
                StatsPanelRoot.gameObject.SetActive(false);
            }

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
        if (!finished)
        {
            if (Time.timeScale > 0f)
                FightDurationSeconds += Time.deltaTime;
            return;
        }

        if (leavingScene) return;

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
        if (boss != null)
        {
            boss.Defeated -= Win;
            boss.OnStructureBreak -= HandleStructureBreak;
        }
        if (player != null)
        {
            player.OnParryVisual -= HandleParryVisual;
            player.OnPerfectAvoidVisual -= HandlePerfectAvoidVisual;
        }
        if (finished) Time.timeScale = 1f;
    }
}
