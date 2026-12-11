using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Fullscreen Ink & Ember Inventory interface bound to PlayerController.IsInventoryOpen ([Tab]).
/// Features:
/// - Semi-transparent black borderless window with header tabs: "Hành Trang" and "Chiêu Thức"
///   (active tab highlighted with a vermilion ink-brush streak behind the label).
/// - Tab 0 ("Hành Trang"):
///   - Left: 4 quick-use consumables + Materials ("NGUYÊN LIỆU": Đá Bậc I/II/III + Tiền).
///   - Center: "KHO PHỤ KIỆN" 2x3 grid with inline "Đang đeo X/2 · Sở hữu Y/6" counter.
///   - Right: Selected accessory details, Equip/Unequip [Space], and live Character Stat Sheet.
/// - Tab 1 ("Chiêu Thức"):
///   - Left: Roster of Master NPC martial-arts skills with monochrome Sifu-style icons.
///   - Right: Selected skill breakdown + interactive 8-slot combat bar (Q, F, G, H, Z, X, C, V).
/// </summary>
public class InventoryPanelUI : MonoBehaviour
{
    public enum InventoryTab
    {
        Items = 0,
        Skills = 1
    }

    public static InventoryPanelUI Instance { get; private set; }
    public static bool IsVisible => Instance != null && Instance.isOpen;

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

    // Contained smoky Sekiro-style ink-wash Design Tokens (zero sharp wireframe borders)
    private static readonly Color InkBackdrop = new Color(0.008f, 0.008f, 0.012f, 0.32f);
    private static readonly Color PanelBg = new Color(0.026f, 0.026f, 0.031f, 0.90f);
    private static readonly Color TileBg = new Color(0.145f, 0.142f, 0.156f, 0.78f);
    private static readonly Color TileInset = new Color(0.078f, 0.076f, 0.088f, 0.84f);
    private static readonly Color TileSelected = new Color(0.245f, 0.235f, 0.258f, 0.90f);
    private static readonly Color TileLocked = new Color(0.088f, 0.086f, 0.098f, 0.64f);
    private static readonly Color SelectedGlow = new Color(0.95f, 0.90f, 0.82f, 0.24f);
    private static readonly Color EquippedGlow = new Color(0.898f, 0.663f, 0.235f, 0.22f);
    private static readonly Color Bone = new Color(0.950f, 0.928f, 0.885f, 1f);
    private static readonly Color Soft = new Color(0.76f, 0.73f, 0.69f, 1f);
    private static readonly Color Ash = new Color(0.56f, 0.54f, 0.50f, 1f);
    private static readonly Color Dim = new Color(0.38f, 0.36f, 0.34f, 0.9f);
    private static readonly Color Gold = new Color(0.898f, 0.663f, 0.235f, 1f);
    private static readonly Color Vermilion = new Color(0.878f, 0.227f, 0.141f, 1f);
    private static readonly Color TabBrushVermilion = new Color(0.840f, 0.190f, 0.130f, 0.90f);
    private static readonly Color Jade = new Color(0.400f, 0.800f, 0.580f, 1f);
    private static readonly Color Hair = new Color(1f, 1f, 1f, 0.11f);
    private static readonly Color InkDark = new Color(0.045f, 0.042f, 0.050f, 1f);

    private static readonly string[] DefaultSkillKeys = { "Q", "F", "G", "H", "Z", "X", "C", "V" };

    private Canvas rootCanvas;
    private CanvasGroup rootGroup;
    private bool isOpen;
    private InventoryTab activeTab = InventoryTab.Items;
    private int selectedAccessoryIndex;
    private int selectedSkillIndex;
    private PlayerController activePlayer;

    // Header & Tabs
    private Image tabItemsBrushStreak;
    private TMP_Text tabItemsLabel;
    private Image tabSkillsBrushStreak;
    private TMP_Text tabSkillsLabel;
    private TMP_Text closeHintText;

    // Tab Bodies
    private GameObject inventoryTabRoot;
    private GameObject skillsTabRoot;

    // Tab 0 — Left: Consumables & Materials
    private readonly List<TMP_Text> itemKeyTexts = new List<TMP_Text>();
    private readonly List<TMP_Text> itemTitleTexts = new List<TMP_Text>();
    private readonly List<TMP_Text> itemDescTexts = new List<TMP_Text>();
    private readonly List<TMP_Text> itemCountTexts = new List<TMP_Text>();
    private readonly List<Button> itemUseButtons = new List<Button>();
    private readonly List<Image> itemUseBtnFills = new List<Image>();
    private TMP_Text stone1Text;
    private TMP_Text stone2Text;
    private TMP_Text stone3Text;
    private TMP_Text goldText;

    // Tab 0 — Center: Accessories 2x3 grid + inline counter
    private TMP_Text equippedCounterText;
    private readonly List<Image> accBorders = new List<Image>();
    private readonly List<Image> accFills = new List<Image>();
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
        GameSettingsService.OnSettingsChanged += RefreshIfOpen;
    }

    private void OnDisable()
    {
        PlayerInventoryService.OnInventoryChanged -= RefreshIfOpen;
        PlayerSkillService.OnSkillsChanged -= RefreshIfOpen;
        GameSettingsService.OnSettingsChanged -= RefreshIfOpen;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (!isOpen) return;

        // Sync if player closed/destroyed externally
        if (activePlayer == null || !activePlayer.IsInventoryOpen || PauseMenuController.IsPaused ||
            MasterNpcDialogueUI.IsOpen || AccessoryUpgradeUI.IsOpen || MasterSkillLearnUI.IsOpen)
        {
            SetVisibleImmediate(false);
            return;
        }

        if (Keyboard.current == null) return;

        if (activeTab == InventoryTab.Items)
        {
            int count = PlayerInventoryService.Accessories.Count;
            if (count > 0)
            {
                if (Keyboard.current.leftArrowKey.wasPressedThisFrame)
                    SelectAccessory((selectedAccessoryIndex - 1 + count) % count);
                else if (Keyboard.current.rightArrowKey.wasPressedThisFrame)
                    SelectAccessory((selectedAccessoryIndex + 1) % count);
                else if (Keyboard.current.upArrowKey.wasPressedThisFrame)
                    SelectAccessory((selectedAccessoryIndex - 2 + count) % count);
                else if (Keyboard.current.downArrowKey.wasPressedThisFrame)
                    SelectAccessory((selectedAccessoryIndex + 2) % count);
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
    }

    public void SetOpen(PlayerController player, bool open)
    {
        activePlayer = player != null ? player : FindAnyObjectByType<PlayerController>();
        EnsureCanvas();
        if (open)
        {
            isOpen = true;
            if (feedbackText != null) feedbackText.text = string.Empty;
            if (skillFeedbackText != null) skillFeedbackText.text = string.Empty;
            rootCanvas.gameObject.SetActive(true);
            rootGroup.alpha = 1f;
            rootGroup.interactable = true;
            rootGroup.blocksRaycasts = true;
            UIAudioHooks.Play(UISound.Click);
            SelectTab(InventoryTab.Items, playAudio: false);
        }
        else
        {
            SetVisibleImmediate(false);
        }
    }

    public void SelectTab(int tabIndex)
    {
        SelectTab(tabIndex == (int)InventoryTab.Skills ? InventoryTab.Skills : InventoryTab.Items, playAudio: true);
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
        ApplyTabVisuals();
        RefreshAll();
    }

    private void ApplyTabVisuals()
    {
        bool itemsActive = activeTab == InventoryTab.Items;
        if (inventoryTabRoot != null) inventoryTabRoot.SetActive(itemsActive);
        if (skillsTabRoot != null) skillsTabRoot.SetActive(!itemsActive);

        if (tabItemsBrushStreak != null) tabItemsBrushStreak.gameObject.SetActive(itemsActive);
        if (tabSkillsBrushStreak != null) tabSkillsBrushStreak.gameObject.SetActive(!itemsActive);

        if (tabItemsLabel != null) tabItemsLabel.color = itemsActive ? Bone : Ash;
        if (tabSkillsLabel != null) tabSkillsLabel.color = !itemsActive ? Bone : Ash;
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
        bool ok = PlayerInventoryService.TryToggleEquipAccessory(entry.id, out string msg);
        UIAudioHooks.Play(ok ? UISound.Confirm : UISound.Error);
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
        if (closeHintText != null) closeHintText.text = $"[{invKey} / ESC]  ĐÓNG";

        ApplyTabVisuals();
        RefreshItemsTab();
        RefreshSkillsTab();
    }

    private void RefreshItemsTab()
    {
        if (goldText != null) goldText.text = $"{PlayerInventoryService.Gold:N0}";
        if (stone1Text != null) stone1Text.text = $"{PlayerInventoryService.StoneTier1}";
        if (stone2Text != null) stone2Text.text = $"{PlayerInventoryService.StoneTier2}";
        if (stone3Text != null) stone3Text.text = $"{PlayerInventoryService.StoneTier3}";

        if (equippedCounterText != null)
        {
            equippedCounterText.text =
                $"Đang đeo <color=#E5A93C><b>{PlayerInventoryService.EquippedCount}/{PlayerInventoryService.MaxEquippedAccessories}</b></color>" +
                $"  ·  Sở hữu <color=#66CC94><b>{PlayerInventoryService.OwnedAccessoryCount}/{PlayerInventoryService.Accessories.Count}</b></color>";
        }

        // Refresh 4 consumables
        for (int i = 0; i < PlayerInventoryService.ConsumableSlotCount && i < itemTitleTexts.Count; i++)
        {
            var slot = PlayerInventoryService.GetConsumable(i);
            string key = activePlayer != null
                ? activePlayer.GetBindingDisplay(slot.ActionName, (i + 1).ToString())
                : (i + 1).ToString();
            itemKeyTexts[i].text = key;
            itemTitleTexts[i].text = slot.DisplayName;
            itemDescTexts[i].text = slot.Description;
            itemCountTexts[i].text = $"{slot.Count}/{slot.MaxCount}";
            itemCountTexts[i].color = slot.Count > 0 ? Jade : Ash;

            bool canUse = slot.Count > 0 && activePlayer != null && !activePlayer.IsInBossArena;
            itemUseButtons[i].interactable = canUse;
            itemUseBtnFills[i].color = canUse ? Gold : new Color(0.16f, 0.16f, 0.18f, 0.85f);
        }

        // Refresh 6 accessories grid
        var list = PlayerInventoryService.Accessories;
        for (int i = 0; i < list.Count && i < accBorders.Count; i++)
        {
            var entry = list[i];
            bool selected = i == selectedAccessoryIndex;
            accBorders[i].color = Color.clear;
            accFills[i].color = selected ? TileSelected : (entry.isOwned ? TileBg : TileLocked);

            Sprite art = entry.artwork != null ? entry.artwork : entry.icon;
            bool hasArt = art != null;
            accArtImages[i].gameObject.SetActive(hasArt);
            accFallbackLetters[i].gameObject.SetActive(!hasArt);
            if (hasArt)
            {
                accArtImages[i].sprite = art;
                accArtImages[i].color = entry.isOwned ? Color.white : new Color(0.28f, 0.27f, 0.30f, 0.72f);
            }
            else
            {
                accFallbackLetters[i].text = entry.name.Length > 0 ? entry.name.Substring(0, 1) : "?";
                accFallbackLetters[i].color = entry.isOwned ? Gold : Dim;
            }

            accNameLabels[i].text = entry.name;
            accNameLabels[i].color = entry.isOwned ? Bone : Ash;
            accLevelLabels[i].text = entry.isOwned ? $"Lv.{entry.level}" : "KHÓA";
            accLevelLabels[i].color = !entry.isOwned ? Dim : (entry.level >= 6 ? Vermilion : Gold);
            accEquippedBadges[i].SetActive(entry.isOwned && entry.isEquipped);
            accLockedBadges[i].SetActive(!entry.isOwned);
        }

        // Refresh selected accessory detail
        if (selectedAccessoryIndex >= 0 && selectedAccessoryIndex < list.Count)
        {
            var cur = list[selectedAccessoryIndex];
            detailSlotText.text = cur.slotTag.ToUpperInvariant();
            detailNameText.text = cur.name;

            if (!cur.isOwned)
            {
                detailStatusText.text = "<color=#E03A24>CHƯA SỞ HỮU</color>  ·  Mở rương tại Võ Đường hoặc các Màn chơi để nhận";
            }
            else if (cur.isEquipped)
            {
                detailStatusText.text = $"<color=#E5A93C><b>[ĐANG TRANG BỊ]</b></color>  ·  Cấp {cur.level}/{cur.maxLevel}";
            }
            else
            {
                detailStatusText.text = $"<color=#66CC94>ĐÃ SỞ HỮU</color>  ·  Cấp {cur.level}/{cur.maxLevel}";
            }

            float v1 = cur.stat1Base + cur.level * cur.stat1PerLevel;
            float v2 = cur.stat2Base + cur.level * cur.stat2PerLevel;
            detailStatsText.text =
                $"<color=#8A857B>{cur.stat1Label}:</color> <color=#E5A93C><b>+{Fmt(v1)}{cur.stat1Suffix}</b></color>    <color=#5F5B54>·</color>    " +
                $"<color=#8A857B>{cur.stat2Label}:</color> <color=#E5A93C><b>+{Fmt(v2)}{cur.stat2Suffix}</b></color>";

            bool t1On = cur.isOwned && cur.level >= cur.passiveUnlockLevel;
            bool t2On = cur.isOwned && cur.level >= cur.tier2UnlockLevel;
            string t1Col = t1On ? "#E5A93C" : "#6B6760";
            string t2Col = t2On ? "#66CC94" : "#6B6760";
            string t1Tag = t1On ? "ĐÃ MỞ" : $"Cấp {cur.passiveUnlockLevel}";
            string t2Tag = t2On ? "ĐÃ MỞ" : $"Cấp {cur.tier2UnlockLevel}";

            detailPassivesText.text =
                $"<color={t1Col}><b>[{t1Tag}] {cur.passiveTitle}</b></color>\n<color=#C2BBB0>{cur.passiveNote}</color>\n\n" +
                $"<color={t2Col}><b>[{t2Tag}] {cur.tier2Title}</b></color>\n<color=#9E988E>{cur.tier2Note}</color>";

            if (!cur.isOwned)
            {
                equipButton.interactable = false;
                equipButtonBorder.color = TileInset;
                equipButtonFill.color = Color.clear;
                equipButtonLabel.color = Ash;
                equipButtonLabel.text = "CHƯA MỞ KHÓA";
            }
            else if (cur.isEquipped)
            {
                equipButton.interactable = true;
                equipButtonBorder.color = new Color(0.32f, 0.10f, 0.08f, 0.90f);
                equipButtonFill.color = Color.clear;
                equipButtonLabel.color = Bone;
                equipButtonLabel.text = "THÁO PHỤ KIỆN  [Space]";
            }
            else
            {
                bool full = PlayerInventoryService.EquippedCount >= PlayerInventoryService.MaxEquippedAccessories;
                equipButton.interactable = true;
                equipButtonBorder.color = full ? TileInset : Gold;
                equipButtonFill.color = Color.clear;
                equipButtonLabel.color = full ? Bone : InkDark;
                equipButtonLabel.text = full
                    ? $"ĐÃ ĐẦY ({PlayerInventoryService.EquippedCount}/{PlayerInventoryService.MaxEquippedAccessories}) — THÁO 1 MÓN"
                    : "ĐEO PHỤ KIỆN  [Space]";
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

            string StatRow(string label, string val, string bonus, bool boosted, string bonusHex = "#E5A93C")
            {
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
            rightSb.AppendLine(StatRow("Hồi Tư Thế", $"{Fmt(effRec)}/s", m.TigerTier1FasterRegenDelay ? "chờ -35%" : $"+{Fmt(m.StructureRecoveryBonusPct)}%", m.StructureRecoveryBonusPct > 0.01f || m.TigerTier1FasterRegenDelay, "#66CC94"));
            rightSb.AppendLine(StatRow("Kháng đòn", $"{Fmt(m.DamageMitigationPct)}%", m.SunResistancePct > 0.01f ? $"Nắng -{Fmt(m.SunResistancePct)}%" : string.Empty, m.DamageMitigationPct > 0.01f || m.SunResistancePct > 0.01f, "#66CC94"));
            rightSb.AppendLine(StatRow("Phản đòn Parry", $"+{Fmt(m.ParryPostureBonusPct)}%", m.EmberTier1ParryPosture ? "+12 TT" : string.Empty, m.ParryPostureBonusPct > 0.01f || m.EmberTier1ParryPosture));
            rightSb.Append(StatRow("Giảm phá thế", $"{Fmt(guardRedTotal)}%", avoidCounterTotal > 0.01f ? $"Né +{Fmt(avoidCounterTotal)}%" : string.Empty, guardRedTotal > 0.01f || avoidCounterTotal > 0.01f, "#66CC94"));
            totalStatsRightText.text = rightSb.ToString();

            if (activePassivesText != null)
            {
                var passives = m.GetActivePassiveNames();
                activePassivesText.text = passives.Count > 0
                    ? $"<color=#8A857B>Nội tại bật:</color>  <color=#E5A93C><b>{string.Join("  ·  ", passives)}</b></color>"
                    : "<color=#6B6760>Nội tại bật: Chưa có — chọn phụ kiện đã mở khóa và bấm <b>ĐEO</b> (tối đa 2)</color>";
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
                $"Đã lĩnh hội <color=#66CC94><b>{PlayerSkillService.LearnedCount}/{allSkills.Count}</b></color>";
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

            bool hasIcon = skill.icon != null;
            row.Icon.gameObject.SetActive(hasIcon);
            row.FallbackRoot.SetActive(!hasIcon);
            if (hasIcon)
            {
                row.Icon.sprite = skill.icon;
                row.Icon.color = learned ? Color.white : new Color(0.55f, 0.55f, 0.58f, 0.50f);
            }
            else
            {
                row.FallbackGlyph.text = string.IsNullOrEmpty(skill.displayName) ? "?" : skill.displayName.Substring(0, 1);
                row.FallbackGlyph.color = learned ? Bone : Dim;
            }

            row.NameText.text = skill.displayName;
            row.NameText.color = learned ? Bone : Ash;

            string subInfo = string.IsNullOrEmpty(skill.tierTag) ? "Võ học" : skill.tierTag;
            row.SubText.text = learned
                ? $"{subInfo}  ·  {skill.hpDamage:0} ST"
                : $"{subInfo}  ·  {skill.goldCost:N0} Vàng";
            row.SubText.color = learned ? Soft : Dim;

            if (equipped)
            {
                string key = GetSkillSlotKeyLabel(eqSlot);
                row.BadgeBg.color = new Color(Gold.r, Gold.g, Gold.b, 0.18f);
                row.BadgeText.color = Gold;
                row.BadgeText.text = $"[{key}]";
            }
            else if (learned)
            {
                row.BadgeBg.color = new Color(Jade.r, Jade.g, Jade.b, 0.16f);
                row.BadgeText.color = Jade;
                row.BadgeText.text = "ĐÃ HỌC";
            }
            else
            {
                row.BadgeBg.color = new Color(1f, 1f, 1f, 0.05f);
                row.BadgeText.color = Ash;
                row.BadgeText.text = "CHƯA HỌC";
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
                skillDetailIcon.color = learned ? Color.white : new Color(0.60f, 0.60f, 0.62f, 0.55f);
            }
            else
            {
                skillDetailFallbackGlyph.text = string.IsNullOrEmpty(curSkill.displayName) ? "?" : curSkill.displayName.Substring(0, 1);
            }

            skillDetailTierText.text = curSkill.tierTag.ToUpperInvariant();
            skillDetailNameText.text = curSkill.displayName;
            if (equipped)
            {
                skillDetailStatusText.text = $"ĐANG GẮN  ·  [{GetSkillSlotKeyLabel(eqSlot)}]";
                skillDetailStatusText.color = Gold;
            }
            else if (learned)
            {
                skillDetailStatusText.text = "ĐÃ LĨNH HỘI";
                skillDetailStatusText.color = Jade;
            }
            else
            {
                skillDetailStatusText.text = "CHƯA LĨNH HỘI";
                skillDetailStatusText.color = Vermilion;
            }

            string hitLabel = curSkill.HitCount > 1 ? $"{curSkill.hpDamage:0} ({curSkill.HitCount} hit)" : $"{curSkill.hpDamage:0}";
            skillStatDamageText.text = hitLabel;
            skillStatPostureText.text = $"{curSkill.postureDamage:0}";
            skillStatCooldownText.text = $"{curSkill.cooldown:0.#}s";
            skillStatRangeText.text = curSkill.aoeRadius > 0.1f ? $"AoE {curSkill.aoeRadius:0.#}m" : $"{curSkill.lungeRange:0.#}m";

            skillDetailEffectText.text = curSkill.effectSummary;
            skillDetailDescText.text = curSkill.description;

            if (!learned)
            {
                skillActionHintText.text = "Chưa lĩnh hội — đến gặp Sư phụ để học chiêu thức này.";
                skillActionHintText.color = Ash;
                skillQuickActionBtn.interactable = false;
                skillQuickActionBorder.color = TileInset;
                skillQuickActionFill.color = Color.clear;
                skillQuickActionLabel.color = Dim;
                skillQuickActionLabel.text = "CHƯA HỌC";
            }
            else if (equipped)
            {
                string key = GetSkillSlotKeyLabel(eqSlot);
                skillActionHintText.text = $"Đang gắn tại phím [{key}] — chọn ô khác bên dưới để đổi, hoặc tháo.";
                skillActionHintText.color = Soft;
                skillQuickActionBtn.interactable = true;
                skillQuickActionBorder.color = new Color(0.32f, 0.10f, 0.08f, 0.90f);
                skillQuickActionFill.color = Color.clear;
                skillQuickActionLabel.color = Bone;
                skillQuickActionLabel.text = $"THÁO [{key}]";
            }
            else
            {
                skillActionHintText.text = "Chọn một ô phím bên dưới để gắn, hoặc bấm nút gắn nhanh.";
                skillActionHintText.color = Jade;
                skillQuickActionBtn.interactable = true;
                skillQuickActionBorder.color = Gold;
                skillQuickActionFill.color = Color.clear;
                skillQuickActionLabel.color = InkDark;
                skillQuickActionLabel.text = "GẮN NHANH";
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
                view.EmptyText.color = Gold;
            }
            else
            {
                view.Icon.gameObject.SetActive(false);
                view.EmptyText.gameObject.SetActive(true);
                view.EmptyText.text = "+";
                view.EmptyText.fontSize = 24f;
                view.EmptyText.color = Dim;
            }

            view.NameText.text = hasSlotted ? slotted.displayName : "Trống";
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
            SetSkillFeedback("Chưa lĩnh hội chiêu thức này.", false);
            return;
        }

        int currentSlot = PlayerSkillService.GetEquippedSlotIndex(skill.skillId);
        if (currentSlot >= 0)
        {
            bool ok = PlayerSkillService.TryUnequipSlot(currentSlot, out string msg);
            UIAudioHooks.Play(ok ? UISound.Confirm : UISound.Error);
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
        UIAudioHooks.Play(equippedOk ? UISound.Confirm : UISound.Error);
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
                UIAudioHooks.Play(ok ? UISound.Confirm : UISound.Error);
                SetSkillFeedback(msg, ok);
            }
            else
            {
                bool ok = PlayerSkillService.TryEquipSkillToSlot(curSkill.skillId, slotIndex, out string msg);
                UIAudioHooks.Play(ok ? UISound.Confirm : UISound.Error);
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
        SetSkillFeedback("Cần lĩnh hội chiêu thức trước khi gắn vào ô phím.", false);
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

        // Light outer dim + vignette so giant black ink-brush swath silhouette pops clearly against scene
        var bg = MakeImg(cRt, "Backdrop", InkBackdrop);
        Stretch(bg.rectTransform);
        if (vignetteSprite != null)
        {
            var vig = MakeImg(cRt, "Vignette", new Color(0f, 0f, 0f, 0.22f), vignetteSprite);
            Stretch(vig.rectTransform);
            vig.raycastTarget = false;
        }

        // Giant sweeping sumi-e ink-brush swath background (non-rectangular art backdrop)
        var inkBg = MakeImg(cRt, "InkBrushBg", PanelBg, inkBrushBgSprite);
        inkBg.raycastTarget = false;
        inkBg.preserveAspect = false;
        Stretch(inkBg.rectTransform);

        // Borderless centered content container (no rectangular Image background)
        var winRt = MakeUi("WindowContent", cRt);
        winRt.anchorMin = winRt.anchorMax = winRt.pivot = new Vector2(0.5f, 0.5f);
        winRt.sizeDelta = new Vector2(1680f, 900f);

        BuildHeader(winRt);

        var tabItemsGo = new GameObject("TabBody_Items", typeof(RectTransform));
        tabItemsGo.transform.SetParent(winRt, false);
        inventoryTabRoot = tabItemsGo;
        var itemsRt = tabItemsGo.GetComponent<RectTransform>();
        itemsRt.anchorMin = Vector2.zero;
        itemsRt.anchorMax = Vector2.one;
        itemsRt.offsetMin = new Vector2(36f, 28f);
        itemsRt.offsetMax = new Vector2(-36f, -110f);
        BuildItemsBodyColumns(itemsRt);

        var tabSkillsGo = new GameObject("TabBody_Skills", typeof(RectTransform));
        tabSkillsGo.transform.SetParent(winRt, false);
        skillsTabRoot = tabSkillsGo;
        var skillsRt = tabSkillsGo.GetComponent<RectTransform>();
        skillsRt.anchorMin = Vector2.zero;
        skillsRt.anchorMax = Vector2.one;
        skillsRt.offsetMin = new Vector2(36f, 28f);
        skillsRt.offsetMax = new Vector2(-36f, -110f);
        BuildSkillsTabBody(skillsRt);

        ApplyTabVisuals();
    }

    private void BuildHeader(RectTransform parent)
    {
        var hdr = MakeUi("Header", parent);
        hdr.anchorMin = new Vector2(0f, 1f);
        hdr.anchorMax = new Vector2(1f, 1f);
        hdr.pivot = new Vector2(0.5f, 1f);
        hdr.anchoredPosition = Vector2.zero;
        hdr.sizeDelta = new Vector2(0f, 94f);

        // Two clickable tabs on top-left: "Hành Trang" and "Chiêu Thức"
        BuildHeaderTab(hdr, "TabItems", "Hành Trang", 36f, 248f, InventoryTab.Items, out tabItemsBrushStreak, out tabItemsLabel);
        BuildHeaderTab(hdr, "TabSkills", "Chiêu Thức", 298f, 248f, InventoryTab.Skills, out tabSkillsBrushStreak, out tabSkillsLabel);

        // Borderless smoky close button on top-right
        var closeFill = MakeInkCard(hdr, "BtnClose", TileBg, sliced: true);
        closeFill.rectTransform.anchorMin = closeFill.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        closeFill.rectTransform.pivot = new Vector2(1f, 0.5f);
        closeFill.rectTransform.anchoredPosition = new Vector2(-36f, 0f);
        closeFill.rectTransform.sizeDelta = new Vector2(142f, 40f);
        var closeBtn = closeFill.gameObject.AddComponent<Button>();
        closeBtn.onClick.AddListener(() => PlayerController.CloseActiveInventory());

        closeHintText = MakeTxt(closeFill.rectTransform, "Label", bodyFont, 14f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(closeHintText.rectTransform);

        // Subtle ink divider under header (no bright line)
        var div = MakeImg(hdr, "Divider", new Color(1f, 1f, 1f, 0.09f), brushDividerSprite);
        div.rectTransform.anchorMin = new Vector2(0f, 0f);
        div.rectTransform.anchorMax = new Vector2(1f, 0f);
        div.rectTransform.pivot = new Vector2(0.5f, 0f);
        div.rectTransform.anchoredPosition = Vector2.zero;
        div.rectTransform.sizeDelta = new Vector2(-72f, 1.5f);
    }

    private void BuildHeaderTab(
        RectTransform parent,
        string name,
        string label,
        float xPos,
        float width,
        InventoryTab tab,
        out Image brushStreak,
        out TMP_Text labelText)
    {
        var tabRt = MakeUi(name, parent);
        tabRt.anchorMin = new Vector2(0f, 0.5f);
        tabRt.anchorMax = new Vector2(0f, 0.5f);
        tabRt.pivot = new Vector2(0f, 0.5f);
        tabRt.anchoredPosition = new Vector2(xPos, 0f);
        tabRt.sizeDelta = new Vector2(width, 64f);

        var hitImg = tabRt.gameObject.AddComponent<Image>();
        hitImg.color = new Color(0f, 0f, 0f, 0f);
        var btn = tabRt.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => SelectTab(tab));

        // 1. Red brush streak strictly behind the label
        brushStreak = MakeImg(tabRt, "RedBrushStreak", TabBrushVermilion, brushHoverSprite);
        brushStreak.raycastTarget = false;
        brushStreak.preserveAspect = false;
        brushStreak.rectTransform.anchorMin = brushStreak.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        brushStreak.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        brushStreak.rectTransform.anchoredPosition = new Vector2(0f, -2f);
        brushStreak.rectTransform.sizeDelta = new Vector2(width + 12f, 46f);

        // 2. Title-case text rendered on top of the red streak (use bodyFont to ensure full Vietnamese diacritics)
        TMP_FontAsset tabFont = bodyFont != null ? bodyFont : headerFont;
        labelText = MakeTxt(tabRt, "Label", tabFont, 32f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        labelText.raycastTarget = false;
        labelText.characterSpacing = 1.5f;
        labelText.text = label;
        Stretch(labelText.rectTransform);
    }

    // =====================================================================
    // Tab 0: Hành Trang
    // =====================================================================

    private void BuildItemsBodyColumns(RectTransform body)
    {
        // Left column: Consumables + Materials (x: 0..0.285)
        var left = MakeUi("LeftConsumables", body);
        left.anchorMin = new Vector2(0f, 0f);
        left.anchorMax = new Vector2(0.285f, 1f);
        left.offsetMin = Vector2.zero;
        left.offsetMax = new Vector2(-18f, 0f);
        BuildConsumablesAndMaterialsColumn(left);

        // Center column: Accessories 2x3 grid (x: 0.285..0.605)
        var center = MakeUi("CenterAccessories", body);
        center.anchorMin = new Vector2(0.285f, 0f);
        center.anchorMax = new Vector2(0.605f, 1f);
        center.offsetMin = new Vector2(14f, 0f);
        center.offsetMax = new Vector2(-14f, 0f);
        BuildAccessoriesGrid(center);

        // Right column: Detail + Equip + Total stats (x: 0.605..1.0)
        var right = MakeUi("RightDetail", body);
        right.anchorMin = new Vector2(0.605f, 0f);
        right.anchorMax = new Vector2(1f, 1f);
        right.offsetMin = new Vector2(18f, 0f);
        right.offsetMax = Vector2.zero;
        BuildDetailColumn(right);
    }

    private void BuildConsumablesAndMaterialsColumn(RectTransform parent)
    {
        var secTitle = MakeTxt(parent, "SecItems", bodyFont, 16f, Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        secTitle.characterSpacing = 3f;
        secTitle.text = "VẬT PHẨM DÙNG NHANH";
        PinTop(secTitle.rectTransform, 0f, 28f);

        itemKeyTexts.Clear();
        itemTitleTexts.Clear();
        itemDescTexts.Clear();
        itemCountTexts.Clear();
        itemUseButtons.Clear();
        itemUseBtnFills.Clear();

        for (int i = 0; i < PlayerInventoryService.ConsumableSlotCount; i++)
        {
            int slotIdx = i;
            var cardFill = MakeInkCard(parent, $"ItemCard_{i}", TileBg, sliced: true);
            PinTop(cardFill.rectTransform, 38f + i * 114f, 102f);

            var iconBg = MakeInkCard(cardFill.rectTransform, "IconWell", TileInset, sliced: false);
            iconBg.rectTransform.anchorMin = iconBg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            iconBg.rectTransform.pivot = new Vector2(0f, 0.5f);
            iconBg.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            iconBg.rectTransform.sizeDelta = new Vector2(68f, 68f);

            var iconInner = MakeUi("Graphic", iconBg.rectTransform);
            Stretch(iconInner, 7f, 7f);
            ItemIconRenderer.BuildConsumableIcon(iconInner, slotIdx);

            var kc = MakeInkCard(iconBg.rectTransform, "Keycap", new Color(0.03f, 0.03f, 0.04f, 0.90f), sliced: false);
            kc.rectTransform.anchorMin = kc.rectTransform.anchorMax = new Vector2(0f, 1f);
            kc.rectTransform.pivot = new Vector2(0f, 1f);
            kc.rectTransform.sizeDelta = new Vector2(22f, 20f);

            var kt = MakeTxt(kc.rectTransform, "Key", bodyFont, 12f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(kt.rectTransform);
            itemKeyTexts.Add(kt);

            var nm = MakeTxt(cardFill.rectTransform, "Name", bodyFont, 18f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            nm.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            nm.rectTransform.anchorMax = new Vector2(1f, 1f);
            nm.rectTransform.offsetMin = new Vector2(92f, 0f);
            nm.rectTransform.offsetMax = new Vector2(-102f, -6f);
            itemTitleTexts.Add(nm);

            var ds = MakeTxt(cardFill.rectTransform, "Desc", bodyFont, 13.5f, Soft, TextAlignmentOptions.TopLeft, FontStyles.Normal);
            ds.rectTransform.anchorMin = new Vector2(0f, 0f);
            ds.rectTransform.anchorMax = new Vector2(1f, 0.52f);
            ds.rectTransform.offsetMin = new Vector2(92f, 6f);
            ds.rectTransform.offsetMax = new Vector2(-102f, 0f);
            itemDescTexts.Add(ds);

            var cnt = MakeTxt(cardFill.rectTransform, "Count", bodyFont, 16f, Jade, TextAlignmentOptions.Center, FontStyles.Bold);
            cnt.rectTransform.anchorMin = new Vector2(1f, 0.56f);
            cnt.rectTransform.anchorMax = new Vector2(1f, 1f);
            cnt.rectTransform.pivot = new Vector2(1f, 0.5f);
            cnt.rectTransform.anchoredPosition = new Vector2(-12f, -4f);
            cnt.rectTransform.sizeDelta = new Vector2(82f, 0f);
            itemCountTexts.Add(cnt);

            var uFill = MakeInkCard(cardFill.rectTransform, "BtnUse", Gold, sliced: true);
            uFill.rectTransform.anchorMin = new Vector2(1f, 0f);
            uFill.rectTransform.anchorMax = new Vector2(1f, 0f);
            uFill.rectTransform.pivot = new Vector2(1f, 0f);
            uFill.rectTransform.anchoredPosition = new Vector2(-12f, 12f);
            uFill.rectTransform.sizeDelta = new Vector2(82f, 34f);
            var uBtn = uFill.gameObject.AddComponent<Button>();
            uBtn.onClick.AddListener(() =>
            {
                if (activePlayer != null && activePlayer.UseItemFromInventory(slotIdx))
                {
                    UIAudioHooks.Play(UISound.Confirm);
                    RefreshAll();
                }
            });
            var uTxt = MakeTxt(uFill.rectTransform, "Txt", bodyFont, 14f, InkDark, TextAlignmentOptions.Center, FontStyles.Bold);
            uTxt.text = "DÙNG";
            Stretch(uTxt.rectTransform);
            itemUseButtons.Add(uBtn);
            itemUseBtnFills.Add(uFill);
        }

        // Bottom: NGUYÊN LIỆU (Đá Bậc I, II, III + Tiền)
        var matTitle = MakeTxt(parent, "SecMaterials", bodyFont, 15f, Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        matTitle.characterSpacing = 2.5f;
        matTitle.text = "NGUYÊN LIỆU";
        PinTop(matTitle.rectTransform, 514f, 26f);

        var matBox = MakeInkCard(parent, "MaterialsBox", TileBg, sliced: true);
        matBox.rectTransform.anchorMin = new Vector2(0f, 0f);
        matBox.rectTransform.anchorMax = new Vector2(1f, 1f);
        matBox.rectTransform.offsetMin = Vector2.zero;
        matBox.rectTransform.offsetMax = new Vector2(0f, -546f);

        stone1Text = BuildMaterialTile(matBox.rectTransform, "MatStone1", 0, 0, "Đá Bậc I", Bone, rt => ItemIconRenderer.BuildStoneIcon(rt, 1));
        stone2Text = BuildMaterialTile(matBox.rectTransform, "MatStone2", 1, 0, "Đá Bậc II", Vermilion, rt => ItemIconRenderer.BuildStoneIcon(rt, 2));
        stone3Text = BuildMaterialTile(matBox.rectTransform, "MatStone3", 0, 1, "Đá Bậc III", Gold, rt => ItemIconRenderer.BuildStoneIcon(rt, 3));
        goldText = BuildMaterialTile(matBox.rectTransform, "MatGold", 1, 1, "Tiền", Gold, rt => ItemIconRenderer.BuildGoldIcon(rt, sunCoinSprite));
    }

    private TMP_Text BuildMaterialTile(
        RectTransform parent,
        string name,
        int col,
        int row,
        string label,
        Color valueColor,
        Action<RectTransform> buildIcon)
    {
        var fill = MakeInkCard(parent, name, TileInset, sliced: true);
        float xMin = col == 0 ? 0f : 0.5f;
        float xMax = col == 0 ? 0.5f : 1f;
        float yMin = row == 0 ? 0.5f : 0f;
        float yMax = row == 0 ? 1f : 0.5f;

        fill.rectTransform.anchorMin = new Vector2(xMin, yMin);
        fill.rectTransform.anchorMax = new Vector2(xMax, yMax);
        fill.rectTransform.offsetMin = new Vector2(col == 0 ? 12f : 6f, row == 1 ? 12f : 6f);
        fill.rectTransform.offsetMax = new Vector2(col == 0 ? -6f : -12f, row == 0 ? -12f : -6f);

        var iconBg = MakeInkCard(fill.rectTransform, "IconWell", new Color(0.035f, 0.035f, 0.044f, 0.90f), sliced: false);
        iconBg.rectTransform.anchorMin = iconBg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        iconBg.rectTransform.pivot = new Vector2(0f, 0.5f);
        iconBg.rectTransform.anchoredPosition = new Vector2(10f, 0f);
        iconBg.rectTransform.sizeDelta = new Vector2(44f, 44f);

        var iconInner = MakeUi("Graphic", iconBg.rectTransform);
        Stretch(iconInner, 4f, 4f);
        buildIcon?.Invoke(iconInner);

        var lbl = MakeTxt(fill.rectTransform, "Label", bodyFont, 13f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        lbl.rectTransform.anchorMin = new Vector2(0f, 0.52f);
        lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
        lbl.rectTransform.offsetMin = new Vector2(64f, 0f);
        lbl.rectTransform.offsetMax = new Vector2(-8f, -6f);
        lbl.text = label;

        var val = MakeTxt(fill.rectTransform, "Value", bodyFont, 21f, valueColor, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        val.rectTransform.anchorMin = new Vector2(0f, 0f);
        val.rectTransform.anchorMax = new Vector2(1f, 0.54f);
        val.rectTransform.offsetMin = new Vector2(64f, 6f);
        val.rectTransform.offsetMax = new Vector2(-8f, 0f);
        val.enableAutoSizing = true;
        val.fontSizeMin = 14f;
        val.fontSizeMax = 21f;
        return val;
    }

    private void BuildAccessoriesGrid(RectTransform parent)
    {
        var hdrRow = MakeUi("AccHeaderRow", parent);
        PinTop(hdrRow, 0f, 28f);

        var secTitle = MakeTxt(hdrRow, "SecAcc", bodyFont, 16f, Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        secTitle.characterSpacing = 3f;
        secTitle.text = "KHO PHỤ KIỆN";
        secTitle.rectTransform.anchorMin = new Vector2(0f, 0f);
        secTitle.rectTransform.anchorMax = new Vector2(0.45f, 1f);
        secTitle.rectTransform.offsetMin = Vector2.zero;
        secTitle.rectTransform.offsetMax = Vector2.zero;

        equippedCounterText = MakeTxt(hdrRow, "EquippedCounter", bodyFont, 14f, Soft, TextAlignmentOptions.MidlineRight, FontStyles.Normal);
        equippedCounterText.rectTransform.anchorMin = new Vector2(0.42f, 0f);
        equippedCounterText.rectTransform.anchorMax = new Vector2(1f, 1f);
        equippedCounterText.rectTransform.offsetMin = Vector2.zero;
        equippedCounterText.rectTransform.offsetMax = Vector2.zero;
        equippedCounterText.enableAutoSizing = true;
        equippedCounterText.fontSizeMin = 11f;
        equippedCounterText.fontSizeMax = 14f;

        var gridGo = new GameObject("AccessoryGrid", typeof(RectTransform), typeof(GridLayoutGroup));
        gridGo.transform.SetParent(parent, false);
        var gRt = gridGo.GetComponent<RectTransform>();
        gRt.anchorMin = new Vector2(0f, 0f);
        gRt.anchorMax = new Vector2(1f, 1f);
        gRt.offsetMin = new Vector2(0f, 0f);
        gRt.offsetMax = new Vector2(0f, -38f);

        var grid = gridGo.GetComponent<GridLayoutGroup>();
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;
        int accCount = Mathf.Max(8, PlayerInventoryService.Accessories.Count);
        grid.cellSize = accCount > 6 ? new Vector2(236f, 166f) : new Vector2(236f, 224f);
        grid.spacing = accCount > 6 ? new Vector2(14f, 12f) : new Vector2(16f, 16f);
        grid.childAlignment = TextAnchor.UpperCenter;

        accBorders.Clear();
        accFills.Clear();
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
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => SelectAccessory(idx));

            var fill = MakeInkCard(border.rectTransform, "Fill", TileBg, sliced: false);
            Stretch(fill.rectTransform);

            var art = MakeImg(fill.rectTransform, "Art", Color.white);
            art.preserveAspect = true;
            art.rectTransform.anchorMin = new Vector2(0.15f, 0.27f);
            art.rectTransform.anchorMax = new Vector2(0.85f, 0.88f);
            art.rectTransform.offsetMin = Vector2.zero;
            art.rectTransform.offsetMax = Vector2.zero;

            var letter = MakeTxt(fill.rectTransform, "Letter", headerFont != null ? headerFont : bodyFont, 62f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            letter.rectTransform.anchorMin = new Vector2(0f, 0.28f);
            letter.rectTransform.anchorMax = new Vector2(1f, 0.90f);
            letter.rectTransform.offsetMin = Vector2.zero;
            letter.rectTransform.offsetMax = Vector2.zero;

            var lv = MakeTxt(fill.rectTransform, "Level", bodyFont, 14f, Gold, TextAlignmentOptions.TopRight, FontStyles.Bold);
            lv.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            lv.rectTransform.anchorMax = new Vector2(1f, 1f);
            lv.rectTransform.pivot = new Vector2(1f, 1f);
            lv.rectTransform.anchoredPosition = new Vector2(-10f, -8f);
            lv.rectTransform.sizeDelta = new Vector2(70f, 24f);

            var eqBadge = MakeImg(fill.rectTransform, "EquippedBadge", Gold);
            eqBadge.rectTransform.anchorMin = new Vector2(0f, 1f);
            eqBadge.rectTransform.anchorMax = new Vector2(0f, 1f);
            eqBadge.rectTransform.pivot = new Vector2(0f, 1f);
            eqBadge.rectTransform.anchoredPosition = new Vector2(8f, -8f);
            eqBadge.rectTransform.sizeDelta = new Vector2(88f, 24f);
            var eqTxt = MakeTxt(eqBadge.rectTransform, "T", bodyFont, 12f, InkDark, TextAlignmentOptions.Center, FontStyles.Bold);
            eqTxt.text = "ĐANG ĐEO";
            Stretch(eqTxt.rectTransform);

            var lkBadge = MakeInkCard(fill.rectTransform, "LockedBadge", new Color(0.03f, 0.03f, 0.04f, 0.82f), sliced: true);
            lkBadge.rectTransform.anchorMin = new Vector2(0.12f, 0.45f);
            lkBadge.rectTransform.anchorMax = new Vector2(0.88f, 0.63f);
            lkBadge.rectTransform.offsetMin = Vector2.zero;
            lkBadge.rectTransform.offsetMax = Vector2.zero;
            var lkTxt = MakeTxt(lkBadge.rectTransform, "T", bodyFont, 13f, Vermilion, TextAlignmentOptions.Center, FontStyles.Bold);
            lkTxt.text = "CHƯA MỞ KHÓA";
            Stretch(lkTxt.rectTransform);

            var nm = MakeTxt(fill.rectTransform, "Name", bodyFont, 14f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
            nm.rectTransform.anchorMin = new Vector2(0f, 0f);
            nm.rectTransform.anchorMax = new Vector2(1f, 0.25f);
            nm.rectTransform.offsetMin = new Vector2(8f, 4f);
            nm.rectTransform.offsetMax = new Vector2(-8f, -2f);
            nm.enableAutoSizing = true;
            nm.fontSizeMin = 11f;
            nm.fontSizeMax = 14f;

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

    private void BuildDetailColumn(RectTransform parent)
    {
        var secTitle = MakeTxt(parent, "SecDetail", bodyFont, 16f, Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        secTitle.characterSpacing = 3f;
        secTitle.text = "CHI TIẾT PHỤ KIỆN";
        PinTop(secTitle.rectTransform, 0f, 28f);

        var detailBox = MakeInkCard(parent, "DetailCard", TileBg, sliced: true);
        PinTop(detailBox.rectTransform, 38f, 446f);
        var dRt = detailBox.rectTransform;

        detailSlotText = MakeTxt(dRt, "SlotTag", bodyFont, 13.5f, Ash, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        detailSlotText.characterSpacing = 2.5f;
        PinTop(detailSlotText.rectTransform, 14f, 20f, 22f, 22f);

        detailNameText = MakeTxt(dRt, "Name", headerFont != null ? headerFont : bodyFont, 32f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        detailNameText.enableAutoSizing = true;
        detailNameText.fontSizeMin = 22f;
        detailNameText.fontSizeMax = 32f;
        PinTop(detailNameText.rectTransform, 36f, 40f, 22f, 22f);

        detailStatusText = MakeTxt(dRt, "Status", bodyFont, 14.5f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        PinTop(detailStatusText.rectTransform, 78f, 22f, 22f, 22f);

        var line1 = MakeImg(dRt, "L1", new Color(1f, 1f, 1f, 0.06f));
        PinTop(line1.rectTransform, 108f, 1f, 22f, 22f);

        detailStatsText = MakeTxt(dRt, "DualStats", bodyFont, 17f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        PinTop(detailStatsText.rectTransform, 116f, 32f, 22f, 22f);

        var line2 = MakeImg(dRt, "L2", new Color(1f, 1f, 1f, 0.06f));
        PinTop(line2.rectTransform, 154f, 1f, 22f, 22f);

        detailPassivesText = MakeTxt(dRt, "Passives", bodyFont, 15f, Soft, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        detailPassivesText.lineSpacing = 5f;
        PinTop(detailPassivesText.rectTransform, 166f, 168f, 22f, 22f);

        feedbackText = MakeTxt(dRt, "Feedback", bodyFont, 13.5f, Jade, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        PinBottom(feedbackText.rectTransform, 86f, 20f, 22f, 22f);

        equipButtonBorder = MakeInkCard(dRt, "BtnEquip", Gold, sliced: true);
        PinBottom(equipButtonBorder.rectTransform, 34f, 46f, 22f, 22f);
        equipButton = equipButtonBorder.gameObject.AddComponent<Button>();
        equipButton.onClick.AddListener(() => TryToggleEquipSelected());

        equipButtonFill = MakeImg(equipButtonBorder.rectTransform, "Fill", Color.clear);
        equipButtonFill.raycastTarget = false;
        Stretch(equipButtonFill.rectTransform);

        equipButtonLabel = MakeTxt(equipButtonBorder.rectTransform, "Label", bodyFont, 17f, InkDark, TextAlignmentOptions.Center, FontStyles.Bold);
        equipButtonLabel.characterSpacing = 1.5f;
        Stretch(equipButtonLabel.rectTransform);

        var sufuHint = MakeTxt(dRt, "SufuHint", bodyFont, 12.5f, Ash, TextAlignmentOptions.Center, FontStyles.Italic);
        sufuHint.text = "Đến gặp Sư phụ để cường hóa cấp & mở khóa nội tại Tầng 1 / Tầng 2";
        PinBottom(sufuHint.rectTransform, 8f, 18f, 22f, 22f);

        // Always-visible 2-column Character Stat Sheet (borderless smoky ink card)
        var totTitle = MakeTxt(parent, "TotTitle", bodyFont, 15f, Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        totTitle.characterSpacing = 2.5f;
        totTitle.text = "CHỈ SỐ NHÂN VẬT  (GỐC + PHỤ KIỆN)";
        PinTop(totTitle.rectTransform, 498f, 26f);

        var totBox = MakeInkCard(parent, "TotalStatsBox", TileBg, sliced: true);
        totBox.rectTransform.anchorMin = new Vector2(0f, 0f);
        totBox.rectTransform.anchorMax = new Vector2(1f, 1f);
        totBox.rectTransform.offsetMin = Vector2.zero;
        totBox.rectTransform.offsetMax = new Vector2(0f, -528f);

        totalStatsLeftText = MakeTxt(totBox.rectTransform, "StatsLeft", bodyFont, 14.5f, Bone, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        totalStatsLeftText.lineSpacing = 12f;
        totalStatsLeftText.rectTransform.anchorMin = new Vector2(0f, 0f);
        totalStatsLeftText.rectTransform.anchorMax = new Vector2(0.49f, 1f);
        totalStatsLeftText.rectTransform.offsetMin = new Vector2(18f, 44f);
        totalStatsLeftText.rectTransform.offsetMax = new Vector2(-6f, -14f);

        var midDiv = MakeImg(totBox.rectTransform, "MidDiv", new Color(1f, 1f, 1f, 0.06f));
        midDiv.rectTransform.anchorMin = new Vector2(0.495f, 0f);
        midDiv.rectTransform.anchorMax = new Vector2(0.495f, 1f);
        midDiv.rectTransform.sizeDelta = new Vector2(1f, 0f);
        midDiv.rectTransform.offsetMin = new Vector2(0f, 46f);
        midDiv.rectTransform.offsetMax = new Vector2(1f, -14f);

        totalStatsRightText = MakeTxt(totBox.rectTransform, "StatsRight", bodyFont, 14.5f, Bone, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        totalStatsRightText.lineSpacing = 12f;
        totalStatsRightText.rectTransform.anchorMin = new Vector2(0.51f, 0f);
        totalStatsRightText.rectTransform.anchorMax = new Vector2(1f, 1f);
        totalStatsRightText.rectTransform.offsetMin = new Vector2(8f, 44f);
        totalStatsRightText.rectTransform.offsetMax = new Vector2(-14f, -14f);

        var pLine = MakeImg(totBox.rectTransform, "PassiveDiv", new Color(1f, 1f, 1f, 0.06f));
        PinBottom(pLine.rectTransform, 38f, 1f, 16f, 16f);

        activePassivesText = MakeTxt(totBox.rectTransform, "ActivePassives", bodyFont, 13.5f, Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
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

        var rosterTitle = MakeTxt(rosterHdr, "SecRoster", bodyFont, 16f, Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        rosterTitle.characterSpacing = 2.5f;
        rosterTitle.text = "DANH SÁCH CHIÊU THỨC";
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
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => SelectSkill(idx));

            var fill = MakeInkCard(border.rectTransform, "Fill", TileBg, sliced: true);
            Stretch(fill.rectTransform);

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
            var fbGlyph = MakeTxt(fbRt, "Glyph", headerFont != null ? headerFont : bodyFont, 34f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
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
        var secTitle = MakeTxt(parent, "SecSkillDetail", bodyFont, 16f, Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        secTitle.characterSpacing = 2.5f;
        secTitle.text = "CHI TIẾT CHIÊU THỨC";
        PinTop(secTitle.rectTransform, 0f, 28f);

        var card = MakeInkCard(parent, "SkillDetailCard", TileBg, sliced: true);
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
        skillDetailFallbackGlyph = MakeTxt(fbRt, "Glyph", headerFont != null ? headerFont : bodyFont, 64f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(skillDetailFallbackGlyph.rectTransform);

        // Right-of-icon metadata
        skillDetailTierText = MakeTxt(cRt, "Tier", bodyFont, 13.5f, Ash, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        skillDetailTierText.characterSpacing = 2f;
        PinTop(skillDetailTierText.rectTransform, 20f, 22f, 194f, 190f);

        skillDetailStatusText = MakeTxt(cRt, "Status", bodyFont, 13.5f, Jade, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        PinTop(skillDetailStatusText.rectTransform, 20f, 22f, 194f, 22f);

        skillDetailNameText = MakeTxt(cRt, "Name", headerFont != null ? headerFont : bodyFont, 32f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        skillDetailNameText.enableAutoSizing = true;
        skillDetailNameText.fontSizeMin = 22f;
        skillDetailNameText.fontSizeMax = 32f;
        PinTop(skillDetailNameText.rectTransform, 44f, 40f, 194f, 22f);

        // 4 compact stat chips
        var statsRow = MakeUi("StatsRow", cRt);
        PinTop(statsRow, 94f, 62f, 194f, 22f);
        skillStatDamageText = BuildStatChip(statsRow, 0, "SÁT THƯƠNG", Bone);
        skillStatPostureText = BuildStatChip(statsRow, 1, "PHÁ THẾ", Gold);
        skillStatCooldownText = BuildStatChip(statsRow, 2, "HỒI CHIÊU", Soft);
        skillStatRangeText = BuildStatChip(statsRow, 3, "CỰ LY", Jade);

        var div1 = MakeImg(cRt, "Div1", new Color(1f, 1f, 1f, 0.06f));
        PinTop(div1.rectTransform, 188f, 1f, 22f, 22f);

        skillDetailEffectText = MakeTxt(cRt, "Effect", bodyFont, 15f, Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        PinTop(skillDetailEffectText.rectTransform, 198f, 26f, 22f, 22f);

        skillDetailDescText = MakeTxt(cRt, "Desc", bodyFont, 14.5f, Soft, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        skillDetailDescText.lineSpacing = 4f;
        PinTop(skillDetailDescText.rectTransform, 226f, 48f, 22f, 22f);

        // Bottom action bar inside detail card
        var div2 = MakeImg(cRt, "Div2", new Color(1f, 1f, 1f, 0.06f));
        PinBottom(div2.rectTransform, 58f, 1f, 22f, 22f);

        skillActionHintText = MakeTxt(cRt, "ActionHint", bodyFont, 14f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        PinBottom(skillActionHintText.rectTransform, 12f, 38f, 22f, 200f);

        skillQuickActionBorder = MakeInkCard(cRt, "QuickActionBtn", Gold, sliced: true);
        skillQuickActionBorder.rectTransform.anchorMin = skillQuickActionBorder.rectTransform.anchorMax = new Vector2(1f, 0f);
        skillQuickActionBorder.rectTransform.pivot = new Vector2(1f, 0f);
        skillQuickActionBorder.rectTransform.anchoredPosition = new Vector2(-22f, 12f);
        skillQuickActionBorder.rectTransform.sizeDelta = new Vector2(164f, 38f);
        skillQuickActionBtn = skillQuickActionBorder.gameObject.AddComponent<Button>();
        skillQuickActionBtn.onClick.AddListener(OnSkillQuickActionClicked);

        skillQuickActionFill = MakeImg(skillQuickActionBorder.rectTransform, "Fill", Color.clear);
        skillQuickActionFill.raycastTarget = false;
        Stretch(skillQuickActionFill.rectTransform);

        skillQuickActionLabel = MakeTxt(skillQuickActionBorder.rectTransform, "Label", bodyFont, 14.5f, InkDark, TextAlignmentOptions.Center, FontStyles.Bold);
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

        var l = MakeTxt(chip.rectTransform, "Lbl", bodyFont, 11f, Ash, TextAlignmentOptions.TopLeft, FontStyles.Bold);
        l.characterSpacing = 1f;
        l.text = label;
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

        var title = MakeTxt(hdr, "SecHotbar", bodyFont, 16f, Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        title.characterSpacing = 2.5f;
        title.text = "THANH CHIÊU THỨC CHIẾN ĐẤU  (8 Ô)";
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
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => OnSkillSlotClicked(slotIdx));

            var fill = MakeInkCard(slotBorder.rectTransform, "Fill", TileLocked, sliced: false);
            Stretch(fill.rectTransform);

            var keyBg = MakeInkCard(fill.rectTransform, "Keycap", new Color(0.03f, 0.03f, 0.04f, 0.90f), sliced: false);
            keyBg.rectTransform.anchorMin = keyBg.rectTransform.anchorMax = new Vector2(0f, 1f);
            keyBg.rectTransform.pivot = new Vector2(0f, 1f);
            keyBg.rectTransform.anchoredPosition = new Vector2(8f, -8f);
            keyBg.rectTransform.sizeDelta = new Vector2(28f, 24f);

            var keyTxt = MakeTxt(keyBg.rectTransform, "Key", bodyFont, 13f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(keyTxt.rectTransform);

            var activeBadge = MakeTxt(fill.rectTransform, "Active", bodyFont, 11f, Jade, TextAlignmentOptions.TopRight, FontStyles.Bold);
            activeBadge.text = "ĐANG CHỌN";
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
                KeyText = keyTxt,
                Icon = iconImg,
                EmptyText = emptyTxt,
                NameText = nmTxt,
                ActiveBadge = activeBadge
            });
        }
    }

    // ---- Tiny UI builders ----
    private static RectTransform MakeUi(string name, RectTransform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private Image MakeInkCard(RectTransform parent, string name, Color color, bool sliced = true)
    {
        var img = MakeImg(parent, name, color, inkCardSprite);
        if (inkCardSprite != null)
        {
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        }
        return img;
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
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = style;
        t.richText = true;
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
