using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Fullscreen 3-zone accessory upgrade interface ("Cường hóa phụ kiện"):
/// Left: single-category ("PHỤ KIỆN") relic grid.
/// Center: large 2D floating placeholder relic artwork with ambient glow & seal ring.
/// Right: dual stats, tiered passives, material table, and 2-second hold-to-upgrade bar.
/// </summary>
public class AccessoryUpgradeUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    [Serializable]
    public class AccessoryEntry
    {
        public string id;
        public string name;
        public string slotTag;
        [Tooltip("Thumbnail shown inside the left grid slot (falls back to artwork if unset).")]
        public Sprite icon;
        [Tooltip("Large 2D illustration displayed in the center showcase zone.")]
        public Sprite artwork;
        public bool isOwned = true;
        public bool isEquipped;

        [TextArea(2, 3)]
        public string description;

        public int passiveUnlockLevel = 1;
        public string passiveTitle;
        public string passiveNote;

        public int tier2UnlockLevel = 6;
        public string tier2Title;
        public string tier2Note;

        public string stat1Label;
        public float stat1Base;
        public float stat1PerLevel;
        public string stat1Suffix;

        public string stat2Label;
        public float stat2Base;
        public float stat2PerLevel;
        public string stat2Suffix;

        public int level;
        public int maxLevel = 9;
    }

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
    [SerializeField] private Sprite[] placeholderArtworks = new Sprite[8];

    // ---- Palette (UI_DESIGN_BIBLE tokens) ----
    private static readonly Color Ink = new Color(0.047f, 0.043f, 0.051f, 1f);
    private static readonly Color Tile = new Color(0.088f, 0.084f, 0.094f, 0.92f);
    private static readonly Color TileSelected = new Color(0.155f, 0.148f, 0.160f, 0.96f);
    private static readonly Color Bone = new Color(0.918f, 0.890f, 0.847f, 1f);
    private static readonly Color Soft = new Color(0.755f, 0.730f, 0.690f, 1f);
    private static readonly Color Ash = new Color(0.541f, 0.522f, 0.482f, 1f);
    private static readonly Color Dimmed = new Color(0.420f, 0.405f, 0.380f, 0.85f);
    private static readonly Color Vermilion = new Color(0.878f, 0.227f, 0.141f, 1f);
    private static readonly Color Gold = new Color(0.898f, 0.663f, 0.235f, 1f);
    private static readonly Color Jade = new Color(0.400f, 0.800f, 0.580f, 1f);
    private static readonly Color Hair = new Color(1f, 1f, 1f, 0.11f);
    private static readonly Color ActionBarLight = new Color(0.845f, 0.818f, 0.770f, 0.96f);
    private static readonly Color ActionBarDisabled = new Color(0.095f, 0.090f, 0.100f, 0.92f);

    private const string HexGold = "#E5A93C";
    private const string HexJade = "#66CC94";
    private const string HexAsh = "#8A857B";
    private const string HexBone = "#EAE3D8";
    private const string HexDim = "#6B6760";

    // ---- Shared runtime inventory reference ----
    private readonly List<AccessoryEntry> accessories = new List<AccessoryEntry>();
    private int selectedIndex;
    private int hoveredIndex = -1;

    private MasterNpcDialogueUI dialogueUI;

    private Canvas upgradeCanvas;
    private CanvasGroup upgradeGroup;
    private RectTransform windowRect;
    private RectTransform canvasRect;

    private TMP_Text goldBalanceText;
    private TMP_Text headerTitleText;
    private TMP_Text categoryLabelText;
    private TMP_Text matOwnedHeaderText;
    private TMP_Text matCostHeaderText;
    private TMP_Text footerHintsText;

    // Grid slots
    private readonly List<Image> slotBorders = new List<Image>();
    private readonly List<Image> slotFills = new List<Image>();
    private readonly List<List<Image>> slotGlyphs = new List<List<Image>>();
    private readonly List<GameObject> slotEquippedBadges = new List<GameObject>();
    private readonly List<Image> slotBadgeFrames = new List<Image>();
    private readonly List<TMP_Text> slotLevelTexts = new List<TMP_Text>();

    // Center showcase
    private RectTransform showcaseArtworkRect;
    private Image showcaseArtworkImage;
    private Image showcaseGlowImage;
    private RectTransform showcaseSealRect;
    private GameObject showcaseFallbackRoot;
    private readonly List<Image> showcaseFallbackParts = new List<Image>();
    private float baseArtworkScale = 1f;
    private Vector2 showcaseAnchorBase = new Vector2(0f, 18f);

    // Detail (Right column)
    private TMP_Text detailSlotText;
    private TMP_Text detailNameText;
    private Image curLevelBoxFrame;
    private TMP_Text curLevelBoxNum;
    private GameObject levelArrowObj;
    private GameObject nextLevelBoxObj;
    private Image nextLevelBoxFrame;
    private TMP_Text nextLevelBoxNum;
    private TMP_Text maxLevelBadgeText;

    private TMP_Text stat1Text;
    private TMP_Text stat2Text;

    private Image tier1BoxFrame;
    private TMP_Text tier1BoxNum;
    private TMP_Text tier1TitleText;
    private TMP_Text detailDescText;

    private Image tier2BoxFrame;
    private TMP_Text tier2BoxNum;
    private TMP_Text tier2TitleText;
    private TMP_Text tier2NoteText;

    // Materials
    private GameObject costSectionObj;
    private readonly List<GameObject> matRows = new List<GameObject>();
    private readonly List<Image> matIcons = new List<Image>();
    private readonly List<TMP_Text> matNames = new List<TMP_Text>();
    private readonly List<TMP_Text> matOwned = new List<TMP_Text>();
    private readonly List<TMP_Text> matCost = new List<TMP_Text>();

    // Equip button (side-by-side left of Hold button)
    private Button equipBtn;
    private Image equipBorder;
    private Image equipFill;
    private TMP_Text equipLabel;

    // Hold button
    private Image upgradeBorder;
    private Image upgradeFill;
    private RectTransform upgradeProgressRect;
    private Image upgradeCoinIcon;
    private TMP_Text upgradeLabel;
    private TMP_Text upgradeCostLabel;
    private TMP_Text statusToastText;

    private const float HoldUpgradeDuration = 2.0f;
    private bool isPointerHolding;
    private bool requireHoldRelease;
    private bool canCurrentlyUpgrade;
    private float holdProgress;

    private Coroutine animRoutine;
    private Coroutine flashRoutine;
    private Coroutine swapRoutine;

    public int PlayerGold => PlayerInventoryService.Gold;
    public int StoneTier1Count => PlayerInventoryService.StoneTier1;
    public int StoneTier2Count => PlayerInventoryService.StoneTier2;
    public int StoneTier3Count => PlayerInventoryService.StoneTier3;
    public IReadOnlyList<AccessoryEntry> Accessories => PlayerInventoryService.Accessories;
    public int SelectedIndex => selectedIndex;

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
        Sprite sunCoinIcon = null,
        Sprite emberGlow = null,
        Sprite[] accessoryArtworks = null)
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
        if (sunCoinIcon != null) sunCoinIconSprite = sunCoinIcon;
        if (emberGlow != null) emberGlowSprite = emberGlow;
        if (accessoryArtworks != null && accessoryArtworks.Length > 0)
        {
            placeholderArtworks = accessoryArtworks;
        }
    }

    // =====================================================================
    // Lifecycle
    // =====================================================================

    private void Awake()
    {
        dialogueUI = GetComponent<MasterNpcDialogueUI>();
        SyncFromSharedInventory();
        EnsureUpgradeUI();
        SetVisibleImmediate(false);
    }

    private void SyncFromSharedInventory()
    {
        PlayerInventoryService.RegisterAccessoryArtworks(placeholderArtworks);
        accessories.Clear();
        var shared = PlayerInventoryService.Accessories;
        for (int i = 0; i < shared.Count; i++)
        {
            if (shared[i].artwork == null)
            {
                shared[i].artwork = GetPlaceholderArtwork(i);
            }
            accessories.Add(shared[i]);
        }
    }

    private void OnEnable()
    {
        if (dialogueUI == null) dialogueUI = GetComponent<MasterNpcDialogueUI>();
        ResetHoldState();
        if (dialogueUI != null) dialogueUI.OnUpgradeAccessorySelected += Open;
        PlayerInventoryService.OnInventoryChanged += HandleSharedInventoryChanged;
        LocalizationService.OnLanguageChanged += HandleLanguageChanged;
        RefreshStaticLocalizedLabels();
    }

    private void OnDisable()
    {
        ResetHoldState();
        if (dialogueUI != null) dialogueUI.OnUpgradeAccessorySelected -= Open;
        PlayerInventoryService.OnInventoryChanged -= HandleSharedInventoryChanged;
        LocalizationService.OnLanguageChanged -= HandleLanguageChanged;
        if (IsOpen)
        {
            IsOpen = false;
            SetVisibleImmediate(false);
        }
    }

    private void HandleLanguageChanged()
    {
        RefreshStaticLocalizedLabels();
        if (IsOpen && upgradeCanvas != null)
        {
            RefreshAllViews(animateShowcase: false);
        }
    }

    private void RefreshStaticLocalizedLabels()
    {
        if (headerTitleText != null) headerTitleText.text = LocalizationService.Get("upgTitle");
        if (categoryLabelText != null) categoryLabelText.text = LocalizationService.Get("upgCatHeader");
        if (matOwnedHeaderText != null) matOwnedHeaderText.text = LocalizationService.Get("upgOwnedHeader");
        if (matCostHeaderText != null) matCostHeaderText.text = LocalizationService.Get("upgNeedHeader");
        if (maxLevelBadgeText != null) maxLevelBadgeText.text = LocalizationService.Get("upgMaxTag");
        if (footerHintsText != null) footerHintsText.text = LocalizationService.Get("upgFooterHint");
    }

    private static string LocRelic(string id, string suffix, string fallback)
    {
        if (string.IsNullOrEmpty(id)) return fallback;
        return LocalizationService.TryGet($"relic_{id}_{suffix}", out string localized) ? localized : fallback;
    }

    private void HandleSharedInventoryChanged()
    {
        SyncFromSharedInventory();
        if (IsOpen && upgradeCanvas != null)
        {
            RefreshAllViews(animateShowcase: false);
        }
    }

    private void OnDestroy()
    {
        if (IsOpen) IsOpen = false;
    }

    private void ResetHoldState()
    {
        holdProgress = 0f;
        isPointerHolding = false;
        requireHoldRelease = false;
        ApplyHoldProgressVisual();
    }

    private void Update()
    {
        if (!IsOpen) return;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }
            if (Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame)
            {
                SelectAccessory((selectedIndex - 1 + accessories.Count) % accessories.Count);
            }
            else if (Keyboard.current.dKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame)
            {
                SelectAccessory((selectedIndex + 1) % accessories.Count);
            }
            else if (Keyboard.current.eKey.wasPressedThisFrame)
            {
                TryToggleEquipSelected();
            }
        }

        UpdateShowcaseMotion();
        UpdateHoldToUpgrade();
    }

    private void UpdateShowcaseMotion()
    {
        if (showcaseSealRect != null)
        {
            showcaseSealRect.Rotate(0f, 0f, -3.5f * Time.unscaledDeltaTime);
        }

        if (showcaseArtworkRect != null)
        {
            float bobY = Mathf.Sin(Time.unscaledTime * 1.35f) * 7f;
            Vector2 parallax = Vector2.zero;
            if (Mouse.current != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 mp = Mouse.current.position.ReadValue();
                float nx = Mathf.Clamp((mp.x / Screen.width) - 0.5f, -0.5f, 0.5f);
                float ny = Mathf.Clamp((mp.y / Screen.height) - 0.5f, -0.5f, 0.5f);
                parallax = new Vector2(-nx * 14f, -ny * 10f);
            }
            showcaseArtworkRect.anchoredPosition = showcaseAnchorBase + new Vector2(parallax.x, bobY + parallax.y);
            showcaseArtworkRect.localScale = Vector3.one * baseArtworkScale;
        }
    }

    private void UpdateHoldToUpgrade()
    {
        bool keyHolding = Keyboard.current != null && (Keyboard.current.spaceKey.isPressed || Keyboard.current.enterKey.isPressed);
        bool holding = isPointerHolding || keyHolding;

        if (!holding)
        {
            requireHoldRelease = false;
            if (holdProgress > 0f)
            {
                holdProgress = Mathf.MoveTowards(holdProgress, 0f, Time.unscaledDeltaTime * 5f);
                ApplyHoldProgressVisual();
            }
            return;
        }

        if (!canCurrentlyUpgrade || requireHoldRelease) return;

        holdProgress = Mathf.Min(1f, holdProgress + Time.unscaledDeltaTime / HoldUpgradeDuration);
        ApplyHoldProgressVisual();

        if (holdProgress >= 1f)
        {
            holdProgress = 0f;
            requireHoldRelease = true;
            ApplyHoldProgressVisual();
            TryUpgradeSelected();
        }
    }

    private void ApplyHoldProgressVisual()
    {
        if (upgradeProgressRect != null)
        {
            upgradeProgressRect.anchorMax = new Vector2(Mathf.Clamp01(holdProgress), 1f);
        }
    }

    // =====================================================================
    // Open / Close / Selection / Upgrade
    // =====================================================================

    public void Open()
    {
        if (IsOpen) return;
        EnsureUpgradeUI();

        IsOpen = true;
        ResetHoldState();
        if (dialogueUI != null) dialogueUI.HideTemporarilyForSubPanel();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (statusToastText != null) statusToastText.text = string.Empty;
        SyncFromSharedInventory();
        RefreshAllViews(animateShowcase: true);

        upgradeCanvas.gameObject.SetActive(true);
        upgradeGroup.interactable = true;
        upgradeGroup.blocksRaycasts = true;

        if (animRoutine != null) StopCoroutine(animRoutine);
        animRoutine = StartCoroutine(AnimateWindow(open: true));
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        UIAudioHooks.Play(UISound.PauseOpen);

        upgradeGroup.interactable = false;
        upgradeGroup.blocksRaycasts = false;

        if (animRoutine != null) StopCoroutine(animRoutine);
        animRoutine = StartCoroutine(AnimateWindow(open: false));

        ResetHoldState();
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

    public void SelectAccessory(int index)
    {
        if (index < 0 || index >= accessories.Count) return;
        bool changed = selectedIndex != index;
        if (changed) UIAudioHooks.Play(UISound.Hover);
        selectedIndex = index;
        ResetHoldState();
        if (statusToastText != null) statusToastText.text = string.Empty;
        RefreshAllViews(animateShowcase: changed);
    }

    public bool TryToggleEquipSelected()
    {
        SyncFromSharedInventory();
        if (selectedIndex < 0 || selectedIndex >= accessories.Count) return false;
        AccessoryEntry item = accessories[selectedIndex];
        bool ok = PlayerInventoryService.TryToggleEquipAccessory(item.id, out string message);
        UIAudioHooks.Play(ok ? UISound.Confirm : UISound.Error);
        if (statusToastText != null)
        {
            statusToastText.color = ok ? Jade : Vermilion;
            statusToastText.text = message;
        }
        RefreshAllViews(animateShowcase: false);
        return ok;
    }

    public bool TryUpgradeSelected()
    {
        SyncFromSharedInventory();
        if (selectedIndex < 0 || selectedIndex >= accessories.Count) return false;
        AccessoryEntry item = accessories[selectedIndex];
        if (!item.isOwned)
        {
            UIAudioHooks.Play(UISound.Error);
            if (statusToastText != null)
            {
                statusToastText.color = Vermilion;
                statusToastText.text = LocalizationService.Get("upgNotOwnedToast");
            }
            return false;
        }
        if (item.level >= item.maxLevel) return false;

        bool ok = PlayerInventoryService.TryUpgradeAccessory(item.id, out string feedback);
        if (!ok)
        {
            UIAudioHooks.Play(UISound.Back);
            if (statusToastText != null)
            {
                statusToastText.color = Vermilion;
                statusToastText.text = feedback;
            }
            return false;
        }

        UIAudioHooks.Play(UISound.Confirm);
        if (statusToastText != null)
        {
            statusToastText.color = Jade;
            statusToastText.text = feedback;
        }

        RefreshAllViews(animateShowcase: false);
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(PlayUpgradeFlashRoutine());
        return true;
    }

    public static void GetUpgradeCost(int currentLevel, out int tier1, out int tier2, out int tier3, out int gold)
    {
        int next = currentLevel + 1;
        if (next <= 3)
        {
            tier1 = next * 2;
            tier2 = 0;
            tier3 = 0;
            gold = 120 * next;
        }
        else if (next <= 6)
        {
            int step = next - 3;
            tier1 = 2 + step * 2;
            tier2 = step * 2;
            tier3 = 0;
            gold = 350 + step * 220;
        }
        else
        {
            int step = next - 6;
            tier1 = 0;
            tier2 = 3 + step * 2;
            tier3 = step * 2;
            gold = 1100 + step * 450;
        }
    }

    // =====================================================================
    // Artwork lookup
    // =====================================================================

    private Sprite GetPlaceholderArtwork(int idx)
    {
        if (placeholderArtworks != null && idx >= 0 && idx < placeholderArtworks.Length)
            return placeholderArtworks[idx];
        return null;
    }

    // =====================================================================
    // Refresh
    // =====================================================================

    private void RefreshAllViews(bool animateShowcase)
    {
        int curGold = PlayerInventoryService.Gold;
        int curT1 = PlayerInventoryService.StoneTier1;
        int curT2 = PlayerInventoryService.StoneTier2;
        int curT3 = PlayerInventoryService.StoneTier3;

        if (goldBalanceText != null) goldBalanceText.text = $"{curGold:N0}";
        RefreshSlotVisuals();

        if (selectedIndex < 0 || selectedIndex >= accessories.Count) return;
        AccessoryEntry current = accessories[selectedIndex];
        bool owned = current.isOwned;
        bool isMax = current.level >= current.maxLevel;

        RefreshShowcaseVisuals(current, animateShowcase);
        RefreshEquipButton(current);

        string locSlot = LocRelic(current.id, "slot", current.slotTag);
        string locName = LocRelic(current.id, "name", current.name);
        string locDesc = LocRelic(current.id, "desc", current.description);
        string locP1Title = LocRelic(current.id, "p1_title", current.passiveTitle);
        string locP1Note = LocRelic(current.id, "p1_note", current.passiveNote);
        string locP2Title = LocRelic(current.id, "p2_title", current.tier2Title);
        string locP2Note = LocRelic(current.id, "p2_note", current.tier2Note);
        string locStat1 = LocRelic(current.id, "s1", current.stat1Label);
        string locStat2 = LocRelic(current.id, "s2", current.stat2Label);

        detailSlotText.text = owned
            ? locSlot.ToUpperInvariant()
            : $"{locSlot.ToUpperInvariant()}  •  <color=#E03A24>{LocalizationService.Get("upgLockedSlotSuffix")}</color>";
        detailNameText.text = locName;

        // Framed level transition ([0] >> [1])
        curLevelBoxNum.text = owned ? current.level.ToString() : "—";
        curLevelBoxFrame.color = !owned ? Dimmed : (current.level >= 6 ? Vermilion : Bone);
        levelArrowObj.SetActive(owned && !isMax);
        nextLevelBoxObj.SetActive(owned && !isMax);
        maxLevelBadgeText.gameObject.SetActive(owned && isMax);
        if (owned && !isMax)
        {
            nextLevelBoxNum.text = (current.level + 1).ToString();
            nextLevelBoxFrame.color = (current.level + 1) >= 6 ? Vermilion : Jade;
        }

        // Dual stats
        stat1Text.text = BuildStatLine(locStat1, current.stat1Base, current.stat1PerLevel, current.stat1Suffix, current.level, isMax || !owned);
        stat2Text.text = BuildStatLine(locStat2, current.stat2Base, current.stat2PerLevel, current.stat2Suffix, current.level, isMax || !owned);

        // Tier 1 passive + description
        bool t1Unlocked = owned && current.level >= current.passiveUnlockLevel;
        tier1BoxNum.text = current.passiveUnlockLevel.ToString();
        tier1BoxFrame.color = t1Unlocked ? Bone : Dimmed;
        tier1BoxNum.color = t1Unlocked ? Bone : Ash;
        tier1TitleText.text = t1Unlocked
            ? $"<color={HexBone}>{locP1Title}</color>"
            : $"<color={HexAsh}>{locP1Title}</color>  <size=14><color={HexDim}>({string.Format(LocalizationService.Get("upgTierLockedFormat"), current.passiveUnlockLevel)})</color></size>";

        detailDescText.text = $"{locDesc}\n<color={HexBone}>{locP1Note}</color>";
        detailDescText.color = Soft;

        // Tier 2 passive
        bool t2Unlocked = owned && current.level >= current.tier2UnlockLevel;
        tier2BoxNum.text = current.tier2UnlockLevel.ToString();
        tier2BoxFrame.color = t2Unlocked ? Jade : Dimmed;
        tier2BoxNum.color = t2Unlocked ? Bone : Ash;
        tier2TitleText.text = t2Unlocked
            ? $"<color={HexJade}>{locP2Title}</color>"
            : $"<color={HexDim}>{locP2Title}  •  {string.Format(LocalizationService.Get("upgTierUnlockedFormat"), current.tier2UnlockLevel)}</color>";
        tier2NoteText.text = locP2Note;
        tier2NoteText.color = t2Unlocked ? Soft : Dimmed;

        if (!owned)
        {
            costSectionObj.SetActive(false);
            SetUpgradeButtonState(false, LocalizationService.Get("upgUnlockFromChest"), string.Empty, false);
            return;
        }

        if (isMax)
        {
            costSectionObj.SetActive(false);
            SetUpgradeButtonState(false, LocalizationService.Get("upgMaxed"), string.Empty, false);
            return;
        }

        costSectionObj.SetActive(true);
        GetUpgradeCost(current.level, out int needT1, out int needT2, out int needT3, out int needGold);

        var rows = new List<(string name, int owned, int cost, Color tint)>(3);
        if (needT1 > 0) rows.Add((LocalizationService.Get("upgStone1"), curT1, needT1, Bone));
        if (needT2 > 0) rows.Add((LocalizationService.Get("upgStone2"), curT2, needT2, Vermilion));
        if (needT3 > 0) rows.Add((LocalizationService.Get("upgStone3"), curT3, needT3, Bone));

        for (int r = 0; r < matRows.Count; r++)
        {
            if (r >= rows.Count)
            {
                matRows[r].SetActive(false);
                continue;
            }
            var info = rows[r];
            matRows[r].SetActive(true);
            matIcons[r].color = info.tint;
            matNames[r].text = info.name;
            matOwned[r].text = info.owned.ToString();
            matOwned[r].color = info.owned >= info.cost ? Bone : Vermilion;
            matCost[r].text = info.cost.ToString();
        }

        bool hasEnough = curT1 >= needT1 && curT2 >= needT2 && curT3 >= needT3 && curGold >= needGold;
        SetUpgradeButtonState(hasEnough, hasEnough ? LocalizationService.Get("upgHoldPrompt") : LocalizationService.Get("upgNotEnough"), $"{needGold:N0}", true);
    }

    private void RefreshEquipButton(AccessoryEntry current)
    {
        if (equipBtn == null) return;
        int eqCount = PlayerInventoryService.EquippedCount;
        int maxEq = PlayerInventoryService.MaxEquippedAccessories;
        if (!current.isOwned)
        {
            equipBtn.interactable = false;
            equipBorder.color = new Color(1f, 1f, 1f, 0.10f);
            equipFill.color = ActionBarDisabled;
            equipLabel.color = Dimmed;
            equipLabel.text = LocalizationService.Get("upgNotOwnedShort");
        }
        else if (current.isEquipped)
        {
            equipBtn.interactable = true;
            equipBorder.color = Vermilion;
            equipFill.color = new Color(0.24f, 0.08f, 0.07f, 0.96f);
            equipLabel.color = Bone;
            equipLabel.text = string.Format(LocalizationService.Get("upgUnequipFmt"), eqCount, maxEq);
        }
        else
        {
            bool full = eqCount >= maxEq;
            equipBtn.interactable = true;
            equipBorder.color = full ? Ash : Bone;
            equipFill.color = full ? new Color(0.14f, 0.13f, 0.15f, 0.95f) : new Color(0.08f, 0.08f, 0.095f, 0.92f);
            equipLabel.color = full ? Ash : Bone;
            equipLabel.text = string.Format(LocalizationService.Get("upgEquipFmt"), eqCount, maxEq);
        }
    }

    private void RefreshShowcaseVisuals(AccessoryEntry entry, bool animateSwap)
    {
        Sprite art = entry.artwork != null ? entry.artwork : entry.icon;
        bool hasArt = art != null;

        if (showcaseArtworkImage != null)
        {
            showcaseArtworkImage.gameObject.SetActive(hasArt);
            if (hasArt)
            {
                showcaseArtworkImage.sprite = art;
                showcaseArtworkImage.color = entry.isOwned ? Color.white : new Color(0.32f, 0.30f, 0.34f, 0.85f);
            }
        }
        if (showcaseFallbackRoot != null)
        {
            showcaseFallbackRoot.SetActive(!hasArt);
            if (!hasArt) RebuildFallbackShowcaseParts(selectedIndex);
        }

        if (showcaseGlowImage != null)
        {
            Color glowTint = entry.level >= 6
                ? new Color(Vermilion.r, Vermilion.g * 1.4f, Vermilion.b, 0.24f)
                : new Color(Bone.r, Bone.g, Bone.b, 0.10f + entry.level * 0.012f);
            showcaseGlowImage.color = glowTint;
        }

        if (animateSwap && gameObject.activeInHierarchy)
        {
            if (swapRoutine != null) StopCoroutine(swapRoutine);
            swapRoutine = StartCoroutine(PlayShowcaseSwapRoutine());
        }
    }

    private void RefreshSlotVisuals()
    {
        for (int i = 0; i < accessories.Count && i < slotBorders.Count; i++)
        {
            AccessoryEntry entry = accessories[i];
            bool selected = i == selectedIndex;
            bool hovered = i == hoveredIndex && !selected;

            slotBorders[i].color = selected ? Bone : (hovered ? new Color(Bone.r, Bone.g, Bone.b, 0.55f) : new Color(1f, 1f, 1f, 0.14f));
            slotFills[i].color = selected ? TileSelected : Tile;

            bool usingRealArt = (entry.icon != null || entry.artwork != null);
            Color tint = !entry.isOwned
                ? new Color(0.28f, 0.27f, 0.30f, 0.65f)
                : (usingRealArt
                    ? (selected || hovered ? Color.white : new Color(0.84f, 0.82f, 0.80f, 0.94f))
                    : (selected ? Bone : new Color(0.66f, 0.64f, 0.60f, 0.92f)));
            foreach (Image part in slotGlyphs[i]) part.color = tint;

            slotEquippedBadges[i].SetActive(entry.isOwned && entry.isEquipped);
            slotLevelTexts[i].text = entry.isOwned ? entry.level.ToString() : "—";
            slotBadgeFrames[i].color = !entry.isOwned ? Dimmed : (entry.level >= 6 ? Vermilion : Bone);
        }
    }

    private static string BuildStatLine(string label, float baseVal, float perLevel, string suffix, int level, bool isMax)
    {
        float before = baseVal + level * perLevel;
        float after = baseVal + (level + 1) * perLevel;
        if (isMax) return $"<color={HexAsh}>{label}</color>  <color={HexGold}>+{FormatStat(before)}{suffix}</color>";
        return $"<color={HexAsh}>{label}</color>  <color={HexBone}>+{FormatStat(before)}{suffix}</color> <color={HexJade}>> +{FormatStat(after)}{suffix}</color>";
    }

    private static string FormatStat(float val)
    {
        return Mathf.Abs(val - Mathf.Round(val)) < 0.05f ? Mathf.RoundToInt(val).ToString() : val.ToString("0.0");
    }

    private void SetUpgradeButtonState(bool canUpgrade, string text, string goldCostText, bool showCost)
    {
        canCurrentlyUpgrade = canUpgrade;
        if (!canUpgrade) ResetHoldState();

        if (upgradeBorder != null) upgradeBorder.color = canUpgrade ? Bone : new Color(1f, 1f, 1f, 0.12f);
        if (upgradeFill != null) upgradeFill.color = canUpgrade ? ActionBarLight : ActionBarDisabled;

        Color textColor = canUpgrade ? Ink : Ash;
        upgradeLabel.text = text;
        upgradeLabel.color = textColor;

        upgradeCoinIcon.gameObject.SetActive(showCost);
        upgradeCoinIcon.color = canUpgrade ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.65f);
        upgradeCostLabel.gameObject.SetActive(showCost);
        upgradeCostLabel.text = goldCostText;
        upgradeCostLabel.color = textColor;
    }

    private IEnumerator PlayShowcaseSwapRoutine()
    {
        baseArtworkScale = 0.94f;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.18f)
        {
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            baseArtworkScale = Mathf.Lerp(0.94f, 1f, eased);
            if (showcaseArtworkImage != null)
            {
                Color c = showcaseArtworkImage.color;
                c.a = Mathf.Lerp(0.35f, 1f, eased);
                showcaseArtworkImage.color = c;
            }
            yield return null;
        }
        baseArtworkScale = 1f;
        if (showcaseArtworkImage != null)
        {
            bool curOwned = selectedIndex >= 0 && selectedIndex < accessories.Count && accessories[selectedIndex].isOwned;
            showcaseArtworkImage.color = curOwned ? Color.white : new Color(0.32f, 0.30f, 0.34f, 0.85f);
        }
    }

    private IEnumerator PlayUpgradeFlashRoutine()
    {
        Color baseFill = upgradeFill != null ? upgradeFill.color : ActionBarLight;
        Color baseGlow = showcaseGlowImage != null ? showcaseGlowImage.color : Bone;

        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.34f)
        {
            float pulse = Mathf.Sin(t * Mathf.PI);
            if (upgradeFill != null) upgradeFill.color = Color.Lerp(baseFill, Bone, pulse * 0.65f);
            if (showcaseGlowImage != null) showcaseGlowImage.color = Color.Lerp(baseGlow, new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.52f), pulse);
            baseArtworkScale = 1f + pulse * 0.06f;
            yield return null;
        }

        if (upgradeFill != null) upgradeFill.color = baseFill;
        if (showcaseGlowImage != null) showcaseGlowImage.color = baseGlow;
        baseArtworkScale = 1f;
    }

    private IEnumerator AnimateWindow(bool open)
    {
        float from = open ? 0f : upgradeGroup.alpha;
        float target = open ? 1f : 0f;

        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.18f)
        {
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            upgradeGroup.alpha = Mathf.Lerp(from, target, eased);
            if (windowRect != null)
            {
                float scale = open ? Mathf.Lerp(0.985f, 1f, eased) : Mathf.Lerp(1f, 0.99f, eased);
                windowRect.localScale = Vector3.one * scale;
            }
            yield return null;
        }

        upgradeGroup.alpha = target;
        if (windowRect != null) windowRect.localScale = Vector3.one;
        if (!open) upgradeCanvas.gameObject.SetActive(false);
    }

    private void SetVisibleImmediate(bool visible)
    {
        if (upgradeGroup != null)
        {
            upgradeGroup.alpha = visible ? 1f : 0f;
            upgradeGroup.interactable = visible;
            upgradeGroup.blocksRaycasts = visible;
        }
        if (upgradeCanvas != null) upgradeCanvas.gameObject.SetActive(visible);
    }

    // =====================================================================
    // UI construction (Fullscreen 3-Zone AAA Composition)
    // =====================================================================

    private void EnsureUpgradeUI()
    {
        Transform existing = transform.Find("SuFuAccessoryUpgradeCanvas");
        if (existing != null)
        {
            upgradeCanvas = existing.GetComponent<Canvas>();
            upgradeGroup = existing.GetComponent<CanvasGroup>();
            return;
        }

        GameObject canvasObj = new GameObject("SuFuAccessoryUpgradeCanvas");
        canvasObj.transform.SetParent(transform, false);

        upgradeCanvas = canvasObj.AddComponent<Canvas>();
        upgradeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        upgradeCanvas.sortingOrder = 55;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        upgradeGroup = canvasObj.AddComponent<CanvasGroup>();
        upgradeGroup.alpha = 0f;
        upgradeGroup.interactable = false;
        upgradeGroup.blocksRaycasts = false;

        canvasRect = canvasObj.GetComponent<RectTransform>();

        // Fullscreen atmospheric backdrop (no outer floating box)
        Image backdrop = MakeImage(canvasRect, "Backdrop", new Color(0.028f, 0.026f, 0.034f, 0.92f));
        Stretch(backdrop.rectTransform);
        if (vignetteSprite != null)
        {
            Image vig = MakeImage(canvasRect, "BackdropVignette", new Color(0f, 0f, 0f, 0.86f), vignetteSprite);
            Stretch(vig.rectTransform);
        }

        // Main safe layout region inside 1920x1080
        GameObject winObj = CreateUi("ForgeWindow", canvasRect);
        windowRect = winObj.GetComponent<RectTransform>();
        windowRect.anchorMin = windowRect.anchorMax = windowRect.pivot = new Vector2(0.5f, 0.5f);
        windowRect.anchoredPosition = Vector2.zero;
        windowRect.sizeDelta = new Vector2(1760f, 960f);

        BuildHeader(windowRect);

        RectTransform body = CreateUi("Body", windowRect).GetComponent<RectTransform>();
        body.anchorMin = Vector2.zero;
        body.anchorMax = Vector2.one;
        body.offsetMin = new Vector2(0f, 12f);
        body.offsetMax = new Vector2(0f, -86f);

        BuildLeftColumn(body);
        BuildCenterShowcase(body);
        BuildRightColumn(body);
        RefreshStaticLocalizedLabels();
    }

    private void BuildHeader(RectTransform parent)
    {
        RectTransform header = CreateUi("TopBar", parent).GetComponent<RectTransform>();
        SetTop(header, 0f, 70f);

        Image accent = MakeImage(header, "TitleAccent", Vermilion);
        accent.rectTransform.anchorMin = accent.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        accent.rectTransform.pivot = new Vector2(0f, 0.5f);
        accent.rectTransform.anchoredPosition = new Vector2(0f, 2f);
        accent.rectTransform.sizeDelta = new Vector2(4f, 32f);

        headerTitleText = MakeText(header, "Title", headerFont, 34f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, 5f);
        headerTitleText.text = "CƯỜNG HÓA PHỤ KIỆN";
        Stretch(headerTitleText.rectTransform);
        headerTitleText.rectTransform.offsetMin = new Vector2(20f, 0f);
        headerTitleText.rectTransform.offsetMax = new Vector2(-240f, 0f);

        RectTransform gold = CreateUi("GoldIndicator", header).GetComponent<RectTransform>();
        gold.anchorMin = gold.anchorMax = gold.pivot = new Vector2(1f, 0.5f);
        gold.anchoredPosition = new Vector2(0f, 2f);
        gold.sizeDelta = new Vector2(160f, 34f);

        Image coin = MakeImage(gold, "GoldCoinIcon", sunCoinIconSprite != null ? Color.white : Gold, sunCoinIconSprite);
        coin.preserveAspect = true;
        coin.rectTransform.anchorMin = coin.rectTransform.anchorMax = coin.rectTransform.pivot = new Vector2(0f, 0.5f);
        coin.rectTransform.anchoredPosition = new Vector2(0f, 0f);
        coin.rectTransform.sizeDelta = new Vector2(28f, 28f);

        goldBalanceText = MakeText(gold, "GoldText", bodyFont, 22f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        Stretch(goldBalanceText.rectTransform);
        goldBalanceText.rectTransform.offsetMin = new Vector2(38f, 0f);

        Image div = MakeImage(parent, "HeaderDivider", new Color(Vermilion.r, Vermilion.g, Vermilion.b, brushDividerSprite != null ? 0.55f : 0.28f), brushDividerSprite);
        SetTop(div.rectTransform, 72f, brushDividerSprite != null ? 5f : 1f);
    }

    private void BuildLeftColumn(RectTransform body)
    {
        RectTransform left = CreateUi("LeftColumn", body).GetComponent<RectTransform>();
        left.anchorMin = new Vector2(0f, 0f);
        left.anchorMax = new Vector2(0f, 1f);
        left.pivot = new Vector2(0f, 0.5f);
        left.offsetMin = new Vector2(0f, 0f);
        left.offsetMax = new Vector2(408f, 0f);

        // Single-category centered header matching Wuchang "All" underline bar
        categoryLabelText = MakeText(left, "CategoryLabel", bodyFont, 15f, Bone, TextAlignmentOptions.Center, FontStyles.Bold, 4f);
        categoryLabelText.text = "PHỤ KIỆN";
        SetTop(categoryLabelText.rectTransform, 6f, 26f);

        Image catLine = MakeImage(left, "CategoryRule", new Color(1f, 1f, 1f, 0.16f));
        SetTop(catLine.rectTransform, 38f, 1f);

        Image catHighlight = MakeImage(left, "CategoryUnderline", Vermilion);
        catHighlight.rectTransform.anchorMin = catHighlight.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        catHighlight.rectTransform.pivot = new Vector2(0.5f, 1f);
        catHighlight.rectTransform.anchoredPosition = new Vector2(0f, -37f);
        catHighlight.rectTransform.sizeDelta = new Vector2(88f, 2f);

        RectTransform grid = CreateUi("Grid", left).GetComponent<RectTransform>();
        Stretch(grid);
        grid.offsetMax = new Vector2(0f, -60f);

        GridLayoutGroup glg = grid.gameObject.AddComponent<GridLayoutGroup>();
        glg.cellSize = new Vector2(120f, 120f);
        glg.spacing = new Vector2(20f, 20f);
        glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        glg.constraintCount = 3;
        glg.childAlignment = TextAnchor.UpperLeft;

        slotBorders.Clear();
        slotFills.Clear();
        slotGlyphs.Clear();
        slotEquippedBadges.Clear();
        slotBadgeFrames.Clear();
        slotLevelTexts.Clear();

        for (int i = 0; i < accessories.Count; i++) BuildSlot(grid, i);
    }

    private void BuildSlot(RectTransform parent, int index)
    {
        RectTransform slot = CreateUi($"Slot_{index}", parent).GetComponent<RectTransform>();
        slot.sizeDelta = new Vector2(120f, 120f);

        Image border = slot.gameObject.AddComponent<Image>();
        border.color = new Color(1f, 1f, 1f, 0.14f);

        Image fill = MakeImage(slot, "Fill", Tile);
        Stretch(fill.rectTransform, 2f, 2f);

        RectTransform glyphRoot = CreateUi("Glyph", slot).GetComponent<RectTransform>();
        glyphRoot.anchorMin = glyphRoot.anchorMax = glyphRoot.pivot = new Vector2(0.5f, 0.5f);
        glyphRoot.anchoredPosition = new Vector2(0f, 2f);
        glyphRoot.sizeDelta = new Vector2(96f, 96f);

        var parts = new List<Image>();
        Sprite slotSprite = accessories[index].icon != null ? accessories[index].icon : accessories[index].artwork;
        if (slotSprite != null)
        {
            Image icon = MakeImage(glyphRoot, "Icon", Color.white, slotSprite);
            icon.preserveAspect = true;
            Stretch(icon.rectTransform);
            parts.Add(icon);
        }
        else
        {
            BuildPlaceholderGlyph(glyphRoot, index, parts);
        }
        slotGlyphs.Add(parts);

        // Top-left small equipped corner tag (matching red corner marker in reference)
        RectTransform eq = MakeImage(slot, "EquippedBadge", Vermilion).rectTransform;
        eq.anchorMin = eq.anchorMax = eq.pivot = new Vector2(0f, 1f);
        eq.anchoredPosition = new Vector2(5f, -5f);
        eq.sizeDelta = new Vector2(16f, 16f);
        Image eqDia = MakeImage(eq, "Mark", Bone);
        eqDia.rectTransform.anchorMin = eqDia.rectTransform.anchorMax = eqDia.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        eqDia.rectTransform.sizeDelta = new Vector2(6f, 6f);
        eqDia.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        eq.gameObject.SetActive(accessories[index].isEquipped);

        // Level badge (bottom-right)
        RectTransform badge = MakeImage(slot, "LevelBadge", Bone).rectTransform;
        badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(1f, 0f);
        badge.anchoredPosition = new Vector2(-6f, 6f);
        badge.sizeDelta = new Vector2(26f, 26f);
        Image badgeFrame = badge.GetComponent<Image>();
        Image badgeIn = MakeImage(badge, "In", new Color(0.055f, 0.052f, 0.060f, 0.96f));
        Stretch(badgeIn.rectTransform, 2f, 2f);
        TextMeshProUGUI lv = MakeText(badge, "Num", bodyFont, 15f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(lv.rectTransform);

        Button btn = slot.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = border;
        btn.onClick.AddListener(() => SelectAccessory(index));
        AddHover(slot.gameObject,
            () => { hoveredIndex = index; RefreshSlotVisuals(); },
            () => { if (hoveredIndex == index) hoveredIndex = -1; RefreshSlotVisuals(); });

        slotBorders.Add(border);
        slotFills.Add(fill);
        slotEquippedBadges.Add(eq.gameObject);
        slotBadgeFrames.Add(badgeFrame);
        slotLevelTexts.Add(lv);
    }

    private void BuildCenterShowcase(RectTransform body)
    {
        RectTransform centerZone = CreateUi("CenterShowcase", body).GetComponent<RectTransform>();
        centerZone.anchorMin = new Vector2(0f, 0f);
        centerZone.anchorMax = new Vector2(0f, 1f);
        centerZone.pivot = new Vector2(0.5f, 0.5f);
        centerZone.offsetMin = new Vector2(416f, 0f);
        centerZone.offsetMax = new Vector2(1056f, 0f);

        // Ambient soft spotlight behind the placeholder relic artwork
        showcaseGlowImage = MakeImage(
            centerZone,
            "CenterGlow",
            new Color(Bone.r, Bone.g, Bone.b, 0.12f),
            emberGlowSprite);
        showcaseGlowImage.preserveAspect = true;
        showcaseGlowImage.rectTransform.anchorMin = showcaseGlowImage.rectTransform.anchorMax = showcaseGlowImage.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        showcaseGlowImage.rectTransform.anchoredPosition = showcaseAnchorBase;
        showcaseGlowImage.rectTransform.sizeDelta = new Vector2(680f, 680f);
        if (emberGlowSprite == null) showcaseGlowImage.color = Color.clear;

        // Main large 2D relic artwork
        showcaseArtworkImage = MakeImage(centerZone, "ShowcaseArtwork", Color.white);
        showcaseArtworkImage.preserveAspect = true;
        showcaseArtworkRect = showcaseArtworkImage.rectTransform;
        showcaseArtworkRect.anchorMin = showcaseArtworkRect.anchorMax = showcaseArtworkRect.pivot = new Vector2(0.5f, 0.5f);
        showcaseArtworkRect.anchoredPosition = showcaseAnchorBase;
        showcaseArtworkRect.sizeDelta = new Vector2(540f, 540f);

        // Fallback geometric placeholder root if no sprite is assigned
        showcaseFallbackRoot = CreateUi("ShowcaseFallback", centerZone);
        RectTransform fbRect = showcaseFallbackRoot.GetComponent<RectTransform>();
        fbRect.anchorMin = fbRect.anchorMax = fbRect.pivot = new Vector2(0.5f, 0.5f);
        fbRect.anchoredPosition = showcaseAnchorBase;
        fbRect.sizeDelta = new Vector2(360f, 360f);
        showcaseFallbackRoot.SetActive(false);
    }

    private void RebuildFallbackShowcaseParts(int index)
    {
        if (showcaseFallbackRoot == null) return;
        for (int i = showcaseFallbackRoot.transform.childCount - 1; i >= 0; i--)
        {
            Destroy(showcaseFallbackRoot.transform.GetChild(i).gameObject);
        }
        showcaseFallbackParts.Clear();

        RectTransform glyphs = CreateUi("Emblem", showcaseFallbackRoot.GetComponent<RectTransform>()).GetComponent<RectTransform>();
        glyphs.anchorMin = glyphs.anchorMax = glyphs.pivot = new Vector2(0.5f, 0.5f);
        glyphs.sizeDelta = new Vector2(220f, 220f);
        BuildPlaceholderGlyph(glyphs, index, showcaseFallbackParts);
        foreach (Image p in showcaseFallbackParts)
        {
            p.rectTransform.anchoredPosition *= 2.8f;
            p.rectTransform.sizeDelta *= 2.8f;
            p.color = new Color(Bone.r, Bone.g, Bone.b, 0.35f);
        }

        TextMeshProUGUI note = MakeText(showcaseFallbackRoot.GetComponent<RectTransform>(), "FallbackTag", bodyFont, 14f, Ash, TextAlignmentOptions.Center, FontStyles.Bold, 3f);
        note.text = "PLACEHOLDER ARTWORK";
        SetBottom(note.rectTransform, -34f, 22f);
    }

    /// <summary>Simple angular silhouettes per accessory until real icon/artwork sprites are assigned.</summary>
    private void BuildPlaceholderGlyph(RectTransform root, int index, List<Image> parts)
    {
        switch (index % 6)
        {
            case 0:
                parts.Add(Part(root, new Vector2(0f, 24f), new Vector2(4f, 22f), 0f));
                parts.Add(Part(root, new Vector2(0f, -6f), new Vector2(30f, 30f), 45f));
                break;
            case 1:
                parts.Add(Part(root, new Vector2(-9f, 0f), new Vector2(12f, 58f), -28f));
                parts.Add(Part(root, new Vector2(11f, 0f), new Vector2(12f, 58f), -28f));
                break;
            case 2:
                parts.Add(Part(root, new Vector2(-20f, 0f), new Vector2(15f, 15f), 45f));
                parts.Add(Part(root, new Vector2(0f, 8f), new Vector2(18f, 18f), 45f));
                parts.Add(Part(root, new Vector2(20f, 0f), new Vector2(15f, 15f), 45f));
                break;
            case 3:
                parts.Add(Part(root, Vector2.zero, new Vector2(34f, 34f), 0f));
                parts.Add(Part(root, Vector2.zero, new Vector2(34f, 34f), 45f));
                break;
            case 4:
                parts.Add(Part(root, Vector2.zero, new Vector2(10f, 58f), 45f));
                parts.Add(Part(root, Vector2.zero, new Vector2(10f, 58f), -45f));
                break;
            default:
                parts.Add(Part(root, new Vector2(0f, 16f), new Vector2(18f, 18f), 45f));
                parts.Add(Part(root, new Vector2(0f, -10f), new Vector2(30f, 30f), 45f));
                break;
        }
    }

    private Image Part(RectTransform root, Vector2 pos, Vector2 size, float rotation)
    {
        Image img = MakeImage(root, "Part", Color.white);
        img.rectTransform.anchorMin = img.rectTransform.anchorMax = img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        img.rectTransform.anchoredPosition = pos;
        img.rectTransform.sizeDelta = size;
        img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotation);
        return img;
    }

    private void BuildRightColumn(RectTransform body)
    {
        RectTransform right = CreateUi("RightColumn", body).GetComponent<RectTransform>();
        right.anchorMin = new Vector2(0f, 0f);
        right.anchorMax = new Vector2(1f, 1f);
        right.offsetMin = new Vector2(1072f, 0f);
        right.offsetMax = Vector2.zero;

        // --- Title block + framed level transition ---
        detailSlotText = MakeText(right, "SlotTag", bodyFont, 14f, Ash, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, 2f);
        SetTop(detailSlotText.rectTransform, 4f, 20f);

        detailNameText = MakeText(right, "Name", headerFont, 40f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, 1f);
        detailNameText.textWrappingMode = TextWrappingModes.NoWrap;
        detailNameText.enableAutoSizing = true;
        detailNameText.fontSizeMin = 28f;
        detailNameText.fontSizeMax = 40f;
        SetTop(detailNameText.rectTransform, 28f, 48f, 0f, 175f);

        BuildFramedLevelTransition(right);

        // --- Compact 2-column horizontal stats (reference style) ---
        Image s1Mark = MakeImage(right, "Stat1Mark", Vermilion);
        s1Mark.rectTransform.anchorMin = s1Mark.rectTransform.anchorMax = new Vector2(0f, 1f);
        s1Mark.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        s1Mark.rectTransform.anchoredPosition = new Vector2(6f, -110f);
        s1Mark.rectTransform.sizeDelta = new Vector2(9f, 9f);
        s1Mark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        stat1Text = MakeText(right, "Stat1", bodyFont, 19f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetTop(stat1Text.rectTransform, 94f, 32f, 22f, 360f);

        Image s2Mark = MakeImage(right, "Stat2Mark", Vermilion);
        s2Mark.rectTransform.anchorMin = s2Mark.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        s2Mark.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        s2Mark.rectTransform.anchoredPosition = new Vector2(16f, -110f);
        s2Mark.rectTransform.sizeDelta = new Vector2(9f, 9f);
        s2Mark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        stat2Text = MakeText(right, "Stat2", bodyFont, 19f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetTop(stat2Text.rectTransform, 94f, 32f, 376f, 0f);

        Hairline(right, 144f);

        // --- Tier 1 passive + description ---
        BuildLevelPill(right, "Tier1Pill", new Vector2(0f, -159f), out tier1BoxFrame, out tier1BoxNum);
        tier1TitleText = MakeText(right, "Tier1Title", bodyFont, 20f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetTop(tier1TitleText.rectTransform, 158f, 28f, 38f, 0f);

        detailDescText = MakeText(right, "Description", bodyFont, 17f, Soft, TextAlignmentOptions.TopLeft, FontStyles.Normal, 0f, 7f);
        SetTop(detailDescText.rectTransform, 196f, 132f, 38f, 0f);

        // --- Tier 2 passive milestone (dimmed until unlocked) ---
        BuildLevelPill(right, "Tier2Pill", new Vector2(0f, -343f), out tier2BoxFrame, out tier2BoxNum);
        tier2TitleText = MakeText(right, "Tier2Title", bodyFont, 19f, Ash, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetTop(tier2TitleText.rectTransform, 342f, 28f, 38f, 0f);

        tier2NoteText = MakeText(right, "Tier2Note", bodyFont, 16f, Dimmed, TextAlignmentOptions.TopLeft, FontStyles.Normal, 0f, 5f);
        SetTop(tier2NoteText.rectTransform, 376f, 54f, 38f, 0f);

        // --- Materials (anchored cleanly above the action bar) ---
        BuildMaterialTable(right);

        // --- Status + hold button + bottom key hints ---
        statusToastText = MakeText(right, "StatusToast", bodyFont, 15f, Jade, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetBottom(statusToastText.rectTransform, 98f, 22f);

        BuildHoldButton(right);

        footerHintsText = MakeText(right, "FooterKeyHints", bodyFont, 14f, Ash, TextAlignmentOptions.MidlineRight, FontStyles.Normal);
        footerHintsText.text = "[E] Đeo / Tháo    ·    [Space / Chuột] Giữ cường hóa    ·    [A / D] Chuyển món    ·    [ESC] Quay lại";
        SetBottom(footerHintsText.rectTransform, 0f, 24f);
    }

    private void BuildFramedLevelTransition(RectTransform right)
    {
        RectTransform group = CreateUi("LevelTransition", right).GetComponent<RectTransform>();
        group.anchorMin = group.anchorMax = group.pivot = new Vector2(1f, 1f);
        group.anchoredPosition = new Vector2(0f, -32f);
        group.sizeDelta = new Vector2(160f, 44f);

        BuildLevelPill(group, "CurLevelBox", new Vector2(-128f, 0f), out curLevelBoxFrame, out curLevelBoxNum, 38f, 20f, isRightAnchored: true);

        TextMeshProUGUI arrow = MakeText(group, "LevelArrow", bodyFont, 24f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        arrow.text = "»";
        arrow.rectTransform.anchorMin = arrow.rectTransform.anchorMax = arrow.rectTransform.pivot = new Vector2(1f, 0.5f);
        arrow.rectTransform.anchoredPosition = new Vector2(-72f, 1f);
        arrow.rectTransform.sizeDelta = new Vector2(36f, 38f);
        levelArrowObj = arrow.gameObject;

        BuildLevelPill(group, "NextLevelBox", new Vector2(-19f, 0f), out nextLevelBoxFrame, out nextLevelBoxNum, 38f, 20f, isRightAnchored: true);
        nextLevelBoxObj = nextLevelBoxFrame.gameObject;

        maxLevelBadgeText = MakeText(group, "MaxLevelTag", bodyFont, 18f, Vermilion, TextAlignmentOptions.MidlineRight, FontStyles.Bold, 2f);
        maxLevelBadgeText.text = "CẤP TỐI ĐA";
        maxLevelBadgeText.rectTransform.anchorMin = maxLevelBadgeText.rectTransform.anchorMax = maxLevelBadgeText.rectTransform.pivot = new Vector2(1f, 0.5f);
        maxLevelBadgeText.rectTransform.anchoredPosition = new Vector2(-50f, 0f);
        maxLevelBadgeText.rectTransform.sizeDelta = new Vector2(130f, 38f);
        maxLevelBadgeText.gameObject.SetActive(false);
    }

    private void BuildLevelPill(RectTransform parent, string name, Vector2 anchoredPos, out Image frameImg, out TMP_Text numText,
        float boxSize = 26f, float fontSize = 14f, bool isRightAnchored = false)
    {
        RectTransform pill = MakeImage(parent, name, Bone).rectTransform;
        if (isRightAnchored)
        {
            pill.anchorMin = pill.anchorMax = pill.pivot = new Vector2(1f, 0.5f);
        }
        else
        {
            pill.anchorMin = pill.anchorMax = pill.pivot = new Vector2(0f, 1f);
        }
        pill.anchoredPosition = anchoredPos;
        pill.sizeDelta = new Vector2(boxSize, boxSize);
        frameImg = pill.GetComponent<Image>();

        Image inner = MakeImage(pill, "In", new Color(0.055f, 0.052f, 0.060f, 0.96f));
        Stretch(inner.rectTransform, 1.8f, 1.8f);

        numText = MakeText(pill, "Num", bodyFont, fontSize, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(numText.rectTransform);
    }

    private void BuildMaterialTable(RectTransform parent)
    {
        costSectionObj = CreateUi("Materials", parent);
        RectTransform sec = costSectionObj.GetComponent<RectTransform>();
        SetBottom(sec, 128f, 152f);

        matOwnedHeaderText = MakeText(sec, "HeadOwned", bodyFont, 14f, Ash, TextAlignmentOptions.Center, FontStyles.Normal);
        matOwnedHeaderText.text = "Hiện có";
        SetRightCol(matOwnedHeaderText.rectTransform, 118f, 90f);
        matCostHeaderText = MakeText(sec, "HeadCost", bodyFont, 14f, Ash, TextAlignmentOptions.Center, FontStyles.Normal);
        matCostHeaderText.text = "Cần";
        SetRightCol(matCostHeaderText.rectTransform, 14f, 90f);

        ClampToTop(matOwnedHeaderText.rectTransform, 22f);
        ClampToTop(matCostHeaderText.rectTransform, 22f);

        Image headLine = MakeImage(sec, "HeadLine", Hair);
        SetTop(headLine.rectTransform, 24f, 1f);

        matRows.Clear();
        matIcons.Clear();
        matNames.Clear();
        matOwned.Clear();
        matCost.Clear();

        for (int i = 0; i < 3; i++)
        {
            RectTransform row = CreateUi($"Row_{i}", sec).GetComponent<RectTransform>();
            SetTop(row, 28f + i * 40f, 40f);

            Image dia = MakeImage(row, "Tier", Bone);
            dia.rectTransform.anchorMin = dia.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            dia.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            dia.rectTransform.anchoredPosition = new Vector2(8f, 0f);
            dia.rectTransform.sizeDelta = new Vector2(9f, 9f);
            dia.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            TextMeshProUGUI nm = MakeText(row, "Name", bodyFont, 18f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            Stretch(nm.rectTransform);
            nm.rectTransform.offsetMin = new Vector2(28f, 0f);
            nm.rectTransform.offsetMax = new Vector2(-220f, 0f);

            TextMeshProUGUI owned = MakeText(row, "Owned", bodyFont, 19f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
            SetRightCol(owned.rectTransform, 118f, 90f);
            TextMeshProUGUI cost = MakeText(row, "Cost", bodyFont, 19f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
            SetRightCol(cost.rectTransform, 14f, 90f);

            Image rowLine = MakeImage(row, "Line", new Color(1f, 1f, 1f, 0.06f));
            SetBottom(rowLine.rectTransform, 0f, 1f);

            matRows.Add(row.gameObject);
            matIcons.Add(dia);
            matNames.Add(nm);
            matOwned.Add(owned);
            matCost.Add(cost);
        }
    }

    private void BuildHoldButton(RectTransform parent)
    {
        // Left side: Equip / Unequip toggle button (33% width)
        RectTransform eqRt = CreateUi("BtnEquip", parent).GetComponent<RectTransform>();
        eqRt.anchorMin = new Vector2(0f, 0f);
        eqRt.anchorMax = new Vector2(0.33f, 0f);
        eqRt.pivot = new Vector2(0f, 0f);
        eqRt.offsetMin = new Vector2(0f, 36f);
        eqRt.offsetMax = new Vector2(-8f, 92f);

        equipBorder = eqRt.gameObject.AddComponent<Image>();
        equipBorder.color = Bone;
        equipBtn = eqRt.gameObject.AddComponent<Button>();
        equipBtn.onClick.AddListener(() => TryToggleEquipSelected());

        equipFill = MakeImage(eqRt, "Fill", new Color(0.08f, 0.08f, 0.095f, 0.92f));
        Stretch(equipFill.rectTransform, 1.5f, 1.5f);

        equipLabel = MakeText(equipFill.rectTransform, "Label", bodyFont, 17f, Bone, TextAlignmentOptions.Center, FontStyles.Bold, 1f);
        Stretch(equipLabel.rectTransform, 8f, 0f);

        // Right side: Hold-to-upgrade button (67% width)
        RectTransform btn = CreateUi("BtnForge", parent).GetComponent<RectTransform>();
        btn.anchorMin = new Vector2(0.33f, 0f);
        btn.anchorMax = new Vector2(1f, 0f);
        btn.pivot = new Vector2(1f, 0f);
        btn.offsetMin = new Vector2(8f, 36f);
        btn.offsetMax = new Vector2(0f, 92f);

        upgradeBorder = btn.gameObject.AddComponent<Image>();
        upgradeBorder.color = Bone;

        upgradeFill = MakeImage(btn, "Fill", ActionBarLight);
        Stretch(upgradeFill.rectTransform, 1.5f, 1.5f);

        Image prog = MakeImage(upgradeFill.rectTransform, "HoldProgressFill", new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.45f));
        upgradeProgressRect = prog.rectTransform;
        upgradeProgressRect.anchorMin = new Vector2(0f, 0f);
        upgradeProgressRect.anchorMax = new Vector2(0f, 1f);
        upgradeProgressRect.offsetMin = Vector2.zero;
        upgradeProgressRect.offsetMax = Vector2.zero;

        RectTransform content = CreateUi("Content", upgradeFill.rectTransform).GetComponent<RectTransform>();
        Stretch(content, 24f, 0f);
        HorizontalLayoutGroup hlg = content.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 16f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        upgradeLabel = MakeText(content, "Label", bodyFont, 20f, Ink, TextAlignmentOptions.Center, FontStyles.Bold, 1.5f);

        RectTransform costGroup = CreateUi("CostGroup", content).GetComponent<RectTransform>();
        HorizontalLayoutGroup chlg = costGroup.gameObject.AddComponent<HorizontalLayoutGroup>();
        chlg.spacing = 6f;
        chlg.childAlignment = TextAnchor.MiddleCenter;
        chlg.childControlWidth = true;
        chlg.childControlHeight = true;
        chlg.childForceExpandWidth = false;
        chlg.childForceExpandHeight = false;

        upgradeCoinIcon = MakeImage(costGroup, "GoldIcon", Color.white, sunCoinIconSprite);
        upgradeCoinIcon.preserveAspect = true;
        LayoutElement coinLe = upgradeCoinIcon.gameObject.AddComponent<LayoutElement>();
        coinLe.preferredWidth = 24f;
        coinLe.preferredHeight = 24f;

        upgradeCostLabel = MakeText(costGroup, "CostLabel", bodyFont, 20f, Ink, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);

        EventTrigger trigger = btn.gameObject.AddComponent<EventTrigger>();
        AddTriggerEntry(trigger, EventTriggerType.PointerDown, () => { if (canCurrentlyUpgrade) isPointerHolding = true; });
        AddTriggerEntry(trigger, EventTriggerType.PointerUp, () => isPointerHolding = false);
        AddTriggerEntry(trigger, EventTriggerType.PointerExit, () => isPointerHolding = false);
    }

    // =====================================================================
    // Small UI helpers
    // =====================================================================

    private static GameObject CreateUi(string name, RectTransform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private static Image MakeImage(RectTransform parent, string name, Color color, Sprite sprite = null, bool sliced = false)
    {
        GameObject go = CreateUi(name, parent);
        Image img = go.AddComponent<Image>();
        img.color = color;
        img.sprite = sprite;
        if (sprite != null && sliced) img.type = Image.Type.Sliced;
        img.raycastTarget = false;
        return img;
    }

    private TextMeshProUGUI MakeText(RectTransform parent, string name, TMP_FontAsset font, float size, Color color,
        TextAlignmentOptions align, FontStyles style = FontStyles.Normal, float charSpacing = 0f, float lineSpacing = 0f)
    {
        GameObject go = CreateUi(name, parent);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.font = font;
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
        Image line = MakeImage(parent, "Hairline", Hair);
        SetTop(line.rectTransform, y, 1f);
    }

    private static void AddHover(GameObject go, Action onEnter, Action onExit)
    {
        EventTrigger et = go.GetComponent<EventTrigger>();
        if (et == null) et = go.AddComponent<EventTrigger>();
        AddTriggerEntry(et, EventTriggerType.PointerEnter, onEnter);
        AddTriggerEntry(et, EventTriggerType.PointerExit, onExit);
    }

    private static void AddTriggerEntry(EventTrigger trigger, EventTriggerType type, Action action)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(_ => action?.Invoke());
        trigger.triggers.Add(entry);
    }
}
