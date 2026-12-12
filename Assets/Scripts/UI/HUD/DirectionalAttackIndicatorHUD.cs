using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Spider-Man / Batman Arkham style radial Directional Attack Indicator:
/// Renders crisp crimson directional chevrons orbiting the player on-screen,
/// pointing toward every enemy currently winding up an incoming attack — including
/// off-screen enemies behind or flanking the player in crowded multi-enemy fights.
/// </summary>
public sealed class DirectionalAttackIndicatorHUD : MonoBehaviour
{
    public static DirectionalAttackIndicatorHUD Instance { get; private set; }

    private const int MaxSlots = 12;
    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;

    // Visual palette (crisp Spider-Man / Sifu red with sumi-ink backing & white-hot parry flash)
    private static readonly Color CrimsonBase = new Color(0.98f, 0.14f, 0.14f, 1.0f);
    private static readonly Color CrimsonBright = new Color(1.00f, 0.28f, 0.20f, 1.0f);
    private static readonly Color LowSweepMagentaRed = new Color(1.00f, 0.12f, 0.34f, 1.0f);
    private static readonly Color UnblockableScarlet = new Color(1.00f, 0.22f, 0.04f, 1.0f);
    private static readonly Color ImminentParryWhite = new Color(1.00f, 0.94f, 0.78f, 1.0f);
    private static readonly Color ShadowInk = new Color(0.03f, 0.02f, 0.03f, 0.82f);

    private struct ThreatEntry
    {
        public Transform Attacker;
        public bool Active;
        public float Progress;
        public bool IsLowSweep;
        public bool Unblockable;
        public float LastReportTime;
        public float Alpha;
        public float SmoothedAngleRad;
        public bool HasAngle;
    }

    private sealed class ArrowSlot
    {
        public RectTransform Root;
        public Image Shadow;
        public Image MainArrow;
        public Image CoreFlare;
        public Image OuterChevron;
        public CanvasGroup Group;
    }

    private readonly Dictionary<EntityId, ThreatEntry> threats = new Dictionary<EntityId, ThreatEntry>(16);
    private readonly List<EntityId> keysBuffer = new List<EntityId>(16);
    private readonly List<EntityId> removeBuffer = new List<EntityId>(8);
    private readonly ArrowSlot[] slots = new ArrowSlot[MaxSlots];

    private Canvas rootCanvas;
    private RectTransform canvasRect;
    private CanvasGroup masterGroup;
    private PlayerController cachedPlayer;
    private Transform cachedPlayerChest;
    private Sprite arrowSprite;
    private Texture2D arrowTex;

    public int ActiveIndicatorCount { get; private set; }

    /// <summary>
    /// Called by AttackWarningSignal whenever an enemy updates its attack telegraph.
    /// Automatically bootstraps the HUD overlay when the first active threat appears.
    /// </summary>
    public static void ReportIncomingAttack(Transform attacker, bool active, float normalizedProgress, bool isLowSweep, bool unblockable)
    {
        if (attacker == null) return;
        if (!active && Instance == null) return;

        var hud = EnsureInstance();
        if (hud == null) return;
        hud.SetThreat(attacker, active, normalizedProgress, isLowSweep, unblockable);
    }

    public static void UnregisterAttacker(Transform attacker)
    {
        if (attacker == null || Instance == null) return;
        Instance.threats.Remove(attacker.GetEntityId());
    }

    public static DirectionalAttackIndicatorHUD EnsureInstance()
    {
        if (Instance != null) return Instance;
        if (!Application.isPlaying) return null;

        var existing = FindAnyObjectByType<DirectionalAttackIndicatorHUD>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        var go = new GameObject("DirectionalAttackIndicatorHUD");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<DirectionalAttackIndicatorHUD>();
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        BuildCanvasAndPool();
        SceneManager.sceneUnloaded += HandleSceneUnloaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneUnloaded -= HandleSceneUnloaded;
        if (Instance == this) Instance = null;
        if (arrowSprite != null) Destroy(arrowSprite);
        if (arrowTex != null) Destroy(arrowTex);
    }

    private void HandleSceneUnloaded(Scene _)
    {
        threats.Clear();
        cachedPlayer = null;
        cachedPlayerChest = null;
        HideAllSlots();
    }

    private void SetThreat(Transform attacker, bool active, float normalizedProgress, bool isLowSweep, bool unblockable)
    {
        EntityId id = attacker.GetEntityId();
        if (!threats.TryGetValue(id, out ThreatEntry entry))
        {
            if (!active) return;
            entry = new ThreatEntry { Attacker = attacker, Alpha = 0f };
        }

        entry.Attacker = attacker;
        entry.Active = active;
        entry.Progress = Mathf.Clamp01(normalizedProgress);
        entry.IsLowSweep = isLowSweep;
        entry.Unblockable = unblockable;
        entry.LastReportTime = Time.unscaledTime;
        threats[id] = entry;
    }

    private void LateUpdate()
    {
        if (threats.Count == 0)
        {
            ActiveIndicatorCount = 0;
            HideAllSlots();
            return;
        }

        bool suppress = PauseMenuController.IsPaused
            || PlayerController.IsInventoryOpenAny
            || BossCinematicDirector.BlocksPause;

        if (masterGroup != null)
        {
            masterGroup.alpha = suppress ? 0f : 1f;
        }

        if (suppress)
        {
            ActiveIndicatorCount = 0;
            return;
        }

        ResolvePlayerAndCamera(out Transform playerTf, out Camera cam);
        if (playerTf == null || cam == null)
        {
            ActiveIndicatorCount = 0;
            HideAllSlots();
            return;
        }

        Vector2 anchorCanvasPos = ComputePlayerAnchorCanvasPos(playerTf, cam);

        Vector3 camForward = cam.transform.forward;
        camForward.y = 0f;
        if (camForward.sqrMagnitude < 0.0001f) camForward = Vector3.forward;
        camForward.Normalize();

        Vector3 camRight = cam.transform.right;
        camRight.y = 0f;
        if (camRight.sqrMagnitude < 0.0001f) camRight = Vector3.right;
        camRight.Normalize();

        float dt = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;

        keysBuffer.Clear();
        foreach (EntityId k in threats.Keys) keysBuffer.Add(k);
        removeBuffer.Clear();

        int visibleCount = 0;

        for (int i = 0; i < keysBuffer.Count; i++)
        {
            EntityId id = keysBuffer[i];
            ThreatEntry entry = threats[id];

            // Auto-expire if attacker destroyed, disabled, or stopped reporting for > 0.25s
            if (entry.Attacker == null || !entry.Attacker.gameObject.activeInHierarchy || (now - entry.LastReportTime > 0.25f))
            {
                entry.Active = false;
            }

            float targetAlpha = entry.Active ? 1f : 0f;
            float fadeRate = entry.Active ? 14f : 10f;
            entry.Alpha = Mathf.MoveTowards(entry.Alpha, targetAlpha, fadeRate * dt);

            if (!entry.Active && entry.Alpha <= 0.01f)
            {
                removeBuffer.Add(id);
                continue;
            }

            if (entry.Attacker == null || visibleCount >= MaxSlots)
            {
                threats[id] = entry;
                continue;
            }

            Vector3 toAttacker = entry.Attacker.position - playerTf.position;
            toAttacker.y = 0f;
            if (toAttacker.sqrMagnitude < 0.001f)
            {
                toAttacker = camForward;
            }
            else
            {
                toAttacker.Normalize();
            }

            float dx = Vector3.Dot(toAttacker, camRight);
            float dy = Vector3.Dot(toAttacker, camForward);
            float targetAngle = Mathf.Atan2(dy, dx);

            if (!entry.HasAngle)
            {
                entry.SmoothedAngleRad = targetAngle;
                entry.HasAngle = true;
            }
            else
            {
                float delta = Mathf.DeltaAngle(entry.SmoothedAngleRad * Mathf.Rad2Deg, targetAngle * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                entry.SmoothedAngleRad += delta * Mathf.Clamp01(dt * 18f);
            }

            threats[id] = entry;

            UpdateArrowSlot(slots[visibleCount], anchorCanvasPos, entry);
            visibleCount++;
        }

        for (int i = 0; i < removeBuffer.Count; i++)
        {
            threats.Remove(removeBuffer[i]);
        }

        for (int i = visibleCount; i < MaxSlots; i++)
        {
            if (slots[i].Root.gameObject.activeSelf)
            {
                slots[i].Root.gameObject.SetActive(false);
            }
        }

        ActiveIndicatorCount = visibleCount;
    }

    private void UpdateArrowSlot(ArrowSlot slot, Vector2 anchorPos, ThreatEntry entry)
    {
        if (!slot.Root.gameObject.activeSelf)
        {
            slot.Root.gameObject.SetActive(true);
        }

        float p = entry.Progress;
        float imminent = Mathf.InverseLerp(0.68f, 1.0f, p);
        float pulseHz = Mathf.Lerp(5.5f, 14.0f, p);
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseHz * Mathf.PI);

        // Radius tightens subtly toward the player as impact nears (feels like Spider-Sense closing in!)
        float radiusX = Mathf.Lerp(178f, 138f, p);
        float radiusY = Mathf.Lerp(148f, 114f, p);

        float cos = Mathf.Cos(entry.SmoothedAngleRad);
        float sin = Mathf.Sin(entry.SmoothedAngleRad);
        slot.Root.anchoredPosition = anchorPos + new Vector2(cos * radiusX, sin * radiusY);

        // Sprite arrowhead points +Y (up), so subtract 90 deg from Atan2(dy, dx)
        float angleDeg = entry.SmoothedAngleRad * Mathf.Rad2Deg - 90f;
        slot.Root.localRotation = Quaternion.Euler(0f, 0f, angleDeg);

        float popScale = Mathf.Lerp(0.86f, 1.16f, p) + imminent * 0.14f * pulse;
        slot.Root.localScale = Vector3.one * popScale;

        Color baseCol = entry.Unblockable
            ? UnblockableScarlet
            : (entry.IsLowSweep ? LowSweepMagentaRed : CrimsonBase);
        Color litCol = entry.Unblockable
            ? Color.Lerp(UnblockableScarlet, ImminentParryWhite, imminent * 0.45f * pulse)
            : Color.Lerp(baseCol, CrimsonBright, 0.35f + 0.35f * pulse);

        // Right before impact (parry window), flash hot bright white-red at the core like Spider-Man!
        if (!entry.Unblockable && imminent > 0.01f)
        {
            litCol = Color.Lerp(litCol, ImminentParryWhite, imminent * (0.45f + 0.35f * pulse));
        }

        slot.MainArrow.color = litCol;
        slot.Shadow.color = ShadowInk;

        // Inner bright core ramps up sharply during the parry/dodge timing window
        float coreAlpha = Mathf.Clamp01(0.18f + imminent * (0.65f + 0.35f * pulse));
        slot.CoreFlare.color = new Color(ImminentParryWhite.r, ImminentParryWhite.g, ImminentParryWhite.b, coreAlpha);

        // Unblockable attacks show a second outer chevron for instant readability
        slot.OuterChevron.gameObject.SetActive(entry.Unblockable);
        if (entry.Unblockable)
        {
            slot.OuterChevron.color = new Color(UnblockableScarlet.r, UnblockableScarlet.g, UnblockableScarlet.b, 0.85f * (0.65f + 0.35f * pulse));
        }

        slot.Group.alpha = entry.Alpha;
    }

    private Vector2 ComputePlayerAnchorCanvasPos(Transform playerTf, Camera cam)
    {
        if (canvasRect == null) return Vector2.zero;

        Vector3 worldPos = cachedPlayerChest != null
            ? cachedPlayerChest.position
            : (playerTf.position + Vector3.up * 1.15f);

        Vector3 vp = cam.WorldToViewportPoint(worldPos);
        if (vp.z <= 0.05f) return Vector2.zero;

        Vector2 size = canvasRect.rect.size;
        float x = (Mathf.Clamp(vp.x, 0.25f, 0.75f) - 0.5f) * size.x;
        float y = (Mathf.Clamp(vp.y, 0.22f, 0.78f) - 0.5f) * size.y;
        return new Vector2(x, y);
    }

    private void ResolvePlayerAndCamera(out Transform playerTf, out Camera cam)
    {
        cam = Camera.main;
        if (cachedPlayer == null || !cachedPlayer.gameObject.activeInHierarchy)
        {
            cachedPlayer = FindAnyObjectByType<PlayerController>();
            cachedPlayerChest = null;
            if (cachedPlayer != null)
            {
                var anim = cachedPlayer.GetComponentInChildren<Animator>();
                if (anim != null && anim.isHuman)
                {
                    cachedPlayerChest = anim.GetBoneTransform(HumanBodyBones.Chest);
                }
            }
        }
        playerTf = cachedPlayer != null ? cachedPlayer.transform : null;
    }

    private void HideAllSlots()
    {
        for (int i = 0; i < MaxSlots; i++)
        {
            if (slots[i] != null && slots[i].Root != null && slots[i].Root.gameObject.activeSelf)
            {
                slots[i].Root.gameObject.SetActive(false);
            }
        }
    }

    private void BuildCanvasAndPool()
    {
        rootCanvas = gameObject.AddComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.sortingOrder = 25;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.matchWidthOrHeight = 0.5f;

        masterGroup = gameObject.AddComponent<CanvasGroup>();
        masterGroup.blocksRaycasts = false;
        masterGroup.interactable = false;

        canvasRect = rootCanvas.GetComponent<RectTransform>();
        arrowSprite = CreateChevronSprite(out arrowTex);

        for (int i = 0; i < MaxSlots; i++)
        {
            var go = new GameObject($"AttackArrow_{i}", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(68f, 68f);

            var cg = go.GetComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            // Shadow / dark ink backing (slightly larger for crisp contrast over bright sand or dark forest)
            Image shadow = CreateArrowLayer("Shadow", rt, new Vector2(76f, 76f), new Vector2(0f, -2f), ShadowInk);

            // Outer double chevron (shown for Unblockable attacks)
            Image outer = CreateArrowLayer("OuterUnblockable", rt, new Vector2(82f, 82f), new Vector2(0f, 15f), UnblockableScarlet);
            outer.gameObject.SetActive(false);

            // Primary crimson directional arrowhead
            Image mainImg = CreateArrowLayer("MainArrow", rt, new Vector2(66f, 66f), Vector2.zero, CrimsonBase);

            // Inner parry-timing hot flare core
            Image core = CreateArrowLayer("CoreFlare", rt, new Vector2(40f, 40f), new Vector2(0f, 4f), ImminentParryWhite);

            go.SetActive(false);

            slots[i] = new ArrowSlot
            {
                Root = rt,
                Shadow = shadow,
                MainArrow = mainImg,
                CoreFlare = core,
                OuterChevron = outer,
                Group = cg
            };
        }
    }

    private Image CreateArrowLayer(string name, RectTransform parent, Vector2 size, Vector2 offset, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = offset;

        var img = go.GetComponent<Image>();
        img.sprite = arrowSprite;
        img.color = color;
        img.raycastTarget = false;
        img.preserveAspect = true;
        return img;
    }

    /// <summary>
    /// Procedurally generates an anti-aliased 128x128 Spider-Man / Arkham style sharp directional chevron sprite
    /// pointing straight up (+Y) with a clean notched tail.
    /// </summary>
    private static Sprite CreateChevronSprite(out Texture2D tex)
    {
        const int Size = 128;
        tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            name = "DirectionalAttackChevron_Tex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        // Normalized chevron polygon vertices (centered at 0,0 in [-1, 1], pointing +Y)
        Vector2 tip = new Vector2(0f, 0.88f);
        Vector2 rightWing = new Vector2(0.76f, -0.56f);
        Vector2 innerNotch = new Vector2(0f, -0.10f);
        Vector2 leftWing = new Vector2(-0.76f, -0.56f);

        Color32[] pixels = new Color32[Size * Size];
        const float aaWidth = 0.045f;

        for (int y = 0; y < Size; y++)
        {
            float ny = ((y + 0.5f) / Size) * 2f - 1f;
            for (int x = 0; x < Size; x++)
            {
                float nx = ((x + 0.5f) / Size) * 2f - 1f;
                Vector2 p = new Vector2(nx, ny);

                // Overlap the two halves slightly across x=0 so there is never a centerline AA seam
                float dRight = SignedDistanceToTriangle(p, tip, rightWing, new Vector2(-0.03f, innerNotch.y));
                float dLeft = SignedDistanceToTriangle(p, tip, new Vector2(0.03f, innerNotch.y), leftWing);
                float sdf = Mathf.Min(dRight, dLeft);

                float alpha = Mathf.Clamp01(0.5f - sdf / aaWidth);
                // Slight bright highlight gradient toward the tip for sleek depth
                float shade = Mathf.Lerp(0.84f, 1.0f, Mathf.Clamp01((ny + 0.5f) * 0.85f));
                byte c = (byte)Mathf.RoundToInt(shade * 255f);
                byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                pixels[y * Size + x] = new Color32(c, c, c, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, false);

        return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static float SignedDistanceToTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
        Vector2 v0 = p - a, v1 = p - b, v2 = p - c;

        Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
        Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
        Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));

        float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
        Vector2 d = Vector2.Min(
            Vector2.Min(
                new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
            new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));

        return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
    }
}
