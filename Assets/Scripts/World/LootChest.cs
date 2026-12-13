using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Interactive Ink & Ember loot chest with 3 visual tiers (Common / Rare / Boss),
/// procedural 3D lacquer-and-gold geometry (swappable via customModelRoot / lidPivot for future FBX models),
/// dynamic rebindable "[E] Mở rương" world-space billboard, lid animation, ember burst VFX,
/// and session-persistent open state through PlayerInventoryService.
/// </summary>
public class LootChest : MonoBehaviour
{
    private static readonly List<LootChest> ActiveChests = new List<LootChest>();

    [Header("Identity & State")]
    [SerializeField] private string chestId = "chest_default";
    [SerializeField] private string chestDisplayName = "Rương Cổ";
    [SerializeField] private ChestTier tier = ChestTier.Common;
    [SerializeField] private bool isLocked;
    [SerializeField] private string lockedHintText = "Đang khóa";

    [Header("Loot Rewards")]
    [SerializeField] private LootPayload loot = new LootPayload
    {
        gold = 500,
        stoneTier1 = 6,
        herbalPoultice = 1
    };

    [Header("Interaction")]
    [SerializeField] private float interactRadius = 2.65f;
    [SerializeField] private float maxVerticalDistance = 2.5f;
    [SerializeField] private float promptHeight = 1.32f;
    [SerializeField] private float promptCameraOffset = 0.25f;
    [SerializeField] private float promptWorldScale = 0.0038f;
    [SerializeField] private float openLidAngleX = -104f;
    [SerializeField] private float openAnimDuration = 0.48f;

    [Header("Model & Pluggable FBX Hooks")]
    [Tooltip("Optional custom 3D model root (assign your FBX prefab child here to bypass procedural geometry).")]
    [SerializeField] private GameObject customModelRoot;
    [Tooltip("Hinge pivot rotated around local X axis when the chest opens.")]
    [SerializeField] private Transform lidPivot;
    [SerializeField] private Light accentLight;
    [SerializeField] private Renderer innerGlowRenderer;
    [SerializeField] private Renderer sealRenderer;
    [SerializeField] private ParticleSystem ambientEmbers;
    [SerializeField] private ParticleSystem openBurstEmbers;

    [Header("Audio & VFX Overrides")]
    [SerializeField] private AudioClip openSfxOverride;
    [SerializeField] private AudioClip lockedSfxOverride;
    [SerializeField] private GameObject openVfxPrefab;

    [Header("UI Assets (Ink & Ember)")]
    [SerializeField] private TMP_FontAsset headerFont;
    [SerializeField] private TMP_FontAsset bodyFont;
    [SerializeField] private Sprite keycapSprite;
    [SerializeField] private Sprite skewFrameSprite;
    [SerializeField] private Sprite brushDividerSprite;
    [SerializeField] private Sprite emberSoftDotSprite;

    public event Action<LootChest, LootGrantSummary> OnOpened;

    public string ChestId => chestId;
    public string ChestDisplayName => chestDisplayName;
    public ChestTier Tier => tier;
    public bool IsLocked => isLocked;
    public bool IsOpened { get; private set; }
    public bool IsPlayerInRange { get; private set; }
    public bool IsPromptVisible => promptGroup != null && promptGroup.alpha > 0.05f;
    public LootPayload Loot => loot;
    public Transform LidPivot => lidPivot;

    // Ink & Ember Palette
    private static readonly Color InkObsidian = new Color(0.043f, 0.043f, 0.055f, 0.92f);
    private static readonly Color SlateSurface = new Color(0.086f, 0.086f, 0.110f, 0.96f);
    private static readonly Color BoneIvory = new Color(0.937f, 0.914f, 0.867f, 1.00f);
    private static readonly Color ForgedGold = new Color(0.898f, 0.663f, 0.235f, 1.00f);
    private static readonly Color AntiqueBronze = new Color(0.690f, 0.510f, 0.310f, 1.00f);
    private static readonly Color Vermilion = new Color(0.878f, 0.227f, 0.141f, 1.00f);
    private static readonly Color Jade = new Color(0.400f, 0.800f, 0.580f, 1.00f);

    private readonly List<Material> runtimeMaterials = new List<Material>();
    private Transform playerTransform;
    private Camera cachedCamera;
    private AudioSource localAudio;

    private Canvas promptCanvas;
    private CanvasGroup promptGroup;
    private RectTransform promptRootRect;
    private TMP_Text promptKeyLabel;
    private TMP_Text promptActionLabel;
    private TMP_Text promptTierLabel;

    private float promptBlend;
    private float baseLightIntensity;
    private Coroutine openRoutine;

    public void Configure(string id, string displayName, ChestTier chestTier, LootPayload payload, bool locked = false, string lockedHint = null)
    {
        chestId = id;
        chestDisplayName = displayName;
        tier = chestTier;
        loot = payload;
        isLocked = locked;
        if (!string.IsNullOrEmpty(lockedHint)) lockedHintText = lockedHint;

        if (promptTierLabel != null) UpdatePromptLabels();
        UpdateSealAndLightState();
    }

    public void ConfigureVisualAssets(
        TMP_FontAsset header,
        TMP_FontAsset body,
        Sprite keycap,
        Sprite skewFrame,
        Sprite brushDivider,
        Sprite emberDot)
    {
        headerFont = header;
        bodyFont = body;
        keycapSprite = keycap;
        skewFrameSprite = skewFrame;
        brushDividerSprite = brushDivider;
        emberSoftDotSprite = emberDot;
    }

    public void Unlock()
    {
        if (!isLocked) return;
        isLocked = false;
        UpdatePromptLabels();
        UpdateSealAndLightState();
    }

    private void Awake()
    {
        EnsureCollider();
        if (customModelRoot == null && lidPivot == null)
        {
            BuildProceduralVisuals(trackForRuntimeCleanup: true);
        }
        else if (accentLight != null)
        {
            baseLightIntensity = accentLight.intensity;
        }

        EnsurePromptUI();
        if (promptGroup != null) promptGroup.alpha = 0f;
        promptBlend = 0f;

        if (!string.IsNullOrEmpty(chestId) && PlayerInventoryService.IsChestOpened(chestId))
        {
            ApplyOpenedVisualImmediate();
        }
        else
        {
            SetLidAngle(0f);
            UpdateSealAndLightState();
        }

        UpdatePromptLabels();
        RefreshInteractKeyLabel();
    }

    private void OnEnable()
    {
        if (!ActiveChests.Contains(this)) ActiveChests.Add(this);
        GameSettingsService.OnSettingsChanged += RefreshInteractKeyLabel;
        RefreshInteractKeyLabel();
    }

    private void OnDisable()
    {
        ActiveChests.Remove(this);
        GameSettingsService.OnSettingsChanged -= RefreshInteractKeyLabel;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            if (runtimeMaterials[i] != null) Destroy(runtimeMaterials[i]);
        }
        runtimeMaterials.Clear();
    }

    private void Update()
    {
        if (playerTransform == null) ResolvePlayer();

        UpdateProximityState();
        UpdatePromptVisuals();
        UpdateAmbientGlow();
        HandleInteractInput();
    }

    private void LateUpdate()
    {
        UpdatePromptBillboardTransform();
    }

    private void ResolvePlayer()
    {
        var pc = FindAnyObjectByType<PlayerController>();
        if (pc != null)
        {
            playerTransform = pc.transform;
            return;
        }
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) playerTransform = playerObj.transform;
    }

    private void UpdateProximityState()
    {
        if (IsOpened || playerTransform == null)
        {
            IsPlayerInRange = false;
            return;
        }

        Vector3 delta = playerTransform.position - transform.position;
        float planarSq = delta.x * delta.x + delta.z * delta.z;
        IsPlayerInRange = planarSq <= interactRadius * interactRadius && Mathf.Abs(delta.y) <= maxVerticalDistance;
    }

    private bool IsClosestInteractableChest()
    {
        if (!IsPlayerInRange || IsOpened || playerTransform == null) return false;
        Vector3 myDelta = playerTransform.position - transform.position;
        float myDistSq = myDelta.x * myDelta.x + myDelta.z * myDelta.z;

        for (int i = 0; i < ActiveChests.Count; i++)
        {
            LootChest other = ActiveChests[i];
            if (other == null || other == this || other.IsOpened || !other.IsPlayerInRange) continue;
            Vector3 d = playerTransform.position - other.transform.position;
            float distSq = d.x * d.x + d.z * d.z;
            if (distSq < myDistSq - 0.0001f) return false;
            if (Mathf.Abs(distSq - myDistSq) <= 0.0001f)
            {
                int cmp = string.CompareOrdinal(other.chestId, chestId);
                if (cmp < 0 || (cmp == 0 && i < ActiveChests.IndexOf(this))) return false;
            }
        }
        return true;
    }

    private void HandleInteractInput()
    {
        if (IsOpened || !IsPlayerInRange) return;
        if (PauseMenuController.IsPaused || MasterNpcDialogueUI.IsOpen || AccessoryUpgradeUI.IsOpen || PlayerController.IsInventoryOpenAny) return;
        if (KeybindRebindService.Listening || KeybindRebindService.EndFrame == Time.frameCount) return;
        if (!IsClosestInteractableChest()) return;

        var interactAction = KeybindRebindService.Actions?.FindAction("Player/Interact", false);
        if (interactAction != null && !interactAction.enabled)
        {
            interactAction.Enable();
        }
        bool pressed = interactAction != null
            ? interactAction.WasPressedThisFrame()
            : (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame);

        if (pressed)
        {
            TryOpen();
        }
    }

    public bool TryOpen()
    {
        if (IsOpened) return false;

        if (isLocked)
        {
            PlaySound(lockedSfxOverride, UISound.Error);
            var player = FindAnyObjectByType<PlayerController>();
            if (player != null)
            {
                player.SendMessage("TriggerDefenseBanner", lockedHintText.ToUpperInvariant(), SendMessageOptions.DontRequireReceiver);
            }
            return false;
        }

        IsOpened = true;
        IsPlayerInRange = false;
        PlayerInventoryService.MarkChestOpened(chestId);

        LootToastUI.EnsureInstance(headerFont, bodyFont, brushDividerSprite, null, emberSoftDotSprite);
        LootGrantSummary summary = PlayerInventoryService.GrantLoot(loot, chestDisplayName, tier);

        if (openSfxOverride != null)
        {
            PlaySound(openSfxOverride, UISound.Confirm);
        }
        else
        {
            UIAudioHooks.PlayGameplaySfx("SFX_ChestOpen", 0.90f, 0.96f, 1.04f, UISound.Confirm);
        }

        if (openVfxPrefab != null)
        {
            Destroy(Instantiate(openVfxPrefab, transform.position + Vector3.up * 0.72f, Quaternion.identity), 2.5f);
        }
        if (openBurstEmbers != null) openBurstEmbers.Play();
        if (ambientEmbers != null) ambientEmbers.Stop(true, ParticleSystemStopBehavior.StopEmitting);

        if (openRoutine != null) StopCoroutine(openRoutine);
        if (isActiveAndEnabled && gameObject.activeInHierarchy)
        {
            openRoutine = StartCoroutine(AnimateOpenRoutine());
            StartCoroutine(AnimateFloatingLootReveal(summary));
        }
        else
        {
            ApplyOpenedVisualImmediate();
        }

        OnOpened?.Invoke(this, summary);
        return true;
    }

    public void ApplyOpenedVisualImmediate()
    {
        IsOpened = true;
        IsPlayerInRange = false;
        SetLidAngle(openLidAngleX);
        if (promptGroup != null) promptGroup.alpha = 0f;
        promptBlend = 0f;
        if (ambientEmbers != null) ambientEmbers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (accentLight != null) accentLight.intensity = 0f;
        if (innerGlowRenderer != null) innerGlowRenderer.enabled = false;
    }

    private IEnumerator AnimateOpenRoutine()
    {
        float startGlow = accentLight != null ? Mathf.Max(baseLightIntensity, 1.2f) : 0f;
        float peakGlow = tier == ChestTier.Boss ? 6.5f : (tier == ChestTier.Rare ? 5.0f : 3.4f);

        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.1f, openAnimDuration))
        {
            float c1 = 1.45f;
            float c3 = c1 + 1f;
            float x = t - 1f;
            float easeOutBack = 1f + c3 * x * x * x + c1 * x * x;
            SetLidAngle(Mathf.LerpUnclamped(0f, openLidAngleX, easeOutBack));

            if (accentLight != null)
            {
                accentLight.intensity = Mathf.Lerp(startGlow, peakGlow, Mathf.Sin(t * Mathf.PI * 0.65f));
            }
            yield return null;
        }
        SetLidAngle(openLidAngleX);

        // Gently fade chest interior gleam after opening
        float fadeTime = 1.1f;
        float fromIntensity = accentLight != null ? accentLight.intensity : 0f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / fadeTime)
        {
            if (accentLight != null) accentLight.intensity = Mathf.Lerp(fromIntensity, 0.15f, t);
            yield return null;
        }
        if (accentLight != null) accentLight.intensity = 0f;
        if (innerGlowRenderer != null) innerGlowRenderer.enabled = false;
    }

    /// <summary>
    /// Rises a glowing Ink & Ember visual reveal (the real accessory artwork and/or item icons)
    /// directly out of the opened chest lid so loot feels tangible in world space.
    /// </summary>
    private IEnumerator AnimateFloatingLootReveal(LootGrantSummary summary)
    {
        if (summary == null) yield break;

        bool hasAccessory = !string.IsNullOrEmpty(summary.UnlockedAccessoryName);

        var rootGo = new GameObject("ChestLootRevealCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        rootGo.transform.position = transform.position + Vector3.up * 0.60f;
        var canvas = rootGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 40;

        var cg = rootGo.GetComponent<CanvasGroup>();
        cg.interactable = false;
        cg.blocksRaycasts = false;
        cg.alpha = 0f;

        var rt = rootGo.GetComponent<RectTransform>();
        rt.sizeDelta = hasAccessory ? new Vector2(340f, 320f) : new Vector2(360f, 140f);
        const float baseScale = 0.0038f;
        rt.localScale = Vector3.one * (baseScale * 0.35f);

        RectTransform spinRing = null;
        if (hasAccessory)
        {
            // Radial glow backdrop
            var auraGo = new GameObject("Aura", typeof(RectTransform), typeof(Image));
            auraGo.transform.SetParent(rt, false);
            var auraImg = auraGo.GetComponent<Image>();
            auraImg.color = new Color(ForgedGold.r, ForgedGold.g, ForgedGold.b, emberSoftDotSprite != null ? 0.65f : 0.22f);
            if (emberSoftDotSprite != null) auraImg.sprite = emberSoftDotSprite;
            var aRt = auraImg.rectTransform;
            aRt.sizeDelta = new Vector2(230f, 230f);
            aRt.anchoredPosition = new Vector2(0f, 36f);

            // Rotating diamond golden seal frame
            var ringGo = new GameObject("SpinRing", typeof(RectTransform), typeof(Image));
            ringGo.transform.SetParent(rt, false);
            ringGo.GetComponent<Image>().color = new Color(ForgedGold.r, ForgedGold.g, ForgedGold.b, 0.85f);
            spinRing = ringGo.GetComponent<RectTransform>();
            spinRing.sizeDelta = new Vector2(146f, 146f);
            spinRing.anchoredPosition = new Vector2(0f, 36f);
            spinRing.localRotation = Quaternion.Euler(0f, 0f, 45f);

            var ringCut = new GameObject("RingInner", typeof(RectTransform), typeof(Image));
            ringCut.transform.SetParent(spinRing, false);
            ringCut.GetComponent<Image>().color = new Color(0.055f, 0.050f, 0.062f, 0.94f);
            var rcRt = ringCut.GetComponent<RectTransform>();
            rcRt.anchorMin = Vector2.zero;
            rcRt.anchorMax = Vector2.one;
            rcRt.offsetMin = new Vector2(4f, 4f);
            rcRt.offsetMax = new Vector2(-4f, -4f);

            // Framed square artwork showcase
            var frameGo = new GameObject("RelicFrame", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(rt, false);
            frameGo.GetComponent<Image>().color = ForgedGold;
            var fRt = frameGo.GetComponent<RectTransform>();
            fRt.sizeDelta = new Vector2(140f, 140f);
            fRt.anchoredPosition = new Vector2(0f, 36f);

            var bgGo = new GameObject("RelicBg", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(fRt, false);
            bgGo.GetComponent<Image>().color = new Color(0.065f, 0.058f, 0.072f, 0.96f);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = new Vector2(3f, 3f); bgRt.offsetMax = new Vector2(-3f, -3f);

            if (summary.UnlockedAccessoryArt != null)
            {
                var artGo = new GameObject("RelicArt", typeof(RectTransform), typeof(Image));
                artGo.transform.SetParent(bgRt, false);
                var artImg = artGo.GetComponent<Image>();
                artImg.sprite = summary.UnlockedAccessoryArt;
                artImg.preserveAspect = true;
                var arRt = artImg.rectTransform;
                arRt.anchorMin = Vector2.zero; arRt.anchorMax = Vector2.one;
                arRt.offsetMin = new Vector2(8f, 8f); arRt.offsetMax = new Vector2(-8f, -8f);
            }

            // Floating title label beneath artwork
            var titleGo = new GameObject("RelicName", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleGo.transform.SetParent(rt, false);
            var title = titleGo.GetComponent<TextMeshProUGUI>();
            if (headerFont != null) title.font = headerFont;
            title.fontSize = 26f;
            title.fontStyle = FontStyles.Bold;
            title.color = ForgedGold;
            title.alignment = TextAlignmentOptions.Center;
            title.text = summary.UnlockedAccessoryName;
            var tRt = title.rectTransform;
            tRt.sizeDelta = new Vector2(340f, 38f);
            tRt.anchoredPosition = new Vector2(0f, -64f);
        }

        // Compact floating mini icon strip (gold / stones / consumables)
        var rowGo = new GameObject("MiniIcons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        rowGo.transform.SetParent(rt, false);
        var rowRt = rowGo.GetComponent<RectTransform>();
        rowRt.sizeDelta = new Vector2(340f, 54f);
        rowRt.anchoredPosition = hasAccessory ? new Vector2(0f, -112f) : Vector2.zero;
        var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 8f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;

        void AddMini(Color col, string qty, Action<RectTransform> draw)
        {
            var mFrame = new GameObject("Mini", typeof(RectTransform), typeof(Image));
            mFrame.transform.SetParent(rowRt, false);
            mFrame.GetComponent<Image>().color = col;
            var mfRt = mFrame.GetComponent<RectTransform>();
            mfRt.sizeDelta = new Vector2(52f, 52f);

            var mBg = new GameObject("Bg", typeof(RectTransform), typeof(Image));
            mBg.transform.SetParent(mfRt, false);
            mBg.GetComponent<Image>().color = new Color(0.06f, 0.055f, 0.068f, 0.94f);
            var mbRt = mBg.GetComponent<RectTransform>();
            mbRt.anchorMin = Vector2.zero; mbRt.anchorMax = Vector2.one;
            mbRt.offsetMin = new Vector2(2f, 2f); mbRt.offsetMax = new Vector2(-2f, -2f);

            var ic = new GameObject("Ic", typeof(RectTransform));
            ic.transform.SetParent(mbRt, false);
            var icRt = ic.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.12f, 0.24f);
            icRt.anchorMax = new Vector2(0.88f, 0.92f);
            icRt.offsetMin = Vector2.zero; icRt.offsetMax = Vector2.zero;
            draw(icRt);

            var qGo = new GameObject("Q", typeof(RectTransform), typeof(TextMeshProUGUI));
            qGo.transform.SetParent(mbRt, false);
            var qt = qGo.GetComponent<TextMeshProUGUI>();
            if (bodyFont != null) qt.font = bodyFont;
            qt.fontSize = 11f;
            qt.fontStyle = FontStyles.Bold;
            qt.color = BoneIvory;
            qt.alignment = TextAlignmentOptions.Bottom;
            qt.text = qty;
            var qr = qt.rectTransform;
            qr.anchorMin = Vector2.zero; qr.anchorMax = Vector2.one;
            qr.offsetMin = Vector2.zero; qr.offsetMax = Vector2.zero;
        }

        if (summary.GoldAdded > 0) AddMini(ForgedGold, $"+{summary.GoldAdded}", r => ItemIconRenderer.BuildGoldIcon(r, null));
        if (summary.StoneTier1Added > 0) AddMini(BoneIvory, $"×{summary.StoneTier1Added}", r => ItemIconRenderer.BuildStoneIcon(r, 1));
        if (summary.StoneTier2Added > 0) AddMini(Vermilion, $"×{summary.StoneTier2Added}", r => ItemIconRenderer.BuildStoneIcon(r, 2));
        if (summary.StoneTier3Added > 0) AddMini(ForgedGold, $"×{summary.StoneTier3Added}", r => ItemIconRenderer.BuildStoneIcon(r, 3));
        for (int i = 0; i < summary.Consumables.Count && rowRt.childCount < 5; i++)
        {
            var c = summary.Consumables[i];
            if (c.Added <= 0) continue;
            int idx = c.SlotIndex;
            AddMini(ItemIconRenderer.GetConsumableAccent(idx), $"×{c.Added}", r => ItemIconRenderer.BuildConsumableIcon(r, idx));
        }

        Vector3 startPos = transform.position + Vector3.up * 0.62f;
        Vector3 peakPos = transform.position + Vector3.up * (hasAccessory ? 1.62f : 1.38f);

        void FaceCam()
        {
            if (cachedCamera == null || !cachedCamera.isActiveAndEnabled) cachedCamera = Camera.main;
            if (cachedCamera != null) rootGo.transform.rotation = cachedCamera.transform.rotation;
        }

        // Rise & pop open
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.44f)
        {
            if (rootGo == null) yield break;
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            rootGo.transform.position = Vector3.Lerp(startPos, peakPos, ease);
            rt.localScale = Vector3.one * (baseScale * Mathf.Lerp(0.35f, 1.0f, ease));
            cg.alpha = Mathf.Clamp01(t * 2.4f);
            if (spinRing != null) spinRing.Rotate(0f, 0f, -38f * Time.deltaTime);
            FaceCam();
            yield return null;
        }

        // Gentle hover & rotate
        float hoverTime = hasAccessory ? 2.4f : 1.7f;
        for (float e = 0f; e < hoverTime; e += Time.deltaTime)
        {
            if (rootGo == null) yield break;
            float bob = Mathf.Sin(e * 3.1f) * 0.055f;
            rootGo.transform.position = peakPos + Vector3.up * bob;
            if (spinRing != null) spinRing.Rotate(0f, 0f, -26f * Time.deltaTime);
            FaceCam();
            yield return null;
        }

        // Float upward & fade out
        Vector3 endPos = peakPos + Vector3.up * 0.45f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.50f)
        {
            if (rootGo == null) yield break;
            rootGo.transform.position = Vector3.Lerp(peakPos, endPos, t);
            cg.alpha = 1f - t;
            if (spinRing != null) spinRing.Rotate(0f, 0f, -26f * Time.deltaTime);
            FaceCam();
            yield return null;
        }

        if (rootGo != null) Destroy(rootGo);
    }

    private void SetLidAngle(float angleX)
    {
        if (lidPivot != null)
        {
            lidPivot.localRotation = Quaternion.Euler(angleX, 0f, 0f);
        }
    }

    private void UpdateAmbientGlow()
    {
        if (IsOpened || accentLight == null) return;
        float targetBase = isLocked ? baseLightIntensity * 0.25f : baseLightIntensity;
        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * (tier == ChestTier.Common ? 1.8f : 2.9f) + transform.position.x);
        accentLight.intensity = targetBase * pulse;
    }

    private void UpdateSealAndLightState()
    {
        if (accentLight != null)
        {
            if (baseLightIntensity <= 0.01f)
            {
                baseLightIntensity = tier == ChestTier.Boss ? 2.4f : (tier == ChestTier.Rare ? 1.75f : 1.05f);
            }
            accentLight.color = isLocked ? new Color(0.45f, 0.44f, 0.48f) : GetTierAccentColor(tier);
            accentLight.intensity = IsOpened ? 0f : (isLocked ? baseLightIntensity * 0.25f : baseLightIntensity);
        }
        if (ambientEmbers != null)
        {
            if (!IsOpened && !isLocked && tier != ChestTier.Common)
            {
                if (!ambientEmbers.isPlaying) ambientEmbers.Play();
            }
            else if (ambientEmbers.isPlaying)
            {
                ambientEmbers.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }

    private void PlaySound(AudioClip overrideClip, UISound fallback)
    {
        if (overrideClip != null)
        {
            if (localAudio == null)
            {
                localAudio = gameObject.AddComponent<AudioSource>();
                localAudio.spatialBlend = 0.65f;
                localAudio.playOnAwake = false;
            }
            localAudio.PlayOneShot(overrideClip, 0.85f);
            return;
        }
        UIAudioHooks.Play(fallback);
    }

    private void RefreshInteractKeyLabel()
    {
        string display = KeybindRebindService.GetDisplayLabel("Interact", "E");
        if (!string.IsNullOrEmpty(display) && promptKeyLabel != null)
        {
            promptKeyLabel.text = display;
        }
    }

    private void UpdatePromptLabels()
    {
        if (promptActionLabel != null)
        {
            promptActionLabel.text = isLocked ? lockedHintText : $"Mở {chestDisplayName}";
            promptActionLabel.color = isLocked ? new Color(0.72f, 0.70f, 0.66f) : BoneIvory;
        }
        if (promptTierLabel != null)
        {
            promptTierLabel.text = PlayerInventoryService.GetTierLabel(tier);
            promptTierLabel.color = GetTierAccentColor(tier);
        }
    }

    private void UpdatePromptVisuals()
    {
        if (promptGroup == null) return;
        bool blocked = PauseMenuController.IsPaused || MasterNpcDialogueUI.IsOpen || AccessoryUpgradeUI.IsOpen || PlayerController.IsInventoryOpenAny;
        bool shouldShow = !IsOpened && IsPlayerInRange && !blocked && IsClosestInteractableChest();
        promptBlend = Mathf.MoveTowards(promptBlend, shouldShow ? 1f : 0f, Time.unscaledDeltaTime * 9f);
        float eased = 1f - Mathf.Pow(1f - promptBlend, 3f);
        promptGroup.alpha = eased;

        if (promptRootRect != null)
        {
            float scaleMul = Mathf.Lerp(0.88f, 1f, eased);
            promptRootRect.localScale = Vector3.one * (promptWorldScale * scaleMul);
        }
    }

    private void UpdatePromptBillboardTransform()
    {
        if (promptCanvas == null) return;
        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled) cachedCamera = Camera.main;

        Vector3 anchor = transform.position + Vector3.up * promptHeight;
        if (cachedCamera != null)
        {
            Vector3 toCam = cachedCamera.transform.position - anchor;
            toCam.y = 0f;
            Vector3 offset = toCam.sqrMagnitude > 0.0001f ? toCam.normalized * promptCameraOffset : Vector3.zero;
            promptCanvas.transform.position = anchor + offset;
            promptCanvas.transform.rotation = cachedCamera.transform.rotation;
        }
        else
        {
            promptCanvas.transform.position = anchor;
        }
    }

    private void EnsureCollider()
    {
        if (GetComponent<Collider>() != null) return;
        var col = gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.42f, 0f);
        col.size = new Vector3(1.18f, 0.84f, 0.76f);
    }

    private void EnsurePromptUI()
    {
        Transform existing = transform.Find("ChestPromptCanvas");
        if (existing != null) Destroy(existing.gameObject);

        var canvasGo = new GameObject("ChestPromptCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        canvasGo.transform.SetParent(transform, false);
        promptCanvas = canvasGo.GetComponent<Canvas>();
        promptCanvas.renderMode = RenderMode.WorldSpace;
        promptCanvas.sortingOrder = 25;

        promptGroup = canvasGo.GetComponent<CanvasGroup>();
        promptGroup.interactable = false;
        promptGroup.blocksRaycasts = false;

        promptRootRect = canvasGo.GetComponent<RectTransform>();
        promptRootRect.sizeDelta = new Vector2(440f, 98f);
        promptRootRect.localScale = Vector3.one * promptWorldScale;

        ZenithInkTheme.ResolveFonts(ref headerFont, ref bodyFont);

        // Tier tag above prompt
        var tierGo = new GameObject("TierLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        tierGo.transform.SetParent(promptRootRect, false);
        promptTierLabel = tierGo.GetComponent<TextMeshProUGUI>();
        if (headerFont != null) promptTierLabel.font = headerFont;
        promptTierLabel.fontSize = 20f;
        promptTierLabel.fontStyle = FontStyles.Bold;
        promptTierLabel.alignment = TextAlignmentOptions.Center;
        promptTierLabel.characterSpacing = 4f;
        var tierRt = promptTierLabel.rectTransform;
        tierRt.anchorMin = new Vector2(0f, 1f);
        tierRt.anchorMax = new Vector2(1f, 1f);
        tierRt.pivot = new Vector2(0.5f, 1f);
        tierRt.anchoredPosition = new Vector2(0f, 0f);
        tierRt.sizeDelta = new Vector2(0f, 26f);

        // Prompt bar
        var barGo = new GameObject("Bar", typeof(RectTransform), typeof(Image));
        barGo.transform.SetParent(promptRootRect, false);
        var barRt = barGo.GetComponent<RectTransform>();
        barRt.anchorMin = new Vector2(0.5f, 0f);
        barRt.anchorMax = new Vector2(0.5f, 0f);
        barRt.pivot = new Vector2(0.5f, 0f);
        barRt.anchoredPosition = new Vector2(0f, 4f);
        barRt.sizeDelta = new Vector2(400f, 60f);
        var barImg = barGo.GetComponent<Image>();
        barImg.color = InkObsidian;
        if (skewFrameSprite != null)
        {
            barImg.sprite = skewFrameSprite;
            barImg.type = Image.Type.Sliced;
        }

        // Accent underline
        var lineGo = new GameObject("AccentLine", typeof(RectTransform), typeof(Image));
        lineGo.transform.SetParent(barRt, false);
        var lineRt = lineGo.GetComponent<RectTransform>();
        lineRt.anchorMin = new Vector2(0.06f, 0f);
        lineRt.anchorMax = new Vector2(0.94f, 0f);
        lineRt.pivot = new Vector2(0.5f, 0f);
        lineRt.anchoredPosition = new Vector2(0f, 2f);
        lineRt.sizeDelta = new Vector2(0f, 3f);
        var lineImg = lineGo.GetComponent<Image>();
        lineImg.color = GetTierAccentColor(tier);
        if (brushDividerSprite != null) lineImg.sprite = brushDividerSprite;

        // Keycap box
        var keyGo = new GameObject("Keycap", typeof(RectTransform), typeof(Image));
        keyGo.transform.SetParent(barRt, false);
        var keyRt = keyGo.GetComponent<RectTransform>();
        keyRt.anchorMin = new Vector2(0f, 0.5f);
        keyRt.anchorMax = new Vector2(0f, 0.5f);
        keyRt.pivot = new Vector2(0f, 0.5f);
        keyRt.anchoredPosition = new Vector2(20f, 1f);
        keyRt.sizeDelta = new Vector2(40f, 40f);
        var keyImg = keyGo.GetComponent<Image>();
        keyImg.color = keycapSprite != null ? GetTierAccentColor(tier) : SlateSurface;
        if (keycapSprite != null)
        {
            keyImg.sprite = keycapSprite;
            keyImg.type = Image.Type.Sliced;
        }

        var keyTxtGo = new GameObject("KeyText", typeof(RectTransform), typeof(TextMeshProUGUI));
        keyTxtGo.transform.SetParent(keyRt, false);
        promptKeyLabel = keyTxtGo.GetComponent<TextMeshProUGUI>();
        if (bodyFont != null) promptKeyLabel.font = bodyFont;
        promptKeyLabel.fontSize = 21f;
        promptKeyLabel.fontStyle = FontStyles.Bold;
        promptKeyLabel.color = BoneIvory;
        promptKeyLabel.alignment = TextAlignmentOptions.Center;
        promptKeyLabel.text = "E";
        var keyTxtRt = promptKeyLabel.rectTransform;
        keyTxtRt.anchorMin = Vector2.zero;
        keyTxtRt.anchorMax = Vector2.one;
        keyTxtRt.offsetMin = Vector2.zero;
        keyTxtRt.offsetMax = Vector2.zero;

        // Action text
        var actGo = new GameObject("ActionText", typeof(RectTransform), typeof(TextMeshProUGUI));
        actGo.transform.SetParent(barRt, false);
        promptActionLabel = actGo.GetComponent<TextMeshProUGUI>();
        if (bodyFont != null) promptActionLabel.font = bodyFont;
        promptActionLabel.fontSize = 23f;
        promptActionLabel.fontStyle = FontStyles.Bold;
        promptActionLabel.color = BoneIvory;
        promptActionLabel.alignment = TextAlignmentOptions.MidlineLeft;
        promptActionLabel.textWrappingMode = TextWrappingModes.NoWrap;
        promptActionLabel.overflowMode = TextOverflowModes.Ellipsis;
        var actRt = promptActionLabel.rectTransform;
        actRt.anchorMin = Vector2.zero;
        actRt.anchorMax = Vector2.one;
        actRt.offsetMin = new Vector2(74f, 0f);
        actRt.offsetMax = new Vector2(-18f, 0f);
    }

    public static Color GetTierAccentColor(ChestTier t)
    {
        switch (t)
        {
            case ChestTier.Rare: return ForgedGold;
            case ChestTier.Boss: return new Color(1.0f, 0.42f, 0.18f, 1f);
            default: return AntiqueBronze;
        }
    }

    /// <summary>
    /// Builds stylized procedural Ink & Ember chest geometry (used both by Editor prefab setup
    /// with persistent material assets and as a runtime fallback if spawned via AddComponent).
    /// </summary>
    public void BuildProceduralVisuals(
        Material bodyMatOverride = null,
        Material trimMatOverride = null,
        Material sealMatOverride = null,
        Material innerGlowMatOverride = null,
        Material particleMatOverride = null,
        bool trackForRuntimeCleanup = false)
    {
        Transform old = transform.Find("ProceduralChestVisual");
        if (old != null)
        {
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }

        EnsureCollider();

        var root = new GameObject("ProceduralChestVisual").transform;
        root.SetParent(transform, false);

        Material bodyMat = bodyMatOverride != null ? bodyMatOverride : CreateLitMaterial(GetBodyColor(tier), 0.12f, 0.48f, Color.black, trackForRuntimeCleanup);
        Material trimMat = trimMatOverride != null ? trimMatOverride : CreateLitMaterial(GetTrimColor(tier), 0.85f, 0.72f, Color.black, trackForRuntimeCleanup);
        Color sealColor = GetSealEmission(tier);
        Material sealMat = sealMatOverride != null ? sealMatOverride : CreateLitMaterial(GetTierAccentColor(tier), 0.5f, 0.8f, sealColor, trackForRuntimeCleanup);
        Material innerMat = innerGlowMatOverride != null ? innerGlowMatOverride : CreateLitMaterial(ForgedGold, 0.1f, 0.9f, GetTierAccentColor(tier) * 2.6f, trackForRuntimeCleanup);

        // Stepped stone/obsidian plinth
        AddPart(root, "Plinth", new Vector3(0f, 0.045f, 0f), new Vector3(1.16f, 0.09f, 0.74f), trimMat);
        // Main lacquered timber body
        AddPart(root, "Body", new Vector3(0f, 0.30f, 0f), new Vector3(1.06f, 0.44f, 0.64f), bodyMat);
        // Inner warm glow slab revealed when lid flips open
        var glowPart = AddPart(root, "InnerGlow", new Vector3(0f, 0.505f, 0f), new Vector3(0.94f, 0.03f, 0.52f), innerMat);
        innerGlowRenderer = glowPart.GetComponent<Renderer>();
        innerGlowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Horizontal upper & lower body bands
        AddPart(root, "Band_Bottom", new Vector3(0f, 0.12f, 0f), new Vector3(1.10f, 0.055f, 0.68f), trimMat);
        AddPart(root, "Band_Lip", new Vector3(0f, 0.50f, 0f), new Vector3(1.11f, 0.055f, 0.69f), trimMat);

        // Corner armored pillars & vertical straps
        float[] sx = { -0.51f, -0.26f, 0.26f, 0.51f };
        for (int i = 0; i < sx.Length; i++)
        {
            bool isCorner = Mathf.Abs(sx[i]) > 0.45f;
            AddPart(root, $"Strap_V_{i}", new Vector3(sx[i], 0.31f, 0f),
                new Vector3(isCorner ? 0.085f : 0.055f, 0.43f, isCorner ? 0.69f : 0.675f), trimMat);
        }

        // Front lockplate + rotated Ink & Ember diamond seal medallion (faces +Z local forward)
        AddPart(root, "LockPlate", new Vector3(0f, 0.42f, 0.34f), new Vector3(0.24f, 0.22f, 0.04f), trimMat);
        var sealGo = AddPart(root, "SealMedallion", new Vector3(0f, 0.42f, 0.365f), new Vector3(0.115f, 0.115f, 0.03f), sealMat);
        sealGo.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        sealRenderer = sealGo.GetComponent<Renderer>();

        // Side carry ring brackets
        AddPart(root, "Handle_L", new Vector3(-0.56f, 0.34f, 0f), new Vector3(0.05f, 0.11f, 0.19f), trimMat);
        AddPart(root, "Handle_R", new Vector3(0.56f, 0.34f, 0f), new Vector3(0.05f, 0.11f, 0.19f), trimMat);

        // Hinged lid pivot at the back top edge (local Z = -0.33, Y = 0.525)
        var pivotGo = new GameObject("LidPivot");
        pivotGo.transform.SetParent(root, false);
        pivotGo.transform.localPosition = new Vector3(0f, 0.525f, -0.33f);
        lidPivot = pivotGo.transform;

        // Chamfered 2-tier martial-arts lacquer lid
        AddPart(lidPivot, "Lid_Base", new Vector3(0f, 0.075f, 0.33f), new Vector3(1.10f, 0.15f, 0.68f), bodyMat);
        AddPart(lidPivot, "Lid_Crown", new Vector3(0f, 0.185f, 0.33f), new Vector3(0.98f, 0.09f, 0.54f), bodyMat);
        AddPart(lidPivot, "Lid_TrimRim", new Vector3(0f, 0.02f, 0.33f), new Vector3(1.13f, 0.045f, 0.71f), trimMat);
        AddPart(lidPivot, "Lid_Crest", new Vector3(0f, 0.235f, 0.33f), new Vector3(0.76f, 0.035f, 0.12f), trimMat);

        for (int i = 0; i < sx.Length; i++)
        {
            bool isCorner = Mathf.Abs(sx[i]) > 0.45f;
            AddPart(lidPivot, $"Lid_Strap_{i}", new Vector3(sx[i], 0.11f, 0.33f),
                new Vector3(isCorner ? 0.085f : 0.055f, 0.19f, isCorner ? 0.70f : 0.68f), trimMat);
        }

        // Front latch tongue & rear hinges
        AddPart(lidPivot, "Lid_Latch", new Vector3(0f, -0.02f, 0.68f), new Vector3(0.11f, 0.12f, 0.045f), trimMat);
        AddPart(lidPivot, "Hinge_L", new Vector3(-0.34f, 0f, -0.01f), new Vector3(0.12f, 0.07f, 0.06f), trimMat);
        AddPart(lidPivot, "Hinge_R", new Vector3(0.34f, 0f, -0.01f), new Vector3(0.12f, 0.07f, 0.06f), trimMat);

        // Boss tier gets ceremonial corner finial wings
        if (tier == ChestTier.Boss)
        {
            var finL = AddPart(lidPivot, "Boss_Finial_L", new Vector3(-0.52f, 0.24f, 0.33f), new Vector3(0.14f, 0.07f, 0.20f), sealMat);
            finL.transform.localRotation = Quaternion.Euler(0f, 0f, 24f);
            var finR = AddPart(lidPivot, "Boss_Finial_R", new Vector3(0.52f, 0.24f, 0.33f), new Vector3(0.14f, 0.07f, 0.20f), sealMat);
            finR.transform.localRotation = Quaternion.Euler(0f, 0f, -24f);
        }

        // Accent URP PointLight
        var lightGo = new GameObject("AccentLight", typeof(Light));
        lightGo.transform.SetParent(root, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.86f, 0.16f);
        accentLight = lightGo.GetComponent<Light>();
        accentLight.type = LightType.Point;
        accentLight.range = tier == ChestTier.Boss ? 5.2f : (tier == ChestTier.Rare ? 4.2f : 3.0f);
        baseLightIntensity = tier == ChestTier.Boss ? 2.4f : (tier == ChestTier.Rare ? 1.75f : 1.05f);
        accentLight.intensity = baseLightIntensity;
        accentLight.color = GetTierAccentColor(tier);
        accentLight.shadows = LightShadows.None;

        // Ambient & open-burst ember particles
        Material ptMat = particleMatOverride != null ? particleMatOverride : CreateParticleMaterial(trackForRuntimeCleanup);
        ambientEmbers = CreateEmberSystem(root, "AmbientEmbers", looping: true, burstCount: 0, rate: tier == ChestTier.Boss ? 12f : 7f, ptMat);
        openBurstEmbers = CreateEmberSystem(root, "OpenBurstEmbers", looping: false, burstCount: tier == ChestTier.Boss ? 48 : (tier == ChestTier.Rare ? 34 : 22), rate: 0f, ptMat);
        if (tier == ChestTier.Common) ambientEmbers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private ParticleSystem CreateEmberSystem(Transform parent, string objName, bool looping, int burstCount, float rate, Material mat)
    {
        var go = new GameObject(objName, typeof(ParticleSystem));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0.56f, 0f);
        var ps = go.GetComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = looping;
        main.playOnAwake = looping && tier != ChestTier.Common;
        main.duration = looping ? 2f : 1.1f;
        main.startLifetime = looping ? new ParticleSystem.MinMaxCurve(1.0f, 1.8f) : new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
        main.startSpeed = looping ? new ParticleSystem.MinMaxCurve(0.25f, 0.65f) : new ParticleSystem.MinMaxCurve(1.8f, 4.2f);
        main.startSize = looping ? new ParticleSystem.MinMaxCurve(0.05f, 0.11f) : new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.gravityModifier = looping ? -0.08f : 0.35f;
        Color c = GetTierAccentColor(tier);
        main.startColor = new ParticleSystem.MinMaxGradient(BoneIvory, c);
        main.maxParticles = 64;

        var emission = ps.emission;
        emission.rateOverTime = rate;
        if (burstCount > 0)
        {
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });
        }

        var shape = ps.shape;
        shape.shapeType = looping ? ParticleSystemShapeType.Box : ParticleSystemShapeType.Cone;
        if (looping) shape.scale = new Vector3(0.95f, 0.1f, 0.52f);
        else { shape.angle = 42f; shape.radius = 0.25f; shape.rotation = new Vector3(-90f, 0f, 0f); }

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(BoneIvory, 0f), new GradientColorKey(c, 0.5f), new GradientColorKey(Vermilion, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0f, 1f) });
        colLife.color = grad;

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        return ps;
    }

    private static GameObject AddPart(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (go.TryGetComponent(out Collider c))
        {
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    public static Color GetBodyColor(ChestTier t)
    {
        switch (t)
        {
            case ChestTier.Rare: return new Color(0.28f, 0.08f, 0.07f, 1f);
            case ChestTier.Boss: return new Color(0.075f, 0.065f, 0.09f, 1f);
            default: return new Color(0.115f, 0.100f, 0.105f, 1f);
        }
    }

    public static Color GetTrimColor(ChestTier t)
    {
        switch (t)
        {
            case ChestTier.Rare: return ForgedGold;
            case ChestTier.Boss: return new Color(0.98f, 0.76f, 0.28f, 1f);
            default: return AntiqueBronze;
        }
    }

    public static Color GetSealEmission(ChestTier t)
    {
        switch (t)
        {
            case ChestTier.Rare: return Jade * 2.4f;
            case ChestTier.Boss: return Vermilion * 3.4f;
            default: return ForgedGold * 1.4f;
        }
    }

    private Material CreateLitMaterial(Color baseColor, float metallic, float smoothness, Color emission, bool track)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        var mat = new Material(sh);
        mat.color = baseColor;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (emission.maxColorComponent > 0.01f && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
        }
        if (track) runtimeMaterials.Add(mat);
        return mat;
    }

    private Material CreateParticleMaterial(bool track)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        var mat = new Material(sh);
        if (emberSoftDotSprite != null && emberSoftDotSprite.texture != null)
        {
            mat.mainTexture = emberSoftDotSprite.texture;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", emberSoftDotSprite.texture);
        }
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive glow
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        if (track) runtimeMaterials.Add(mat);
        return mat;
    }
}
