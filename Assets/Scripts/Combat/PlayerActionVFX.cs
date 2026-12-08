using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Commercial-grade Ink & Ember 3D action VFX + procedural upper-body drinking gesture:
/// - Reuses Zenith/VFX/ErosionFire, Zenith/VFX/InkSmoke, Zenith/VFX/HeatHaze & Zenith/VFX/QiWard (true Fresnel rim!)
/// - Smooth 24-sided lathe-revolved 3D vessels (Taoist Jade Gourd, Celadon Teacup, Imperial Bronze Vial)
/// - LateUpdate() layered drinking pose (arm lifts to lips, head tilts back, exhales glowing Qi mist,
///   auto-cancels seamlessly the instant the player attacks, dodges, avoids, or guards!)
/// - 3-beat VFX orchestration (anticipation -> sip/absorption climax -> organic Perlin-erosion hang)
/// - Zero untextured square quads, zero flat neon hoops, zero opaque sphere eggs.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerActionVFX : MonoBehaviour
{
    [Header("Studio Ink & Ember Assets (wired by ChestSystemSetup)")]
    [SerializeField] private Texture2D texSwirl;
    [SerializeField] private Texture2D texSmoke;
    [SerializeField] private Texture2D texSpark;
    [SerializeField] private Texture2D texCross;
    [SerializeField] private Texture2D texScorch;
    [SerializeField] private Texture2D texSlash;
    [SerializeField] private Texture2D texInkSplash;
    [SerializeField] private Texture2D texNoise;
    [SerializeField] private Texture2D texCracks;
    [SerializeField] private Texture2D texRamp;
    [SerializeField] private Texture2D texSoftDot;
    [SerializeField] private Mesh mantleSpiralMesh;
    [SerializeField] private Mesh swingArcMesh;

    // Restrained, rich Ink & Ember HDR palettes (deep contrast against dojo & boss arena!)
    private static readonly Color JadeCore = new Color(0.14f, 0.84f, 0.46f, 1f);
    private static readonly Color JadeDeep = new Color(0.06f, 0.38f, 0.22f, 0.46f);
    private static readonly Color JadeGold = new Color(0.95f, 0.96f, 0.62f, 1f);
    private static readonly Color TeaCeladon = new Color(0.32f, 0.86f, 0.98f, 1f);
    private static readonly Color TeaDeep = new Color(0.14f, 0.46f, 0.62f, 0.46f);
    private static readonly Color TeaGold = new Color(0.98f, 0.86f, 0.52f, 1f);
    private static readonly Color ForgedGold = new Color(0.90f, 0.66f, 0.23f, 1f);
    private static readonly Color GoldHot = new Color(1.00f, 0.94f, 0.66f, 1f);
    private static readonly Color Vermilion = new Color(0.92f, 0.24f, 0.13f, 1f);
    private static readonly Color SumiInk = new Color(0.030f, 0.030f, 0.042f, 0.88f);

    // Sekiro-inspired combat contrast palettes
    private static readonly Color ParryWhiteHot = new Color(1.00f, 0.97f, 0.84f, 1f);
    private static readonly Color ParryGold = new Color(1.00f, 0.72f, 0.18f, 1f);
    private static readonly Color ParryAmber = new Color(0.98f, 0.42f, 0.08f, 1f);
    private static readonly Color BlockBronze = new Color(0.94f, 0.50f, 0.16f, 1f);
    private static readonly Color BlockEmber = new Color(0.62f, 0.28f, 0.09f, 1f);
    private static readonly Color BlockSmokeCol = new Color(0.24f, 0.21f, 0.19f, 0.40f);
    private static readonly Color DustAsh = new Color(0.76f, 0.71f, 0.63f, 0.56f);
    private static readonly Color SlashIvory = new Color(0.94f, 0.92f, 0.88f, 0.86f);
    private static readonly Color AvoidCyan = new Color(0.76f, 0.96f, 1.00f, 1f);
    private static readonly Color DeathblowCrimson = new Color(0.96f, 0.14f, 0.08f, 1f);
    private static readonly Color DeathblowHot = new Color(1.00f, 0.78f, 0.34f, 1f);

    // Cached across scene transitions so LavaBossArena inherits wired textures automatically
    private static Texture2D sSwirl, sSmoke, sSpark, sCross, sScorch, sSlash, sInkSplash, sNoise, sCracks, sRamp, sSoftDot;
    private static Mesh sSpiralMesh, sSwingArcMesh;

    private readonly List<Object> ownedAssets = new List<Object>();
    private Texture2D fbSoftDot, fbSoftRing, fbSpark, fbNoise;
    private Mesh runtimeSpiralMesh, runtimeSwingArcMesh, bellMesh, sphereMesh;
    private Mesh gourdMesh, cupMesh, vialMesh;

    // Stylized materials
    private Material matJadeSwirl, matJadeRing, matJadeRibbon, matJadeGoldRibbon, matJadeSmoke, matJadeSpark, matJadeFlash, matJadeBokeh;
    private Material matTeaRing, matTeaSwirl, matTeaRibbon, matTeaGoldRibbon, matTeaSmoke, matTeaSpark, matTeaFlash, matTeaBokeh;
    private Material matGoldSwirl, matGoldRibbon, matGoldRing, matGoldSpark, matGoldFlash, matGoldBokeh, matQiWardBell;
    private Material matEmberFlame, matEmberSpark;
    private Material matVoidSmoke, matVoidSpark;
    private Material matInkSplash, matHeatHaze, matThunderBolt;

    // Sekiro combat materials
    private Material matParryCore, matParryGoldFlash, matParryRing, matParryAmberSwirl, matParrySparks;
    private Material matBlockSpark, matBlockFlare, matBlockSmoke;
    private Material matDodgeDust, matDodgeStreak, matAvoidFlash;
    private Material matSlashLight, matSlashHeavy, matSlashHotEdge, matSlashInk;
    private Material matDeathblowFlash, matDeathblowRing, matDeathblowSwirl, matDeathblowSparks;

    // Persistent Iron Skin (Kim Chung Trao) — Fresnel QiWard Bell + helical calligraphy ribbons + ground seal + filings
    private GameObject ironSkinRoot;
    private Transform ironBellTf;
    private ParticleSystem[] ironSystems;
    private Light ironLight;
    private float ironHitFlash;
    private bool ironWasActive;

    // Persistent Tiger Shield (Bach Ho Tran Tam) — jade-gold brush ground seal + soft rising bokeh
    private GameObject tigerRoot;
    private ParticleSystem[] tigerSystems;
    private Light tigerLight;

    // Persistent Ember Fist (Liet Diem Phan Kich) — ErosionFire flame wrapped around right fist
    private GameObject emberFistRoot;
    private ParticleSystem[] emberFistSystems;
    private Light emberFistLight;

    // Procedural Upper-Body Drinking Gesture state (runs in LateUpdate after Animator)
    private enum HandPropKind { JadeGourd, CeladonCup, BronzeVial }
    private PlayerController playerCtrl;
    private CharacterController cachedCC;
    private Animator cachedAnimator;
    private Transform boneRightUpperArm, boneRightLowerArm, boneRightHand, boneHead, boneChest;
    private GameObject activeHandProp;
    private Coroutine handPropRoutine;
    private bool isDrinking;
    private float drinkElapsed;
    private float drinkDuration;
    private bool drinkBreathEmitted;
    private HandPropKind drinkKind;

    private bool materialsReady;

    public bool IsIronSkinVisualActive => ironSkinRoot != null && ironSkinRoot.activeSelf;
    public bool IsTigerShieldVisualActive => tigerRoot != null && tigerRoot.activeSelf;
    public bool IsEmberFistVisualActive => emberFistRoot != null && emberFistRoot.activeSelf;
    public bool IsDrinkingGestureActive => isDrinking;
    public int EffectsPlayedCount { get; private set; }

    public void ConfigureAssets(
        Texture2D swirl, Texture2D smoke, Texture2D spark, Texture2D cross, Texture2D scorch,
        Texture2D slash, Texture2D inkSplash, Texture2D noise, Texture2D ramp, Texture2D softDot,
        Mesh spiralMesh, Texture2D cracks = null, Mesh swingArc = null)
    {
        texSwirl = swirl;
        texSmoke = smoke;
        texSpark = spark;
        texCross = cross;
        texScorch = scorch;
        texSlash = slash;
        texInkSplash = inkSplash;
        texNoise = noise;
        texCracks = cracks;
        texRamp = ramp;
        texSoftDot = softDot;
        mantleSpiralMesh = spiralMesh;
        if (swingArc != null) swingArcMesh = swingArc;
        CacheStaticRefs();
    }

    private void CacheStaticRefs()
    {
        if (texSwirl) sSwirl = texSwirl; else if (sSwirl) texSwirl = sSwirl;
        if (texSmoke) sSmoke = texSmoke; else if (sSmoke) texSmoke = sSmoke;
        if (texSpark) sSpark = texSpark; else if (sSpark) texSpark = sSpark;
        if (texCross) sCross = texCross; else if (sCross) texCross = sCross;
        if (texScorch) sScorch = texScorch; else if (sScorch) texScorch = sScorch;
        if (texSlash) sSlash = texSlash; else if (sSlash) texSlash = sSlash;
        if (texInkSplash) sInkSplash = texInkSplash; else if (sInkSplash) texInkSplash = sInkSplash;
        if (texNoise) sNoise = texNoise; else if (sNoise) texNoise = sNoise;
        if (texCracks) sCracks = texCracks; else if (sCracks) texCracks = sCracks;
        if (texRamp) sRamp = texRamp; else if (sRamp) texRamp = sRamp;
        if (texSoftDot) sSoftDot = texSoftDot; else if (sSoftDot) texSoftDot = sSoftDot;
        if (mantleSpiralMesh) sSpiralMesh = mantleSpiralMesh; else if (sSpiralMesh) mantleSpiralMesh = sSpiralMesh;
        if (swingArcMesh) sSwingArcMesh = swingArcMesh; else if (sSwingArcMesh) swingArcMesh = sSwingArcMesh;
    }

    private void Awake()
    {
        playerCtrl = GetComponent<PlayerController>();
        cachedCC = GetComponent<CharacterController>();
        CacheBones();
        CacheStaticRefs();
        EnsureMaterials();
    }

    /// <summary>Pivot-independent floor contact point (works for both waist-pivot ZenithUnity & foot-pivot LavaBossArena).</summary>
    public Vector3 GetFootPosition()
    {
        if (cachedCC == null) cachedCC = GetComponent<CharacterController>();
        if (cachedCC != null && cachedCC.enabled)
        {
            return new Vector3(transform.position.x, cachedCC.bounds.min.y, transform.position.z);
        }
        if (cachedCC != null)
        {
            float half = Mathf.Max(cachedCC.height * 0.5f, cachedCC.radius) * Mathf.Abs(transform.lossyScale.y);
            float cy = transform.position.y + cachedCC.center.y * transform.lossyScale.y;
            return new Vector3(transform.position.x, cy - half, transform.position.z);
        }
        return transform.position;
    }

    private float GetFootLocalY()
    {
        float sy = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));
        return (GetFootPosition().y - transform.position.y) / sy;
    }

    /// <summary>Pivot-independent torso/chest world position for guard clashes, swings, and bursts.</summary>
    public Vector3 GetChestPosition()
    {
        if (boneChest != null) return boneChest.position;
        if (cachedCC == null) cachedCC = GetComponent<CharacterController>();
        if (cachedCC != null && cachedCC.enabled)
        {
            return cachedCC.bounds.center + Vector3.up * 0.22f;
        }
        return GetFootPosition() + Vector3.up * 1.18f;
    }

    /// <summary>True forearm/chest guard contact anchor facing the incoming attack direction.</summary>
    public Vector3 GetGuardContactPosition(Vector3 awayDir)
    {
        Vector3 flat = new Vector3(awayDir.x, 0f, awayDir.z);
        Vector3 dir = flat.sqrMagnitude > 0.001f ? flat.normalized : -transform.forward;
        return GetChestPosition() - dir * 0.46f + Vector3.up * 0.04f;
    }

    private void CacheBones()
    {
        cachedAnimator = GetComponentInChildren<Animator>();
        if (cachedAnimator != null && cachedAnimator.isHuman)
        {
            boneRightUpperArm = cachedAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            boneRightLowerArm = cachedAnimator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            boneRightHand = cachedAnimator.GetBoneTransform(HumanBodyBones.RightHand);
            boneHead = cachedAnimator.GetBoneTransform(HumanBodyBones.Head);
            boneChest = cachedAnimator.GetBoneTransform(HumanBodyBones.Chest);
        }
    }

    private void OnDestroy()
    {
        if (activeHandProp != null) Destroy(activeHandProp);
        for (int i = 0; i < ownedAssets.Count; i++)
        {
            if (ownedAssets[i] != null) Destroy(ownedAssets[i]);
        }
        ownedAssets.Clear();
    }

    // =====================================================================
    // Procedural Upper-Body Drinking Kinematics (layered seamlessly in LateUpdate!)
    // =====================================================================
    private void LateUpdate()
    {
        if (!isDrinking) return;

        // Instant combat cancel — never restricts player responsiveness!
        if (playerCtrl != null && (playerCtrl.IsAttacking || playerCtrl.IsDodging || playerCtrl.IsAvoiding ||
            playerCtrl.IsGuarding || playerCtrl.IsGrabbed || playerCtrl.IsStructureBroken))
        {
            CancelDrinkingGesture();
            return;
        }

        drinkElapsed += Time.deltaTime;
        float n = Mathf.Clamp01(drinkElapsed / Mathf.Max(0.25f, drinkDuration));

        // 3-beat weight envelope: fast raise (0..0.28), steady sip (0.28..0.64), crisp lower (0.64..1.0)
        float raiseW;
        if (n < 0.28f) raiseW = SmoothOutCubic(n / 0.28f);
        else if (n < 0.64f) raiseW = 1f;
        else raiseW = 1f - SmoothInOut(Mathf.Clamp01((n - 0.64f) / 0.36f));

        // Subtle head tilt & wrist pour peak right at the sip beat
        float sipW = Mathf.Sin(Mathf.Clamp01((n - 0.18f) / 0.54f) * Mathf.PI);

        if (!drinkBreathEmitted && n >= 0.34f)
        {
            drinkBreathEmitted = true;
            EmitQiExhaleBreath(drinkKind);
        }

        // Aim right arm smoothly so RightHand lifts toward lips regardless of rig bone axes
        if (boneRightUpperArm != null && boneRightLowerArm != null && boneHead != null)
        {
            Vector3 mouthTarget = boneHead.position + transform.forward * 0.22f + transform.right * 0.05f - Vector3.up * 0.06f;
            Vector3 shoulderPos = boneRightUpperArm.position;
            Vector3 elbowTarget = shoulderPos + transform.forward * 0.24f + transform.right * 0.18f + Vector3.up * 0.06f;

            // Blend upper arm orientation toward elbowTarget
            Vector3 curUpperDir = (boneRightLowerArm.position - shoulderPos).normalized;
            Vector3 desUpperDir = (elbowTarget - shoulderPos).normalized;
            if (curUpperDir.sqrMagnitude > 0.01f && desUpperDir.sqrMagnitude > 0.01f)
            {
                Quaternion deltaU = Quaternion.FromToRotation(curUpperDir, desUpperDir);
                boneRightUpperArm.rotation = Quaternion.Slerp(boneRightUpperArm.rotation, deltaU * boneRightUpperArm.rotation, raiseW * 0.88f);
            }

            // Blend forearm orientation so hand arrives cleanly at lips
            if (boneRightHand != null)
            {
                Vector3 curForeDir = (boneRightHand.position - boneRightLowerArm.position).normalized;
                Vector3 desForeDir = (mouthTarget - boneRightLowerArm.position).normalized;
                if (curForeDir.sqrMagnitude > 0.01f && desForeDir.sqrMagnitude > 0.01f)
                {
                    Quaternion deltaF = Quaternion.FromToRotation(curForeDir, desForeDir);
                    boneRightLowerArm.rotation = Quaternion.Slerp(boneRightLowerArm.rotation, deltaF * boneRightLowerArm.rotation, raiseW * 0.94f);
                }

                // Gentle pour tilt on wrist
                boneRightHand.rotation = Quaternion.AngleAxis(-38f * sipW, transform.right) * boneRightHand.rotation;
            }

            // Slight proud chin lift while sipping
            boneHead.rotation = Quaternion.AngleAxis(-15f * sipW, transform.right) * boneHead.rotation;
        }

        if (n >= 1f)
        {
            isDrinking = false;
        }
    }

    private void BeginDrinkingGesture(HandPropKind kind, float duration)
    {
        if (boneRightHand == null) CacheBones();
        drinkKind = kind;
        drinkDuration = duration;
        drinkElapsed = 0f;
        drinkBreathEmitted = false;
        isDrinking = true;
        SpawnHandProp(kind, duration);
    }

    private void CancelDrinkingGesture()
    {
        isDrinking = false;
        if (handPropRoutine != null) { StopCoroutine(handPropRoutine); handPropRoutine = null; }
        if (activeHandProp != null) { Destroy(activeHandProp); activeHandProp = null; }
    }

    private void EmitQiExhaleBreath(HandPropKind kind)
    {
        Vector3 origin = boneHead != null
            ? boneHead.position + transform.forward * 0.16f - Vector3.up * 0.05f
            : GetFootPosition() + Vector3.up * 1.48f + transform.forward * 0.25f;

        var go = new GameObject("VFX_QiBreath");
        go.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(transform.forward + Vector3.up * 0.14f, Vector3.up));

        Material smokeMat = kind == HandPropKind.JadeGourd ? matJadeSmoke
            : (kind == HandPropKind.CeladonCup ? matTeaSmoke : matJadeSmoke);
        Material sparkMat = kind == HandPropKind.JadeGourd ? matJadeSpark
            : (kind == HandPropKind.CeladonCup ? matTeaSpark : matGoldSpark);

        if (kind != HandPropKind.BronzeVial)
        {
            var breath = MakeLayer(go.transform, "Mist", smokeMat, 0f, 0.56f, 0.34f,
                count: 5, speed: 1.35f, cone: 24f, radius: 0.03f, expansion: 2.3f, peakAlpha: 0.42f);
            var sh = breath.shape; sh.rotation = Vector3.zero;
            var damp = breath.limitVelocityOverLifetime; damp.enabled = true; damp.dampen = 0.28f; damp.limit = 0.25f;
            breath.Play();
        }

        var embers = MakeLayer(go.transform, "BreathSparks", sparkMat, 0f, 0.44f, 0.042f,
            count: 9, speed: 1.9f, cone: 30f, radius: 0.04f, stretch: 2.0f, peakAlpha: 0.95f);
        var esh = embers.shape; esh.rotation = Vector3.zero;
        embers.Play();

        Destroy(go, 0.78f);
    }

    // =====================================================================
    // [1] Herbal Poultice — Taoist Jade Gourd + 3-Beat Sumi-e Healing Surge
    // =====================================================================
    public void PlayHerbalPoulticeVFX()
    {
        EnsureMaterials();
        EffectsPlayedCount++;
        BeginDrinkingGesture(HandPropKind.JadeGourd, 0.74f);
        StartCoroutine(HerbalPoulticeRoutine());
    }

    private IEnumerator HerbalPoulticeRoutine()
    {
        var root = new GameObject("VFX_HerbalPoultice");
        root.transform.position = GetFootPosition();

        // Beat 1: Subtle dark sumi-e ink shadow anchoring feet so emerald glows cinematically
        MakeLayer(root.transform, "InkShadow", matInkSplash, 0.0f, 0.85f, 2.05f,
            count: 1, height: 0.02f, ground: true, expansion: 1.75f, peakAlpha: 0.48f).Play();

        // Beat 1 -> 2: Rotating carved jade calligraphy swirl blooming on dojo mat
        var swirl = MakeLayer(root.transform, "JadeSealSwirl", matJadeSwirl, 0.02f, 1.15f, 2.55f,
            count: 1, height: 0.035f, ground: true, expansion: 2.15f, peakAlpha: 0.94f);
        var swRot = swirl.rotationOverLifetime; swRot.enabled = true; swRot.separateAxes = true; swRot.z = 1.45f;
        swirl.Play();

        // Soft expanding outer jade pressure ripple on ground
        MakeLayer(root.transform, "JadeGroundWave", matJadeRing, 0.12f, 0.62f, 3.25f,
            count: 1, height: 0.045f, ground: true, expansion: 4.2f, peakAlpha: 0.66f).Play();

        // Beat 2: Three staggered 320-degree helical 3D brush silk ribbons (rich deep emerald + warm gold inner strand!)
        Mesh spiral = GetSpiralMesh();
        for (int i = 0; i < 3; i++)
        {
            bool isGoldStrand = i == 2;
            float scale = isGoldStrand ? 0.72f : 0.86f;
            var rib = MakeLayer(root.transform, $"JadeRibbon_{i}", isGoldStrand ? matJadeGoldRibbon : matJadeRibbon,
                i * 0.085f, 0.98f, scale,
                count: 1, height: 0.08f + i * 0.08f, mesh: spiral, expansion: 1.24f, peakAlpha: isGoldStrand ? 0.78f : 0.82f);
            var rm = rib.main; rm.startRotation3D = true; rm.startRotationY = i * (Mathf.PI * 2f / 3f);
            var rr = rib.rotationOverLifetime; rr.enabled = true; rr.separateAxes = true; rr.y = isGoldStrand ? -3.4f : 4.2f;
            var rv = rib.velocityOverLifetime; rv.enabled = true; rv.y = 0.48f;
            rib.Play();
        }

        // Heart/Dantien warm cross-star recovery bloom at sip beat
        MakeLayer(root.transform, "DantienBloom", matJadeFlash, 0.11f, 0.34f, 1.28f,
            count: 1, height: 1.15f, expansion: 2.3f, peakAlpha: 0.92f).Play();

        // Subtle low-opacity emerald spirit mist coiling gently up the torso (soft, zero hard cutoff)
        var mist = MakeLayer(root.transform, "HerbalMist", matJadeSmoke, 0.06f, 1.12f, 1.05f,
            count: 8, speed: 0.62f, height: 0.30f, cone: 24f, radius: 0.36f, expansion: 1.95f, peakAlpha: 0.32f);
        var mn = mist.noise; mn.enabled = true; mn.strength = 0.36f; mn.frequency = 0.82f;
        var mr = mist.rotationOverLifetime; mr.enabled = true; mr.z = new ParticleSystem.MinMaxCurve(-1.1f, 1.1f);
        mist.Play();

        // Beat 2 -> 3: Fine stretched life-essence droplets orbiting gracefully skyward
        var drops = MakeLayer(root.transform, "EssenceDroplets", matJadeSpark, 0.05f, 1.02f, 0.066f,
            count: 28, speed: 1.38f, height: 0.20f, cone: 22f, radius: 0.48f, stretch: 2.7f, peakAlpha: 1.0f);
        var dm = drops.main;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(0.62f, 1.25f);
        dm.startSize = new ParticleSystem.MinMaxCurve(0.036f, 0.084f);
        dm.startColor = new ParticleSystem.MinMaxGradient(JadeCore, JadeGold);
        dm.gravityModifier = -0.32f;
        var dv = drops.velocityOverLifetime; dv.enabled = true; dv.orbitalY = 2.75f;
        var dn = drops.noise; dn.enabled = true; dn.strength = 0.30f; dn.frequency = 1.3f;
        drops.Play();

        // Lingering soft firefly bokeh orbs (classic Sekiro Healing Gourd hang!)
        var bokeh = MakeLayer(root.transform, "FireflyBokeh", matJadeBokeh, 0.08f, 1.32f, 0.145f,
            count: 24, speed: 0.74f, height: 0.16f, cone: 28f, radius: 0.62f, peakAlpha: 0.84f);
        var bm = bokeh.main;
        bm.startLifetime = new ParticleSystem.MinMaxCurve(0.82f, 1.48f);
        bm.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.185f);
        bm.startColor = new ParticleSystem.MinMaxGradient(JadeCore, JadeGold);
        var bv = bokeh.velocityOverLifetime; bv.enabled = true; bv.orbitalY = -1.85f; bv.y = 0.94f;
        var bn = bokeh.noise; bn.enabled = true; bn.strength = 0.24f; bn.frequency = 1.0f;
        bokeh.Play();

        var light = AddPointLight(root.transform, new Vector3(0f, 0.92f, 0.15f), JadeCore, 4.6f, 0f);
        const float dur = 1.25f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            if (root == null) yield break;
            root.transform.position = GetFootPosition();
            float n = t / dur;
            float env = n < 0.22f ? SmoothOutCubic(n / 0.22f) : Mathf.Pow(1f - (n - 0.22f) / 0.78f, 1.6f);
            light.intensity = env * 3.1f;
            yield return null;
        }
        if (light != null) light.intensity = 0f;
        if (root != null) Destroy(root, 0.60f);
    }

    // =====================================================================
    // [2] Focus Tea — Celadon Cup + Sumi-Ink Pop + Refraction Ripple + Clarity Burst
    // =====================================================================
    public void PlayFocusTeaVFX()
    {
        EnsureMaterials();
        EffectsPlayedCount++;
        BeginDrinkingGesture(HandPropKind.CeladonCup, 0.60f);
        StartCoroutine(FocusTeaRoutine());
    }

    private IEnumerator FocusTeaRoutine()
    {
        var root = new GameObject("VFX_FocusTea");
        root.transform.position = GetFootPosition();

        // 1. High-contrast dark sumi-ink brush splash right at the core
        MakeLayer(root.transform, "SumiCore", matInkSplash, 0.0f, 0.42f, 2.15f,
            count: 1, height: 1.05f, expansion: 2.3f, peakAlpha: 0.65f).Play();

        // 2. Optical air refraction ripple (Zenith/VFX/HeatHaze if supported)
        if (matHeatHaze != null)
        {
            MakeLayer(root.transform, "AirDistortion", matHeatHaze, 0.04f, 0.34f, 2.8f,
                count: 1, height: 1.0f, mesh: GetSphereMesh(), expansion: 2.8f, peakAlpha: 0.85f).Play();
        }

        // 3. Sharp expanding horizontal celadon ground wave + faint inner swirl
        MakeLayer(root.transform, "ClarityWave", matTeaRing, 0.04f, 0.50f, 3.65f,
            count: 1, height: 0.05f, ground: true, expansion: 5.8f, peakAlpha: 0.96f).Play();
        var sw = MakeLayer(root.transform, "TeaSwirl", matTeaSwirl, 0.02f, 0.82f, 2.1f,
            count: 1, height: 0.03f, ground: true, expansion: 2.2f, peakAlpha: 0.65f);
        var swr = sw.rotationOverLifetime; swr.enabled = true; swr.separateAxes = true; swr.z = -2.4f;
        sw.Play();

        // 4. Razor-sharp sword-sheathe style chest cross flare
        MakeLayer(root.transform, "ClarityStar", matTeaFlash, 0.03f, 0.28f, 1.85f,
            count: 1, height: 1.18f, expansion: 2.9f, peakAlpha: 1.0f).Play();

        // 5. Twin high-speed counter-rotating helical ribbons (celadon + pale gold)
        Mesh spiral = GetSpiralMesh();
        var r1 = MakeLayer(root.transform, "QiCyan", matTeaRibbon, 0.01f, 0.68f, 0.96f,
            count: 1, height: 0.20f, mesh: spiral, expansion: 1.65f, peakAlpha: 0.96f);
        var rot1 = r1.rotationOverLifetime; rot1.enabled = true; rot1.separateAxes = true; rot1.y = 6.8f;
        r1.Play();

        var r2 = MakeLayer(root.transform, "QiGold", matTeaGoldRibbon, 0.04f, 0.64f, 0.82f,
            count: 1, height: 0.30f, mesh: spiral, expansion: 1.55f, peakAlpha: 0.90f);
        var rm2 = r2.main; rm2.startRotation3D = true; rm2.startRotationY = Mathf.PI;
        var rot2 = r2.rotationOverLifetime; rot2.enabled = true; rot2.separateAxes = true; rot2.y = -6.2f;
        r2.Play();

        // 6. Soft drifting celadon tea vapor
        var steam = MakeLayer(root.transform, "TeaSteam", matTeaSmoke, 0.05f, 0.82f, 0.72f,
            count: 7, speed: 0.95f, height: 0.78f, cone: 34f, radius: 0.30f, expansion: 1.85f, peakAlpha: 0.44f);
        steam.Play();

        // 7. Radiating resolve needle sparks with aerodynamic drag (snap fast, then hover softly!)
        var streaks = MakeLayer(root.transform, "ResolveNeedles", matTeaSpark, 0.04f, 0.52f, 0.088f,
            count: 26, speed: 6.2f, height: 1.08f, cone: 85f, radius: 0.16f, stretch: 3.6f, peakAlpha: 1.0f);
        var sm = streaks.main; sm.startColor = new ParticleSystem.MinMaxGradient(TeaCeladon, TeaGold);
        var sShape = streaks.shape; sShape.shapeType = ParticleSystemShapeType.Sphere; sShape.radius = 0.20f;
        var sDrag = streaks.limitVelocityOverLifetime; sDrag.enabled = true; sDrag.dampen = 0.26f; sDrag.limit = 0.85f;
        streaks.Play();

        var bokeh = MakeLayer(root.transform, "TeaBokeh", matTeaBokeh, 0.06f, 0.88f, 0.12f,
            count: 14, speed: 1.4f, height: 0.85f, cone: 65f, radius: 0.35f, peakAlpha: 0.78f);
        var bm = bokeh.main; bm.startColor = new ParticleSystem.MinMaxGradient(TeaCeladon, TeaGold);
        bokeh.Play();

        var light = AddPointLight(root.transform, new Vector3(0f, 1.15f, 0.1f), TeaCeladon, 4.8f, 3.8f);
        const float dur = 0.78f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            if (root == null) yield break;
            root.transform.position = GetFootPosition();
            float n = t / dur;
            light.intensity = Mathf.Pow(1f - n, 2.0f) * 3.8f;
            yield return null;
        }
        if (root != null) Destroy(root, 0.50f);
    }

    // =====================================================================
    // [3] Iron Skin Tonic — True Fresnel HLSL Kim Chung Trao Golden Bell!
    // =====================================================================
    public void UpdateIronSkinVisual(bool active, float remainingSeconds)
    {
        EnsureMaterials();
        if (active && ironSkinRoot == null)
        {
            BuildIronSkinWard();
        }

        if (active)
        {
            if (!ironWasActive)
            {
                EffectsPlayedCount++;
                BeginDrinkingGesture(HandPropKind.BronzeVial, 0.48f);
                SpawnGoldImpactPulse(GetChestPosition(), 2.0f, 22);
                ironHitFlash = 0.95f;
                ironSkinRoot.transform.localPosition = new Vector3(0f, GetFootLocalY(), 0f);
                ironSkinRoot.SetActive(true);
                for (int i = 0; i < ironSystems.Length; i++) ironSystems[i]?.Play();
            }

            ironSkinRoot.transform.localPosition = new Vector3(0f, GetFootLocalY(), 0f);
            ironHitFlash = Mathf.MoveTowards(ironHitFlash, 0f, Time.deltaTime * 3.4f);

            // Fast diegetic shimmer during the final 0.35s so the player feels expiry naturally
            float shimmer = remainingSeconds < 0.35f
                ? (0.42f + 0.58f * Mathf.Sin(Time.time * 40f))
                : (0.88f + 0.12f * Mathf.Sin(Time.time * 8f));

            if (matQiWardBell != null)
            {
                if (matQiWardBell.HasProperty("_Opacity")) matQiWardBell.SetFloat("_Opacity", 0.78f * shimmer);
                if (matQiWardBell.HasProperty("_HitFlash")) matQiWardBell.SetFloat("_HitFlash", ironHitFlash);
            }
            if (ironBellTf != null)
            {
                ironBellTf.Rotate(0f, 28f * Time.deltaTime, 0f, Space.Self);
                float breath = 1f + Mathf.Sin(Time.time * 6f) * 0.018f + ironHitFlash * 0.055f;
                ironBellTf.localScale = new Vector3(breath, 1f + ironHitFlash * 0.02f, breath);
            }
            if (ironLight != null) ironLight.intensity = (2.2f + ironHitFlash * 2.4f) * shimmer;
        }
        else if (ironWasActive && ironSkinRoot != null)
        {
            SpawnGoldImpactPulse(GetChestPosition(), 2.35f, 26);
            for (int i = 0; i < ironSystems.Length; i++)
            {
                ironSystems[i]?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            ironSkinRoot.SetActive(false);
        }

        ironWasActive = active;
    }

    public void PulseIronSkinDeflect()
    {
        EnsureMaterials();
        ironHitFlash = 1.65f;
        SpawnGoldImpactPulse(GetChestPosition(), 2.15f, 28);
    }

    private void BuildIronSkinWard()
    {
        ironSkinRoot = new GameObject("VFX_IronSkinWard");
        ironSkinRoot.transform.SetParent(transform, false);
        ironSkinRoot.transform.localPosition = new Vector3(0f, GetFootLocalY(), 0f);

        // 1. Custom 28-sided inverted temple bell dome rendered with true Fresnel + Voronoi QiWard shader!
        var bellGo = new GameObject("KimChungBell", typeof(MeshFilter), typeof(MeshRenderer));
        bellGo.transform.SetParent(ironSkinRoot.transform, false);
        bellGo.transform.localPosition = Vector3.zero;
        bellGo.GetComponent<MeshFilter>().sharedMesh = GetBellMesh();
        var br = bellGo.GetComponent<MeshRenderer>();
        br.sharedMaterial = matQiWardBell;
        br.shadowCastingMode = ShadowCastingMode.Off;
        br.receiveShadows = false;
        ironBellTf = bellGo.transform;

        // 2. Twin coiling golden calligraphy silk ribbons wrapping the bell exterior
        Mesh spiral = GetSpiralMesh();
        var ribA = MakeLayer(ironSkinRoot.transform, "GoldSpiralA", matGoldRibbon, 0f, 0.92f, 0.92f,
            rate: 1.9f, height: 0.14f, mesh: spiral, expansion: 1.12f, peakAlpha: 0.88f);
        var raRot = ribA.rotationOverLifetime; raRot.enabled = true; raRot.separateAxes = true; raRot.y = 4.6f;

        var ribB = MakeLayer(ironSkinRoot.transform, "GoldSpiralB", matGoldRibbon, 0.25f, 0.92f, 0.80f,
            rate: 1.7f, height: 0.28f, mesh: spiral, expansion: 1.10f, peakAlpha: 0.72f);
        var rbMain = ribB.main; rbMain.startRotation3D = true; rbMain.startRotationY = Mathf.PI;
        var rbRot = ribB.rotationOverLifetime; rbRot.enabled = true; rbRot.separateAxes = true; rbRot.y = -4.2f;

        // 3. Rotating forged-gold imperial brush seal beneath feet
        var seal = MakeLayer(ironSkinRoot.transform, "ImperialSeal", matGoldSwirl, 0f, 1.05f, 2.05f,
            rate: 1.4f, height: 0.035f, ground: true, expansion: 1.12f, peakAlpha: 0.90f);
        var sRot = seal.rotationOverLifetime; sRot.enabled = true; sRot.separateAxes = true; sRot.z = -1.75f;

        // 4. Fine sheared metallic iron-gold filings orbiting upward
        var sparks = MakeLayer(ironSkinRoot.transform, "GoldFilings", matGoldSpark, 0f, 0.65f, 0.062f,
            rate: 24f, speed: 1.25f, height: 0.25f, cone: 16f, radius: 0.60f, stretch: 2.8f, peakAlpha: 1.0f);
        var spMain = sparks.main;
        spMain.simulationSpace = ParticleSystemSimulationSpace.World;
        spMain.startColor = new ParticleSystem.MinMaxGradient(GoldHot, ForgedGold);
        var spVel = sparks.velocityOverLifetime; spVel.enabled = true; spVel.orbitalY = 2.6f;

        var bokeh = MakeLayer(ironSkinRoot.transform, "GoldBokeh", matGoldBokeh, 0f, 0.80f, 0.12f,
            rate: 11f, speed: 0.70f, height: 0.42f, cone: 22f, radius: 0.64f, peakAlpha: 0.65f);

        ironLight = AddPointLight(ironSkinRoot.transform, new Vector3(0f, 0.92f, 0f), ForgedGold, 3.8f, 2.2f);
        ironSystems = new[] { ribA, ribB, seal, sparks, bokeh };
        ironSkinRoot.SetActive(false);
    }

    private void SpawnGoldImpactPulse(Vector3 worldPos, float ringSize, int sparkCount)
    {
        var go = new GameObject("VFX_GoldWardPulse");
        go.transform.position = worldPos;
        MakeLayer(go.transform, "Flare", matGoldFlash, 0f, 0.18f, ringSize * 0.78f,
            count: 1, expansion: 2.1f, peakAlpha: 0.96f).Play();
        MakeLayer(go.transform, "Ring", matGoldRing, 0.01f, 0.30f, ringSize,
            count: 1, expansion: 3.8f, peakAlpha: 0.90f).Play();
        var sp = MakeLayer(go.transform, "Sparks", matGoldSpark, 0f, 0.40f, 0.088f,
            count: sparkCount, speed: 5.8f, cone: 85f, radius: 0.16f, stretch: 3.3f, peakAlpha: 1.0f);
        var sh = sp.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.24f;
        sp.Play();
        Destroy(go, 0.58f);
    }

    // =====================================================================
    // [4] Throwing Kunai — Hand-release glint
    // =====================================================================
    public void PlayKunaiReleaseFX(Vector3 worldPos)
    {
        EnsureMaterials();
        EffectsPlayedCount++;
        var go = new GameObject("VFX_KunaiRelease");
        go.transform.position = worldPos;
        MakeLayer(go.transform, "Glint", matGoldFlash, 0f, 0.10f, 0.52f,
            count: 1, expansion: 1.9f, peakAlpha: 0.98f).Play();
        MakeLayer(go.transform, "Sparks", matGoldSpark, 0f, 0.24f, 0.058f,
            count: 10, speed: 3.4f, cone: 60f, radius: 0.04f, stretch: 2.8f, peakAlpha: 1.0f).Play();
        Destroy(go, 0.38f);
    }

    // =====================================================================
    // Passive Tier 2 VFX (Tiger / Ember / Void Fresnel Afterimage / Thunder)
    // =====================================================================
    public void UpdateTigerShieldVisual(bool active)
    {
        EnsureMaterials();
        if (active && tigerRoot == null)
        {
            tigerRoot = new GameObject("VFX_TigerShield");
            tigerRoot.transform.SetParent(transform, false);
            tigerRoot.transform.localPosition = new Vector3(0f, GetFootLocalY(), 0f);
            var seal = MakeLayer(tigerRoot.transform, "TigerSeal", matJadeSwirl, 0f, 1.15f, 2.0f,
                rate: 1.2f, height: 0.03f, ground: true, expansion: 1.12f, peakAlpha: 0.84f);
            var sRot = seal.rotationOverLifetime; sRot.enabled = true; sRot.separateAxes = true; sRot.z = 1.4f;
            var motes = MakeLayer(tigerRoot.transform, "TigerBokeh", matJadeBokeh, 0f, 0.85f, 0.12f,
                rate: 12f, speed: 0.8f, height: 0.25f, cone: 20f, radius: 0.62f, peakAlpha: 0.72f);
            var mv = motes.velocityOverLifetime; mv.enabled = true; mv.orbitalY = 1.9f;
            tigerLight = AddPointLight(tigerRoot.transform, new Vector3(0f, 0.55f, 0f), JadeCore, 3.0f, 1.35f);
            tigerSystems = new[] { seal, motes };
            tigerRoot.SetActive(false);
        }
        if (tigerRoot == null) return;
        if (active)
        {
            if (!tigerRoot.activeSelf)
            {
                tigerRoot.SetActive(true);
                for (int i = 0; i < tigerSystems.Length; i++) tigerSystems[i]?.Play();
            }
            if (tigerLight != null) tigerLight.intensity = 1.25f + 0.35f * Mathf.Sin(Time.time * 6.5f);
        }
        else if (tigerRoot.activeSelf)
        {
            for (int i = 0; i < tigerSystems.Length; i++) tigerSystems[i]?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            tigerRoot.SetActive(false);
        }
    }

    public void UpdateEmberFistVisual(bool active)
    {
        EnsureMaterials();
        if (active && emberFistRoot == null)
        {
            if (boneRightHand == null) CacheBones();
            emberFistRoot = new GameObject("VFX_EmberFist");
            emberFistRoot.transform.SetParent(boneRightHand != null ? boneRightHand : transform, false);
            emberFistRoot.transform.localPosition = boneRightHand != null ? Vector3.zero : new Vector3(0.32f, 1.15f, 0.25f);
            var flame = MakeLayer(emberFistRoot.transform, "FistFlame", matEmberFlame, 0f, 0.26f, 0.28f,
                rate: 24f, speed: 0.45f, cone: 35f, radius: 0.05f, expansion: 1.4f, peakAlpha: 0.92f);
            var fm = flame.main; fm.simulationSpace = ParticleSystemSimulationSpace.World;
            var cinders = MakeLayer(emberFistRoot.transform, "FistCinders", matEmberSpark, 0f, 0.34f, 0.045f,
                rate: 22f, speed: 0.85f, cone: 50f, radius: 0.06f, stretch: 2.3f, peakAlpha: 1.0f);
            var cm = cinders.main; cm.simulationSpace = ParticleSystemSimulationSpace.World;
            emberFistLight = AddPointLight(emberFistRoot.transform, Vector3.zero, Vermilion, 2.4f, 2.2f);
            emberFistSystems = new[] { flame, cinders };
            emberFistRoot.SetActive(false);
        }
        if (emberFistRoot == null) return;
        if (active)
        {
            if (!emberFistRoot.activeSelf)
            {
                emberFistRoot.SetActive(true);
                for (int i = 0; i < emberFistSystems.Length; i++) emberFistSystems[i]?.Play();
            }
            if (emberFistLight != null) emberFistLight.intensity = 2.0f + 0.65f * Mathf.Sin(Time.time * 22f);
        }
        else if (emberFistRoot.activeSelf)
        {
            for (int i = 0; i < emberFistSystems.Length; i++) emberFistSystems[i]?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            emberFistRoot.SetActive(false);
        }
    }

    // =====================================================================
    // SEKIRO-INSPIRED COMBAT VFX SUITE
    // (Parry vs Block stark contrast, Guard Break, Dodge, Avoid, Swing Arcs,
    //  Melee Hit Sparks, Deathblow Crit Counter & Player Hurt)
    // =====================================================================

    /// <summary>
    /// Sekiro signature Deflect / Parry: blinding white-gold 8-ray starburst backed by dark sumi ink,
    /// crisp expanding circular gold shockwave ring, heat-haze snap, directional fountain of high-speed
    /// hot sparks with gravity, and intense decaying golden point light. Scales subtly with deflectStreak.
    /// </summary>
    public void PlayParryDeflectVFX(Vector3 contactPos, Vector3 awayDir, int deflectStreak = 1)
    {
        EnsureMaterials();
        EffectsPlayedCount++;

        Vector3 flat = new Vector3(awayDir.x, 0f, awayDir.z);
        Vector3 towardAttacker = flat.sqrMagnitude > 0.001f ? -flat.normalized : transform.forward;
        float streakMul = 1f + Mathf.Clamp(deflectStreak - 1, 0, 5) * 0.11f;

        var root = new GameObject("VFX_SekiroParryDeflect");
        root.transform.SetPositionAndRotation(contactPos, Quaternion.LookRotation(towardAttacker, Vector3.up));

        // 1. Dark sumi-ink halo behind flare so blinding gold pops sharply even over bright dojo floor/sky
        MakeLayer(root.transform, "SumiHalo", matInkSplash, 0f, 0.24f, 2.05f * streakMul,
            count: 1, expansion: 2.1f, peakAlpha: 0.78f).Play();

        // 2. Razor-sharp white-hot 4-point primary deflect cross
        MakeLayer(root.transform, "WhiteHotStar", matParryCore, 0f, 0.14f, 2.25f * streakMul,
            count: 1, expansion: 2.15f, peakAlpha: 1.0f).Play();

        // 3. Diagonal forged-gold secondary cross (creates unmistakable 8-ray Sekiro sun burst)
        var diagStar = MakeLayer(root.transform, "DiagonalGoldStar", matParryGoldFlash, 0f, 0.17f, 1.78f * streakMul,
            count: 1, expansion: 2.35f, peakAlpha: 0.96f);
        var dsm = diagStar.main; dsm.startRotation = Mathf.PI * 0.25f;
        diagStar.Play();

        // 4. Crisp geometric expanding gold shockwave ring (instant visual contrast vs passive Block!)
        MakeLayer(root.transform, "PrimaryDeflectRing", matParryRing, 0.005f, 0.24f, 2.95f * streakMul,
            count: 1, expansion: 4.8f, peakAlpha: 1.0f).Play();

        // 5. Spinning amber-gold kinetic swirl echo
        var swirl = MakeLayer(root.transform, "SecondarySwirl", matParryAmberSwirl, 0.015f, 0.26f, 2.20f * streakMul,
            count: 1, expansion: 3.2f, peakAlpha: 0.84f);
        var swr = swirl.rotationOverLifetime; swr.enabled = true; swr.separateAxes = true; swr.z = 5.2f;
        swirl.Play();

        // 6. Optical air-refraction snap
        if (matHeatHaze != null)
        {
            MakeLayer(root.transform, "ClashHaze", matHeatHaze, 0f, 0.17f, 2.3f * streakMul,
                count: 1, mesh: GetSphereMesh(), expansion: 2.7f, peakAlpha: 0.90f).Play();
        }

        // 7. Dense white-hot -> gold -> vermilion directional spark fountain with steel arc & gravity
        int sparkCount = Mathf.Min(56, 30 + Mathf.Max(0, deflectStreak - 1) * 5);
        var sparks = MakeLayer(root.transform, "HotSparkFountain", matParrySparks, 0f, 0.36f, 0.105f,
            count: sparkCount, speed: 9.6f * Mathf.Lerp(1f, 1.25f, (streakMul - 1f) * 1.5f),
            cone: 76f, radius: 0.04f, stretch: 4.8f, peakAlpha: 1.0f);
        var sm = sparks.main;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.44f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(5.8f, 12.2f);
        sm.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.125f);
        sm.startColor = new ParticleSystem.MinMaxGradient(ParryWhiteHot, ParryGold);
        sm.gravityModifier = 1.45f;
        var ssh = sparks.shape; ssh.rotation = new Vector3(-16f, 0f, 0f); // sprays outward & upward across clash plane
        var sDrag = sparks.limitVelocityOverLifetime; sDrag.enabled = true; sDrag.dampen = 0.16f; sDrag.limit = 2.6f;
        sparks.Play();

        // 8. Lingering warm golden cinder motes hanging in the air after the clang
        var cinders = MakeLayer(root.transform, "ClangCinders", matGoldBokeh, 0.01f, 0.48f, 0.11f,
            count: 14, speed: 3.4f, cone: 85f, radius: 0.08f, peakAlpha: 0.85f);
        var cm = cinders.main;
        cm.startColor = new ParticleSystem.MinMaxGradient(ParryWhiteHot, ParryAmber);
        cm.gravityModifier = 0.42f;
        var csh = cinders.shape; csh.shapeType = ParticleSystemShapeType.Sphere; csh.radius = 0.12f;
        cinders.Play();

        // 9. Blinding warm dynamic point-light flash
        SpawnDynamicFlashLight(root.transform, Vector3.zero, ParryWhiteHot, ParryAmber, 6.8f, 7.0f * streakMul, 0.14f);
        Destroy(root, 0.65f);
    }

    /// <summary>
    /// Sekiro passive Guard / Block: deliberately small, dull, desaturated dark-orange/bronze linear sparks
    /// sputtering downward + tiny ash puff. NO circular shockwave ring and NO white-hot sunburst!
    /// </summary>
    public void PlayBlockVFX(Vector3 contactPos, Vector3 awayDir)
    {
        EnsureMaterials();
        EffectsPlayedCount++;

        Vector3 flat = new Vector3(awayDir.x, 0f, awayDir.z);
        Vector3 towardAttacker = flat.sqrMagnitude > 0.001f ? -flat.normalized : transform.forward;

        var root = new GameObject("VFX_SekiroBlock");
        root.transform.SetPositionAndRotation(contactPos, Quaternion.LookRotation(towardAttacker, Vector3.up));

        // Soft muted charcoal puff (clean soft sprite, zero lava-red speckles)
        var smoke = MakeLayer(root.transform, "GuardDust", matBlockSmoke, 0f, 0.30f, 0.58f,
            count: 4, speed: 1.15f, cone: 52f, radius: 0.06f, expansion: 1.85f, peakAlpha: 0.38f);
        var smSh = smoke.shape; smSh.rotation = Vector3.zero;
        var smRot = smoke.rotationOverLifetime; smRot.enabled = true; smRot.z = new ParticleSystem.MinMaxCurve(-1.8f, 1.8f);
        smoke.Play();

        // Compact muted bronze friction flash (NO expanding ring, NO white-hot core!)
        MakeLayer(root.transform, "FrictionGlint", matBlockFlare, 0f, 0.105f, 0.78f,
            count: 1, expansion: 1.45f, peakAlpha: 0.86f).Play();

        // Crisp, deliberately restrained dark-orange linear friction sparks sputtering downward
        var sparks = MakeLayer(root.transform, "DullFrictionSparks", matBlockSpark, 0f, 0.29f, 0.084f,
            count: 16, speed: 5.2f, cone: 46f, radius: 0.05f, stretch: 3.6f, peakAlpha: 0.96f);
        var spm = sparks.main;
        spm.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.32f);
        spm.startSpeed = new ParticleSystem.MinMaxCurve(3.2f, 6.4f);
        spm.startColor = new ParticleSystem.MinMaxGradient(BlockBronze, BlockEmber);
        spm.gravityModifier = 2.45f;
        var spSh = sparks.shape; spSh.rotation = new Vector3(24f, 0f, 0f); // biased downward/heavy
        sparks.Play();

        SpawnDynamicFlashLight(root.transform, Vector3.zero, BlockBronze, BlockEmber, 2.8f, 1.65f, 0.085f);
        Destroy(root, 0.42f);
    }

    /// <summary>
    /// Sekiro Posture / Guard Break: violent crimson-gold fracture shockwave + radial ink burst + dense spark blast.
    /// </summary>
    public void PlayGuardBreakVFX(Vector3 centerPos, Vector3 awayDir)
    {
        EnsureMaterials();
        EffectsPlayedCount++;

        var root = new GameObject("VFX_SekiroGuardBreak");
        root.transform.position = centerPos;

        MakeLayer(root.transform, "SumiShatter", matInkSplash, 0f, 0.42f, 3.25f,
            count: 1, expansion: 2.6f, peakAlpha: 0.88f).Play();
        MakeLayer(root.transform, "CrimsonFractureRing", matDeathblowRing, 0f, 0.36f, 4.45f,
            count: 1, expansion: 5.8f, peakAlpha: 1.0f).Play();
        MakeLayer(root.transform, "ShatterCross", matDeathblowFlash, 0f, 0.20f, 2.85f,
            count: 1, expansion: 2.5f, peakAlpha: 1.0f).Play();
        MakeLayer(root.transform, "InnerCore", matParryCore, 0f, 0.14f, 1.95f,
            count: 1, expansion: 2.1f, peakAlpha: 1.0f).Play();

        float footDeltaY = GetFootPosition().y - centerPos.y;
        MakeLayer(root.transform, "GroundShockRing", matParryRing, 0.01f, 0.32f, 3.80f,
            count: 1, height: footDeltaY + 0.05f, ground: true, expansion: 5.2f, peakAlpha: 0.92f).Play();

        if (matHeatHaze != null)
        {
            MakeLayer(root.transform, "BreakHaze", matHeatHaze, 0f, 0.26f, 3.6f,
                count: 1, mesh: GetSphereMesh(), expansion: 3.0f, peakAlpha: 0.95f).Play();
        }

        var sparks = MakeLayer(root.transform, "PostureSparks", matDeathblowSparks, 0f, 0.46f, 0.115f,
            count: 38, speed: 10.6f, cone: 85f, radius: 0.14f, stretch: 4.5f, peakAlpha: 1.0f);
        var sm = sparks.main;
        sm.startColor = new ParticleSystem.MinMaxGradient(ParryWhiteHot, DeathblowCrimson);
        sm.gravityModifier = 1.4f;
        var ssh = sparks.shape; ssh.shapeType = ParticleSystemShapeType.Sphere; ssh.radius = 0.20f;
        sparks.Play();

        SpawnDynamicFlashLight(root.transform, Vector3.zero, DeathblowHot, DeathblowCrimson, 7.6f, 8.2f, 0.22f);
        Destroy(root, 0.65f);
    }

    /// <summary>
    /// Sekiro shinobi Step-Dodge: grounded foot skid dust puff kicking opposite moveDir, subtle dark ink scuff,
    /// stretched ivory-ash air velocity streaks, and a restrained fast slate-ivory motion afterimage.
    /// </summary>
    public void PlayDodgeVFX(Vector3 moveDir)
    {
        EnsureMaterials();
        EffectsPlayedCount++;

        Vector3 kickBack = new Vector3(-moveDir.x, 0f, -moveDir.z);
        if (kickBack.sqrMagnitude < 0.001f) kickBack = -transform.forward;
        kickBack.Normalize();

        Vector3 footPos = GetFootPosition();
        var root = new GameObject("VFX_SekiroDodge");
        root.transform.SetPositionAndRotation(footPos, Quaternion.LookRotation(kickBack, Vector3.up));

        // 1. Subtle dark pure-sumi brush skid mark on dojo mat at takeoff point
        MakeLayer(root.transform, "SkidInk", matInkSplash, 0f, 0.32f, 1.35f,
            count: 1, height: 0.025f, ground: true, expansion: 1.85f, peakAlpha: 0.34f).Play();

        // 2. Silky soft layered beige-ash tatami/earth dust clouds kicking behind step
        var dust = MakeLayer(root.transform, "SkidDust", matDodgeDust, 0f, 0.48f, 0.92f,
            count: 10, speed: 3.1f, height: 0.16f, cone: 36f, radius: 0.22f, expansion: 2.25f, peakAlpha: 0.62f);
        var dm = dust.main;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.54f);
        dm.startSize = new ParticleSystem.MinMaxCurve(0.68f, 1.18f);
        var dsh = dust.shape; dsh.rotation = new Vector3(-12f, 0f, 0f);
        var dDrag = dust.limitVelocityOverLifetime; dDrag.enabled = true; dDrag.dampen = 0.32f; dDrag.limit = 0.32f;
        var dRot = dust.rotationOverLifetime; dRot.enabled = true; dRot.z = new ParticleSystem.MinMaxCurve(-1.8f, 1.8f);
        dust.Play();

        // 3. Razor-thin directional air displacement needles streaming opposite movement
        var streaks = MakeLayer(root.transform, "AirStreaks", matDodgeStreak, 0f, 0.22f, 0.078f,
            count: 14, speed: 6.8f, height: 0.88f, cone: 18f, radius: 0.38f, stretch: 6.2f, peakAlpha: 0.84f);
        var ssh = streaks.shape; ssh.rotation = Vector3.zero;
        streaks.Play();

        // 4. Restrained short-lived shinobi ghost silhouette (crisp pale slate-ivory Fresnel rim, grounded like Sekiro!)
        SpawnMeshAfterimage(
            new Color(0.76f, 0.78f, 0.84f, 1f),
            new Color(0.98f, 0.96f, 0.92f, 1f),
            duration: 0.26f, peakOpacity: 0.56f, fresnelPow: 1.85f, emission: 2.0f);

        Destroy(root, 0.58f);
    }

    /// <summary>Subtle air-shear slip wisps when beginning a Sifu/Sekiro weave (Avoid).</summary>
    public void PlayAvoidSlipVFX(AvoidDirection dir)
    {
        EnsureMaterials();
        Vector3 shearDir = -transform.forward;
        if (dir == AvoidDirection.Left) shearDir = transform.right;
        else if (dir == AvoidDirection.Right) shearDir = -transform.right;
        else if (dir == AvoidDirection.Hop) shearDir = Vector3.down;

        Vector3 footPos = GetFootPosition();
        var root = new GameObject("VFX_AvoidWeave");
        root.transform.SetPositionAndRotation(footPos + Vector3.up * 0.95f,
            shearDir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(shearDir.normalized, Vector3.up) : transform.rotation);

        var wisps = MakeLayer(root.transform, "SlipWisps", matDodgeStreak, 0f, 0.17f, 0.052f,
            count: 6, speed: 3.6f, cone: 24f, radius: 0.22f, stretch: 4.0f, peakAlpha: 0.50f);
        var wsh = wisps.shape; wsh.rotation = Vector3.zero;
        wisps.Play();

        if (dir == AvoidDirection.Hop)
        {
            var puff = MakeLayer(root.transform, "HopDust", matDodgeDust, 0f, 0.30f, 0.48f,
                count: 5, speed: 1.8f, height: -0.88f, cone: 65f, radius: 0.14f, expansion: 1.9f, peakAlpha: 0.45f);
            puff.Play();
        }
        Destroy(root, 0.38f);
    }

    /// <summary>Perfect Avoid (Sifu/Sekiro Mikiri air slip): crisp eye/chest glint, ink rim, heat-haze slip & ghost.</summary>
    public void PlayPerfectAvoidVFX(Vector3 awayDir)
    {
        EnsureMaterials();
        EffectsPlayedCount++;

        Vector3 chestPos = GetChestPosition();
        var root = new GameObject("VFX_PerfectAvoid");
        root.transform.position = chestPos;

        MakeLayer(root.transform, "SumiRim", matInkSplash, 0f, 0.28f, 1.85f,
            count: 1, expansion: 2.2f, peakAlpha: 0.66f).Play();
        MakeLayer(root.transform, "ShinobiGlint", matAvoidFlash, 0f, 0.18f, 1.68f,
            count: 1, expansion: 2.5f, peakAlpha: 1.0f).Play();
        MakeLayer(root.transform, "SlipRing", matTeaRing, 0.01f, 0.24f, 2.25f,
            count: 1, expansion: 4.2f, peakAlpha: 0.85f).Play();

        if (matHeatHaze != null)
        {
            MakeLayer(root.transform, "SlipHaze", matHeatHaze, 0f, 0.22f, 2.5f,
                count: 1, mesh: GetSphereMesh(), expansion: 2.6f, peakAlpha: 0.90f).Play();
        }

        var needles = MakeLayer(root.transform, "SlipNeedles", matTeaSpark, 0f, 0.32f, 0.070f,
            count: 16, speed: 5.8f, cone: 72f, radius: 0.14f, stretch: 3.8f, peakAlpha: 0.96f);
        var nm = needles.main; nm.startColor = new ParticleSystem.MinMaxGradient(AvoidCyan, TeaCeladon);
        var nsh = needles.shape; nsh.shapeType = ParticleSystemShapeType.Sphere; nsh.radius = 0.18f;
        var nDrag = needles.limitVelocityOverLifetime; nDrag.enabled = true; nDrag.dampen = 0.28f; nDrag.limit = 0.75f;
        needles.Play();

        SpawnMeshAfterimage(
            new Color(0.28f, 0.80f, 0.96f, 1f),
            AvoidCyan,
            duration: 0.28f, peakOpacity: 0.46f, fresnelPow: 2.1f, emission: 2.0f);

        SpawnDynamicFlashLight(root.transform, Vector3.zero, AvoidCyan, TeaCeladon, 4.2f, 3.8f, 0.14f);
        Destroy(root, 0.45f);
    }

    /// <summary>
    /// Sekiro/Sifu curved attack swing arc using the studio 145-degree Swing arc.asset mesh.
    /// Light strikes emit crisp pale ivory-ash air displacement + dark ink backing;
    /// Heavy / Skill / Finisher strikes emit forged-gold/vermilion SlashArc + trailing cinders!
    /// </summary>
    public void PlaySwingArcVFX(int comboStep, bool isHeavy, bool isSkill = false)
    {
        EnsureMaterials();
        EffectsPlayedCount++;
        StartCoroutine(SwingArcRoutine(comboStep, isHeavy, isSkill));
    }

    private IEnumerator SwingArcRoutine(int comboStep, bool isHeavy, bool isSkill)
    {
        bool isFinisher = comboStep >= 5 || isSkill;
        bool intense = isHeavy || isFinisher;

        // Distinct handcrafted angle & chirality per strike in the 5-hit combo (angled to read sharply from 3rd-person & side cams!)
        int step = Mathf.Clamp(comboStep, 1, 5);
        bool mirror = step == 2 || step == 4;
        float rollDeg = step switch
        {
            1 => isHeavy ? -24f : -16f,
            2 => 22f,
            3 => -36f,
            4 => 34f,
            _ => -54f
        };
        float pitchDeg = step switch
        {
            1 => 14f,
            2 => -10f,
            3 => 16f,
            4 => -12f,
            _ => 12f
        };
        float arcScale = intense ? (isFinisher ? 1.92f : 1.76f) : 1.46f;
        float life = intense ? 0.24f : 0.18f;
        float heightOffset = step == 5 ? 0.14f : (step == 3 ? 0.06f : 0.02f);

        var root = new GameObject($"VFX_SwingArc_{step}");
        // Swing arc mesh sweeps 0..145 deg (+X through +Z); offset yaw so crescent wraps symmetrically right across fighter's strike!
        Quaternion baseTilt = Quaternion.Euler(pitchDeg, mirror ? 24f : -24f, rollDeg);
        root.transform.position = GetChestPosition() + transform.forward * 0.20f + Vector3.up * heightOffset;
        root.transform.rotation = transform.rotation * baseTilt;
        if (mirror) root.transform.localScale = new Vector3(-1f, 1f, 1f);

        Mesh arc = GetSwingArcMesh();

        // Dark pure-sumi inner brush shadow for unmistakable silhouette over bright floors
        var inkArc = MakeLayer(root.transform, "InkArc", matSlashInk, 0f, life * 1.08f, arcScale * 0.94f,
            count: 1, mesh: arc, expansion: 1.15f, peakAlpha: intense ? 0.78f : 0.48f);
        var iRot = inkArc.rotationOverLifetime; iRot.enabled = true; iRot.separateAxes = true; iRot.y = 4.2f;
        inkArc.Play();

        // Primary curved air/ember crescent blade
        Material mainMat = intense ? matSlashHeavy : matSlashLight;
        var mainArc = MakeLayer(root.transform, "CrescentArc", mainMat, 0f, life, arcScale,
            count: 1, mesh: arc, expansion: 1.20f, peakAlpha: intense ? 1.0f : 0.78f);
        var mRot = mainArc.rotationOverLifetime; mRot.enabled = true; mRot.separateAxes = true; mRot.y = 4.8f;
        mainArc.Play();

        // Crisp white-gold leading blade highlight on heavy/finisher arcs (using FX_Slash, not Scorch!)
        if (intense)
        {
            var hotEdge = MakeLayer(root.transform, "HotEdge", matSlashHotEdge, 0f, life * 0.80f, arcScale * 1.05f,
                count: 1, mesh: arc, expansion: 1.16f, peakAlpha: 0.90f);
            var hRot = hotEdge.rotationOverLifetime; hRot.enabled = true; hRot.separateAxes = true; hRot.y = 5.4f;
            hotEdge.Play();

            var cinders = MakeLayer(root.transform, "SwingCinders", matParrySparks, 0.01f, 0.30f, 0.072f,
                count: isFinisher ? 16 : 11, speed: 5.2f, cone: 58f, radius: 0.55f, stretch: 3.6f, peakAlpha: 1.0f);
            var csh = cinders.shape; csh.rotation = new Vector3(0f, 0f, 0f);
            cinders.Play();

            SpawnDynamicFlashLight(root.transform, Vector3.forward * 0.65f, ParryGold, Vermilion, 3.8f, 2.6f, 0.14f);
        }
        else
        {
            var needles = MakeLayer(root.transform, "WindNeedles", matDodgeStreak, 0.01f, 0.16f, 0.048f,
                count: 5, speed: 4.4f, cone: 40f, radius: 0.42f, stretch: 3.8f, peakAlpha: 0.68f);
            var nsh = needles.shape; nsh.rotation = Vector3.zero;
            needles.Play();
        }

        // Follow fighter smoothly through the active slash window
        for (float t = 0f; t < life; t += Time.deltaTime)
        {
            if (root == null) yield break;
            root.transform.position = GetChestPosition() + transform.forward * 0.24f + Vector3.up * heightOffset;
            yield return null;
        }
        if (root != null) Destroy(root, 0.26f);
    }

    /// <summary>
    /// Unified melee hit impact VFX for ALL enemies (SparringEnemy, Dummy, LavaBoss).
    /// When isCritCounter is true, unleashes a Sekiro Deathblow scarlet-and-gold ink explosion!
    /// </summary>
    public void PlayMeleeHitVFX(Vector3 contactPos, Vector3 hitDir, bool isHeavy, bool isFinisher, bool isCritCounter)
    {
        EnsureMaterials();
        EffectsPlayedCount++;

        Vector3 dir = hitDir.sqrMagnitude > 0.001f ? hitDir.normalized : transform.forward;
        var root = new GameObject(isCritCounter ? "VFX_SekiroDeathblow" : "VFX_MeleeHit");
        root.transform.SetPositionAndRotation(contactPos, Quaternion.LookRotation(-dir, Vector3.up));

        if (isCritCounter)
        {
            // SEKIRO DEATHBLOW CLIMAX: dramatic dark sumi-ink splash + scarlet whirl + twin starbursts + shock ring!
            MakeLayer(root.transform, "DeathblowInk", matInkSplash, 0f, 0.36f, 2.95f,
                count: 1, expansion: 2.5f, peakAlpha: 0.92f).Play();

            var whirl = MakeLayer(root.transform, "ScarletWhirl", matDeathblowSwirl, 0f, 0.32f, 2.75f,
                count: 1, expansion: 3.2f, peakAlpha: 0.94f);
            var wr = whirl.rotationOverLifetime; wr.enabled = true; wr.separateAxes = true; wr.z = -5.4f;
            whirl.Play();

            MakeLayer(root.transform, "ScarletStar", matDeathblowFlash, 0f, 0.20f, 3.10f,
                count: 1, expansion: 2.4f, peakAlpha: 1.0f).Play();

            var goldStar = MakeLayer(root.transform, "WhiteGoldCoreStar", matParryCore, 0f, 0.15f, 2.25f,
                count: 1, expansion: 2.1f, peakAlpha: 1.0f);
            var gsm = goldStar.main; gsm.startRotation = Mathf.PI * 0.25f;
            goldStar.Play();

            MakeLayer(root.transform, "DeathblowShockRing", matDeathblowRing, 0.005f, 0.29f, 4.05f,
                count: 1, expansion: 5.8f, peakAlpha: 1.0f).Play();

            MakeLayer(root.transform, "InnerGoldRing", matParryRing, 0.015f, 0.22f, 2.65f,
                count: 1, expansion: 4.4f, peakAlpha: 0.92f).Play();

            if (matHeatHaze != null)
            {
                MakeLayer(root.transform, "DeathblowHaze", matHeatHaze, 0f, 0.24f, 3.4f,
                    count: 1, mesh: GetSphereMesh(), expansion: 3.0f, peakAlpha: 0.96f).Play();
            }

            var sparks = MakeLayer(root.transform, "DeathblowSparks", matDeathblowSparks, 0f, 0.46f, 0.125f,
                count: 40, speed: 11.4f, cone: 82f, radius: 0.08f, stretch: 5.4f, peakAlpha: 1.0f);
            var sm = sparks.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.52f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(6.8f, 14.2f);
            sm.startColor = new ParticleSystem.MinMaxGradient(DeathblowHot, DeathblowCrimson);
            sm.gravityModifier = 1.35f;
            var ssh = sparks.shape; ssh.shapeType = ParticleSystemShapeType.Sphere; ssh.radius = 0.14f;
            var sDrag = sparks.limitVelocityOverLifetime; sDrag.enabled = true; sDrag.dampen = 0.15f; sDrag.limit = 2.8f;
            sparks.Play();

            var embers = MakeLayer(root.transform, "CrimsonCinders", matGoldBokeh, 0.01f, 0.58f, 0.14f,
                count: 18, speed: 4.2f, cone: 88f, radius: 0.16f, peakAlpha: 0.88f);
            var emm = embers.main; emm.startColor = new ParticleSystem.MinMaxGradient(DeathblowCrimson, ParryGold);
            emm.gravityModifier = 0.30f;
            embers.Play();

            SpawnDynamicFlashLight(root.transform, Vector3.zero, DeathblowHot, DeathblowCrimson, 8.2f, 8.8f, 0.21f);
            Destroy(root, 0.72f);
            return;
        }

        bool big = isHeavy || isFinisher;
        MakeLayer(root.transform, "HitInk", matInkSplash, 0f, big ? 0.26f : 0.18f, big ? 1.68f : 1.05f,
            count: 1, expansion: 2.1f, peakAlpha: big ? 0.80f : 0.62f).Play();

        MakeLayer(root.transform, "HitStar", big ? matParryGoldFlash : matGoldFlash, 0f, big ? 0.14f : 0.10f, big ? 1.62f : 1.02f,
            count: 1, expansion: 2.2f, peakAlpha: 0.98f).Play();

        if (big)
        {
            MakeLayer(root.transform, "HitRing", matParryRing, 0.005f, 0.22f, 2.18f,
                count: 1, expansion: 4.4f, peakAlpha: 0.92f).Play();
            if (matHeatHaze != null)
            {
                MakeLayer(root.transform, "HitHaze", matHeatHaze, 0f, 0.16f, 2.1f,
                    count: 1, mesh: GetSphereMesh(), expansion: 2.4f, peakAlpha: 0.78f).Play();
            }
        }

        var hitSparks = MakeLayer(root.transform, "HitSparks", matParrySparks, 0f, big ? 0.34f : 0.24f, big ? 0.095f : 0.068f,
            count: big ? 22 : 12, speed: big ? 8.8f : 6.6f, cone: 64f, radius: 0.05f, stretch: big ? 4.2f : 3.3f, peakAlpha: 1.0f);
        var hsm = hitSparks.main;
        hsm.startColor = new ParticleSystem.MinMaxGradient(ParryWhiteHot, big ? Vermilion : ParryGold);
        hsm.gravityModifier = 1.45f;
        var hsh = hitSparks.shape; hsh.rotation = Vector3.zero;
        hitSparks.Play();

        SpawnDynamicFlashLight(root.transform, Vector3.zero, ParryGold, ParryAmber, big ? 4.8f : 3.2f, big ? 4.4f : 2.4f, big ? 0.11f : 0.07f);
        Destroy(root, 0.48f);
    }

    /// <summary>Clean dark ink + scarlet splash when the player takes an unblocked hit.</summary>
    public void PlayPlayerHurtVFX(Vector3 contactPos, Vector3 awayDir)
    {
        EnsureMaterials();
        EffectsPlayedCount++;

        Vector3 flat = new Vector3(awayDir.x, 0f, awayDir.z);
        Vector3 dir = flat.sqrMagnitude > 0.001f ? flat.normalized : -transform.forward;

        var root = new GameObject("VFX_PlayerHurt");
        root.transform.SetPositionAndRotation(contactPos, Quaternion.LookRotation(dir, Vector3.up));

        MakeLayer(root.transform, "HurtInk", matInkSplash, 0f, 0.28f, 1.55f,
            count: 1, expansion: 2.2f, peakAlpha: 0.80f).Play();
        MakeLayer(root.transform, "HurtFlash", matDeathblowFlash, 0f, 0.13f, 1.35f,
            count: 1, expansion: 2.0f, peakAlpha: 0.92f).Play();

        var sp = MakeLayer(root.transform, "HurtSparks", matDeathblowSparks, 0f, 0.30f, 0.082f,
            count: 14, speed: 6.4f, cone: 66f, radius: 0.08f, stretch: 3.6f, peakAlpha: 0.96f);
        var sm = sp.main;
        sm.startColor = new ParticleSystem.MinMaxGradient(DeathblowCrimson, ParryAmber);
        sm.gravityModifier = 1.6f;
        var ssh = sp.shape; ssh.rotation = Vector3.zero;
        sp.Play();

        SpawnDynamicFlashLight(root.transform, Vector3.zero, DeathblowCrimson, Vermilion, 3.8f, 3.4f, 0.12f);
        Destroy(root, 0.45f);
    }

    // =====================================================================
    // MASTER NPC LEARNABLE SKILL VFX SUITE (Ink & Ember)
    // =====================================================================

    public void PlayMasterSkillCastVFX(SkillVfxStyle style)
    {
        EnsureMaterials();
        EffectsPlayedCount++;

        Vector3 foot = GetFootPosition();
        Vector3 chest = GetChestPosition();

        switch (style)
        {
            case SkillVfxStyle.FiveInchPunch:
            {
                var root = new GameObject("VFX_Skill_FiveInchCast");
                root.transform.position = boneRightHand != null ? boneRightHand.position : chest + transform.forward * 0.35f;
                MakeLayer(root.transform, "InkFocus", matInkSplash, 0f, 0.22f, 0.85f, count: 1, expansion: 0.45f, peakAlpha: 0.70f).Play();
                MakeLayer(root.transform, "GoldFocus", matGoldFlash, 0.04f, 0.18f, 0.92f, count: 1, expansion: 1.6f, peakAlpha: 0.95f).Play();
                Destroy(root, 0.38f);
                break;
            }
            case SkillVfxStyle.CrescentKick:
            {
                PlaySwingArcVFX(5, true, isSkill: true);
                var root = new GameObject("VFX_Skill_CrescentCast");
                root.transform.position = foot;
                var swirl = MakeLayer(root.transform, "GroundSwirl", matGoldSwirl, 0.04f, 0.55f, 2.9f,
                    count: 1, height: 0.04f, ground: true, expansion: 2.2f, peakAlpha: 0.85f);
                var rot = swirl.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true; rot.z = 5.2f;
                swirl.Play();
                Destroy(root, 0.65f);
                break;
            }
            case SkillVfxStyle.ChargeFist:
            {
                var root = new GameObject("VFX_Skill_ChargeFistCast");
                root.transform.SetParent(boneRightHand != null ? boneRightHand : transform, false);
                root.transform.localPosition = boneRightHand != null ? Vector3.zero : new Vector3(0.28f, 1.15f, 0.35f);
                MakeLayer(root.transform, "EmberGather", matEmberFlame, 0f, 0.42f, 0.45f,
                    count: 8, speed: 0.9f, cone: 40f, radius: 0.08f, expansion: 1.6f, peakAlpha: 0.95f).Play();
                MakeLayer(root.transform, "GatherSparks", matGoldSpark, 0f, 0.36f, 0.07f,
                    count: 14, speed: 2.4f, cone: 65f, radius: 0.10f, stretch: 2.6f, peakAlpha: 1.0f).Play();
                Destroy(root, 0.55f);
                break;
            }
            case SkillVfxStyle.JumpingUppercut:
            {
                var root = new GameObject("VFX_Skill_UppercutCast");
                root.transform.position = foot;
                Mesh spiral = GetSpiralMesh();
                var rib = MakeLayer(root.transform, "DragonSpiral", matGoldRibbon, 0f, 0.55f, 0.92f,
                    count: 1, height: 0.10f, mesh: spiral, expansion: 1.25f, peakAlpha: 0.92f);
                var rr = rib.rotationOverLifetime; rr.enabled = true; rr.separateAxes = true; rr.y = 6.4f;
                var rv = rib.velocityOverLifetime; rv.enabled = true; rv.y = 1.4f;
                rib.Play();
                MakeLayer(root.transform, "RisingEmbers", matGoldSpark, 0.02f, 0.50f, 0.08f,
                    count: 18, speed: 3.4f, height: 0.25f, cone: 24f, radius: 0.35f, stretch: 3.0f, peakAlpha: 1.0f).Play();
                Destroy(root, 0.68f);
                break;
            }
            case SkillVfxStyle.WebsterSideKick:
            {
                SpawnMeshAfterimage(new Color(0.24f, 0.78f, 0.98f, 1f), AvoidCyan, 0.42f, 0.72f, 1.9f, 2.4f);
                var root = new GameObject("VFX_Skill_WebsterCast");
                root.transform.SetPositionAndRotation(chest, transform.rotation);
                MakeLayer(root.transform, "FlipStreaks", matDodgeStreak, 0f, 0.32f, 0.08f,
                    count: 16, speed: 5.2f, cone: 45f, radius: 0.32f, stretch: 4.5f, peakAlpha: 0.92f).Play();
                Destroy(root, 0.48f);
                break;
            }
            case SkillVfxStyle.SuperBlast:
            {
                var root = new GameObject("VFX_Skill_SuperBlastCast");
                root.transform.position = foot;
                var seal = MakeLayer(root.transform, "SunSeal", matGoldSwirl, 0f, 1.05f, 2.8f,
                    count: 1, height: 0.04f, ground: true, expansion: 1.4f, peakAlpha: 0.95f);
                var sRot = seal.rotationOverLifetime; sRot.enabled = true; sRot.separateAxes = true; sRot.z = -2.6f;
                seal.Play();
                MakeLayer(root.transform, "QiInk", matInkSplash, 0.04f, 0.85f, 2.4f,
                    count: 1, height: 0.03f, ground: true, expansion: 1.8f, peakAlpha: 0.68f).Play();
                MakeLayer(root.transform, "QiCinders", matEmberSpark, 0.05f, 0.85f, 0.085f,
                    count: 26, speed: 2.2f, height: 0.2f, cone: 28f, radius: 0.65f, stretch: 2.8f, peakAlpha: 1.0f).Play();
                SpawnDynamicFlashLight(root.transform, Vector3.up * 1.1f, GoldHot, Vermilion, 5.5f, 4.2f, 0.75f);
                Destroy(root, 1.15f);
                break;
            }
        }
    }

    public void PlayMasterSkillImpactVFX(SkillVfxStyle style, Vector3 impactPos, Vector3 hitDir, float aoeRadius, GameObject customPrefab = null)
    {
        EnsureMaterials();
        EffectsPlayedCount++;

        Vector3 dir = hitDir.sqrMagnitude > 0.001f ? hitDir.normalized : transform.forward;
        if (customPrefab != null)
        {
            var inst = Instantiate(customPrefab, impactPos, Quaternion.LookRotation(-dir, Vector3.up));
            if (style == SkillVfxStyle.SuperBlast)
            {
                inst.transform.localScale *= 0.85f;
            }
            Destroy(inst, 2.4f);
        }

        var root = new GameObject($"VFX_SkillImpact_{style}");
        root.transform.SetPositionAndRotation(impactPos, Quaternion.LookRotation(-dir, Vector3.up));

        float scaleMul = style == SkillVfxStyle.SuperBlast ? 1.65f : (aoeRadius > 0.1f ? 1.25f : 1.10f);
        MakeLayer(root.transform, "ImpactInk", matInkSplash, 0f, 0.34f, 2.15f * scaleMul,
            count: 1, expansion: 2.4f, peakAlpha: 0.86f).Play();
        MakeLayer(root.transform, "ImpactStar", style == SkillVfxStyle.SuperBlast ? matDeathblowFlash : matParryGoldFlash,
            0f, 0.20f, 2.25f * scaleMul, count: 1, expansion: 2.4f, peakAlpha: 1.0f).Play();
        MakeLayer(root.transform, "ImpactRing", style == SkillVfxStyle.SuperBlast ? matDeathblowRing : matParryRing,
            0.01f, 0.30f, (aoeRadius > 0.1f ? aoeRadius * 1.55f : 2.6f), count: 1, expansion: 4.8f, peakAlpha: 0.96f).Play();

        if (matHeatHaze != null && (style == SkillVfxStyle.FiveInchPunch || style == SkillVfxStyle.SuperBlast))
        {
            MakeLayer(root.transform, "ShockHaze", matHeatHaze, 0f, 0.24f, 3.0f * scaleMul,
                count: 1, mesh: GetSphereMesh(), expansion: 2.8f, peakAlpha: 0.92f).Play();
        }

        if (style == SkillVfxStyle.SuperBlast)
        {
            float groundOffset = GetFootPosition().y - impactPos.y + 0.05f;
            MakeLayer(root.transform, "GroundBlastRing", matDeathblowRing, 0f, 0.42f, Mathf.Max(4.2f, aoeRadius * 1.85f),
                count: 1, height: groundOffset, ground: true, expansion: 5.5f, peakAlpha: 1.0f).Play();
        }

        var sparks = MakeLayer(root.transform, "ImpactSparks",
            style == SkillVfxStyle.SuperBlast ? matDeathblowSparks : matParrySparks,
            0f, 0.42f, 0.105f, count: style == SkillVfxStyle.SuperBlast ? 36 : 24,
            speed: style == SkillVfxStyle.SuperBlast ? 10.5f : 8.2f,
            cone: aoeRadius > 0.1f ? 85f : 56f, radius: 0.12f, stretch: 4.4f, peakAlpha: 1.0f);
        var sm = sparks.main;
        sm.gravityModifier = 1.2f;
        sparks.Play();

        SpawnDynamicFlashLight(root.transform, Vector3.zero,
            style == SkillVfxStyle.SuperBlast ? DeathblowHot : ParryWhiteHot,
            style == SkillVfxStyle.SuperBlast ? DeathblowCrimson : ParryAmber,
            style == SkillVfxStyle.SuperBlast ? 8.0f : 5.2f,
            style == SkillVfxStyle.SuperBlast ? 7.5f : 5.0f,
            0.18f);

        Destroy(root, 0.65f);
    }

    private void SpawnDynamicFlashLight(Transform parent, Vector3 localPos, Color startCol, Color endCol, float range, float peakIntensity, float duration)
    {
        var light = AddPointLight(parent, localPos, startCol, range, peakIntensity);
        StartCoroutine(FadeFlashLightRoutine(light, startCol, endCol, peakIntensity, duration));
    }

    private static IEnumerator FadeFlashLightRoutine(Light light, Color startCol, Color endCol, float peakIntensity, float duration)
    {
        float dur = Mathf.Max(0.03f, duration);
        for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
        {
            if (light == null) yield break;
            float n = Mathf.Clamp01(t / dur);
            float falloff = (1f - n) * (1f - n);
            light.intensity = peakIntensity * falloff;
            light.color = Color.Lerp(startCol, endCol, n);
            yield return null;
        }
        if (light != null) light.intensity = 0f;
    }

    public void SpawnVoidAfterimage()
    {
        EnsureMaterials();
        EffectsPlayedCount++;

        var plume = new GameObject("VFX_VoidPlume");
        plume.transform.position = GetChestPosition();
        MakeLayer(plume.transform, "Smoke", matVoidSmoke, 0f, 0.48f, 0.85f,
            count: 5, speed: 0.85f, cone: 60f, radius: 0.25f, expansion: 1.7f, peakAlpha: 0.55f).Play();
        MakeLayer(plume.transform, "Sparks", matVoidSpark, 0f, 0.38f, 0.065f,
            count: 16, speed: 2.3f, cone: 75f, radius: 0.25f, stretch: 2.5f, peakAlpha: 0.95f).Play();
        Destroy(plume, 0.72f);

        SpawnMeshAfterimage(
            new Color(0.18f, 0.74f, 0.98f, 1f),
            new Color(0.75f, 0.97f, 1.0f, 1f),
            duration: 0.52f, peakOpacity: 0.85f, fresnelPow: 1.9f, emission: 2.6f);
    }

    private void SpawnMeshAfterimage(Color tint, Color hot, float duration, float peakOpacity, float fresnelPow, float emission)
    {
        var ghostRoot = new GameObject("VFX_Afterimage");
        var bakedMeshes = new List<Mesh>();
        Material ghostMat = CreateQiWardMat(tint, hot, fresnelPow, emission, crackStr: 0.22f, groundFade: 0.01f, track: false);

        var skinned = GetComponentsInChildren<SkinnedMeshRenderer>();
        int built = 0;
        for (int i = 0; i < skinned.Length; i++)
        {
            var smr = skinned[i];
            if (smr == null || !smr.enabled || smr.sharedMesh == null) continue;
            var snap = new Mesh { name = "AfterimageSnap" };
            smr.BakeMesh(snap, true);
            bakedMeshes.Add(snap);

            var part = new GameObject($"Ghost_{i}", typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(ghostRoot.transform, false);
            part.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
            part.GetComponent<MeshFilter>().sharedMesh = snap;
            var r = part.GetComponent<MeshRenderer>();
            r.sharedMaterial = ghostMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            built++;
        }

        if (built == 0) { Destroy(ghostMat); Destroy(ghostRoot); return; }
        ghostRoot.AddComponent<AfterimageFadeDriver>().Init(ghostMat, bakedMeshes, duration, peakOpacity, tint);
    }

    private sealed class AfterimageFadeDriver : MonoBehaviour
    {
        private Material mat;
        private List<Mesh> meshes;
        private float dur, t, peakOpacity;
        private Color tint;
        public void Init(Material m, List<Mesh> ms, float d, float peak = 0.85f, Color? col = null)
        {
            mat = m; meshes = ms; dur = d; peakOpacity = peak;
            tint = col ?? new Color(0.24f, 0.84f, 1f, 1f);
            Apply(1f);
        }
        private void Update()
        {
            t += Time.deltaTime;
            float n = Mathf.Clamp01(t / dur);
            Apply((1f - n) * (1f - n));
            if (n >= 1f) Destroy(gameObject);
        }
        private void Apply(float a)
        {
            if (mat == null) return;
            if (mat.HasProperty("_Opacity")) mat.SetFloat("_Opacity", peakOpacity * a);
            else
            {
                Color c = new Color(tint.r, tint.g, tint.b, peakOpacity * 0.55f * a);
                mat.color = c;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            }
        }
        private void OnDestroy()
        {
            if (mat != null) Destroy(mat);
            if (meshes != null) for (int i = 0; i < meshes.Count; i++) if (meshes[i] != null) Destroy(meshes[i]);
        }
    }

    public void SpawnThunderShockwave(Vector3 center, float radius)
    {
        EnsureMaterials();
        EffectsPlayedCount++;
        StartCoroutine(ThunderShockwaveRoutine(center, radius));
    }

    private IEnumerator ThunderShockwaveRoutine(Vector3 center, float radius)
    {
        var root = new GameObject("VFX_ThunderShockwave");
        root.transform.position = new Vector3(center.x, GetFootPosition().y + 0.06f, center.z);

        MakeLayer(root.transform, "InkSplash", matInkSplash, 0f, 0.38f, radius * 1.18f,
            count: 1, ground: true, expansion: 3.2f, peakAlpha: 0.72f).Play();
        MakeLayer(root.transform, "ShockRing", matGoldRing, 0.01f, 0.34f, radius * 2.0f,
            count: 1, ground: true, expansion: 5.5f, peakAlpha: 0.98f).Play();
        MakeLayer(root.transform, "CoreCross", matGoldFlash, 0f, 0.16f, 2.0f,
            count: 1, height: 0.45f, expansion: 2.2f, peakAlpha: 1.0f).Play();
        MakeLayer(root.transform, "Sparks", matGoldSpark, 0f, 0.44f, 0.11f,
            count: 30, speed: 7.6f, height: 0.25f, cone: 72f, radius: 0.18f, stretch: 3.8f, peakAlpha: 1.0f).Play();

        var bolts = new LineRenderer[6];
        for (int b = 0; b < bolts.Length; b++)
        {
            float angle = (b / (float)bolts.Length) * Mathf.PI * 2f + Random.Range(-0.24f, 0.24f);
            Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 perp = new Vector3(-dir.z, 0f, dir.x);
            var lr = new GameObject($"Arc_{b}", typeof(LineRenderer)).GetComponent<LineRenderer>();
            lr.transform.SetParent(root.transform, false);
            lr.useWorldSpace = false;
            lr.sharedMaterial = matThunderBolt;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.positionCount = 7;
            lr.startWidth = 0.055f;
            lr.endWidth = 0.006f;
            for (int k = 0; k < 7; k++)
            {
                float frac = k / 6f;
                float jag = (k == 0 || k == 6) ? 0f : Random.Range(-0.28f, 0.28f);
                float lift = (k == 0 || k == 6) ? 0.04f : Random.Range(0.10f, 0.52f) * (1f - frac * 0.45f);
                lr.SetPosition(k, dir * (radius * 0.88f * frac) + perp * jag + Vector3.up * lift);
            }
            bolts[b] = lr;
        }

        var light = AddPointLight(root.transform, Vector3.up * 0.5f, GoldHot, 6.2f, 5.4f);
        const float dur = 0.24f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            if (root == null) yield break;
            float n = t / dur;
            float a = Mathf.Clamp01(1f - n * 1.25f) * (Random.value > 0.22f ? 1f : 0.35f);
            for (int b = 0; b < bolts.Length; b++)
            {
                Color c = b % 2 == 0 ? GoldHot : TeaCeladon;
                c.a = a;
                bolts[b].startColor = c;
                bolts[b].endColor = new Color(c.r, c.g, c.b, 0f);
            }
            light.intensity = Mathf.Lerp(5.4f, 0f, n);
            yield return null;
        }
        if (root != null) Destroy(root, 0.35f);
    }

    // =====================================================================
    // Sculpted 24-Sided Revolved Lathe 3D Hand Props (Gourd / Cup / Vial)
    // =====================================================================
    private void SpawnHandProp(HandPropKind kind, float duration)
    {
        if (handPropRoutine != null) StopCoroutine(handPropRoutine);
        if (activeHandProp != null) Destroy(activeHandProp);
        handPropRoutine = StartCoroutine(HandPropRoutine(kind, duration));
    }

    private IEnumerator HandPropRoutine(HandPropKind kind, float duration)
    {
        if (boneRightHand == null) CacheBones();
        var root = new GameObject($"Prop_{kind}");
        activeHandProp = root;
        if (boneRightHand != null)
        {
            root.transform.SetParent(boneRightHand, false);
            root.transform.localPosition = new Vector3(0f, 0.04f, 0.03f);
        }
        else
        {
            root.transform.SetParent(transform, false);
            root.transform.localPosition = new Vector3(0.20f, GetFootLocalY() + 1.38f, 0.32f);
        }

        Vector3 pScale = root.transform.parent != null ? root.transform.parent.lossyScale : Vector3.one;
        Vector3 invScale = new Vector3(
            1f / Mathf.Max(0.0001f, Mathf.Abs(pScale.x)),
            1f / Mathf.Max(0.0001f, Mathf.Abs(pScale.y)),
            1f / Mathf.Max(0.0001f, Mathf.Abs(pScale.z)));

        var propMats = new List<Material>();
        Material Lit(Color c, float met, float sm, Color em)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(s);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", met);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sm);
            if (em.maxColorComponent > 0.01f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", em);
            }
            propMats.Add(m);
            return m;
        }

        void AddMeshPart(string name, Mesh mesh, Material mat, Vector3 lp = default)
        {
            var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            g.transform.SetParent(root.transform, false);
            g.transform.localPosition = lp;
            g.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        var goldM = Lit(ForgedGold, 0.90f, 0.84f, ForgedGold * 0.55f);
        if (kind == HandPropKind.JadeGourd)
        {
            if (gourdMesh == null) gourdMesh = BuildLatheMesh("TaoistJadeGourd", 24, new[]
            {
                new Vector2(0.000f, -0.100f),
                new Vector2(0.048f, -0.095f),
                new Vector2(0.074f, -0.068f),
                new Vector2(0.078f, -0.032f),
                new Vector2(0.056f,  0.002f),
                new Vector2(0.032f,  0.022f), // pinched calabash waist
                new Vector2(0.050f,  0.048f),
                new Vector2(0.054f,  0.076f),
                new Vector2(0.034f,  0.104f),
                new Vector2(0.020f,  0.122f),
                new Vector2(0.027f,  0.136f), // flared drinking lip
                new Vector2(0.014f,  0.138f),
            });
            var jadeM = Lit(new Color(0.10f, 0.46f, 0.30f), 0.14f, 0.88f, JadeCore * 0.95f);
            var cordM = Lit(new Color(0.66f, 0.14f, 0.10f), 0.10f, 0.45f, Vermilion * 0.25f);
            AddMeshPart("GourdBody", gourdMesh, jadeM);
            // Waist silk ring & lip collar
            var belt = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            if (belt.TryGetComponent(out Collider bc)) Destroy(bc);
            belt.transform.SetParent(root.transform, false);
            belt.transform.localPosition = new Vector3(0f, 0.022f, 0f);
            belt.transform.localScale = new Vector3(0.070f, 0.009f, 0.070f);
            belt.GetComponent<Renderer>().sharedMaterial = cordM;
            var lip = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            if (lip.TryGetComponent(out Collider lc)) Destroy(lc);
            lip.transform.SetParent(root.transform, false);
            lip.transform.localPosition = new Vector3(0f, 0.132f, 0f);
            lip.transform.localScale = new Vector3(0.056f, 0.006f, 0.056f);
            lip.GetComponent<Renderer>().sharedMaterial = goldM;
        }
        else if (kind == HandPropKind.CeladonCup)
        {
            if (cupMesh == null) cupMesh = BuildLatheMesh("CeladonTeacup", 24, new[]
            {
                new Vector2(0.000f, -0.045f),
                new Vector2(0.032f, -0.045f),
                new Vector2(0.034f, -0.034f), // porcelain foot ring
                new Vector2(0.052f, -0.022f),
                new Vector2(0.064f,  0.005f),
                new Vector2(0.068f,  0.036f),
                new Vector2(0.074f,  0.052f), // delicate flared rim
                new Vector2(0.068f,  0.052f),
            });
            var ceramic = Lit(new Color(0.18f, 0.56f, 0.64f), 0.10f, 0.92f, TeaCeladon * 0.65f);
            var teaLiquid = Lit(TeaGold, 0.05f, 0.98f, TeaCeladon * 1.4f);
            AddMeshPart("CupBody", cupMesh, ceramic);
            var liq = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            if (liq.TryGetComponent(out Collider qc)) Destroy(qc);
            liq.transform.SetParent(root.transform, false);
            liq.transform.localPosition = new Vector3(0f, 0.038f, 0f);
            liq.transform.localScale = new Vector3(0.128f, 0.004f, 0.128f);
            liq.GetComponent<Renderer>().sharedMaterial = teaLiquid;
        }
        else
        {
            if (vialMesh == null) vialMesh = BuildLatheMesh("ImperialBronzeVial", 24, new[]
            {
                new Vector2(0.000f, -0.080f),
                new Vector2(0.042f, -0.078f),
                new Vector2(0.056f, -0.040f),
                new Vector2(0.062f,  0.025f), // broad armored shoulder
                new Vector2(0.044f,  0.056f),
                new Vector2(0.022f,  0.072f),
                new Vector2(0.024f,  0.104f),
                new Vector2(0.032f,  0.114f),
                new Vector2(0.016f,  0.116f),
            });
            var bronze = Lit(new Color(0.34f, 0.23f, 0.11f), 0.88f, 0.78f, ForgedGold * 1.15f);
            AddMeshPart("FlaskBody", vialMesh, bronze);
            var collar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            if (collar.TryGetComponent(out Collider cc)) Destroy(cc);
            collar.transform.SetParent(root.transform, false);
            collar.transform.localPosition = new Vector3(0f, 0.070f, 0f);
            collar.transform.localScale = new Vector3(0.058f, 0.009f, 0.058f);
            collar.GetComponent<Renderer>().sharedMaterial = goldM;
        }

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            if (root == null) break;
            float n = t / duration;
            float sc = n < 0.14f ? SmoothOutCubic(n / 0.14f)
                : (n > 0.76f ? 1f - SmoothInOut((n - 0.76f) / 0.24f) : 1f);
            root.transform.localScale = invScale * sc;
            yield return null;
        }

        // Tiny dissolve puff when vessel vanishes
        if (root != null)
        {
            Vector3 p = root.transform.position;
            var puff = new GameObject("VFX_VesselDissolve");
            puff.transform.position = p;
            Material sm = kind == HandPropKind.JadeGourd ? matJadeSpark
                : (kind == HandPropKind.CeladonCup ? matTeaSpark : matGoldSpark);
            MakeLayer(puff.transform, "Puff", sm, 0f, 0.28f, 0.04f, count: 7, speed: 1.2f, cone: 80f, radius: 0.05f, stretch: 2.0f, peakAlpha: 0.9f).Play();
            Destroy(puff, 0.4f);
            Destroy(root);
        }

        for (int i = 0; i < propMats.Count; i++) if (propMats[i] != null) Destroy(propMats[i]);
        if (activeHandProp == root) activeHandProp = null;
    }

    private Mesh BuildLatheMesh(string name, int sides, Vector2[] profile)
    {
        int rings = profile.Length;
        var verts = new Vector3[rings * (sides + 1)];
        var uvs = new Vector2[verts.Length];
        var tris = new int[(rings - 1) * sides * 6];
        for (int r = 0; r < rings; r++)
        {
            float rad = profile[r].x;
            float y = profile[r].y;
            float v = r / (float)(rings - 1);
            for (int s = 0; s <= sides; s++)
            {
                float u = s / (float)sides;
                float a = u * Mathf.PI * 2f;
                int idx = r * (sides + 1) + s;
                verts[idx] = new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad);
                uvs[idx] = new Vector2(u, v);
            }
        }
        int ti = 0;
        for (int r = 0; r < rings - 1; r++)
        {
            for (int s = 0; s < sides; s++)
            {
                int a = r * (sides + 1) + s;
                int b = a + 1;
                int c = a + (sides + 1);
                int d = c + 1;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
            }
        }
        var m = new Mesh { name = name, vertices = verts, uv = uvs, triangles = tris };
        m.RecalculateNormals();
        m.RecalculateBounds();
        ownedAssets.Add(m);
        return m;
    }

    private Mesh GetBellMesh()
    {
        if (bellMesh != null) return bellMesh;
        // Graceful open-bottom inverted temple bell dome enclosing the fighter cleanly (height 0..2.18m, radius ~0.92m)
        bellMesh = BuildLatheMesh("KimChungBellMesh", 28, new[]
        {
            new Vector2(0.96f, 0.00f),
            new Vector2(0.92f, 0.25f),
            new Vector2(0.88f, 0.65f),
            new Vector2(0.85f, 1.15f),
            new Vector2(0.79f, 1.56f),
            new Vector2(0.65f, 1.86f),
            new Vector2(0.42f, 2.06f),
            new Vector2(0.18f, 2.16f),
            new Vector2(0.01f, 2.19f),
        });
        return bellMesh;
    }

    private Mesh GetSphereMesh()
    {
        if (sphereMesh != null) return sphereMesh;
        var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphereMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
        Destroy(tmp);
        return sphereMesh;
    }

    // =====================================================================
    // Stylized Material & Layer Factory (Zero Untextured Squares!)
    // =====================================================================
    private void EnsureMaterials()
    {
        if (materialsReady) return;
        materialsReady = true;

        fbSoftDot = BuildRadialTexture(64, ring: false);
        fbSoftRing = BuildRadialTexture(64, ring: true);
        fbSpark = BuildSparkTexture(64);
        fbNoise = BuildPerlinTexture(64);

        Texture2D tSoft = texSoftDot ? texSoftDot : fbSoftDot;
        Texture2D tSwirl = texSwirl ? texSwirl : fbSoftRing;
        Texture2D tScorch = texScorch ? texScorch : fbSoftRing;
        Texture2D tSmoke = texSmoke ? texSmoke : tSoft;
        Texture2D tSpark = texSpark ? texSpark : fbSpark;
        Texture2D tCross = texCross ? texCross : fbSpark;
        Texture2D tSlash = texSlash ? texSlash : tSoft;
        Texture2D tInk = texInkSplash ? texInkSplash : tSoft;
        Texture2D tNoise = texNoise ? texNoise : fbNoise;

        // Jade Healing palette (jewel-like translucent emerald + antique warm gold, tuned for ACES without white blowout!)
        matJadeSwirl = CreateErosionMat(tSwirl, tNoise, new Color(0.10f, 0.80f, 0.42f, 0.85f), 1.65f, true, true, 0.12f);
        matJadeRing = CreateErosionMat(tScorch, tNoise, new Color(0.28f, 0.92f, 0.54f, 0.72f), 1.55f, true, true, 0.12f);
        matJadeRibbon = CreateErosionMat(tSlash, tNoise, new Color(0.08f, 0.76f, 0.38f, 0.56f), 1.28f, true, true, 0.16f);
        matJadeGoldRibbon = CreateErosionMat(tSlash, tNoise, new Color(0.92f, 0.76f, 0.26f, 0.48f), 1.32f, true, true, 0.15f);
        matJadeSmoke = CreateSoftSpriteMat(tSmoke, new Color(0.10f, 0.54f, 0.32f, 0.28f), false);
        matJadeSpark = CreateErosionMat(tSpark, tNoise, JadeGold, 2.45f, true, true, 0.055f);
        matJadeFlash = CreateErosionMat(tCross, tNoise, JadeGold, 2.15f, true, true, 0.085f);
        matJadeBokeh = CreateSoftSpriteMat(tSoft, Color.white, true);

        // Focus Tea palette (crisp celadon & pale gold, translucent silk ribbons without blowout)
        matTeaRing = CreateErosionMat(tScorch, tNoise, new Color(0.22f, 0.84f, 0.98f, 0.85f), 2.1f, true, true, 0.08f);
        matTeaSwirl = CreateErosionMat(tSwirl, tNoise, new Color(0.20f, 0.80f, 0.96f, 0.78f), 1.65f, true, true, 0.10f);
        matTeaRibbon = CreateErosionMat(tSlash, tNoise, new Color(0.18f, 0.78f, 0.96f, 0.56f), 1.38f, true, true, 0.14f);
        matTeaGoldRibbon = CreateErosionMat(tSlash, tNoise, new Color(0.95f, 0.80f, 0.36f, 0.46f), 1.32f, true, true, 0.14f);
        matTeaSmoke = CreateSoftSpriteMat(tSmoke, new Color(0.22f, 0.62f, 0.78f, 0.28f), false);
        matTeaSpark = CreateErosionMat(tSpark, tNoise, TeaGold, 2.65f, true, true, 0.05f);
        matTeaFlash = CreateErosionMat(tCross, tNoise, TeaCeladon, 2.55f, true, true, 0.06f);
        matTeaBokeh = CreateSoftSpriteMat(tSoft, Color.white, true);

        // Iron Skin (Kim Chung Trao) — Forged Gold + Custom Fresnel HLSL QiWard!
        matQiWardBell = CreateQiWardMat(ForgedGold, GoldHot, fresnelPow: 2.75f, emission: 2.35f, crackStr: 0.72f, groundFade: 0.16f, track: true);
        matGoldSwirl = CreateErosionMat(tSwirl, tNoise, ForgedGold, 2.25f, true, true, 0.08f);
        matGoldRibbon = CreateErosionMat(tSlash, tNoise, ForgedGold, 2.4f, true, true, 0.09f);
        matGoldRing = CreateErosionMat(tScorch, tNoise, GoldHot, 2.75f, true, true, 0.06f);
        matGoldSpark = CreateErosionMat(tSpark, tNoise, GoldHot, 2.85f, true, true, 0.05f);
        matGoldFlash = CreateErosionMat(tCross, tNoise, GoldHot, 2.95f, true, true, 0.06f);
        matGoldBokeh = CreateSoftSpriteMat(tSoft, GoldHot, true);

        // Ember Fist
        matEmberFlame = CreateErosionMat(tSmoke, tNoise, Vermilion, 2.75f, true, texRamp == null, 0.08f);
        matEmberSpark = CreateErosionMat(tSpark, tNoise, GoldHot, 3.0f, true, true, 0.05f);

        // Void Afterimage plume
        matVoidSmoke = CreateErosionMat(tSmoke, tNoise, new Color(0.16f, 0.56f, 0.72f, 0.65f), 1.2f, false, true, 0.15f);
        matVoidSpark = CreateErosionMat(tSpark, tNoise, TeaCeladon, 2.45f, true, true, 0.06f);

        // Sumi ink contrast (pure dark ink rim — NO lava-red InkSmoke default!), optical refraction & lightning arcs
        Color pureInkRim = new Color(0.015f, 0.015f, 0.022f, 1f);
        matInkSplash = CreateInkSmokeMat(tInk, tNoise, SumiInk, pureInkRim, 0.10f);
        matThunderBolt = CreateSoftSpriteMat(tSoft, Color.white, true);

        // Sekiro combat materials: Parry (blinding white-gold) vs Block (muted bronze)
        matParryCore = CreateErosionMat(tCross, tNoise, ParryWhiteHot, 3.9f, true, true, 0.045f);
        matParryGoldFlash = CreateErosionMat(tCross, tNoise, ParryGold, 3.45f, true, true, 0.055f);
        matParryRing = CreateErosionMat(tScorch, tNoise, ParryGold, 3.65f, true, true, 0.048f);
        matParryAmberSwirl = CreateErosionMat(tSwirl, tNoise, ParryAmber, 2.85f, true, true, 0.075f);
        matParrySparks = CreateErosionMat(tSpark, tNoise, ParryWhiteHot, 3.75f, true, true, 0.040f);

        matBlockSpark = CreateErosionMat(tSpark, tNoise, BlockBronze, 2.25f, true, true, 0.065f);
        matBlockFlare = CreateErosionMat(tCross, tNoise, BlockBronze, 1.85f, true, true, 0.085f);
        matBlockSmoke = CreateSoftSpriteMat(tSmoke, BlockSmokeCol, false);

        // Dodge & Avoid materials (silky soft volumetric tatami dust, zero speckles)
        matDodgeDust = CreateSoftSpriteMat(tSmoke, DustAsh, false);
        matDodgeStreak = CreateErosionMat(tSpark, tNoise, SlashIvory, 1.55f, true, true, 0.09f);
        matAvoidFlash = CreateErosionMat(tCross, tNoise, AvoidCyan, 3.35f, true, true, 0.05f);

        // Attack Swing Arcs (translucent ivory wind vs Ink & Ember SlashArc + bright gold leading edge)
        matSlashLight = CreateErosionMat(tSlash, tNoise, new Color(0.92f, 0.90f, 0.86f, 0.65f), 1.38f, true, true, 0.15f);
        matSlashHotEdge = CreateErosionMat(tSlash, tNoise, new Color(1.00f, 0.84f, 0.36f, 0.82f), 2.85f, true, true, 0.09f);
        matSlashInk = CreateInkSmokeMat(tSlash, tNoise, SumiInk, pureInkRim, 0.08f);
        Shader slashSh = Shader.Find("Zenith/VFX/SlashArc");
        if (slashSh != null && slashSh.isSupported && texRamp != null)
        {
            matSlashHeavy = new Material(slashSh);
            matSlashHeavy.SetTexture("_MainTex", tSlash);
            matSlashHeavy.SetTexture("_NoiseTex", tNoise);
            matSlashHeavy.SetTexture("_RampTex", texRamp);
            matSlashHeavy.SetColor("_Tint", Color.white);
            matSlashHeavy.SetFloat("_EmissionIntensity", 3.45f);
            matSlashHeavy.SetFloat("_EdgeSoftness", 0.06f);
            ownedAssets.Add(matSlashHeavy);
        }
        else
        {
            matSlashHeavy = CreateErosionMat(tSlash, tNoise, ParryGold, 3.0f, true, true, 0.085f);
        }

        // Deathblow Crit Counter & Guard Break crimson-gold materials
        matDeathblowFlash = CreateErosionMat(tCross, tNoise, DeathblowCrimson, 3.85f, true, true, 0.05f);
        matDeathblowRing = CreateErosionMat(tScorch, tNoise, DeathblowCrimson, 3.75f, true, true, 0.048f);
        matDeathblowSwirl = CreateErosionMat(tSwirl, tNoise, DeathblowCrimson, 3.35f, true, true, 0.07f);
        matDeathblowSparks = CreateErosionMat(tSpark, tNoise, DeathblowHot, 3.85f, true, true, 0.042f);

        Shader hazeSh = Shader.Find("Zenith/VFX/HeatHaze");
        if (hazeSh != null && hazeSh.isSupported)
        {
            matHeatHaze = new Material(hazeSh);
            matHeatHaze.SetTexture("_MainTex", tSmoke);
            matHeatHaze.SetTexture("_NoiseTex", tNoise);
            matHeatHaze.SetColor("_Tint", new Color(1f, 1f, 1f, 0.24f));
            matHeatHaze.SetFloat("_Distortion", 0.014f);
            matHeatHaze.renderQueue = 2980;
            ownedAssets.Add(matHeatHaze);
        }
    }

    private Material CreateQiWardMat(Color tint, Color hot, float fresnelPow, float emission, float crackStr, float groundFade, bool track)
    {
        Shader sh = Shader.Find("Zenith/VFX/QiWard");
        if (sh != null && sh.isSupported)
        {
            var m = new Material(sh);
            m.SetTexture("_NoiseTex", texNoise ? texNoise : fbNoise);
            if (texCracks != null) m.SetTexture("_CrackTex", texCracks);
            m.SetColor("_Tint", tint);
            m.SetColor("_HotColor", hot);
            m.SetFloat("_FresnelPower", fresnelPow);
            m.SetFloat("_EmissionIntensity", emission);
            m.SetFloat("_Opacity", 0.78f);
            m.SetFloat("_CrackStrength", texCracks != null ? crackStr : 0f);
            m.SetFloat("_GroundFade", groundFade);
            if (track) ownedAssets.Add(m);
            return m;
        }
        return CreateSoftSpriteMat(fbSoftRing, new Color(tint.r, tint.g, tint.b, 0.22f), true, track);
    }

    private Material CreateErosionMat(Texture2D mask, Texture2D noise, Color tint, float gain, bool additive, bool solidTint, float softness)
    {
        Shader sh = Shader.Find("Zenith/VFX/ErosionFire");
        if (sh != null && sh.isSupported)
        {
            var m = new Material(sh);
            m.SetTexture("_MainTex", mask);
            m.SetTexture("_NoiseTex", noise);
            if (texRamp != null) m.SetTexture("_RampTex", texRamp);
            m.SetColor("_Tint", tint);
            m.SetFloat("_TintWeight", solidTint ? 1f : 0f);
            m.SetFloat("_EmissionIntensity", gain);
            m.SetFloat("_EdgeSoftness", softness);
            m.SetFloat("_DissolveOffset", 0.02f);
            if (m.HasProperty("_DstBlend"))
                m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            ownedAssets.Add(m);
            return m;
        }
        return CreateSoftSpriteMat(mask, tint, additive);
    }

    private Material CreateInkSmokeMat(Texture2D mask, Texture2D noise, Color tint, Color? rimColor = null, float softness = 0.09f)
    {
        Shader sh = Shader.Find("Zenith/VFX/InkSmoke");
        if (sh != null && sh.isSupported)
        {
            var m = new Material(sh);
            m.SetTexture("_MainTex", mask);
            m.SetTexture("_NoiseTex", noise);
            m.SetColor("_Tint", tint);
            m.SetColor("_RimColor", rimColor ?? new Color(0.015f, 0.015f, 0.022f, 1f));
            m.SetFloat("_EdgeSoftness", softness);
            ownedAssets.Add(m);
            return m;
        }
        return CreateSoftSpriteMat(mask, tint, false);
    }

    private Material CreateSoftSpriteMat(Texture2D tex, Color tint, bool additive, bool track = true)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
        var m = new Material(sh);
        m.color = tint;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
        if (tex != null)
        {
            m.mainTexture = tex;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        }
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
        if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        if (track) ownedAssets.Add(m);
        return m;
    }

    private Mesh GetSpiralMesh()
    {
        if (mantleSpiralMesh != null) return mantleSpiralMesh;
        if (runtimeSpiralMesh != null) return runtimeSpiralMesh;
        const int segments = 48;
        var verts = new Vector3[(segments + 1) * 2];
        var uv = new Vector2[verts.Length];
        var tris = new int[segments * 6];
        for (int i = 0; i <= segments; i++)
        {
            float u = i / (float)segments;
            float angle = 320f * Mathf.Deg2Rad * u;
            float width = 0.035f + Mathf.Sin(u * Mathf.PI) * 0.16f;
            Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 center = radial * (0.78f - u * 0.10f) + Vector3.up * (u * 1.48f);
            verts[2 * i] = center - Vector3.up * width;
            verts[2 * i + 1] = center + Vector3.up * width;
            uv[2 * i] = new Vector2(u, 0f);
            uv[2 * i + 1] = new Vector2(u, 1f);
            if (i < segments)
            {
                int j = 2 * i, k = 6 * i;
                tris[k] = j; tris[k + 1] = j + 1; tris[k + 2] = j + 2;
                tris[k + 3] = j + 2; tris[k + 4] = j + 1; tris[k + 5] = j + 3;
            }
        }
        runtimeSpiralMesh = new Mesh { name = "RuntimeMantleSpiral", vertices = verts, uv = uv, triangles = tris };
        runtimeSpiralMesh.RecalculateNormals();
        runtimeSpiralMesh.RecalculateBounds();
        ownedAssets.Add(runtimeSpiralMesh);
        return runtimeSpiralMesh;
    }

    private Mesh GetSwingArcMesh()
    {
        if (swingArcMesh != null) return swingArcMesh;
        if (runtimeSwingArcMesh != null) return runtimeSwingArcMesh;
        const int segments = 48;
        var verts = new Vector3[(segments + 1) * 2];
        var uv = new Vector2[verts.Length];
        var tris = new int[segments * 6];
        for (int i = 0; i <= segments; i++)
        {
            float u = i / (float)segments;
            float angle = 145f * Mathf.Deg2Rad * u;
            float width = 0.04f + Mathf.Sin(u * Mathf.PI) * 0.19f;
            Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 center = radial * 0.67f + Vector3.up * ((u - 0.5f) * 0.42f);
            verts[2 * i] = center - radial * width;
            verts[2 * i + 1] = center + radial * width;
            uv[2 * i] = new Vector2(u, 0f);
            uv[2 * i + 1] = new Vector2(u, 1f);
            if (i < segments)
            {
                int j = 2 * i, k = 6 * i;
                tris[k] = j; tris[k + 1] = j + 1; tris[k + 2] = j + 2;
                tris[k + 3] = j + 2; tris[k + 4] = j + 1; tris[k + 5] = j + 3;
            }
        }
        runtimeSwingArcMesh = new Mesh { name = "RuntimeSwingArc", vertices = verts, uv = uv, triangles = tris };
        runtimeSwingArcMesh.RecalculateNormals();
        runtimeSwingArcMesh.RecalculateBounds();
        ownedAssets.Add(runtimeSwingArcMesh);
        return runtimeSwingArcMesh;
    }

    private Texture2D BuildRadialTexture(int size, bool ring)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        float half = (size - 1) * 0.5f;
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
                float a = ring ? Mathf.Exp(-Mathf.Pow((d - 0.72f) / 0.11f, 2f)) * Mathf.Clamp01((1f - d) * 4f)
                               : Mathf.Pow(Mathf.Clamp01(1f - d), 2.4f);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px); tex.Apply(false, true);
        ownedAssets.Add(tex);
        return tex;
    }

    private Texture2D BuildSparkTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        float half = (size - 1) * 0.5f;
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half, ny = (y - half) / half;
                float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(nx * nx * 2.8f + ny * ny * 0.9f)), 2.1f);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px); tex.Apply(false, true);
        ownedAssets.Add(tex);
        return tex;
    }

    private Texture2D BuildPerlinTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float v = Mathf.PerlinNoise(x / (float)size * 5f, y / (float)size * 5f);
                px[y * size + x] = new Color(v, v, v, 1f);
            }
        tex.SetPixels(px); tex.Apply(false, true);
        ownedAssets.Add(tex);
        return tex;
    }

    private static ParticleSystem MakeLayer(
        Transform root, string name, Material mat, float delay, float life, float size,
        int count = 1, float rate = 0f, float speed = 0f, float height = 0f,
        bool ground = false, Mesh mesh = null, float cone = 26f, float radius = 0.06f,
        float expansion = 1f, float stretch = 0f, float peakAlpha = 1f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.localPosition = Vector3.up * height;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = rate > 0f;
        main.duration = rate > 0f ? 1f : Mathf.Max(0.08f, life);
        main.startLifetime = life;
        main.startSize = size;
        main.startSpeed = speed;
        main.startDelay = delay;
        main.maxParticles = 64;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        var em = ps.emission;
        em.rateOverTime = rate;
        if (rate <= 0f) em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var sh = ps.shape;
        sh.enabled = speed > 0f || (radius > 0.1f && mesh == null && !ground);
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = cone;
        sh.radius = radius;
        sh.rotation = new Vector3(-90f, 0f, 0f);

        if (Mathf.Abs(expansion - 1f) > 0.01f)
        {
            var growth = ps.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f / expansion, 1f, 1f));
        }

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(peakAlpha, 0.14f),
                new GradientAlphaKey(peakAlpha * 0.88f, 0.44f),
                new GradientAlphaKey(0f, 1f)
            });
        col.color = grad;

        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = ShadowCastingMode.Off;
        rend.receiveShadows = false;
        if (mesh != null) { rend.renderMode = ParticleSystemRenderMode.Mesh; rend.mesh = mesh; }
        else if (stretch > 0f) { rend.renderMode = ParticleSystemRenderMode.Stretch; rend.lengthScale = stretch; rend.velocityScale = 0.06f; }
        else if (ground) rend.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        else rend.renderMode = ParticleSystemRenderMode.Billboard;

        return ps;
    }

    private static Light AddPointLight(Transform parent, Vector3 localPos, Color color, float range, float intensity)
    {
        var go = new GameObject("Light", typeof(Light));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var l = go.GetComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        return l;
    }

    private static float SmoothOutCubic(float t) { t = Mathf.Clamp01(t); float x = 1f - t; return 1f - x * x * x; }
    private static float SmoothInOut(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
}
