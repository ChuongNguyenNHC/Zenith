using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Runtime interactable attached to every Bonfire / Waystone anchor.
/// Displays an Ink & Ember world-space nameplate and [E] prompt, yields to closer
/// interactables (NPCs, portals, chests, mirrors), enforces combat lockout, and opens WaystoneTeleportUI.
/// </summary>
public sealed class BonfireWaystoneInteractable : MonoBehaviour
{
    public static readonly List<BonfireWaystoneInteractable> ActiveBonfires = new List<BonfireWaystoneInteractable>();

    [SerializeField] private float interactRadius = 2.85f;
    [SerializeField] private float maxVerticalDistance = 2.6f;
    [SerializeField] private float nameplateVisibleRadius = 18.0f;

    public string BonfireId => Definition != null ? Definition.Id : string.Empty;
    public string SceneName => Definition != null ? Definition.SceneName : gameObject.scene.name;
    public BonfireDefinition Definition { get; private set; }
    public BonfireWaystoneVisual Visual { get; private set; }
    public bool IsPlayerInRange { get; private set; }
    public bool IsPromptVisible => promptGroup != null && promptGroup.alpha > 0.05f;
    public float InteractRadius => interactRadius;

    private Transform playerTransform;
    private Camera cachedCamera;

    private Canvas nameplateCanvas;
    private CanvasGroup nameplateGroup;
    private TMP_Text nameplateTitle;
    private TMP_Text nameplateTag;

    private Canvas promptCanvas;
    private CanvasGroup promptGroup;
    private RectTransform promptRootRect;
    private Image promptBorderImg;
    private TMP_Text promptKeyLabel;
    private TMP_Text promptActionLabel;

    private float nameplateBlend;
    private float promptBlend;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticList()
    {
        ActiveBonfires.Clear();
    }

    public static BonfireWaystoneInteractable FindById(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        for (int i = 0; i < ActiveBonfires.Count; i++)
        {
            var b = ActiveBonfires[i];
            if (b != null && string.Equals(b.BonfireId, id.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return b;
            }
        }
        return null;
    }

    public static void RefreshAllVisuals()
    {
        for (int i = 0; i < ActiveBonfires.Count; i++)
        {
            if (ActiveBonfires[i] != null)
            {
                ActiveBonfires[i].RefreshVisualState();
            }
        }
    }

    public void Initialize(BonfireDefinition definition)
    {
        Definition = definition;

        if (definition != null && definition.IsStandaloneShrine && GetComponent<Collider>() == null)
        {
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.radius = 0.65f;
            col.height = 1.75f;
            col.center = new Vector3(0f, 0.875f, 0.08f);
        }

        Visual = GetComponent<BonfireWaystoneVisual>();
        if (Visual == null) Visual = gameObject.AddComponent<BonfireWaystoneVisual>();
        Visual.Build(definition == null || definition.IsStandaloneShrine);

        EnsureWorldUI();
        RefreshVisualState();
        RefreshLabels();
    }

    private void OnEnable()
    {
        if (!ActiveBonfires.Contains(this)) ActiveBonfires.Add(this);
        LocalizationService.OnLanguageChanged += RefreshLabels;
        GameSettingsService.OnSettingsChanged += RefreshLabels;
    }

    private void OnDisable()
    {
        ActiveBonfires.Remove(this);
        LocalizationService.OnLanguageChanged -= RefreshLabels;
        GameSettingsService.OnSettingsChanged -= RefreshLabels;
    }

    public void RefreshVisualState()
    {
        if (Visual == null) return;
        bool lit = BonfireCheckpointService.IsUnlocked(BonfireId);
        bool active = string.Equals(BonfireCheckpointService.ActiveBonfireId, BonfireId, StringComparison.OrdinalIgnoreCase);
        Visual.SetLitState(lit, active);
    }

    public void RefreshLabels()
    {
        bool isEn = BonfireLocalization.IsEnglish;
        if (nameplateTitle != null && Definition != null)
        {
            nameplateTitle.text = Definition.GetDisplayName(isEn);
        }
        if (nameplateTag != null)
        {
            nameplateTag.text = BonfireLocalization.Get("bonfireTag");
        }
        if (promptKeyLabel != null)
        {
            promptKeyLabel.text = KeybindRebindService.GetDisplayLabel("Interact", "E");
        }
        if (promptActionLabel != null)
        {
            bool blocked = BonfireCheckpointService.IsInteractionBlocked(out _);
            promptActionLabel.text = BonfireLocalization.Get(blocked ? "promptLocked" : "promptRest");
            promptActionLabel.color = blocked ? BonfireInkTheme.Vermilion : BonfireInkTheme.BoneIvory;
        }
        if (promptBorderImg != null)
        {
            bool blocked = BonfireCheckpointService.IsInteractionBlocked(out _);
            promptBorderImg.color = blocked ? BonfireInkTheme.Vermilion : BonfireInkTheme.InkBorderSubtle;
        }
    }

    public bool Interact()
    {
        if (!BonfireCheckpointService.ActivateAndRest(this, showToast: true))
        {
            RefreshLabels();
            return false;
        }

        RefreshVisualState();
        WaystoneTeleportUI.OpenForBonfire(this);
        return true;
    }

    private static float GetPlayerFootLift()
    {
        var pc = FindAnyObjectByType<PlayerController>();
        var cc = pc != null ? pc.GetComponent<CharacterController>() : null;
        if (cc == null)
        {
            var go = GameObject.FindGameObjectWithTag("Player");
            if (go != null) cc = go.GetComponent<CharacterController>();
        }
        if (cc != null)
        {
            // Place capsule bottom safely above the floor surface regardless of local collider center offset.
            float bottomLocalY = cc.center.y - cc.height * 0.5f - cc.skinWidth;
            return Mathf.Max(0.18f, -bottomLocalY + 0.12f);
        }
        return 1.08f;
    }

    public void GetSafeSpawnPose(out Vector3 pos, out Quaternion rot)
    {
        Vector3 baseDir = transform.forward;
        baseDir.y = 0f;
        if (baseDir.sqrMagnitude < 0.001f) baseDir = Vector3.forward;
        baseDir.Normalize();

        float footLift = GetPlayerFootLift();
        float[] radii = { 2.35f, 1.85f };
        float[] angles = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };

        Vector3? firstGroundCandidate = null;
        for (int r = 0; r < radii.Length; r++)
        {
            for (int a = 0; a < angles.Length; a++)
            {
                Vector3 dir = Quaternion.Euler(0f, angles[a], 0f) * baseDir;
                Vector3 probe = transform.position + dir * radii[r];
                if (!TryFindWalkableGroundY(probe, transform.position.y, out float groundY))
                {
                    continue;
                }

                Vector3 candidate = new Vector3(probe.x, groundY + footLift, probe.z);
                if (!firstGroundCandidate.HasValue)
                {
                    firstGroundCandidate = candidate;
                }

                if (HasCapsuleClearance(new Vector3(probe.x, groundY, probe.z)))
                {
                    pos = candidate;
                    Vector3 look = transform.position - pos;
                    look.y = 0f;
                    rot = look.sqrMagnitude > 0.001f
                        ? Quaternion.LookRotation(look.normalized, Vector3.up)
                        : Quaternion.LookRotation(-dir, Vector3.up);
                    return;
                }
            }
        }

        if (firstGroundCandidate.HasValue)
        {
            pos = firstGroundCandidate.Value;
        }
        else
        {
            Vector3 fallback = transform.position + baseDir * 2.35f;
            float groundY = SnapGroundY(fallback, transform.position.y);
            pos = new Vector3(fallback.x, groundY + footLift, fallback.z);
        }

        Vector3 toBonfire = transform.position - pos;
        toBonfire.y = 0f;
        rot = toBonfire.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(toBonfire.normalized, Vector3.up)
            : Quaternion.LookRotation(-baseDir, Vector3.up);
    }

    private void Update()
    {
        ResolvePlayer();
        UpdateProximity();
        UpdateWorldUIVisuals();
        PollInteractInput();
    }

    private void ResolvePlayer()
    {
        if (playerTransform != null) return;
        var pc = FindAnyObjectByType<PlayerController>();
        if (pc != null)
        {
            playerTransform = pc.transform;
            return;
        }
        var go = GameObject.FindGameObjectWithTag("Player");
        if (go != null) playerTransform = go.transform;
    }

    private void UpdateProximity()
    {
        if (playerTransform == null)
        {
            IsPlayerInRange = false;
            return;
        }
        Vector3 d = playerTransform.position - transform.position;
        IsPlayerInRange = (d.x * d.x + d.z * d.z) <= interactRadius * interactRadius && Mathf.Abs(d.y) <= maxVerticalDistance;
    }

    private bool IsBlockedByOverlay()
    {
        return PauseMenuController.IsPaused
            || PlayerController.IsInventoryOpenAny
            || MasterNpcDialogueUI.IsOpen
            || MasterSkillLearnUI.IsOpen
            || AccessoryUpgradeUI.IsOpen
            || WaystoneTeleportUI.IsOpen
            || BossCinematicDirector.BlocksPause;
    }

    private bool IsClosestInteractable()
    {
        if (!IsPlayerInRange || playerTransform == null) return false;
        Vector3 myD = playerTransform.position - transform.position;
        float mySq = myD.x * myD.x + myD.z * myD.z;

        for (int i = 0; i < ActiveBonfires.Count; i++)
        {
            var other = ActiveBonfires[i];
            if (other == null || other == this || !other.IsPlayerInRange) continue;
            Vector3 d = playerTransform.position - other.transform.position;
            if (d.x * d.x + d.z * d.z < mySq - 0.001f) return false;
        }

        // Yield if an existing world interactable in range is closer
        var npc = FindAnyObjectByType<MasterNpcInteractable>();
        if (npc != null && npc.IsPlayerInRange && PlanarSq(npc.transform.position) < mySq) return false;

        var portals = FindObjectsByType<StageTransitionPortal>(FindObjectsInactive.Exclude);
        for (int i = 0; i < portals.Length; i++)
        {
            if (portals[i] != null && portals[i].IsPlayerInRange && PlanarSq(portals[i].transform.position) < mySq) return false;
        }

        var bossPortals = FindObjectsByType<BossArenaPortalInteractable>(FindObjectsInactive.Exclude);
        for (int i = 0; i < bossPortals.Length; i++)
        {
            if (bossPortals[i] != null && bossPortals[i].IsPlayerInRange && PlanarSq(bossPortals[i].transform.position) < mySq) return false;
        }

        var chests = FindObjectsByType<LootChest>(FindObjectsInactive.Exclude);
        for (int i = 0; i < chests.Length; i++)
        {
            if (chests[i] != null && chests[i].IsPlayerInRange && PlanarSq(chests[i].transform.position) < mySq) return false;
        }

        var mirrors = FindObjectsByType<BronzeSunMirror>(FindObjectsInactive.Exclude);
        for (int i = 0; i < mirrors.Length; i++)
        {
            if (mirrors[i] != null && mirrors[i].IsPromptVisible && PlanarSq(mirrors[i].transform.position) < mySq) return false;
        }

        return true;
    }

    private float PlanarSq(Vector3 worldPos)
    {
        Vector3 d = playerTransform.position - worldPos;
        return d.x * d.x + d.z * d.z;
    }

    private void UpdateWorldUIVisuals()
    {
        if (cachedCamera == null) cachedCamera = Camera.main;

        bool overlayBlocked = IsBlockedByOverlay();
        bool inNameplateRange = false;
        if (playerTransform != null && !overlayBlocked)
        {
            Vector3 d = playerTransform.position - transform.position;
            inNameplateRange = (d.x * d.x + d.z * d.z) <= nameplateVisibleRadius * nameplateVisibleRadius && Mathf.Abs(d.y) <= 8f;
        }

        if (nameplateGroup != null)
        {
            nameplateBlend = Mathf.MoveTowards(nameplateBlend, inNameplateRange ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            nameplateGroup.alpha = nameplateBlend;
            if (cachedCamera != null && nameplateCanvas != null && nameplateBlend > 0.01f)
            {
                nameplateCanvas.transform.rotation = Quaternion.LookRotation(nameplateCanvas.transform.position - cachedCamera.transform.position);
            }
        }

        bool showPrompt = IsPlayerInRange && !overlayBlocked && IsClosestInteractable();
        if (showPrompt)
        {
            RefreshLabels();
        }

        if (promptGroup != null)
        {
            promptBlend = Mathf.MoveTowards(promptBlend, showPrompt ? 1f : 0f, Time.unscaledDeltaTime * 9f);
            float eased = 1f - Mathf.Pow(1f - promptBlend, 3f);
            promptGroup.alpha = eased;
            if (promptRootRect != null)
            {
                promptRootRect.localScale = Vector3.one * (0.0043f * Mathf.Lerp(0.88f, 1f, eased));
            }
            if (cachedCamera != null && promptCanvas != null && eased > 0.01f)
            {
                Vector3 toCam = (cachedCamera.transform.position - transform.position).normalized;
                promptCanvas.transform.position = transform.position + Vector3.up * 1.48f + toCam * 0.36f;
                promptCanvas.transform.rotation = Quaternion.LookRotation(promptCanvas.transform.position - cachedCamera.transform.position);
            }
        }
    }

    private void PollInteractInput()
    {
        if (!IsPlayerInRange || IsBlockedByOverlay() || !IsClosestInteractable()) return;
        if (KeybindRebindService.Listening || KeybindRebindService.EndFrame == Time.frameCount) return;

        var interactAction = KeybindRebindService.Actions?.FindAction("Player/Interact", false);
        bool actionPressed = interactAction != null && interactAction.WasPressedThisFrame();
        bool fallbackKeyPressed = Keyboard.current != null
            && string.Equals(KeybindRebindService.GetDisplayLabel("Interact", "E"), "E", StringComparison.OrdinalIgnoreCase)
            && Keyboard.current.eKey.wasPressedThisFrame;
        bool pressed = actionPressed || fallbackKeyPressed;

        if (pressed)
        {
            Interact();
        }
    }

    private void EnsureWorldUI()
    {
        if (nameplateCanvas != null && promptCanvas != null) return;

        TMP_FontAsset headerFont = BonfireInkTheme.GetHeaderFont();
        TMP_FontAsset bodyFont = BonfireInkTheme.GetBodyFont();
        Sprite cardSprite = BonfireInkTheme.GetInkCardSprite();
        Sprite keycapSprite = BonfireInkTheme.GetKeycapSprite();

        // Nameplate
        var npGo = new GameObject("BonfireNameplateCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        npGo.transform.SetParent(transform, false);
        npGo.transform.localPosition = new Vector3(0f, 2.38f, Definition != null && Definition.IsStandaloneShrine ? -0.45f : 0f);
        nameplateCanvas = npGo.GetComponent<Canvas>();
        nameplateCanvas.renderMode = RenderMode.WorldSpace;
        nameplateCanvas.sortingOrder = 10;
        nameplateGroup = npGo.GetComponent<CanvasGroup>();
        nameplateGroup.alpha = 0f;
        nameplateGroup.interactable = false;
        nameplateGroup.blocksRaycasts = false;

        var npRt = npGo.GetComponent<RectTransform>();
        npRt.sizeDelta = new Vector2(460f, 92f);
        npRt.localScale = Vector3.one * 0.0046f;

        var npBg = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
        npBg.transform.SetParent(npRt, false);
        var npBgImg = npBg.GetComponent<Image>();
        npBgImg.sprite = cardSprite;
        npBgImg.type = Image.Type.Sliced;
        npBgImg.color = new Color(0.031f, 0.031f, 0.039f, 0.78f);
        npBgImg.raycastTarget = false;
        Stretch(npBgImg.rectTransform);

        var npTagGo = new GameObject("Tag", typeof(RectTransform), typeof(TextMeshProUGUI));
        npTagGo.transform.SetParent(npRt, false);
        nameplateTag = npTagGo.GetComponent<TextMeshProUGUI>();
        nameplateTag.font = bodyFont;
        nameplateTag.fontSize = 16f;
        nameplateTag.characterSpacing = 3f;
        nameplateTag.alignment = TextAlignmentOptions.Center;
        nameplateTag.color = BonfireInkTheme.Vermilion;
        nameplateTag.raycastTarget = false;
        var tagRt = nameplateTag.rectTransform;
        tagRt.anchorMin = new Vector2(0.04f, 0.56f);
        tagRt.anchorMax = new Vector2(0.96f, 0.94f);
        tagRt.offsetMin = Vector2.zero;
        tagRt.offsetMax = Vector2.zero;

        var npTitleGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        npTitleGo.transform.SetParent(npRt, false);
        nameplateTitle = npTitleGo.GetComponent<TextMeshProUGUI>();
        nameplateTitle.font = headerFont;
        nameplateTitle.fontSize = 30f;
        nameplateTitle.fontStyle = FontStyles.Bold;
        nameplateTitle.alignment = TextAlignmentOptions.Center;
        nameplateTitle.color = BonfireInkTheme.BoneIvory;
        nameplateTitle.raycastTarget = false;
        var titleRt = nameplateTitle.rectTransform;
        titleRt.anchorMin = new Vector2(0.04f, 0.06f);
        titleRt.anchorMax = new Vector2(0.96f, 0.60f);
        titleRt.offsetMin = Vector2.zero;
        titleRt.offsetMax = Vector2.zero;

        // Prompt [E]
        var prGo = new GameObject("BonfirePromptCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        prGo.transform.SetParent(transform, false);
        prGo.transform.localPosition = new Vector3(0f, 1.48f, 0f);
        promptCanvas = prGo.GetComponent<Canvas>();
        promptCanvas.renderMode = RenderMode.WorldSpace;
        promptCanvas.sortingOrder = 14;
        promptGroup = prGo.GetComponent<CanvasGroup>();
        promptGroup.alpha = 0f;
        promptGroup.interactable = false;
        promptGroup.blocksRaycasts = false;

        promptRootRect = prGo.GetComponent<RectTransform>();
        promptRootRect.sizeDelta = new Vector2(460f, 76f);
        promptRootRect.localScale = Vector3.one * 0.0043f;

        var prBorderGo = new GameObject("PromptFrame", typeof(RectTransform), typeof(Image));
        prBorderGo.transform.SetParent(promptRootRect, false);
        promptBorderImg = prBorderGo.GetComponent<Image>();
        promptBorderImg.sprite = cardSprite;
        promptBorderImg.type = Image.Type.Sliced;
        promptBorderImg.color = BonfireInkTheme.InkBorderSubtle;
        promptBorderImg.raycastTarget = false;
        Stretch(promptBorderImg.rectTransform);

        var prFillGo = new GameObject("PromptFill", typeof(RectTransform), typeof(Image));
        prFillGo.transform.SetParent(promptBorderImg.rectTransform, false);
        var prFillImg = prFillGo.GetComponent<Image>();
        prFillImg.sprite = cardSprite;
        prFillImg.type = Image.Type.Sliced;
        prFillImg.color = BonfireInkTheme.InkBackdrop;
        prFillImg.raycastTarget = false;
        Stretch(prFillImg.rectTransform, 2f, 2f);

        var keyGo = new GameObject("Keycap", typeof(RectTransform), typeof(Image));
        keyGo.transform.SetParent(prFillImg.rectTransform, false);
        var keyImg = keyGo.GetComponent<Image>();
        keyImg.sprite = keycapSprite;
        keyImg.color = new Color(0.12f, 0.11f, 0.13f, 0.96f);
        keyImg.raycastTarget = false;
        var keyRt = keyImg.rectTransform;
        keyRt.anchorMin = new Vector2(0f, 0.5f);
        keyRt.anchorMax = new Vector2(0f, 0.5f);
        keyRt.pivot = new Vector2(0f, 0.5f);
        keyRt.anchoredPosition = new Vector2(16f, 0f);
        keyRt.sizeDelta = new Vector2(46f, 46f);

        var keyTxtGo = new GameObject("KeyLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        keyTxtGo.transform.SetParent(keyRt, false);
        promptKeyLabel = keyTxtGo.GetComponent<TextMeshProUGUI>();
        promptKeyLabel.font = bodyFont;
        promptKeyLabel.fontSize = 24f;
        promptKeyLabel.fontStyle = FontStyles.Bold;
        promptKeyLabel.alignment = TextAlignmentOptions.Center;
        promptKeyLabel.color = BonfireInkTheme.BoneIvory;
        promptKeyLabel.raycastTarget = false;
        Stretch(promptKeyLabel.rectTransform);

        var actGo = new GameObject("ActionLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        actGo.transform.SetParent(prFillImg.rectTransform, false);
        promptActionLabel = actGo.GetComponent<TextMeshProUGUI>();
        promptActionLabel.font = bodyFont;
        promptActionLabel.fontSize = 24f;
        promptActionLabel.fontStyle = FontStyles.Bold;
        promptActionLabel.alignment = TextAlignmentOptions.MidlineLeft;
        promptActionLabel.color = BonfireInkTheme.BoneIvory;
        promptActionLabel.raycastTarget = false;
        var actRt = promptActionLabel.rectTransform;
        actRt.anchorMin = new Vector2(0f, 0f);
        actRt.anchorMax = new Vector2(1f, 1f);
        actRt.offsetMin = new Vector2(76f, 4f);
        actRt.offsetMax = new Vector2(-14f, -4f);
    }

    private static bool HasCapsuleClearance(Vector3 groundPoint)
    {
        Vector3 p0 = groundPoint + Vector3.up * 0.45f;
        Vector3 p1 = groundPoint + Vector3.up * 1.75f;
        var hits = Physics.OverlapCapsule(p0, p1, 0.30f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i];
            if (c == null || c is TerrainCollider) continue;
            if (c.CompareTag("Player") || c.CompareTag("Enemy")) continue;
            if (c.GetComponentInParent<BonfireWaystoneInteractable>() != null) continue;
            return false;
        }
        return true;
    }

    private static bool TryFindWalkableGroundY(Vector3 worldXZ, float referenceY, out float groundY)
    {
        Ray ray = new Ray(new Vector3(worldXZ.x, referenceY + 4.0f, worldXZ.z), Vector3.down);
        var hits = Physics.RaycastAll(ray, 12f, SunShadeMeshCaster.NonShadeMask, QueryTriggerInteraction.Ignore);
        float bestDiff = float.MaxValue;
        float bestY = referenceY;
        bool found = false;

        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i].collider;
            if (c == null) continue;
            if (c.CompareTag("Player") || c.CompareTag("Enemy")) continue;
            if (c.GetComponentInParent<BonfireWaystoneInteractable>() != null) continue;
            if (hits[i].normal.y < 0.60f) continue;

            float diff = Mathf.Abs(hits[i].point.y - referenceY);
            if (!found || diff < bestDiff)
            {
                bestDiff = diff;
                bestY = hits[i].point.y;
                found = true;
            }
        }
        if (found)
        {
            groundY = bestY;
            return true;
        }

        var terrain = Terrain.activeTerrain;
        if (terrain != null && terrain.terrainData != null)
        {
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = terrain.terrainData.size;
            if (worldXZ.x >= tPos.x && worldXZ.x <= tPos.x + tSize.x &&
                worldXZ.z >= tPos.z && worldXZ.z <= tPos.z + tSize.z)
            {
                groundY = terrain.SampleHeight(worldXZ) + tPos.y;
                return true;
            }
        }

        groundY = referenceY;
        return false;
    }

    private static float SnapGroundY(Vector3 worldXZ, float fallbackY)
    {
        return TryFindWalkableGroundY(worldXZ, fallbackY, out float groundY) ? groundY : fallbackY;
    }

    private static void Stretch(RectTransform rt, float padX = 0f, float padY = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
    }
}
