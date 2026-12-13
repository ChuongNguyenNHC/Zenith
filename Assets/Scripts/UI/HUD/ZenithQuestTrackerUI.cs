using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Auto-spawned Ink &amp; Ember Quest Card &amp; 3D Floating Waypoint HUD tracker.
/// Zero scene edits required: spawns automatically when a PlayerController is present,
/// sits cleanly beneath CornerHintPill (top-left) clear of VitalsBacking at 130%+ HUD scale,
/// and fades cleanly during Cinema Mode, Cutscenes, Pause, Inventory, and Master NPC panels.
/// </summary>
public sealed class ZenithQuestTrackerUI : MonoBehaviour
{
    public static ZenithQuestTrackerUI Instance { get; private set; }

    // Ink & Ember Palette (sourced from ZenithInkTheme — zero ForgedGold borders)
    private static readonly Color ObsidianFill = ZenithInkTheme.ObsidianPanel;
    private static readonly Color InkRim = ZenithInkTheme.InkRimSubtle;
    private static readonly Color Vermilion = ZenithInkTheme.Vermilion;
    private static readonly Color Bone = ZenithInkTheme.BoneIvory;
    private static readonly Color Soft = ZenithInkTheme.SoftBone;
    private static readonly Color BadgeBg = ZenithInkTheme.ObsidianSlot;

    private const float WaypointScreenMargin = 64f;
    private const float WaypointFadeDistance = 4.0f;
    private const float WaypointHideDistance = 1.5f;
    private const float MasterProximityAdvanceDistance = 3.5f;

    private static readonly Vector3 Stage1HighlandExit = new Vector3(0f, 0f, 160f);
    private static readonly Vector3 Stage2SundialSummit = new Vector3(0f, 19.5f, 170f);
    private static readonly Vector3 Stage2WaystationFallback = new Vector3(-114f, 6.5f, -76f);

    private Canvas rootCanvas;
    private RectTransform rootRect;
    private CanvasGroup rootGroup;

    // Top-Left Quest Card
    private RectTransform questCardRect;
    private TMP_Text titleText;
    private TMP_Text objectiveText;
    private TMP_Text distanceBadgeText;

    // 3D Floating Waypoint Marker
    private RectTransform waypointRect;
    private CanvasGroup waypointGroup;
    private RectTransform waypointDiamondRect;
    private TMP_Text waypointDistText;
    private bool waypointPosInitialized;

    // Cached Scene Entities
    private PlayerController player;
    private PlayerSunburnController sunburn;
    private MasterNpcInteractable masterNpc;
    private BossArenaPortalInteractable bossPortal;
    private LavaBossController lavaBoss;
    private SundialGnomonRotator sundialLandmark;
    private LootChest[] sceneChests;
    private SparringEnemy[] sparringEnemies;
    private SunShadeCanopy[] shadeCanopies;
    private WaterJarInteractable[] waterJars;

    private string activeSceneName;
    private float sceneEnterTime;
    private Vector3 initialPlayerPos;
    private bool hasInitialPos;
    private float cacheRefreshTimer;

    // Progression State
    private bool hasSpokenToMaster;
    private bool hasExperiencedShade;
    private int currentStepIndex;

    // Active Objective Output
    private string currentTitle = string.Empty;
    private string currentObjective = string.Empty;
    private bool hasWorldTarget;
    private Vector3 worldTargetPos;
    private float worldTargetYOffset = 1.6f;
    private string customBadgeOverride;

    public RectTransform QuestCardRect => questCardRect;
    public RectTransform WaypointRect => waypointRect;
    public bool IsHudVisible => rootGroup != null && rootGroup.alpha > 0.05f;
    public bool IsWaypointVisible => waypointGroup != null && waypointGroup.alpha > 0.05f;
    public int CurrentStepIndex => currentStepIndex;
    public string CurrentQuestTitle => currentTitle;
    public string CurrentObjectiveText => currentObjective;
    public string CurrentDistanceText => distanceBadgeText != null ? distanceBadgeText.text : string.Empty;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterSceneAutoSpawn()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        TryAutoSpawnForActiveScene();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance != null)
        {
            Instance.OnSceneChanged(scene.name);
        }
        TryAutoSpawnForActiveScene();
    }

    private static void TryAutoSpawnForActiveScene()
    {
        if (Instance != null) return;
        if (FindAnyObjectByType<ZenithQuestTrackerUI>(FindObjectsInactive.Include) != null) return;
        if (FindAnyObjectByType<PlayerController>() == null) return;

        var go = new GameObject("ZenithQuestTrackerUI_Auto");
        go.AddComponent<ZenithQuestTrackerUI>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        BuildCanvas();
        OnSceneChanged(SceneManager.GetActiveScene().name);
    }

    private void OnEnable()
    {
        PlayerInventoryService.OnInventoryChanged += HandleStateEvent;
        PlayerSkillService.OnSkillsChanged += HandleStateEvent;
        ZenithProgressionState.OnProgressionChanged += HandleStateEvent;
        GameSettingsService.OnSettingsChanged += HandleStateEvent;
        LocalizationService.OnLanguageChanged += HandleStateEvent;
        SubscribeMasterEvent();
        EvaluateObjective();
    }

    private void OnDisable()
    {
        PlayerInventoryService.OnInventoryChanged -= HandleStateEvent;
        PlayerSkillService.OnSkillsChanged -= HandleStateEvent;
        ZenithProgressionState.OnProgressionChanged -= HandleStateEvent;
        GameSettingsService.OnSettingsChanged -= HandleStateEvent;
        LocalizationService.OnLanguageChanged -= HandleStateEvent;
        UnsubscribeMasterEvent();
    }

    private void OnDestroy()
    {
        UnsubscribeMasterEvent();
        if (Instance == this) Instance = null;
    }

    private void OnSceneChanged(string sceneName)
    {
        activeSceneName = sceneName ?? string.Empty;
        sceneEnterTime = Time.unscaledTime;
        hasInitialPos = false;
        hasSpokenToMaster = ZenithProgressionState.HasSpokenToMasterStory;
        hasExperiencedShade = ZenithProgressionState.HasExperiencedStage2Shade;
        waypointPosInitialized = false;
        currentStepIndex = 0;

        UnsubscribeMasterEvent();
        RefreshSceneCache();
        SubscribeMasterEvent();
        EvaluateObjective();
    }

    private void RefreshSceneCache()
    {
        player = FindAnyObjectByType<PlayerController>();
        sunburn = player != null ? player.Sunburn : FindAnyObjectByType<PlayerSunburnController>();
        if (player != null && !hasInitialPos)
        {
            initialPlayerPos = player.transform.position;
            hasInitialPos = true;
        }

        masterNpc = FindAnyObjectByType<MasterNpcInteractable>();
        bossPortal = FindAnyObjectByType<BossArenaPortalInteractable>();
        lavaBoss = FindAnyObjectByType<LavaBossController>();
        sundialLandmark = FindAnyObjectByType<SundialGnomonRotator>();
        sceneChests = FindObjectsByType<LootChest>(FindObjectsSortMode.None);
        sparringEnemies = FindObjectsByType<SparringEnemy>(FindObjectsSortMode.None);
        shadeCanopies = FindObjectsByType<SunShadeCanopy>(FindObjectsSortMode.None);
        waterJars = FindObjectsByType<WaterJarInteractable>(FindObjectsSortMode.None);
    }

    private void SubscribeMasterEvent()
    {
        if (masterNpc != null)
        {
            masterNpc.OnInteractRequested -= HandleMasterInteracted;
            masterNpc.OnInteractRequested += HandleMasterInteracted;
        }
    }

    private void UnsubscribeMasterEvent()
    {
        if (masterNpc != null)
        {
            masterNpc.OnInteractRequested -= HandleMasterInteracted;
        }
    }

    private void HandleMasterInteracted()
    {
        hasSpokenToMaster = true;
        EvaluateObjective();
    }

    private void HandleStateEvent()
    {
        EvaluateObjective();
    }

    private void Update()
    {
        cacheRefreshTimer -= Time.unscaledDeltaTime;
        if (player == null || cacheRefreshTimer <= 0f)
        {
            cacheRefreshTimer = 0.6f;
            if (player == null)
            {
                RefreshSceneCache();
                SubscribeMasterEvent();
            }
        }

        if (rootGroup == null) return;

        bool hidden =
            IntroCutscenePlayer.IsPlaying ||
            PauseMenuController.IsPaused ||
            PlayerController.IsInventoryOpenAny ||
            MasterNpcDialogueUI.IsOpen ||
            MasterSkillLearnUI.IsOpen ||
            AccessoryUpgradeUI.IsOpen ||
            player == null ||
            (player.Health != null && player.Health.IsDead);

        float udt = Time.unscaledDeltaTime;
        rootGroup.alpha = Mathf.MoveTowards(rootGroup.alpha, hidden ? 0f : 1f, udt * 10f);

        if (player == null) return;

        UpdateProgressionFlags();
        EvaluateObjective();

        if (!hidden && rootGroup.alpha > 0.01f)
        {
            UpdateDistanceReadout();
            UpdateWaypointMarker(udt);
        }
    }

    private void UpdateProgressionFlags()
    {
        if (player == null) return;

        if (!hasInitialPos)
        {
            initialPlayerPos = player.transform.position;
            hasInitialPos = true;
        }

        if (!hasSpokenToMaster)
        {
            if (ZenithProgressionState.HasSpokenToMasterStory)
            {
                hasSpokenToMaster = true;
            }
        }

        if (!hasExperiencedShade && string.Equals(activeSceneName, "Stage2_SunburnRidge", System.StringComparison.OrdinalIgnoreCase))
        {
            if (ZenithProgressionState.HasExperiencedStage2Shade)
            {
                hasExperiencedShade = true;
            }
            else
            {
                if (sunburn == null) sunburn = player.Sunburn != null ? player.Sunburn : FindAnyObjectByType<PlayerSunburnController>();

                float movedFromSpawn = Vector3.Distance(player.transform.position, initialPlayerPos);
                bool inShadeOrCooled = sunburn != null && sunburn.IsActive && (!sunburn.IsExposedToSun || sunburn.IsCooled);
                bool advancedUpRidge = player.transform.position.z > -95f;
                float elapsed = Time.unscaledTime - sceneEnterTime;

                if ((inShadeOrCooled && (movedFromSpawn > 8f || elapsed > 4f)) || advancedUpRidge)
                {
                    hasExperiencedShade = true;
                    ZenithProgressionState.MarkExperiencedStage2Shade(notify: false);
                }
            }
        }
    }

    private void EvaluateObjective()
    {
        bool isEn = GameSettingsService.Data?.languageCode == "en";
        string invKey = KeybindRebindService.GetDisplayLabel("Inventory", "Tab");

        hasWorldTarget = false;
        worldTargetPos = Vector3.zero;
        worldTargetYOffset = 1.6f;
        customBadgeOverride = null;

        string trackedQuest = ZenithProgressionState.TrackedQuestId;

        if (string.Equals(trackedQuest, ZenithProgressionState.QuestSideRelics, System.StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(activeSceneName, "LavaBossArena", System.StringComparison.OrdinalIgnoreCase))
        {
            int opened = Mathf.Min(4, PlayerInventoryService.OpenedChestCount);
            currentTitle = isEn ? "VALLEY RELICS [J]" : "DI VẬT SƠN TRANG [J]";
            LootChest nearestChest = FindNearestUnopenedChest();
            if (nearestChest != null)
            {
                currentStepIndex = opened + 1;
                currentObjective = isEn
                    ? $"Open Ancient Relic Chests ({opened}/4)"
                    : $"Mở Rương Cổ Vật ({opened}/4)";
                hasWorldTarget = true;
                worldTargetPos = nearestChest.transform.position;
                worldTargetYOffset = 1.25f;
            }
            else
            {
                currentStepIndex = 4;
                currentObjective = isEn
                    ? $"Attune your Relics [{invKey}]"
                    : $"Trang bị Cổ Vật mạnh nhất [{invKey}]";
                customBadgeOverride = $"{opened}/4";
            }
            if (titleText != null) titleText.text = currentTitle;
            if (objectiveText != null) objectiveText.text = currentObjective;
            return;
        }

        if (string.Equals(trackedQuest, ZenithProgressionState.QuestSideMastery, System.StringComparison.OrdinalIgnoreCase) &&
            masterNpc != null)
        {
            int learned = PlayerSkillService.LearnedCount;
            int total = Mathf.Max(6, PlayerSkillService.AllSkills.Count);
            currentTitle = isEn ? "MARTIAL PATH [J]" : "VÕ ĐẠO SƯ MÔN [J]";
            currentStepIndex = learned + 1;
            currentObjective = isEn
                ? $"Learn Martial Techniques from SuFu ({learned}/{total})"
                : $"Học chiêu thức tại Sư Phụ ({learned}/{total})";
            hasWorldTarget = true;
            worldTargetPos = masterNpc.transform.position;
            worldTargetYOffset = 2.3f;
            if (titleText != null) titleText.text = currentTitle;
            if (objectiveText != null) objectiveText.text = currentObjective;
            return;
        }

        if (string.Equals(activeSceneName, "Stage1_MountainForest", System.StringComparison.OrdinalIgnoreCase))
        {
            currentTitle = isEn ? "MOUNTAIN SANCTUARY [J]" : "SƠN TRANG TĨNH MỊCH [J]";

            if (!ZenithProgressionState.HasSpokenToMasterStory && masterNpc != null)
            {
                currentStepIndex = 1;
                currentObjective = isEn
                    ? "Speak with Master SuFu at the Teahouse [E]"
                    : "Nói chuyện với Sư Phụ tại Trà Thất [E]";
                hasWorldTarget = true;
                worldTargetPos = masterNpc.transform.position;
                worldTargetYOffset = 2.3f;
            }
            else if (PlayerInventoryService.OwnedAccessoryCount > 0 && PlayerInventoryService.EquippedCount <= 0)
            {
                currentStepIndex = 2;
                currentObjective = isEn
                    ? $"Equip Jade Pendant in Relics [{invKey}]"
                    : $"Trang bị Ngọc Bội trong Phụ Kiện [{invKey}]";
                hasWorldTarget = false;
                customBadgeOverride = $"[{invKey}]";
            }
            else if (PlayerInventoryService.OpenedChestCount <= 0)
            {
                currentStepIndex = 3;
                currentObjective = isEn
                    ? "Search for an Ancient Relic Chest"
                    : "Tìm & mở Rương Cổ Vật quanh sơn trang";
                LootChest nearestChest = FindNearestUnopenedChest();
                if (nearestChest != null)
                {
                    hasWorldTarget = true;
                    worldTargetPos = nearestChest.transform.position;
                    worldTargetYOffset = 1.25f;
                }
            }
            else
            {
                currentStepIndex = 4;
                currentObjective = isEn
                    ? "Ascend deeper beyond the mist"
                    : "Tiến sâu vào làn sương đỉnh núi";
                hasWorldTarget = true;
                worldTargetPos = bossPortal != null ? bossPortal.transform.position : Stage1HighlandExit;
                worldTargetYOffset = bossPortal != null ? 2.4f : 2.0f;
            }
        }
        else if (string.Equals(activeSceneName, "Stage2_SunburnRidge", System.StringComparison.OrdinalIgnoreCase))
        {
            currentTitle = isEn ? "BENEATH THE ZENITH SUN [J]" : "DƯỚI ÁNH THIÊN ĐỈNH [J]";

            if (!hasExperiencedShade)
            {
                currentStepIndex = 1;
                currentObjective = isEn
                    ? "Brave the scorching sun & seek shade"
                    : "Vượt nắng thiêu đốt, tìm bóng râm";
                hasWorldTarget = true;
                worldTargetPos = FindNearestStage2Shelter();
                worldTargetYOffset = 2.0f;
            }
            else
            {
                currentStepIndex = 2;
                currentObjective = isEn
                    ? "Reach the Sundial Summit"
                    : "Tiến về Thiên Đỉnh Đài";
                hasWorldTarget = true;
                worldTargetPos = sundialLandmark != null ? sundialLandmark.transform.position : Stage2SundialSummit;
                worldTargetYOffset = 2.8f;
            }
        }
        else if (string.Equals(activeSceneName, "ZenithUnity", System.StringComparison.OrdinalIgnoreCase))
        {
            currentTitle = isEn ? "DOJO TRAINING" : "LUYỆN VÕ ĐƯỜNG";

            bool readyForPortal = PlayerInventoryService.EquippedCount > 0 && PlayerInventoryService.OpenedChestCount > 0 && bossPortal != null;
            if (!readyForPortal)
            {
                currentStepIndex = 1;
                currentObjective = isEn
                    ? $"Practice Combos, Parry, & Relics [{invKey}]"
                    : $"Luyện Liên Hoàn, Phản Đòn & Cổ Vật [{invKey}]";
                Transform trainingTarget = FindDojoTrainingTarget();
                if (trainingTarget != null)
                {
                    hasWorldTarget = true;
                    worldTargetPos = trainingTarget.position;
                    worldTargetYOffset = 2.1f;
                }
                else
                {
                    customBadgeOverride = $"[{invKey}]";
                }
            }
            else
            {
                currentStepIndex = 2;
                currentObjective = isEn
                    ? "Approach the Crucible Gate when ready"
                    : "Tiến đến Hỏa Ngục Đài khi sẵn sàng";
                hasWorldTarget = true;
                worldTargetPos = bossPortal.transform.position;
                worldTargetYOffset = 2.4f;
            }
        }
        else if (string.Equals(activeSceneName, "Stage2_SunburnGym", System.StringComparison.OrdinalIgnoreCase))
        {
            currentTitle = isEn ? "SOLAR TRIAL GYM" : "PHÒNG THỬ LIỆT NHẬT";
            currentStepIndex = 1;
            currentObjective = isEn
                ? "Test Sunburn exposure, shade & arches"
                : "Thử nghiệm Liệt Nhật, bóng râm & cổng vòm";
            hasWorldTarget = false;
            customBadgeOverride = "GYM";
        }
        else if (string.Equals(activeSceneName, "LavaBossArena", System.StringComparison.OrdinalIgnoreCase))
        {
            currentTitle = isEn ? "THE CRUCIBLE" : "HỎA NGỤC ĐÀI";
            bool bossDead = lavaBoss != null && lavaBoss.State == LavaBossController.Mode.Dead;
            currentStepIndex = bossDead ? 2 : 1;
            currentObjective = bossDead
                ? (isEn ? "The Crucible grows still" : "Hỏa Ngục Đài đã tĩnh lặng")
                : (isEn ? "Stand firm against the Magma Titan" : "Đứng vững trước Nham Ma");
            hasWorldTarget = false;
            customBadgeOverride = bossDead ? (isEn ? "DONE" : "XONG") : "BOSS";
        }
        else
        {
            currentTitle = isEn ? "ZENITH" : "THIÊN ĐỈNH";
            currentStepIndex = 1;
            currentObjective = isEn ? "Explore the surroundings" : "Khám phá khu vực xung quanh";
            hasWorldTarget = false;
            customBadgeOverride = "—";
        }

        if (titleText != null) titleText.text = currentTitle;
        if (objectiveText != null) objectiveText.text = currentObjective;
    }

    private LootChest FindNearestUnopenedChest()
    {
        if (sceneChests == null || sceneChests.Length == 0 || player == null) return null;

        LootChest bestUnlocked = null;
        float bestUnlockedDistSq = float.PositiveInfinity;
        LootChest bestAny = null;
        float bestAnyDistSq = float.PositiveInfinity;
        Vector3 pPos = player.transform.position;

        for (int i = 0; i < sceneChests.Length; i++)
        {
            LootChest chest = sceneChests[i];
            if (chest == null || chest.IsOpened) continue;
            float dSq = (chest.transform.position - pPos).sqrMagnitude;
            if (!chest.IsLocked && dSq < bestUnlockedDistSq)
            {
                bestUnlockedDistSq = dSq;
                bestUnlocked = chest;
            }
            if (dSq < bestAnyDistSq)
            {
                bestAnyDistSq = dSq;
                bestAny = chest;
            }
        }

        return bestUnlocked != null ? bestUnlocked : bestAny;
    }

    private Vector3 FindNearestStage2Shelter()
    {
        if (player == null) return Stage2WaystationFallback;

        Vector3 pPos = player.transform.position;
        Vector3 bestPos = Stage2WaystationFallback;
        float bestDistSq = float.PositiveInfinity;
        bool foundAny = false;

        if (shadeCanopies != null)
        {
            for (int i = 0; i < shadeCanopies.Length; i++)
            {
                if (shadeCanopies[i] == null) continue;
                Vector3 cPos = shadeCanopies[i].transform.position;
                float dSq = (cPos - pPos).sqrMagnitude;
                if (dSq > 16f && dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestPos = cPos;
                    foundAny = true;
                }
            }
        }

        if (waterJars != null)
        {
            for (int i = 0; i < waterJars.Length; i++)
            {
                if (waterJars[i] == null) continue;
                Vector3 wPos = waterJars[i].transform.position;
                float dSq = (wPos - pPos).sqrMagnitude;
                if (dSq > 16f && dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestPos = wPos;
                    foundAny = true;
                }
            }
        }

        return foundAny ? bestPos : Stage2WaystationFallback;
    }

    private Transform FindDojoTrainingTarget()
    {
        if (player == null) return masterNpc != null ? masterNpc.transform : null;

        Vector3 pPos = player.transform.position;
        if (sparringEnemies != null && sparringEnemies.Length > 0)
        {
            SparringEnemy nearest = null;
            float bestSq = float.PositiveInfinity;
            for (int i = 0; i < sparringEnemies.Length; i++)
            {
                var enemy = sparringEnemies[i];
                if (enemy == null || !enemy.gameObject.activeInHierarchy) continue;
                float dSq = (enemy.transform.position - pPos).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    nearest = enemy;
                }
            }
            if (nearest != null) return nearest.transform;
        }

        if (masterNpc != null) return masterNpc.transform;
        return bossPortal != null ? bossPortal.transform : null;
    }

    private void UpdateDistanceReadout()
    {
        if (distanceBadgeText == null) return;

        if (!hasWorldTarget || player == null)
        {
            distanceBadgeText.text = string.IsNullOrEmpty(customBadgeOverride) ? "—" : customBadgeOverride;
            distanceBadgeText.color = Bone;
            return;
        }

        float dist = Vector3.Distance(player.transform.position, worldTargetPos);
        int meters = Mathf.Max(0, Mathf.RoundToInt(dist));
        distanceBadgeText.text = $"{meters}m";
        distanceBadgeText.color = dist <= WaypointFadeDistance ? Vermilion : Bone;
    }

    private void UpdateWaypointMarker(float udt)
    {
        if (waypointGroup == null || waypointRect == null || rootRect == null) return;

        Camera cam = Camera.main;
        if (!hasWorldTarget || cam == null || player == null)
        {
            waypointGroup.alpha = Mathf.MoveTowards(waypointGroup.alpha, 0f, udt * 10f);
            return;
        }

        float dist = Vector3.Distance(player.transform.position, worldTargetPos);
        float distAlpha = dist <= WaypointFadeDistance
            ? Mathf.Clamp01((dist - WaypointHideDistance) / (WaypointFadeDistance - WaypointHideDistance))
            : 1f;

        waypointGroup.alpha = Mathf.MoveTowards(waypointGroup.alpha, distAlpha, udt * 10f);
        if (waypointGroup.alpha <= 0.005f) return;

        Vector3 markerWorld = worldTargetPos + Vector3.up * worldTargetYOffset;
        Vector3 screenPos = cam.WorldToScreenPoint(markerWorld);

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            rootRect,
            new Vector2(screenPos.x, screenPos.y),
            null,
            out Vector2 localPt);

        Vector2 halfSize = rootRect.rect.size * 0.5f;
        float minX = -halfSize.x + WaypointScreenMargin;
        float maxX = halfSize.x - WaypointScreenMargin;
        float minY = -halfSize.y + WaypointScreenMargin;
        float maxY = halfSize.y - WaypointScreenMargin;

        if (screenPos.z < 0f)
        {
            localPt = -localPt;
            if (localPt.sqrMagnitude < 0.001f) localPt = Vector2.down;
            float tx = localPt.x > 0.001f ? maxX / localPt.x : (localPt.x < -0.001f ? minX / localPt.x : float.PositiveInfinity);
            float ty = localPt.y > 0.001f ? maxY / localPt.y : (localPt.y < -0.001f ? minY / localPt.y : float.PositiveInfinity);
            float t = Mathf.Min(tx, ty);
            if (!float.IsInfinity(t) && !float.IsNaN(t))
            {
                localPt *= t;
            }
        }

        localPt.x = Mathf.Clamp(localPt.x, minX, maxX);
        localPt.y = Mathf.Clamp(localPt.y, minY, maxY);

        if (!waypointPosInitialized)
        {
            waypointRect.anchoredPosition = localPt;
            waypointPosInitialized = true;
        }
        else
        {
            waypointRect.anchoredPosition = Vector2.Lerp(waypointRect.anchoredPosition, localPt, Mathf.Clamp01(udt * 18f));
        }

        if (waypointDistText != null)
        {
            waypointDistText.text = $"{Mathf.Max(0, Mathf.RoundToInt(dist))}m";
        }

        if (waypointDiamondRect != null)
        {
            float pulse = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 3.4f);
            waypointDiamondRect.localScale = Vector3.one * pulse;
        }
    }

    // =====================================================================
    // Ink & Ember Canvas Construction
    // =====================================================================
    private void BuildCanvas()
    {
        if (rootCanvas != null) return;
        ResolveFonts(out TMP_FontAsset headerFont, out TMP_FontAsset bodyFont);

        var cGo = new GameObject("QuestTrackerCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        cGo.transform.SetParent(transform, false);

        rootCanvas = cGo.GetComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.sortingOrder = 38;

        var scaler = cGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        rootGroup = cGo.GetComponent<CanvasGroup>();
        rootGroup.interactable = false;
        rootGroup.blocksRaycasts = false;

        rootRect = cGo.GetComponent<RectTransform>();

        BuildQuestCard(rootRect, headerFont, bodyFont);
        BuildWaypointMarker(rootRect, bodyFont);
    }

    private static Sprite cachedLeftGradientSprite;

    private static Sprite GetLeftGradientScrimSprite()
    {
        if (cachedLeftGradientSprite != null) return cachedLeftGradientSprite;
        const int w = 64, h = 8;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float vy = 1f - Mathf.Abs((y + 0.5f) / h * 2f - 1f);
            float vSoft = Mathf.SmoothStep(0.35f, 1f, vy);
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1);
                // Soft left-anchored ink mist that dissolves seamlessly to zero (zero hard black rectangle!)
                float hFade = Mathf.Pow(Mathf.Clamp01(1f - u), 1.55f);
                byte a = (byte)Mathf.RoundToInt(hFade * vSoft * 0.50f * 255f);
                px[y * w + x] = new Color32(10, 9, 12, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        cachedLeftGradientSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        return cachedLeftGradientSprite;
    }

    private static void AddSubtleDropShadow(TMP_Text txt, float alpha = 0.80f)
    {
        if (txt == null) return;
        var sh = txt.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, alpha);
        sh.effectDistance = new Vector2(1.2f, -1.2f);
    }

    private void BuildQuestCard(RectTransform root, TMP_FontAsset headerFont, TMP_FontAsset bodyFont)
    {
        // Zero-box AAA editorial quest objective (Ghost of Tsushima / SIFU style):
        // feather-soft translucent ink gradient wash + crisp 2px vertical vermilion hairline + drop-shadowed typography
        var wash = MakeImg(root, "QuestCard", Color.white);
        wash.sprite = GetLeftGradientScrimSprite();
        wash.type = Image.Type.Simple;
        questCardRect = wash.rectTransform;
        questCardRect.anchorMin = new Vector2(0f, 1f);
        questCardRect.anchorMax = new Vector2(0f, 1f);
        questCardRect.pivot = new Vector2(0f, 1f);
        questCardRect.anchoredPosition = new Vector2(36f, -30f);
        questCardRect.sizeDelta = new Vector2(400f, 70f);

        // Ultra-sleek 2px vertical vermilion brush hairline (no bulky box wall!)
        var accent = MakeImg(questCardRect, "AccentHairline", new Color(Vermilion.r, Vermilion.g, Vermilion.b, 0.88f));
        var aRt = accent.rectTransform;
        aRt.anchorMin = aRt.anchorMax = new Vector2(0f, 1f);
        aRt.pivot = new Vector2(0f, 1f);
        aRt.anchoredPosition = new Vector2(0f, -10f);
        aRt.sizeDelta = new Vector2(2f, 48f);

        // Row 1: Tracked uppercase sunlit parchment-gold header (crisp, airy, legible)
        titleText = MakeTxt(questCardRect, "QuestTitle", headerFont, 16.5f, new Color(0.88f, 0.81f, 0.66f, 0.96f), TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        titleText.characterSpacing = 1.9f;
        titleText.textWrappingMode = TextWrappingModes.NoWrap;
        titleText.overflowMode = TextOverflowModes.Ellipsis;
        AddSubtleDropShadow(titleText, 0.82f);
        var tRt = titleText.rectTransform;
        tRt.anchorMin = new Vector2(0f, 1f);
        tRt.anchorMax = new Vector2(1f, 1f);
        tRt.pivot = new Vector2(0f, 1f);
        tRt.offsetMin = new Vector2(14f, -32f);
        tRt.offsetMax = new Vector2(-74f, -8f);

        // Clean inline distance readout (NO ugly grey pill box!)
        distanceBadgeText = MakeTxt(questCardRect, "DistanceValue", bodyFont, 14.5f, new Color(Bone.r, Bone.g, Bone.b, 0.90f), TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        distanceBadgeText.textWrappingMode = TextWrappingModes.NoWrap;
        AddSubtleDropShadow(distanceBadgeText, 0.82f);
        var dRt = distanceBadgeText.rectTransform;
        dRt.anchorMin = new Vector2(1f, 1f);
        dRt.anchorMax = new Vector2(1f, 1f);
        dRt.pivot = new Vector2(1f, 1f);
        dRt.anchoredPosition = new Vector2(-12f, -10f);
        dRt.sizeDelta = new Vector2(62f, 22f);

        // Row 2: Delicate 5.5px rotated vermilion diamond + crisp warm-ivory active objective
        var bullet = MakeImg(questCardRect, "ObjectiveDiamond", Vermilion);
        var bRt = bullet.rectTransform;
        bRt.anchorMin = bRt.anchorMax = new Vector2(0f, 1f);
        bRt.pivot = new Vector2(0.5f, 0.5f);
        bRt.anchoredPosition = new Vector2(17f, -46f);
        bRt.sizeDelta = new Vector2(5.5f, 5.5f);
        bRt.localRotation = Quaternion.Euler(0f, 0f, 45f);

        objectiveText = MakeTxt(questCardRect, "ObjectiveText", bodyFont, 16f, new Color(0.96f, 0.94f, 0.90f, 1f), TextAlignmentOptions.TopLeft, FontStyles.Normal);
        objectiveText.textWrappingMode = TextWrappingModes.Normal;
        objectiveText.overflowMode = TextOverflowModes.Ellipsis;
        AddSubtleDropShadow(objectiveText, 0.88f);
        var oRt = objectiveText.rectTransform;
        oRt.anchorMin = new Vector2(0f, 0f);
        oRt.anchorMax = new Vector2(1f, 1f);
        oRt.offsetMin = new Vector2(28f, 6f);
        oRt.offsetMax = new Vector2(-10f, -35f);
    }

    private void BuildWaypointMarker(RectTransform root, TMP_FontAsset bodyFont)
    {
        var wpGo = new GameObject("WaypointMarker", typeof(RectTransform), typeof(CanvasGroup));
        wpGo.transform.SetParent(root, false);

        waypointRect = wpGo.GetComponent<RectTransform>();
        waypointRect.anchorMin = waypointRect.anchorMax = new Vector2(0.5f, 0.5f);
        waypointRect.pivot = new Vector2(0.5f, 0.5f);
        waypointRect.anchoredPosition = Vector2.zero;
        waypointRect.sizeDelta = new Vector2(78f, 64f);

        waypointGroup = wpGo.GetComponent<CanvasGroup>();
        waypointGroup.alpha = 0f;
        waypointGroup.interactable = false;
        waypointGroup.blocksRaycasts = false;

        // Rotated Ink & Ember bone diamond
        var outer = MakeImg(waypointRect, "DiamondOuter", Bone);
        waypointDiamondRect = outer.rectTransform;
        waypointDiamondRect.anchorMin = waypointDiamondRect.anchorMax = new Vector2(0.5f, 0.5f);
        waypointDiamondRect.pivot = new Vector2(0.5f, 0.5f);
        waypointDiamondRect.anchoredPosition = new Vector2(0f, 10f);
        waypointDiamondRect.sizeDelta = new Vector2(20f, 20f);
        waypointDiamondRect.localRotation = Quaternion.Euler(0f, 0f, 45f);

        var inner = MakeImg(waypointDiamondRect, "DiamondInner", ObsidianFill);
        Stretch(inner.rectTransform, 2f, 2f);

        var core = MakeImg(inner.rectTransform, "EmberCore", Vermilion);
        core.rectTransform.anchorMin = core.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        core.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        core.rectTransform.sizeDelta = new Vector2(7f, 7f);

        // Meter distance pill beneath diamond
        var distBorder = MakeImg(waypointRect, "DistancePill", InkRim);
        ZenithInkTheme.ApplyInkCard(distBorder, InkRim, sliced: true);
        var dpRt = distBorder.rectTransform;
        dpRt.anchorMin = dpRt.anchorMax = new Vector2(0.5f, 0.5f);
        dpRt.pivot = new Vector2(0.5f, 0.5f);
        dpRt.anchoredPosition = new Vector2(0f, -15f);
        dpRt.sizeDelta = new Vector2(54f, 20f);

        var distBg = MakeImg(dpRt, "Bg", new Color(0.035f, 0.031f, 0.047f, 0.86f));
        Stretch(distBg.rectTransform, 1f, 1f);

        waypointDistText = MakeTxt(distBg.rectTransform, "Meters", bodyFont, 12.5f, Bone, TextAlignmentOptions.Center, FontStyles.Bold);
        waypointDistText.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(waypointDistText.rectTransform, 2f, 0f);
    }

    private static void ResolveFonts(out TMP_FontAsset header, out TMP_FontAsset body)
    {
        header = null;
        body = null;
        ZenithInkTheme.ResolveFonts(ref header, ref body);
    }

    private static Image MakeImg(Transform parent, string name, Color col)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = col;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI MakeTxt(Transform parent, string name, TMP_FontAsset font, float size, Color col, TextAlignmentOptions align, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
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
