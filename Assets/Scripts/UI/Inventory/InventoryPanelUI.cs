using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Fullscreen Ink & Ember Inventory interface bound to PlayerController.IsInventoryOpen ([Tab]).
/// Replaces the temporary IMGUI inventory modal in ShowcaseHUD.
/// Features:
/// - Header with Gold, Tier I/II/III upgrade stones, equipped count (X/2), and dynamic close hint.
/// - Left column: 4 interactive quick items (1-4, live count & Use buttons) + 8 Martial Arts Skills strip.
/// - Center column: 2x3 Accessory grid showing owned, locked (chest), equipped badge, and level pill.
/// - Right column: Selected accessory detail (dual stats + Tier 1/2 passives), Equip/Unequip (max 2),
///   and aggregated live combat stats + active passives summary.
/// </summary>
public class InventoryPanelUI : MonoBehaviour
{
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
    [SerializeField] private Sprite[] accessoryArtworks = new Sprite[6];

    // Ink & Ember Design Tokens
    private static readonly Color InkBackdrop = new Color(0.032f, 0.030f, 0.038f, 0.88f);
    private static readonly Color PanelBg = new Color(0.058f, 0.054f, 0.064f, 0.97f);
    private static readonly Color TileBg = new Color(0.095f, 0.090f, 0.102f, 0.95f);
    private static readonly Color TileSelected = new Color(0.165f, 0.155f, 0.172f, 0.98f);
    private static readonly Color TileLocked = new Color(0.068f, 0.065f, 0.072f, 0.90f);
    private static readonly Color Bone = new Color(0.937f, 0.914f, 0.867f, 1f);
    private static readonly Color Soft = new Color(0.76f, 0.73f, 0.69f, 1f);
    private static readonly Color Ash = new Color(0.54f, 0.52f, 0.48f, 1f);
    private static readonly Color Dim = new Color(0.38f, 0.36f, 0.34f, 0.9f);
    private static readonly Color Gold = new Color(0.898f, 0.663f, 0.235f, 1f);
    private static readonly Color Vermilion = new Color(0.878f, 0.227f, 0.141f, 1f);
    private static readonly Color Jade = new Color(0.400f, 0.800f, 0.580f, 1f);
    private static readonly Color Hair = new Color(1f, 1f, 1f, 0.11f);
    private static readonly Color InkDark = new Color(0.045f, 0.042f, 0.050f, 1f);

    private Canvas rootCanvas;
    private CanvasGroup rootGroup;
    private bool isOpen;
    private int selectedAccessoryIndex;
    private PlayerController activePlayer;

    // Header
    private TMP_Text goldText;
    private TMP_Text stone1Text;
    private TMP_Text stone2Text;
    private TMP_Text stone3Text;
    private TMP_Text equippedCounterText;
    private TMP_Text closeHintText;

    // Left: Consumables & Skills
    private readonly List<TMP_Text> itemKeyTexts = new List<TMP_Text>();
    private readonly List<TMP_Text> itemTitleTexts = new List<TMP_Text>();
    private readonly List<TMP_Text> itemDescTexts = new List<TMP_Text>();
    private readonly List<TMP_Text> itemCountTexts = new List<TMP_Text>();
    private readonly List<Button> itemUseButtons = new List<Button>();
    private readonly List<Image> itemUseBtnFills = new List<Image>();
    private TMP_Text skillsListText;

    // Center: Accessories 2x3 grid
    private readonly List<Image> accBorders = new List<Image>();
    private readonly List<Image> accFills = new List<Image>();
    private readonly List<Image> accArtImages = new List<Image>();
    private readonly List<TMP_Text> accFallbackLetters = new List<TMP_Text>();
    private readonly List<TMP_Text> accNameLabels = new List<TMP_Text>();
    private readonly List<TMP_Text> accLevelLabels = new List<TMP_Text>();
    private readonly List<GameObject> accEquippedBadges = new List<GameObject>();
    private readonly List<GameObject> accLockedBadges = new List<GameObject>();

    // Right: Detail & Total stats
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

    public int SelectedAccessoryIndex => selectedAccessoryIndex;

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
        Sprite[] artworks)
    {
        headerFont = header;
        bodyFont = body;
        panelBevelSprite = panelBevel;
        brushDividerSprite = brushDivider;
        vignetteSprite = vignette;
        sunCoinSprite = sunCoin;
        keycapSprite = keycap;
        if (artworks != null && artworks.Length > 0)
        {
            accessoryArtworks = artworks;
            PlayerInventoryService.RegisterAccessoryArtworks(artworks);
        }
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
        GameSettingsService.OnSettingsChanged += RefreshIfOpen;
    }

    private void OnDisable()
    {
        PlayerInventoryService.OnInventoryChanged -= RefreshIfOpen;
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
            MasterNpcDialogueUI.IsOpen || AccessoryUpgradeUI.IsOpen)
        {
            SetVisibleImmediate(false);
            return;
        }

        if (Keyboard.current != null)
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
    }

    public void SetOpen(PlayerController player, bool open)
    {
        activePlayer = player != null ? player : FindAnyObjectByType<PlayerController>();
        EnsureCanvas();
        if (open)
        {
            isOpen = true;
            if (feedbackText != null) feedbackText.text = string.Empty;
            rootCanvas.gameObject.SetActive(true);
            rootGroup.alpha = 1f;
            rootGroup.interactable = true;
            rootGroup.blocksRaycasts = true;
            UIAudioHooks.Play(UISound.Click);
            RefreshAll();
        }
        else
        {
            SetVisibleImmediate(false);
        }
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

        if (goldText != null) goldText.text = $"{PlayerInventoryService.Gold:N0}";
        if (stone1Text != null) stone1Text.text = $"Bậc I: <color=#EAE3D8><b>{PlayerInventoryService.StoneTier1}</b></color>";
        if (stone2Text != null) stone2Text.text = $"Bậc II: <color=#E03A24><b>{PlayerInventoryService.StoneTier2}</b></color>";
        if (stone3Text != null) stone3Text.text = $"Bậc III: <color=#E5A93C><b>{PlayerInventoryService.StoneTier3}</b></color>";
        if (equippedCounterText != null)
        {
            equippedCounterText.text = $"ĐANG ĐEO  <color=#E5A93C><b>{PlayerInventoryService.EquippedCount}/{PlayerInventoryService.MaxEquippedAccessories}</b></color>   ·   SỞ HỮU  <color=#66CC94><b>{PlayerInventoryService.OwnedAccessoryCount}/{PlayerInventoryService.Accessories.Count}</b></color>";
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

            bool canUse = slot.Count > 0 && activePlayer != null;
            itemUseButtons[i].interactable = canUse;
            itemUseBtnFills[i].color = canUse ? Gold : new Color(0.18f, 0.17f, 0.19f, 0.9f);
        }

        // Refresh 8 skills strip
        if (skillsListText != null)
        {
            var sb = new StringBuilder();
            if (activePlayer != null)
            {
                for (int i = 0; i < activePlayer.SkillCount; i++)
                {
                    var s = activePlayer.GetSkillSlot(i);
                    string k = activePlayer.GetBindingDisplay(s.ActionName, $"S{i + 1}");
                    sb.Append($"<color=#E5A93C><b>[{k}]</b></color> {s.DisplayName}");
                    sb.Append(i % 2 == 1 ? "\n" : "    ");
                }
            }
            skillsListText.text = sb.ToString().TrimEnd();
        }

        // Refresh 6 accessories grid
        var list = PlayerInventoryService.Accessories;
        for (int i = 0; i < list.Count && i < accBorders.Count; i++)
        {
            var entry = list[i];
            bool selected = i == selectedAccessoryIndex;
            accBorders[i].color = selected
                ? Bone
                : (entry.isEquipped ? Gold : (entry.isOwned ? new Color(1f, 1f, 1f, 0.18f) : new Color(1f, 1f, 1f, 0.07f)));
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

        // Refresh selected detail
        if (selectedAccessoryIndex >= 0 && selectedAccessoryIndex < list.Count)
        {
            var cur = list[selectedAccessoryIndex];
            detailSlotText.text = cur.slotTag.ToUpperInvariant();
            detailNameText.text = cur.name;

            if (!cur.isOwned)
            {
                detailStatusText.text = "<color=#E03A24>CHƯA SỞ HỮU</color>  ·  Mở rương trong sân tập để nhận";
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
                equipButtonBorder.color = new Color(1f, 1f, 1f, 0.12f);
                equipButtonFill.color = new Color(0.11f, 0.10f, 0.12f, 0.92f);
                equipButtonLabel.color = Ash;
                equipButtonLabel.text = "CHƯA MỞ KHÓA (MỞ RƯƠNG)";
            }
            else if (cur.isEquipped)
            {
                equipButton.interactable = true;
                equipButtonBorder.color = Vermilion;
                equipButtonFill.color = new Color(0.24f, 0.08f, 0.07f, 0.96f);
                equipButtonLabel.color = Bone;
                equipButtonLabel.text = "THÁO PHỤ KIỆN  [Space]";
            }
            else
            {
                bool full = PlayerInventoryService.EquippedCount >= PlayerInventoryService.MaxEquippedAccessories;
                equipButton.interactable = true;
                equipButtonBorder.color = full ? Ash : Gold;
                equipButtonFill.color = full ? new Color(0.14f, 0.13f, 0.15f, 0.96f) : Gold;
                equipButtonLabel.color = full ? Bone : InkDark;
                equipButtonLabel.text = full
                    ? $"ĐÃ ĐẦY ({PlayerInventoryService.EquippedCount}/{PlayerInventoryService.MaxEquippedAccessories}) — THÁO 1 MÓN"
                    : "ĐEO PHỤ KIỆN  [Space]";
            }
        }

        // Refresh always-visible 2-column live Character Stat Sheet (base + accessory bonuses)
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
            rightSb.AppendLine(StatRow("Kháng đòn", $"{Fmt(m.DamageMitigationPct)}%", string.Empty, m.DamageMitigationPct > 0.01f, "#66CC94"));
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

    private static string Fmt(float v) => Mathf.Abs(v - Mathf.Round(v)) < 0.05f ? Mathf.RoundToInt(v).ToString() : v.ToString("0.0");

    // =====================================================================
    // Procedural Ink & Ember Canvas Construction
    // =====================================================================

    private void EnsureCanvas()
    {
        if (rootCanvas != null) return;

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

        // Dimmed backdrop
        var bg = MakeImg(cRt, "Backdrop", InkBackdrop);
        Stretch(bg.rectTransform);
        if (vignetteSprite != null)
        {
            var vig = MakeImg(cRt, "Vignette", new Color(0f, 0f, 0f, 0.55f), vignetteSprite);
            Stretch(vig.rectTransform);
            vig.raycastTarget = false;
        }

        // Main centered Ink & Ember window
        var winBorder = MakeImg(cRt, "WindowFrame", new Color(Gold.r, Gold.g, Gold.b, 0.48f));
        var winRt = winBorder.rectTransform;
        winRt.anchorMin = winRt.anchorMax = winRt.pivot = new Vector2(0.5f, 0.5f);
        winRt.sizeDelta = new Vector2(1680f, 900f);

        var winBg = MakeImg(winRt, "WindowBg", PanelBg, panelBevelSprite);
        if (panelBevelSprite != null) winBg.type = Image.Type.Sliced;
        Stretch(winBg.rectTransform, 2f, 2f);

        BuildHeader(winBg.rectTransform);
        BuildBodyColumns(winBg.rectTransform);
    }

    private void BuildHeader(RectTransform parent)
    {
        var hdr = MakeUi("Header", parent);
        hdr.anchorMin = new Vector2(0f, 1f);
        hdr.anchorMax = new Vector2(1f, 1f);
        hdr.pivot = new Vector2(0.5f, 1f);
        hdr.anchoredPosition = Vector2.zero;
        hdr.sizeDelta = new Vector2(0f, 94f);

        var title = MakeTxt(hdr, "Title", headerFont != null ? headerFont : bodyFont, 42f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        title.characterSpacing = 5f;
        title.text = "HÀNH TRANG";
        title.rectTransform.anchorMin = new Vector2(0f, 0f);
        title.rectTransform.anchorMax = new Vector2(0f, 1f);
        title.rectTransform.pivot = new Vector2(0f, 0.5f);
        title.rectTransform.anchoredPosition = new Vector2(40f, 0f);
        title.rectTransform.sizeDelta = new Vector2(360f, 0f);

        // Resources row (center-left to right)
        equippedCounterText = MakeTxt(hdr, "EquippedCounter", bodyFont, 18f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        equippedCounterText.rectTransform.anchorMin = new Vector2(0f, 0f);
        equippedCounterText.rectTransform.anchorMax = new Vector2(0f, 1f);
        equippedCounterText.rectTransform.pivot = new Vector2(0f, 0.5f);
        equippedCounterText.rectTransform.anchoredPosition = new Vector2(390f, 0f);
        equippedCounterText.rectTransform.sizeDelta = new Vector2(380f, 0f);

        stone1Text = MakeTxt(hdr, "Stone1", bodyFont, 17f, Ash, TextAlignmentOptions.MidlineRight, FontStyles.Normal);
        SetHeaderRight(stone1Text.rectTransform, 580f, 130f);
        stone2Text = MakeTxt(hdr, "Stone2", bodyFont, 17f, Ash, TextAlignmentOptions.MidlineRight, FontStyles.Normal);
        SetHeaderRight(stone2Text.rectTransform, 445f, 130f);
        stone3Text = MakeTxt(hdr, "Stone3", bodyFont, 17f, Ash, TextAlignmentOptions.MidlineRight, FontStyles.Normal);
        SetHeaderRight(stone3Text.rectTransform, 305f, 135f);

        var coinHolder = MakeUi("CoinIcon", hdr);
        coinHolder.anchorMin = coinHolder.anchorMax = new Vector2(1f, 0.5f);
        coinHolder.pivot = new Vector2(1f, 0.5f);
        coinHolder.anchoredPosition = new Vector2(-248f, 0f);
        coinHolder.sizeDelta = new Vector2(28f, 28f);
        ItemIconRenderer.BuildGoldIcon(coinHolder, sunCoinSprite);

        goldText = MakeTxt(hdr, "GoldValue", bodyFont, 22f, Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        goldText.rectTransform.anchorMin = goldText.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        goldText.rectTransform.pivot = new Vector2(0f, 0.5f);
        goldText.rectTransform.anchoredPosition = new Vector2(-240f, 0f);
        goldText.rectTransform.sizeDelta = new Vector2(105f, 36f);

        // Close button
        var closeGo = MakeImg(hdr, "BtnClose", new Color(0.14f, 0.13f, 0.15f, 0.9f));
        closeGo.rectTransform.anchorMin = closeGo.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        closeGo.rectTransform.pivot = new Vector2(1f, 0.5f);
        closeGo.rectTransform.anchoredPosition = new Vector2(-32f, 0f);
        closeGo.rectTransform.sizeDelta = new Vector2(138f, 40f);
        var closeBtn = closeGo.gameObject.AddComponent<Button>();
        closeBtn.onClick.AddListener(() => PlayerController.CloseActiveInventory());
        closeHintText = MakeTxt(closeGo.rectTransform, "Label", bodyFont, 14f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(closeHintText.rectTransform);

        var div = MakeImg(hdr, "Divider", new Color(Gold.r, Gold.g, Gold.b, 0.55f), brushDividerSprite);
        div.rectTransform.anchorMin = new Vector2(0f, 0f);
        div.rectTransform.anchorMax = new Vector2(1f, 0f);
        div.rectTransform.pivot = new Vector2(0.5f, 0f);
        div.rectTransform.anchoredPosition = new Vector2(0f, 0f);
        div.rectTransform.sizeDelta = new Vector2(-64f, 2f);
    }

    private void BuildBodyColumns(RectTransform parent)
    {
        var body = MakeUi("Body", parent);
        body.anchorMin = Vector2.zero;
        body.anchorMax = Vector2.one;
        body.offsetMin = new Vector2(36f, 28f);
        body.offsetMax = new Vector2(-36f, -112f);

        // Left column: Consumables + Skills (x: 0..0.28)
        var left = MakeUi("LeftConsumables", body);
        left.anchorMin = new Vector2(0f, 0f);
        left.anchorMax = new Vector2(0.285f, 1f);
        left.offsetMin = Vector2.zero;
        left.offsetMax = new Vector2(-18f, 0f);
        BuildConsumablesColumn(left);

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

    private void BuildConsumablesColumn(RectTransform parent)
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
            var cardBorder = MakeImg(parent, $"ItemCard_{i}", Hair);
            PinTop(cardBorder.rectTransform, 38f + i * 116f, 104f);

            var cardFill = MakeImg(cardBorder.rectTransform, "Fill", TileBg);
            Stretch(cardFill.rectTransform, 1.5f, 1.5f);

            Color itemAccent = ItemIconRenderer.GetConsumableAccent(slotIdx);
            var iconBorder = MakeImg(cardFill.rectTransform, "IconFrame", new Color(itemAccent.r, itemAccent.g, itemAccent.b, 0.72f));
            iconBorder.rectTransform.anchorMin = iconBorder.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            iconBorder.rectTransform.pivot = new Vector2(0f, 0.5f);
            iconBorder.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            iconBorder.rectTransform.sizeDelta = new Vector2(68f, 68f);

            var iconBg = MakeImg(iconBorder.rectTransform, "Bg", new Color(0.055f, 0.052f, 0.064f, 1f));
            Stretch(iconBg.rectTransform, 1.5f, 1.5f);

            var iconInner = MakeUi("Graphic", iconBg.rectTransform);
            Stretch(iconInner, 7f, 7f);
            ItemIconRenderer.BuildConsumableIcon(iconInner, slotIdx);

            // Compact corner keycap badge on top-left of icon frame
            var kc = MakeImg(iconBg.rectTransform, "Keycap", new Color(0.04f, 0.038f, 0.048f, 0.94f));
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

            var uFill = MakeImg(cardFill.rectTransform, "BtnUse", Gold);
            uFill.rectTransform.anchorMin = new Vector2(1f, 0f);
            uFill.rectTransform.anchorMax = new Vector2(1f, 0f);
            uFill.rectTransform.pivot = new Vector2(1f, 0f);
            uFill.rectTransform.anchoredPosition = new Vector2(-12f, 12f);
            uFill.rectTransform.sizeDelta = new Vector2(82f, 34f);
            var uBtn = uFill.gameObject.AddComponent<Button>();
            uBtn.onClick.AddListener(() =>
            {
                if (activePlayer != null && activePlayer.UseItem(slotIdx))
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

        // Bottom: 8 Martial Arts Skills compact card
        var skTitle = MakeTxt(parent, "SecSkills", bodyFont, 15f, Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        skTitle.characterSpacing = 2.5f;
        skTitle.text = "BỘ CHIÊU THỨC VÕ HỌC";
        PinTop(skTitle.rectTransform, 520f, 26f);

        var skBox = MakeImg(parent, "SkillsBox", TileBg);
        skBox.rectTransform.anchorMin = new Vector2(0f, 0f);
        skBox.rectTransform.anchorMax = new Vector2(1f, 1f);
        skBox.rectTransform.offsetMin = new Vector2(0f, 0f);
        skBox.rectTransform.offsetMax = new Vector2(0f, -552f);

        skillsListText = MakeTxt(skBox.rectTransform, "SkillsText", bodyFont, 15f, Soft, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        skillsListText.lineSpacing = 12f;
        Stretch(skillsListText.rectTransform, 16f, 14f);
    }

    private void BuildAccessoriesGrid(RectTransform parent)
    {
        var secTitle = MakeTxt(parent, "SecAcc", bodyFont, 16f, Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        secTitle.characterSpacing = 3f;
        secTitle.text = "KHO PHỤ KIỆN  (MỞ TỪ RƯƠNG)";
        PinTop(secTitle.rectTransform, 0f, 28f);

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
        grid.cellSize = new Vector2(236f, 224f);
        grid.spacing = new Vector2(16f, 16f);
        grid.childAlignment = TextAnchor.UpperCenter;

        accBorders.Clear();
        accFills.Clear();
        accArtImages.Clear();
        accFallbackLetters.Clear();
        accNameLabels.Clear();
        accLevelLabels.Clear();
        accEquippedBadges.Clear();
        accLockedBadges.Clear();

        for (int i = 0; i < 6; i++)
        {
            int idx = i;
            var border = MakeImg(gRt, $"AccSlot_{i}", Hair);
            var btn = border.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() => SelectAccessory(idx));

            var fill = MakeImg(border.rectTransform, "Fill", TileBg);
            Stretch(fill.rectTransform, 2f, 2f);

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

            // Equipped badge (top-left gold tag)
            var eqBadge = MakeImg(fill.rectTransform, "EquippedBadge", Gold);
            eqBadge.rectTransform.anchorMin = new Vector2(0f, 1f);
            eqBadge.rectTransform.anchorMax = new Vector2(0f, 1f);
            eqBadge.rectTransform.pivot = new Vector2(0f, 1f);
            eqBadge.rectTransform.anchoredPosition = new Vector2(8f, -8f);
            eqBadge.rectTransform.sizeDelta = new Vector2(88f, 24f);
            var eqTxt = MakeTxt(eqBadge.rectTransform, "T", bodyFont, 12f, InkDark, TextAlignmentOptions.Center, FontStyles.Bold);
            eqTxt.text = "ĐANG ĐEO";
            Stretch(eqTxt.rectTransform);

            // Locked badge (center subtle tag)
            var lkBadge = MakeImg(fill.rectTransform, "LockedBadge", new Color(0.05f, 0.045f, 0.055f, 0.86f));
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

        var detailBox = MakeImg(parent, "DetailCard", TileBg);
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

        var line1 = MakeImg(dRt, "L1", Hair);
        PinTop(line1.rectTransform, 108f, 1.5f, 22f, 22f);

        detailStatsText = MakeTxt(dRt, "DualStats", bodyFont, 17f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        PinTop(detailStatsText.rectTransform, 116f, 32f, 22f, 22f);

        var line2 = MakeImg(dRt, "L2", Hair);
        PinTop(line2.rectTransform, 154f, 1.5f, 22f, 22f);

        detailPassivesText = MakeTxt(dRt, "Passives", bodyFont, 15f, Soft, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        detailPassivesText.lineSpacing = 5f;
        PinTop(detailPassivesText.rectTransform, 166f, 168f, 22f, 22f);

        feedbackText = MakeTxt(dRt, "Feedback", bodyFont, 13.5f, Jade, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        PinBottom(feedbackText.rectTransform, 86f, 20f, 22f, 22f);

        equipButtonBorder = MakeImg(dRt, "BtnEquip", Gold);
        PinBottom(equipButtonBorder.rectTransform, 34f, 46f, 22f, 22f);
        equipButton = equipButtonBorder.gameObject.AddComponent<Button>();
        equipButton.onClick.AddListener(() => TryToggleEquipSelected());

        equipButtonFill = MakeImg(equipButtonBorder.rectTransform, "Fill", Gold);
        Stretch(equipButtonFill.rectTransform, 2f, 2f);

        equipButtonLabel = MakeTxt(equipButtonFill.rectTransform, "Label", bodyFont, 17f, InkDark, TextAlignmentOptions.Center, FontStyles.Bold);
        equipButtonLabel.characterSpacing = 1.5f;
        Stretch(equipButtonLabel.rectTransform);

        var sufuHint = MakeTxt(dRt, "SufuHint", bodyFont, 12.5f, Ash, TextAlignmentOptions.Center, FontStyles.Italic);
        sufuHint.text = "Đến gặp Sư phụ để cường hóa cấp & mở khóa nội tại Tầng 1 / Tầng 2";
        PinBottom(sufuHint.rectTransform, 8f, 18f, 22f, 22f);

        // Always-visible 2-column Character Stat Sheet
        var totTitle = MakeTxt(parent, "TotTitle", bodyFont, 15f, Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        totTitle.characterSpacing = 2.5f;
        totTitle.text = "CHỈ SỐ NHÂN VẬT  (GỐC + PHỤ KIỆN)";
        PinTop(totTitle.rectTransform, 498f, 26f);

        var totBorder = MakeImg(parent, "TotalStatsBorder", new Color(Gold.r, Gold.g, Gold.b, 0.28f));
        totBorder.rectTransform.anchorMin = new Vector2(0f, 0f);
        totBorder.rectTransform.anchorMax = new Vector2(1f, 1f);
        totBorder.rectTransform.offsetMin = Vector2.zero;
        totBorder.rectTransform.offsetMax = new Vector2(0f, -528f);

        var totBox = MakeImg(totBorder.rectTransform, "TotalStatsBox", TileBg);
        Stretch(totBox.rectTransform, 1.5f, 1.5f);

        totalStatsLeftText = MakeTxt(totBox.rectTransform, "StatsLeft", bodyFont, 14.5f, Bone, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        totalStatsLeftText.lineSpacing = 12f;
        totalStatsLeftText.rectTransform.anchorMin = new Vector2(0f, 0f);
        totalStatsLeftText.rectTransform.anchorMax = new Vector2(0.49f, 1f);
        totalStatsLeftText.rectTransform.offsetMin = new Vector2(18f, 44f);
        totalStatsLeftText.rectTransform.offsetMax = new Vector2(-6f, -14f);

        var midDiv = MakeImg(totBox.rectTransform, "MidDiv", Hair);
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

        var pLine = MakeImg(totBox.rectTransform, "PassiveDiv", Hair);
        PinBottom(pLine.rectTransform, 38f, 1f, 16f, 16f);

        activePassivesText = MakeTxt(totBox.rectTransform, "ActivePassives", bodyFont, 13.5f, Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        activePassivesText.overflowMode = TextOverflowModes.Ellipsis;
        PinBottom(activePassivesText.rectTransform, 8f, 26f, 18f, 16f);
    }

    // ---- Tiny UI builders ----
    private static RectTransform MakeUi(string name, RectTransform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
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

    private static void SetHeaderRight(RectTransform rt, float rightOffset, float width)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(-rightOffset, 0f);
        rt.sizeDelta = new Vector2(width, 36f);
    }
}
