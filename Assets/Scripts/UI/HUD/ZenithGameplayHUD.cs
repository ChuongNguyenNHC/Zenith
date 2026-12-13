using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Production Ink & Ember gameplay HUD replacing legacy IMGUI rectangles and yellow text spam:
/// - Bottom-Left (hidden when BossHUDController owns HP/Structure in LavaBossArena):
///   sculpted HP bar with delayed gold damage trail & jade heal pulse, Structure bar with near-break tremor,
///   2 equipped relic medallion sockets showing real accessory artwork, and live active buff timer badges.
/// - Bottom-Right: Gold Sun-Coin counter (bounces on pickup) + 4 framed Quick-Item icon slots
///   with press punch/flash and empty crimson shake.
/// - Top-Center: Enemy Structure bar shown only while locked-on or damaged.
/// - Top-Left: Subtle corner micro-hint without heavy boxes.
/// </summary>
public sealed class ZenithGameplayHUD : MonoBehaviour
{
    public static ZenithGameplayHUD Instance { get; private set; }

    [Header("UI Assets (Ink & Ember)")]
    [SerializeField] private TMP_FontAsset headerFont;
    [SerializeField] private TMP_FontAsset bodyFont;
    [SerializeField] private Sprite sunCoinSprite;
    [SerializeField] private Sprite brushDividerSprite;
    [SerializeField] private Sprite emberGlowSprite;
    [SerializeField] private Sprite playerHudFrameSprite;
    [SerializeField] private Sprite barFillSprite;
    [SerializeField] private Sprite barDelaySprite;
    [SerializeField] private Sprite structFillSprite;
    [SerializeField] private Sprite vignetteSprite;

    // Ink & Ember Design Tokens (sourced from ZenithInkTheme — zero ForgedGold borders)
    private static readonly Color InkBg = ZenithInkTheme.ObsidianPanel;
    private static readonly Color SlotBg = ZenithInkTheme.ObsidianSlot;
    private static readonly Color Bone = ZenithInkTheme.BoneIvory;
    private static readonly Color Soft = ZenithInkTheme.SoftBone;
    private static readonly Color Ash = ZenithInkTheme.AshMuted;
    private static readonly Color Crimson = ZenithInkTheme.Crimson;
    private static readonly Color Vermilion = ZenithInkTheme.Vermilion;
    private static readonly Color Jade = ZenithInkTheme.Jade;
    private static readonly Color CyanQi = ZenithInkTheme.CyanQi;
    private static readonly Color Cinder = ZenithInkTheme.CinderWhite;
    private static readonly Color InkRim = ZenithInkTheme.InkRimSubtle;
    private static readonly string[] DefaultSkillKeys = { "Q", "F", "G", "H", "Z", "X", "C", "V" };

    private Canvas rootCanvas;
    private CanvasGroup rootGroup;
    private PlayerController player;
    private bool hasBossHud;

    // Bottom-Left: Vitals
    private GameObject vitalsRoot;
    private RectTransform vitalsRect;
    private RectTransform quickItemsRect;
    public RectTransform VitalsRect => vitalsRect;
    public RectTransform QuickItemsRect => quickItemsRect;
    private Image hpTrailFill;
    private Image hpMainFill;
    private Image hpHealFlash;
    private Image hpFrameBorder;
    private TMP_Text hpValueText;
    private RectTransform structGroupRt;
    private Vector2 structBasePos;
    private Image structFill;
    private float displayedHpTrail = 1f;
    private float lastHpRatio = 1f;
    private float hpTrailDelay;
    private float healFlashAlpha;

    // Bottom-Left / Right: 2 Equipped Relic Medallions
    private readonly Image[] relicBorders = new Image[2];
    private readonly Image[] relicArts = new Image[2];
    private readonly TMP_Text[] relicLevels = new TMP_Text[2];
    private readonly GameObject[] relicEmptyMarks = new GameObject[2];
    private TMP_Text relicHeaderText;

    // Active Buff Timer Badges (Iron Skin, Tiger Shield, Ember Fist, Crit Counter)
    private sealed class BuffBadge
    {
        public GameObject Root;
        public Image BarFill;
        public TMP_Text TimeText;
        public TMP_Text NameText;
    }
    private BuffBadge buffIron;
    private BuffBadge buffTiger;
    private BuffBadge buffEmber;
    private BuffBadge buffCrit;
    private BuffBadge buffSunScorched;
    private BuffBadge buffSunburned;
    private BuffBadge buffCooled;

    // Bottom-Left: Thin Sunburn gauge beneath Structure bar (hidden when PlayerSunburnController is absent)
    private GameObject sunburnGroupObj;
    private RectTransform sunburnGroupRt;
    private Vector2 sunburnBasePos;
    private Image sunburnFill;
    private Image sunburnBorder;
    private TMP_Text sunburnStatusText;
    public bool IsSunburnBarVisible => sunburnGroupObj != null && sunburnGroupObj.activeSelf;
    public float SunburnFillAmount => sunburnFill != null ? sunburnFill.fillAmount : 0f;

    // Top-Center: Subtle Solar Flare micro-telegraph banner
    private CanvasGroup solarFlareGroup;
    private TMP_Text solarFlareText;
    private Image solarFlareAccent;
    private static readonly Color SolarAmber = new Color(0.98f, 0.72f, 0.22f, 1f);
    private static readonly Color SolarBlaze = new Color(0.98f, 0.34f, 0.12f, 1f);
    private static readonly Color CoolAqua = new Color(0.38f, 0.86f, 0.84f, 1f);
    private static readonly Color ShadeSlateTint = new Color(0.68f, 0.80f, 0.86f, 1f);
    private bool sunburnWasExposedLastFrame;
    private float shadeReliefBreathTimer;

    // Bottom-Right: Gold & 4 Quick-Item Slots
    private RectTransform goldGroupRt;
    private TMP_Text goldText;
    private RectTransform goldDeltaRt;
    private CanvasGroup goldDeltaGroup;
    private TMP_Text goldDeltaText;
    private int lastGoldSeen = -1;
    private float displayedGold;
    private int targetGold;
    private int goldDeltaPending;
    private float goldDeltaHoldTimer;
    private float goldDeltaFadeTimer;
    private float goldRollSpeed;
    private float goldBounceTimer;

    private readonly RectTransform[] itemSlotRts = new RectTransform[4];
    private readonly Vector2[] itemSlotBasePos = new Vector2[4];
    private readonly Image[] itemSlotBorders = new Image[4];
    private readonly Image[] itemSlotAccentBars = new Image[4];
    private readonly Image[] itemSlotFlashes = new Image[4];
    private readonly CanvasGroup[] itemSlotIconGroups = new CanvasGroup[4];
    private readonly TMP_Text[] itemKeyTexts = new TMP_Text[4];
    private readonly TMP_Text[] itemCountTexts = new TMP_Text[4];
    private readonly float[] itemPunchTimers = new float[4];
    private readonly float[] itemShakeTimers = new float[4];

    // Top-Left: Subtle corner hint
    private TMP_Text cornerHintText;

    // Top-Center: Enemy HP + Structure (for DesertEnemyController & Dojo SparringEnemy)
    private CanvasGroup enemyStructGroup;
    private GameObject enemyHpFrameObj;
    private Image enemyHpTrailFill;
    private Image enemyHpFill;
    private Image enemyStructFill;
    private TMP_Text enemyStructName;
    private DesertEnemyController lastTrackedEnemy;
    private float enemyHpTrail = 1f;
    private float enemyHpTrailDelay;
    private float lastEnemyHpRatio = 1f;
    private static Sprite cachedSolidFillSprite;

    public bool IsEnemyHpBarVisible => enemyStructGroup != null && enemyStructGroup.alpha > 0.05f && enemyHpFrameObj != null && enemyHpFrameObj.activeSelf;
    public float DisplayedEnemyHpFill => enemyHpFill != null ? enemyHpFill.fillAmount : -1f;
    public bool HasValidEnemyBarSprites => enemyHpFill != null && enemyHpFill.sprite != null && enemyStructFill != null && enemyStructFill.sprite != null;

    // Subtle fullscreen diegetic edge lens breath on consumables
    private Image lensPulseImage;
    private Color lensPulseColor;
    private float lensPulseAlpha;
    private float lensPulseFadeSpeed = 1.6f;

    // Brief calligraphy seal ONLY on Guard Break
    private CanvasGroup breakCalloutGroup;
    private RectTransform breakCalloutRt;
    private TMP_Text breakCalloutText;
    private float breakCalloutTimer;

    // Bottom-Center: Equipped Skill Bar (Q F G H Z X C V) with dark cooldown sweep & seconds counter
    private sealed class SkillSlotWidget
    {
        public GameObject Root;
        public RectTransform Rect;
        public Image Background;
        public Image BottomAccent;
        public Image Icon;
        public TMP_Text Monogram;
        public Image CooldownSweep;
        public TMP_Text CooldownText;
        public TMP_Text KeycapText;
        public Image Flash;
        public float PunchTimer;
        public float ShakeTimer;
        public float FlashAlpha;
        public Color FlashColor;
        public Vector2 BasePos;
    }

    private GameObject skillBarRoot;
    private RectTransform skillBarRect;
    private readonly SkillSlotWidget[] skillSlotWidgets = new SkillSlotWidget[PlayerSkillService.TotalHotbarSlots];
    private readonly string[] cachedSlotSkillIds = new string[PlayerSkillService.TotalHotbarSlots];

    public RectTransform SkillBarRect => skillBarRect;
    public int ActiveSkillSlotCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < skillSlotWidgets.Length; i++)
            {
                if (skillSlotWidgets[i]?.Root != null && skillSlotWidgets[i].Root.activeSelf) count++;
            }
            return count;
        }
    }

    public RectTransform GetSkillSlotRect(int slotIndex) =>
        (slotIndex >= 0 && slotIndex < skillSlotWidgets.Length) ? skillSlotWidgets[slotIndex]?.Rect : null;

    public bool IsSkillSlotVisible(int slotIndex) =>
        slotIndex >= 0 && slotIndex < skillSlotWidgets.Length &&
        skillSlotWidgets[slotIndex]?.Root != null && skillSlotWidgets[slotIndex].Root.activeSelf;

    public float GetSkillCooldownSweepFill(int slotIndex) =>
        (slotIndex >= 0 && slotIndex < skillSlotWidgets.Length && skillSlotWidgets[slotIndex]?.CooldownSweep != null)
            ? skillSlotWidgets[slotIndex].CooldownSweep.fillAmount
            : 0f;

    public string GetSkillCooldownText(int slotIndex) =>
        (slotIndex >= 0 && slotIndex < skillSlotWidgets.Length && skillSlotWidgets[slotIndex]?.CooldownText != null &&
         skillSlotWidgets[slotIndex].CooldownText.gameObject.activeSelf)
            ? skillSlotWidgets[slotIndex].CooldownText.text
            : string.Empty;

    public string GetSkillKeycapText(int slotIndex) =>
        (slotIndex >= 0 && slotIndex < skillSlotWidgets.Length && skillSlotWidgets[slotIndex]?.KeycapText != null)
            ? skillSlotWidgets[slotIndex].KeycapText.text
            : string.Empty;

    // Cached visual state for PlayMode verification
    public bool IsCanvasActive => rootCanvas != null && rootCanvas.gameObject.activeInHierarchy;
    public int QuickSlotCount => itemSlotRts.Length;
    public int RelicSocketCount => relicBorders.Length;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterSceneAutoSpawn()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        TryAutoSpawnForActiveScene();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryAutoSpawnForActiveScene();
    }

    private static void TryAutoSpawnForActiveScene()
    {
        if (Instance != null) return;
        if (FindAnyObjectByType<ZenithGameplayHUD>(FindObjectsInactive.Include) != null) return;
        if (FindAnyObjectByType<PlayerController>() == null) return;

        var go = new GameObject("ZenithGameplayHUD_Auto");
        go.AddComponent<ZenithGameplayHUD>();
    }

    public void ConfigureAssets(
        TMP_FontAsset header,
        TMP_FontAsset body,
        Sprite sunCoin,
        Sprite brushDivider,
        Sprite emberGlow,
        Sprite playerFrame,
        Sprite barFill,
        Sprite barDelay,
        Sprite structBar,
        Sprite vignette = null)
    {
        headerFont = header;
        bodyFont = body;
        sunCoinSprite = sunCoin;
        brushDividerSprite = brushDivider;
        emberGlowSprite = emberGlow;
        playerHudFrameSprite = playerFrame;
        barFillSprite = barFill;
        barDelaySprite = barDelay;
        structFillSprite = structBar;
        if (vignette != null) vignetteSprite = vignette;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        hasBossHud = FindAnyObjectByType<BossHUDController>() != null;
        ZenithInkTheme.ResolveFonts(ref headerFont, ref bodyFont);
        EnsureCanvas();
    }

    private void OnEnable()
    {
        PlayerInventoryService.OnInventoryChanged += RefreshInventoryVisuals;
        PlayerSkillService.OnSkillsChanged += RefreshSkillBarVisuals;
        PlayerSkillService.OnSkillSlotEquipped += HandleSkillSlotEquipped;
        GameSettingsService.OnSettingsChanged += HandleSettingsChanged;
        LocalizationService.OnLanguageChanged += HandleSettingsChanged;
        BindPlayer();
        RefreshInventoryVisuals();
        RefreshSkillBarVisuals();
        RefreshKeybindLabels();
        ApplyHudScale();
    }

    private void OnDisable()
    {
        PlayerInventoryService.OnInventoryChanged -= RefreshInventoryVisuals;
        PlayerSkillService.OnSkillsChanged -= RefreshSkillBarVisuals;
        PlayerSkillService.OnSkillSlotEquipped -= HandleSkillSlotEquipped;
        GameSettingsService.OnSettingsChanged -= HandleSettingsChanged;
        LocalizationService.OnLanguageChanged -= HandleSettingsChanged;
        UnbindPlayer();
    }

    private void HandleSkillSlotEquipped(int slotIndex, SkillDefinitionSO skill)
    {
        RefreshSkillBarVisuals();
    }

    private void HandleSettingsChanged()
    {
        RefreshKeybindLabels();
        RefreshSkillBarVisuals();
        ApplyHudScale();
    }

    public void ApplyHudScale()
    {
        float raw = GameSettingsService.Data != null ? GameSettingsService.Data.hudScale : 1f;
        float scale = Mathf.Clamp(raw <= 0.01f ? 1f : raw, 0.7f, 1.35f);
        if (vitalsRect != null) vitalsRect.localScale = Vector3.one * scale;
        if (quickItemsRect != null) quickItemsRect.localScale = Vector3.one * scale;
        if (skillBarRect != null) skillBarRect.localScale = Vector3.one * scale;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void BindPlayer()
    {
        var found = FindAnyObjectByType<PlayerController>();
        if (found == player) return;
        UnbindPlayer();
        player = found;
        if (player != null)
        {
            player.OnItemUsedVisual += HandleItemUsedVisual;
            player.OnHealedVisual += HandleHealedVisual;
            player.OnSkillsCooldownResetVisual += HandleCooldownResetVisual;
            player.OnSkillUsedVisual += HandleSkillUsedVisual;
            player.OnGuardBrokenVisual += HandleGuardBrokenVisual;
            player.OnParryVisual += HandleParryVisual;
            player.OnPerfectAvoidVisual += HandlePerfectAvoidVisual;
            player.CritCounterLanded += HandleCritCounterVisual;
        }
    }

    private void UnbindPlayer()
    {
        if (player == null) return;
        player.OnItemUsedVisual -= HandleItemUsedVisual;
        player.OnHealedVisual -= HandleHealedVisual;
        player.OnSkillsCooldownResetVisual -= HandleCooldownResetVisual;
        player.OnSkillUsedVisual -= HandleSkillUsedVisual;
        player.OnGuardBrokenVisual -= HandleGuardBrokenVisual;
        player.OnParryVisual -= HandleParryVisual;
        player.OnPerfectAvoidVisual -= HandlePerfectAvoidVisual;
        player.CritCounterLanded -= HandleCritCounterVisual;
        player = null;
    }

    private void HandleItemUsedVisual(int slotIndex, bool succeeded)
    {
        if (slotIndex < 0 || slotIndex >= 4) return;
        if (succeeded)
        {
            itemPunchTimers[slotIndex] = 0.28f;
            if (itemSlotFlashes[slotIndex] != null)
            {
                Color c = ItemIconRenderer.GetConsumableAccent(slotIndex);
                itemSlotFlashes[slotIndex].color = new Color(c.r, c.g, c.b, 0.72f);
            }
        }
        else
        {
            itemShakeTimers[slotIndex] = 0.30f;
            if (itemSlotFlashes[slotIndex] != null)
            {
                itemSlotFlashes[slotIndex].color = new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.58f);
            }
        }
        RefreshInventoryVisuals();
    }

    private void HandleHealedVisual(float amount)
    {
        healFlashAlpha = 0.85f;
        TriggerLensPulse(Jade, 0.28f, 0.55f);
    }

    private void HandleCooldownResetVisual()
    {
        TriggerLensPulse(CyanQi, 0.26f, 0.85f);
        for (int i = 0; i < 4; i++)
        {
            if (itemSlotFlashes[i] != null)
            {
                itemSlotFlashes[i].color = new Color(CyanQi.r, CyanQi.g, CyanQi.b, 0.35f);
            }
        }
        for (int i = 0; i < skillSlotWidgets.Length; i++)
        {
            var w = skillSlotWidgets[i];
            if (w != null && w.Root != null && w.Root.activeSelf)
            {
                w.FlashColor = CyanQi;
                w.FlashAlpha = 0.55f;
            }
        }
    }

    private void HandleSkillUsedVisual(int slotIndex, bool succeeded)
    {
        if (slotIndex < 0 || slotIndex >= skillSlotWidgets.Length) return;
        var w = skillSlotWidgets[slotIndex];
        if (w == null) return;
        if (succeeded)
        {
            w.PunchTimer = 0.24f;
            w.FlashColor = Cinder;
            w.FlashAlpha = 0.55f;
        }
        else
        {
            w.ShakeTimer = 0.26f;
            w.FlashColor = Vermilion;
            w.FlashAlpha = 0.60f;
        }
    }

    private void TriggerLensPulse(Color col, float peakAlpha, float fadeSpeed)
    {
        lensPulseColor = col;
        lensPulseAlpha = Mathf.Max(lensPulseAlpha, peakAlpha);
        lensPulseFadeSpeed = fadeSpeed;
    }

    private void HandleGuardBrokenVisual()
    {
        breakCalloutTimer = 1.15f;
        TriggerLensPulse(Crimson, 0.44f, 0.95f);
    }

    private void HandleParryVisual()
    {
        TriggerLensPulse(Cinder, 0.22f, 2.2f);
    }

    private void HandlePerfectAvoidVisual()
    {
        TriggerLensPulse(CyanQi, 0.20f, 1.8f);
    }

    private void HandleCritCounterVisual()
    {
        TriggerLensPulse(Vermilion, 0.34f, 1.5f);
    }

    private void Update()
    {
        if (player == null) BindPlayer();
        if (rootGroup == null) return;

        bool hidden = player == null ||
            PauseMenuController.IsPaused ||
            MasterNpcDialogueUI.IsOpen ||
            AccessoryUpgradeUI.IsOpen ||
            MasterSkillLearnUI.IsOpen ||
            PlayerController.IsInventoryOpenAny ||
            IntroCutscenePlayer.IsPlaying ||
            (player.Health != null && player.Health.IsDead);

        rootGroup.alpha = Mathf.MoveTowards(rootGroup.alpha, hidden ? 0f : 1f, Time.unscaledDeltaTime * 10f);
        if (player == null || hidden) return;

        float dt = Time.deltaTime;
        UpdateVitals(dt);
        UpdateSunburnHud(dt);
        UpdateBuffBadges();
        UpdateSlotAnimations(Time.unscaledDeltaTime);
        UpdateSkillCooldowns(Time.unscaledDeltaTime);
        UpdateEnemyStructure(dt);
        UpdateBreakCallout(dt);
        UpdateLensPulse(Time.unscaledDeltaTime);
    }

    private void UpdateLensPulse(float udt)
    {
        if (lensPulseImage == null) return;
        if (lensPulseAlpha > 0f)
        {
            lensPulseAlpha = Mathf.MoveTowards(lensPulseAlpha, 0f, udt * lensPulseFadeSpeed);
        }

        Color targetCol = lensPulseColor;
        float targetAlpha = lensPulseAlpha;

        // Subtle pulsing bone-ivory edge glow while Iron Skin (Kim Chung Trao) is active
        if (player != null && player.IsIronSkinActive)
        {
            float ironGlow = 0.16f + 0.06f * Mathf.Sin(Time.time * 10f);
            if (ironGlow > targetAlpha)
            {
                targetCol = Bone;
                targetAlpha = ironGlow;
            }
        }

        // Diegetic outer heat vignette breath when Player is Scorched or Sunburned, transitioning smoothly
        // into a whisper-subtle neutral cool-slate peripheral decompression breath when stepping into shade
        // (BotW / Dune: Awakening style — zero loud neon glow, zero annoying shade SFX!)
        var sunburn = player != null ? player.Sunburn : null;
        if (sunburn != null && sunburn.IsActive)
        {
            bool exposedNow = sunburn.IsExposedToSun;
            if (sunburnWasExposedLastFrame && !exposedNow && sunburn.SunburnValue >= 10f)
            {
                shadeReliefBreathTimer = 0.95f;
            }
            else if (exposedNow)
            {
                shadeReliefBreathTimer = 0f;
            }
            sunburnWasExposedLastFrame = exposedNow;

            if (sunburn.IsInWater || sunburn.IsCooled)
            {
                float waterPulse = (sunburn.IsInWater ? 0.13f : 0.08f) + 0.03f * Mathf.Sin(Time.time * 4.2f);
                if (waterPulse > targetAlpha)
                {
                    targetCol = CoolAqua;
                    targetAlpha = waterPulse;
                }
            }
            else if (exposedNow)
            {
                if (sunburn.CurrentTier == SunburnTier.Sunburned)
                {
                    float blazeGlow = 0.22f + 0.08f * Mathf.Sin(Time.time * 9f);
                    if (blazeGlow > targetAlpha)
                    {
                        targetCol = SolarBlaze;
                        targetAlpha = blazeGlow;
                    }
                }
                else if (sunburn.CurrentTier == SunburnTier.ScorchedEdge)
                {
                    float scorchGlow = 0.10f + 0.03f * Mathf.Sin(Time.time * 5f);
                    if (scorchGlow > targetAlpha)
                    {
                        targetCol = SolarAmber;
                        targetAlpha = scorchGlow;
                    }
                }
            }
            else if (shadeReliefBreathTimer > 0f)
            {
                shadeReliefBreathTimer = Mathf.Max(0f, shadeReliefBreathTimer - udt);
                float u = shadeReliefBreathTimer / 0.95f;
                // Smooth bell-curve peripheral relief breath (peaks gently at 0.11 alpha, then dissolves cleanly)
                float breath = Mathf.Sin(u * Mathf.PI) * 0.11f;
                if (breath > targetAlpha)
                {
                    targetCol = ShadeSlateTint;
                    targetAlpha = breath;
                }
            }
        }

        lensPulseImage.color = new Color(targetCol.r, targetCol.g, targetCol.b, targetAlpha);
    }

    private void UpdateVitals(float dt)
    {
        if (hasBossHud || vitalsRoot == null) return;

        PlayerHealth ph = player.Health;
        if (ph != null)
        {
            float ratio = ph.MaxHP > 0.01f ? Mathf.Clamp01(ph.HP / ph.MaxHP) : 1f;
            if (ratio < lastHpRatio - 0.001f)
            {
                hpTrailDelay = 0.28f;
            }
            else if (ratio > lastHpRatio + 0.001f)
            {
                displayedHpTrail = ratio;
                healFlashAlpha = Mathf.Max(healFlashAlpha, 0.55f);
            }
            lastHpRatio = ratio;

            if (hpTrailDelay > 0f) hpTrailDelay -= dt;
            else displayedHpTrail = Mathf.MoveTowards(displayedHpTrail, ratio, dt * 0.85f);

            hpMainFill.fillAmount = ratio;
            hpTrailFill.fillAmount = Mathf.Max(ratio, displayedHpTrail);
            hpMainFill.color = Color.Lerp(Vermilion, Crimson, ratio);

            if (healFlashAlpha > 0f)
            {
                healFlashAlpha = Mathf.MoveTowards(healFlashAlpha, 0f, dt * 1.9f);
                hpHealFlash.color = new Color(Jade.r, Jade.g, Jade.b, healFlashAlpha);
            }

            float bonusHp = ph.MaxHP - PlayerHealth.Maximum;
            hpFrameBorder.color = bonusHp > 0.5f ? new Color(Jade.r, Jade.g, Jade.b, 0.72f) : InkRim;
            hpValueText.text = bonusHp > 0.5f
                ? $"{Mathf.RoundToInt(ph.HP)}<color=#D4CEC3>/{Mathf.RoundToInt(ph.MaxHP)}</color>  <size=12><color=#52D68E>+{Mathf.RoundToInt(bonusHp)}</color></size>"
                : $"{Mathf.RoundToInt(ph.HP)}<color=#D4CEC3>/{Mathf.RoundToInt(ph.MaxHP)}</color>";
        }

        float sNorm = player.StructureNormalized;
        structFill.fillAmount = sNorm;
        structFill.color = Color.Lerp(Bone, Vermilion, Mathf.Clamp01(sNorm * 1.15f));
        if (sNorm > 0.72f)
        {
            float jitter = (sNorm - 0.72f) * 8f;
            structGroupRt.anchoredPosition = structBasePos + new Vector2(Mathf.Sin(Time.time * 62f) * jitter, 0f);
        }
        else
        {
            structGroupRt.anchoredPosition = structBasePos;
        }
    }

    private void UpdateBuffBadges()
    {
        SetBuff(buffIron, player.IsIronSkinActive, player.IronSkinRemaining, PlayerController.IronSkinDuration);
        SetBuff(buffTiger, player.IsTigerShieldActive, player.TigerShieldRemaining, PlayerController.TigerShieldDuration);
        SetBuff(buffEmber, player.HasEmberParryCounterBuff, player.EmberCounterRemaining, PlayerController.EmberCounterDuration);
        SetBuff(buffCrit, player.HasCritCounterBuff, player.CritCounterRemaining, 1.6f);

        var sb = player.Sunburn;
        bool sbActive = sb != null && sb.IsActive;
        SetBuff(buffSunScorched, sbActive && sb.CurrentTier == SunburnTier.ScorchedEdge, sbActive ? sb.SunburnValue : 0f, sbActive ? sb.MaxSunburn : 100f, formatAsPct: true);
        SetBuff(buffSunburned, sbActive && sb.CurrentTier == SunburnTier.Sunburned, sbActive ? sb.SunburnedTimeRemaining : 0f, sbActive ? sb.Config.sunburnedDuration : 4f);
        SetBuff(buffCooled, sbActive && sb.IsCooled, sbActive ? sb.CooledTimeRemaining : 0f, sbActive ? sb.CooledDurationMax : 4f);
    }

    private void UpdateSunburnHud(float dt)
    {
        var sb = player != null ? player.Sunburn : null;
        bool show = sb != null && sb.IsActive && !hasBossHud;

        if (sunburnGroupObj != null)
        {
            if (sunburnGroupObj.activeSelf != show) sunburnGroupObj.SetActive(show);
            if (show)
            {
                float norm = sb.SunburnNormalized;
                if (sunburnFill != null)
                {
                    sunburnFill.fillAmount = norm;
                    bool coolingInShade = !sb.IsExposedToSun && sb.SunburnValue > 0.5f;
                    if (sb.IsCooled)
                    {
                        sunburnFill.color = CoolAqua;
                    }
                    else if (coolingInShade)
                    {
                        // Crisp, restrained cool-ivory shimmer showing active shade heat-drop immediately!
                        float shimmer = 0.5f + 0.5f * Mathf.Sin(Time.time * 5.2f);
                        sunburnFill.color = Color.Lerp(ShadeSlateTint, new Color(0.88f, 0.93f, 0.96f, 1f), shimmer * 0.45f);
                    }
                    else if (sb.CurrentTier == SunburnTier.Sunburned)
                    {
                        sunburnFill.color = Color.Lerp(SolarBlaze, Color.white, 0.25f + 0.25f * Mathf.Sin(Time.time * 18f));
                    }
                    else if (sb.CurrentTier == SunburnTier.ScorchedEdge)
                    {
                        sunburnFill.color = Color.Lerp(SolarAmber, SolarBlaze, Mathf.Clamp01((norm - 0.5f) * 2f));
                    }
                    else
                    {
                        sunburnFill.color = Color.Lerp(new Color(0.95f, 0.82f, 0.45f), SolarAmber, norm * 2f);
                    }
                }

                if (sunburnBorder != null)
                {
                    sunburnBorder.color = sb.IsCooled
                        ? new Color(CoolAqua.r, CoolAqua.g, CoolAqua.b, 0.72f)
                        : sb.CurrentTier == SunburnTier.Sunburned
                            ? new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.90f)
                            : InkRim;
                }

                if (sunburnStatusText != null)
                {
                    string lbl = LocalizationService.Get("sunburnLabel");
                    bool coolingInShade = !sb.IsExposedToSun && sb.SunburnValue > 0.5f;
                    string stateTag = sb.IsInWater
                        ? LocalizationService.Get("sunInWaterCooling")
                        : sb.IsCooled
                            ? LocalizationService.Get("sunburnCooledBadge")
                        : coolingInShade
                            ? LocalizationService.Get("sunShadeCooling")
                            : sb.CurrentTier == SunburnTier.Sunburned
                                ? LocalizationService.Get("sunburnOverheatBadge")
                                : sb.CurrentTier == SunburnTier.ScorchedEdge
                                    ? LocalizationService.Get("sunburnScorchedBadge")
                                    : LocalizationService.Get(sb.IsExposedToSun ? "sunExposedShort" : "sunShadeShort");
                    sunburnStatusText.text = $"{lbl} {Mathf.RoundToInt(sb.SunburnValue)}%  {stateTag}";
                }

                if (sunburnGroupRt != null)
                {
                    if (sb.CurrentTier == SunburnTier.Sunburned)
                    {
                        float jitter = Mathf.Sin(Time.time * 58f) * 2.5f;
                        sunburnGroupRt.anchoredPosition = sunburnBasePos + new Vector2(jitter, 0f);
                    }
                    else
                    {
                        sunburnGroupRt.anchoredPosition = sunburnBasePos;
                    }
                }
            }
        }

        if (solarFlareGroup != null)
        {
            SolarFlarePhase phase = SolarFlarePhase.Calm;
            float rem = 0f;
            if (SolarFlareBannerBridge.TryGetActiveFlare(out phase, out rem) && phase != SolarFlarePhase.Calm)
            {
                solarFlareGroup.alpha = Mathf.MoveTowards(solarFlareGroup.alpha, 1f, dt * 6f);
                if (solarFlareText != null)
                {
                    string key = phase == SolarFlarePhase.Telegraph ? "solarFlareTelegraph" : "solarFlareActive";
                    solarFlareText.text = $"{LocalizationService.Get(key)}  ·  {rem:0.0}s";
                    solarFlareText.color = phase == SolarFlarePhase.Active ? SolarBlaze : SolarAmber;
                }
                if (solarFlareAccent != null)
                {
                    solarFlareAccent.color = phase == SolarFlarePhase.Active ? SolarBlaze : Vermilion;
                }
            }
            else
            {
                solarFlareGroup.alpha = Mathf.MoveTowards(solarFlareGroup.alpha, 0f, dt * 6f);
            }
        }
    }

    private static void SetBuff(BuffBadge badge, bool active, float rem, float max, bool formatAsPct = false)
    {
        if (badge == null) return;
        if (badge.Root.activeSelf != active) badge.Root.SetActive(active);
        if (!active) return;
        badge.BarFill.fillAmount = Mathf.Clamp01(rem / Mathf.Max(0.01f, max));
        badge.TimeText.text = formatAsPct ? $"{Mathf.RoundToInt(rem)}%" : $"{rem:0.0}s";
    }

    private void UpdateSlotAnimations(float udt)
    {
        if (goldBounceTimer > 0f && goldGroupRt != null)
        {
            goldBounceTimer = Mathf.Max(0f, goldBounceTimer - udt);
            float n = goldBounceTimer / 0.30f;
            goldGroupRt.localScale = Vector3.one * (1f + Mathf.Sin(n * Mathf.PI) * 0.14f);
        }
        else if (goldGroupRt != null)
        {
            goldGroupRt.localScale = Vector3.one;
        }

        UpdateGoldPickupAnimation(udt);

        for (int i = 0; i < 4; i++)
        {
            if (itemSlotRts[i] == null) continue;
            if (itemPunchTimers[i] > 0f)
            {
                itemPunchTimers[i] = Mathf.Max(0f, itemPunchTimers[i] - udt);
                float n = itemPunchTimers[i] / 0.28f;
                itemSlotRts[i].localScale = Vector3.one * (1f + Mathf.Sin(n * Mathf.PI) * 0.16f);
            }
            else
            {
                itemSlotRts[i].localScale = Vector3.one;
            }

            if (itemShakeTimers[i] > 0f)
            {
                itemShakeTimers[i] = Mathf.Max(0f, itemShakeTimers[i] - udt);
                float n = itemShakeTimers[i] / 0.30f;
                float dx = Mathf.Sin(n * Mathf.PI * 5f) * 6.5f * n;
                itemSlotRts[i].anchoredPosition = itemSlotBasePos[i] + new Vector2(dx, 0f);
            }
            else
            {
                itemSlotRts[i].anchoredPosition = itemSlotBasePos[i];
            }

            if (itemSlotFlashes[i] != null && itemSlotFlashes[i].color.a > 0.005f)
            {
                Color c = itemSlotFlashes[i].color;
                c.a = Mathf.MoveTowards(c.a, 0f, udt * 2.4f);
                itemSlotFlashes[i].color = c;
            }
        }
    }

    private void UpdateEnemyStructure(float dt)
    {
        if (hasBossHud || enemyStructGroup == null) return;

        Transform focus = player.LockedTarget != null ? player.LockedTarget : player.TargetEnemy;
        SparringEnemy sparring = focus != null ? focus.GetComponent<SparringEnemy>() : null;
        DesertEnemyController combatEnemy = (sparring == null && focus != null) ? focus.GetComponent<DesertEnemyController>() : null;

        // Also keep displaying the most recently struck living combat enemy for 4.5s even without hard Lock-On!
        if (combatEnemy == null && sparring == null)
        {
            var recent = DesertEnemyController.LastDamagedEnemy;
            if (recent != null && !recent.IsDead && (Time.time - DesertEnemyController.LastDamagedTime) <= 4.5f)
            {
                combatEnemy = recent;
            }
        }

        if (combatEnemy != null && !combatEnemy.IsDead)
        {
            float hpNorm = combatEnemy.HPNormalized;
            if (lastTrackedEnemy != combatEnemy)
            {
                lastTrackedEnemy = combatEnemy;
                enemyHpTrail = hpNorm;
                lastEnemyHpRatio = hpNorm;
                enemyHpTrailDelay = 0f;
            }
            else if (hpNorm < lastEnemyHpRatio - 0.001f)
            {
                enemyHpTrailDelay = 0.24f;
            }
            lastEnemyHpRatio = hpNorm;
            if (enemyHpTrailDelay > 0f) enemyHpTrailDelay -= dt;
            else enemyHpTrail = Mathf.MoveTowards(enemyHpTrail, hpNorm, dt * 1.1f);
            if (enemyHpTrail < hpNorm) enemyHpTrail = hpNorm;

            bool showCombat = player.IsLockedOn || combatEnemy.StructureNormalized > 0.01f || hpNorm < 0.999f || combatEnemy == DesertEnemyController.LastDamagedEnemy;
            enemyStructGroup.alpha = Mathf.MoveTowards(enemyStructGroup.alpha, showCombat ? 1f : 0f, dt * 9f);
            if (enemyHpFrameObj != null && !enemyHpFrameObj.activeSelf) enemyHpFrameObj.SetActive(true);
            if (enemyHpFill != null)
            {
                enemyHpFill.fillAmount = hpNorm;
                enemyHpFill.color = Color.Lerp(Vermilion, Crimson, hpNorm);
            }
            if (enemyHpTrailFill != null) enemyHpTrailFill.fillAmount = enemyHpTrail;
            if (enemyStructFill != null)
            {
                enemyStructFill.fillAmount = combatEnemy.StructureNormalized;
                enemyStructFill.color = combatEnemy.IsGuardBroken
                    ? new Color(1.0f, 0.90f, 0.35f)
                    : Color.Lerp(new Color(0.95f, 0.58f, 0.22f), Vermilion, combatEnemy.StructureNormalized);
            }
            if (enemyStructName != null)
            {
                enemyStructName.text = $"{combatEnemy.DisplayName}  ·  {Mathf.CeilToInt(combatEnemy.HP)}/{Mathf.CeilToInt(combatEnemy.MaxHP)}";
            }
            return;
        }

        if (enemyHpFrameObj != null && enemyHpFrameObj.activeSelf) enemyHpFrameObj.SetActive(false);

        bool show = sparring != null && (player.IsLockedOn || sparring.StructureNormalized > 0.01f);
        enemyStructGroup.alpha = Mathf.MoveTowards(enemyStructGroup.alpha, show ? 1f : 0f, dt * 7f);
        if (sparring != null && enemyStructGroup.alpha > 0.01f)
        {
            enemyStructFill.fillAmount = sparring.StructureNormalized;
            enemyStructFill.color = Color.Lerp(new Color(0.95f, 0.58f, 0.22f), Vermilion, sparring.StructureNormalized);
            enemyStructName.text = LocalizationService.Get("hudSparringDummy");
        }
    }

    private void UpdateBreakCallout(float dt)
    {
        if (breakCalloutGroup == null) return;
        if (breakCalloutTimer <= 0f)
        {
            if (breakCalloutGroup.alpha > 0f) breakCalloutGroup.alpha = 0f;
            return;
        }
        breakCalloutTimer = Mathf.Max(0f, breakCalloutTimer - dt);
        float n = 1f - (breakCalloutTimer / 1.15f);
        float alpha = n < 0.14f ? (n / 0.14f) : (n > 0.65f ? (1f - (n - 0.65f) / 0.35f) : 1f);
        breakCalloutGroup.alpha = Mathf.Clamp01(alpha);
        float sc = n < 0.18f ? Mathf.Lerp(1.28f, 1.0f, n / 0.18f) : 1.0f;
        breakCalloutRt.localScale = Vector3.one * sc;
    }

    private void UpdateGoldPickupAnimation(float udt)
    {
        if (goldDeltaGroup == null || goldDeltaRt == null) return;

        bool hasPendingGain = goldDeltaPending > 0 || displayedGold < targetGold - 0.01f;
        if (hasPendingGain)
        {
            goldDeltaGroup.alpha = Mathf.MoveTowards(goldDeltaGroup.alpha, 1f, udt * 9f);
            Vector2 pos = goldDeltaRt.anchoredPosition;
            pos.x = Mathf.MoveTowards(pos.x, 0f, udt * 120f);
            goldDeltaRt.anchoredPosition = pos;

            if (goldDeltaHoldTimer > 0f)
            {
                goldDeltaHoldTimer = Mathf.Max(0f, goldDeltaHoldTimer - udt);
            }
            else if (displayedGold < targetGold)
            {
                float step = Mathf.Max(goldRollSpeed, 30f) * udt;
                displayedGold = Mathf.MoveTowards(displayedGold, targetGold, step);
                int shown = Mathf.RoundToInt(displayedGold);
                if (goldText != null) goldText.text = $"{shown:N0}";

                if (shown >= targetGold)
                {
                    displayedGold = targetGold;
                    if (goldText != null) goldText.text = $"{targetGold:N0}";
                    goldBounceTimer = 0.24f;
                    goldDeltaFadeTimer = 0.45f;
                    goldDeltaPending = 0;
                }
            }
            else
            {
                goldDeltaFadeTimer = 0.45f;
                goldDeltaPending = 0;
            }
        }
        else if (goldDeltaFadeTimer > 0f)
        {
            goldDeltaFadeTimer = Mathf.Max(0f, goldDeltaFadeTimer - udt);
        }
        else if (goldDeltaGroup.alpha > 0.001f)
        {
            goldDeltaGroup.alpha = Mathf.MoveTowards(goldDeltaGroup.alpha, 0f, udt * 3.5f);
        }
    }

    public void RefreshInventoryVisuals()
    {
        if (rootCanvas == null) return;

        int curGold = PlayerInventoryService.Gold;
        if (lastGoldSeen < 0)
        {
            lastGoldSeen = curGold;
            targetGold = curGold;
            displayedGold = curGold;
            goldDeltaPending = 0;
            if (goldText != null) goldText.text = $"{curGold:N0}";
            if (goldDeltaGroup != null) goldDeltaGroup.alpha = 0f;
        }
        else if (curGold > lastGoldSeen)
        {
            int delta = curGold - lastGoldSeen;
            lastGoldSeen = curGold;
            targetGold = curGold;
            goldDeltaPending += delta;
            goldDeltaHoldTimer = 0.65f;
            goldDeltaFadeTimer = 0f;
            float remaining = Mathf.Max(1f, targetGold - displayedGold);
            goldRollSpeed = Mathf.Max(35f, remaining / 0.60f);

            if (goldDeltaText != null) goldDeltaText.text = $"+{goldDeltaPending:N0}";
            if (goldDeltaRt != null && (goldDeltaGroup == null || goldDeltaGroup.alpha < 0.05f))
            {
                goldDeltaRt.anchoredPosition = new Vector2(18f, 6f);
            }
            goldBounceTimer = 0.22f;
        }
        else if (curGold < lastGoldSeen)
        {
            lastGoldSeen = curGold;
            targetGold = curGold;
            displayedGold = curGold;
            goldDeltaPending = 0;
            if (goldText != null) goldText.text = $"{curGold:N0}";
        }

        // 4 Quick-Item slots
        for (int i = 0; i < 4; i++)
        {
            var slot = PlayerInventoryService.GetConsumable(i);
            bool hasAny = slot.Count > 0;
            Color accent = ItemIconRenderer.GetConsumableAccent(i);
            if (itemCountTexts[i] != null)
            {
                itemCountTexts[i].text = slot.Count.ToString();
                itemCountTexts[i].color = hasAny ? Bone : new Color(0.68f, 0.34f, 0.30f, 0.92f);
            }
            if (itemSlotBorders[i] != null)
            {
                itemSlotBorders[i].color = hasAny ? Bone : InkRim;
            }
            if (itemSlotAccentBars[i] != null)
            {
                itemSlotAccentBars[i].color = new Color(accent.r, accent.g, accent.b, hasAny ? 0.88f : 0.22f);
            }
            if (itemSlotIconGroups[i] != null)
            {
                itemSlotIconGroups[i].alpha = hasAny ? 1f : 0.32f;
            }
        }

        // 2 Equipped Relic Medallions
        var equipped = new List<AccessoryUpgradeUI.AccessoryEntry>(2);
        var all = PlayerInventoryService.Accessories;
        for (int i = 0; i < all.Count && equipped.Count < 2; i++)
        {
            if (all[i].isOwned && all[i].isEquipped) equipped.Add(all[i]);
        }
        for (int s = 0; s < 2; s++)
        {
            if (relicBorders[s] == null) continue;
            if (s < equipped.Count)
            {
                var acc = equipped[s];
                Sprite art = acc.artwork != null ? acc.artwork : acc.icon;
                relicBorders[s].color = acc.level >= 6 ? Vermilion : Bone;
                relicArts[s].gameObject.SetActive(art != null);
                if (art != null) relicArts[s].sprite = art;
                relicLevels[s].gameObject.SetActive(true);
                relicLevels[s].text = $"+{acc.level}";
                relicEmptyMarks[s].SetActive(art == null);
            }
            else
            {
                relicBorders[s].color = InkRim;
                relicArts[s].gameObject.SetActive(false);
                relicLevels[s].gameObject.SetActive(false);
                relicEmptyMarks[s].SetActive(true);
            }
        }
    }

    private void RefreshKeybindLabels()
    {
        string inv = KeybindRebindService.GetDisplayLabel("Inventory", "Tab");

        for (int i = 0; i < 4; i++)
        {
            if (itemKeyTexts[i] == null) continue;
            itemKeyTexts[i].text = KeybindRebindService.GetDisplayLabel($"Item{i + 1}", (i + 1).ToString());
        }
        for (int i = 0; i < skillSlotWidgets.Length; i++)
        {
            var w = skillSlotWidgets[i];
            if (w?.KeycapText != null)
            {
                w.KeycapText.text = KeybindRebindService.GetDisplayLabel($"Skill{i + 1}", DefaultSkillKeys[i]);
            }
        }
        if (cornerHintText != null)
        {
            cornerHintText.text = string.Format(LocalizationService.Get("hudCornerHintFmt"), inv);
        }
        if (relicHeaderText != null)
        {
            relicHeaderText.text = string.Format(LocalizationService.Get("hudRelicsHeader"), inv);
        }
        if (breakCalloutText != null)
        {
            breakCalloutText.text = LocalizationService.Get("hudGuardBreak");
        }
        if (buffIron?.NameText != null) buffIron.NameText.text = LocalizationService.Get("hudBuffIron");
        if (buffTiger?.NameText != null) buffTiger.NameText.text = LocalizationService.Get("hudBuffTiger");
        if (buffEmber?.NameText != null) buffEmber.NameText.text = LocalizationService.Get("hudBuffEmber");
        if (buffCrit?.NameText != null) buffCrit.NameText.text = LocalizationService.Get("hudBuffCrit");
    }

    public void RefreshSkillBarVisuals()
    {
        if (skillBarRoot == null) return;

        int activeCount = 0;
        for (int i = 0; i < skillSlotWidgets.Length; i++)
        {
            var w = skillSlotWidgets[i];
            if (w == null || w.Root == null) continue;

            SkillDefinitionSO def = PlayerSkillService.GetSkillInSlot(i);
            bool equipped = def != null;
            cachedSlotSkillIds[i] = equipped ? def.skillId : string.Empty;
            if (w.Root.activeSelf != equipped) w.Root.SetActive(equipped);

            if (!equipped) continue;
            activeCount++;

            if (w.KeycapText != null)
            {
                w.KeycapText.text = KeybindRebindService.GetDisplayLabel($"Skill{i + 1}", DefaultSkillKeys[i]);
            }

            bool hasIcon = def.icon != null;
            if (w.Icon != null)
            {
                w.Icon.gameObject.SetActive(hasIcon);
                if (hasIcon) w.Icon.sprite = def.icon;
            }
            if (w.Monogram != null)
            {
                w.Monogram.gameObject.SetActive(!hasIcon);
                if (!hasIcon)
                {
                    w.Monogram.text = string.IsNullOrEmpty(def.displayName)
                        ? DefaultSkillKeys[i]
                        : def.displayName.Substring(0, 1).ToUpperInvariant();
                }
            }
        }

        if (skillBarRoot.activeSelf != (activeCount > 0))
        {
            skillBarRoot.SetActive(activeCount > 0);
        }
    }

    private void UpdateSkillCooldowns(float udt)
    {
        if (skillBarRoot == null) return;

        // Detect external changes to PlayerSkillService even if a test swaps slots directly
        for (int i = 0; i < skillSlotWidgets.Length; i++)
        {
            SkillDefinitionSO def = PlayerSkillService.GetSkillInSlot(i);
            string id = def != null ? def.skillId : string.Empty;
            if (!string.Equals(cachedSlotSkillIds[i], id, System.StringComparison.Ordinal))
            {
                RefreshSkillBarVisuals();
                break;
            }
        }

        if (!skillBarRoot.activeSelf) return;

        for (int i = 0; i < skillSlotWidgets.Length; i++)
        {
            var w = skillSlotWidgets[i];
            if (w == null || w.Root == null || !w.Root.activeSelf) continue;

            float rem = 0f;
            float maxCd = 1f;
            SkillDefinitionSO def = PlayerSkillService.GetSkillInSlot(i);
            if (def != null) maxCd = Mathf.Max(0.25f, def.cooldown);

            if (player != null && i < player.SkillCount)
            {
                var slot = player.GetSkillSlot(i);
                rem = slot.CooldownRemaining;
                if (slot.Cooldown > 0.01f) maxCd = slot.Cooldown;
            }

            bool onCooldown = rem > 0.05f;
            if (w.CooldownSweep != null)
            {
                w.CooldownSweep.enabled = onCooldown;
                w.CooldownSweep.fillAmount = onCooldown ? Mathf.Clamp01(rem / Mathf.Max(0.25f, maxCd)) : 0f;
            }
            if (w.CooldownText != null)
            {
                if (w.CooldownText.gameObject.activeSelf != onCooldown)
                    w.CooldownText.gameObject.SetActive(onCooldown);
                w.CooldownText.text = onCooldown ? $"{rem:0.0}s" : string.Empty;
            }
            if (w.Icon != null)
            {
                w.Icon.color = onCooldown ? new Color(0.50f, 0.48f, 0.48f, 0.85f) : Color.white;
            }
            if (w.BottomAccent != null)
            {
                w.BottomAccent.color = onCooldown ? Ash : Vermilion;
            }

            if (w.PunchTimer > 0f)
            {
                w.PunchTimer = Mathf.Max(0f, w.PunchTimer - udt);
                float n = w.PunchTimer / 0.24f;
                w.Rect.localScale = Vector3.one * (1f + Mathf.Sin(n * Mathf.PI) * 0.14f);
            }
            else
            {
                w.Rect.localScale = Vector3.one;
            }

            if (w.Flash != null)
            {
                if (w.FlashAlpha > 0.005f)
                {
                    w.FlashAlpha = Mathf.MoveTowards(w.FlashAlpha, 0f, udt * 2.5f);
                    w.Flash.color = new Color(w.FlashColor.r, w.FlashColor.g, w.FlashColor.b, w.FlashAlpha);
                }
                else if (w.Flash.color.a > 0f)
                {
                    w.Flash.color = new Color(1f, 1f, 1f, 0f);
                }
            }
        }
    }

    // =====================================================================
    // Ink & Ember Canvas Construction
    // =====================================================================
    private void EnsureCanvas()
    {
        if (rootCanvas != null) return;

        ZenithInkTheme.ResolveFonts(ref headerFont, ref bodyFont);
        if (brushDividerSprite == null) brushDividerSprite = ZenithInkTheme.GetBrushDividerSprite();
        if (sunCoinSprite == null) sunCoinSprite = ZenithInkTheme.GetSunCoinSprite();
        if (emberGlowSprite == null) emberGlowSprite = ZenithInkTheme.GetEmberGlowSprite();
        if (vignetteSprite == null) vignetteSprite = ZenithInkTheme.GetVignetteSprite();

        var cGo = new GameObject("GameplayHudCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        cGo.transform.SetParent(transform, false);
        rootCanvas = cGo.GetComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.sortingOrder = 40;

        var scaler = cGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        rootGroup = cGo.GetComponent<CanvasGroup>();
        rootGroup.interactable = false;
        rootGroup.blocksRaycasts = false;
        var rootRt = cGo.GetComponent<RectTransform>();

        // Diegetic outer-edge vignette breath (behind HUD bars, 0% center obstruction)
        Sprite activeVig = vignetteSprite != null ? vignetteSprite : CreateProceduralEdgeVignetteSprite();
        lensPulseImage = MakeImg(rootRt, "LensBreathVignette", new Color(1f, 1f, 1f, 0f), activeVig);
        Stretch(lensPulseImage.rectTransform);

        if (!hasBossHud)
        {
            BuildTopLeftMicroHint(rootRt);
            BuildTopCenterEnemyStructure(rootRt);
            BuildTopCenterSolarFlareBanner(rootRt);
            BuildBottomLeftVitals(rootRt);
        }
        BuildBottomCenterSkillBar(rootRt);
        BuildBottomRightQuickItems(rootRt);
        BuildGuardBreakCallout(rootRt);
        RefreshSkillBarVisuals();
        RefreshKeybindLabels();
        ApplyHudScale();
    }

    private static Sprite cachedProceduralVignette;

    private static Sprite CreateProceduralEdgeVignetteSprite()
    {
        if (cachedProceduralVignette != null) return cachedProceduralVignette;
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[size * size];
        float invHalf = 2f / size;
        for (int y = 0; y < size; y++)
        {
            float ny = (y + 0.5f) * invHalf - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) * invHalf - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                // Keep inner 65% completely clear (alpha = 0), smooth outer-corner glow only!
                float edge = Mathf.Clamp01((r - 0.65f) / 0.62f);
                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(edge * edge * 255f), 0, 255);
                px[y * size + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        cachedProceduralVignette = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return cachedProceduralVignette;
    }

    private void BuildTopLeftMicroHint(RectTransform root)
    {
        // Clean, zero-overlap whisper-subtle micro-hint tucked quietly along bottom-center safe margin
        var holder = new GameObject("CornerHintPill", typeof(RectTransform));
        holder.transform.SetParent(root, false);
        var pRt = holder.GetComponent<RectTransform>();
        pRt.anchorMin = pRt.anchorMax = new Vector2(0.5f, 0f);
        pRt.pivot = new Vector2(0.5f, 0f);
        pRt.anchoredPosition = new Vector2(0f, 12f);
        pRt.sizeDelta = new Vector2(640f, 22f);

        cornerHintText = MakeTxt(pRt, "CornerHint", bodyFont, 12f, new Color(Bone.r, Bone.g, Bone.b, 0.48f), TextAlignmentOptions.Center, FontStyles.Normal);
        cornerHintText.textWrappingMode = TextWrappingModes.NoWrap;
        var shadow = cornerHintText.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
        shadow.effectDistance = new Vector2(1f, -1f);
        Stretch(cornerHintText.rectTransform, 0f, 0f);
    }

    private static Sprite GetSolidFillSprite()
    {
        if (cachedSolidFillSprite != null) return cachedSolidFillSprite;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        cachedSolidFillSprite = Sprite.Create(tex, new Rect(0f, 0f, 2f, 2f), new Vector2(0.5f, 0.5f));
        return cachedSolidFillSprite;
    }

    private void BuildTopCenterEnemyStructure(RectTransform root)
    {
        Sprite solid = GetSolidFillSprite();

        var go = new GameObject("EnemyStructureBar", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(root, false);
        enemyStructGroup = go.GetComponent<CanvasGroup>();
        enemyStructGroup.alpha = 0f;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -24f);
        rt.sizeDelta = new Vector2(380f, 52f);

        enemyStructName = MakeTxt(rt, "Name", headerFont != null ? headerFont : bodyFont, 17f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        enemyStructName.characterSpacing = 3.0f;
        enemyStructName.rectTransform.anchorMin = new Vector2(0f, 1f);
        enemyStructName.rectTransform.anchorMax = new Vector2(1f, 1f);
        enemyStructName.rectTransform.pivot = new Vector2(0.5f, 1f);
        enemyStructName.rectTransform.sizeDelta = new Vector2(0f, 22f);

        // Enemy HP bar with delayed bone damage trail (shown for DesertEnemyController, hidden for Dojo SparringEnemy)
        var hpBorder = MakeImg(rt, "HpFrame", InkRim, solid);
        enemyHpFrameObj = hpBorder.gameObject;
        hpBorder.rectTransform.anchorMin = new Vector2(0f, 0f);
        hpBorder.rectTransform.anchorMax = new Vector2(1f, 0f);
        hpBorder.rectTransform.pivot = new Vector2(0.5f, 0f);
        hpBorder.rectTransform.anchoredPosition = new Vector2(0f, 12f);
        hpBorder.rectTransform.sizeDelta = new Vector2(0f, 14f);

        var hpBg = MakeImg(hpBorder.rectTransform, "Bg", InkBg, solid);
        Stretch(hpBg.rectTransform, 1.5f, 1.5f);

        enemyHpTrailFill = MakeImg(hpBg.rectTransform, "HpTrail", Bone, barDelaySprite != null ? barDelaySprite : solid);
        enemyHpTrailFill.type = Image.Type.Filled;
        enemyHpTrailFill.fillMethod = Image.FillMethod.Horizontal;
        enemyHpTrailFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        enemyHpTrailFill.fillAmount = 1f;
        Stretch(enemyHpTrailFill.rectTransform);

        enemyHpFill = MakeImg(hpBg.rectTransform, "HpFill", Crimson, barFillSprite != null ? barFillSprite : solid);
        enemyHpFill.type = Image.Type.Filled;
        enemyHpFill.fillMethod = Image.FillMethod.Horizontal;
        enemyHpFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        enemyHpFill.fillAmount = 1f;
        Stretch(enemyHpFill.rectTransform);
        enemyHpFrameObj.SetActive(false);

        // Enemy Structure bar underneath
        var border = MakeImg(rt, "Frame", InkRim, solid);
        border.rectTransform.anchorMin = new Vector2(0f, 0f);
        border.rectTransform.anchorMax = new Vector2(1f, 0f);
        border.rectTransform.pivot = new Vector2(0.5f, 0f);
        border.rectTransform.sizeDelta = new Vector2(0f, 9f);

        var bg = MakeImg(border.rectTransform, "Bg", InkBg, solid);
        Stretch(bg.rectTransform, 1.5f, 1.5f);

        enemyStructFill = MakeImg(bg.rectTransform, "Fill", Vermilion, structFillSprite != null ? structFillSprite : solid);
        enemyStructFill.type = Image.Type.Filled;
        enemyStructFill.fillMethod = Image.FillMethod.Horizontal;
        enemyStructFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        enemyStructFill.fillAmount = 0f;
        Stretch(enemyStructFill.rectTransform);
    }

    private void BuildBottomLeftVitals(RectTransform root)
    {
        vitalsRoot = new GameObject("BottomLeftVitals", typeof(RectTransform));
        vitalsRoot.transform.SetParent(root, false);
        var vRt = vitalsRoot.GetComponent<RectTransform>();
        vitalsRect = vRt;
        vRt.anchorMin = vRt.anchorMax = new Vector2(0f, 0f);
        vRt.pivot = new Vector2(0f, 0f);
        vRt.anchoredPosition = new Vector2(34f, 28f);
        vRt.sizeDelta = new Vector2(468f, 134f);

        // Unified Ink & Ember obsidian backing plate enclosing Relic Sockets + HP/Structure bars
        var backingBorder = MakeImg(vRt, "VitalsBacking", InkBg);
        ZenithInkTheme.ApplyInkCard(backingBorder, InkBg, sliced: true);
        var bRt = backingBorder.rectTransform;
        bRt.anchorMin = bRt.anchorMax = new Vector2(0f, 0f);
        bRt.pivot = new Vector2(0f, 0f);
        bRt.anchoredPosition = Vector2.zero;
        bRt.sizeDelta = new Vector2(464f, 84f);

        var backingFill = MakeImg(bRt, "Bg", new Color(0.036f, 0.034f, 0.044f, 0.35f));
        Stretch(backingFill.rectTransform, 1f, 1f);

        var leftSeal = ZenithInkTheme.AddInkSplashAccent(backingFill.rectTransform, new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.90f), 2.5f);

        // Active Buff timer badges row above VitalsBacking
        var buffRow = new GameObject("BuffRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        buffRow.transform.SetParent(vRt, false);
        var brRt = buffRow.GetComponent<RectTransform>();
        brRt.anchorMin = brRt.anchorMax = new Vector2(0f, 0f);
        brRt.pivot = new Vector2(0f, 0f);
        brRt.anchoredPosition = new Vector2(132f, 90f);
        brRt.sizeDelta = new Vector2(540f, 30f);
        var hlg = buffRow.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 8f;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childAlignment = TextAnchor.MiddleLeft;

        buffIron = CreateBuffBadge(brRt, "KIM CHUNG", Bone);
        buffTiger = CreateBuffBadge(brRt, "BẠCH HỔ", Jade);
        buffEmber = CreateBuffBadge(brRt, "LIỆT DIỄM", Vermilion);
        buffCrit = CreateBuffBadge(brRt, "PHẢN KÍCH", Cinder);
        buffSunScorched = CreateBuffBadge(brRt, LocalizationService.Get("sunburnScorchedBadge"), Vermilion);
        buffSunburned = CreateBuffBadge(brRt, LocalizationService.Get("sunburnOverheatBadge"), SolarBlaze);
        buffCooled = CreateBuffBadge(brRt, LocalizationService.Get("sunburnCooledBadge"), CoolAqua);

        // Label clarifying what the 2 Relic Sockets are + how to open Inventory
        relicHeaderText = MakeTxt(vRt, "RelicHeader", bodyFont, 10.5f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        relicHeaderText.characterSpacing = 1.4f;
        var rhRt = relicHeaderText.rectTransform;
        rhRt.anchorMin = rhRt.anchorMax = new Vector2(0f, 0f);
        rhRt.pivot = new Vector2(0f, 0f);
        rhRt.anchoredPosition = new Vector2(10f, 62f);
        rhRt.sizeDelta = new Vector2(112f, 17f);

        // 2 Equipped Relic Medallion Sockets on left of bars
        BuildRelicSockets(vRt, new Vector2(10f, 8f), 52f, 8f);

        // HP bar
        hpFrameBorder = MakeImg(vRt, "HpBorder", InkRim);
        ZenithInkTheme.ApplyInkCard(hpFrameBorder, InkRim, sliced: true);
        var hbRt = hpFrameBorder.rectTransform;
        hbRt.anchorMin = hbRt.anchorMax = new Vector2(0f, 0f);
        hbRt.pivot = new Vector2(0f, 0f);
        hbRt.anchoredPosition = new Vector2(132f, 30f);
        hbRt.sizeDelta = new Vector2(318f, 22f);

        var hpBg = MakeImg(hbRt, "Bg", InkBg);
        Stretch(hpBg.rectTransform, 2f, 2f);

        hpTrailFill = MakeImg(hpBg.rectTransform, "Trail", Bone, barDelaySprite != null ? barDelaySprite : GetSolidFillSprite());
        hpTrailFill.type = Image.Type.Filled;
        hpTrailFill.fillMethod = Image.FillMethod.Horizontal;
        hpTrailFill.fillAmount = 1f;
        Stretch(hpTrailFill.rectTransform);

        hpMainFill = MakeImg(hpBg.rectTransform, "Fill", Crimson, barFillSprite != null ? barFillSprite : GetSolidFillSprite());
        hpMainFill.type = Image.Type.Filled;
        hpMainFill.fillMethod = Image.FillMethod.Horizontal;
        hpMainFill.fillAmount = 1f;
        Stretch(hpMainFill.rectTransform);

        hpHealFlash = MakeImg(hpBg.rectTransform, "HealFlash", new Color(Jade.r, Jade.g, Jade.b, 0f));
        Stretch(hpHealFlash.rectTransform);

        hpValueText = MakeTxt(vRt, "HpVal", bodyFont, 15f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        var hvRt = hpValueText.rectTransform;
        hvRt.anchorMin = hvRt.anchorMax = new Vector2(0f, 0f);
        hvRt.pivot = new Vector2(0f, 0f);
        hvRt.anchoredPosition = new Vector2(134f, 54f);
        hvRt.sizeDelta = new Vector2(200f, 20f);

        // Structure bar underneath HP
        var sBorder = MakeImg(vRt, "StructBorder", InkRim);
        structGroupRt = sBorder.rectTransform;
        structGroupRt.anchorMin = structGroupRt.anchorMax = new Vector2(0f, 0f);
        structGroupRt.pivot = new Vector2(0f, 0f);
        structBasePos = new Vector2(132f, 13f);
        structGroupRt.anchoredPosition = structBasePos;
        structGroupRt.sizeDelta = new Vector2(254f, 10f);

        var sBg = MakeImg(structGroupRt, "Bg", InkBg);
        Stretch(sBg.rectTransform, 1.5f, 1.5f);

        structFill = MakeImg(sBg.rectTransform, "Fill", Bone, structFillSprite != null ? structFillSprite : GetSolidFillSprite());
        structFill.type = Image.Type.Filled;
        structFill.fillMethod = Image.FillMethod.Horizontal;
        structFill.fillAmount = 0f;
        Stretch(structFill.rectTransform);

        // Thin Sunburn gauge tucked cleanly beneath Structure bar (hidden unless Sunburn is active)
        sunburnBorder = MakeImg(vRt, "SunburnBorder", InkRim);
        sunburnGroupObj = sunburnBorder.gameObject;
        sunburnGroupRt = sunburnBorder.rectTransform;
        sunburnGroupRt.anchorMin = sunburnGroupRt.anchorMax = new Vector2(0f, 0f);
        sunburnGroupRt.pivot = new Vector2(0f, 0f);
        sunburnBasePos = new Vector2(132f, 2f);
        sunburnGroupRt.anchoredPosition = sunburnBasePos;
        sunburnGroupRt.sizeDelta = new Vector2(220f, 6f);

        var sbBg = MakeImg(sunburnGroupRt, "Bg", InkBg);
        Stretch(sbBg.rectTransform, 1f, 1f);

        sunburnFill = MakeImg(sbBg.rectTransform, "Fill", SolarAmber, structFillSprite != null ? structFillSprite : GetSolidFillSprite());
        sunburnFill.type = Image.Type.Filled;
        sunburnFill.fillMethod = Image.FillMethod.Horizontal;
        sunburnFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        sunburnFill.fillAmount = 0f;
        Stretch(sunburnFill.rectTransform);

        sunburnStatusText = MakeTxt(sunburnGroupRt, "Status", bodyFont, 10.5f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        sunburnStatusText.textWrappingMode = TextWrappingModes.NoWrap;
        var stRt = sunburnStatusText.rectTransform;
        stRt.anchorMin = stRt.anchorMax = new Vector2(1f, 0.5f);
        stRt.pivot = new Vector2(0f, 0.5f);
        stRt.anchoredPosition = new Vector2(8f, 0f);
        stRt.sizeDelta = new Vector2(240f, 18f);

        sunburnGroupObj.SetActive(false);
    }

    private void BuildTopCenterSolarFlareBanner(RectTransform root)
    {
        var go = new GameObject("SolarFlareBanner", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(root, false);
        solarFlareGroup = go.GetComponent<CanvasGroup>();
        solarFlareGroup.alpha = 0f;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -72f);
        rt.sizeDelta = new Vector2(440f, 28f);

        var bg = MakeImg(rt, "Bg", new Color(0.045f, 0.032f, 0.025f, 0.78f));
        Stretch(bg.rectTransform);

        solarFlareAccent = MakeImg(rt, "BottomLine", Vermilion, brushDividerSprite);
        solarFlareAccent.rectTransform.anchorMin = new Vector2(0.06f, 0f);
        solarFlareAccent.rectTransform.anchorMax = new Vector2(0.94f, 0f);
        solarFlareAccent.rectTransform.sizeDelta = new Vector2(0f, 2f);

        solarFlareText = MakeTxt(rt, "Label", bodyFont, 13f, SolarAmber, TextAlignmentOptions.Center, FontStyles.Bold);
        solarFlareText.characterSpacing = 2.2f;
        Stretch(solarFlareText.rectTransform, 10f, 0f);
    }

    private void BuildRelicSockets(RectTransform parent, Vector2 origin, float size, float spacing)
    {
        for (int i = 0; i < 2; i++)
        {
            var border = MakeImg(parent, $"RelicSocket_{i}", InkRim);
            ZenithInkTheme.ApplyInkCard(border, InkRim, sliced: true);
            var rt = border.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = origin + new Vector2(i * (size + spacing), 0f);
            rt.sizeDelta = new Vector2(size, size);

            var bg = MakeImg(rt, "Bg", SlotBg);
            Stretch(bg.rectTransform, 1.5f, 1.5f);

            var art = MakeImg(bg.rectTransform, "Art", Color.white);
            art.preserveAspect = true;
            Stretch(art.rectTransform, 3f, 3f);
            art.gameObject.SetActive(false);

            // Carved Roman numeral (I / II) so empty relic sockets read unmistakably
            var roman = MakeTxt(
                bg.rectTransform,
                "EmptyRoman",
                headerFont != null ? headerFont : bodyFont,
                Mathf.Max(12f, size * 0.34f),
                new Color(Soft.r, Soft.g, Soft.b, 0.50f),
                TextAlignmentOptions.Center,
                FontStyles.Bold);
            roman.text = i == 0 ? "I" : "II";
            Stretch(roman.rectTransform);

            var lv = MakeTxt(bg.rectTransform, "Lv", bodyFont, 10.5f, Cinder, TextAlignmentOptions.BottomRight, FontStyles.Bold);
            Stretch(lv.rectTransform, 3f, 2f);
            lv.gameObject.SetActive(false);

            relicBorders[i] = border;
            relicArts[i] = art;
            relicLevels[i] = lv;
            relicEmptyMarks[i] = roman.gameObject;
        }
    }

    private BuffBadge CreateBuffBadge(RectTransform parent, string shortTitle, Color color)
    {
        var border = MakeImg(parent, $"Buff_{shortTitle}", new Color(color.r, color.g, color.b, 0.82f));
        border.rectTransform.sizeDelta = new Vector2(126f, 25f);

        var bg = MakeImg(border.rectTransform, "Bg", InkBg);
        Stretch(bg.rectTransform, 1.2f, 1.2f);

        var bar = MakeImg(bg.rectTransform, "Bar", new Color(color.r, color.g, color.b, 0.34f), GetSolidFillSprite());
        bar.type = Image.Type.Filled;
        bar.fillMethod = Image.FillMethod.Horizontal;
        bar.fillOrigin = (int)Image.OriginHorizontal.Left;
        Stretch(bar.rectTransform);

        var dot = MakeImg(bg.rectTransform, "Dot", color);
        dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        dot.rectTransform.anchoredPosition = new Vector2(9f, 0f);
        dot.rectTransform.sizeDelta = new Vector2(6f, 6f);
        dot.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        var txt = MakeTxt(bg.rectTransform, "Lbl", bodyFont, 10.5f, Bone, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        txt.text = shortTitle;
        txt.rectTransform.anchorMin = Vector2.zero; txt.rectTransform.anchorMax = Vector2.one;
        txt.rectTransform.offsetMin = new Vector2(18f, 0f); txt.rectTransform.offsetMax = new Vector2(-34f, 0f);

        var tm = MakeTxt(bg.rectTransform, "Time", bodyFont, 10.5f, color, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        tm.textWrappingMode = TextWrappingModes.NoWrap;
        tm.rectTransform.anchorMin = Vector2.zero; tm.rectTransform.anchorMax = Vector2.one;
        tm.rectTransform.offsetMin = Vector2.zero; tm.rectTransform.offsetMax = new Vector2(-6f, 0f);

        border.gameObject.SetActive(false);
        return new BuffBadge { Root = border.gameObject, BarFill = bar, TimeText = tm, NameText = txt };
    }

    private void BuildBottomCenterSkillBar(RectTransform root)
    {
        var barGo = new GameObject("EquippedSkillBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        barGo.transform.SetParent(root, false);
        skillBarRoot = barGo;
        skillBarRect = barGo.GetComponent<RectTransform>();
        skillBarRect.anchorMin = skillBarRect.anchorMax = new Vector2(0.5f, 0f);
        skillBarRect.pivot = new Vector2(0.5f, 0f);
        skillBarRect.anchoredPosition = new Vector2(36f, 28f);
        skillBarRect.sizeDelta = new Vector2(496f, 64f);

        var hlg = barGo.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 8f;
        hlg.childAlignment = TextAnchor.LowerCenter;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        Sprite solid = ZenithInkTheme.GetSolidSprite();

        for (int i = 0; i < skillSlotWidgets.Length; i++)
        {
            var slotGo = new GameObject($"SkillSlot_{i}", typeof(RectTransform), typeof(Image));
            slotGo.transform.SetParent(skillBarRect, false);
            var rt = slotGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(54f, 54f);

            var bgImg = slotGo.GetComponent<Image>();
            bgImg.raycastTarget = false;
            ZenithInkTheme.ApplyInkCard(bgImg, SlotBg, sliced: true);

            var bottomAccent = MakeImg(rt, "BottomAccent", Vermilion, solid);
            bottomAccent.rectTransform.anchorMin = new Vector2(0f, 0f);
            bottomAccent.rectTransform.anchorMax = new Vector2(1f, 0f);
            bottomAccent.rectTransform.pivot = new Vector2(0.5f, 0f);
            bottomAccent.rectTransform.anchoredPosition = Vector2.zero;
            bottomAccent.rectTransform.sizeDelta = new Vector2(0f, 2.5f);

            var iconImg = MakeImg(rt, "Icon", Color.white);
            iconImg.preserveAspect = true;
            Stretch(iconImg.rectTransform, 5f, 6f);

            var mono = MakeTxt(rt, "Monogram", headerFont != null ? headerFont : bodyFont, 20f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(mono.rectTransform, 4f, 4f);
            mono.gameObject.SetActive(false);

            var sweep = MakeImg(rt, "CooldownSweep", new Color(0.02f, 0.02f, 0.03f, 0.78f), solid);
            sweep.type = Image.Type.Filled;
            sweep.fillMethod = Image.FillMethod.Radial360;
            sweep.fillOrigin = (int)Image.Origin360.Top;
            sweep.fillClockwise = false;
            sweep.fillAmount = 0f;
            sweep.enabled = false;
            Stretch(sweep.rectTransform, 1.5f, 1.5f);

            var cdTxt = MakeTxt(rt, "CooldownText", bodyFont, 15f, Cinder, TextAlignmentOptions.Center, FontStyles.Bold);
            cdTxt.textWrappingMode = TextWrappingModes.NoWrap;
            Stretch(cdTxt.rectTransform, 2f, 2f);
            cdTxt.gameObject.SetActive(false);

            var kc = MakeImg(rt, "Keycap", InkBg, solid);
            kc.rectTransform.anchorMin = kc.rectTransform.anchorMax = new Vector2(0f, 1f);
            kc.rectTransform.pivot = new Vector2(0f, 1f);
            kc.rectTransform.sizeDelta = new Vector2(20f, 17f);

            var kcTxt = MakeTxt(kc.rectTransform, "Key", bodyFont, 11f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
            kcTxt.textWrappingMode = TextWrappingModes.NoWrap;
            kcTxt.enableAutoSizing = true;
            kcTxt.fontSizeMin = 8.5f;
            kcTxt.fontSizeMax = 11f;
            kcTxt.text = DefaultSkillKeys[i];
            Stretch(kcTxt.rectTransform, 1f, 0f);

            var flash = MakeImg(rt, "Flash", new Color(1f, 1f, 1f, 0f), solid);
            Stretch(flash.rectTransform);

            slotGo.SetActive(false);
            skillSlotWidgets[i] = new SkillSlotWidget
            {
                Root = slotGo,
                Rect = rt,
                Background = bgImg,
                BottomAccent = bottomAccent,
                Icon = iconImg,
                Monogram = mono,
                CooldownSweep = sweep,
                CooldownText = cdTxt,
                KeycapText = kcTxt,
                Flash = flash,
                BasePos = rt.anchoredPosition
            };
        }
    }

    private void BuildBottomRightQuickItems(RectTransform root)
    {
        var container = new GameObject("BottomRightQuickItems", typeof(RectTransform));
        container.transform.SetParent(root, false);
        var cRt = container.GetComponent<RectTransform>();
        quickItemsRect = cRt;
        cRt.anchorMin = cRt.anchorMax = new Vector2(1f, 0f);
        cRt.pivot = new Vector2(1f, 0f);
        cRt.anchoredPosition = new Vector2(-34f, 28f);
        cRt.sizeDelta = new Vector2(336f, 118f);

        // If BossHUDController is present (LavaBossArena), place buff badges & relic sockets compactly above quick-items
        if (hasBossHud)
        {
            BuildRelicSockets(cRt, new Vector2(0f, 82f), 34f, 6f);
            var buffRow = new GameObject("BuffRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            buffRow.transform.SetParent(cRt, false);
            var brRt = buffRow.GetComponent<RectTransform>();
            brRt.anchorMin = brRt.anchorMax = new Vector2(1f, 0f);
            brRt.pivot = new Vector2(1f, 0f);
            brRt.anchoredPosition = new Vector2(0f, 124f);
            brRt.sizeDelta = new Vector2(540f, 26f);
            var hlg = buffRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childAlignment = TextAnchor.MiddleRight;
            buffIron = CreateBuffBadge(brRt, "KIM CHUNG", Bone);
            buffTiger = CreateBuffBadge(brRt, "BẠCH HỔ", Jade);
            buffEmber = CreateBuffBadge(brRt, "LIỆT DIỄM", Vermilion);
            buffCrit = CreateBuffBadge(brRt, "PHẢN KÍCH", Cinder);
        }

        // Torn-paper Gold Sun-Coin obsidian pill above the 4 quick-item slots
        var goldBorder = MakeImg(cRt, "GoldPill", new Color(0.055f, 0.052f, 0.064f, 0.92f));
        ZenithInkTheme.ApplyTornPaperCard(goldBorder, new Color(0.055f, 0.052f, 0.064f, 0.92f));
        goldGroupRt = goldBorder.rectTransform;
        goldGroupRt.anchorMin = goldGroupRt.anchorMax = new Vector2(1f, 1f);
        goldGroupRt.pivot = new Vector2(1f, 1f);
        goldGroupRt.anchoredPosition = new Vector2(0f, 0f);
        goldGroupRt.sizeDelta = new Vector2(162f, 38f);

        var coinHolder = new GameObject("Coin", typeof(RectTransform));
        coinHolder.transform.SetParent(goldGroupRt, false);
        var chRt = coinHolder.GetComponent<RectTransform>();
        chRt.anchorMin = chRt.anchorMax = new Vector2(0f, 0.5f);
        chRt.pivot = new Vector2(0f, 0.5f);
        chRt.anchoredPosition = new Vector2(12f, 0f);
        chRt.sizeDelta = new Vector2(22f, 22f);
        ItemIconRenderer.BuildGoldIcon(chRt, sunCoinSprite);

        goldText = MakeTxt(goldGroupRt, "GoldVal", bodyFont, 18f, Cinder, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        goldText.rectTransform.anchorMin = Vector2.zero;
        goldText.rectTransform.anchorMax = Vector2.one;
        goldText.rectTransform.offsetMin = new Vector2(36f, 0f);
        goldText.rectTransform.offsetMax = new Vector2(-14f, 0f);

        // Elden Ring-style torn-paper gold gain popup right above the Gold pill (no side bar)
        var deltaBorder = MakeImg(cRt, "GoldDeltaPopup", new Color(0.055f, 0.052f, 0.064f, 0.92f));
        ZenithInkTheme.ApplyTornPaperCard(deltaBorder, new Color(0.055f, 0.052f, 0.064f, 0.92f));
        goldDeltaRt = deltaBorder.rectTransform;
        goldDeltaRt.anchorMin = goldDeltaRt.anchorMax = new Vector2(1f, 1f);
        goldDeltaRt.pivot = new Vector2(1f, 0f);
        goldDeltaRt.anchoredPosition = new Vector2(0f, 6f);
        goldDeltaRt.sizeDelta = new Vector2(132f, 30f);
        goldDeltaGroup = deltaBorder.gameObject.AddComponent<CanvasGroup>();
        goldDeltaGroup.alpha = 0f;
        goldDeltaGroup.interactable = false;
        goldDeltaGroup.blocksRaycasts = false;

        goldDeltaText = MakeTxt(goldDeltaRt, "DeltaVal", bodyFont, 15.5f, new Color(0.98f, 0.84f, 0.42f, 1f), TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        goldDeltaText.rectTransform.anchorMin = Vector2.zero;
        goldDeltaText.rectTransform.anchorMax = Vector2.one;
        goldDeltaText.rectTransform.offsetMin = new Vector2(12f, 0f);
        goldDeltaText.rectTransform.offsetMax = new Vector2(-14f, 0f);
        goldDeltaText.text = string.Empty;

        // 4 Unified Ink & Ember Quick-Item Slots (74x74, spacing 12 -> 332px total)
        const float slotSize = 74f;
        const float gap = 12f;
        for (int i = 0; i < 4; i++)
        {
            Color accent = ItemIconRenderer.GetConsumableAccent(i);
            var border = MakeImg(cRt, $"QuickItem_{i}", InkRim);
            ZenithInkTheme.ApplyInkCard(border, InkRim, sliced: true);
            var rt = border.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            Vector2 basePos = new Vector2(slotSize * 0.5f + i * (slotSize + gap), slotSize * 0.5f);
            rt.anchoredPosition = basePos;
            rt.sizeDelta = new Vector2(slotSize, slotSize);

            var bg = MakeImg(rt, "Bg", new Color(0.055f, 0.052f, 0.064f, 0.94f));
            Stretch(bg.rectTransform, 1.5f, 1.5f);

            // Crisp 3px bottom accent bar identifying item element cleanly without neon borders
            var accentBar = MakeImg(bg.rectTransform, "AccentBar", new Color(accent.r, accent.g, accent.b, 0.88f));
            accentBar.rectTransform.anchorMin = new Vector2(0f, 0f);
            accentBar.rectTransform.anchorMax = new Vector2(1f, 0f);
            accentBar.rectTransform.pivot = new Vector2(0.5f, 0f);
            accentBar.rectTransform.anchoredPosition = Vector2.zero;
            accentBar.rectTransform.sizeDelta = new Vector2(0f, 3f);

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasGroup));
            iconGo.transform.SetParent(bg.rectTransform, false);
            var icRt = iconGo.GetComponent<RectTransform>();
            Stretch(icRt, 6f, 7f);
            ItemIconRenderer.BuildConsumableIcon(icRt, i);

            // Dynamic corner keycap [1]-[4] (top-left)
            var kc = MakeImg(bg.rectTransform, "Keycap", new Color(0.03f, 0.028f, 0.036f, 0.94f));
            kc.rectTransform.anchorMin = kc.rectTransform.anchorMax = new Vector2(0f, 1f);
            kc.rectTransform.pivot = new Vector2(0f, 1f);
            kc.rectTransform.sizeDelta = new Vector2(22f, 19f);
            var kt = MakeTxt(kc.rectTransform, "K", bodyFont, 12f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(kt.rectTransform);

            // Dark readability backing behind count pill (bottom-right)
            var cntChip = MakeImg(bg.rectTransform, "CountChip", new Color(0.03f, 0.028f, 0.036f, 0.88f));
            cntChip.rectTransform.anchorMin = cntChip.rectTransform.anchorMax = new Vector2(1f, 0f);
            cntChip.rectTransform.pivot = new Vector2(1f, 0f);
            cntChip.rectTransform.anchoredPosition = new Vector2(-2f, 4f);
            cntChip.rectTransform.sizeDelta = new Vector2(25f, 19f);
            var cnt = MakeTxt(cntChip.rectTransform, "Count", bodyFont, 15f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(cnt.rectTransform);

            // Flash overlay on use / empty shake
            var flash = MakeImg(bg.rectTransform, "Flash", new Color(1f, 1f, 1f, 0f));
            Stretch(flash.rectTransform);

            itemSlotRts[i] = rt;
            itemSlotBasePos[i] = basePos;
            itemSlotBorders[i] = border;
            itemSlotAccentBars[i] = accentBar;
            itemSlotFlashes[i] = flash;
            itemSlotIconGroups[i] = iconGo.GetComponent<CanvasGroup>();
            itemKeyTexts[i] = kt;
            itemCountTexts[i] = cnt;
        }
    }

    private void BuildGuardBreakCallout(RectTransform root)
    {
        var go = new GameObject("GuardBreakCallout", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(root, false);
        breakCalloutGroup = go.GetComponent<CanvasGroup>();
        breakCalloutGroup.alpha = 0f;
        breakCalloutRt = go.GetComponent<RectTransform>();
        breakCalloutRt.anchorMin = breakCalloutRt.anchorMax = new Vector2(0.5f, 0.72f);
        breakCalloutRt.sizeDelta = new Vector2(420f, 64f);

        breakCalloutText = MakeTxt(breakCalloutRt, "Text", headerFont != null ? headerFont : bodyFont, 38f, Vermilion, TextAlignmentOptions.Center, FontStyles.Bold);
        breakCalloutText.characterSpacing = 6f;
        breakCalloutText.text = "PHÁ THẾ";
        Stretch(breakCalloutText.rectTransform);

        var div = MakeImg(breakCalloutRt, "Line", new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.7f), brushDividerSprite);
        div.rectTransform.anchorMin = new Vector2(0.18f, 0f);
        div.rectTransform.anchorMax = new Vector2(0.82f, 0f);
        div.rectTransform.sizeDelta = new Vector2(0f, 2.5f);
    }

    private static Image MakeImg(Transform parent, string name, Color col, Sprite sp = null)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = col;
        img.raycastTarget = false;
        if (sp != null) img.sprite = sp;
        return img;
    }

    private static TextMeshProUGUI MakeTxt(Transform parent, string name, TMP_FontAsset font, float size, Color col, TextAlignmentOptions align, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        TMP_FontAsset resolved = font != null ? font : ZenithInkTheme.BodyFont;
        if (resolved != null) t.font = resolved;
        t.fontSize = size;
        t.color = col;
        t.alignment = align;
        t.fontStyle = style;
        t.richText = true;
        t.raycastTarget = false;
        return t;
    }

    private static void Stretch(RectTransform rt, float px = 0f, float py = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(px, py);
        rt.offsetMax = new Vector2(-px, -py);
    }
}
