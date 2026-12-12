using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Non-blocking Ink & Ember visual loot reveal overlay displaying framed item artwork/icon tiles
/// (accessory showcase + square icon slots for Gold, Tier I-III stones, and consumables)
/// instead of plain text lines. Driven by Time.unscaledDeltaTime.
/// </summary>
public class LootToastUI : MonoBehaviour
{
    public static LootToastUI Instance { get; private set; }

    [Header("UI Assets (Ink & Ember)")]
    [SerializeField] private TMP_FontAsset headerFont;
    [SerializeField] private TMP_FontAsset bodyFont;
    [SerializeField] private Sprite brushDividerSprite;
    [SerializeField] private Sprite sunCoinSprite;
    [SerializeField] private Sprite emberGlowSprite;
    [SerializeField] private float holdDuration = 3.6f;

    private static readonly Color InkBg = ZenithInkTheme.ObsidianPanel;
    private static readonly Color SlotBg = ZenithInkTheme.ObsidianSlot;
    private static readonly Color ShowcaseBg = ZenithInkTheme.ObsidianSurface;
    private static readonly Color Bone = ZenithInkTheme.BoneIvory;
    private static readonly Color Soft = ZenithInkTheme.SoftBone;
    private static readonly Color Ash = ZenithInkTheme.AshMuted;
    private static readonly Color AccentBone = ZenithInkTheme.CinderWhite;
    private static readonly Color Vermilion = ZenithInkTheme.Vermilion;
    private static readonly Color Jade = ZenithInkTheme.Jade;

    private CanvasGroup rootCanvasGroup;
    private RectTransform stackRoot;
    private readonly List<GameObject> activeCards = new List<GameObject>();

    public int ActiveToastCount => activeCards.Count;
    public int LastDisplayedTileCount { get; private set; }
    public LootGrantSummary LastDisplayedSummary { get; private set; }

    public static LootToastUI EnsureInstance(
        TMP_FontAsset header = null,
        TMP_FontAsset body = null,
        Sprite brushDivider = null,
        Sprite sunCoin = null,
        Sprite emberGlow = null)
    {
        if (Instance != null)
        {
            Instance.ApplyMissingAssets(header, body, brushDivider, sunCoin, emberGlow);
            return Instance;
        }
        var found = FindAnyObjectByType<LootToastUI>();
        if (found != null)
        {
            found.ApplyMissingAssets(header, body, brushDivider, sunCoin, emberGlow);
            return found;
        }
        var go = new GameObject("ZenithLootToastUI");
        var ui = go.AddComponent<LootToastUI>();
        ui.ApplyMissingAssets(header, body, brushDivider, sunCoin, emberGlow);
        return ui;
    }

    public void ConfigureAssets(TMP_FontAsset header, TMP_FontAsset body, Sprite brushDivider, Sprite sunCoin, Sprite emberGlow = null)
    {
        headerFont = header;
        bodyFont = body;
        brushDividerSprite = brushDivider;
        sunCoinSprite = sunCoin;
        if (emberGlow != null) emberGlowSprite = emberGlow;
    }

    private void ApplyMissingAssets(TMP_FontAsset header, TMP_FontAsset body, Sprite brushDivider, Sprite sunCoin, Sprite emberGlow)
    {
        if (headerFont == null && header != null) headerFont = header;
        if (bodyFont == null && body != null) bodyFont = body;
        if (brushDividerSprite == null && brushDivider != null) brushDividerSprite = brushDivider;
        if (sunCoinSprite == null && sunCoin != null) sunCoinSprite = sunCoin;
        if (emberGlowSprite == null && emberGlow != null) emberGlowSprite = emberGlow;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        ZenithInkTheme.ResolveFonts(ref headerFont, ref bodyFont);
        EnsureCanvas();
    }

    private void OnEnable()
    {
        PlayerInventoryService.OnLootGranted += HandleLootGranted;
    }

    private void OnDisable()
    {
        PlayerInventoryService.OnLootGranted -= HandleLootGranted;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (rootCanvasGroup == null) return;
        bool suppressed = PlayerController.IsInventoryOpenAny ||
            PauseMenuController.IsPaused ||
            AccessoryUpgradeUI.IsOpen ||
            MasterSkillLearnUI.IsOpen ||
            MasterNpcDialogueUI.IsOpen;
        rootCanvasGroup.alpha = suppressed ? 0f : 1f;
    }

    private void EnsureCanvas()
    {
        ZenithInkTheme.ResolveFonts(ref headerFont, ref bodyFont);
        if (brushDividerSprite == null) brushDividerSprite = ZenithInkTheme.GetBrushDividerSprite();
        if (sunCoinSprite == null) sunCoinSprite = ZenithInkTheme.GetSunCoinSprite();
        if (emberGlowSprite == null) emberGlowSprite = ZenithInkTheme.GetEmberGlowSprite();
        if (stackRoot != null) return;

        var canvasGo = new GameObject("LootToastCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 85;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        rootCanvasGroup = canvasGo.GetComponent<CanvasGroup>();
        rootCanvasGroup.interactable = false;
        rootCanvasGroup.blocksRaycasts = false;

        var stackGo = new GameObject("ToastStack", typeof(RectTransform), typeof(VerticalLayoutGroup));
        stackGo.transform.SetParent(canvasGo.transform, false);
        stackRoot = stackGo.GetComponent<RectTransform>();
        stackRoot.anchorMin = new Vector2(1f, 1f);
        stackRoot.anchorMax = new Vector2(1f, 1f);
        stackRoot.pivot = new Vector2(1f, 1f);
        stackRoot.anchoredPosition = new Vector2(-24f, -24f);
        stackRoot.sizeDelta = new Vector2(442f, 760f);

        var vlg = stackGo.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 12f;
        vlg.childAlignment = TextAnchor.UpperRight;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
    }

    private void HandleLootGranted(LootGrantSummary summary)
    {
        if (summary == null) return;
        EnsureCanvas();
        LastDisplayedSummary = summary;

        while (activeCards.Count >= 2)
        {
            if (activeCards[0] != null) Destroy(activeCards[0]);
            activeCards.RemoveAt(0);
        }

        StartCoroutine(ShowCardRoutine(summary));
    }

    private static string GetLocalizedTierLabel(ChestTier tier)
    {
        return tier switch
        {
            ChestTier.Rare => LocalizationService.Get("lootTierRare"),
            ChestTier.Boss => LocalizationService.Get("lootTierBoss"),
            _ => LocalizationService.Get("lootTierCommon")
        };
    }

    private static Color GetInkTierAccent(ChestTier tier)
    {
        return tier == ChestTier.Boss || tier == ChestTier.Rare ? Vermilion : Bone;
    }

    private IEnumerator ShowCardRoutine(LootGrantSummary summary)
    {
        Color accent = GetInkTierAccent(summary.Tier);

        var cardBorder = new GameObject("LootToastCard", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        cardBorder.transform.SetParent(stackRoot, false);
        activeCards.Add(cardBorder);

        var bg = cardBorder.GetComponent<Image>();
        ZenithInkTheme.ApplyInkCard(bg, InkBg, sliced: true);

        var cg = cardBorder.GetComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.interactable = false;
        cg.blocksRaycasts = false;

        var vlg = cardBorder.GetComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(18, 16, 14, 14);
        vlg.spacing = 10f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        cardBorder.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Top & left accent borders
        var leftStripe = MakeIgnoredImg(cardBorder.transform, "LeftStripe", accent);
        leftStripe.rectTransform.anchorMin = new Vector2(0f, 0f);
        leftStripe.rectTransform.anchorMax = new Vector2(0f, 1f);
        leftStripe.rectTransform.pivot = new Vector2(0f, 0.5f);
        leftStripe.rectTransform.sizeDelta = new Vector2(4f, 0f);

        var topLine = MakeIgnoredImg(cardBorder.transform, "TopLine", new Color(accent.r, accent.g, accent.b, 0.45f));
        topLine.rectTransform.anchorMin = new Vector2(0f, 1f);
        topLine.rectTransform.anchorMax = new Vector2(1f, 1f);
        topLine.rectTransform.pivot = new Vector2(0.5f, 1f);
        topLine.rectTransform.sizeDelta = new Vector2(0f, 1.5f);

        // Header
        var hdr = CreateText(cardBorder.transform, headerFont != null ? headerFont : bodyFont, 21f, accent, FontStyles.Bold);
        hdr.characterSpacing = 1.8f;
        hdr.text = $"{GetLocalizedTierLabel(summary.Tier)}  ·  <color=#EAE3D8>{summary.SourceTitle.ToUpperInvariant()}</color>";

        var divGo = new GameObject("Divider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        divGo.transform.SetParent(cardBorder.transform, false);
        divGo.GetComponent<LayoutElement>().preferredHeight = 2f;
        var divImg = divGo.GetComponent<Image>();
        divImg.color = new Color(accent.r, accent.g, accent.b, 0.65f);
        if (brushDividerSprite != null) divImg.sprite = brushDividerSprite;

        var tileTransforms = new List<RectTransform>();
        int tileCount = 0;

        // 1. Featured visual accessory showcase (actual relic artwork + level + dual stat chips)
        bool hasAccessory = !string.IsNullOrEmpty(summary.UnlockedAccessoryName);
        if (hasAccessory)
        {
            var featRt = BuildAccessoryShowcase(cardBorder.transform, summary);
            tileTransforms.Add(featRt);
            tileCount++;
        }
        else if (summary.ConvertedDuplicateAccessory)
        {
            var dup = CreateText(cardBorder.transform, bodyFont, 14f, Soft, FontStyles.Italic);
            dup.text = string.Format(LocalizationService.Get("lootDuplicateFmt"), summary.DuplicateAccessoryName, summary.DuplicateBonusGold);
        }

        // 2. Grid of visual item icon tiles (5 columns max, clean square Ink & Ember frames)
        var gridGo = new GameObject("LootItemTiles", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
        gridGo.transform.SetParent(cardBorder.transform, false);
        var grid = gridGo.GetComponent<GridLayoutGroup>();
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 5;
        grid.cellSize = new Vector2(74f, 92f);
        grid.spacing = new Vector2(9f, 9f);
        grid.childAlignment = TextAnchor.UpperLeft;
        gridGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var gridRt = gridGo.GetComponent<RectTransform>();

        if (summary.GoldAdded > 0)
        {
            var t = CreateItemTile(gridRt, Bone, $"+{summary.GoldAdded:N0}", LocalizationService.Get("lootGold"), false,
                iconRt => ItemIconRenderer.BuildGoldIcon(iconRt, sunCoinSprite));
            tileTransforms.Add(t);
            tileCount++;
        }
        if (summary.StoneTier1Added > 0)
        {
            var t = CreateItemTile(gridRt, Bone, $"×{summary.StoneTier1Added}", LocalizationService.Get("lootStone1"), false,
                iconRt => ItemIconRenderer.BuildStoneIcon(iconRt, 1));
            tileTransforms.Add(t);
            tileCount++;
        }
        if (summary.StoneTier2Added > 0)
        {
            var t = CreateItemTile(gridRt, Vermilion, $"×{summary.StoneTier2Added}", LocalizationService.Get("lootStone2"), false,
                iconRt => ItemIconRenderer.BuildStoneIcon(iconRt, 2));
            tileTransforms.Add(t);
            tileCount++;
        }
        if (summary.StoneTier3Added > 0)
        {
            var t = CreateItemTile(gridRt, AccentBone, $"×{summary.StoneTier3Added}", LocalizationService.Get("lootStone3"), false,
                iconRt => ItemIconRenderer.BuildStoneIcon(iconRt, 3));
            tileTransforms.Add(t);
            tileCount++;
        }
        for (int i = 0; i < summary.Consumables.Count; i++)
        {
            var c = summary.Consumables[i];
            int sIdx = c.SlotIndex;
            bool isFull = c.Added <= 0 && c.Overflow > 0;
            string qty = isFull ? LocalizationService.Get("lootFull") : $"×{c.Added}";
            Color borderCol = isFull ? Ash : Bone;
            var t = CreateItemTile(gridRt, borderCol, qty, LocalizationService.Get($"itemShort{Mathf.Clamp(sIdx, 0, 3)}"), isFull,
                iconRt => ItemIconRenderer.BuildConsumableIcon(iconRt, sIdx));
            tileTransforms.Add(t);
            tileCount++;
        }

        if (gridRt.childCount == 0)
        {
            gridGo.SetActive(false);
        }
        else if (gridRt.childCount >= 6)
        {
            // Keep up to 6 tiles on one crisp balanced horizontal row (no orphan second row!)
            grid.constraintCount = 6;
            grid.cellSize = new Vector2(63f, 82f);
            grid.spacing = new Vector2(6f, 8f);
        }
        LastDisplayedTileCount = tileCount;

        // Subtle footer hint when an accessory is unlocked
        if (hasAccessory)
        {
            string invKey = KeybindRebindService.GetDisplayLabel("Inventory", "Tab");
            var hint = CreateText(cardBorder.transform, bodyFont, 12.5f, Ash, FontStyles.Italic);
            hint.alignment = TextAlignmentOptions.MidlineRight;
            hint.text = string.Format(LocalizationService.Get("lootInspectHintFmt"), invKey);
        }

        // Slide + staggered tile pop-in animation
        var cardRt = cardBorder.GetComponent<RectTransform>();
        for (int i = 0; i < tileTransforms.Count; i++)
        {
            tileTransforms[i].localScale = Vector3.one * 0.72f;
        }

        float introDur = 0.28f;
        for (float elapsed = 0f; elapsed < introDur + tileTransforms.Count * 0.045f; elapsed += Time.unscaledDeltaTime)
        {
            if (cardBorder == null) yield break;
            float cardT = Mathf.Clamp01(elapsed / 0.20f);
            cg.alpha = 1f - Mathf.Pow(1f - cardT, 3f);
            cardRt.localScale = Vector3.one * Mathf.Lerp(0.95f, 1f, cg.alpha);

            for (int i = 0; i < tileTransforms.Count; i++)
            {
                float lt = Mathf.Clamp01((elapsed - i * 0.045f) / 0.22f);
                float c1 = 1.6f;
                float x = lt - 1f;
                float pop = lt <= 0f ? 0f : 1f + (c1 + 1f) * x * x * x + c1 * x * x;
                tileTransforms[i].localScale = Vector3.one * Mathf.LerpUnclamped(0.72f, 1f, pop);
            }
            yield return null;
        }
        if (cardBorder == null) yield break;
        cg.alpha = 1f;
        cardRt.localScale = Vector3.one;
        for (int i = 0; i < tileTransforms.Count; i++) tileTransforms[i].localScale = Vector3.one;

        float remaining = holdDuration + (hasAccessory ? 1.2f : 0f);
        while (remaining > 0f)
        {
            if (cardBorder == null) yield break;
            remaining -= Time.unscaledDeltaTime;
            yield return null;
        }

        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.35f)
        {
            if (cardBorder == null) yield break;
            cg.alpha = 1f - t;
            yield return null;
        }

        activeCards.Remove(cardBorder);
        if (cardBorder != null) Destroy(cardBorder);
    }

    private RectTransform BuildAccessoryShowcase(Transform parent, LootGrantSummary summary)
    {
        var borderGo = new GameObject("AccessoryShowcase", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        borderGo.transform.SetParent(parent, false);
        ZenithInkTheme.ApplyInkCard(borderGo.GetComponent<Image>(), ZenithInkTheme.InkRimSubtle, sliced: true);
        var le = borderGo.GetComponent<LayoutElement>();
        le.preferredHeight = 104f;
        var bRt = borderGo.GetComponent<RectTransform>();

        var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(bRt, false);
        ZenithInkTheme.ApplyInkCard(fillGo.GetComponent<Image>(), ShowcaseBg, sliced: true);
        var fRt = fillGo.GetComponent<RectTransform>();
        Stretch(fRt, 1.5f, 1.5f);

        // Left 84x84 framed relic artwork slot
        var artBorder = new GameObject("ArtFrame", typeof(RectTransform), typeof(Image));
        artBorder.transform.SetParent(fRt, false);
        ZenithInkTheme.ApplyInkCard(artBorder.GetComponent<Image>(), ZenithInkTheme.InkRimSubtle, sliced: true);
        var abRt = artBorder.GetComponent<RectTransform>();
        abRt.anchorMin = abRt.anchorMax = new Vector2(0f, 0.5f);
        abRt.pivot = new Vector2(0f, 0.5f);
        abRt.anchoredPosition = new Vector2(10f, 0f);
        abRt.sizeDelta = new Vector2(82f, 82f);

        var artBg = new GameObject("ArtBg", typeof(RectTransform), typeof(Image));
        artBg.transform.SetParent(abRt, false);
        artBg.GetComponent<Image>().color = new Color(0.06f, 0.055f, 0.068f, 1f);
        var bgRt = artBg.GetComponent<RectTransform>();
        Stretch(bgRt, 1.5f, 1.5f);

        // Soft ink-ember aura behind the relic sprite
        var glowGo = new GameObject("Aura", typeof(RectTransform), typeof(Image));
        glowGo.transform.SetParent(bgRt, false);
        var glowImg = glowGo.GetComponent<Image>();
        glowImg.color = new Color(Vermilion.r, Vermilion.g, Vermilion.b, emberGlowSprite != null ? 0.35f : 0.12f);
        if (emberGlowSprite != null) glowImg.sprite = emberGlowSprite;
        Stretch(glowImg.rectTransform, 2f, 2f);

        Sprite art = summary.UnlockedAccessoryArt;
        if (art != null)
        {
            var imgGo = new GameObject("Artwork", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(bgRt, false);
            var img = imgGo.GetComponent<Image>();
            img.sprite = art;
            img.preserveAspect = true;
            img.color = Color.white;
            Stretch(img.rectTransform, 4f, 4f);
        }
        else
        {
            var letter = CreateText(bgRt, headerFont != null ? headerFont : bodyFont, 38f, AccentBone, FontStyles.Bold);
            letter.alignment = TextAlignmentOptions.Center;
            letter.text = summary.UnlockedAccessoryName.Substring(0, 1);
            Stretch(letter.rectTransform);
        }

        // Level pill on top-right corner of artwork frame
        var lvGo = new GameObject("LvBadge", typeof(RectTransform), typeof(Image));
        lvGo.transform.SetParent(bgRt, false);
        lvGo.GetComponent<Image>().color = new Color(0.04f, 0.038f, 0.048f, 0.90f);
        var lvRt = lvGo.GetComponent<RectTransform>();
        lvRt.anchorMin = lvRt.anchorMax = new Vector2(1f, 1f);
        lvRt.pivot = new Vector2(1f, 1f);
        lvRt.sizeDelta = new Vector2(36f, 18f);
        var lvTxt = CreateText(lvRt, bodyFont, 11f, AccentBone, FontStyles.Bold);
        lvTxt.alignment = TextAlignmentOptions.Center;
        lvTxt.text = $"Lv.{summary.UnlockedAccessoryLevel}";
        Stretch(lvTxt.rectTransform);

        // Right metadata block
        var infoGo = new GameObject("Info", typeof(RectTransform));
        infoGo.transform.SetParent(fRt, false);
        var iRt = infoGo.GetComponent<RectTransform>();
        iRt.anchorMin = Vector2.zero;
        iRt.anchorMax = Vector2.one;
        iRt.offsetMin = new Vector2(104f, 8f);
        iRt.offsetMax = new Vector2(-10f, -8f);

        var tagDia = new GameObject("TagDiamond", typeof(RectTransform), typeof(Image));
        tagDia.transform.SetParent(iRt, false);
        tagDia.GetComponent<Image>().color = Jade;
        var tdRt = tagDia.GetComponent<RectTransform>();
        tdRt.anchorMin = tdRt.anchorMax = new Vector2(0f, 1f);
        tdRt.pivot = new Vector2(0.5f, 0.5f);
        tdRt.anchoredPosition = new Vector2(5f, -8f);
        tdRt.sizeDelta = new Vector2(6.5f, 6.5f);
        tdRt.localRotation = Quaternion.Euler(0f, 0f, 45f);

        var tag = CreateText(iRt, bodyFont, 11.5f, Jade, FontStyles.Bold);
        tag.characterSpacing = 1.8f;
        tag.text = LocalizationService.Get("lootUnlockAccessory");
        PinTop(tag.rectTransform, 0f, 16f);
        tag.rectTransform.offsetMin = new Vector2(14f, tag.rectTransform.offsetMin.y);

        var nameTxt = CreateText(iRt, headerFont != null ? headerFont : bodyFont, 22f, Bone, FontStyles.Bold);
        nameTxt.enableAutoSizing = true;
        nameTxt.fontSizeMin = 16f;
        nameTxt.fontSizeMax = 22f;
        nameTxt.text = summary.UnlockedAccessoryName;
        PinTop(nameTxt.rectTransform, 18f, 28f);

        var statsDia = new GameObject("StatDiamond", typeof(RectTransform), typeof(Image));
        statsDia.transform.SetParent(iRt, false);
        statsDia.GetComponent<Image>().color = Vermilion;
        var sdRt = statsDia.GetComponent<RectTransform>();
        sdRt.anchorMin = sdRt.anchorMax = new Vector2(0f, 1f);
        sdRt.pivot = new Vector2(0.5f, 0.5f);
        sdRt.anchoredPosition = new Vector2(4.5f, -57f);
        sdRt.sizeDelta = new Vector2(5.5f, 5.5f);
        sdRt.localRotation = Quaternion.Euler(0f, 0f, 45f);

        var statsTxt = CreateText(iRt, bodyFont, 12.2f, Soft, FontStyles.Bold);
        string s1 = summary.UnlockedAccessoryStat1 ?? string.Empty;
        string s2 = summary.UnlockedAccessoryStat2 ?? string.Empty;
        statsTxt.text = $"{s1}   <color={ZenithInkTheme.HexBone}>·</color>   {s2}";
        PinTop(statsTxt.rectTransform, 49f, 34f);
        statsTxt.rectTransform.offsetMin = new Vector2(13f, statsTxt.rectTransform.offsetMin.y);

        return bRt;
    }

    private RectTransform CreateItemTile(
        RectTransform parent,
        Color borderColor,
        string quantityText,
        string shortLabel,
        bool dimmed,
        System.Action<RectTransform> buildIcon)
    {
        var slotGo = new GameObject($"Tile_{shortLabel}", typeof(RectTransform));
        slotGo.transform.SetParent(parent, false);
        var sRt = slotGo.GetComponent<RectTransform>();

        // Framed icon box (scales cleanly for both 5-col 74x92 and 6-col 63x82 grids)
        var frameGo = new GameObject("Frame", typeof(RectTransform), typeof(Image));
        frameGo.transform.SetParent(sRt, false);
        ZenithInkTheme.ApplyInkCard(frameGo.GetComponent<Image>(), new Color(borderColor.r, borderColor.g, borderColor.b, dimmed ? 0.35f : 0.72f), sliced: true);
        var frRt = frameGo.GetComponent<RectTransform>();
        frRt.anchorMin = new Vector2(0f, 0.22f);
        frRt.anchorMax = new Vector2(1f, 1f);
        frRt.offsetMin = Vector2.zero;
        frRt.offsetMax = Vector2.zero;

        var innerGo = new GameObject("Inner", typeof(RectTransform), typeof(Image));
        innerGo.transform.SetParent(frRt, false);
        innerGo.GetComponent<Image>().color = SlotBg;
        var inRt = innerGo.GetComponent<RectTransform>();
        Stretch(inRt, 1.5f, 1.5f);

        // Subtle tinted bottom glow inside slot
        var glowGo = new GameObject("BottomTint", typeof(RectTransform), typeof(Image));
        glowGo.transform.SetParent(inRt, false);
        glowGo.GetComponent<Image>().color = new Color(borderColor.r, borderColor.g, borderColor.b, dimmed ? 0.04f : 0.16f);
        var gRt = glowGo.GetComponent<RectTransform>();
        gRt.anchorMin = new Vector2(0f, 0f);
        gRt.anchorMax = new Vector2(1f, 0.42f);
        gRt.offsetMin = Vector2.zero;
        gRt.offsetMax = Vector2.zero;

        // Icon container
        var iconGo = new GameObject("Icon", typeof(RectTransform));
        iconGo.transform.SetParent(inRt, false);
        var icRt = iconGo.GetComponent<RectTransform>();
        icRt.anchorMin = new Vector2(0.12f, 0.22f);
        icRt.anchorMax = new Vector2(0.88f, 0.94f);
        icRt.offsetMin = Vector2.zero;
        icRt.offsetMax = Vector2.zero;
        buildIcon?.Invoke(icRt);

        // Quantity badge anchored bottom-right inside frame
        var qBg = new GameObject("QtyBg", typeof(RectTransform), typeof(Image));
        qBg.transform.SetParent(inRt, false);
        qBg.GetComponent<Image>().color = new Color(0.03f, 0.028f, 0.036f, 0.88f);
        var qbRt = qBg.GetComponent<RectTransform>();
        qbRt.anchorMin = new Vector2(0f, 0f);
        qbRt.anchorMax = new Vector2(1f, 0f);
        qbRt.pivot = new Vector2(0.5f, 0f);
        qbRt.sizeDelta = new Vector2(0f, 19f);

        var qTxt = CreateText(qbRt, bodyFont, 12f, dimmed ? Ash : Bone, FontStyles.Bold);
        qTxt.alignment = TextAlignmentOptions.Center;
        qTxt.text = quantityText;
        Stretch(qTxt.rectTransform);

        // Short name below frame
        var lbl = CreateText(sRt, bodyFont, 11f, dimmed ? Ash : Soft, FontStyles.Normal);
        lbl.alignment = TextAlignmentOptions.Center;
        lbl.textWrappingMode = TextWrappingModes.NoWrap;
        lbl.overflowMode = TextOverflowModes.Ellipsis;
        lbl.text = shortLabel;
        lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
        lbl.rectTransform.anchorMax = new Vector2(1f, 0.22f);
        lbl.rectTransform.offsetMin = Vector2.zero;
        lbl.rectTransform.offsetMax = Vector2.zero;

        return sRt;
    }

    private static Image MakeIgnoredImg(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().ignoreLayout = true;
        var img = go.GetComponent<Image>();
        img.color = color;
        return img;
    }

    private static TextMeshProUGUI CreateText(Transform parent, TMP_FontAsset font, float size, Color color, FontStyles style)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var txt = go.GetComponent<TextMeshProUGUI>();
        TMP_FontAsset resolved = font != null ? font : ZenithInkTheme.BodyFont;
        if (resolved != null) txt.font = resolved;
        txt.fontSize = size;
        txt.color = color;
        txt.fontStyle = style;
        txt.richText = true;
        txt.textWrappingMode = TextWrappingModes.Normal;
        return txt;
    }

    private static void Stretch(RectTransform rt, float px = 0f, float py = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(px, py);
        rt.offsetMax = new Vector2(-px, -py);
    }

    private static void PinTop(RectTransform rt, float top, float height)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(0f, -(top + height));
        rt.offsetMax = new Vector2(0f, -top);
    }
}
