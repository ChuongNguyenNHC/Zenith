using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Fullscreen Ink & Ember Inventory & Quest Journal interface bound to [Tab] and [J].
/// Features 4 clean tabs:
/// - Tab 0 ("Phụ Kiện"): 2 equipped medallion slots + uncluttered 6-relic collection + Detail & Character Stats.
/// - Tab 2 ("Túi Đồ"): Dedicated backpack for Quick Consumables, Upgrade Stones/Gold, and Story Key Items.
/// - Tab 1 ("Chiêu Thức"): Master NPC martial-arts roster & 8-slot combat bar (Q, F, G, H, Z, X, C, V).
/// - Tab 3 ("Nhiệm Vụ"): Genshin-inspired Quest Journal with step checklists, lore synopsis, and live HUD tracking.
/// </summary>
public class InventoryPanelUI : MonoBehaviour
{
    public enum InventoryTab
    {
        Items = 0,
        Skills = 1,
        Bag = 2,
        Quests = 3
    }

    public static InventoryPanelUI Instance { get; private set; }
    public static bool IsVisible => Instance != null && Instance.isOpen;

    private static InventoryTab? pendingInitialTab;
    public static void RequestInitialTab(InventoryTab tab) => pendingInitialTab = tab;

    [Header("UI Assets (Ink & Ember)")]
    [SerializeField] private TMP_FontAsset headerFont;
    [SerializeField] private TMP_FontAsset bodyFont;
    [SerializeField] private Sprite panelBevelSprite;
    [SerializeField] private Sprite brushDividerSprite;
    [SerializeField] private Sprite vignetteSprite;
    [SerializeField] private Sprite sunCoinSprite;
    [SerializeField] private Sprite keycapSprite;
    [SerializeField] private Sprite brushHoverSprite;
    [SerializeField] private Sprite inkBrushBgSprite;
    [SerializeField] private Sprite inkCardSprite;
    [SerializeField] private Sprite[] accessoryArtworks = new Sprite[8];

    // Matte transparent obsidian ink surfaces keep illustrations and selected actions ahead of decoration.
    private static readonly Color InkBackdrop = ZenithInkTheme.InkBackdrop;
    private static readonly Color PanelBg = ZenithInkTheme.ObsidianPanel;
    private static readonly Color TileBg = ZenithInkTheme.ObsidianSlot;
    private static readonly Color TileInset = ZenithInkTheme.ObsidianSurface;
    private static readonly Color TileSelected = ZenithInkTheme.ObsidianSelected;
    private static readonly Color TileLocked = new Color(0.035f, 0.035f, 0.045f, 0.80f);
    private static readonly Color Bone = ZenithInkTheme.BoneIvory;
    private static readonly Color Soft = ZenithInkTheme.SoftBone;
    private static readonly Color Ash = ZenithInkTheme.AshMuted;
    private static readonly Color Dim = ZenithInkTheme.DimBone;
    private static readonly Color AccentBone = ZenithInkTheme.CinderWhite;
    private static readonly Color Vermilion = ZenithInkTheme.Vermilion;
    private static readonly Color TabBrushVermilion = new Color(0.840f, 0.190f, 0.130f, 0.90f);
    private static readonly Color Jade = ZenithInkTheme.Jade;
    private static readonly Color InkDark = new Color(0.045f, 0.042f, 0.050f, 1f);

    private static readonly string[] DefaultSkillKeys = { "Q", "F", "G", "H", "Z", "X", "C", "V" };

    private Canvas rootCanvas;
    private CanvasGroup rootGroup;
    private RectTransform sheetRt;
    private float openAnimProgress = 1f;
    private bool isOpen;
    private InventoryTab activeTab = InventoryTab.Items;
    private int selectedAccessoryIndex;
    private int selectedSkillIndex;
    private int selectedBagKind;   // 0=consumable, 1=material, 2=keyItem
    private int selectedBagIndex;
    private int selectedQuestIndex;
    private PlayerController activePlayer;

    // Header & Tabs
    private Image tabItemsBrushStreak;
    private TMP_Text tabItemsLabel;
    private Image tabBagBrushStreak;
    private TMP_Text tabBagLabel;
    private Image tabSkillsBrushStreak;
    private TMP_Text tabSkillsLabel;
    private Image tabQuestsBrushStreak;
    private TMP_Text tabQuestsLabel;
    private TMP_Text closeHintText;
    private TMP_Text navigationHintText;
    private readonly List<(TMP_Text text, string vi, string en)> localizedLabels = new();

    // Tab Bodies
    private GameObject inventoryTabRoot;
    private GameObject bagTabRoot;
    private GameObject skillsTabRoot;
    private GameObject questsTabRoot;

    // Tab 0 — Relics: 2 Equipped Slots + Clean 6-Relic Grid
    private TMP_Text equippedCounterText;
    private readonly Image[] loadSlotBorders = new Image[2];
    private readonly Image[] loadSlotArts = new Image[2];
    private readonly TMP_Text[] loadSlotNames = new TMP_Text[2];
    private readonly TMP_Text[] loadSlotSubs = new TMP_Text[2];
    private readonly List<Image> accBorders = new List<Image>();
    private readonly List<Image> accFills = new List<Image>();
    private readonly List<Image> accSelectionMarks = new List<Image>();
    private readonly List<Image> accArtImages = new List<Image>();
    private readonly List<TMP_Text> accFallbackLetters = new List<TMP_Text>();
    private readonly List<TMP_Text> accNameLabels = new List<TMP_Text>();
    private readonly List<TMP_Text> accLevelLabels = new List<TMP_Text>();
    private readonly List<GameObject> accEquippedBadges = new List<GameObject>();
    private readonly List<GameObject> accLockedBadges = new List<GameObject>();

    // Tab 0 — Right: Detail & Total stats
    private TMP_Text detailSlotText;
    private TMP_Text detailNameText;
    private TMP_Text detailStatusText;
    private TMP_Text detailStatsText;
    private TMP_Text detailPassivesText;
    private Button equipButton;
    private Image equipButtonBorder;
    private Image equipButtonFill;
    private TMP_Text equipButtonLabel;
    private TMP_Text feedbackText;
    private TMP_Text totalStatsLeftText;
    private TMP_Text totalStatsRightText;
    private TMP_Text activePassivesText;

    // Tab 2 — Bag: Consumables, Materials & Story Key Items
    private readonly List<Image> bagConsFills = new List<Image>();
    private readonly List<Image> bagConsSelections = new List<Image>();
    private readonly List<TMP_Text> itemKeyTexts = new List<TMP_Text>();
    private readonly List<TMP_Text> itemTitleTexts = new List<TMP_Text>();
    private readonly List<TMP_Text> itemDescTexts = new List<TMP_Text>();
    private readonly List<TMP_Text> itemCountTexts = new List<TMP_Text>();
    private readonly List<Button> itemUseButtons = new List<Button>();
    private readonly List<Image> itemUseBtnFills = new List<Image>();
    private readonly List<Image> bagMatFills = new List<Image>();
    private readonly List<Image> bagMatSelections = new List<Image>();
    private TMP_Text stone1Text;
    private TMP_Text stone2Text;
    private TMP_Text stone3Text;
    private TMP_Text goldText;
    private readonly List<Image> bagKeyFills = new List<Image>();
    private readonly List<Image> bagKeySelections = new List<Image>();
    private readonly List<TMP_Text> bagKeyTitles = new List<TMP_Text>();
    private readonly List<TMP_Text> bagKeyStatusTexts = new List<TMP_Text>();
    private RectTransform bagDetailIconHost;
    private TMP_Text bagDetailTagText;
    private TMP_Text bagDetailNameText;
    private TMP_Text bagDetailCountText;
    private TMP_Text bagDetailDescText;
    private TMP_Text bagDetailLoreText;
    private Button bagUseButton;
    private Image bagUseBorder;
    private TMP_Text bagUseLabel;
    private TMP_Text bagFeedbackText;

    // Tab 3 — Quests: Genshin-Style Quest Journal
    private sealed class QuestCardView
    {
        public string QuestId;
        public Image Fill;
        public Image Selection;
        public Image CategoryStripe;
        public TMP_Text CategoryText;
        public TMP_Text TitleText;
        public TMP_Text ProgressText;
        public GameObject TrackingPip;
    }
    private readonly List<QuestCardView> questCardViews = new List<QuestCardView>(3);
    private TMP_Text questDetailCatText;
    private TMP_Text questDetailRegionText;
    private TMP_Text questDetailTitleText;
    private TMP_Text questDetailSynopsisText;
    private TMP_Text questDetailStepsText;
    private TMP_Text questDetailRewardText;
    private Button questTrackBtn;
    private Image questTrackBorder;
    private TMP_Text questTrackLabel;

    // Tab 1 — Chiêu Thức
    private TMP_Text skillLearnedCounterText;
    private readonly List<SkillRosterRowView> skillRosterViews = new List<SkillRosterRowView>(8);
    private Image skillDetailIcon;
    private GameObject skillDetailFallbackRoot;
    private TMP_Text skillDetailFallbackGlyph;
    private TMP_Text skillDetailTierText;
    private TMP_Text skillDetailStatusText;
    private TMP_Text skillDetailNameText;
    private TMP_Text skillStatDamageText;
    private TMP_Text skillStatPostureText;
    private TMP_Text skillStatCooldownText;
    private TMP_Text skillStatRangeText;
    private TMP_Text skillDetailEffectText;
    private TMP_Text skillDetailDescText;
    private TMP_Text skillActionHintText;
    private Button skillQuickActionBtn;
    private Image skillQuickActionBorder;
    private Image skillQuickActionFill;
    private TMP_Text skillQuickActionLabel;
    private TMP_Text skillFeedbackText;
    private readonly List<SkillHotbarSlotView> skillSlotViews = new List<SkillHotbarSlotView>(PlayerSkillService.TotalHotbarSlots);

    private class SkillRosterRowView
    {
        public Image Border;
        public Image Fill;
        public Image Selection;
        public Image Icon;
        public GameObject FallbackRoot;
        public TMP_Text FallbackGlyph;
        public TMP_Text NameText;
        public TMP_Text SubText;
        public Image BadgeBg;
        public TMP_Text BadgeText;
    }

    private class SkillHotbarSlotView
    {
        public Image Border;
        public Image Fill;
        public Image Selection;
        public TMP_Text KeyText;
        public Image Icon;
        public TMP_Text EmptyText;
        public TMP_Text NameText;
        public TMP_Text ActiveBadge;
    }

    public int SelectedAccessoryIndex => selectedAccessoryIndex;
    public int SelectedSkillIndex => selectedSkillIndex;
    public InventoryTab ActiveTab => activeTab;

    public static InventoryPanelUI EnsureInstance()
    {
        if (Instance != null) return Instance;
        var existing = FindAnyObjectByType<InventoryPanelUI>(FindObjectsInactive.Include);
        if (existing != null)
        {
            existing.gameObject.SetActive(true);
            return existing;
        }
        var go = new GameObject("ZenithInventoryPanelUI");
        return go.AddComponent<InventoryPanelUI>();
    }

    public void ConfigureAssets(
        TMP_FontAsset header,
        TMP_FontAsset body,
        Sprite panelBevel,
        Sprite brushDivider,
        Sprite vignette,
        Sprite sunCoin,
        Sprite keycap,
        Sprite[] artworks,
        Sprite brushHover = null,
        Sprite inkBrushBg = null,
        Sprite inkCard = null)
    {
        headerFont = header;
        bodyFont = body;
        panelBevelSprite = panelBevel;
        brushDividerSprite = brushDivider;
        vignetteSprite = vignette;
        sunCoinSprite = sunCoin;
        keycapSprite = keycap;
        if (brushHover != null)
        {
            brushHoverSprite = brushHover;
        }
        if (inkBrushBg != null)
        {
            inkBrushBgSprite = inkBrushBg;
        }
        if (inkCard != null)
        {
            inkCardSprite = inkCard;
        }
        if (artworks != null && artworks.Length > 0)
        {
            accessoryArtworks = artworks;
            PlayerInventoryService.RegisterAccessoryArtworks(artworks);
        }
    }

    public void SetBrushHoverSprite(Sprite brushHover)
    {
        if (brushHover == null) return;
        brushHoverSprite = brushHover;
        if (tabItemsBrushStreak != null) tabItemsBrushStreak.sprite = brushHover;
        if (tabSkillsBrushStreak != null) tabSkillsBrushStreak.sprite = brushHover;
    }

    public void SetInkBrushBgSprite(Sprite inkBrushBg)
    {
        if (inkBrushBg == null) return;
        inkBrushBgSprite = inkBrushBg;
    }

    public void SetInkCardSprite(Sprite inkCard)
    {
        if (inkCard == null) return;
        inkCardSprite = inkCard;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void HookPlayerInventoryAutoSpawn()
    {
        PlayerController.OnInventoryStateChanged -= HandleGlobalInventoryToggle;
        PlayerController.OnInventoryStateChanged += HandleGlobalInventoryToggle;
    }

    private static void HandleGlobalInventoryToggle(PlayerController player, bool open)
    {
        if (open)
        {
            var ui = EnsureInstance();
            ui.SetOpen(player, true);
        }
        else if (Instance != null)
        {
            Instance.SetOpen(player, false);
        }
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
        if (accessoryArtworks != null && accessoryArtworks.Length > 0)
        {
            PlayerInventoryService.RegisterAccessoryArtworks(accessoryArtworks);
        }
        EnsureCanvas();
        SetVisibleImmediate(false);
    }

    private void OnEnable()
    {
        PlayerInventoryService.OnInventoryChanged += RefreshIfOpen;
        PlayerSkillService.OnSkillsChanged += RefreshIfOpen;
        ZenithProgressionState.OnProgressionChanged += RefreshIfOpen;
        GameSettingsService.OnSettingsChanged += RefreshIfOpen;
        LocalizationService.OnLanguageChanged += RefreshIfOpen;
    }

    private void OnDisable()
    {
        PlayerInventoryService.OnInventoryChanged -= RefreshIfOpen;
        PlayerSkillService.OnSkillsChanged -= RefreshIfOpen;
        ZenithProgressionState.OnProgressionChanged -= RefreshIfOpen;
        GameSettingsService.OnSettingsChanged -= RefreshIfOpen;
        LocalizationService.OnLanguageChanged -= RefreshIfOpen;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (!isOpen) return;
        if (openAnimProgress < 1f)
        {
            openAnimProgress = Mathf.MoveTowards(openAnimProgress, 1f, Time.unscaledDeltaTime / 0.22f);
            float eased = 1f - Mathf.Pow(1f - openAnimProgress, 4f);
            rootGroup.alpha = eased;
            if (sheetRt != null)
            {
                sheetRt.anchoredPosition = Vector2.left * (24f * (1f - eased));
            }
        }
        else
        {
            rootGroup.alpha = 1f;
            if (sheetRt != null) sheetRt.anchoredPosition = Vector2.zero;
        }

        // Sync if player closed/destroyed externally
        if (activePlayer == null || !activePlayer.IsInventoryOpen || PauseMenuController.IsPaused ||
            MasterNpcDialogueUI.IsOpen || AccessoryUpgradeUI.IsOpen || MasterSkillLearnUI.IsOpen)
        {
            SetVisibleImmediate(false);
            return;
        }

        if (Keyboard.current == null) return;

        // Tab cycling via [ and ]
        if (Keyboard.current.leftBracketKey.wasPressedThisFrame)
        {
            CycleTab(-1);
            return;
        }
        if (Keyboard.current.rightBracketKey.wasPressedThisFrame)
        {
            CycleTab(1);
            return;
        }

        if (activeTab == InventoryTab.Items)
        {
            int count = PlayerInventoryService.Accessories.Count;
            if (count > 0)
            {
                int cols = count > 6 ? 4 : 3;
                if (Keyboard.current.leftArrowKey.wasPressedThisFrame)
                    SelectAccessory((selectedAccessoryIndex - 1 + count) % count);
                else if (Keyboard.current.rightArrowKey.wasPressedThisFrame)
                    SelectAccessory((selectedAccessoryIndex + 1) % count);
                else if (Keyboard.current.upArrowKey.wasPressedThisFrame)
                    SelectAccessory((selectedAccessoryIndex - cols + count) % count);
                else if (Keyboard.current.downArrowKey.wasPressedThisFrame)
                    SelectAccessory((selectedAccessoryIndex + cols) % count);
            }
            if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                TryToggleEquipSelected();
            }
        }
        else if (activeTab == InventoryTab.Skills)
        {
            int skillCount = PlayerSkillService.AllSkills.Count;
            if (skillCount > 0)
            {
                if (Keyboard.current.upArrowKey.wasPressedThisFrame)
                    SelectSkill((selectedSkillIndex - 1 + skillCount) % skillCount);
                else if (Keyboard.current.downArrowKey.wasPressedThisFrame)
                    SelectSkill((selectedSkillIndex + 1) % skillCount);
            }
        }
        else if (activeTab == InventoryTab.Bag)
        {
            if (Keyboard.current.upArrowKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame)
                StepBagSelection(-1);
            else if (Keyboard.current.downArrowKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame)
                StepBagSelection(1);
            else if ((Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame) && selectedBagKind == 0)
                TryUseSelectedBagItem();
        }
        else if (activeTab == InventoryTab.Quests)
        {
            int qCount = questCardViews.Count;
            if (qCount > 0)
            {
                if (Keyboard.current.upArrowKey.wasPressedThisFrame)
                    SelectQuest((selectedQuestIndex - 1 + qCount) % qCount);
                else if (Keyboard.current.downArrowKey.wasPressedThisFrame)
                    SelectQuest((selectedQuestIndex + 1) % qCount);
            }
            if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                TrackSelectedQuest();
            }
        }
    }

    private static readonly InventoryTab[] TabOrder =
    {
        InventoryTab.Items,
        InventoryTab.Bag,
        InventoryTab.Skills,
        InventoryTab.Quests
    };

    private void CycleTab(int step)
    {
        int idx = Array.IndexOf(TabOrder, activeTab);
        if (idx < 0) idx = 0;
        int next = (idx + step + TabOrder.Length) % TabOrder.Length;
        SelectTab(TabOrder[next], playAudio: true);
    }

    public void SetOpen(PlayerController player, bool open)
    {
        activePlayer = player != null ? player : FindAnyObjectByType<PlayerController>();
        EnsureCanvas();
        if (open)
        {
            InventoryTab initialTab = pendingInitialTab ?? InventoryTab.Items;
            pendingInitialTab = null;

            isOpen = true;
            if (feedbackText != null) feedbackText.text = string.Empty;
            if (skillFeedbackText != null) skillFeedbackText.text = string.Empty;
            if (bagFeedbackText != null) bagFeedbackText.text = string.Empty;
            rootCanvas.gameObject.SetActive(true);
            openAnimProgress = 0f;
            rootGroup.alpha = 0f;
            if (sheetRt != null) sheetRt.anchoredPosition = Vector2.left * 24f;
            rootGroup.interactable = true;
            rootGroup.blocksRaycasts = true;
            UIAudioHooks.Play(UISound.PauseOpen);
            SelectTab(initialTab, playAudio: false);
        }
        else
        {
            bool wasOpen = isOpen;
            pendingInitialTab = null;
            SetVisibleImmediate(false);
            if (wasOpen) UIAudioHooks.Play(UISound.PauseOpen);
        }
    }

    public void SelectTab(int tabIndex)
    {
        InventoryTab resolved = Enum.IsDefined(typeof(InventoryTab), tabIndex)
            ? (InventoryTab)tabIndex
            : InventoryTab.Items;
        SelectTab(resolved, playAudio: true);
    }

    public void SelectTab(InventoryTab tab, bool playAudio = true)
    {
        EnsureCanvas();
        if (playAudio && activeTab != tab)
        {
            UIAudioHooks.Play(UISound.Click);
        }
        activeTab = tab;
        if (feedbackText != null) feedbackText.text = string.Empty;
        if (skillFeedbackText != null) skillFeedbackText.text = string.Empty;
        if (bagFeedbackText != null) bagFeedbackText.text = string.Empty;
        ApplyTabVisuals();
        RefreshAll();
    }

    private void ApplyTabVisuals()
    {
        bool itemsActive = activeTab == InventoryTab.Items;
        bool bagActive = activeTab == InventoryTab.Bag;
        bool skillsActive = activeTab == InventoryTab.Skills;
        bool questsActive = activeTab == InventoryTab.Quests;

        if (inventoryTabRoot != null) inventoryTabRoot.SetActive(itemsActive);
        if (bagTabRoot != null) bagTabRoot.SetActive(bagActive);
        if (skillsTabRoot != null) skillsTabRoot.SetActive(skillsActive);
        if (questsTabRoot != null) questsTabRoot.SetActive(questsActive);

        if (tabItemsBrushStreak != null) tabItemsBrushStreak.gameObject.SetActive(itemsActive);
        if (tabBagBrushStreak != null) tabBagBrushStreak.gameObject.SetActive(bagActive);
        if (tabSkillsBrushStreak != null) tabSkillsBrushStreak.gameObject.SetActive(skillsActive);
        if (tabQuestsBrushStreak != null) tabQuestsBrushStreak.gameObject.SetActive(questsActive);

        if (tabItemsLabel != null) tabItemsLabel.color = itemsActive ? Bone : Ash;
        if (tabBagLabel != null) tabBagLabel.color = bagActive ? Bone : Ash;
        if (tabSkillsLabel != null) tabSkillsLabel.color = skillsActive ? Bone : Ash;
        if (tabQuestsLabel != null) tabQuestsLabel.color = questsActive ? Bone : Ash;
    }

    private void SetVisibleImmediate(bool visible)
    {
        isOpen = visible;
        if (rootGroup != null)
        {
            rootGroup.alpha = visible ? 1f : 0f;
            rootGroup.interactable = visible;
            rootGroup.blocksRaycasts = visible;
        }
        if (rootCanvas != null) rootCanvas.gameObject.SetActive(visible);
    }

    public void SelectAccessory(int index)
    {
        var list = PlayerInventoryService.Accessories;
        if (index < 0 || index >= list.Count) return;
        if (selectedAccessoryIndex != index) UIAudioHooks.Play(UISound.Hover);
        selectedAccessoryIndex = index;
        if (feedbackText != null) feedbackText.text = string.Empty;
        RefreshAll();
    }

    public void SelectSkill(int index)
    {
        var skills = PlayerSkillService.AllSkills;
        if (index < 0 || index >= skills.Count) return;
        if (selectedSkillIndex != index) UIAudioHooks.Play(UISound.Hover);
        selectedSkillIndex = index;
        if (skillFeedbackText != null) skillFeedbackText.text = string.Empty;
        RefreshSkillsTab();
    }

    public bool TryToggleEquipSelected()
    {
        var list = PlayerInventoryService.Accessories;
        if (selectedAccessoryIndex < 0 || selectedAccessoryIndex >= list.Count) return false;
        var entry = list[selectedAccessoryIndex];
        bool wasEquipped = entry.isEquipped;
        bool ok = PlayerInventoryService.TryToggleEquipAccessory(entry.id, out string msg);
        UIAudioHooks.Play(!ok ? UISound.Error : (wasEquipped ? UISound.Unequip : UISound.Equip));
        if (feedbackText != null)
        {
            feedbackText.color = ok ? Jade : Vermilion;
            feedbackText.text = msg;
        }
        RefreshAll();
        return ok;
    }

    private void RefreshIfOpen()
    {
        if (isOpen) RefreshAll();
    }

    public void RefreshAll()
    {
        if (rootCanvas == null) return;
        if (activePlayer == null) activePlayer = FindAnyObjectByType<PlayerController>();

        string invKey = activePlayer != null
            ? activePlayer.GetBindingDisplay("Inventory", "Tab")
            : KeybindRebindService.GetDisplayLabel("Inventory", "Tab");
        if (closeHintText != null) closeHintText.text = $"{invKey} / ESC  ·  " + Copy("Đóng", "Close");
        if (navigationHintText != null)
        {
            navigationHintText.text = activeTab switch
            {
                InventoryTab.Items => Copy("Phím mũi tên  Chọn phụ kiện   ·   Space  Đeo / Tháo   ·   [ / ]  Đổi mục", "Arrows  Select relic   ·   Space  Equip / Unequip   ·   [ / ]  Switch tab"),
                InventoryTab.Bag => Copy("Phím mũi tên  Chọn vật phẩm   ·   Space  Dùng vật phẩm   ·   [ / ]  Đổi mục", "Arrows  Select item   ·   Space  Use item   ·   [ / ]  Switch tab"),
                InventoryTab.Quests => Copy("↑ / ↓  Chọn nhiệm vụ   ·   Space  Theo dõi nhiệm vụ   ·   [J]  Mở / Đóng nhanh", "↑ / ↓  Select quest   ·   Space  Track quest   ·   [J]  Quick toggle"),
                _ => Copy("↑ / ↓  Chọn chiêu   ·   Chọn ô phím để gắn chiêu   ·   [ / ]  Đổi mục", "↑ / ↓  Select technique   ·   Click a key slot to assign   ·   [ / ]  Switch tab")
            };
        }
        foreach (var label in localizedLabels) label.text.text = Copy(label.vi, label.en);

        ApplyTabVisuals();
        RefreshItemsTab();
        RefreshBagTab();
        RefreshSkillsTab();
        RefreshQuestsTab();
    }

    private void RefreshItemsTab()
    {
        if (equippedCounterText != null)
        {
            equippedCounterText.text =
                Copy("Đang đeo", "Equipped") + $" {PlayerInventoryService.EquippedCount}/{PlayerInventoryService.MaxEquippedAccessories}  ·  " +
                Copy("Sở hữu", "Owned") + $" {PlayerInventoryService.OwnedAccessoryCount}/{PlayerInventoryService.Accessories.Count}";
        }

        // Refresh 2 Equipped Loadout Medallion Slots
        var list = PlayerInventoryService.Accessories;
        int slotIdx = 0;
        for (int i = 0; i < list.Count && slotIdx < 2; i++)
        {
            var e = list[i];
            if (!e.isOwned || !e.isEquipped) continue;

            Sprite art = e.artwork != null ? e.artwork : e.icon;
            if (loadSlotArts[slotIdx] != null)
            {
                loadSlotArts[slotIdx].gameObject.SetActive(art != null);
                loadSlotArts[slotIdx].sprite = art;
            }
            if (loadSlotNames[slotIdx] != null)
            {
                loadSlotNames[slotIdx].text = RelicCopy(e, "name", e.name);
                loadSlotNames[slotIdx].color = Bone;
            }
            if (loadSlotSubs[slotIdx] != null)
            {
                loadSlotSubs[slotIdx].text = $"Lv.{e.level}  ·  " + RelicCopy(e, "s1", e.stat1Label);
                loadSlotSubs[slotIdx].color = AccentBone;
            }
            if (loadSlotBorders[slotIdx] != null) loadSlotBorders[slotIdx].color = Color.clear;
            slotIdx++;
        }
        for (int s = slotIdx; s < 2; s++)
        {
            if (loadSlotArts[s] != null) loadSlotArts[s].gameObject.SetActive(false);
            if (loadSlotNames[s] != null)
            {
                loadSlotNames[s].text = Copy($"Ô Cổ Vật {s + 1} · Trống", $"Relic Slot {s + 1} · Empty");
                loadSlotNames[s].color = Dim;
            }
            if (loadSlotSubs[s] != null)
            {
                loadSlotSubs[s].text = Copy("Chọn phụ kiện bên dưới để đeo", "Select a relic below to equip");
                loadSlotSubs[s].color = Ash;
            }
            if (loadSlotBorders[s] != null) loadSlotBorders[s].color = Color.clear;
        }

        // Refresh 6 accessories grid (unowned relics stay clean dark mystery tiles to avoid clutter)
        for (int i = 0; i < list.Count && i < accBorders.Count; i++)
        {
            var entry = list[i];
            bool selected = i == selectedAccessoryIndex;
            accBorders[i].color = Color.clear;
            accFills[i].color = selected ? TileSelected : (entry.isOwned ? TileBg : TileLocked);
            accSelectionMarks[i].enabled = selected;

            Sprite art = entry.artwork != null ? entry.artwork : entry.icon;
            bool showFullArt = entry.isOwned && art != null;
            accArtImages[i].gameObject.SetActive(showFullArt);
            accFallbackLetters[i].gameObject.SetActive(!showFullArt);
            if (showFullArt)
            {
                accArtImages[i].sprite = art;
                accArtImages[i].color = Color.white;
            }
            else
            {
                accFallbackLetters[i].text = entry.isOwned
                    ? (entry.name.Length > 0 ? entry.name.Substring(0, 1) : "?")
                    : "?";
                accFallbackLetters[i].color = entry.isOwned ? AccentBone : new Color(0.32f, 0.30f, 0.28f, 0.65f);
            }

            accNameLabels[i].text = entry.isOwned ? RelicCopy(entry, "name", entry.name) : Copy("Cổ Vật Bí Ẩn", "Undiscovered Relic");
            accNameLabels[i].color = entry.isOwned ? Bone : Dim;
            accLevelLabels[i].text = entry.isOwned ? $"Lv.{entry.level}" : Copy("Chưa mở", "Locked");
            accLevelLabels[i].color = !entry.isOwned ? Dim : (entry.level >= 6 ? Vermilion : AccentBone);
            accEquippedBadges[i].SetActive(entry.isOwned && entry.isEquipped);
            accLockedBadges[i].SetActive(false);
        }

        // Refresh selected accessory detail
        if (selectedAccessoryIndex >= 0 && selectedAccessoryIndex < list.Count)
        {
            var cur = list[selectedAccessoryIndex];
            detailSlotText.text = RelicCopy(cur, "slot", cur.slotTag);
            detailNameText.text = RelicCopy(cur, "name", cur.name);

            if (!cur.isOwned)
            {
                detailStatusText.text = Copy("Chưa sở hữu · Tìm trong rương các màn chơi", "Not owned · Find in chests across the valley");
            }
            else if (cur.isEquipped)
            {
                detailStatusText.text = Copy("Đang đeo", "Equipped") + $"  ·  Lv.{cur.level}/{cur.maxLevel}";
            }
            else
            {
                detailStatusText.text = Copy("Đã sở hữu", "Owned") + $"  ·  Lv.{cur.level}/{cur.maxLevel}";
            }

            float v1 = cur.stat1Base + cur.level * cur.stat1PerLevel;
            float v2 = cur.stat2Base + cur.level * cur.stat2PerLevel;
            detailStatsText.text =
                $"{RelicCopy(cur, "s1", cur.stat1Label)}  <b>+{Fmt(v1)}{cur.stat1Suffix}</b>\n" +
                $"{RelicCopy(cur, "s2", cur.stat2Label)}  <b>+{Fmt(v2)}{cur.stat2Suffix}</b>";

            bool t1On = cur.isOwned && cur.level >= cur.passiveUnlockLevel;
            bool t2On = cur.isOwned && cur.level >= cur.tier2UnlockLevel;
            string t1Col = t1On ? ZenithInkTheme.HexBone : "#B0AAA0";
            string t2Col = t2On ? ZenithInkTheme.HexBone : "#B0AAA0";
            string t1Tag = t1On ? Copy("Đã mở", "Active") : Copy("Mở cấp ", "Unlock at Lv.") + cur.passiveUnlockLevel;
            string t2Tag = t2On ? Copy("Đã mở", "Active") : Copy("Mở cấp ", "Unlock at Lv.") + cur.tier2UnlockLevel;

            detailPassivesText.text =
                $"<color={t1Col}><b>{RelicCopy(cur, "p1_title", cur.passiveTitle)}</b> · {t1Tag}</color>\n{Copy(cur.passiveNote, RelicCopy(cur, "p1_note", cur.passiveNote))}\n\n" +
                $"<color={t2Col}><b>{RelicCopy(cur, "p2_title", cur.tier2Title)}</b> · {t2Tag}</color>\n{Copy(cur.tier2Note, RelicCopy(cur, "p2_note", cur.tier2Note))}";

            if (!cur.isOwned)
            {
                equipButton.interactable = false;
                equipButtonBorder.color = TileInset;
                equipButtonFill.color = Color.clear;
                equipButtonLabel.color = Ash;
                equipButtonLabel.text = Copy("Chưa sở hữu", "Not owned");
            }
            else if (cur.isEquipped)
            {
                equipButton.interactable = true;
                equipButtonBorder.color = new Color(0.32f, 0.10f, 0.08f, 0.90f);
                equipButtonFill.color = Color.clear;
                equipButtonLabel.color = Bone;
                equipButtonLabel.text = Copy("Tháo phụ kiện", "Unequip relic") + "   [Space]";
            }
            else
            {
                bool full = PlayerInventoryService.EquippedCount >= PlayerInventoryService.MaxEquippedAccessories;
                equipButton.interactable = true;
                equipButtonBorder.color = full ? TileInset : Vermilion;
                equipButtonFill.color = Color.clear;
                equipButtonLabel.color = Bone;
                equipButtonLabel.text = full
                    ? Copy("Đã đầy · Tháo một phụ kiện trước", "Full · Unequip a relic first")
                    : Copy("Đeo phụ kiện", "Equip relic") + "   [Space]";
            }
        }

        // Refresh always-visible 2-column live Character Stat Sheet
        if (totalStatsLeftText != null && totalStatsRightText != null)
        {
            var m = PlayerInventoryService.GetCombatModifiers();
            var ph = activePlayer != null ? activePlayer.Health : null;
            float maxHp = ph != null ? ph.MaxHP : (PlayerHealth.Maximum + m.BonusMaxHP);
            float curHp = ph != null ? ph.HP : maxHp;
            float baseSpd = activePlayer != null ? activePlayer.BaseAttackSpeed : 1.35f;
            float effSpd = activePlayer != null ? activePlayer.EffectiveLightAttackSpeed : baseSpd * m.AttackSpeedMultiplier;
            float baseRec = activePlayer != null ? activePlayer.BaseStructureRecoveryRate : 18f;
            float effRec = baseRec * m.StructureRecoveryMultiplier;
            float effLightDmg = 28f * m.DamageMultiplier * (m.JadeTier1NormalFinisherDmg ? 1.12f : 1f);
            float guardRedTotal = (1f - m.GuardStructureLossMultiplier) * 100f;
            float avoidCounterTotal = (m.AvoidCounterDamageMultiplier - 1f) * 100f;

            string StatRow(string label, string val, string bonus, bool boosted, string bonusHex = ZenithInkTheme.HexBone)
            {
                label = StatLabel(label);
                string vCol = boosted ? "#EAE3D8" : "#C8C2B8";
                string bPart = boosted && !string.IsNullOrEmpty(bonus) ? $" <color={bonusHex}>({bonus})</color>" : string.Empty;
                return $"<color=#8A857B>{label}:</color>  <color={vCol}><b>{val}</b></color>{bPart}";
            }

            var leftSb = new StringBuilder();
            leftSb.AppendLine(StatRow("Sinh lực", $"{Fmt(curHp)}/{Fmt(maxHp)}", $"+{Fmt(m.BonusMaxHP)}", m.BonusMaxHP > 0.01f, "#66CC94"));
            leftSb.AppendLine(StatRow("Sát thương", Fmt(effLightDmg), $"+{Fmt((effLightDmg / 28f - 1f) * 100f)}%", effLightDmg > 28.05f));
            leftSb.AppendLine(StatRow("Tốc đánh", $"{effSpd:0.00}×", $"+{Fmt((effSpd / baseSpd - 1f) * 100f)}%", effSpd > baseSpd + 0.005f));
            leftSb.AppendLine(StatRow("Phá giáp", $"+{Fmt(m.PostureBreakBonusPct)}%", string.Empty, m.PostureBreakBonusPct > 0.01f));
            leftSb.Append(StatRow("Bạo kích", $"{Fmt(m.CritChancePct)}%", "×1.35", m.CritChancePct > 0.01f, "#E03A24"));
            totalStatsLeftText.text = leftSb.ToString();

            var rightSb = new StringBuilder();
            rightSb.AppendLine(StatRow("Tư thế tối đa", "100", string.Empty, false));
            rightSb.AppendLine(StatRow("Hồi Tư Thế", $"{Fmt(effRec)}/s", m.TigerTier1FasterRegenDelay ? Copy("chờ -35%", "delay -35%") : $"+{Fmt(m.StructureRecoveryBonusPct)}%", m.StructureRecoveryBonusPct > 0.01f || m.TigerTier1FasterRegenDelay, "#66CC94"));
            rightSb.AppendLine(StatRow("Kháng đòn", $"{Fmt(m.DamageMitigationPct)}%", m.SunResistancePct > 0.01f ? $"{Copy("Nắng", "Sun")} -{Fmt(m.SunResistancePct)}%" : string.Empty, m.DamageMitigationPct > 0.01f || m.SunResistancePct > 0.01f, "#66CC94"));
            rightSb.AppendLine(StatRow("Phản đòn Parry", $"+{Fmt(m.ParryPostureBonusPct)}%", m.EmberTier1ParryPosture ? Copy("+12 TT", "+12 Post") : string.Empty, m.ParryPostureBonusPct > 0.01f || m.EmberTier1ParryPosture));
            rightSb.Append(StatRow("Giảm phá thế", $"{Fmt(guardRedTotal)}%", avoidCounterTotal > 0.01f ? $"{Copy("Né", "Avoid")} +{Fmt(avoidCounterTotal)}%" : string.Empty, guardRedTotal > 0.01f || avoidCounterTotal > 0.01f, "#66CC94"));
            totalStatsRightText.text = rightSb.ToString();

            if (activePassivesText != null)
            {
                var passives = m.GetActivePassiveNames();
                activePassivesText.text = passives.Count > 0
                    ? Copy("Nội tại: ", "Passives: ") + string.Join("  ·  ", passives.ConvertAll(PassiveName))
                    : Copy("Chưa có nội tại · Đeo tối đa 2 phụ kiện", "No active passives · Equip up to 2 relics");
            }
        }
    }

    private void RefreshSkillsTab()
    {
        if (skillsTabRoot == null) return;

        var allSkills = PlayerSkillService.AllSkills;
        if (allSkills.Count > 0)
        {
            selectedSkillIndex = Mathf.Clamp(selectedSkillIndex, 0, allSkills.Count - 1);
        }

        if (skillLearnedCounterText != null)
        {
            skillLearnedCounterText.text =
                Copy("Đã lĩnh hội ", "Learned ") + $"{PlayerSkillService.LearnedCount}/{allSkills.Count}";
        }

        // Left roster cards
        for (int i = 0; i < skillRosterViews.Count; i++)
        {
            var row = skillRosterViews[i];
            if (i >= allSkills.Count)
            {
                row.Border.gameObject.SetActive(false);
                continue;
            }
            row.Border.gameObject.SetActive(true);

            var skill = allSkills[i];
            bool selected = i == selectedSkillIndex;
            bool learned = PlayerSkillService.IsLearned(skill.skillId);
            int eqSlot = PlayerSkillService.GetEquippedSlotIndex(skill.skillId);
            bool equipped = learned && eqSlot >= 0;

            row.Border.color = Color.clear;
            row.Fill.color = selected ? TileSelected : (learned ? TileBg : TileLocked);
            row.Selection.enabled = selected;

            bool hasIcon = skill.icon != null;
            row.Icon.gameObject.SetActive(hasIcon);
            row.FallbackRoot.SetActive(!hasIcon);
            if (hasIcon)
            {
                row.Icon.sprite = skill.icon;
                row.Icon.color = learned ? Color.white : new Color(0.72f, 0.70f, 0.65f, 0.85f);
            }
            else
            {
                row.FallbackGlyph.text = string.IsNullOrEmpty(skill.displayName) ? "?" : skill.displayName.Substring(0, 1);
                row.FallbackGlyph.color = learned ? Bone : Dim;
            }

            row.NameText.text = skill.displayName;
            row.NameText.color = learned ? Bone : Ash;

            string subInfo = SkillTier(skill);
            row.SubText.text = learned
                ? $"{subInfo}  ·  {skill.hpDamage:0} " + Copy("ST", "DMG")
                : $"{subInfo}  ·  {skill.goldCost:N0} " + Copy("Vàng", "Gold");
            row.SubText.color = learned ? Soft : Dim;

            if (equipped)
            {
                string key = GetSkillSlotKeyLabel(eqSlot);
                row.BadgeBg.color = Color.clear;
                row.BadgeText.color = AccentBone;
                row.BadgeText.text = $"[{key}]";
            }
            else if (learned)
            {
                row.BadgeBg.color = Color.clear;
                row.BadgeText.color = Jade;
                row.BadgeText.text = Copy("Đã học", "Learned");
            }
            else
            {
                row.BadgeBg.color = Color.clear;
                row.BadgeText.color = Ash;
                row.BadgeText.text = Copy("Chưa học", "Unlearned");
            }
        }

        // Right top detail card
        SkillDefinitionSO curSkill = (allSkills.Count > 0 && selectedSkillIndex < allSkills.Count) ? allSkills[selectedSkillIndex] : null;
        if (curSkill != null)
        {
            bool learned = PlayerSkillService.IsLearned(curSkill.skillId);
            int eqSlot = PlayerSkillService.GetEquippedSlotIndex(curSkill.skillId);
            bool equipped = learned && eqSlot >= 0;

            bool hasIcon = curSkill.icon != null;
            skillDetailIcon.gameObject.SetActive(hasIcon);
            skillDetailFallbackRoot.SetActive(!hasIcon);
            if (hasIcon)
            {
                skillDetailIcon.sprite = curSkill.icon;
                skillDetailIcon.color = learned ? Color.white : new Color(0.85f, 0.82f, 0.76f, 1f);
            }
            else
            {
                skillDetailFallbackGlyph.text = string.IsNullOrEmpty(curSkill.displayName) ? "?" : curSkill.displayName.Substring(0, 1);
            }

            skillDetailTierText.text = SkillTier(curSkill);
            skillDetailNameText.text = curSkill.displayName;
            if (equipped)
            {
                skillDetailStatusText.text = Copy("Đang gắn", "Assigned") + $"  ·  [{GetSkillSlotKeyLabel(eqSlot)}]";
                skillDetailStatusText.color = AccentBone;
            }
            else if (learned)
            {
                skillDetailStatusText.text = Copy("Đã lĩnh hội", "Learned");
                skillDetailStatusText.color = Jade;
            }
            else
            {
                skillDetailStatusText.text = Copy("Chưa lĩnh hội", "Unlearned");
                skillDetailStatusText.color = Ash;
            }

            string hitLabel = curSkill.HitCount > 1 ? $"{curSkill.hpDamage:0} ({curSkill.HitCount} " + Copy("đòn)", "hits)") : $"{curSkill.hpDamage:0}";
            skillStatDamageText.text = hitLabel;
            skillStatPostureText.text = $"{curSkill.postureDamage:0}";
            skillStatCooldownText.text = $"{curSkill.cooldown:0.#}s";
            skillStatRangeText.text = curSkill.aoeRadius > 0.1f ? $"AoE {curSkill.aoeRadius:0.#}m" : $"{curSkill.lungeRange:0.#}m";

            skillDetailEffectText.text = SkillTraits(curSkill);
            skillDetailDescText.text = SkillDescription(curSkill);

            if (!learned)
            {
                skillActionHintText.text = Copy("Học chiêu này tại Sư phụ.", "Learn this technique from Master SuFu.");
                skillActionHintText.color = Ash;
                skillQuickActionBtn.interactable = false;
                skillQuickActionBorder.color = TileInset;
                skillQuickActionFill.color = Color.clear;
                skillQuickActionLabel.color = Dim;
                skillQuickActionLabel.text = Copy("Chưa lĩnh hội", "Not learned");
            }
            else if (equipped)
            {
                string key = GetSkillSlotKeyLabel(eqSlot);
                skillActionHintText.text = Copy($"Đang gắn tại [{key}] · Chọn ô khác để đổi.", $"Assigned to [{key}] · Click another slot to move.");
                skillActionHintText.color = Soft;
                skillQuickActionBtn.interactable = true;
                skillQuickActionBorder.color = new Color(0.32f, 0.10f, 0.08f, 0.90f);
                skillQuickActionFill.color = Color.clear;
                skillQuickActionLabel.color = Bone;
                skillQuickActionLabel.text = Copy("Tháo", "Unassign") + $" [{key}]";
            }
            else
            {
                skillActionHintText.text = Copy("Chọn ô phím bên dưới để gắn chiêu.", "Click a key slot below to assign this technique.");
                skillActionHintText.color = Jade;
                skillQuickActionBtn.interactable = true;
                skillQuickActionBorder.color = Vermilion;
                skillQuickActionFill.color = Color.clear;
                skillQuickActionLabel.color = Bone;
                skillQuickActionLabel.text = Copy("Gắn nhanh", "Quick assign");
            }
        }

        // Right bottom: 8-slot combat bar (Q, F, G, H, Z, X, C, V)
        string selectedId = curSkill != null ? curSkill.skillId : null;
        for (int s = 0; s < skillSlotViews.Count && s < PlayerSkillService.TotalHotbarSlots; s++)
        {
            var view = skillSlotViews[s];
            string keyLabel = GetSkillSlotKeyLabel(s);
            view.KeyText.text = keyLabel;

            SkillDefinitionSO slotted = PlayerSkillService.GetSkillInSlot(s);
            bool hasSlotted = slotted != null;
            bool matchesSelected = hasSlotted && !string.IsNullOrEmpty(selectedId) &&
                                   string.Equals(slotted.skillId, selectedId, StringComparison.OrdinalIgnoreCase);

            view.Border.color = Color.clear;
            view.Fill.color = matchesSelected
                ? TileSelected
                : (hasSlotted ? TileBg : TileLocked);
            view.Selection.enabled = matchesSelected;

            view.ActiveBadge.gameObject.SetActive(matchesSelected);

            if (hasSlotted && slotted.icon != null)
            {
                view.Icon.gameObject.SetActive(true);
                view.Icon.sprite = slotted.icon;
                view.Icon.color = Color.white;
                view.EmptyText.gameObject.SetActive(false);
            }
            else if (hasSlotted)
            {
                view.Icon.gameObject.SetActive(false);
                view.EmptyText.gameObject.SetActive(true);
                view.EmptyText.text = slotted.displayName.Length > 0 ? slotted.displayName.Substring(0, 1) : "*";
                view.EmptyText.fontSize = 26f;
                view.EmptyText.color = AccentBone;
            }
            else
            {
                view.Icon.gameObject.SetActive(false);
                view.EmptyText.gameObject.SetActive(true);
                view.EmptyText.text = "+";
                view.EmptyText.fontSize = 24f;
                view.EmptyText.color = Dim;
            }

            view.NameText.text = hasSlotted ? slotted.displayName : Copy("Ô trống", "Empty slot");
            view.NameText.color = hasSlotted ? Bone : Dim;
        }
    }

    private void OnSkillQuickActionClicked()
    {
        var allSkills = PlayerSkillService.AllSkills;
        if (selectedSkillIndex < 0 || selectedSkillIndex >= allSkills.Count) return;
        var skill = allSkills[selectedSkillIndex];
        if (!PlayerSkillService.IsLearned(skill.skillId))
        {
            SetSkillFeedback(Copy("Chưa lĩnh hội chiêu thức này.", "You have not learned this technique yet."), false);
            return;
        }

        int currentSlot = PlayerSkillService.GetEquippedSlotIndex(skill.skillId);
        if (currentSlot >= 0)
        {
            bool ok = PlayerSkillService.TryUnequipSlot(currentSlot, out string msg);
            UIAudioHooks.Play(ok ? UISound.Unequip : UISound.Error);
            SetSkillFeedback(msg, ok);
            RefreshSkillsTab();
            return;
        }

        int targetSlot = 0;
        for (int i = PlayerSkillService.FirstMasterAutoSlot; i < PlayerSkillService.TotalHotbarSlots; i++)
        {
            if (PlayerSkillService.GetSkillInSlot(i) == null)
            {
                targetSlot = i;
                break;
            }
        }

        bool equippedOk = PlayerSkillService.TryEquipSkillToSlot(skill.skillId, targetSlot, out string equipMsg);
        UIAudioHooks.Play(equippedOk ? UISound.Equip : UISound.Error);
        SetSkillFeedback(equipMsg, equippedOk);
        RefreshSkillsTab();
    }

    private void OnSkillSlotClicked(int slotIndex)
    {
        var allSkills = PlayerSkillService.AllSkills;
        SkillDefinitionSO curSkill = (selectedSkillIndex >= 0 && selectedSkillIndex < allSkills.Count)
            ? allSkills[selectedSkillIndex]
            : null;
        SkillDefinitionSO inSlot = PlayerSkillService.GetSkillInSlot(slotIndex);

        if (curSkill != null && PlayerSkillService.IsLearned(curSkill.skillId))
        {
            int curSlot = PlayerSkillService.GetEquippedSlotIndex(curSkill.skillId);
            if (curSlot == slotIndex)
            {
                bool ok = PlayerSkillService.TryUnequipSlot(slotIndex, out string msg);
                UIAudioHooks.Play(ok ? UISound.Unequip : UISound.Error);
                SetSkillFeedback(msg, ok);
            }
            else
            {
                bool ok = PlayerSkillService.TryEquipSkillToSlot(curSkill.skillId, slotIndex, out string msg);
                UIAudioHooks.Play(ok ? UISound.Equip : UISound.Error);
                SetSkillFeedback(msg, ok);
            }
            RefreshSkillsTab();
            return;
        }

        if (inSlot != null)
        {
            for (int i = 0; i < allSkills.Count; i++)
            {
                if (allSkills[i] == inSlot)
                {
                    SelectSkill(i);
                    return;
                }
            }
        }

        UIAudioHooks.Play(UISound.Error);
        SetSkillFeedback(Copy("Cần lĩnh hội chiêu thức trước khi gắn vào ô phím.", "Learn this technique before assigning it to a key slot."), false);
    }

    private void SetSkillFeedback(string msg, bool success)
    {
        if (skillFeedbackText == null) return;
        skillFeedbackText.color = success ? Jade : Vermilion;
        skillFeedbackText.text = msg;
    }

    private string GetSkillSlotKeyLabel(int slotIndex)
    {
        string fallback = (slotIndex >= 0 && slotIndex < DefaultSkillKeys.Length)
            ? DefaultSkillKeys[slotIndex]
            : (slotIndex + 1).ToString();

        if (activePlayer != null && slotIndex >= 0 && slotIndex < activePlayer.SkillCount)
        {
            var slot = activePlayer.GetSkillSlot(slotIndex);
            if (!string.IsNullOrEmpty(slot.ActionName))
            {
                return activePlayer.GetBindingDisplay(slot.ActionName, fallback);
            }
        }
        return KeybindRebindService.GetDisplayLabel($"Skill{slotIndex + 1}", fallback);
    }

    private static string Fmt(float v) => Mathf.Abs(v - Mathf.Round(v)) < 0.05f ? Mathf.RoundToInt(v).ToString() : v.ToString("0.0");

    // =====================================================================
    // Procedural Ink & Ember Canvas Construction
    // =====================================================================

    private void ResolveBrushHoverSprite()
    {
        if (brushHoverSprite != null) return;
        var skillLearnUi = FindAnyObjectByType<MasterSkillLearnUI>(FindObjectsInactive.Include);
        if (skillLearnUi != null)
        {
            var field = typeof(MasterSkillLearnUI).GetField("brushHoverSprite", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field != null && field.GetValue(skillLearnUi) is Sprite found && found != null)
            {
                brushHoverSprite = found;
            }
        }
    }

    private void EnsureCanvas()
    {
        if (rootCanvas != null) return;

        ZenithInkTheme.ResolveFonts(ref headerFont, ref bodyFont);
        if (panelBevelSprite == null) panelBevelSprite = ZenithInkTheme.GetPanelBevelSprite();
        if (inkCardSprite == null) inkCardSprite = ZenithInkTheme.GetInkCardSprite();
        if (inkBrushBgSprite == null) inkBrushBgSprite = ZenithInkTheme.GetInkBrushBgSprite();
        if (brushDividerSprite == null) brushDividerSprite = ZenithInkTheme.GetBrushDividerSprite();
        if (brushHoverSprite == null) brushHoverSprite = ZenithInkTheme.GetBrushHoverSprite();
        if (vignetteSprite == null) vignetteSprite = ZenithInkTheme.GetVignetteSprite();
        if (sunCoinSprite == null) sunCoinSprite = ZenithInkTheme.GetSunCoinSprite();

        if (accessoryArtworks != null && accessoryArtworks.Length > 0)
        {
            PlayerInventoryService.RegisterAccessoryArtworks(accessoryArtworks);
        }
        ResolveBrushHoverSprite();

        if (FindAnyObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            es.transform.SetParent(transform, false);
        }

        var cGo = new GameObject("InventoryCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        cGo.transform.SetParent(transform, false);
        rootCanvas = cGo.GetComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.sortingOrder = 72;

        var scaler = cGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        rootGroup = cGo.GetComponent<CanvasGroup>();
        var cRt = cGo.GetComponent<RectTransform>();

        // Settings-style smoky translucent backdrop (matches SettingsPanelController)
        var bg = MakeImg(cRt, "Backdrop", new Color32(11, 11, 14, 205));
        Stretch(bg.rectTransform);
        if (vignetteSprite != null)
        {
            var vig = MakeImg(cRt, "Vignette", new Color(0f, 0f, 0f, 0.28f), vignetteSprite);
            Stretch(vig.rectTransform);
            vig.raycastTarget = false;
        }

        // Settings-style outer beveled frame (UI_Panel_BevelFrame) with borderless interior cards
        var winRt = MakeUi("WindowContent", cRt);
        sheetRt = winRt;
        winRt.anchorMin = winRt.anchorMax = winRt.pivot = new Vector2(0.5f, 0.5f);
        winRt.sizeDelta = new Vector2(1600f, 880f);

        if (panelBevelSprite != null)
        {
            var bevelFrame = MakeImg(winRt, "ContentSurface", Color.white, panelBevelSprite);
            bevelFrame.type = panelBevelSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            Stretch(bevelFrame.rectTransform);
            bevelFrame.raycastTarget = false;
        }
        else
        {
            var surface = MakeImg(winRt, "ContentSurface", new Color(0.055f, 0.058f, 0.068f, 0.92f), ZenithInkTheme.GetSolidSprite());
            Stretch(surface.rectTransform);
            surface.raycastTarget = false;
        }

        BuildHeader(winRt);

        var tabItemsGo = new GameObject("TabBody_Items", typeof(RectTransform));
        tabItemsGo.transform.SetParent(winRt, false);
        inventoryTabRoot = tabItemsGo;
        var itemsRt = tabItemsGo.GetComponent<RectTransform>();
        itemsRt.anchorMin = Vector2.zero;
        itemsRt.anchorMax = Vector2.one;
        itemsRt.offsetMin = new Vector2(52f, 46f);
        itemsRt.offsetMax = new Vector2(-52f, -104f);
        BuildItemsBodyColumns(itemsRt);

        var tabBagGo = new GameObject("TabBody_Bag", typeof(RectTransform));
        tabBagGo.transform.SetParent(winRt, false);
        bagTabRoot = tabBagGo;
        var bagRt = tabBagGo.GetComponent<RectTransform>();
        bagRt.anchorMin = Vector2.zero;
        bagRt.anchorMax = Vector2.one;
        bagRt.offsetMin = new Vector2(52f, 46f);
        bagRt.offsetMax = new Vector2(-52f, -104f);
        BuildBagTabBody(bagRt);

        var tabSkillsGo = new GameObject("TabBody_Skills", typeof(RectTransform));
        tabSkillsGo.transform.SetParent(winRt, false);
        skillsTabRoot = tabSkillsGo;
        var skillsRt = tabSkillsGo.GetComponent<RectTransform>();
        skillsRt.anchorMin = Vector2.zero;
        skillsRt.anchorMax = Vector2.one;
        skillsRt.offsetMin = new Vector2(52f, 46f);
        skillsRt.offsetMax = new Vector2(-52f, -104f);
        BuildSkillsTabBody(skillsRt);

        var tabQuestsGo = new GameObject("TabBody_Quests", typeof(RectTransform));
        tabQuestsGo.transform.SetParent(winRt, false);
        questsTabRoot = tabQuestsGo;
        var questsRt = tabQuestsGo.GetComponent<RectTransform>();
        questsRt.anchorMin = Vector2.zero;
        questsRt.anchorMax = Vector2.one;
        questsRt.offsetMin = new Vector2(52f, 46f);
        questsRt.offsetMax = new Vector2(-52f, -104f);
        BuildQuestsTabBody(questsRt);

        navigationHintText = MakeTxt(winRt, "NavigationHint", bodyFont, 13.5f, Ash, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        PinBottom(navigationHintText.rectTransform, 16f, 22f, 52f, 52f);

        ApplyTabVisuals();
    }

    private void BuildHeader(RectTransform parent)
    {
        var hdr = MakeUi("Header", parent);
        hdr.anchorMin = new Vector2(0f, 1f);
        hdr.anchorMax = new Vector2(1f, 1f);
        hdr.pivot = new Vector2(0.5f, 1f);
        hdr.anchoredPosition = new Vector2(0f, -24f);
        hdr.sizeDelta = new Vector2(0f, 64f);

        Sprite skewSprite = ZenithInkTheme.GetSkewFrameSprite();
        Sprite activeUnderlineSprite = ZenithInkTheme.ResolveArtSprite("UI_Tab_ActiveUnderline") ?? brushHoverSprite;

        // Settings-style slanted 4-tab bar (UI_Button_SkewFrame + UI_Tab_ActiveUnderline)
        const float tabW = 236f;
        const float tabGap = 8f;
        float startX = -1.5f * (tabW + tabGap);
        BuildHeaderTab(hdr, "TabItems", "PHỤ KIỆN", "RELICS", startX + 0f * (tabW + tabGap), tabW, InventoryTab.Items, skewSprite, activeUnderlineSprite, out tabItemsBrushStreak, out tabItemsLabel);
        BuildHeaderTab(hdr, "TabBag", "TÚI ĐỒ", "BAG", startX + 1f * (tabW + tabGap), tabW, InventoryTab.Bag, skewSprite, activeUnderlineSprite, out tabBagBrushStreak, out tabBagLabel);
        BuildHeaderTab(hdr, "TabSkills", "CHIÊU THỨC", "TECHNIQUES", startX + 2f * (tabW + tabGap), tabW, InventoryTab.Skills, skewSprite, activeUnderlineSprite, out tabSkillsBrushStreak, out tabSkillsLabel);
        BuildHeaderTab(hdr, "TabQuests", "NHIỆM VỤ [J]", "QUESTS [J]", startX + 3f * (tabW + tabGap), tabW, InventoryTab.Quests, skewSprite, activeUnderlineSprite, out tabQuestsBrushStreak, out tabQuestsLabel);

        // Settings-style slanted close button on top-right (preserves Header/BtnClose path)
        Image closeFill;
        if (skewSprite != null)
        {
            closeFill = MakeImg(hdr, "BtnClose", Color.white, skewSprite);
            closeFill.type = skewSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        }
        else
        {
            closeFill = MakeInkCard(hdr, "BtnClose", new Color(0.11f, 0.115f, 0.13f, 0.96f), sliced: true);
        }
        closeFill.rectTransform.anchorMin = closeFill.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        closeFill.rectTransform.pivot = new Vector2(1f, 0.5f);
        closeFill.rectTransform.anchoredPosition = new Vector2(-46f, 0f);
        closeFill.rectTransform.sizeDelta = new Vector2(248f, 54f);
        var closeBtn = closeFill.gameObject.AddComponent<Button>();
        StyleSettingsButton(closeBtn, closeFill);
        closeBtn.onClick.AddListener(() => PlayerController.CloseActiveInventory());

        closeHintText = MakeTxt(closeFill.rectTransform, "Label", bodyFont, 14.5f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        closeHintText.enableAutoSizing = true;
        closeHintText.fontSizeMin = 12f;
        closeHintText.fontSizeMax = 15f;
        closeHintText.rectTransform.anchorMin = Vector2.zero;
        closeHintText.rectTransform.anchorMax = Vector2.one;
        closeHintText.rectTransform.offsetMin = new Vector2(36f, 4f);
        closeHintText.rectTransform.offsetMax = new Vector2(-22f, -4f);
    }

    private static void StyleSettingsButton(Button btn, Image target)
    {
        btn.targetGraphic = target;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        colors.pressedColor = new Color(0.85f, 0.82f, 0.80f, 1f);
        colors.selectedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        colors.fadeDuration = 0.08f;
        btn.colors = colors;
    }

    private void BuildHeaderTab(
        RectTransform parent,
        string name,
        string labelVi,
        string labelEn,
        float centerX,
        float width,
        InventoryTab tab,
        Sprite skewSprite,
        Sprite activeUnderlineSprite,
        out Image brushStreak,
        out TMP_Text labelText)
    {
        var tabRt = MakeUi(name, parent);
        tabRt.anchorMin = tabRt.anchorMax = new Vector2(0.5f, 0.5f);
        tabRt.pivot = new Vector2(0.5f, 0.5f);
        tabRt.anchoredPosition = new Vector2(centerX, 0f);
        tabRt.sizeDelta = new Vector2(width, 58f);

        Image tabBg;
        if (skewSprite != null)
        {
            tabBg = MakeImg(tabRt, "Bg", Color.white, skewSprite);
            tabBg.type = skewSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        }
        else
        {
            tabBg = MakeInkCard(tabRt, "Bg", new Color(0.085f, 0.088f, 0.102f, 0.92f), sliced: true);
        }
        Stretch(tabBg.rectTransform);
        var btn = tabRt.gameObject.AddComponent<Button>();
        StyleSettingsButton(btn, tabBg);
        btn.onClick.AddListener(() => SelectTab(tab));

        // Exact Settings active tab underline (UI_Tab_ActiveUnderline)
        Color underlineTint = activeUnderlineSprite != null && activeUnderlineSprite.name == "UI_Tab_ActiveUnderline"
            ? Color.white
            : Vermilion;
        brushStreak = MakeImg(tabRt, "RedBrushStreak", underlineTint, activeUnderlineSprite != null ? activeUnderlineSprite : ZenithInkTheme.GetSolidSprite());
        brushStreak.raycastTarget = false;
        brushStreak.preserveAspect = false;
        brushStreak.rectTransform.anchorMin = brushStreak.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        brushStreak.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        brushStreak.rectTransform.anchoredPosition = new Vector2(5f, -26f);
        brushStreak.rectTransform.sizeDelta = new Vector2(width * 0.78f, activeUnderlineSprite != null ? 11f : 3.5f);

        TMP_FontAsset tabFont = bodyFont != null ? bodyFont : headerFont;
        labelText = MakeTxt(tabRt, "Label", tabFont, 17f, Bone, TextAlignmentOptions.Center, FontStyles.Bold | FontStyles.UpperCase);
        labelText.raycastTarget = false;
        labelText.enableAutoSizing = true;
        labelText.fontSizeMin = 13f;
        labelText.fontSizeMax = 17.5f;
        labelText.characterSpacing = 1.4f;
        Label(labelText, labelVi, labelEn);
        labelText.rectTransform.anchorMin = Vector2.zero;
        labelText.rectTransform.anchorMax = Vector2.one;
        labelText.rectTransform.offsetMin = new Vector2(22f, 4f);
        labelText.rectTransform.offsetMax = new Vector2(-12f, -4f);
    }

    // =====================================================================
    // Tab 0: Phụ Kiện (Clean 2-Column Relics & Character Stats)
    // =====================================================================

    private void BuildItemsBodyColumns(RectTransform body)
    {
        // Left/Center column: 2 Equipped Medallions + 3x2 Relics Grid (x: 0..0.525)
        var center = MakeUi("CenterAccessories", body);
        center.anchorMin = new Vector2(0f, 0f);
        center.anchorMax = new Vector2(0.525f, 1f);
        center.offsetMin = Vector2.zero;
        center.offsetMax = new Vector2(-16f, 0f);
        BuildAccessoriesGrid(center);

        // Right column: Detail + Equip + Total stats (x: 0.525..1.0)
        var right = MakeUi("RightDetail", body);
        right.anchorMin = new Vector2(0.525f, 0f);
        right.anchorMax = new Vector2(1f, 1f);
        right.offsetMin = new Vector2(16f, 0f);
        right.offsetMax = Vector2.zero;
        BuildDetailColumn(right);
    }

    private void BuildAccessoriesGrid(RectTransform parent)
    {
        var hdrRow = MakeUi("AccHeaderRow", parent);
        PinTop(hdrRow, 0f, 28f);

        var secTitle = MakeTxt(hdrRow, "SecAcc", headerFont != null ? headerFont : bodyFont, 20f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.UpperCase);
        secTitle.characterSpacing = 1.5f;
        Label(secTitle, "TRANG BỊ CỔ VẬT", "EQUIPPED RELICS");
        secTitle.rectTransform.anchorMin = new Vector2(0f, 0f);
        secTitle.rectTransform.anchorMax = new Vector2(0.45f, 1f);
        secTitle.rectTransform.offsetMin = Vector2.zero;
        secTitle.rectTransform.offsetMax = Vector2.zero;

        equippedCounterText = MakeTxt(hdrRow, "EquippedCounter", bodyFont, 14f, Soft, TextAlignmentOptions.MidlineRight, FontStyles.Normal);
        equippedCounterText.rectTransform.anchorMin = new Vector2(0.40f, 0f);
        equippedCounterText.rectTransform.anchorMax = new Vector2(1f, 1f);
        equippedCounterText.rectTransform.offsetMin = Vector2.zero;
        equippedCounterText.rectTransform.offsetMax = Vector2.zero;
        equippedCounterText.enableAutoSizing = true;
        equippedCounterText.fontSizeMin = 11f;
        equippedCounterText.fontSizeMax = 14f;

        // Top 2 Equipped Loadout Slots
        var loadoutRow = MakeUi("EquippedLoadoutRow", parent);
        PinTop(loadoutRow, 36f, 82f);
        for (int s = 0; s < 2; s++)
        {
            int slotIndex = s;
            var slotBorder = MakeInkCard(loadoutRow, $"EquippedSlot_{s}", new Color(1f, 1f, 1f, 0.08f), sliced: true);
            slotBorder.rectTransform.anchorMin = new Vector2(s == 0 ? 0f : 0.5f, 0f);
            slotBorder.rectTransform.anchorMax = new Vector2(s == 0 ? 0.5f : 1f, 1f);
            slotBorder.rectTransform.offsetMin = new Vector2(s == 0 ? 0f : 7f, 0f);
            slotBorder.rectTransform.offsetMax = new Vector2(s == 0 ? -7f : 0f, 0f);
            loadSlotBorders[s] = slotBorder;

            var slotFill = MakeInkCard(slotBorder.rectTransform, "Bg", TileInset, sliced: true);
            Stretch(slotFill.rectTransform, 1.5f, 1.5f);
            var slotBtn = slotBorder.gameObject.AddComponent<Button>();
            StyleButton(slotBtn, slotFill);
            slotBtn.onClick.AddListener(() => SelectEquippedLoadoutSlot(slotIndex));

            var iconBg = MakeInkCard(slotFill.rectTransform, "Well", new Color(0.04f, 0.04f, 0.05f, 1f), sliced: false);
            iconBg.rectTransform.anchorMin = iconBg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            iconBg.rectTransform.pivot = new Vector2(0f, 0.5f);
            iconBg.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            iconBg.rectTransform.sizeDelta = new Vector2(56f, 56f);

            var art = MakeImg(iconBg.rectTransform, "Art", Color.white);
            art.preserveAspect = true;
            Stretch(art.rectTransform, 4f, 4f);
            loadSlotArts[s] = art;

            var nm = MakeTxt(slotFill.rectTransform, "Name", bodyFont, 15.5f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            nm.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            nm.rectTransform.anchorMax = new Vector2(1f, 1f);
            nm.rectTransform.offsetMin = new Vector2(82f, 0f);
            nm.rectTransform.offsetMax = new Vector2(-12f, -8f);
            nm.enableAutoSizing = true;
            nm.fontSizeMin = 12f;
            nm.fontSizeMax = 15.5f;
            loadSlotNames[s] = nm;

            var sb = MakeTxt(slotFill.rectTransform, "Sub", bodyFont, 13f, AccentBone, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            sb.rectTransform.anchorMin = new Vector2(0f, 0f);
            sb.rectTransform.anchorMax = new Vector2(1f, 0.50f);
            sb.rectTransform.offsetMin = new Vector2(82f, 8f);
            sb.rectTransform.offsetMax = new Vector2(-12f, 0f);
            sb.enableAutoSizing = true;
            sb.fontSizeMin = 10.5f;
            sb.fontSizeMax = 13f;
            loadSlotSubs[s] = sb;
        }

        var collLabel = MakeTxt(parent, "SecCollection", headerFont != null ? headerFont : bodyFont, 20f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.UpperCase);
        collLabel.characterSpacing = 1.5f;
        Label(collLabel, "KHO CỔ VẬT SƠN TRANG", "VALLEY RELIC VAULT");
        PinTop(collLabel.rectTransform, 134f, 26f);

        var gridGo = new GameObject("AccessoryGrid", typeof(RectTransform), typeof(GridLayoutGroup));
        gridGo.transform.SetParent(parent, false);
        var gRt = gridGo.GetComponent<RectTransform>();
        gRt.anchorMin = new Vector2(0f, 0f);
        gRt.anchorMax = new Vector2(1f, 1f);
        gRt.offsetMin = new Vector2(0f, 0f);
        gRt.offsetMax = new Vector2(0f, -168f);

        var grid = gridGo.GetComponent<GridLayoutGroup>();
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        int accCount = Mathf.Max(8, PlayerInventoryService.Accessories.Count);
        grid.constraintCount = accCount > 6 ? 4 : 3;
        grid.cellSize = accCount > 6 ? new Vector2(180f, 260f) : new Vector2(244f, 268f);
        grid.spacing = accCount > 6 ? new Vector2(12f, 12f) : new Vector2(14f, 14f);
        grid.childAlignment = TextAnchor.UpperLeft;

        accBorders.Clear();
        accFills.Clear();
        accSelectionMarks.Clear();
        accArtImages.Clear();
        accFallbackLetters.Clear();
        accNameLabels.Clear();
        accLevelLabels.Clear();
        accEquippedBadges.Clear();
        accLockedBadges.Clear();

        for (int i = 0; i < accCount; i++)
        {
            int idx = i;
            var border = MakeInkCard(gRt, $"AccSlot_{i}", Color.clear, sliced: false);
            var btn = border.gameObject.AddComponent<Button>();
            StyleButton(btn, border);
            btn.onClick.AddListener(() => SelectAccessory(idx));

            var fill = MakeInkCard(border.rectTransform, "Fill", TileBg, sliced: false);
            Stretch(fill.rectTransform);
            btn.targetGraphic = fill;
            accSelectionMarks.Add(SelectionMark(fill.rectTransform));

            var art = MakeImg(fill.rectTransform, "Art", Color.white);
            art.preserveAspect = true;
            art.rectTransform.anchorMin = new Vector2(0.14f, 0.25f);
            art.rectTransform.anchorMax = new Vector2(0.86f, 0.87f);
            art.rectTransform.offsetMin = Vector2.zero;
            art.rectTransform.offsetMax = Vector2.zero;

            var letter = MakeTxt(fill.rectTransform, "Letter", headerFont != null ? headerFont : bodyFont, 58f, AccentBone, TextAlignmentOptions.Center, FontStyles.Bold);
            letter.rectTransform.anchorMin = new Vector2(0f, 0.28f);
            letter.rectTransform.anchorMax = new Vector2(1f, 0.88f);
            letter.rectTransform.offsetMin = Vector2.zero;
            letter.rectTransform.offsetMax = Vector2.zero;

            var lv = MakeTxt(fill.rectTransform, "Level", bodyFont, 14f, AccentBone, TextAlignmentOptions.TopRight, FontStyles.Bold);
            lv.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            lv.rectTransform.anchorMax = new Vector2(1f, 1f);
            lv.rectTransform.pivot = new Vector2(1f, 1f);
            lv.rectTransform.anchoredPosition = new Vector2(-10f, -8f);
            lv.rectTransform.sizeDelta = new Vector2(88f, 24f);

            var eqBadge = MakeImg(fill.rectTransform, "EquippedBadge", Color.clear);
            eqBadge.rectTransform.anchorMin = new Vector2(0f, 1f);
            eqBadge.rectTransform.anchorMax = new Vector2(0f, 1f);
            eqBadge.rectTransform.pivot = new Vector2(0f, 1f);
            eqBadge.rectTransform.anchoredPosition = new Vector2(8f, -8f);
            eqBadge.rectTransform.sizeDelta = new Vector2(88f, 24f);
            var eqTxt = MakeTxt(eqBadge.rectTransform, "T", bodyFont, 12f, Vermilion, TextAlignmentOptions.Center, FontStyles.Bold);
            Label(eqTxt, "Đang đeo", "Equipped");
            Stretch(eqTxt.rectTransform);

            var lkBadge = MakeInkCard(fill.rectTransform, "LockedBadge", new Color(0.03f, 0.03f, 0.04f, 0.82f), sliced: true);
            lkBadge.rectTransform.anchorMin = new Vector2(0.12f, 0.45f);
            lkBadge.rectTransform.anchorMax = new Vector2(0.88f, 0.63f);
            lkBadge.rectTransform.offsetMin = Vector2.zero;
            lkBadge.rectTransform.offsetMax = Vector2.zero;
            var lkTxt = MakeTxt(lkBadge.rectTransform, "T", bodyFont, 13f, Vermilion, TextAlignmentOptions.Center, FontStyles.Bold);
            Label(lkTxt, "Chưa mở khóa", "Locked");
            Stretch(lkTxt.rectTransform);

            var nm = MakeTxt(fill.rectTransform, "Name", bodyFont, 14.5f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
            nm.rectTransform.anchorMin = new Vector2(0f, 0f);
            nm.rectTransform.anchorMax = new Vector2(1f, 0.24f);
            nm.rectTransform.offsetMin = new Vector2(8f, 4f);
            nm.rectTransform.offsetMax = new Vector2(-8f, -2f);
            nm.enableAutoSizing = true;
            nm.fontSizeMin = 11f;
            nm.fontSizeMax = 14.5f;

            accBorders.Add(border);
            accFills.Add(fill);
            accArtImages.Add(art);
            accFallbackLetters.Add(letter);
            accNameLabels.Add(nm);
            accLevelLabels.Add(lv);
            accEquippedBadges.Add(eqBadge.gameObject);
            accLockedBadges.Add(lkBadge.gameObject);
        }
    }

    private void SelectEquippedLoadoutSlot(int slotIndex)
    {
        var list = PlayerInventoryService.Accessories;
        int seen = 0;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].isOwned && list[i].isEquipped)
            {
                if (seen == slotIndex)
                {
                    SelectAccessory(i);
                    return;
                }
                seen++;
            }
        }
    }

    private void BuildDetailColumn(RectTransform parent)
    {
        var secTitle = MakeTxt(parent, "SecDetail", headerFont != null ? headerFont : bodyFont, 20f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.UpperCase);
        secTitle.characterSpacing = 1.5f;
        Label(secTitle, "PHỤ KIỆN ĐANG CHỌN", "SELECTED RELIC");
        PinTop(secTitle.rectTransform, 0f, 28f);

        var detailBox = MakeInkCard(parent, "DetailCard", TileInset, sliced: true);
        PinTop(detailBox.rectTransform, 34f, 430f);
        var dRt = detailBox.rectTransform;

        detailSlotText = MakeTxt(dRt, "SlotTag", bodyFont, 13f, Vermilion, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        detailSlotText.characterSpacing = 2.0f;
        PinTop(detailSlotText.rectTransform, 14f, 20f, 22f, 22f);

        detailNameText = MakeTxt(dRt, "Name", headerFont != null ? headerFont : bodyFont, 38f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.UpperCase);
        detailNameText.enableAutoSizing = true;
        detailNameText.fontSizeMin = 24f;
        detailNameText.fontSizeMax = 38f;
        detailNameText.characterSpacing = 1.2f;
        PinTop(detailNameText.rectTransform, 34f, 44f, 22f, 22f);

        detailStatusText = MakeTxt(dRt, "Status", bodyFont, 14.5f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        PinTop(detailStatusText.rectTransform, 80f, 22f, 22f, 22f);

        var line1 = MakeImg(dRt, "L1", new Color(0.95f, 0.93f, 0.89f, 0.12f), ZenithInkTheme.GetSolidSprite());
        PinTop(line1.rectTransform, 108f, 1f, 22f, 22f);

        detailStatsText = MakeTxt(dRt, "DualStats", bodyFont, 16.5f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        detailStatsText.lineSpacing = 4f;
        PinTop(detailStatsText.rectTransform, 116f, 52f, 22f, 22f);

        var line2 = MakeImg(dRt, "L2", new Color(0.95f, 0.93f, 0.89f, 0.12f), ZenithInkTheme.GetSolidSprite());
        PinTop(line2.rectTransform, 178f, 1f, 22f, 22f);

        detailPassivesText = MakeTxt(dRt, "Passives", bodyFont, 15f, Soft, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        detailPassivesText.lineSpacing = 3f;
        PinTop(detailPassivesText.rectTransform, 188f, 146f, 22f, 22f);

        feedbackText = MakeTxt(dRt, "Feedback", bodyFont, 13.5f, Jade, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        PinBottom(feedbackText.rectTransform, 86f, 20f, 22f, 22f);

        equipButtonBorder = MakeInkCard(dRt, "BtnEquip", Vermilion, sliced: true);
        PinBottom(equipButtonBorder.rectTransform, 34f, 46f, 22f, 22f);
        equipButton = equipButtonBorder.gameObject.AddComponent<Button>();
        StyleButton(equipButton, equipButtonBorder);
        equipButton.onClick.AddListener(() => TryToggleEquipSelected());

        equipButtonFill = MakeImg(equipButtonBorder.rectTransform, "Fill", Color.clear);
        equipButtonFill.raycastTarget = false;
        Stretch(equipButtonFill.rectTransform);

        equipButtonLabel = MakeTxt(equipButtonBorder.rectTransform, "Label", headerFont != null ? headerFont : bodyFont, 22f, Bone, TextAlignmentOptions.Center, FontStyles.UpperCase);
        equipButtonLabel.characterSpacing = 1.8f;
        Stretch(equipButtonLabel.rectTransform);

        var sufuHint = MakeTxt(dRt, "SufuHint", bodyFont, 13f, Ash, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        Label(sufuHint, "Cường hóa phụ kiện tại Sư phụ", "Temper relics with Master SuFu");
        PinBottom(sufuHint.rectTransform, 8f, 18f, 22f, 22f);

        // Always-visible 2-column Character Stat Sheet (crisp matte architectural surface)
        var totTitle = MakeTxt(parent, "TotTitle", headerFont != null ? headerFont : bodyFont, 20f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.UpperCase);
        totTitle.characterSpacing = 1.5f;
        Label(totTitle, "CHỈ SỐ NHÂN VẬT", "CHARACTER STATS");
        PinTop(totTitle.rectTransform, 478f, 26f);

        var totBox = MakeInkCard(parent, "TotalStatsBox", TileInset, sliced: true);
        totBox.rectTransform.anchorMin = new Vector2(0f, 0f);
        totBox.rectTransform.anchorMax = new Vector2(1f, 1f);
        totBox.rectTransform.offsetMin = Vector2.zero;
        totBox.rectTransform.offsetMax = new Vector2(0f, -508f);

        totalStatsLeftText = MakeTxt(totBox.rectTransform, "StatsLeft", bodyFont, 14f, Bone, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        totalStatsLeftText.lineSpacing = 8f;
        totalStatsLeftText.rectTransform.anchorMin = new Vector2(0f, 0f);
        totalStatsLeftText.rectTransform.anchorMax = new Vector2(0.49f, 1f);
        totalStatsLeftText.rectTransform.offsetMin = new Vector2(18f, 44f);
        totalStatsLeftText.rectTransform.offsetMax = new Vector2(-6f, -12f);

        var midDiv = MakeImg(totBox.rectTransform, "MidDiv", new Color(1f, 1f, 1f, 0.06f));
        midDiv.rectTransform.anchorMin = new Vector2(0.495f, 0f);
        midDiv.rectTransform.anchorMax = new Vector2(0.495f, 1f);
        midDiv.rectTransform.sizeDelta = new Vector2(1f, 0f);
        midDiv.rectTransform.offsetMin = new Vector2(0f, 46f);
        midDiv.rectTransform.offsetMax = new Vector2(1f, -12f);

        totalStatsRightText = MakeTxt(totBox.rectTransform, "StatsRight", bodyFont, 14f, Bone, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        totalStatsRightText.lineSpacing = 8f;
        totalStatsRightText.rectTransform.anchorMin = new Vector2(0.51f, 0f);
        totalStatsRightText.rectTransform.anchorMax = new Vector2(1f, 1f);
        totalStatsRightText.rectTransform.offsetMin = new Vector2(8f, 44f);
        totalStatsRightText.rectTransform.offsetMax = new Vector2(-14f, -12f);

        var pLine = MakeImg(totBox.rectTransform, "PassiveDiv", new Color(1f, 1f, 1f, 0.06f));
        PinBottom(pLine.rectTransform, 38f, 1f, 16f, 16f);

        activePassivesText = MakeTxt(totBox.rectTransform, "ActivePassives", bodyFont, 13.5f, AccentBone, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        activePassivesText.overflowMode = TextOverflowModes.Ellipsis;
        PinBottom(activePassivesText.rectTransform, 8f, 26f, 18f, 16f);
    }

    // =====================================================================
    // Tab 1: Chiêu Thức (Master Skill Loadout & Details)
    // =====================================================================

    private void BuildSkillsTabBody(RectTransform body)
    {
        // Left column (0..0.385): Master skills roster
        var left = MakeUi("SkillsLeftRoster", body);
        left.anchorMin = new Vector2(0f, 0f);
        left.anchorMax = new Vector2(0.385f, 1f);
        left.offsetMin = Vector2.zero;
        left.offsetMax = new Vector2(-18f, 0f);

        var rosterHdr = MakeUi("RosterHeader", left);
        PinTop(rosterHdr, 0f, 28f);

        var rosterTitle = MakeTxt(rosterHdr, "SecRoster", headerFont != null ? headerFont : bodyFont, 20f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.UpperCase);
        rosterTitle.characterSpacing = 1.5f;
        Label(rosterTitle, "VÕ HỌC", "TECHNIQUES");
        rosterTitle.rectTransform.anchorMin = Vector2.zero;
        rosterTitle.rectTransform.anchorMax = new Vector2(0.65f, 1f);
        rosterTitle.rectTransform.offsetMin = Vector2.zero;
        rosterTitle.rectTransform.offsetMax = Vector2.zero;

        skillLearnedCounterText = MakeTxt(rosterHdr, "LearnedCounter", bodyFont, 14f, Soft, TextAlignmentOptions.MidlineRight, FontStyles.Normal);
        skillLearnedCounterText.rectTransform.anchorMin = new Vector2(0.60f, 0f);
        skillLearnedCounterText.rectTransform.anchorMax = Vector2.one;
        skillLearnedCounterText.rectTransform.offsetMin = Vector2.zero;
        skillLearnedCounterText.rectTransform.offsetMax = Vector2.zero;

        skillRosterViews.Clear();
        int cardCount = Mathf.Max(6, PlayerSkillService.AllSkills.Count);
        float availH = 720f;
        float spacing = 10f;
        float cardH = Mathf.Min(110f, (availH - spacing * Mathf.Max(0, cardCount - 1)) / cardCount);

        for (int i = 0; i < cardCount; i++)
        {
            int idx = i;
            var border = MakeInkCard(left, $"SkillRow_{i}", Color.clear, sliced: true);
            PinTop(border.rectTransform, 38f + i * (cardH + spacing), cardH);
            var btn = border.gameObject.AddComponent<Button>();
            StyleButton(btn, border);
            btn.onClick.AddListener(() => SelectSkill(idx));

            var fill = MakeInkCard(border.rectTransform, "Fill", TileBg, sliced: true);
            Stretch(fill.rectTransform);
            btn.targetGraphic = fill;
            var selection = SelectionMark(fill.rectTransform);

            float iconSize = Mathf.Min(78f, cardH - 18f);
            var iconBg = MakeInkCard(fill.rectTransform, "IconWell", TileInset, sliced: false);
            iconBg.rectTransform.anchorMin = iconBg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            iconBg.rectTransform.pivot = new Vector2(0f, 0.5f);
            iconBg.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            iconBg.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);

            var iconImg = MakeImg(iconBg.rectTransform, "Icon", Color.white);
            iconImg.preserveAspect = true;
            Stretch(iconImg.rectTransform, 4f, 4f);

            var fbGo = new GameObject("Fallback", typeof(RectTransform));
            fbGo.transform.SetParent(iconBg.rectTransform, false);
            var fbRt = fbGo.GetComponent<RectTransform>();
            Stretch(fbRt);
            var fbGlyph = MakeTxt(fbRt, "Glyph", headerFont != null ? headerFont : bodyFont, 34f, AccentBone, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(fbGlyph.rectTransform);

            var nm = MakeTxt(fill.rectTransform, "Name", bodyFont, 18f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            nm.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            nm.rectTransform.anchorMax = new Vector2(1f, 1f);
            nm.rectTransform.offsetMin = new Vector2(iconSize + 26f, 0f);
            nm.rectTransform.offsetMax = new Vector2(-118f, -8f);
            nm.enableAutoSizing = true;
            nm.fontSizeMin = 14f;
            nm.fontSizeMax = 18f;

            var sub = MakeTxt(fill.rectTransform, "Sub", bodyFont, 13.5f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            sub.rectTransform.anchorMin = new Vector2(0f, 0f);
            sub.rectTransform.anchorMax = new Vector2(1f, 0.50f);
            sub.rectTransform.offsetMin = new Vector2(iconSize + 26f, 8f);
            sub.rectTransform.offsetMax = new Vector2(-118f, 0f);

            var badgeBg = MakeImg(fill.rectTransform, "Badge", new Color(1f, 1f, 1f, 0.08f));
            badgeBg.rectTransform.anchorMin = badgeBg.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            badgeBg.rectTransform.pivot = new Vector2(1f, 0.5f);
            badgeBg.rectTransform.anchoredPosition = new Vector2(-14f, 0f);
            badgeBg.rectTransform.sizeDelta = new Vector2(96f, 30f);

            var badgeTxt = MakeTxt(badgeBg.rectTransform, "Txt", bodyFont, 12.5f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(badgeTxt.rectTransform, 4f, 0f);

            skillRosterViews.Add(new SkillRosterRowView
            {
                Border = border,
                Fill = fill,
                Selection = selection,
                Icon = iconImg,
                FallbackRoot = fbGo,
                FallbackGlyph = fbGlyph,
                NameText = nm,
                SubText = sub,
                BadgeBg = badgeBg,
                BadgeText = badgeTxt
            });
        }

        // Right column (0.385..1.0): Top detail card + Bottom 8-slot combat bar
        var right = MakeUi("SkillsRightPanel", body);
        right.anchorMin = new Vector2(0.385f, 0f);
        right.anchorMax = new Vector2(1f, 1f);
        right.offsetMin = new Vector2(18f, 0f);
        right.offsetMax = Vector2.zero;

        BuildSkillDetailCard(right);
        BuildSkillHotbarSection(right);
    }

    private void BuildSkillDetailCard(RectTransform parent)
    {
        var secTitle = MakeTxt(parent, "SecSkillDetail", headerFont != null ? headerFont : bodyFont, 20f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.UpperCase);
        secTitle.characterSpacing = 1.5f;
        Label(secTitle, "CHIÊU THỨC ĐANG CHỌN", "SELECTED TECHNIQUE");
        PinTop(secTitle.rectTransform, 0f, 28f);

        var card = MakeInkCard(parent, "SkillDetailCard", TileInset, sliced: true);
        PinTop(card.rectTransform, 38f, 336f);
        var cRt = card.rectTransform;

        // Left square Sifu icon showcase inside detail card (borderless deckled charcoal well)
        var iconBg = MakeInkCard(cRt, "DetailIconWell", TileInset, sliced: false);
        iconBg.rectTransform.anchorMin = iconBg.rectTransform.anchorMax = new Vector2(0f, 1f);
        iconBg.rectTransform.pivot = new Vector2(0f, 1f);
        iconBg.rectTransform.anchoredPosition = new Vector2(22f, -22f);
        iconBg.rectTransform.sizeDelta = new Vector2(150f, 150f);

        skillDetailIcon = MakeImg(iconBg.rectTransform, "Icon", Color.white);
        skillDetailIcon.preserveAspect = true;
        Stretch(skillDetailIcon.rectTransform, 6f, 6f);

        skillDetailFallbackRoot = new GameObject("Fallback", typeof(RectTransform));
        skillDetailFallbackRoot.transform.SetParent(iconBg.rectTransform, false);
        var fbRt = skillDetailFallbackRoot.GetComponent<RectTransform>();
        Stretch(fbRt);
        skillDetailFallbackGlyph = MakeTxt(fbRt, "Glyph", headerFont != null ? headerFont : bodyFont, 64f, AccentBone, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(skillDetailFallbackGlyph.rectTransform);

        // Right-of-icon metadata
        skillDetailTierText = MakeTxt(cRt, "Tier", bodyFont, 13.5f, Ash, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        skillDetailTierText.characterSpacing = 2f;
        PinTop(skillDetailTierText.rectTransform, 20f, 22f, 194f, 190f);

        skillDetailStatusText = MakeTxt(cRt, "Status", bodyFont, 13.5f, Jade, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        PinTop(skillDetailStatusText.rectTransform, 20f, 22f, 194f, 22f);

        skillDetailNameText = MakeTxt(cRt, "Name", headerFont != null ? headerFont : bodyFont, 32f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.UpperCase);
        skillDetailNameText.enableAutoSizing = true;
        skillDetailNameText.fontSizeMin = 20f;
        skillDetailNameText.fontSizeMax = 32f;
        skillDetailNameText.characterSpacing = 1.0f;
        PinTop(skillDetailNameText.rectTransform, 44f, 44f, 194f, 22f);

        // 4 compact stat chips
        var statsRow = MakeUi("StatsRow", cRt);
        PinTop(statsRow, 94f, 62f, 194f, 22f);
        skillStatDamageText = BuildStatChip(statsRow, 0, "SÁT THƯƠNG", Bone);
        skillStatPostureText = BuildStatChip(statsRow, 1, "PHÁ THẾ", AccentBone);
        skillStatCooldownText = BuildStatChip(statsRow, 2, "HỒI CHIÊU", Soft);
        skillStatRangeText = BuildStatChip(statsRow, 3, "CỰ LY", Jade);

        var div1 = MakeImg(cRt, "Div1", new Color(1f, 1f, 1f, 0.06f));
        PinTop(div1.rectTransform, 188f, 1f, 22f, 22f);

        skillDetailEffectText = MakeTxt(cRt, "Effect", bodyFont, 15f, AccentBone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        PinTop(skillDetailEffectText.rectTransform, 198f, 26f, 22f, 22f);

        skillDetailDescText = MakeTxt(cRt, "Desc", bodyFont, 14.5f, Soft, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        skillDetailDescText.lineSpacing = 4f;
        PinTop(skillDetailDescText.rectTransform, 226f, 48f, 22f, 22f);

        // Bottom action bar inside detail card
        var div2 = MakeImg(cRt, "Div2", new Color(1f, 1f, 1f, 0.06f));
        PinBottom(div2.rectTransform, 58f, 1f, 22f, 22f);

        skillActionHintText = MakeTxt(cRt, "ActionHint", bodyFont, 14f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        PinBottom(skillActionHintText.rectTransform, 12f, 38f, 22f, 200f);

        skillQuickActionBorder = MakeInkCard(cRt, "QuickActionBtn", Vermilion, sliced: true);
        skillQuickActionBorder.rectTransform.anchorMin = skillQuickActionBorder.rectTransform.anchorMax = new Vector2(1f, 0f);
        skillQuickActionBorder.rectTransform.pivot = new Vector2(1f, 0f);
        skillQuickActionBorder.rectTransform.anchoredPosition = new Vector2(-22f, 12f);
        skillQuickActionBorder.rectTransform.sizeDelta = new Vector2(164f, 38f);
        skillQuickActionBtn = skillQuickActionBorder.gameObject.AddComponent<Button>();
        StyleButton(skillQuickActionBtn, skillQuickActionBorder);
        skillQuickActionBtn.onClick.AddListener(OnSkillQuickActionClicked);

        skillQuickActionFill = MakeImg(skillQuickActionBorder.rectTransform, "Fill", Color.clear);
        skillQuickActionFill.raycastTarget = false;
        Stretch(skillQuickActionFill.rectTransform);

        skillQuickActionLabel = MakeTxt(skillQuickActionBorder.rectTransform, "Label", bodyFont, 14.5f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        skillQuickActionLabel.characterSpacing = 1f;
        Stretch(skillQuickActionLabel.rectTransform);
    }

    private TMP_Text BuildStatChip(RectTransform row, int index, string label, Color valueColor)
    {
        float w = 0.25f;
        var chip = MakeInkCard(row, $"Chip_{index}", TileInset, sliced: false);
        chip.rectTransform.anchorMin = new Vector2(index * w, 0f);
        chip.rectTransform.anchorMax = new Vector2((index + 1) * w, 1f);
        chip.rectTransform.offsetMin = new Vector2(index == 0 ? 0f : 5f, 0f);
        chip.rectTransform.offsetMax = new Vector2(index == 3 ? 0f : -5f, 0f);

        var l = MakeTxt(chip.rectTransform, "Lbl", bodyFont, 12f, Ash, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        l.characterSpacing = 1f;
        string[] english = { "DAMAGE", "POSTURE", "COOLDOWN", "REACH" };
        Label(l, label, english[index]);
        PinTop(l.rectTransform, 6f, 18f, 10f, 8f);

        var v = MakeTxt(chip.rectTransform, "Val", bodyFont, 17f, valueColor, TextAlignmentOptions.BottomLeft, FontStyles.Bold);
        v.enableAutoSizing = true;
        v.fontSizeMin = 12f;
        v.fontSizeMax = 17f;
        PinBottom(v.rectTransform, 6f, 26f, 10f, 8f);
        return v;
    }

    private void BuildSkillHotbarSection(RectTransform parent)
    {
        var hdr = MakeUi("HotbarHeader", parent);
        PinTop(hdr, 392f, 28f);

        var title = MakeTxt(hdr, "SecHotbar", headerFont != null ? headerFont : bodyFont, 20f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.UpperCase);
        title.characterSpacing = 1.5f;
        Label(title, "BỐ TRÍ PHÍM", "KEY ASSIGNMENTS");
        title.rectTransform.anchorMin = Vector2.zero;
        title.rectTransform.anchorMax = new Vector2(0.55f, 1f);
        title.rectTransform.offsetMin = Vector2.zero;
        title.rectTransform.offsetMax = Vector2.zero;

        skillFeedbackText = MakeTxt(hdr, "Feedback", bodyFont, 14f, Jade, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        skillFeedbackText.rectTransform.anchorMin = new Vector2(0.45f, 0f);
        skillFeedbackText.rectTransform.anchorMax = Vector2.one;
        skillFeedbackText.rectTransform.offsetMin = Vector2.zero;
        skillFeedbackText.rectTransform.offsetMax = Vector2.zero;

        var box = MakeInkCard(parent, "HotbarBox", TileBg, sliced: true);
        box.rectTransform.anchorMin = Vector2.zero;
        box.rectTransform.anchorMax = Vector2.one;
        box.rectTransform.offsetMin = Vector2.zero;
        box.rectTransform.offsetMax = new Vector2(0f, -430f);

        skillSlotViews.Clear();
        const int cols = 4;
        const int rows = 2;
        float pad = 16f;
        for (int s = 0; s < PlayerSkillService.TotalHotbarSlots; s++)
        {
            int slotIdx = s;
            int c = s % cols;
            int r = s / cols;

            float xMin = (float)c / cols;
            float xMax = (float)(c + 1) / cols;
            float yMax = 1f - (float)r / rows;
            float yMin = 1f - (float)(r + 1) / rows;

            var slotBorder = MakeInkCard(box.rectTransform, $"SkillSlot_{s}", Color.clear, sliced: false);
            slotBorder.rectTransform.anchorMin = new Vector2(xMin, yMin);
            slotBorder.rectTransform.anchorMax = new Vector2(xMax, yMax);
            slotBorder.rectTransform.offsetMin = new Vector2(c == 0 ? pad : 6f, r == rows - 1 ? pad : 6f);
            slotBorder.rectTransform.offsetMax = new Vector2(c == cols - 1 ? -pad : -6f, r == 0 ? -pad : -6f);

            var btn = slotBorder.gameObject.AddComponent<Button>();
            StyleButton(btn, slotBorder);
            btn.onClick.AddListener(() => OnSkillSlotClicked(slotIdx));

            var fill = MakeInkCard(slotBorder.rectTransform, "Fill", TileLocked, sliced: false);
            Stretch(fill.rectTransform);
            btn.targetGraphic = fill;
            var selection = SelectionMark(fill.rectTransform);

            var keyBg = MakeInkCard(fill.rectTransform, "Keycap", new Color(0.03f, 0.03f, 0.04f, 0.90f), sliced: false);
            keyBg.rectTransform.anchorMin = keyBg.rectTransform.anchorMax = new Vector2(0f, 1f);
            keyBg.rectTransform.pivot = new Vector2(0f, 1f);
            keyBg.rectTransform.anchoredPosition = new Vector2(8f, -8f);
            keyBg.rectTransform.sizeDelta = new Vector2(28f, 24f);

            var keyTxt = MakeTxt(keyBg.rectTransform, "Key", bodyFont, 13f, AccentBone, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(keyTxt.rectTransform);

            var activeBadge = MakeTxt(fill.rectTransform, "Active", bodyFont, 11f, Jade, TextAlignmentOptions.TopRight, FontStyles.Bold);
            Label(activeBadge, "Đang gắn", "Assigned");
            activeBadge.rectTransform.anchorMin = new Vector2(0.4f, 1f);
            activeBadge.rectTransform.anchorMax = new Vector2(1f, 1f);
            activeBadge.rectTransform.pivot = new Vector2(1f, 1f);
            activeBadge.rectTransform.anchoredPosition = new Vector2(-8f, -9f);
            activeBadge.rectTransform.sizeDelta = new Vector2(100f, 20f);

            var iconImg = MakeImg(fill.rectTransform, "Icon", Color.white);
            iconImg.preserveAspect = true;
            iconImg.rectTransform.anchorMin = new Vector2(0.22f, 0.28f);
            iconImg.rectTransform.anchorMax = new Vector2(0.78f, 0.86f);
            iconImg.rectTransform.offsetMin = Vector2.zero;
            iconImg.rectTransform.offsetMax = Vector2.zero;

            var emptyTxt = MakeTxt(fill.rectTransform, "Empty", bodyFont, 24f, Dim, TextAlignmentOptions.Center, FontStyles.Bold);
            emptyTxt.rectTransform.anchorMin = new Vector2(0.20f, 0.28f);
            emptyTxt.rectTransform.anchorMax = new Vector2(0.80f, 0.84f);
            emptyTxt.rectTransform.offsetMin = Vector2.zero;
            emptyTxt.rectTransform.offsetMax = Vector2.zero;

            var nmTxt = MakeTxt(fill.rectTransform, "Name", bodyFont, 13.5f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
            nmTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
            nmTxt.rectTransform.anchorMax = new Vector2(1f, 0.28f);
            nmTxt.rectTransform.offsetMin = new Vector2(6f, 4f);
            nmTxt.rectTransform.offsetMax = new Vector2(-6f, -2f);
            nmTxt.enableAutoSizing = true;
            nmTxt.fontSizeMin = 10.5f;
            nmTxt.fontSizeMax = 13.5f;

            skillSlotViews.Add(new SkillHotbarSlotView
            {
                Border = slotBorder,
                Fill = fill,
                Selection = selection,
                KeyText = keyTxt,
                Icon = iconImg,
                EmptyText = emptyTxt,
                NameText = nmTxt,
                ActiveBadge = activeBadge
            });
        }
    }

    // =====================================================================
    // Tab 2: Túi Đồ (Consumables, Upgrade Stones, Gold & Story Key Items)
    // =====================================================================

    private void BuildBagTabBody(RectTransform body)
    {
        var left = MakeUi("BagLeftColumn", body);
        left.anchorMin = new Vector2(0f, 0f);
        left.anchorMax = new Vector2(0.58f, 1f);
        left.offsetMin = Vector2.zero;
        left.offsetMax = new Vector2(-18f, 0f);

        // 1. Vật phẩm tiêu hao (2x2)
        var consTitle = MakeTxt(left, "SecBagCons", headerFont != null ? headerFont : bodyFont, 20f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.UpperCase);
        consTitle.characterSpacing = 1.5f;
        Label(consTitle, "VẬT PHẨM TIÊU HAO", "CONSUMABLES");
        PinTop(consTitle.rectTransform, 0f, 26f);

        bagConsFills.Clear();
        bagConsSelections.Clear();
        itemKeyTexts.Clear();
        itemTitleTexts.Clear();
        itemDescTexts.Clear();
        itemCountTexts.Clear();
        itemUseButtons.Clear();
        itemUseBtnFills.Clear();

        var consGrid = MakeUi("BagConsGrid", left);
        PinTop(consGrid, 32f, 224f);

        for (int i = 0; i < PlayerInventoryService.ConsumableSlotCount; i++)
        {
            int slotIdx = i;
            int c = i % 2;
            int r = i / 2;

            var cardFill = MakeInkCard(consGrid, $"ItemCard_{i}", TileBg, sliced: true);
            cardFill.rectTransform.anchorMin = new Vector2(c == 0 ? 0f : 0.5f, r == 0 ? 0.5f : 0f);
            cardFill.rectTransform.anchorMax = new Vector2(c == 0 ? 0.5f : 1f, r == 0 ? 1f : 0.5f);
            cardFill.rectTransform.offsetMin = new Vector2(c == 0 ? 0f : 7f, r == 1 ? 0f : 6f);
            cardFill.rectTransform.offsetMax = new Vector2(c == 0 ? -7f : 0f, r == 0 ? 0f : -6f);

            var cardBtn = cardFill.gameObject.AddComponent<Button>();
            StyleButton(cardBtn, cardFill);
            cardBtn.onClick.AddListener(() => SelectBagItem(0, slotIdx));
            bagConsFills.Add(cardFill);
            bagConsSelections.Add(SelectionMark(cardFill.rectTransform));

            var iconBg = MakeInkCard(cardFill.rectTransform, "IconWell", TileInset, sliced: false);
            iconBg.rectTransform.anchorMin = iconBg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            iconBg.rectTransform.pivot = new Vector2(0f, 0.5f);
            iconBg.rectTransform.anchoredPosition = new Vector2(14f, 0f);
            iconBg.rectTransform.sizeDelta = new Vector2(68f, 68f);

            var iconInner = MakeUi("Graphic", iconBg.rectTransform);
            Stretch(iconInner, 7f, 7f);
            ItemIconRenderer.BuildConsumableIcon(iconInner, slotIdx);

            var kc = MakeInkCard(iconBg.rectTransform, "Keycap", new Color(0.03f, 0.03f, 0.04f, 0.90f), sliced: false);
            kc.rectTransform.anchorMin = kc.rectTransform.anchorMax = new Vector2(0f, 1f);
            kc.rectTransform.pivot = new Vector2(0f, 1f);
            kc.rectTransform.sizeDelta = new Vector2(22f, 20f);

            var kt = MakeTxt(kc.rectTransform, "Key", bodyFont, 12f, AccentBone, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(kt.rectTransform);
            itemKeyTexts.Add(kt);

            var nm = MakeTxt(cardFill.rectTransform, "Name", bodyFont, 17f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            nm.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            nm.rectTransform.anchorMax = new Vector2(1f, 1f);
            nm.rectTransform.offsetMin = new Vector2(96f, 0f);
            nm.rectTransform.offsetMax = new Vector2(-92f, -6f);
            nm.enableAutoSizing = true;
            nm.fontSizeMin = 13f;
            nm.fontSizeMax = 17f;
            itemTitleTexts.Add(nm);

            var ds = MakeTxt(cardFill.rectTransform, "Desc", bodyFont, 13f, Soft, TextAlignmentOptions.TopLeft, FontStyles.Normal);
            ds.rectTransform.anchorMin = new Vector2(0f, 0f);
            ds.rectTransform.anchorMax = new Vector2(1f, 0.52f);
            ds.rectTransform.offsetMin = new Vector2(96f, 6f);
            ds.rectTransform.offsetMax = new Vector2(-92f, 0f);
            itemDescTexts.Add(ds);

            var cnt = MakeTxt(cardFill.rectTransform, "Count", bodyFont, 16f, Jade, TextAlignmentOptions.Center, FontStyles.Bold);
            cnt.rectTransform.anchorMin = new Vector2(1f, 0.55f);
            cnt.rectTransform.anchorMax = new Vector2(1f, 1f);
            cnt.rectTransform.pivot = new Vector2(1f, 0.5f);
            cnt.rectTransform.anchoredPosition = new Vector2(-12f, -2f);
            cnt.rectTransform.sizeDelta = new Vector2(76f, 0f);
            itemCountTexts.Add(cnt);

            var uFill = MakeInkCard(cardFill.rectTransform, "BtnUse", Vermilion, sliced: true);
            uFill.rectTransform.anchorMin = new Vector2(1f, 0f);
            uFill.rectTransform.anchorMax = new Vector2(1f, 0f);
            uFill.rectTransform.pivot = new Vector2(1f, 0f);
            uFill.rectTransform.anchoredPosition = new Vector2(-12f, 10f);
            uFill.rectTransform.sizeDelta = new Vector2(76f, 32f);
            var uBtn = uFill.gameObject.AddComponent<Button>();
            StyleButton(uBtn, uFill);
            uBtn.onClick.AddListener(() =>
            {
                SelectBagItem(0, slotIdx);
                if (activePlayer != null && activePlayer.UseItemFromInventory(slotIdx))
                {
                    UIAudioHooks.Play(UISound.Confirm);
                    RefreshAll();
                }
            });
            var uTxt = MakeTxt(uFill.rectTransform, "Txt", bodyFont, 13.5f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
            Label(uTxt, "Dùng", "Use");
            Stretch(uTxt.rectTransform);
            itemUseButtons.Add(uBtn);
            itemUseBtnFills.Add(uFill);
        }

        // 2. Nguyên liệu & Tiền (2x2)
        var matTitle = MakeTxt(left, "SecBagMats", bodyFont, 14f, AccentBone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        matTitle.characterSpacing = 1.5f;
        Label(matTitle, "NGUYÊN LIỆU & TIỀN TỆ", "MATERIALS & CURRENCY");
        PinTop(matTitle.rectTransform, 272f, 26f);

        bagMatFills.Clear();
        bagMatSelections.Clear();
        var matBox = MakeUi("BagMaterialsGrid", left);
        PinTop(matBox, 304f, 198f);

        stone1Text = BuildBagMaterialTile(matBox, "MatStone1", 0, 0, "Đá Bậc I", "Tier I stone", Bone, rt => ItemIconRenderer.BuildStoneIcon(rt, 1));
        stone2Text = BuildBagMaterialTile(matBox, "MatStone2", 1, 1, "Đá Bậc II", "Tier II stone", Vermilion, rt => ItemIconRenderer.BuildStoneIcon(rt, 2));
        stone3Text = BuildBagMaterialTile(matBox, "MatStone3", 2, 2, "Đá Bậc III", "Tier III stone", AccentBone, rt => ItemIconRenderer.BuildStoneIcon(rt, 3));
        goldText = BuildBagMaterialTile(matBox, "MatGold", 3, 3, "Vàng Thiên Đỉnh", "Sun Gold", AccentBone, rt => ItemIconRenderer.BuildGoldIcon(rt, sunCoinSprite));

        // 3. Kỳ vật cốt truyện (bottom)
        var keyTitle = MakeTxt(left, "SecBagKeys", bodyFont, 14f, Ash, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        keyTitle.characterSpacing = 1.5f;
        Label(keyTitle, "KỲ VẬT CỐT TRUYỆN", "STORY KEY ITEMS");
        PinTop(keyTitle.rectTransform, 518f, 26f);

        bagKeyFills.Clear();
        bagKeySelections.Clear();
        bagKeyTitles.Clear();
        bagKeyStatusTexts.Clear();

        var keyBox = MakeUi("BagKeyItemsGrid", left);
        keyBox.anchorMin = new Vector2(0f, 0f);
        keyBox.anchorMax = new Vector2(1f, 1f);
        keyBox.offsetMin = Vector2.zero;
        keyBox.offsetMax = new Vector2(0f, -550f);

        var keyCatalog = ZenithProgressionState.KeyItemCatalog;
        for (int k = 0; k < keyCatalog.Count; k++)
        {
            int keyIdx = k;
            var kFill = MakeInkCard(keyBox, $"KeyItem_{k}", TileBg, sliced: true);
            kFill.rectTransform.anchorMin = new Vector2(k == 0 ? 0f : 0.5f, 0f);
            kFill.rectTransform.anchorMax = new Vector2(k == 0 ? 0.5f : 1f, 1f);
            kFill.rectTransform.offsetMin = new Vector2(k == 0 ? 0f : 7f, 0f);
            kFill.rectTransform.offsetMax = new Vector2(k == 0 ? -7f : 0f, 0f);

            var kBtn = kFill.gameObject.AddComponent<Button>();
            StyleButton(kBtn, kFill);
            kBtn.onClick.AddListener(() => SelectBagItem(2, keyIdx));
            bagKeyFills.Add(kFill);
            bagKeySelections.Add(SelectionMark(kFill.rectTransform));

            var seal = MakeInkCard(kFill.rectTransform, "Seal", TileInset, sliced: false);
            seal.rectTransform.anchorMin = seal.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            seal.rectTransform.pivot = new Vector2(0f, 0.5f);
            seal.rectTransform.anchoredPosition = new Vector2(14f, 0f);
            seal.rectTransform.sizeDelta = new Vector2(54f, 54f);
            var glyph = MakeTxt(seal.rectTransform, "Glyph", headerFont != null ? headerFont : bodyFont, 26f, AccentBone, TextAlignmentOptions.Center, FontStyles.Bold);
            glyph.text = k == 0 ? "I" : "II";
            Stretch(glyph.rectTransform);

            var kTitle = MakeTxt(kFill.rectTransform, "Title", bodyFont, 16f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            kTitle.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            kTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            kTitle.rectTransform.offsetMin = new Vector2(82f, 0f);
            kTitle.rectTransform.offsetMax = new Vector2(-12f, -10f);
            kTitle.enableAutoSizing = true;
            kTitle.fontSizeMin = 12f;
            kTitle.fontSizeMax = 16f;
            bagKeyTitles.Add(kTitle);

            var kStatus = MakeTxt(kFill.rectTransform, "Status", bodyFont, 13f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            kStatus.rectTransform.anchorMin = new Vector2(0f, 0f);
            kStatus.rectTransform.anchorMax = new Vector2(1f, 0.48f);
            kStatus.rectTransform.offsetMin = new Vector2(82f, 10f);
            kStatus.rectTransform.offsetMax = new Vector2(-12f, 0f);
            bagKeyStatusTexts.Add(kStatus);
        }

        // Right: Selected Bag Item Detail Card
        var right = MakeUi("BagRightDetail", body);
        right.anchorMin = new Vector2(0.58f, 0f);
        right.anchorMax = new Vector2(1f, 1f);
        right.offsetMin = new Vector2(18f, 0f);
        right.offsetMax = Vector2.zero;

        var secDet = MakeTxt(right, "SecBagDetail", bodyFont, 14f, Ash, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        secDet.characterSpacing = 1.5f;
        Label(secDet, "CHI TIẾT VẬT PHẨM", "ITEM DETAILS");
        PinTop(secDet.rectTransform, 0f, 26f);

        var card = MakeInkCard(right, "BagDetailCard", TileBg, sliced: true);
        card.rectTransform.anchorMin = Vector2.zero;
        card.rectTransform.anchorMax = Vector2.one;
        card.rectTransform.offsetMin = Vector2.zero;
        card.rectTransform.offsetMax = new Vector2(0f, -32f);
        var cRt = card.rectTransform;

        var iconWell = MakeInkCard(cRt, "DetailIcon", TileInset, sliced: false);
        iconWell.rectTransform.anchorMin = iconWell.rectTransform.anchorMax = new Vector2(0f, 1f);
        iconWell.rectTransform.pivot = new Vector2(0f, 1f);
        iconWell.rectTransform.anchoredPosition = new Vector2(24f, -24f);
        iconWell.rectTransform.sizeDelta = new Vector2(96f, 96f);
        bagDetailIconHost = MakeUi("IconHost", iconWell.rectTransform);
        Stretch(bagDetailIconHost, 10f, 10f);

        bagDetailTagText = MakeTxt(cRt, "Tag", bodyFont, 13f, AccentBone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        bagDetailTagText.characterSpacing = 2f;
        PinTop(bagDetailTagText.rectTransform, 24f, 20f, 138f, 24f);

        bagDetailNameText = MakeTxt(cRt, "Name", headerFont != null ? headerFont : bodyFont, 30f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        bagDetailNameText.enableAutoSizing = true;
        bagDetailNameText.fontSizeMin = 20f;
        bagDetailNameText.fontSizeMax = 30f;
        PinTop(bagDetailNameText.rectTransform, 48f, 40f, 138f, 24f);

        bagDetailCountText = MakeTxt(cRt, "Count", bodyFont, 15f, Jade, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        PinTop(bagDetailCountText.rectTransform, 92f, 24f, 138f, 24f);

        var div1 = MakeImg(cRt, "Div1", new Color(1f, 1f, 1f, 0.07f));
        PinTop(div1.rectTransform, 136f, 1f, 24f, 24f);

        bagDetailDescText = MakeTxt(cRt, "Desc", bodyFont, 16.5f, Bone, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        bagDetailDescText.lineSpacing = 5f;
        PinTop(bagDetailDescText.rectTransform, 154f, 150f, 24f, 24f);

        var loreBox = MakeInkCard(cRt, "LoreBox", TileInset, sliced: true);
        PinTop(loreBox.rectTransform, 320f, 190f, 24f, 24f);
        bagDetailLoreText = MakeTxt(loreBox.rectTransform, "Lore", bodyFont, 15f, Soft, TextAlignmentOptions.TopLeft, FontStyles.Italic);
        bagDetailLoreText.lineSpacing = 5f;
        Stretch(bagDetailLoreText.rectTransform, 18f, 16f);

        bagFeedbackText = MakeTxt(cRt, "Feedback", bodyFont, 14f, Jade, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        PinBottom(bagFeedbackText.rectTransform, 92f, 22f, 24f, 24f);

        bagUseBorder = MakeInkCard(cRt, "BtnUseDetail", Vermilion, sliced: true);
        PinBottom(bagUseBorder.rectTransform, 34f, 48f, 24f, 24f);
        bagUseButton = bagUseBorder.gameObject.AddComponent<Button>();
        StyleButton(bagUseButton, bagUseBorder);
        bagUseButton.onClick.AddListener(TryUseSelectedBagItem);

        bagUseLabel = MakeTxt(bagUseBorder.rectTransform, "Label", bodyFont, 16.5f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        bagUseLabel.characterSpacing = 1.5f;
        Stretch(bagUseLabel.rectTransform);
    }

    private TMP_Text BuildBagMaterialTile(
        RectTransform parent,
        string name,
        int matIndex,
        int orderIndex,
        string labelVi,
        string labelEn,
        Color valueColor,
        Action<RectTransform> buildIcon)
    {
        int col = orderIndex % 2;
        int row = orderIndex / 2;
        var fill = MakeInkCard(parent, name, TileBg, sliced: true);
        fill.rectTransform.anchorMin = new Vector2(col == 0 ? 0f : 0.5f, row == 0 ? 0.5f : 0f);
        fill.rectTransform.anchorMax = new Vector2(col == 0 ? 0.5f : 1f, row == 0 ? 1f : 0.5f);
        fill.rectTransform.offsetMin = new Vector2(col == 0 ? 0f : 7f, row == 1 ? 0f : 6f);
        fill.rectTransform.offsetMax = new Vector2(col == 0 ? -7f : 0f, row == 0 ? 0f : -6f);

        var btn = fill.gameObject.AddComponent<Button>();
        StyleButton(btn, fill);
        btn.onClick.AddListener(() => SelectBagItem(1, matIndex));
        bagMatFills.Add(fill);
        bagMatSelections.Add(SelectionMark(fill.rectTransform));

        var iconBg = MakeInkCard(fill.rectTransform, "IconWell", TileInset, sliced: false);
        iconBg.rectTransform.anchorMin = iconBg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        iconBg.rectTransform.pivot = new Vector2(0f, 0.5f);
        iconBg.rectTransform.anchoredPosition = new Vector2(14f, 0f);
        iconBg.rectTransform.sizeDelta = new Vector2(54f, 54f);

        var iconInner = MakeUi("Graphic", iconBg.rectTransform);
        Stretch(iconInner, 5f, 5f);
        buildIcon?.Invoke(iconInner);

        var lbl = MakeTxt(fill.rectTransform, "Label", bodyFont, 14f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        lbl.rectTransform.anchorMin = new Vector2(0f, 0.52f);
        lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
        lbl.rectTransform.offsetMin = new Vector2(82f, 0f);
        lbl.rectTransform.offsetMax = new Vector2(-12f, -6f);
        Label(lbl, labelVi, labelEn);

        var val = MakeTxt(fill.rectTransform, "Value", bodyFont, 22f, valueColor, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        val.rectTransform.anchorMin = new Vector2(0f, 0f);
        val.rectTransform.anchorMax = new Vector2(1f, 0.54f);
        val.rectTransform.offsetMin = new Vector2(82f, 6f);
        val.rectTransform.offsetMax = new Vector2(-12f, 0f);
        val.enableAutoSizing = true;
        val.fontSizeMin = 15f;
        val.fontSizeMax = 22f;
        return val;
    }

    public void SelectBagItem(int kind, int index)
    {
        selectedBagKind = kind;
        selectedBagIndex = index;
        if (bagFeedbackText != null) bagFeedbackText.text = string.Empty;
        UIAudioHooks.Play(UISound.Hover);
        RefreshBagTab();
    }

    private void StepBagSelection(int delta)
    {
        // Linear cycle across 4 consumables -> 4 materials -> 2 key items (10 entries)
        int flat = selectedBagKind switch
        {
            0 => Mathf.Clamp(selectedBagIndex, 0, 3),
            1 => 4 + Mathf.Clamp(selectedBagIndex, 0, 3),
            _ => 8 + Mathf.Clamp(selectedBagIndex, 0, Mathf.Max(0, ZenithProgressionState.KeyItemCatalog.Count - 1))
        };
        int total = 8 + ZenithProgressionState.KeyItemCatalog.Count;
        int next = (flat + delta + total) % total;
        if (next < 4) SelectBagItem(0, next);
        else if (next < 8) SelectBagItem(1, next - 4);
        else SelectBagItem(2, next - 8);
    }

    private void TryUseSelectedBagItem()
    {
        if (selectedBagKind != 0) return;
        if (activePlayer != null && activePlayer.UseItemFromInventory(selectedBagIndex))
        {
            UIAudioHooks.Play(UISound.Confirm);
            if (bagFeedbackText != null)
            {
                bagFeedbackText.color = Jade;
                bagFeedbackText.text = Copy("Đã sử dụng vật phẩm.", "Item used.");
            }
            RefreshAll();
        }
        else
        {
            UIAudioHooks.Play(UISound.Error);
            if (bagFeedbackText != null)
            {
                bagFeedbackText.color = Vermilion;
                bagFeedbackText.text = activePlayer != null && activePlayer.IsInBossArena
                    ? Copy("Không thể dùng từ túi đồ trong trận Boss.", "Cannot use from bag during Boss battle.")
                    : Copy("Đã hết vật phẩm này.", "Out of stock.");
            }
        }
    }

    private void RefreshBagTab()
    {
        if (bagTabRoot == null) return;

        if (goldText != null) goldText.text = $"{PlayerInventoryService.Gold:N0}";
        if (stone1Text != null) stone1Text.text = $"{PlayerInventoryService.StoneTier1}";
        if (stone2Text != null) stone2Text.text = $"{PlayerInventoryService.StoneTier2}";
        if (stone3Text != null) stone3Text.text = $"{PlayerInventoryService.StoneTier3}";

        string[] consNamesVi = { "Thảo dược", "Trà định thần", "Thuốc hộ thể", "Phi tiêu" };
        string[] consDescsEn =
        {
            "Restores 25 vitality and 35 posture",
            "Resets all martial technique cooldowns",
            "Grants 1.5s full invulnerability",
            "Throws a kunai breaking enemy posture up to 10m"
        };

        for (int i = 0; i < PlayerInventoryService.ConsumableSlotCount && i < itemTitleTexts.Count; i++)
        {
            var slot = PlayerInventoryService.GetConsumable(i);
            bool sel = selectedBagKind == 0 && selectedBagIndex == i;
            if (i < bagConsFills.Count) bagConsFills[i].color = sel ? TileSelected : TileBg;
            if (i < bagConsSelections.Count) bagConsSelections[i].enabled = sel;

            string key = activePlayer != null
                ? activePlayer.GetBindingDisplay(slot.ActionName, (i + 1).ToString())
                : (i + 1).ToString();
            itemKeyTexts[i].text = key;
            itemTitleTexts[i].text = Copy(consNamesVi[i], slot.DisplayName);
            itemDescTexts[i].text = Copy(slot.Description, consDescsEn[i]);
            itemCountTexts[i].text = $"×{slot.Count}";
            itemCountTexts[i].color = slot.Count > 0 ? Bone : Ash;

            bool canUse = slot.Count > 0 && activePlayer != null && !activePlayer.IsInBossArena;
            itemUseButtons[i].interactable = canUse;
            itemUseBtnFills[i].color = canUse ? new Color(.18f, .17f, .14f) : TileInset;
        }

        for (int m = 0; m < bagMatFills.Count; m++)
        {
            bool sel = selectedBagKind == 1 && selectedBagIndex == m;
            bagMatFills[m].color = sel ? TileSelected : TileBg;
            bagMatSelections[m].enabled = sel;
        }

        var catalog = ZenithProgressionState.KeyItemCatalog;
        for (int k = 0; k < catalog.Count && k < bagKeyFills.Count; k++)
        {
            var info = catalog[k];
            bool owned = ZenithProgressionState.HasKeyItem(info.Id);
            bool sel = selectedBagKind == 2 && selectedBagIndex == k;
            bagKeyFills[k].color = sel ? TileSelected : (owned ? TileBg : TileLocked);
            bagKeySelections[k].enabled = sel;
            bagKeyTitles[k].text = owned ? Copy(info.NameVi, info.NameEn) : Copy("Kỳ Vật Chưa Mở", "Locked Key Item");
            bagKeyTitles[k].color = owned ? Bone : Dim;
            bagKeyStatusTexts[k].text = owned ? Copy("Đã thu thập · Xem chi tiết", "Collected · Inspect") : Copy("Khám phá cốt truyện để nhận", "Progress main story to obtain");
            bagKeyStatusTexts[k].color = owned ? AccentBone : Dim;
        }

        RefreshBagDetailPane(consNamesVi, consDescsEn);
    }

    private void RefreshBagDetailPane(string[] consNamesVi, string[] consDescsEn)
    {
        if (bagDetailIconHost == null || bagDetailNameText == null) return;

        for (int c = bagDetailIconHost.childCount - 1; c >= 0; c--)
        {
            Destroy(bagDetailIconHost.GetChild(c).gameObject);
        }

        if (selectedBagKind == 0)
        {
            int idx = Mathf.Clamp(selectedBagIndex, 0, PlayerInventoryService.ConsumableSlotCount - 1);
            var slot = PlayerInventoryService.GetConsumable(idx);
            ItemIconRenderer.BuildConsumableIcon(bagDetailIconHost, idx);
            string key = activePlayer != null ? activePlayer.GetBindingDisplay(slot.ActionName, (idx + 1).ToString()) : (idx + 1).ToString();

            bagDetailTagText.text = Copy($"VẬT PHẨM TIÊU HAO  ·  PHÍM [{key}]", $"CONSUMABLE  ·  HOTKEY [{key}]");
            bagDetailNameText.text = Copy(consNamesVi[idx], slot.DisplayName);
            bagDetailCountText.text = Copy($"Số lượng: {slot.Count}/{slot.MaxCount}", $"Quantity: {slot.Count}/{slot.MaxCount}");
            bagDetailCountText.color = slot.Count > 0 ? Jade : Vermilion;
            bagDetailDescText.text = Copy(slot.Description, consDescsEn[idx]);
            bagDetailLoreText.text = Copy(
                "Vật phẩm tiêu hao chiến đấu do Sư Phụ chưng cất hoặc thu thập tại sơn trang. Nhấn phím tắt trong lúc giao tranh để kích hoạt tức thì.",
                "Combat provisions prepared at the mountain sanctuary. Press the quick-slot key in battle for instant effect.");

            bool canUse = slot.Count > 0 && activePlayer != null && !activePlayer.IsInBossArena;
            bagUseButton.interactable = canUse;
            bagUseBorder.color = canUse ? Vermilion : TileInset;
            bagUseLabel.color = canUse ? Bone : Ash;
            bagUseLabel.text = canUse ? Copy("SỬ DỤNG NGAY  [Space]", "USE ITEM  [Space]") : Copy("KHÔNG THỂ DÙNG", "UNAVAILABLE");
        }
        else if (selectedBagKind == 1)
        {
            int idx = Mathf.Clamp(selectedBagIndex, 0, 3);
            if (idx == 3) ItemIconRenderer.BuildGoldIcon(bagDetailIconHost, sunCoinSprite);
            else ItemIconRenderer.BuildStoneIcon(bagDetailIconHost, idx + 1);

            (string nVi, string nEn, string tVi, string tEn, int cnt, string dVi, string dEn, string lVi, string lEn) info = idx switch
            {
                0 => ("HUYỀN THIẾT THẠCH (BẬC I)", "OBSIDIAN IRONSTONE (TIER I)", "NGUYÊN LIỆU CƯỜNG HÓA", "TEMPERING MATERIAL", PlayerInventoryService.StoneTier1,
                    "Khoáng thạch hắc diện nặng tay dùng cho các bậc tôi luyện phụ kiện ban đầu (Lv.1 → Lv.4) tại Sư Phụ.",
                    "Dense obsidian stone used to temper relics through their initial enhancement tiers (Lv.1–4) with Master SuFu.",
                    "Đá rèn từ mạch núi cổ xưa trong sơn trang.", "Quarried from ancient veins beneath the mountain forest."),
                1 => ("XÍCH HỎA TINH (BẬC II)", "SCARLET EMBERITE (TIER II)", "NGUYÊN LIỆU TRUNG CẤP", "MID-TIER MATERIAL", PlayerInventoryService.StoneTier2,
                    "Tinh thể mang hỏa khí dùng để tôi luyện phụ kiện bậc trung (Lv.4 → Lv.7) và thức tỉnh nội tại thứ nhất.",
                    "Ember-infused crystal required to temper mid-tier relics (Lv.4–7) and sharpen their resonance.",
                    "Chỉ kết tinh tại những vùng đất chịu ảnh hưởng từ mạch lửa Thiên Đỉnh.", "Crystallized where subterranean heat meets the stalled sun."),
                2 => ("KIM ĐỈNH THẠCH (BẬC III)", "GILDED APEX STONE (TIER III)", "NGUYÊN LIỆU THƯỢNG HẠNG", "HIGH-TIER MATERIAL", PlayerInventoryService.StoneTier3,
                    "Linh thạch hiếm kết tinh từ ánh Thiên Đỉnh, dùng đột phá phụ kiện lên cấp tối đa (Lv.7 → Lv.9).",
                    "Rare golden apex stone forged at Zenith's peak, unlocking final mastery (Lv.7–9) on any relic.",
                    "Thường nằm trong các rương hiếm hoặc rơi ra sau những thử thách khắc nghiệt.", "Guarded inside sealed chests and forged through deadly trials."),
                _ => ("VÀNG THIÊN ĐỈNH", "SUN GOLD", "TIỀN TỆ SƠN TRANG", "CURRENCY", PlayerInventoryService.Gold,
                    "Tiền đồng khắc ấn mặt trời dùng để lĩnh hội võ học từ Sư Phụ và chi trả phí tôi luyện phụ kiện.",
                    "Sun-minted coinage accepted by Master SuFu to unlock advanced martial arts and relic tempering.",
                    "Được tìm thấy trong các rương cổ vật khắp thung lũng.", "Found inside relic chests scattered across the valley.")
            };

            bagDetailTagText.text = Copy(info.tVi, info.tEn);
            bagDetailNameText.text = Copy(info.nVi, info.nEn);
            bagDetailCountText.text = Copy($"Hiện có: {info.cnt:N0}", $"Owned: {info.cnt:N0}");
            bagDetailCountText.color = AccentBone;
            bagDetailDescText.text = Copy(info.dVi, info.dEn);
            bagDetailLoreText.text = Copy(info.lVi, info.lEn);

            bagUseButton.interactable = false;
            bagUseBorder.color = TileInset;
            bagUseLabel.color = Ash;
            bagUseLabel.text = Copy("DÙNG TẠI SƯ PHỤ", "USE AT MASTER SUFU");
        }
        else
        {
            var catalog = ZenithProgressionState.KeyItemCatalog;
            int idx = Mathf.Clamp(selectedBagIndex, 0, catalog.Count - 1);
            var info = catalog[idx];
            bool owned = ZenithProgressionState.HasKeyItem(info.Id);

            var emblem = MakeTxt(bagDetailIconHost, "Emblem", headerFont != null ? headerFont : bodyFont, 46f, owned ? AccentBone : Dim, TextAlignmentOptions.Center, FontStyles.Bold);
            emblem.text = idx == 0 ? "I" : "II";
            Stretch(emblem.rectTransform);

            bagDetailTagText.text = Copy(info.TagVi, info.TagEn);
            bagDetailNameText.text = owned ? Copy(info.NameVi, info.NameEn) : Copy("KỲ VẬT BÍ ẨN", "UNDISCOVERED KEY ITEM");
            bagDetailCountText.text = owned ? Copy("Đã thu thập", "Collected") : Copy("Chưa sở hữu", "Not yet obtained");
            bagDetailCountText.color = owned ? AccentBone : Dim;
            bagDetailDescText.text = owned
                ? Copy(info.DescVi, info.DescEn)
                : Copy("Tiếp tục hành trình và trò chuyện với Sư Phụ để khám phá manh mối về Thiên Đỉnh.", "Continue your journey and speak with Master SuFu to uncover clues of Zenith.");
            bagDetailLoreText.text = owned
                ? Copy(info.LoreVi, info.LoreEn)
                : Copy("— Chưa có ghi chép —", "— Entry locked —");

            bagUseButton.interactable = false;
            bagUseBorder.color = TileInset;
            bagUseLabel.color = Ash;
            bagUseLabel.text = Copy("KỲ VẬT CỐT TRUYỆN", "STORY KEY ITEM");
        }
    }

    // =====================================================================
    // Tab 3: Nhiệm Vụ [J] (Genshin-Style Quest Journal)
    // =====================================================================

    private void BuildQuestsTabBody(RectTransform body)
    {
        var left = MakeUi("QuestListPanel", body);
        left.anchorMin = new Vector2(0f, 0f);
        left.anchorMax = new Vector2(0.38f, 1f);
        left.offsetMin = Vector2.zero;
        left.offsetMax = new Vector2(-18f, 0f);

        var listHdr = MakeTxt(left, "SecQuestList", bodyFont, 14f, Ash, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        listHdr.characterSpacing = 1.5f;
        Label(listHdr, "NHẬT KÝ NHIỆM VỤ", "QUEST JOURNAL");
        PinTop(listHdr.rectTransform, 0f, 28f);

        questCardViews.Clear();
        string[] questIds =
        {
            ZenithProgressionState.QuestMainZenith,
            ZenithProgressionState.QuestSideRelics,
            ZenithProgressionState.QuestSideMastery
        };

        for (int i = 0; i < questIds.Length; i++)
        {
            int idx = i;
            var fill = MakeInkCard(left, $"QuestCard_{i}", TileBg, sliced: true);
            PinTop(fill.rectTransform, 38f + i * 144f, 128f);

            var btn = fill.gameObject.AddComponent<Button>();
            StyleButton(btn, fill);
            btn.onClick.AddListener(() => SelectQuest(idx));

            var selection = SelectionMark(fill.rectTransform);
            var stripe = MakeImg(fill.rectTransform, "Stripe", i == 0 ? Vermilion : AccentBone);
            stripe.rectTransform.anchorMin = new Vector2(0f, 0.14f);
            stripe.rectTransform.anchorMax = new Vector2(0f, 0.86f);
            stripe.rectTransform.pivot = new Vector2(0f, 0.5f);
            stripe.rectTransform.anchoredPosition = new Vector2(8f, 0f);
            stripe.rectTransform.sizeDelta = new Vector2(4f, 0f);

            var cat = MakeTxt(fill.rectTransform, "Cat", bodyFont, 12.5f, i == 0 ? Vermilion : AccentBone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            cat.characterSpacing = 1.5f;
            PinTop(cat.rectTransform, 14f, 20f, 24f, 140f);

            var trackPip = MakeInkCard(fill.rectTransform, "TrackPip", new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.22f), sliced: true);
            trackPip.rectTransform.anchorMin = trackPip.rectTransform.anchorMax = new Vector2(1f, 1f);
            trackPip.rectTransform.pivot = new Vector2(1f, 1f);
            trackPip.rectTransform.anchoredPosition = new Vector2(-14f, -12f);
            trackPip.rectTransform.sizeDelta = new Vector2(156f, 24f);
            var pipTxt = MakeTxt(trackPip.rectTransform, "Txt", bodyFont, 11.5f, AccentBone, TextAlignmentOptions.Center, FontStyles.Bold);
            pipTxt.textWrappingMode = TextWrappingModes.NoWrap;
            Label(pipTxt, "• ĐANG THEO DÕI", "• TRACKING");
            Stretch(pipTxt.rectTransform, 6f, 0f);

            var title = MakeTxt(fill.rectTransform, "Title", bodyFont, 20f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            title.enableAutoSizing = true;
            title.fontSizeMin = 15f;
            title.fontSizeMax = 20f;
            PinTop(title.rectTransform, 42f, 36f, 24f, 16f);

            var prog = MakeTxt(fill.rectTransform, "Prog", bodyFont, 14f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            PinBottom(prog.rectTransform, 14f, 24f, 24f, 16f);

            questCardViews.Add(new QuestCardView
            {
                QuestId = questIds[i],
                Fill = fill,
                Selection = selection,
                CategoryStripe = stripe,
                CategoryText = cat,
                TitleText = title,
                ProgressText = prog,
                TrackingPip = trackPip.gameObject
            });
        }

        // Right: Selected Quest Full Journal Detail
        var right = MakeUi("QuestDetailPanel", body);
        right.anchorMin = new Vector2(0.38f, 0f);
        right.anchorMax = new Vector2(1f, 1f);
        right.offsetMin = new Vector2(18f, 0f);
        right.offsetMax = Vector2.zero;

        var secDet = MakeTxt(right, "SecQuestDetail", bodyFont, 14f, Ash, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        secDet.characterSpacing = 1.5f;
        Label(secDet, "CHI TIẾT NHIỆM VỤ", "QUEST DETAILS");
        PinTop(secDet.rectTransform, 0f, 28f);

        var detailBox = MakeInkCard(right, "QuestDetailCard", TileBg, sliced: true);
        detailBox.rectTransform.anchorMin = Vector2.zero;
        detailBox.rectTransform.anchorMax = Vector2.one;
        detailBox.rectTransform.offsetMin = Vector2.zero;
        detailBox.rectTransform.offsetMax = new Vector2(0f, -38f);
        var dRt = detailBox.rectTransform;

        questDetailCatText = MakeTxt(dRt, "Cat", bodyFont, 13.5f, Vermilion, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        questDetailCatText.characterSpacing = 2f;
        PinTop(questDetailCatText.rectTransform, 20f, 22f, 28f, 320f);

        questDetailRegionText = MakeTxt(dRt, "Region", bodyFont, 13.5f, AccentBone, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        PinTop(questDetailRegionText.rectTransform, 20f, 22f, 320f, 28f);

        questDetailTitleText = MakeTxt(dRt, "Title", headerFont != null ? headerFont : bodyFont, 34f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        questDetailTitleText.enableAutoSizing = true;
        questDetailTitleText.fontSizeMin = 22f;
        questDetailTitleText.fontSizeMax = 34f;
        PinTop(questDetailTitleText.rectTransform, 46f, 44f, 28f, 28f);

        var div1 = MakeImg(dRt, "Div1", new Color(1f, 1f, 1f, 0.08f));
        PinTop(div1.rectTransform, 98f, 1f, 28f, 28f);

        questDetailSynopsisText = MakeTxt(dRt, "Synopsis", bodyFont, 16f, Soft, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        questDetailSynopsisText.lineSpacing = 5f;
        PinTop(questDetailSynopsisText.rectTransform, 114f, 108f, 28f, 28f);

        var stepHdr = MakeTxt(dRt, "SecSteps", bodyFont, 14f, AccentBone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        stepHdr.characterSpacing = 2f;
        Label(stepHdr, "CÁC BƯỚC THỰC HIỆN", "OBJECTIVES");
        PinTop(stepHdr.rectTransform, 234f, 24f, 28f, 28f);

        var stepsBox = MakeInkCard(dRt, "StepsBox", TileInset, sliced: true);
        PinTop(stepsBox.rectTransform, 264f, 266f, 28f, 28f);
        questDetailStepsText = MakeTxt(stepsBox.rectTransform, "Steps", bodyFont, 16f, Bone, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        questDetailStepsText.lineSpacing = 9f;
        Stretch(questDetailStepsText.rectTransform, 20f, 18f);

        var rewardHdr = MakeTxt(dRt, "SecReward", bodyFont, 14f, AccentBone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        rewardHdr.characterSpacing = 2f;
        Label(rewardHdr, "PHẦN THƯỞNG & GHI CHÚ", "REWARDS & NOTES");
        PinBottom(rewardHdr.rectTransform, 134f, 24f, 28f, 28f);

        questDetailRewardText = MakeTxt(dRt, "Rewards", bodyFont, 15.5f, Soft, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        questDetailRewardText.lineSpacing = 4f;
        PinBottom(questDetailRewardText.rectTransform, 92f, 40f, 28f, 28f);

        questTrackBorder = MakeInkCard(dRt, "BtnTrackQuest", Vermilion, sliced: true);
        PinBottom(questTrackBorder.rectTransform, 28f, 48f, 28f, 28f);
        questTrackBtn = questTrackBorder.gameObject.AddComponent<Button>();
        StyleButton(questTrackBtn, questTrackBorder);
        questTrackBtn.onClick.AddListener(TrackSelectedQuest);

        questTrackLabel = MakeTxt(questTrackBorder.rectTransform, "Label", bodyFont, 16.5f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        questTrackLabel.characterSpacing = 1.5f;
        Stretch(questTrackLabel.rectTransform);
    }

    public void SelectQuest(int index)
    {
        if (index < 0 || index >= questCardViews.Count) return;
        if (selectedQuestIndex != index) UIAudioHooks.Play(UISound.Hover);
        selectedQuestIndex = index;
        RefreshQuestsTab();
    }

    public void TrackSelectedQuest()
    {
        if (selectedQuestIndex < 0 || selectedQuestIndex >= questCardViews.Count) return;
        string questId = questCardViews[selectedQuestIndex].QuestId;
        ZenithProgressionState.SetTrackedQuest(questId);
        UIAudioHooks.Play(UISound.Confirm);
        RefreshQuestsTab();
    }

    private void RefreshQuestsTab()
    {
        if (questsTabRoot == null || questCardViews.Count == 0) return;

        selectedQuestIndex = Mathf.Clamp(selectedQuestIndex, 0, questCardViews.Count - 1);
        string activeScene = SceneManager.GetActiveScene().name ?? string.Empty;
        string trackedId = ZenithProgressionState.TrackedQuestId;

        bool spokenMaster = ZenithProgressionState.HasSpokenToMasterStory;
        bool equippedAny = PlayerInventoryService.EquippedCount > 0;
        bool openedAnyChest = PlayerInventoryService.OpenedChestCount > 0;
        bool bossDefeated = ZenithProgressionState.HasDefeatedLavaBoss;
        int mainDoneCount = (spokenMaster ? 1 : 0) + (equippedAny ? 1 : 0) + (openedAnyChest ? 1 : 0) + (bossDefeated ? 1 : 0);

        for (int i = 0; i < questCardViews.Count; i++)
        {
            var card = questCardViews[i];
            bool sel = i == selectedQuestIndex;
            bool tracked = string.Equals(card.QuestId, trackedId, StringComparison.OrdinalIgnoreCase);
            card.Fill.color = sel ? TileSelected : TileBg;
            card.Selection.enabled = sel;
            card.TrackingPip.SetActive(tracked);

            if (card.QuestId == ZenithProgressionState.QuestMainZenith)
            {
                card.CategoryText.text = Copy("CHÍNH TUYẾN", "MAIN QUEST");
                card.TitleText.text = Copy("Bí Ẩn Thiên Đỉnh", "The Zenith Mystery");
                card.ProgressText.text = Copy($"Tiến độ: {mainDoneCount}/4 dấu mốc", $"Progress: {mainDoneCount}/4 milestones");
            }
            else if (card.QuestId == ZenithProgressionState.QuestSideRelics)
            {
                int opened = Mathf.Min(4, PlayerInventoryService.OpenedChestCount);
                card.CategoryText.text = Copy("KHÁM PHÁ", "EXPLORATION");
                card.TitleText.text = Copy("Di Vật Sơn Trang", "Relics of the Valley");
                card.ProgressText.text = Copy($"Đã mở: {opened}/4 Rương cổ vật", $"Opened: {opened}/4 Relic Chests");
            }
            else
            {
                int learned = PlayerSkillService.LearnedCount;
                int total = Mathf.Max(6, PlayerSkillService.AllSkills.Count);
                card.CategoryText.text = Copy("VÕ ĐẠO", "MARTIAL PATH");
                card.TitleText.text = Copy("Lĩnh Hội Tuyệt Kỹ", "Master's Techniques");
                card.ProgressText.text = Copy($"Đã học: {learned}/{total} chiêu thức", $"Learned: {learned}/{total} techniques");
            }
        }

        string selId = questCardViews[selectedQuestIndex].QuestId;
        bool isTrackingSel = string.Equals(selId, trackedId, StringComparison.OrdinalIgnoreCase);
        string regionLabel = activeScene switch
        {
            "LavaBossArena" => Copy("Hỏa Ngục Đài", "The Crucible"),
            "ZenithUnity" => Copy("Luyện Võ Đường", "Training Dojo"),
            _ => Copy("Sơn Trang Tĩnh Mịch", "Mountain Sanctuary")
        };

        if (selId == ZenithProgressionState.QuestMainZenith)
        {
            questDetailCatText.text = Copy("NHIỆM VỤ CHÍNH TUYẾN", "MAIN STORY QUEST");
            questDetailCatText.color = Vermilion;
            questDetailRegionText.text = regionLabel;
            questDetailTitleText.text = Copy("BÍ ẨN THIÊN ĐỈNH", "THE ZENITH MYSTERY");
            questDetailSynopsisText.text = bossDefeated
                ? Copy("Nham Ma đã gục ngã. Trong tro tàn còn lại một mảnh Nhật Quỹ Đồng mang phong ấn cổ xưa.",
                       "The Magma Titan has fallen. A cracked bronze sundial bearing an ancient seal remains in the ashes.")
                : Copy(
                    "Mặt trời bất ngờ ngừng lặn giữa Thiên Đỉnh. Tán rừng cổ thụ còn che chở sơn trang, nhưng dưới lòng núi, mạch lửa đang thức tỉnh. Hãy tìm Sư Phụ tại Trà Thất để hỏi rõ căn nguyên và chuẩn bị hành trang.",
                    "The sun halted motionless at its zenith. Though the deep valley forest still grants shade, subterranean embers stir below. Seek Master SuFu at the teahouse to learn the truth and ready your stance.");

            var sb = new StringBuilder();
            sb.AppendLine(FormatQuestStep(spokenMaster, !spokenMaster,
                Copy("Tìm Sư Phụ tại Trà Thất để hỏi về dị tượng Thiên Đỉnh", "Speak with Master SuFu at the Mountain Teahouse")));
            sb.AppendLine(FormatQuestStep(equippedAny, spokenMaster && !equippedAny,
                Copy("Mở [Tab → Phụ Kiện] và trang bị Ngọc Bội Thanh Tâm", "Open [Tab → Relics] and attune the Jade Serenity Pendant")));
            sb.AppendLine(FormatQuestStep(openedAnyChest, spokenMaster && equippedAny && !openedAnyChest,
                Copy("Tìm và mở ít nhất 1 Rương Cổ Vật quanh sơn trang", "Discover and open at least 1 Ancient Relic Chest")));
            sb.AppendLine(FormatQuestStep(bossDefeated, spokenMaster && equippedAny && openedAnyChest && !bossDefeated,
                Copy("Tiến sâu qua làn sương tới Hỏa Ngục Đài và đánh bại Nham Ma", "Follow the mist to the Crucible Gate and defeat the Magma Titan")));
            questDetailStepsText.text = sb.ToString();

            questDetailRewardText.text = Copy(
                "Cuộn Trúc Thiên Đỉnh  ·  Ngọc Bội Thanh Tâm  ·  Mảnh Nhật Quỹ Đồng  ·  Hộ Uyển Hỏa Ấn",
                "Zenith Bamboo Scroll  ·  Jade Serenity Pendant  ·  Cracked Bronze Sundial  ·  Ember Seal Bracer");
        }
        else if (selId == ZenithProgressionState.QuestSideRelics)
        {
            int opened = Mathf.Min(4, PlayerInventoryService.OpenedChestCount);
            questDetailCatText.text = Copy("NHIỆM VỤ KHÁM PHÁ", "EXPLORATION QUEST");
            questDetailCatText.color = AccentBone;
            questDetailRegionText.text = regionLabel;
            questDetailTitleText.text = Copy("DI VẬT SƠN TRANG", "RELICS OF THE VALLEY");
            questDetailSynopsisText.text = Copy(
                "Khắp thung lũng rừng núi vẫn còn 4 rương cổ vật của tiền nhân để lại. Mỗi cổ vật mang một tuyệt kỹ hộ thân riêng và có thể mang về Sư Phụ để tôi luyện cấp cao hơn.",
                "Four ancient chests remain tucked across the mountain sanctuary. Each contains a unique martial relic that Master SuFu can temper to awaken latent passive arts.");

            var sb = new StringBuilder();
            sb.AppendLine(FormatQuestStep(opened >= 1, opened == 0,
                Copy("Mở Rương Cổ Vật đầu tiên trong sơn trang", "Open your first Ancient Relic Chest")));
            sb.AppendLine(FormatQuestStep(opened >= 4, opened >= 1 && opened < 4,
                Copy($"Thu thập đủ 4 Rương Cổ Vật trên đường rừng ({opened}/4)", $"Collect all 4 valley Relic Chests ({opened}/4)")));
            sb.Append(FormatQuestStep(PlayerInventoryService.EquippedCount >= 2, opened >= 4 && PlayerInventoryService.EquippedCount < 2,
                Copy("Đeo tối đa 2 Cổ Vật phù hợp phong cách chiến đấu của bạn", "Attune 2 Relics tailored to your fighting style")));
            questDetailStepsText.text = sb.ToString();

            questDetailRewardText.text = Copy(
                "Chuỗi Hạt Bạch Hổ  ·  Ấn Ký Vô Cực  ·  Nhẫn Lôi Đình  ·  Hồ Lô Thiết Mộc  ·  Đá Bậc I–III",
                "White Tiger Beads  ·  Void Step Sigil  ·  Thunderclap Ring  ·  Ironwood Gourd  ·  Upgrade Stones");
        }
        else
        {
            int learned = PlayerSkillService.LearnedCount;
            int total = Mathf.Max(6, PlayerSkillService.AllSkills.Count);
            questDetailCatText.text = Copy("NHIỆM VỤ VÕ ĐẠO", "MARTIAL MASTERY QUEST");
            questDetailCatText.color = AccentBone;
            questDetailRegionText.text = Copy("Trà Thất & Luyện Võ Đường", "Teahouse & Training Dojo");
            questDetailTitleText.text = Copy("LĨNH HỘI TUYỆT KỸ", "MASTER'S TECHNIQUES");
            questDetailSynopsisText.text = Copy(
                "Đôi tay trần chỉ thực sự sắc bén khi nhuần nhuyễn cả quyền cước lẫn nhịp phản đòn. Hãy tích lũy vàng qua rương và chiến đấu để lĩnh hội 6 môn võ từ Sư Phụ.",
                "Bare fists only reach their peak when strike cadence and deflection move as one. Earn Sun Gold from chests and combat to learn all 6 techniques from Master SuFu.");

            var sb = new StringBuilder();
            sb.AppendLine(FormatQuestStep(learned >= 1, learned == 0,
                Copy("Gặp Sư Phụ chọn [Học skill] và lĩnh hội chiêu thức đầu tiên", "Speak with Master SuFu and learn your first martial technique")));
            sb.AppendLine(FormatQuestStep(learned >= 3, learned >= 1 && learned < 3,
                Copy($"Mở khóa ít nhất 3 chiêu thức và gắn vào thanh phím Q–V ({learned}/3)", $"Unlock at least 3 techniques and slot them onto Q–V ({learned}/3)")));
            sb.Append(FormatQuestStep(learned >= total, learned >= 3 && learned < total,
                Copy($"Hoàn thành trọn bộ võ học trấn phái ({learned}/{total})", $"Master all sanctuary martial techniques ({learned}/{total})")));
            questDetailStepsText.text = sb.ToString();

            questDetailRewardText.text = Copy(
                "Nhất Thốn Kình  ·  Bán Nguyệt Cước  ·  Phá Sơn Quyền  ·  Cửu Dương Chân Khí",
                "Five-Inch Punch  ·  Crescent Kick  ·  Mountain-Breaker Fist  ·  Nine-Suns Blast");
        }

        questTrackBtn.interactable = !isTrackingSel;
        questTrackBorder.color = isTrackingSel ? new Color(0.16f, 0.24f, 0.19f, 0.95f) : Vermilion;
        questTrackLabel.color = isTrackingSel ? Jade : Bone;
        questTrackLabel.text = isTrackingSel
            ? Copy("ĐANG THEO DÕI TRÊN MÀN HÌNH", "CURRENTLY TRACKED ON HUD")
            : Copy("THEO DÕI NHIỆM VỤ NÀY  [Space]", "TRACK THIS QUEST  [Space]");
    }

    private static string FormatQuestStep(bool completed, bool active, string text)
    {
        if (completed) return $"<color=#66CC94>{Copy("[Xong]", "[Done]")}  {text}</color>";
        if (active) return $"<color={ZenithInkTheme.HexBone}><b>>  {text}</b></color>";
        return $"<color=#8A857B>-  {text}</color>";
    }

    // ---- Tiny UI builders ----
    private static string StatLabel(string vi) => GameSettingsService.Data?.languageCode != "en" ? vi : vi switch
    {
        "Sinh lực" => "Vitality", "Sát thương" => "Damage", "Tốc đánh" => "Attack speed",
        "Phá giáp" => "Guard break", "Bạo kích" => "Critical", "Tư thế tối đa" => "Max posture",
        "Hồi Tư Thế" => "Posture regen", "Kháng đòn" => "Mitigation", "Phản đòn Parry" => "Parry damage",
        "Giảm phá thế" => "Guard stability", _ => vi
    };

    private static string PassiveName(string name)
    {
        foreach (var entry in PlayerInventoryService.Accessories)
        {
            if (entry.passiveTitle == name) return RelicCopy(entry, "p1_title", name);
            if (entry.tier2Title == name) return RelicCopy(entry, "p2_title", name);
        }
        return name;
    }

    private static string SkillTier(SkillDefinitionSO skill) => Copy(skill.tierTag, skill.tierTag
        .Replace("Võ học", "Technique").Replace("Nhập Môn", "Initiate").Replace("Tinh Thông", "Adept")
        .Replace("Tuyệt Kỹ", "Master").Replace("Tuyệt Thế", "Legendary"));

    private static string SkillDescription(SkillDefinitionSO skill)
    {
        if (GameSettingsService.Data?.languageCode != "en") return skill.description;
        return skill.skillId switch
        {
            "five_inch_punch" => "A short-range strike that breaks guard, staggers and knocks back the target.",
            "crescent_kick" => $"{skill.HitCount} spinning strikes hit all enemies within {skill.aoeRadius:0.#}m.",
            "charge_fist" => $"Lunge with a heavy punch. Slows the enemy by {(1 - skill.tempoSlowMultiplier) * 100:0}% for {skill.tempoSlowDuration:0.#}s.",
            "jumping_uppercut" => $"Restore {skill.structureRestoreOnHit:0} posture on hit. Deals +{skill.avoidCounterBonusPct:0}% damage after Avoid or Parry.",
            "webster_side_kick" => $"Evade during startup ({skill.startupInvulnDuration:0.##}s), then lunge up to {skill.lungeRange:0.#}m with a heavy kick.",
            "super_blast" => $"Resist stagger while gathering qi, restoring {skill.structureRestoreOnCast:0} posture. Release {skill.HitCount} waves within {skill.aoeRadius:0.#}m.",
            _ => skill.description
        };
    }

    private static string SkillTraits(SkillDefinitionSO skill)
    {
        var traits = new List<string>();
        if (skill.piercesGuard) traits.Add(Copy("Xuyên thủ", "Pierces guard"));
        if (skill.grantsHyperArmor) traits.Add(Copy("Bá thể khi tụ chiêu", "Unstaggerable cast"));
        if (skill.startupInvulnDuration > 0) traits.Add(Copy("Né đòn khi khởi chiêu", "Invulnerable startup"));
        if (skill.HitCount > 1) traits.Add(Copy("Liên hoàn ", "") + skill.HitCount + Copy(" đòn", " hits"));
        return traits.Count > 0 ? string.Join("  ·  ", traits) : Copy("Hiệu quả", "Effect");
    }

    private static void StyleButton(Button button, Image target)
    {
        button.targetGraphic = target;
        button.transition = Selectable.Transition.ColorTint;
        var colors = button.colors;
        colors.normalColor = colors.selectedColor = Color.white;
        colors.highlightedColor = new Color(1.16f, 1.13f, 1.06f);
        colors.pressedColor = new Color(.82f, .79f, .74f);
        colors.disabledColor = new Color(.78f, .78f, .78f);
        colors.fadeDuration = .1f;
        button.colors = colors;
    }

    private static string Copy(string vi, string en) => GameSettingsService.Data?.languageCode == "en" ? en : vi;

    private void Label(TMP_Text text, string vi, string en)
    {
        localizedLabels.Add((text, vi, en));
        text.text = Copy(vi, en);
    }

    private static string RelicCopy(AccessoryUpgradeUI.AccessoryEntry entry, string suffix, string fallback)
    {
        return LocalizationService.TryGet("relic_" + entry.id + "_" + suffix, out var text) ? text : fallback;
    }

    private static RectTransform MakeUi(string name, RectTransform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private static Sprite cachedCornerSlashSprite;

    private static float TornEdgeNoise1D(float p, float seed)
    {
        float n1 = Mathf.PerlinNoise(p * 0.22f + seed, seed * 0.37f);
        float n2 = Mathf.PerlinNoise(p * 0.58f + seed * 1.9f, seed * 0.73f);
        float n3 = Mathf.PerlinNoise(p * 1.35f + seed * 3.1f, seed * 1.13f);
        return n1 * 0.50f + n2 * 0.32f + n3 * 0.18f;
    }

    private Image MakeInkCard(RectTransform parent, string name, Color color, bool sliced = true)
    {
        var img = MakeImg(parent, name, color, ZenithInkTheme.GetTornPaperCardSprite());
        img.type = Image.Type.Sliced;
        return img;
    }

    private static Sprite GetTopLeftCornerSlashSprite()
    {
        if (cachedCornerSlashSprite != null) return cachedCornerSlashSprite;
        const int sz = 48;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color32[sz * sz];

        for (int y = 0; y < sz; y++)
        {
            float leftTear = 1.0f + TornEdgeNoise1D(y, 17.5f) * 3.2f;
            for (int x = 0; x < sz; x++)
            {
                float topTear = 1.0f + TornEdgeNoise1D(x, 33.9f) * 3.2f;
                // Jagged torn diagonal from bottom-left (0, 0) to top-right (sz-1, sz-1)
                float diagNoise = (TornEdgeNoise1D(x + y, 71.3f) - 0.5f) * 5.2f;
                float dDiag = (y - x) + diagNoise;
                float dLeft = x - leftTear;
                float dTop = (sz - 1 - y) - topTear;

                float minDist = Mathf.Min(dDiag, Mathf.Min(dLeft, dTop));
                float alpha = Mathf.Clamp01((minDist + 0.7f) / 1.4f);

                float grain = Mathf.PerlinNoise(x * 0.22f + 2.1f, y * 0.22f + 6.7f);
                byte lum = (byte)Mathf.RoundToInt(Mathf.Lerp(232f, 255f, grain));
                byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                pixels[y * sz + x] = new Color32(lum, lum, lum, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        cachedCornerSlashSprite = Sprite.Create(tex, new Rect(0f, 0f, sz, sz), new Vector2(0f, 1f));
        cachedCornerSlashSprite.name = "ZenithTopLeftCornerSlash";
        return cachedCornerSlashSprite;
    }

    private static Image SelectionMark(RectTransform parent)
    {
        var mark = MakeImg(parent, "Selection", Vermilion, GetTopLeftCornerSlashSprite());
        mark.raycastTarget = false;
        mark.rectTransform.anchorMin = mark.rectTransform.anchorMax = new Vector2(0f, 1f);
        mark.rectTransform.pivot = new Vector2(0f, 1f);
        mark.rectTransform.anchoredPosition = new Vector2(2f, -2f);
        mark.rectTransform.sizeDelta = new Vector2(30f, 30f);
        mark.enabled = false;
        return mark;
    }

    private static Image MakeImg(RectTransform parent, string name, Color color, Sprite sprite = null)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        if (sprite != null) img.sprite = sprite;
        return img;
    }

    private static TextMeshProUGUI MakeTxt(RectTransform parent, string name, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        TMP_FontAsset resolved = font != null ? font : ZenithInkTheme.BodyFont;
        if (resolved != null) t.font = resolved;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = style;
        t.richText = true;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    private static void Stretch(RectTransform rt, float padX = 0f, float padY = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
    }

    private static void PinTop(RectTransform rt, float top, float height, float padL = 0f, float padR = 0f)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(padL, -(top + height));
        rt.offsetMax = new Vector2(-padR, -top);
    }

    private static void PinBottom(RectTransform rt, float bottom, float height, float padL = 0f, float padR = 0f)
    {
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.offsetMin = new Vector2(padL, bottom);
        rt.offsetMax = new Vector2(-padR, bottom + height);
    }
}
