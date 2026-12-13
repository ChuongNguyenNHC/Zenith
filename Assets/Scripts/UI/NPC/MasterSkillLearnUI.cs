using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Fullscreen Ink & Ember Skill Learning interface for Master NPC ("Sư phụ").
/// Launched from MasterNpcDialogueUI.OnLearnSkillSelected ("1. Học skill").
/// Features:
/// - Header: "TRUYỀN THỤ VÕ HỌC", learned counter (X/N), Gold balance, and [ESC] Back button.
/// - Left column: Martial-arts skill roster cards with InkWipe hover brush, custom icons, cost/status badges.
/// - Center column: Large floating skill emblem showcase with seal stamp animation and Master quote.
/// - Right column: Selected skill stats, mechanical breakdown, prerequisites, Gold cost, and Learn action.
/// </summary>
public class MasterSkillLearnUI : MonoBehaviour
{
    public static MasterSkillLearnUI Instance { get; private set; }
    public static bool IsOpen { get; private set; }

    [Header("UI Assets (Ink & Ember)")]
    [SerializeField] private TMP_FontAsset headerFont;
    [SerializeField] private TMP_FontAsset bodyFont;
    [SerializeField] private Sprite panelBevelSprite;
    [SerializeField] private Sprite skewFrameSprite;
    [SerializeField] private Sprite skewMaskSprite;
    [SerializeField] private Sprite brushDividerSprite;
    [SerializeField] private Sprite brushHoverSprite;
    [SerializeField] private Sprite sealVermilionSprite;
    [SerializeField] private Sprite sealMaskSprite;
    [SerializeField] private Sprite vignetteSprite;
    [SerializeField] private Sprite sunCoinIconSprite;
    [SerializeField] private Sprite emberGlowSprite;
    [SerializeField] private Sprite keycapSprite;
    [SerializeField] private Material inkWipeMaterial;

    // Ink & Ember Design Tokens (sourced from ZenithInkTheme — zero ForgedGold borders)
    private static readonly Color InkBackdrop = ZenithInkTheme.InkBackdrop;
    private static readonly Color InkDark = new Color(0.043f, 0.043f, 0.055f, 1f);
    private static readonly Color PanelBg = ZenithInkTheme.ObsidianPanel;
    private static readonly Color TileBg = ZenithInkTheme.ObsidianSlot;
    private static readonly Color TileSelected = ZenithInkTheme.ObsidianSelected;
    private static readonly Color TileLocked = new Color(0.035f, 0.035f, 0.045f, 0.84f);
    private static readonly Color Bone = ZenithInkTheme.BoneIvory;
    private static readonly Color Soft = ZenithInkTheme.SoftBone;
    private static readonly Color Ash = ZenithInkTheme.AshMuted;
    private static readonly Color Dimmed = ZenithInkTheme.DimBone;
    private static readonly Color Vermilion = ZenithInkTheme.Vermilion;
    private static readonly Color AccentBone = ZenithInkTheme.CinderWhite;
    private static readonly Color Jade = ZenithInkTheme.Jade;
    private static readonly Color CinderWhite = ZenithInkTheme.CinderWhite;
    private static readonly Color Hair = new Color(1f, 1f, 1f, 0.11f);
    private static readonly Color ActionBarLight = new Color(0.845f, 0.818f, 0.770f, 0.96f);
    private static readonly Color ActionBarDisabled = new Color(0.095f, 0.090f, 0.100f, 0.92f);

    private const string HexAccent = ZenithInkTheme.HexBone;
    private const string HexJade = ZenithInkTheme.HexJade;
    private const string HexAsh = ZenithInkTheme.HexAsh;
    private const string HexBone = ZenithInkTheme.HexBone;
    private const string HexVermilion = ZenithInkTheme.HexVermilion;

    private MasterNpcDialogueUI dialogueUI;
    private PlayerController activePlayer;

    private Canvas skillCanvas;
    private CanvasGroup skillGroup;
    private RectTransform windowRect;

    // Header
    private TMP_Text headerTitleText;
    private TMP_Text learnedCounterText;
    private TMP_Text goldBalanceText;
    private TMP_Text headerBackText;
    private TMP_Text categoryLabelText;
    private TMP_Text effectHeaderText;
    private TMP_Text costOwnedHeaderText;
    private TMP_Text costNeedHeaderText;
    private TMP_Text costRowNameText;
    private TMP_Text footerHintsText;

    // Left: Skill Roster Cards
    private RectTransform rosterContentRect;
    private readonly List<SkillCardView> cardViews = new List<SkillCardView>(8);

    // Center: Skill Emblem Showcase
    private Image showcaseGlowImage;
    private RectTransform showcaseArtworkRect;
    private Image showcaseIconImage;
    private GameObject showcaseFallbackRoot;
    private TMP_Text showcaseFallbackGlyph;
    private Image showcaseLearnedSealImage;
    private RectTransform showcaseLearnedSealRect;
    private TMP_Text masterQuoteText;

    // Right: Detail Panel
    private TMP_Text detailTierText;
    private TMP_Text detailStatusPillText;
    private TMP_Text detailNameText;
    private TMP_Text statDamageText;
    private TMP_Text statPostureText;
    private TMP_Text statCooldownText;
    private TMP_Text statRangeText;
    private TMP_Text detailEffectSummaryText;
    private TMP_Text detailDescriptionText;
    private GameObject prereqSectionObj;
    private Image prereqBulletImage;
    private TMP_Text prereqValueText;
    private GameObject costSectionObj;
    private TMP_Text costOwnedText;
    private TMP_Text costNeedText;
    private GameObject learnedLoadoutBoxObj;
    private TMP_Text learnedLoadoutStatusText;
    private TMP_Text statusToastText;

    // Action Bar
    private Button secondaryBtn;
    private Image secondaryBorder;
    private Image secondaryFill;
    private TMP_Text secondaryLabel;

    private Button primaryBtn;
    private Image primaryBorder;
    private Image primaryFill;
    private GameObject primaryCostGroupObj;
    private Image primaryCoinIcon;
    private TMP_Text primaryLabel;
    private TMP_Text primaryCostLabel;

    private int selectedSkillIndex;
    private int hoveredSkillIndex = -1;
    private float baseArtworkScale = 1f;
    private Vector2 showcaseAnchorBase = new Vector2(0f, 18f);

    private Coroutine animRoutine;
    private Coroutine swapRoutine;
    private Coroutine learnFlashRoutine;

    private sealed class SkillCardView
    {
        public RectTransform Root;
        public Image Border;
        public Image Fill;
        public Image HoverBrush;
        public Material HoverBrushMat;
        public float HoverAmount;
        public Image IconFrame;
        public Image IconImage;
        public TMP_Text FallbackGlyph;
        public GameObject EquippedDiamond;
        public TMP_Text TierLabel;
        public TMP_Text NameLabel;
        public TMP_Text SubLabel;
        public GameObject StatusPillBg;
        public Image StatusPillBorder;
        public TMP_Text StatusText;
        public GameObject CostGroup;
        public Image CostCoinIcon;
        public TMP_Text CostText;
    }

    public int SelectedSkillIndex => selectedSkillIndex;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsOpen = false;
        Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterSceneAutoAttach()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        TryAttachToExistingMasterNpc();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryAttachToExistingMasterNpc();
    }

    private static void TryAttachToExistingMasterNpc()
    {
        if (FindAnyObjectByType<MasterSkillLearnUI>(FindObjectsInactive.Include) != null) return;
        var dialogue = FindAnyObjectByType<MasterNpcDialogueUI>(FindObjectsInactive.Include);
        if (dialogue == null) return;
        dialogue.gameObject.AddComponent<MasterSkillLearnUI>();
    }

    public void ConfigureAssets(
        TMP_FontAsset headerFontAsset,
        TMP_FontAsset bodyFontAsset,
        Sprite panelBevel,
        Sprite skewFrame,
        Sprite skewMask,
        Sprite brushDivider,
        Sprite brushHover,
        Sprite sealVermilion,
        Sprite sealMask,
        Sprite vignette,
        Sprite sunCoin,
        Sprite emberGlow,
        Sprite keycap,
        Material inkWipe = null)
    {
        headerFont = headerFontAsset;
        bodyFont = bodyFontAsset;
        panelBevelSprite = panelBevel;
        skewFrameSprite = skewFrame;
        skewMaskSprite = skewMask;
        brushDividerSprite = brushDivider;
        brushHoverSprite = brushHover;
        sealVermilionSprite = sealVermilion;
        sealMaskSprite = sealMask;
        vignetteSprite = vignette;
        sunCoinIconSprite = sunCoin;
        emberGlowSprite = emberGlow;
        keycapSprite = keycap;
        if (inkWipe != null) inkWipeMaterial = inkWipe;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        dialogueUI = GetComponent<MasterNpcDialogueUI>();
        ResolveMissingAssetsFromSiblings();
        EnsureUI();
        SetVisibleImmediate(false);
    }

    private void OnEnable()
    {
        if (dialogueUI == null) dialogueUI = GetComponent<MasterNpcDialogueUI>();
        if (dialogueUI != null)
        {
            dialogueUI.OnLearnSkillSelected -= Open;
            dialogueUI.OnLearnSkillSelected += Open;
        }
        PlayerSkillService.OnSkillsChanged += HandleSkillsOrInventoryChanged;
        PlayerInventoryService.OnInventoryChanged += HandleSkillsOrInventoryChanged;
        GameSettingsService.OnSettingsChanged += HandleSkillsOrInventoryChanged;
        LocalizationService.OnLanguageChanged += HandleSkillsOrInventoryChanged;
    }

    private void OnDisable()
    {
        if (dialogueUI != null)
        {
            dialogueUI.OnLearnSkillSelected -= Open;
        }
        PlayerSkillService.OnSkillsChanged -= HandleSkillsOrInventoryChanged;
        PlayerInventoryService.OnInventoryChanged -= HandleSkillsOrInventoryChanged;
        GameSettingsService.OnSettingsChanged -= HandleSkillsOrInventoryChanged;
        LocalizationService.OnLanguageChanged -= HandleSkillsOrInventoryChanged;

        if (IsOpen)
        {
            IsOpen = false;
            MasterNpcDialogueUI.SetExternalSubPanelOpen(false);
            SetVisibleImmediate(false);
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < cardViews.Count; i++)
        {
            if (cardViews[i].HoverBrushMat != null)
            {
                Destroy(cardViews[i].HoverBrushMat);
            }
        }
        if (IsOpen)
        {
            IsOpen = false;
            MasterNpcDialogueUI.SetExternalSubPanelOpen(false);
        }
        if (Instance == this) Instance = null;
    }

    private void ResolveMissingAssetsFromSiblings()
    {
        // Copy Ink & Ember serialized asset refs from sibling MasterNpcDialogueUI / AccessoryUpgradeUI if needed
        if (dialogueUI != null)
        {
            CopyFieldIfNull(ref headerFont, dialogueUI, "headerFont");
            CopyFieldIfNull(ref bodyFont, dialogueUI, "bodyFont");
            CopyFieldIfNull(ref panelBevelSprite, dialogueUI, "panelBevelSprite");
            CopyFieldIfNull(ref skewFrameSprite, dialogueUI, "skewFrameSprite");
            CopyFieldIfNull(ref skewMaskSprite, dialogueUI, "skewMaskSprite");
            CopyFieldIfNull(ref brushDividerSprite, dialogueUI, "brushDividerSprite");
            CopyFieldIfNull(ref sealVermilionSprite, dialogueUI, "sealVermilionSprite");
            CopyFieldIfNull(ref keycapSprite, dialogueUI, "keycapSprite");
        }
        var upgrade = GetComponent<AccessoryUpgradeUI>();
        if (upgrade != null)
        {
            CopyFieldIfNull(ref headerFont, upgrade, "headerFont");
            CopyFieldIfNull(ref bodyFont, upgrade, "bodyFont");
            CopyFieldIfNull(ref panelBevelSprite, upgrade, "panelBevelSprite");
            CopyFieldIfNull(ref skewFrameSprite, upgrade, "skewFrameSprite");
            CopyFieldIfNull(ref skewMaskSprite, upgrade, "skewMaskSprite");
            CopyFieldIfNull(ref brushDividerSprite, upgrade, "brushDividerSprite");
            CopyFieldIfNull(ref brushHoverSprite, upgrade, "brushHoverSprite");
            CopyFieldIfNull(ref sealVermilionSprite, upgrade, "sealVermilionSprite");
            CopyFieldIfNull(ref sealMaskSprite, upgrade, "sealMaskSprite");
            CopyFieldIfNull(ref vignetteSprite, upgrade, "vignetteSprite");
            CopyFieldIfNull(ref sunCoinIconSprite, upgrade, "sunCoinIconSprite");
            CopyFieldIfNull(ref emberGlowSprite, upgrade, "emberGlowSprite");
        }

        ZenithInkTheme.ResolveFonts(ref headerFont, ref bodyFont);
        if (brushDividerSprite == null) brushDividerSprite = ZenithInkTheme.GetBrushDividerSprite();
        if (brushHoverSprite == null) brushHoverSprite = ZenithInkTheme.GetBrushHoverSprite();
        if (vignetteSprite == null) vignetteSprite = ZenithInkTheme.GetVignetteSprite();
        if (sunCoinIconSprite == null) sunCoinIconSprite = ZenithInkTheme.GetSunCoinSprite();
        if (emberGlowSprite == null) emberGlowSprite = ZenithInkTheme.GetEmberGlowSprite();
        if (panelBevelSprite == null) panelBevelSprite = ZenithInkTheme.GetPanelBevelSprite();
        if (sealVermilionSprite == null) sealVermilionSprite = ZenithInkTheme.GetSealVermilionSprite();
        if (keycapSprite == null) keycapSprite = ZenithInkTheme.GetKeycapSprite();
    }

    private static void CopyFieldIfNull<T>(ref T target, Component source, string fieldName) where T : UnityEngine.Object
    {
        if (target != null || source == null) return;
        var field = source.GetType().GetField(fieldName,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
        if (field != null && field.GetValue(source) is T val && val != null)
        {
            target = val;
        }
    }

    private void HandleSkillsOrInventoryChanged()
    {
        if (IsOpen && skillCanvas != null)
        {
            RefreshAllViews(animateShowcase: false);
        }
    }

    // =====================================================================
    // Update & Input
    // =====================================================================

    private void Update()
    {
        if (!IsOpen) return;

        UpdateHoverWipes(Time.unscaledDeltaTime);
        UpdateShowcaseMotion();

        if (Keyboard.current == null) return;

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }

        int skillCount = PlayerSkillService.AllSkills.Count;
        if (skillCount > 0)
        {
            if (Keyboard.current.upArrowKey.wasPressedThisFrame || Keyboard.current.wKey.wasPressedThisFrame)
            {
                SelectSkill((selectedSkillIndex - 1 + skillCount) % skillCount);
            }
            else if (Keyboard.current.downArrowKey.wasPressedThisFrame || Keyboard.current.sKey.wasPressedThisFrame)
            {
                SelectSkill((selectedSkillIndex + 1) % skillCount);
            }
        }

        if (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame)
        {
            ExecutePrimaryAction();
        }
    }

    private void UpdateHoverWipes(float udt)
    {
        for (int i = 0; i < cardViews.Count; i++)
        {
            var card = cardViews[i];
            float target = (i == hoveredSkillIndex || i == selectedSkillIndex) ? 1f : 0f;
            if (Mathf.Approximately(card.HoverAmount, target)) continue;
            card.HoverAmount = Mathf.MoveTowards(card.HoverAmount, target, udt / 0.18f);
            float eased = 1f - Mathf.Pow(1f - card.HoverAmount, 3f);

            if (card.HoverBrushMat != null)
            {
                card.HoverBrushMat.SetFloat("_WipeProgress", eased);
            }
            if (card.HoverBrush != null)
            {
                float maxAlpha = i == selectedSkillIndex ? 0.24f : 0.16f;
                Color baseCol = i == selectedSkillIndex ? Bone : Vermilion;
                card.HoverBrush.color = new Color(baseCol.r, baseCol.g, baseCol.b, eased * maxAlpha);
            }
        }
    }

    private void UpdateShowcaseMotion()
    {
        if (showcaseArtworkRect != null)
        {
            float bobY = Mathf.Sin(Time.unscaledTime * 1.35f) * 6f;
            Vector2 parallax = Vector2.zero;
            if (Mouse.current != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 mp = Mouse.current.position.ReadValue();
                float nx = Mathf.Clamp((mp.x / Screen.width) - 0.5f, -0.5f, 0.5f);
                float ny = Mathf.Clamp((mp.y / Screen.height) - 0.5f, -0.5f, 0.5f);
                parallax = new Vector2(-nx * 12f, -ny * 8f);
            }
            showcaseArtworkRect.anchoredPosition = showcaseAnchorBase + new Vector2(parallax.x, bobY + parallax.y);
            showcaseArtworkRect.localScale = Vector3.one * baseArtworkScale;
        }
    }

    // =====================================================================
    // Open / Close / Actions
    // =====================================================================

    public void Open()
    {
        if (IsOpen) return;
        ResolveMissingAssetsFromSiblings();
        EnsureUI();
        activePlayer = FindAnyObjectByType<PlayerController>();

        IsOpen = true;
        MasterNpcDialogueUI.SetExternalSubPanelOpen(true);
        if (dialogueUI != null) dialogueUI.HideTemporarilyForSubPanel();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (statusToastText != null) statusToastText.text = string.Empty;
        RefreshAllViews(animateShowcase: true);

        skillCanvas.gameObject.SetActive(true);
        skillGroup.interactable = true;
        skillGroup.blocksRaycasts = true;
        UIAudioHooks.Play(UISound.Click);

        if (animRoutine != null) StopCoroutine(animRoutine);
        animRoutine = StartCoroutine(AnimateWindow(open: true));
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        MasterNpcDialogueUI.SetExternalSubPanelOpen(false);
        UIAudioHooks.Play(UISound.PauseOpen);

        skillGroup.interactable = false;
        skillGroup.blocksRaycasts = false;

        if (animRoutine != null) StopCoroutine(animRoutine);
        animRoutine = StartCoroutine(AnimateWindow(open: false));

        if (dialogueUI != null)
        {
            dialogueUI.RestoreFromSubPanel();
        }
        else if (!PauseMenuController.IsPaused)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    public void SelectSkill(int index)
    {
        var skills = PlayerSkillService.AllSkills;
        if (index < 0 || index >= skills.Count) return;
        bool changed = selectedSkillIndex != index;
        if (changed) UIAudioHooks.Play(UISound.Hover);
        selectedSkillIndex = index;
        if (statusToastText != null) statusToastText.text = string.Empty;
        RefreshAllViews(animateShowcase: changed);
    }

    public void ExecutePrimaryAction()
    {
        var skill = CurrentSkill;
        if (skill == null) return;

        if (!PlayerSkillService.IsLearned(skill.skillId))
        {
            TryLearnSelected();
        }
    }

    public bool TryLearnSelected()
    {
        var skill = CurrentSkill;
        if (skill == null) return false;

        bool ok = PlayerSkillService.TryLearnSkill(skill.skillId, out string msg);
        if (!ok)
        {
            UIAudioHooks.Play(UISound.Error);
            ShowToast(msg, Vermilion);
            return false;
        }

        UIAudioHooks.Play(UISound.Confirm);
        ShowToast(msg, Jade);
        RefreshAllViews(animateShowcase: false);

        if (learnFlashRoutine != null) StopCoroutine(learnFlashRoutine);
        learnFlashRoutine = StartCoroutine(PlayLearnSealStampRoutine());
        return true;
    }

    private void ShowToast(string msg, Color color)
    {
        if (statusToastText == null) return;
        statusToastText.color = color;
        statusToastText.text = msg;
    }

    private SkillDefinitionSO CurrentSkill
    {
        get
        {
            var skills = PlayerSkillService.AllSkills;
            if (skills.Count == 0) return null;
            selectedSkillIndex = Mathf.Clamp(selectedSkillIndex, 0, skills.Count - 1);
            return skills[selectedSkillIndex];
        }
    }

    // =====================================================================
    // Refresh
    // =====================================================================

    private void RefreshAllViews(bool animateShowcase)
    {
        var skills = PlayerSkillService.AllSkills;
        EnsureCardCount(skills.Count);

        if (headerTitleText != null) headerTitleText.text = LocalizationService.Get("skillLearnTitle");
        if (headerBackText != null) headerBackText.text = LocalizationService.Get("skillLearnBtnBack");
        if (categoryLabelText != null) categoryLabelText.text = LocalizationService.Get("skillLearnCatHeader");
        if (effectHeaderText != null) effectHeaderText.text = LocalizationService.Get("skillLearnEffectHeader");
        if (costOwnedHeaderText != null) costOwnedHeaderText.text = LocalizationService.Get("upgOwnedHeader");
        if (costNeedHeaderText != null) costNeedHeaderText.text = LocalizationService.Get("upgNeedHeader");
        if (costRowNameText != null) costRowNameText.text = LocalizationService.Get("skillLearnCostName");
        if (footerHintsText != null) footerHintsText.text = LocalizationService.Get("skillLearnFooterHint");

        int learnedCount = PlayerSkillService.LearnedCount;
        if (learnedCounterText != null)
        {
            learnedCounterText.text = string.Format(LocalizationService.Get("skillLearnLearnedFmt"), learnedCount, skills.Count);
        }
        if (goldBalanceText != null)
        {
            goldBalanceText.text = $"{PlayerInventoryService.Gold:N0}";
        }

        RefreshSkillCards(skills);

        SkillDefinitionSO current = CurrentSkill;
        if (current != null)
        {
            RefreshShowcase(current, animateShowcase);
            RefreshDetailPanel(current);
        }
    }

    private void RefreshSkillCards(IReadOnlyList<SkillDefinitionSO> skills)
    {
        for (int i = 0; i < skills.Count && i < cardViews.Count; i++)
        {
            var skill = skills[i];
            var card = cardViews[i];
            bool selected = i == selectedSkillIndex;
            bool hovered = i == hoveredSkillIndex && !selected;
            bool learned = PlayerSkillService.IsLearned(skill.skillId);
            bool prereqOk = PlayerSkillService.ArePrerequisitesMet(skill.skillId, out _);
            bool affordable = PlayerInventoryService.Gold >= skill.goldCost;

            card.Border.color = selected
                ? Bone
                : (hovered ? new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.72f)
                    : (learned ? new Color(Jade.r, Jade.g, Jade.b, 0.60f)
                        : (prereqOk ? new Color(1f, 1f, 1f, 0.14f) : new Color(1f, 1f, 1f, 0.07f))));

            card.Fill.color = selected ? TileSelected : (prereqOk || learned ? TileBg : TileLocked);
            card.IconFrame.color = learned ? Jade : (selected ? Bone : new Color(1f, 1f, 1f, 0.20f));

            bool hasIcon = skill.icon != null;
            card.IconImage.gameObject.SetActive(hasIcon);
            card.FallbackGlyph.gameObject.SetActive(!hasIcon);
            if (hasIcon)
            {
                card.IconImage.sprite = skill.icon;
                card.IconImage.color = (learned || prereqOk) ? Color.white : new Color(0.45f, 0.43f, 0.45f, 0.72f);
            }
            else
            {
                card.FallbackGlyph.text = GetFallbackMonogram(skill.displayName);
                card.FallbackGlyph.color = learned ? AccentBone : (prereqOk ? Bone : Dimmed);
            }

            card.EquippedDiamond.SetActive(false);

            card.TierLabel.text = skill.tierTag;
            card.TierLabel.color = skill.goldCost >= 1000 ? Vermilion : (skill.goldCost >= 550 ? AccentBone : Ash);
            card.NameLabel.text = skill.displayName;
            card.NameLabel.color = (learned || prereqOk) ? Bone : Ash;

            if (learned)
            {
                card.SubLabel.text = string.Format(LocalizationService.Get("skillLearnSubLearnedFmt"), skill.cooldown);
                card.SubLabel.color = Jade;
            }
            else if (!prereqOk)
            {
                PlayerSkillService.ArePrerequisitesMet(skill.skillId, out string missing);
                card.SubLabel.text = string.Format(LocalizationService.Get("skillLearnReqFmt"), missing);
                card.SubLabel.color = new Color(Vermilion.r, Vermilion.g * 1.3f, Vermilion.b * 1.3f, 0.9f);
            }
            else
            {
                card.SubLabel.text = string.Format(LocalizationService.Get("skillLearnSubStatsFmt"), skill.hpDamage, skill.postureDamage, skill.cooldown);
                card.SubLabel.color = Soft;
            }

            if (learned)
            {
                card.CostGroup.SetActive(false);
                card.StatusPillBg.SetActive(true);
                card.StatusPillBorder.color = Jade;
                card.StatusText.text = LocalizationService.Get("skillLearnStatusLearned");
                card.StatusText.color = Jade;
            }
            else if (!prereqOk)
            {
                card.CostGroup.SetActive(false);
                card.StatusPillBg.SetActive(true);
                card.StatusPillBorder.color = Vermilion;
                card.StatusText.text = LocalizationService.Get("skillLearnStatusLocked");
                card.StatusText.color = Vermilion;
            }
            else
            {
                card.StatusPillBg.SetActive(false);
                card.CostGroup.SetActive(true);
                card.CostText.text = $"{skill.goldCost:N0}";
                card.CostText.color = affordable ? AccentBone : Vermilion;
                card.CostCoinIcon.color = affordable ? Color.white : new Color(0.8f, 0.4f, 0.4f, 0.8f);
            }
        }
    }

    private void RefreshShowcase(SkillDefinitionSO skill, bool animateSwap)
    {
        bool learned = PlayerSkillService.IsLearned(skill.skillId);
        bool prereqOk = PlayerSkillService.ArePrerequisitesMet(skill.skillId, out _);

        bool hasIcon = skill.icon != null;
        if (showcaseIconImage != null)
        {
            showcaseIconImage.gameObject.SetActive(hasIcon);
            if (hasIcon)
            {
                showcaseIconImage.sprite = skill.icon;
                showcaseIconImage.color = (learned || prereqOk) ? Color.white : new Color(0.38f, 0.36f, 0.40f, 0.82f);
            }
        }
        if (showcaseFallbackRoot != null)
        {
            showcaseFallbackRoot.SetActive(!hasIcon);
            if (!hasIcon && showcaseFallbackGlyph != null)
            {
                showcaseFallbackGlyph.text = GetFallbackMonogram(skill.displayName);
                showcaseFallbackGlyph.color = learned ? AccentBone : Bone;
            }
        }

        if (showcaseGlowImage != null)
        {
            Color glowCol = learned
                ? (skill.goldCost >= 1000 ? Vermilion : AccentBone)
                : (prereqOk ? new Color(Bone.r, Bone.g, Bone.b, 0.5f) : Ash);
            float alpha = learned ? 0.24f : (prereqOk ? 0.14f : 0.06f);
            showcaseGlowImage.color = new Color(glowCol.r, glowCol.g, glowCol.b, alpha);
        }

        if (showcaseLearnedSealImage != null)
        {
            showcaseLearnedSealImage.gameObject.SetActive(learned);
        }

        if (masterQuoteText != null)
        {
            masterQuoteText.text = string.IsNullOrEmpty(skill.masterQuote)
                ? string.Empty
                : $"\"{skill.masterQuote}\"";
        }

        if (animateSwap && gameObject.activeInHierarchy)
        {
            if (swapRoutine != null) StopCoroutine(swapRoutine);
            swapRoutine = StartCoroutine(PlayShowcaseSwapRoutine());
        }
    }

    private void RefreshDetailPanel(SkillDefinitionSO skill)
    {
        bool learned = PlayerSkillService.IsLearned(skill.skillId);
        bool prereqOk = PlayerSkillService.ArePrerequisitesMet(skill.skillId, out string missingPrereqs);

        detailTierText.text = skill.tierTag.ToUpperInvariant();
        detailNameText.text = skill.displayName;

        if (learned)
        {
            detailStatusPillText.text = $"<color={HexJade}><b>{LocalizationService.Get("skillLearnDetailLearned")}</b></color>";
        }
        else if (!prereqOk)
        {
            detailStatusPillText.text = $"<color={HexVermilion}><b>{LocalizationService.Get("skillLearnDetailLocked")}</b></color>";
        }
        else
        {
            detailStatusPillText.text = $"<color={HexAsh}>{LocalizationService.Get("skillLearnDetailUnlearned")}</color>";
        }

        // 2-column combat stats
        string dmgExtra = skill.piercesGuard ? $" <color={HexVermilion}>{LocalizationService.Get("skillLearnPierce")}</color>" : string.Empty;
        statDamageText.text = $"<color={HexAsh}>{LocalizationService.Get("skillLearnStatDmg")}</color>  <color={HexBone}><b>{skill.hpDamage:0}</b></color>{dmgExtra}";
        statPostureText.text = $"<color={HexAsh}>{LocalizationService.Get("skillLearnStatPosture")}</color>  <color={HexAccent}><b>{skill.postureDamage:0}</b></color>";
        statCooldownText.text = $"<color={HexAsh}>{LocalizationService.Get("skillLearnStatCd")}</color>  <color={HexBone}><b>{skill.cooldown:0.#}s</b></color>";

        string reachLabel = skill.aoeRadius > 0.05f
            ? string.Format(LocalizationService.Get("skillLearnAoeFmt"), skill.aoeRadius)
            : string.Format(LocalizationService.Get("skillLearnLungeFmt"), skill.lungeRange);
        if (skill.startupInvulnDuration > 0.01f)
            reachLabel += $"  •  {string.Format(LocalizationService.Get("skillLearnEvadeFmt"), skill.startupInvulnDuration)}";
        else if (skill.grantsHyperArmor)
            reachLabel += $"  •  <color={HexAccent}><b>{LocalizationService.Get("skillLearnHyperArmor")}</b></color>";
        statRangeText.text = $"<color={HexAsh}>{LocalizationService.Get("skillLearnStatRange")}</color>  {reachLabel}";

        detailEffectSummaryText.text = skill.effectSummary;
        detailDescriptionText.text = skill.description;

        // Prerequisite row
        bool hasPrereqs = skill.prerequisiteSkillIds != null && skill.prerequisiteSkillIds.Length > 0;
        prereqSectionObj.SetActive(hasPrereqs);
        if (hasPrereqs)
        {
            if (prereqOk)
            {
                var names = new List<string>(skill.prerequisiteSkillIds.Length);
                for (int i = 0; i < skill.prerequisiteSkillIds.Length; i++)
                {
                    var req = PlayerSkillService.FindSkill(skill.prerequisiteSkillIds[i]);
                    names.Add(req != null ? req.displayName : skill.prerequisiteSkillIds[i]);
                }
                prereqBulletImage.color = Jade;
                prereqValueText.text = $"<color={HexAsh}>{LocalizationService.Get("skillLearnPrereqLabel")}</color>  <color={HexJade}><b>{string.Format(LocalizationService.Get("skillLearnPrereqMetFmt"), string.Join(", ", names))}</b></color>";
            }
            else
            {
                prereqBulletImage.color = Vermilion;
                prereqValueText.text = $"<color={HexAsh}>{LocalizationService.Get("skillLearnPrereqLabel")}</color>  <color={HexVermilion}><b>{string.Format(LocalizationService.Get("skillLearnPrereqNeedFmt"), missingPrereqs)}</b></color>";
            }
        }

        // Cost vs Loadout Section
        if (!learned)
        {
            costSectionObj.SetActive(true);
            learnedLoadoutBoxObj.SetActive(false);

            int gold = PlayerInventoryService.Gold;
            bool affordable = gold >= skill.goldCost;
            costOwnedText.text = $"{gold:N0}";
            costOwnedText.color = affordable ? Bone : Vermilion;
            costNeedText.text = $"{skill.goldCost:N0}";
            costNeedText.color = AccentBone;

            bool canLearn = PlayerSkillService.CanLearn(skill.skillId, out _);
            secondaryBtn.gameObject.SetActive(true);
            secondaryBtn.interactable = true;
            secondaryBorder.color = new Color(1f, 1f, 1f, 0.22f);
            secondaryFill.color = TileBg;
            secondaryLabel.color = Bone;
            secondaryLabel.text = LocalizationService.Get("skillLearnBtnBack");

            primaryBtn.interactable = true;
            primaryBorder.color = canLearn ? Bone : new Color(1f, 1f, 1f, 0.12f);
            primaryFill.color = canLearn ? ActionBarLight : ActionBarDisabled;
            Color pCol = canLearn ? InkDark : Ash;
            primaryLabel.color = pCol;
            primaryLabel.text = canLearn
                ? LocalizationService.Get("skillLearnBtnLearn")
                : (!prereqOk ? LocalizationService.Get("skillLearnBtnLocked") : LocalizationService.Get("skillLearnBtnNoGold"));
            if (primaryCostGroupObj != null) primaryCostGroupObj.SetActive(true);
            primaryCoinIcon.gameObject.SetActive(true);
            primaryCoinIcon.color = canLearn ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.65f);
            primaryCostLabel.gameObject.SetActive(true);
            primaryCostLabel.text = $"{skill.goldCost:N0}";
            primaryCostLabel.color = pCol;
        }
        else
        {
            costSectionObj.SetActive(false);
            learnedLoadoutBoxObj.SetActive(true);
            learnedLoadoutStatusText.text = $"<color={HexJade}><b>{LocalizationService.Get("skillLearnDoneBox")}</b></color>";

            secondaryBtn.gameObject.SetActive(true);
            secondaryBtn.interactable = true;
            secondaryBorder.color = new Color(1f, 1f, 1f, 0.22f);
            secondaryFill.color = TileBg;
            secondaryLabel.color = Bone;
            secondaryLabel.text = LocalizationService.Get("skillLearnBtnBack");

            primaryBtn.interactable = false;
            primaryBorder.color = Jade;
            primaryFill.color = new Color(0.09f, 0.18f, 0.14f, 0.95f);
            primaryLabel.color = Jade;
            primaryLabel.text = LocalizationService.Get("skillLearnBtnDone");
            if (primaryCostGroupObj != null) primaryCostGroupObj.SetActive(false);
            primaryCoinIcon.gameObject.SetActive(false);
            primaryCostLabel.gameObject.SetActive(false);
        }
    }

    // =====================================================================
    // Animations
    // =====================================================================

    private IEnumerator PlayShowcaseSwapRoutine()
    {
        baseArtworkScale = 0.94f;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.18f)
        {
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            baseArtworkScale = Mathf.Lerp(0.94f, 1f, eased);
            yield return null;
        }
        baseArtworkScale = 1f;
    }

    private IEnumerator PlayLearnSealStampRoutine()
    {
        if (showcaseLearnedSealImage != null)
        {
            showcaseLearnedSealImage.gameObject.SetActive(true);
        }
        Color baseGlow = showcaseGlowImage != null ? showcaseGlowImage.color : AccentBone;
        Color basePrimaryFill = primaryFill != null ? primaryFill.color : AccentBone;

        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.28f)
        {
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float pulse = Mathf.Sin(t * Mathf.PI);

            if (showcaseLearnedSealRect != null)
            {
                showcaseLearnedSealRect.localScale = Vector3.one * Mathf.Lerp(1.45f, 1f, eased);
            }
            if (showcaseGlowImage != null)
            {
                showcaseGlowImage.color = Color.Lerp(baseGlow, new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.52f), pulse);
            }
            if (primaryFill != null)
            {
                primaryFill.color = Color.Lerp(basePrimaryFill, CinderWhite, pulse * 0.45f);
            }
            baseArtworkScale = 1f + pulse * 0.08f;
            yield return null;
        }

        if (showcaseLearnedSealRect != null) showcaseLearnedSealRect.localScale = Vector3.one;
        if (showcaseGlowImage != null) showcaseGlowImage.color = baseGlow;
        if (primaryFill != null) primaryFill.color = basePrimaryFill;
        baseArtworkScale = 1f;
    }

    private IEnumerator AnimateWindow(bool open)
    {
        float from = open ? 0f : skillGroup.alpha;
        float target = open ? 1f : 0f;

        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.18f)
        {
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            skillGroup.alpha = Mathf.Lerp(from, target, eased);
            if (windowRect != null)
            {
                float scale = open ? Mathf.Lerp(0.985f, 1f, eased) : Mathf.Lerp(1f, 0.99f, eased);
                windowRect.localScale = Vector3.one * scale;
            }
            yield return null;
        }

        skillGroup.alpha = target;
        if (windowRect != null) windowRect.localScale = Vector3.one;
        if (!open) skillCanvas.gameObject.SetActive(false);
    }

    private void SetVisibleImmediate(bool visible)
    {
        if (skillGroup != null)
        {
            skillGroup.alpha = visible ? 1f : 0f;
            skillGroup.interactable = visible;
            skillGroup.blocksRaycasts = visible;
        }
        if (skillCanvas != null) skillCanvas.gameObject.SetActive(visible);
    }

    // =====================================================================
    // UI Construction (Ink & Ember 3-Zone Composition)
    // =====================================================================

    private void EnsureUI()
    {
        if (skillCanvas != null) return;

        Transform existing = transform.Find("SuFuSkillLearnCanvas");
        if (existing != null)
        {
            Destroy(existing.gameObject);
        }

        if (FindAnyObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            es.transform.SetParent(transform, false);
        }

        var canvasObj = new GameObject("SuFuSkillLearnCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        canvasObj.transform.SetParent(transform, false);

        skillCanvas = canvasObj.GetComponent<Canvas>();
        skillCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        skillCanvas.sortingOrder = 55;

        var scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        skillGroup = canvasObj.GetComponent<CanvasGroup>();
        skillGroup.alpha = 0f;
        skillGroup.interactable = false;
        skillGroup.blocksRaycasts = false;

        var canvasRt = canvasObj.GetComponent<RectTransform>();

        var backdrop = MakeImg(canvasRt, "Backdrop", InkBackdrop);
        Stretch(backdrop.rectTransform);
        if (vignetteSprite != null)
        {
            var vig = MakeImg(canvasRt, "BackdropVignette", new Color(0f, 0f, 0f, 0.86f), vignetteSprite);
            Stretch(vig.rectTransform);
        }

        var winObj = CreateUi("SkillLearnWindow", canvasRt);
        windowRect = winObj.GetComponent<RectTransform>();
        windowRect.anchorMin = windowRect.anchorMax = windowRect.pivot = new Vector2(0.5f, 0.5f);
        windowRect.anchoredPosition = Vector2.zero;
        windowRect.sizeDelta = new Vector2(1760f, 960f);

        BuildHeader(windowRect);

        var body = CreateUi("Body", windowRect).GetComponent<RectTransform>();
        body.anchorMin = Vector2.zero;
        body.anchorMax = Vector2.one;
        body.offsetMin = new Vector2(0f, 12f);
        body.offsetMax = new Vector2(0f, -86f);

        BuildLeftRoster(body);
        BuildCenterShowcase(body);
        BuildRightDetail(body);
    }

    private void BuildHeader(RectTransform parent)
    {
        var header = CreateUi("TopBar", parent).GetComponent<RectTransform>();
        SetTop(header, 0f, 70f);

        var accent = MakeImg(header, "TitleAccent", Vermilion);
        accent.rectTransform.anchorMin = accent.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        accent.rectTransform.pivot = new Vector2(0f, 0.5f);
        accent.rectTransform.anchoredPosition = new Vector2(0f, 2f);
        accent.rectTransform.sizeDelta = new Vector2(4f, 34f);

        headerTitleText = MakeTxt(header, "Title", headerFont, 34f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, 5f);
        headerTitleText.text = LocalizationService.Get("skillLearnTitle");
        headerTitleText.rectTransform.anchorMin = new Vector2(0f, 0f);
        headerTitleText.rectTransform.anchorMax = new Vector2(0f, 1f);
        headerTitleText.rectTransform.pivot = new Vector2(0f, 0.5f);
        headerTitleText.rectTransform.anchoredPosition = new Vector2(20f, 0f);
        headerTitleText.rectTransform.sizeDelta = new Vector2(480f, 0f);

        learnedCounterText = MakeTxt(header, "LearnedCounter", bodyFont, 17f, Soft, TextAlignmentOptions.MidlineRight, FontStyles.Normal, 1.5f);
        learnedCounterText.rectTransform.anchorMin = learnedCounterText.rectTransform.anchorMax = learnedCounterText.rectTransform.pivot = new Vector2(1f, 0.5f);
        learnedCounterText.rectTransform.anchoredPosition = new Vector2(-345f, 1f);
        learnedCounterText.rectTransform.sizeDelta = new Vector2(240f, 36f);

        var goldGroup = CreateUi("GoldIndicator", header).GetComponent<RectTransform>();
        goldGroup.anchorMin = goldGroup.anchorMax = goldGroup.pivot = new Vector2(1f, 0.5f);
        goldGroup.anchoredPosition = new Vector2(-175f, 1f);
        goldGroup.sizeDelta = new Vector2(145f, 34f);

        var coinHolder = CreateUi("CoinIcon", goldGroup).GetComponent<RectTransform>();
        coinHolder.anchorMin = coinHolder.anchorMax = coinHolder.pivot = new Vector2(0f, 0.5f);
        coinHolder.anchoredPosition = new Vector2(0f, 0f);
        coinHolder.sizeDelta = new Vector2(28f, 28f);
        ItemIconRenderer.BuildGoldIcon(coinHolder, sunCoinIconSprite);

        goldBalanceText = MakeTxt(goldGroup, "GoldText", bodyFont, 22f, AccentBone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        Stretch(goldBalanceText.rectTransform);
        goldBalanceText.rectTransform.offsetMin = new Vector2(36f, 0f);

        var closeBorder = MakeImg(header, "BtnClose", new Color(1f, 1f, 1f, 0.18f));
        closeBorder.raycastTarget = true;
        closeBorder.rectTransform.anchorMin = closeBorder.rectTransform.anchorMax = closeBorder.rectTransform.pivot = new Vector2(1f, 0.5f);
        closeBorder.rectTransform.anchoredPosition = new Vector2(0f, 1f);
        closeBorder.rectTransform.sizeDelta = new Vector2(148f, 38f);
        var closeFill = MakeImg(closeBorder.rectTransform, "Fill", TileBg);
        Stretch(closeFill.rectTransform, 1.5f, 1.5f);
        var closeBtn = closeBorder.gameObject.AddComponent<Button>();
        closeBtn.transition = Selectable.Transition.None;
        closeBtn.onClick.AddListener(Close);
        headerBackText = MakeTxt(closeFill.rectTransform, "Label", bodyFont, 14f, Bone, TextAlignmentOptions.Center, FontStyles.Bold, 1.5f);
        headerBackText.text = LocalizationService.Get("skillLearnBtnBack");
        Stretch(headerBackText.rectTransform);
        AddHover(closeBorder.gameObject,
            () => { closeBorder.color = Vermilion; closeFill.color = new Color(0.20f, 0.08f, 0.07f, 0.96f); UIAudioHooks.Play(UISound.Hover); },
            () => { closeBorder.color = new Color(1f, 1f, 1f, 0.18f); closeFill.color = TileBg; });

        var div = MakeImg(parent, "HeaderDivider", new Color(Vermilion.r, Vermilion.g, Vermilion.b, brushDividerSprite != null ? 0.65f : 0.35f), brushDividerSprite);
        SetTop(div.rectTransform, 72f, brushDividerSprite != null ? 5f : 1f);
    }

    private void BuildLeftRoster(RectTransform body)
    {
        var left = CreateUi("LeftColumn", body).GetComponent<RectTransform>();
        left.anchorMin = new Vector2(0f, 0f);
        left.anchorMax = new Vector2(0f, 1f);
        left.pivot = new Vector2(0f, 0.5f);
        left.offsetMin = new Vector2(0f, 0f);
        left.offsetMax = new Vector2(464f, 0f);

        categoryLabelText = MakeTxt(left, "CategoryLabel", bodyFont, 15f, Bone, TextAlignmentOptions.Center, FontStyles.Bold, 4f);
        categoryLabelText.text = LocalizationService.Get("skillLearnCatHeader");
        SetTop(categoryLabelText.rectTransform, 6f, 26f);

        var catLine = MakeImg(left, "CategoryRule", new Color(1f, 1f, 1f, 0.16f));
        SetTop(catLine.rectTransform, 38f, 1f);

        var catHighlight = MakeImg(left, "CategoryUnderline", Vermilion);
        catHighlight.rectTransform.anchorMin = catHighlight.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        catHighlight.rectTransform.pivot = new Vector2(0.5f, 1f);
        catHighlight.rectTransform.anchoredPosition = new Vector2(0f, -37f);
        catHighlight.rectTransform.sizeDelta = new Vector2(116f, 2f);

        // Scrollable roster container so >6 skills stay crisp if added later
        var scrollGo = CreateUi("RosterScroll", left);
        var scrollRt = scrollGo.GetComponent<RectTransform>();
        Stretch(scrollRt);
        scrollRt.offsetMax = new Vector2(0f, -54f);
        var scrollImg = scrollGo.AddComponent<Image>();
        scrollImg.color = Color.clear;
        var mask = scrollGo.AddComponent<RectMask2D>();

        var scrollRect = scrollGo.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.scrollSensitivity = 28f;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;

        var contentGo = CreateUi("Content", scrollRt);
        rosterContentRect = contentGo.GetComponent<RectTransform>();
        rosterContentRect.anchorMin = new Vector2(0f, 1f);
        rosterContentRect.anchorMax = new Vector2(1f, 1f);
        rosterContentRect.pivot = new Vector2(0.5f, 1f);
        rosterContentRect.anchoredPosition = Vector2.zero;
        rosterContentRect.sizeDelta = new Vector2(0f, 700f);

        var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 12f;
        vlg.padding = new RectOffset(0, 4, 2, 8);
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var fitter = contentGo.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scrollRect.viewport = scrollRt;
        scrollRect.content = rosterContentRect;

        cardViews.Clear();
    }

    private void EnsureCardCount(int count)
    {
        if (rosterContentRect == null) return;
        while (cardViews.Count < count)
        {
            cardViews.Add(CreateSkillCard(rosterContentRect, cardViews.Count));
        }
        for (int i = 0; i < cardViews.Count; i++)
        {
            cardViews[i].Root.gameObject.SetActive(i < count);
        }
    }

    private SkillCardView CreateSkillCard(RectTransform parent, int index)
    {
        var cardGo = CreateUi($"SkillCard_{index}", parent);
        var rt = cardGo.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(0f, 118f);
        var le = cardGo.AddComponent<LayoutElement>();
        le.preferredHeight = 118f;

        var border = cardGo.AddComponent<Image>();
        border.color = new Color(1f, 1f, 1f, 0.14f);
        border.raycastTarget = true;

        var fill = MakeImg(rt, "Fill", TileBg);
        Stretch(fill.rectTransform, 1.5f, 1.5f);

        Image hoverBrush = null;
        Material hoverMat = null;
        if (brushHoverSprite != null)
        {
            hoverBrush = MakeImg(fill.rectTransform, "InkWipeBrush", new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0f), brushHoverSprite);
            Stretch(hoverBrush.rectTransform);
            if (inkWipeMaterial != null)
            {
                hoverMat = new Material(inkWipeMaterial);
                hoverMat.SetFloat("_WipeProgress", 0f);
                hoverBrush.material = hoverMat;
            }
        }
        else
        {
            hoverBrush = MakeImg(fill.rectTransform, "InkWipeBrush", new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0f));
            Stretch(hoverBrush.rectTransform);
        }

        // Left square icon slot
        var iconFrame = MakeImg(fill.rectTransform, "IconFrame", new Color(1f, 1f, 1f, 0.20f));
        iconFrame.rectTransform.anchorMin = iconFrame.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        iconFrame.rectTransform.pivot = new Vector2(0f, 0.5f);
        iconFrame.rectTransform.anchoredPosition = new Vector2(12f, 0f);
        iconFrame.rectTransform.sizeDelta = new Vector2(86f, 86f);

        var iconBg = MakeImg(iconFrame.rectTransform, "Bg", new Color(0.11f, 0.11f, 0.135f, 1f));
        Stretch(iconBg.rectTransform, 1.5f, 1.5f);

        if (emberGlowSprite != null)
        {
            var innerGlow = MakeImg(iconBg.rectTransform, "InnerGlow", new Color(0.32f, 0.34f, 0.40f, 0.28f), emberGlowSprite);
            innerGlow.preserveAspect = true;
            Stretch(innerGlow.rectTransform, 4f, 4f);
        }

        var iconImg = MakeImg(iconBg.rectTransform, "Icon", Color.white);
        iconImg.preserveAspect = true;
        Stretch(iconImg.rectTransform, 5f, 5f);

        var fbGlyph = MakeTxt(iconBg.rectTransform, "Fallback", headerFont, 32f, AccentBone, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(fbGlyph.rectTransform);

        // Equipped diamond marker top-left of icon
        var eqDia = MakeImg(iconFrame.rectTransform, "EquippedDiamond", Vermilion);
        eqDia.rectTransform.anchorMin = eqDia.rectTransform.anchorMax = eqDia.rectTransform.pivot = new Vector2(0f, 1f);
        eqDia.rectTransform.anchoredPosition = new Vector2(5f, -5f);
        eqDia.rectTransform.sizeDelta = new Vector2(14f, 14f);
        var eqInner = MakeImg(eqDia.rectTransform, "Inner", Bone);
        eqInner.rectTransform.anchorMin = eqInner.rectTransform.anchorMax = eqInner.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        eqInner.rectTransform.sizeDelta = new Vector2(5f, 5f);
        eqInner.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        eqDia.gameObject.SetActive(false);

        // Center text block
        var tierLbl = MakeTxt(fill.rectTransform, "Tier", bodyFont, 11.5f, Ash, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, 1.5f);
        tierLbl.rectTransform.anchorMin = new Vector2(0f, 0.68f);
        tierLbl.rectTransform.anchorMax = new Vector2(1f, 0.94f);
        tierLbl.rectTransform.offsetMin = new Vector2(112f, 0f);
        tierLbl.rectTransform.offsetMax = new Vector2(-100f, 0f);

        var nameLbl = MakeTxt(fill.rectTransform, "Name", headerFont, 24f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, 0.5f);
        nameLbl.textWrappingMode = TextWrappingModes.NoWrap;
        nameLbl.enableAutoSizing = true;
        nameLbl.fontSizeMin = 17f;
        nameLbl.fontSizeMax = 24f;
        nameLbl.rectTransform.anchorMin = new Vector2(0f, 0.34f);
        nameLbl.rectTransform.anchorMax = new Vector2(1f, 0.70f);
        nameLbl.rectTransform.offsetMin = new Vector2(112f, 0f);
        nameLbl.rectTransform.offsetMax = new Vector2(-102f, 0f);

        var subLbl = MakeTxt(fill.rectTransform, "Sub", bodyFont, 12.8f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        subLbl.textWrappingMode = TextWrappingModes.NoWrap;
        subLbl.overflowMode = TextOverflowModes.Ellipsis;
        subLbl.rectTransform.anchorMin = new Vector2(0f, 0.08f);
        subLbl.rectTransform.anchorMax = new Vector2(1f, 0.34f);
        subLbl.rectTransform.offsetMin = new Vector2(112f, 0f);
        subLbl.rectTransform.offsetMax = new Vector2(-100f, 0f);

        // Right status pill (ĐÃ HỌC / [Z] / KHÓA)
        var pillBorder = MakeImg(fill.rectTransform, "StatusPill", Jade);
        pillBorder.rectTransform.anchorMin = pillBorder.rectTransform.anchorMax = pillBorder.rectTransform.pivot = new Vector2(1f, 0.5f);
        pillBorder.rectTransform.anchoredPosition = new Vector2(-12f, 0f);
        pillBorder.rectTransform.sizeDelta = new Vector2(78f, 28f);
        var pillIn = MakeImg(pillBorder.rectTransform, "In", InkDark);
        Stretch(pillIn.rectTransform, 1.5f, 1.5f);
        var pillTxt = MakeTxt(pillIn.rectTransform, "Txt", bodyFont, 12.5f, Jade, TextAlignmentOptions.Center, FontStyles.Bold, 1f);
        pillTxt.textWrappingMode = TextWrappingModes.NoWrap;
        pillTxt.enableAutoSizing = true;
        pillTxt.fontSizeMin = 10f;
        pillTxt.fontSizeMax = 12.5f;
        Stretch(pillTxt.rectTransform, 4f, 0f);

        // Right Gold cost group (when unlearned & unlocked)
        var costGo = CreateUi("CostGroup", fill.rectTransform);
        var costRt = costGo.GetComponent<RectTransform>();
        costRt.anchorMin = costRt.anchorMax = costRt.pivot = new Vector2(1f, 0.5f);
        costRt.anchoredPosition = new Vector2(-12f, 0f);
        costRt.sizeDelta = new Vector2(88f, 30f);

        var cCoin = MakeImg(costRt, "Coin", Color.white, sunCoinIconSprite);
        cCoin.preserveAspect = true;
        cCoin.rectTransform.anchorMin = cCoin.rectTransform.anchorMax = cCoin.rectTransform.pivot = new Vector2(0f, 0.5f);
        cCoin.rectTransform.anchoredPosition = new Vector2(0f, 0f);
        cCoin.rectTransform.sizeDelta = new Vector2(20f, 20f);
        if (sunCoinIconSprite == null) cCoin.color = AccentBone;

        var cTxt = MakeTxt(costRt, "Val", bodyFont, 16f, AccentBone, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        cTxt.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(cTxt.rectTransform);
        cTxt.rectTransform.offsetMin = new Vector2(22f, 0f);

        var btn = cardGo.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = border;
        btn.onClick.AddListener(() => SelectSkill(index));
        AddHover(cardGo,
            () => { hoveredSkillIndex = index; RefreshSkillCards(PlayerSkillService.AllSkills); },
            () => { if (hoveredSkillIndex == index) { hoveredSkillIndex = -1; RefreshSkillCards(PlayerSkillService.AllSkills); } });

        return new SkillCardView
        {
            Root = rt,
            Border = border,
            Fill = fill,
            HoverBrush = hoverBrush,
            HoverBrushMat = hoverMat,
            IconFrame = iconFrame,
            IconImage = iconImg,
            FallbackGlyph = fbGlyph,
            EquippedDiamond = eqDia.gameObject,
            TierLabel = tierLbl,
            NameLabel = nameLbl,
            SubLabel = subLbl,
            StatusPillBg = pillBorder.gameObject,
            StatusPillBorder = pillBorder,
            StatusText = pillTxt,
            CostGroup = costGo,
            CostCoinIcon = cCoin,
            CostText = cTxt
        };
    }

    private void BuildCenterShowcase(RectTransform body)
    {
        var center = CreateUi("CenterColumn", body).GetComponent<RectTransform>();
        center.anchorMin = new Vector2(0f, 0f);
        center.anchorMax = new Vector2(0f, 1f);
        center.pivot = new Vector2(0f, 0.5f);
        center.offsetMin = new Vector2(482f, 0f);
        center.offsetMax = new Vector2(1046f, 0f);

        var showcaseZone = CreateUi("ShowcaseZone", center).GetComponent<RectTransform>();
        showcaseZone.anchorMin = Vector2.zero;
        showcaseZone.anchorMax = Vector2.one;
        showcaseZone.offsetMin = Vector2.zero;
        showcaseZone.offsetMax = Vector2.zero;

        showcaseGlowImage = MakeImg(showcaseZone, "CenterGlow", new Color(0.36f, 0.38f, 0.44f, 0.20f), emberGlowSprite);
        showcaseGlowImage.preserveAspect = true;
        showcaseGlowImage.rectTransform.anchorMin = showcaseGlowImage.rectTransform.anchorMax = showcaseGlowImage.rectTransform.pivot = new Vector2(0.5f, 0.56f);
        showcaseGlowImage.rectTransform.anchoredPosition = showcaseAnchorBase;
        showcaseGlowImage.rectTransform.sizeDelta = new Vector2(540f, 540f);
        if (emberGlowSprite == null) showcaseGlowImage.color = Color.clear;

        // Framed floating Skill Emblem (0px rounded, beveled frame)
        var frameGo = CreateUi("EmblemHolder", showcaseZone);
        showcaseArtworkRect = frameGo.GetComponent<RectTransform>();
        showcaseArtworkRect.anchorMin = showcaseArtworkRect.anchorMax = showcaseArtworkRect.pivot = new Vector2(0.5f, 0.56f);
        showcaseArtworkRect.anchoredPosition = showcaseAnchorBase;
        showcaseArtworkRect.sizeDelta = new Vector2(330f, 330f);

        var frameBg = MakeImg(showcaseArtworkRect, "BevelBack", new Color(0.115f, 0.118f, 0.145f, 0.96f), panelBevelSprite, sliced: true);
        Stretch(frameBg.rectTransform);
        if (emberGlowSprite != null)
        {
            var emblemInnerGlow = MakeImg(showcaseArtworkRect, "EmblemInnerGlow", new Color(0.34f, 0.36f, 0.42f, 0.32f), emberGlowSprite);
            emblemInnerGlow.preserveAspect = true;
            Stretch(emblemInnerGlow.rectTransform, 14f, 14f);
        }
        var frameEdge = MakeImg(showcaseArtworkRect, "InkEdge", ZenithInkTheme.InkRimSubtle, panelBevelSprite, sliced: true);
        if (panelBevelSprite != null) frameEdge.fillCenter = false;
        else frameEdge.color = Color.clear;
        Stretch(frameEdge.rectTransform);

        showcaseIconImage = MakeImg(showcaseArtworkRect, "SkillIcon", Color.white);
        showcaseIconImage.preserveAspect = true;
        Stretch(showcaseIconImage.rectTransform, 18f, 18f);

        showcaseFallbackRoot = CreateUi("FallbackRoot", showcaseArtworkRect);
        Stretch(showcaseFallbackRoot.GetComponent<RectTransform>(), 18f, 18f);
        showcaseFallbackGlyph = MakeTxt(showcaseFallbackRoot.GetComponent<RectTransform>(), "Glyph", headerFont, 92f, AccentBone, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(showcaseFallbackGlyph.rectTransform);
        showcaseFallbackRoot.SetActive(false);

        // Learned Vermilion Seal Stamp in top-right corner of emblem
        showcaseLearnedSealImage = MakeImg(showcaseArtworkRect, "LearnedSeal", new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.94f), sealVermilionSprite);
        showcaseLearnedSealImage.preserveAspect = true;
        showcaseLearnedSealRect = showcaseLearnedSealImage.rectTransform;
        showcaseLearnedSealRect.anchorMin = showcaseLearnedSealRect.anchorMax = showcaseLearnedSealRect.pivot = new Vector2(1f, 1f);
        showcaseLearnedSealRect.anchoredPosition = new Vector2(18f, 18f);
        showcaseLearnedSealRect.sizeDelta = new Vector2(78f, 78f);
        if (sealVermilionSprite == null) showcaseLearnedSealImage.color = Color.clear;
        showcaseLearnedSealImage.gameObject.SetActive(false);

        masterQuoteText = MakeTxt(showcaseZone, "MasterQuote", bodyFont, 17.5f, Soft, TextAlignmentOptions.Center, FontStyles.Italic, 0f, 5f);
        masterQuoteText.rectTransform.anchorMin = new Vector2(0.06f, 0.08f);
        masterQuoteText.rectTransform.anchorMax = new Vector2(0.94f, 0.25f);
        masterQuoteText.rectTransform.offsetMin = Vector2.zero;
        masterQuoteText.rectTransform.offsetMax = Vector2.zero;
    }

    private void BuildRightDetail(RectTransform body)
    {
        var right = CreateUi("RightColumn", body).GetComponent<RectTransform>();
        right.anchorMin = new Vector2(0f, 0f);
        right.anchorMax = new Vector2(1f, 1f);
        right.offsetMin = new Vector2(1070f, 0f);
        right.offsetMax = Vector2.zero;

        detailTierText = MakeTxt(right, "TierTag", bodyFont, 14f, Ash, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, 2f);
        SetTop(detailTierText.rectTransform, 4f, 22f, 0f, 260f);

        detailStatusPillText = MakeTxt(right, "StatusTag", bodyFont, 14f, AccentBone, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        SetTop(detailStatusPillText.rectTransform, 4f, 22f, 240f, 0f);

        detailNameText = MakeTxt(right, "Name", headerFont, 42f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, 1f);
        detailNameText.textWrappingMode = TextWrappingModes.NoWrap;
        detailNameText.enableAutoSizing = true;
        detailNameText.fontSizeMin = 28f;
        detailNameText.fontSizeMax = 42f;
        SetTop(detailNameText.rectTransform, 30f, 52f);

        // 2x2 Combat Stats Grid with Ink Diamond markers
        statDamageText = BuildStatRow(right, "StatDmg", 96f, 0f, 340f);
        statPostureText = BuildStatRow(right, "StatPosture", 96f, 356f, 0f);
        statCooldownText = BuildStatRow(right, "StatCooldown", 132f, 0f, 340f);
        statRangeText = BuildStatRow(right, "StatRange", 132f, 356f, 0f);

        Hairline(right, 178f);

        // Mechanical Summary + Lore Description
        effectHeaderText = MakeTxt(right, "EffectHeader", bodyFont, 14.5f, AccentBone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, 2.5f);
        effectHeaderText.text = LocalizationService.Get("skillLearnEffectHeader");
        SetTop(effectHeaderText.rectTransform, 194f, 24f);

        detailEffectSummaryText = MakeTxt(right, "EffectSummary", bodyFont, 18f, Jade, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        detailEffectSummaryText.textWrappingMode = TextWrappingModes.NoWrap;
        detailEffectSummaryText.enableAutoSizing = true;
        detailEffectSummaryText.fontSizeMin = 13.5f;
        detailEffectSummaryText.fontSizeMax = 18f;
        SetTop(detailEffectSummaryText.rectTransform, 222f, 30f);

        detailDescriptionText = MakeTxt(right, "Description", bodyFont, 17.5f, Soft, TextAlignmentOptions.TopLeft, FontStyles.Normal, 0f, 7f);
        SetTop(detailDescriptionText.rectTransform, 262f, 124f);

        // Prerequisite row
        prereqSectionObj = CreateUi("PrereqRow", right);
        var pRt = prereqSectionObj.GetComponent<RectTransform>();
        SetTop(pRt, 396f, 34f);

        prereqBulletImage = MakeImg(pRt, "Dia", Vermilion);
        prereqBulletImage.rectTransform.anchorMin = prereqBulletImage.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        prereqBulletImage.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        prereqBulletImage.rectTransform.anchoredPosition = new Vector2(6f, 0f);
        prereqBulletImage.rectTransform.sizeDelta = new Vector2(9f, 9f);
        prereqBulletImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        prereqValueText = MakeTxt(pRt, "Val", bodyFont, 16.5f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        Stretch(prereqValueText.rectTransform);
        prereqValueText.rectTransform.offsetMin = new Vector2(24f, 0f);

        // Cost Section (anchored above action bar)
        costSectionObj = CreateUi("CostTable", right);
        var cSec = costSectionObj.GetComponent<RectTransform>();
        SetBottom(cSec, 136f, 92f);

        costOwnedHeaderText = MakeTxt(cSec, "HeadOwned", bodyFont, 14f, Ash, TextAlignmentOptions.Center, FontStyles.Normal);
        costOwnedHeaderText.text = LocalizationService.Get("upgOwnedHeader");
        SetRightCol(costOwnedHeaderText.rectTransform, 118f, 96f);
        ClampToTop(costOwnedHeaderText.rectTransform, 22f);

        costNeedHeaderText = MakeTxt(cSec, "HeadCost", bodyFont, 14f, Ash, TextAlignmentOptions.Center, FontStyles.Normal);
        costNeedHeaderText.text = LocalizationService.Get("upgNeedHeader");
        SetRightCol(costNeedHeaderText.rectTransform, 10f, 96f);
        ClampToTop(costNeedHeaderText.rectTransform, 22f);

        var headLine = MakeImg(cSec, "HeadLine", Hair);
        SetTop(headLine.rectTransform, 24f, 1f);

        var row = CreateUi("GoldCostRow", cSec).GetComponent<RectTransform>();
        SetTop(row, 32f, 46f);

        var rowCoin = CreateUi("Coin", row).GetComponent<RectTransform>();
        rowCoin.anchorMin = rowCoin.anchorMax = new Vector2(0f, 0.5f);
        rowCoin.pivot = new Vector2(0f, 0.5f);
        rowCoin.anchoredPosition = new Vector2(2f, 0f);
        rowCoin.sizeDelta = new Vector2(24f, 24f);
        ItemIconRenderer.BuildGoldIcon(rowCoin, sunCoinIconSprite);

        costRowNameText = MakeTxt(row, "Name", bodyFont, 18.5f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        costRowNameText.text = LocalizationService.Get("skillLearnCostName");
        Stretch(costRowNameText.rectTransform);
        costRowNameText.rectTransform.offsetMin = new Vector2(36f, 0f);
        costRowNameText.rectTransform.offsetMax = new Vector2(-224f, 0f);

        costOwnedText = MakeTxt(row, "Owned", bodyFont, 20f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        costOwnedText.textWrappingMode = TextWrappingModes.NoWrap;
        SetRightCol(costOwnedText.rectTransform, 118f, 96f);
        costNeedText = MakeTxt(row, "Need", bodyFont, 20f, AccentBone, TextAlignmentOptions.Center, FontStyles.Bold);
        costNeedText.textWrappingMode = TextWrappingModes.NoWrap;
        SetRightCol(costNeedText.rectTransform, 10f, 96f);

        var rowLine = MakeImg(row, "Line", new Color(1f, 1f, 1f, 0.06f));
        SetBottom(rowLine.rectTransform, 0f, 1f);

        // Learned Loadout Status Box (same bottom slot as CostTable when already learned)
        learnedLoadoutBoxObj = CreateUi("LearnedLoadoutBox", right);
        var lSec = learnedLoadoutBoxObj.GetComponent<RectTransform>();
        SetBottom(lSec, 136f, 92f);
        var lBg = MakeImg(lSec, "Bg", new Color(0.082f, 0.080f, 0.092f, 0.90f));
        Stretch(lBg.rectTransform);
        var lAccent = MakeImg(lBg.rectTransform, "Accent", Vermilion);
        lAccent.rectTransform.anchorMin = new Vector2(0f, 0f);
        lAccent.rectTransform.anchorMax = new Vector2(0f, 1f);
        lAccent.rectTransform.pivot = new Vector2(0f, 0.5f);
        lAccent.rectTransform.sizeDelta = new Vector2(3f, 0f);
        learnedLoadoutStatusText = MakeTxt(lBg.rectTransform, "Text", bodyFont, 16.5f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Normal, 0f, 5f);
        Stretch(learnedLoadoutStatusText.rectTransform, 18f, 8f);
        learnedLoadoutBoxObj.SetActive(false);

        // Status toast above Action Bar
        statusToastText = MakeTxt(right, "StatusToast", bodyFont, 15.5f, Jade, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetBottom(statusToastText.rectTransform, 102f, 24f);

        BuildActionBar(right);

        footerHintsText = MakeTxt(right, "FooterKeyHints", bodyFont, 13.5f, Ash, TextAlignmentOptions.MidlineRight, FontStyles.Normal);
        footerHintsText.text = LocalizationService.Get("skillLearnFooterHint");
        footerHintsText.textWrappingMode = TextWrappingModes.NoWrap;
        SetBottom(footerHintsText.rectTransform, 0f, 24f);
    }

    private TMP_Text BuildStatRow(RectTransform parent, string name, float topY, float padL, float padR)
    {
        var container = CreateUi(name, parent).GetComponent<RectTransform>();
        SetTop(container, topY, 32f, padL, padR);

        var dia = MakeImg(container, "Mark", Vermilion);
        dia.rectTransform.anchorMin = dia.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        dia.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        dia.rectTransform.anchoredPosition = new Vector2(6f, 0f);
        dia.rectTransform.sizeDelta = new Vector2(8f, 8f);
        dia.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        var txt = MakeTxt(container, "Txt", bodyFont, 18f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        txt.enableAutoSizing = true;
        txt.fontSizeMin = 13.5f;
        txt.fontSizeMax = 18f;
        Stretch(txt.rectTransform);
        txt.rectTransform.offsetMin = new Vector2(22f, 0f);
        return txt;
    }

    private void BuildActionBar(RectTransform parent)
    {
        // Secondary Button (27% width): Quay lại (when unlearned) or Tháo [E] (when learned)
        var secRt = CreateUi("BtnSecondary", parent).GetComponent<RectTransform>();
        secRt.anchorMin = new Vector2(0f, 0f);
        secRt.anchorMax = new Vector2(0.27f, 0f);
        secRt.pivot = new Vector2(0f, 0f);
        secRt.offsetMin = new Vector2(0f, 36f);
        secRt.offsetMax = new Vector2(-8f, 94f);

        secondaryBorder = secRt.gameObject.AddComponent<Image>();
        secondaryBorder.color = new Color(1f, 1f, 1f, 0.22f);
        secondaryBorder.raycastTarget = true;

        secondaryBtn = secRt.gameObject.AddComponent<Button>();
        secondaryBtn.transition = Selectable.Transition.None;
        secondaryBtn.onClick.AddListener(Close);

        secondaryFill = MakeImg(secRt, "Fill", TileBg);
        Stretch(secondaryFill.rectTransform, 1.5f, 1.5f);
        secondaryLabel = MakeTxt(secondaryFill.rectTransform, "Label", bodyFont, 16f, Bone, TextAlignmentOptions.Center, FontStyles.Bold, 0.8f);
        secondaryLabel.textWrappingMode = TextWrappingModes.NoWrap;
        secondaryLabel.enableAutoSizing = true;
        secondaryLabel.fontSizeMin = 12f;
        secondaryLabel.fontSizeMax = 16f;
        Stretch(secondaryLabel.rectTransform, 10f, 0f);

        // Primary CTA Button (73% width): Lĩnh hội / Trang bị
        var priRt = CreateUi("BtnPrimary", parent).GetComponent<RectTransform>();
        priRt.anchorMin = new Vector2(0.27f, 0f);
        priRt.anchorMax = new Vector2(1f, 0f);
        priRt.pivot = new Vector2(1f, 0f);
        priRt.offsetMin = new Vector2(8f, 36f);
        priRt.offsetMax = new Vector2(0f, 94f);

        primaryBorder = priRt.gameObject.AddComponent<Image>();
        primaryBorder.color = Bone;
        primaryBorder.raycastTarget = true;

        primaryBtn = priRt.gameObject.AddComponent<Button>();
        primaryBtn.transition = Selectable.Transition.None;
        primaryBtn.onClick.AddListener(ExecutePrimaryAction);

        primaryFill = MakeImg(priRt, "Fill", ActionBarLight);
        Stretch(primaryFill.rectTransform, 1.5f, 1.5f);

        var content = CreateUi("Content", primaryFill.rectTransform).GetComponent<RectTransform>();
        Stretch(content, 16f, 0f);
        var hlg = content.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        primaryLabel = MakeTxt(content, "Label", bodyFont, 18.5f, InkDark, TextAlignmentOptions.Center, FontStyles.Bold, 1.0f);
        primaryLabel.textWrappingMode = TextWrappingModes.NoWrap;
        primaryLabel.enableAutoSizing = true;
        primaryLabel.fontSizeMin = 13.5f;
        primaryLabel.fontSizeMax = 18.5f;

        var costGroup = CreateUi("CostGroup", content).GetComponent<RectTransform>();
        primaryCostGroupObj = costGroup.gameObject;
        var costGroupLe = primaryCostGroupObj.AddComponent<LayoutElement>();
        costGroupLe.minWidth = 76f;
        var chlg = costGroup.gameObject.AddComponent<HorizontalLayoutGroup>();
        chlg.spacing = 6f;
        chlg.childAlignment = TextAnchor.MiddleCenter;
        chlg.childControlWidth = true;
        chlg.childControlHeight = true;
        chlg.childForceExpandWidth = false;
        chlg.childForceExpandHeight = false;

        primaryCoinIcon = MakeImg(costGroup, "GoldIcon", Color.white, sunCoinIconSprite);
        primaryCoinIcon.preserveAspect = true;
        var coinLe = primaryCoinIcon.gameObject.AddComponent<LayoutElement>();
        coinLe.preferredWidth = 22f;
        coinLe.preferredHeight = 22f;
        if (sunCoinIconSprite == null) primaryCoinIcon.color = AccentBone;

        primaryCostLabel = MakeTextInternal(costGroup, "CostLabel", bodyFont, 19f, InkDark, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        primaryCostLabel.textWrappingMode = TextWrappingModes.NoWrap;
        var costTxtLe = primaryCostLabel.gameObject.AddComponent<LayoutElement>();
        costTxtLe.minWidth = 48f;
    }

    // =====================================================================
    // UI Helpers
    // =====================================================================

    private static string GetFallbackMonogram(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName)) return "VÕ";
        string[] parts = displayName.Trim().Split(' ');
        if (parts.Length >= 2)
            return $"{parts[0][0]}{parts[parts.Length - 1][0]}".ToUpperInvariant();
        return displayName.Substring(0, Mathf.Min(2, displayName.Length)).ToUpperInvariant();
    }

    private static GameObject CreateUi(string name, RectTransform parent)
    {
        var obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private static Image MakeImg(RectTransform parent, string name, Color color, Sprite sprite = null, bool sliced = false)
    {
        var go = CreateUi(name, parent);
        var img = go.AddComponent<Image>();
        img.color = color;
        img.sprite = sprite;
        if (sprite != null && sliced) img.type = Image.Type.Sliced;
        img.raycastTarget = false;
        return img;
    }

    private TextMeshProUGUI MakeTxt(RectTransform parent, string name, TMP_FontAsset font, float size, Color color,
        TextAlignmentOptions align, FontStyles style = FontStyles.Normal, float charSpacing = 0f, float lineSpacing = 0f)
    {
        return MakeTextInternal(parent, name, font, size, color, align, style, charSpacing, lineSpacing);
    }

    private static TextMeshProUGUI MakeTextInternal(RectTransform parent, string name, TMP_FontAsset font, float size, Color color,
        TextAlignmentOptions align, FontStyles style = FontStyles.Normal, float charSpacing = 0f, float lineSpacing = 0f)
    {
        var go = CreateUi(name, parent);
        var t = go.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset resolved = font != null ? font : ZenithInkTheme.BodyFont;
        if (resolved != null) t.font = resolved;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = style;
        t.characterSpacing = charSpacing;
        t.lineSpacing = lineSpacing;
        t.richText = true;
        t.raycastTarget = false;
        return t;
    }

    private static void Stretch(RectTransform r, float padX = 0f, float padY = 0f)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(padX, padY);
        r.offsetMax = new Vector2(-padX, -padY);
    }

    private static void SetTop(RectTransform r, float y, float h, float padL = 0f, float padR = 0f)
    {
        r.anchorMin = new Vector2(0f, 1f);
        r.anchorMax = new Vector2(1f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.offsetMin = new Vector2(padL, -(y + h));
        r.offsetMax = new Vector2(-padR, -y);
    }

    private static void SetBottom(RectTransform r, float y, float h, float padL = 0f, float padR = 0f)
    {
        r.anchorMin = new Vector2(0f, 0f);
        r.anchorMax = new Vector2(1f, 0f);
        r.pivot = new Vector2(0.5f, 0f);
        r.offsetMin = new Vector2(padL, y);
        r.offsetMax = new Vector2(-padR, y + h);
    }

    private static void SetRightCol(RectTransform r, float fromRight, float width)
    {
        r.anchorMin = new Vector2(1f, 0f);
        r.anchorMax = new Vector2(1f, 1f);
        r.pivot = new Vector2(1f, 0.5f);
        r.offsetMin = new Vector2(-(fromRight + width), 0f);
        r.offsetMax = new Vector2(-fromRight, 0f);
    }

    private static void ClampToTop(RectTransform r, float h)
    {
        r.anchorMin = new Vector2(r.anchorMin.x, 1f);
        r.anchorMax = new Vector2(r.anchorMax.x, 1f);
        r.pivot = new Vector2(r.pivot.x, 1f);
        r.offsetMin = new Vector2(r.offsetMin.x, -h);
        r.offsetMax = new Vector2(r.offsetMax.x, 0f);
    }

    private static void Hairline(RectTransform parent, float y)
    {
        var line = MakeImg(parent, "Hairline", Hair);
        SetTop(line.rectTransform, y, 1f);
    }

    private static void AddHover(GameObject go, Action onEnter, Action onExit)
    {
        var et = go.GetComponent<EventTrigger>();
        if (et == null) et = go.AddComponent<EventTrigger>();
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => onEnter?.Invoke());
        et.triggers.Add(enter);
        var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ => onExit?.Invoke());
        et.triggers.Add(exit);
    }
}
