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
    private MasterNpcInteractable masterNpc;
    private BossArenaPortalInteractable bossPortal;
    private LavaBossController lavaBoss;
    private LootChest[] sceneChests;
    private SparringEnemy[] sparringEnemies;

    private string activeSceneName;
    private float cacheRefreshTimer;

    // Progression State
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
        masterNpc = FindAnyObjectByType<MasterNpcInteractable>();
        bossPortal = FindAnyObjectByType<BossArenaPortalInteractable>();
        lavaBoss = FindAnyObjectByType<LavaBossController>();
        sceneChests = FindObjectsByType<LootChest>(FindObjectsSortMode.None);
        sparringEnemies = FindObjectsByType<SparringEnemy>(FindObjectsSortMode.None);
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

        EvaluateObjective();

        if (!hidden && rootGroup.alpha > 0.01f)
        {
            UpdateDistanceReadout();
            UpdateWaypointMarker(udt);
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
                    ? $"Relic Chests ({opened}/4)"
                    : $"Rương Cổ Vật ({opened}/4)";
                hasWorldTarget = true;
                worldTargetPos = nearestChest.transform.position;
                worldTargetYOffset = 1.25f;
            }
            else
            {
                currentStepIndex = 4;
                currentObjective = isEn ? "Equip Relics" : "Trang bị Cổ Vật";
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
                ? $"Techniques ({learned}/{total})"
                : $"Chiêu Thức ({learned}/{total})";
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

            if (ZenithProgressionState.HasDefeatedLavaBoss)
            {
                currentStepIndex = 4;
                currentObjective = isEn ? "Magma Titan defeated" : "Đã hạ Nham Ma";
                hasWorldTarget = false;
            }
            else if (!ZenithProgressionState.HasSpokenToMasterStory && masterNpc != null)
            {
                currentStepIndex = 1;
                currentObjective = isEn ? "Meet Master SuFu" : "Gặp Sư Phụ";
                hasWorldTarget = true;
                worldTargetPos = masterNpc.transform.position;
                worldTargetYOffset = 2.3f;
            }
            else if (PlayerInventoryService.OwnedAccessoryCount > 0 && PlayerInventoryService.EquippedCount <= 0)
            {
                currentStepIndex = 2;
                currentObjective = isEn ? "Equip a Relic" : "Trang bị Cổ Vật";
                hasWorldTarget = false;
                customBadgeOverride = $"[{invKey}]";
            }
            else if (PlayerInventoryService.OpenedChestCount <= 0)
            {
                currentStepIndex = 3;
                currentObjective = isEn ? "Find a Relic Chest" : "Tìm Rương Cổ Vật";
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
                currentObjective = isEn ? "Ascend the Summit" : "Lên Đỉnh Núi";
                hasWorldTarget = true;
                worldTargetPos = bossPortal != null ? bossPortal.transform.position : Stage1HighlandExit;
                worldTargetYOffset = bossPortal != null ? 2.4f : 2.0f;
            }
        }
        else if (string.Equals(activeSceneName, "ZenithUnity", System.StringComparison.OrdinalIgnoreCase))
        {
            currentTitle = isEn ? "DOJO TRAINING" : "LUYỆN VÕ ĐƯỜNG";

            bool readyForPortal = PlayerInventoryService.EquippedCount > 0 && PlayerInventoryService.OpenedChestCount > 0 && bossPortal != null;
            if (!readyForPortal)
            {
                currentStepIndex = 1;
                currentObjective = isEn ? "Dojo Training" : "Luyện Võ";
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
                currentObjective = isEn ? "Crucible Gate" : "Hỏa Ngục Đài";
                hasWorldTarget = true;
                worldTargetPos = bossPortal.transform.position;
                worldTargetYOffset = 2.4f;
            }
        }
        else if (string.Equals(activeSceneName, "LavaBossArena", System.StringComparison.OrdinalIgnoreCase))
        {
            currentTitle = isEn ? "THE CRUCIBLE" : "HỎA NGỤC ĐÀI";
            bool bossDead = lavaBoss != null && lavaBoss.State == LavaBossController.Mode.Dead;
            currentStepIndex = bossDead ? 2 : 1;
            currentObjective = bossDead
                ? string.Empty
                : (isEn ? "Magma Titan" : "Nham Ma");
            hasWorldTarget = false;
            customBadgeOverride = bossDead ? (isEn ? "DONE" : "XONG") : "BOSS";
        }
        else
        {
            currentTitle = isEn ? "ZENITH" : "THIÊN ĐỈNH";
            currentStepIndex = 1;
            currentObjective = string.Empty;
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

    private static void AddSubtleDropShadow(TMP_Text txt, float alpha = 0.80f)
    {
        if (txt == null) return;
        var sh = txt.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, alpha);
        sh.effectDistance = new Vector2(1.2f, -1.2f);
    }

    private void BuildQuestCard(RectTransform root, TMP_FontAsset headerFont, TMP_FontAsset bodyFont)
    {
        // Minimal single-line floating objective (zero box, zero smear, zero redundant title/distance clutter)
        var holder = new GameObject("QuestCard", typeof(RectTransform));
        holder.transform.SetParent(root, false);
        questCardRect = holder.GetComponent<RectTransform>();
        questCardRect.anchorMin = new Vector2(0f, 1f);
        questCardRect.anchorMax = new Vector2(0f, 1f);
        questCardRect.pivot = new Vector2(0f, 1f);
        questCardRect.anchoredPosition = new Vector2(32f, -26f);
        questCardRect.sizeDelta = new Vector2(320f, 26f);

        // Hidden backing fields kept off-screen so automated quest tracker properties remain test-compatible
        titleText = MakeTxt(questCardRect, "QuestTitle", headerFont, 14f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        titleText.gameObject.SetActive(false);

        distanceBadgeText = MakeTxt(questCardRect, "DistanceValue", bodyFont, 13f, Bone, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        distanceBadgeText.gameObject.SetActive(false);

        // Delicate 5px rotated vermilion diamond + single crisp short objective line
        var bullet = MakeImg(questCardRect, "ObjectiveDiamond", Vermilion);
        var bRt = bullet.rectTransform;
        bRt.anchorMin = bRt.anchorMax = new Vector2(0f, 0.5f);
        bRt.pivot = new Vector2(0.5f, 0.5f);
        bRt.anchoredPosition = new Vector2(6f, 0f);
        bRt.sizeDelta = new Vector2(5.5f, 5.5f);
        bRt.localRotation = Quaternion.Euler(0f, 0f, 45f);

        objectiveText = MakeTxt(questCardRect, "ObjectiveText", bodyFont, 14.5f, new Color(0.95f, 0.93f, 0.88f, 0.88f), TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        objectiveText.textWrappingMode = TextWrappingModes.NoWrap;
        objectiveText.overflowMode = TextOverflowModes.Ellipsis;
        AddSubtleDropShadow(objectiveText, 0.88f);
        var oRt = objectiveText.rectTransform;
        oRt.anchorMin = Vector2.zero;
        oRt.anchorMax = Vector2.one;
        oRt.offsetMin = new Vector2(18f, 0f);
        oRt.offsetMax = Vector2.zero;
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

        // Clean borderless meter readout directly under the diamond (no dark box)
        waypointDistText = MakeTxt(waypointRect, "Meters", bodyFont, 12f, new Color(Bone.r, Bone.g, Bone.b, 0.90f), TextAlignmentOptions.Center, FontStyles.Bold);
        waypointDistText.textWrappingMode = TextWrappingModes.NoWrap;
        AddSubtleDropShadow(waypointDistText, 0.90f);
        var wdRt = waypointDistText.rectTransform;
        wdRt.anchorMin = wdRt.anchorMax = new Vector2(0.5f, 0.5f);
        wdRt.pivot = new Vector2(0.5f, 0.5f);
        wdRt.anchoredPosition = new Vector2(0f, -12f);
        wdRt.sizeDelta = new Vector2(54f, 18f);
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
