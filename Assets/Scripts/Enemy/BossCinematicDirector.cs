using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

/// <summary>Owns unscaled cinematic timing and restores everything it temporarily controls.</summary>
[DefaultExecutionOrder(-50)]
public sealed class BossCinematicDirector : MonoBehaviour
{
    public enum Moment { None, Entrance, Awakening, StructureBreak, Finisher, Grab }
    public LavaBossController boss;
    public PlayerController player;
    public ThirdPersonCamera followCamera;
    public BossOutcomeOverlay outcome;
    public CanvasGroup combatHUD;
    public TMP_FontAsset displayFont;
    public Sprite emblem, seal;
    public Material impactTemplate, wipeTemplate, trailTemplate;
    public Renderer[] magmaFloor;
    public GameObject fireballPrefab;

    const float GrabHoldDurationSeconds = 2.30f;
    const float GrabLiftDuration = .24f;
    const float GrabThrowRiseDuration = .50f;
    const float GrabAirHangDuration = 1.05f;
    const float GrabLandingDuration = .35f;
    const float GrabThrowEndTime = GrabHoldDurationSeconds + GrabThrowRiseDuration;
    const float GrabAirEndTime = GrabThrowEndTime + GrabAirHangDuration;
    const float GrabTotalDuration = GrabAirEndTime + GrabLandingDuration;
    const float GrabFirstShotTime = GrabThrowEndTime + .05f;
    const float GrabShotInterval = .30f;
    const float GrabRecoilDurationSeconds = .28f;
    const float GrabRecoilAttackSeconds = .045f;

    public Moment ActiveMoment { get; private set; }
    public float Elapsed { get; private set; }
    public float LetterboxAmount { get; private set; }
    public float ImpactAlpha => impact ? impact.color.a : 0;
    public bool HandlesPhaseBanner => isActiveAndEnabled && Allowed;
    public bool FinisherPlaying => ActiveMoment == Moment.Finisher;
    public bool GrabPlaying => ActiveMoment == Moment.Grab;
    public float GrabElapsed => GrabPlaying ? Elapsed : 0;
    public float GrabHoldDuration => GrabHoldDurationSeconds;
    internal float GrabFrameDelta => Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
    public int GrabShotsFired { get; private set; }
    public int GrabHitsLanded { get; private set; }
    public int GrabRecoilCount { get; private set; }
    public bool GrabRecoilActive => GrabPlaying && GrabRecoilCount > 0 &&
        Elapsed >= grabRecoilStartElapsed && Elapsed - grabRecoilStartElapsed < GrabRecoilDurationSeconds;
    public float GrabRecoilAmount { get; private set; }
    public float GrabVictimStruggleAmount { get; private set; }
    public float GrabVictimStruggleBoneAngle { get; private set; }
    public float GrabBossRecoilBoneAngle { get; private set; }
    public bool Escalated { get; private set; }
    public bool RunInTests { get; set; }
    public TrailRenderer[] EyeTrails { get; private set; }
    public static bool BlocksPause => active && active.ActiveMoment != Moment.None && active.ActiveMoment != Moment.StructureBreak;
    static BossCinematicDirector active;

    bool suppressForCombatTests;
    bool Allowed => !suppressForCombatTests && (RunInTests || Array.IndexOf(Environment.GetCommandLineArgs(), "-runTests") < 0);

    public void BypassForCombatTests()
    {
        suppressForCombatTests = true;
        if (!GrabPlaying) SkipActiveCinematic();
    }
    Canvas canvas;
    RectTransform upperBar, lowerBar;
    Image impact, inkFade, emblemImage, breakBacking;
    TMP_Text heading, subtitle, stamp;
    Material impactMaterial, wipeMaterial, trailMaterial;
    Light magmaLight;
    float oldScale = 1, oldHud = 1;
    bool detonated, entrancePlayed, ownsState;
    bool priorFog;
    Color priorFogColor, priorAmbient;
    float priorFogDensity;
    MaterialPropertyBlock floorBlock;
    Color[] floorEmission;
    Material[] originalFloorMaterials, hotFloorMaterials;
    Vector3 shotForward;
    GameObject awakeningAura;
    Vector3 collapseLocalPosition;
    readonly List<FootContact> footContacts = new();
    readonly List<ContactSkin> contactSkins = new();
    readonly List<BossGrabFireball> grabFireballs = new();
    PlayerHealth grabHealth;
    CharacterController grabBody;
    Animator grabVictimAnimator;
    AnimatorUpdateMode priorBossUpdateMode, priorVictimUpdateMode;
    bool priorBossRootMotion, priorGrabBodyEnabled;
    float priorBossAnimatorSpeed;
    Vector3 grabStartPosition, grabHoldPosition, grabApex, grabLanding;
    float grabFloorY, grabRootHeight;
    float grabImpactUntil;
    float grabSideSign = 1f;
    bool grabThrowStarted;
    float grabRecoilStartElapsed = -10f;
    bool grabRecoilUseLeftArm;
    RaycastHit[] cameraHits = new RaycastHit[32];
    Renderer[] decorativeCameraPillars;

    sealed class ContactSkin
    {
        readonly Transform[] bones;
        readonly Matrix4x4[] bindposes;
        readonly Matrix4x4[] matrices;

        public ContactSkin(SkinnedMeshRenderer renderer)
        {
            bones = renderer.bones;
            bindposes = renderer.sharedMesh.bindposes;
            matrices = new Matrix4x4[bones.Length];
            Refresh();
        }

        public void Refresh()
        {
            for (int i = 0; i < matrices.Length; i++)
                matrices[i] = bones[i].localToWorldMatrix * bindposes[i];
        }

        public Vector3 BindPoint(Vector3 world, BoneWeight weight)
        {
            var blended = new Matrix4x4();
            for (int i = 0; i < 16; i++)
                blended[i] = matrices[weight.boneIndex0][i] * weight.weight0 +
                    matrices[weight.boneIndex1][i] * weight.weight1 +
                    matrices[weight.boneIndex2][i] * weight.weight2 +
                    matrices[weight.boneIndex3][i] * weight.weight3;
            return blended.inverse.MultiplyPoint3x4(world);
        }

        public Vector3 WorldPoint(Vector3 point, BoneWeight weight)
        {
            return matrices[weight.boneIndex0].MultiplyPoint3x4(point) * weight.weight0 +
                matrices[weight.boneIndex1].MultiplyPoint3x4(point) * weight.weight1 +
                matrices[weight.boneIndex2].MultiplyPoint3x4(point) * weight.weight2 +
                matrices[weight.boneIndex3].MultiplyPoint3x4(point) * weight.weight3;
        }
    }

    readonly struct FootContact
    {
        public readonly ContactSkin skin;
        public readonly BoneWeight weight;
        public readonly Vector3 bindPoint;
        public FootContact(ContactSkin skin, BoneWeight weight, Vector3 bindPoint)
        {
            this.skin = skin;
            this.weight = weight;
            this.bindPoint = bindPoint;
        }
    }

    bool CanSkipSpace => ActiveMoment != Moment.None && ActiveMoment != Moment.StructureBreak && ActiveMoment != Moment.Grab &&
        (ActiveMoment == Moment.Finisher || Elapsed >= .35f);
    bool CanSkipEscape => ActiveMoment != Moment.None && ActiveMoment != Moment.StructureBreak && ActiveMoment != Moment.Grab;
    bool subscribed, skipRequested;

    void OnEnable()
    {
        InputSystem.onEvent += ReadSkip;
        if (!boss) return;
        boss.OnEntranceBeat += EntranceBeat;
        boss.OnPhaseTwoAwakeningStart += BeginAwakening;
        boss.OnPhaseTwoDetonate += Detonate;
        boss.OnStructureBreak += BeginBreak;
        boss.OnBossDefeatedImpact += BeginFinisher;
        subscribed = true;
    }

    void ReadSkip(InputEventPtr input, InputDevice device)
    {
        if (ActiveMoment == Moment.None || device is not Keyboard keyboard) return;
        if (!input.IsA<StateEvent>() && !input.IsA<DeltaStateEvent>()) return;
        if (CanSkipSpace && !keyboard.spaceKey.isPressed && keyboard.spaceKey.ReadValueFromEvent(input, out float space) && space >= .5f ||
            CanSkipEscape && !keyboard.escapeKey.isPressed && keyboard.escapeKey.ReadValueFromEvent(input, out float escape) && escape >= .5f)
            skipRequested = true;
    }

    void Start()
    {
        EnsurePresentation();
        if (Allowed) PlayEntrance();
    }

    void EnsurePresentation()
    {
        if (canvas) return;
        priorFog = RenderSettings.fog;
        priorFogColor = RenderSettings.fogColor;
        priorFogDensity = RenderSettings.fogDensity;
        priorAmbient = RenderSettings.ambientLight;
        floorBlock = new MaterialPropertyBlock();
        floorEmission = new Color[magmaFloor.Length];
        originalFloorMaterials = new Material[magmaFloor.Length];
        hotFloorMaterials = new Material[magmaFloor.Length];
        for (int i = 0; i < magmaFloor.Length; i++)
        {
            originalFloorMaterials[i] = magmaFloor[i].sharedMaterial;
            floorEmission[i] = originalFloorMaterials[i].GetColor("_EmissionColor");
        }

        canvas = new GameObject("Boss Cinematic Presentation", typeof(RectTransform)).AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = .5f;
        upperBar = Box("Upper letterbox", new Vector2(0, 1), Vector2.one).rectTransform;
        lowerBar = Box("Lower letterbox", Vector2.zero, new Vector2(1, 0)).rectTransform;
        upperBar.pivot = new Vector2(.5f, 1);
        lowerBar.pivot = new Vector2(.5f, 0);
        impact = Box("Sumi-e impact", Vector2.zero, Vector2.one);
        impactMaterial = new Material(impactTemplate);
        impact.material = impactMaterial;
        inkFade = Box("Ink opening", Vector2.zero, Vector2.one);
        wipeMaterial = new Material(wipeTemplate);
        inkFade.material = wipeMaterial;
        emblemImage = Box("Vermilion emblem", new Vector2(.5f, .5f), new Vector2(.5f, .5f));
        emblemImage.rectTransform.sizeDelta = new Vector2(92, 92);
        emblemImage.rectTransform.anchoredPosition = new Vector2(0, 60);
        emblemImage.sprite = emblem;
        emblemImage.preserveAspect = true;
        emblemImage.color = new Color32(224, 58, 36, 255);
        breakBacking = Box("Break caption backing", new Vector2(.5f, .5f), new Vector2(.5f, .5f));
        breakBacking.rectTransform.sizeDelta = new Vector2(340, 64);
        breakBacking.rectTransform.anchoredPosition = new Vector2(0, 205);
        heading = Text("Cinematic title", 48, new Vector2(0, -20), 950, 74);
        subtitle = Text("Cinematic subtitle", 23, new Vector2(0, -72), 1000, 45);
        stamp = Text("Vermilion seal", 48, Vector2.zero, 550, 150);
        stamp.color = new Color32(224, 58, 36, 255);
        var lightObject = new GameObject("Cinematic magma light");
        lightObject.transform.SetParent(boss.transform, false);
        magmaLight = lightObject.AddComponent<Light>();
        magmaLight.type = LightType.Point;
        magmaLight.range = 4.5f;
        magmaLight.color = new Color32(229, 110, 38, 255);
        magmaLight.enabled = false;
        HidePresentation();
    }

    Image Box(string name, Vector2 min, Vector2 max)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var image = go.AddComponent<Image>();
        image.color = new Color32(11, 11, 14, 255);
        image.raycastTarget = false;
        return image;
    }

    TMP_Text Text(string name, float size, Vector2 position, float width, float height)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.anchoredPosition = position; rect.sizeDelta = new Vector2(width, height);
        var text = go.AddComponent<TextMeshProUGUI>();
        text.font = displayFont;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color32(229, 169, 60, 255);
        text.raycastTarget = false;
        return text;
    }

    public void PlayEntrance()
    {
        if (!Allowed || entrancePlayed) return;
        entrancePlayed = true;
        Begin(Moment.Entrance);
        boss.PlayEntranceBeat();
    }

    void BeginAwakening()
    {
        if (!Allowed) return;
        Begin(Moment.Awakening);
        detonated = false;
        var aura = boss.transform.Find("VFX_Boss_Phase2Aura(Clone)");
        awakeningAura = aura ? aura.gameObject : null;
        if (awakeningAura) awakeningAura.SetActive(false);
        Time.timeScale = .25f;
    }

    void BeginBreak()
    {
        if (!Allowed || ActiveMoment == Moment.Finisher) return;
        Begin(Moment.StructureBreak);
        Time.timeScale = 0;
        followCamera.AddFovPunch(-7, .24f);
        followCamera.AddImpactShake(.13f, .22f);
    }

    void BeginFinisher()
    {
        if (!Allowed) return;
        Begin(Moment.Finisher);
        collapseLocalPosition = boss.animator.transform.localPosition;
        SampleFootContacts();
        Time.timeScale = .22f;
        boss.effects.Clear();
        if (boss.effects.burstEmbers)
        {
            boss.effects.burstEmbers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            boss.effects.burstEmbers.Emit(16);
        }
        followCamera.AddImpactShake(.15f, .18f);
    }

    void SampleFootContacts()
    {
        footContacts.Clear();
        contactSkins.Clear();
        var left = boss.animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        var right = boss.animator.GetBoneTransform(HumanBodyBones.RightFoot);
        if (!left || !right) return;

        var vertices = new List<Vector3>();
        var sample = new Mesh();
        try
        {
            float ankleHeight = Mathf.Max(left.position.y, right.position.y);
            foreach (var renderer in boss.animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                // One bake recovers the boot points even when the imported mesh is not CPU-readable.
                // Preserve their real skin weights so ankle and calf bending remain accurate.
                renderer.BakeMesh(sample, true);
                sample.GetVertices(vertices);
                var weights = renderer.sharedMesh.boneWeights;
                int influenceCount = renderer.quality == SkinQuality.Auto ? (int)QualitySettings.skinWeights : (int)renderer.quality;
                var skin = new ContactSkin(renderer);
                contactSkins.Add(skin);
                for (int i = 0; i < vertices.Count; i++)
                {
                    var world = renderer.transform.TransformPoint(vertices[i]);
                    if (world.y > ankleHeight + .25f) continue;
                    float distance = Mathf.Min((world - left.position).sqrMagnitude, (world - right.position).sqrMagnitude);
                    if (distance > .45f * .45f) continue;
                    var weight = weights[i];
                    if (influenceCount < 4) { weight.weight2 = 0; weight.weight3 = 0; }
                    if (influenceCount < 2) weight.weight1 = 0;
                    float sum = weight.weight0 + weight.weight1 + weight.weight2 + weight.weight3;
                    if (sum <= .00001f) continue;
                    weight.weight0 /= sum; weight.weight1 /= sum; weight.weight2 /= sum; weight.weight3 /= sum;
                    var bindPoint = skin.BindPoint(world, weight);
                    if (Vector3.Distance(skin.WorldPoint(bindPoint, weight), world) > .002f) continue;
                    footContacts.Add(new FootContact(skin, weight, bindPoint));
                }
            }
        }
        finally { Destroy(sample); }
    }

    void Begin(Moment moment)
    {
        EnsurePresentation();
        if (ownsState) Finish(false);
        active = this;
        oldScale = Time.timeScale;
        oldHud = combatHUD ? combatHUD.alpha : 1;
        ownsState = true;
        Elapsed = 0;
        ActiveMoment = moment;
        shotForward = boss.transform.forward;
        if (moment != Moment.StructureBreak)
        {
            boss.SetCinematicPause(true);
            if (moment != Moment.Grab) player.SetCinematicLock(true);
        }
        HidePresentation();
    }

    /// <summary>The grab owns real combat damage, so cinematic/test bypasses must not skip it.</summary>
    public bool PlayGrabSequence()
    {
        if (!isActiveAndEnabled || !boss || !player || GrabPlaying || boss.State == LavaBossController.Mode.Dead) return false;
        var health = player.GetComponent<PlayerHealth>();
        if (health && health.IsDead) return false;

        Begin(Moment.Grab);
        GrabShotsFired = GrabHitsLanded = GrabRecoilCount = 0;
        GrabRecoilAmount = 0f;
        GrabVictimStruggleAmount = 0f;
        GrabVictimStruggleBoneAngle = 0f;
        GrabBossRecoilBoneAngle = 0f;
        grabRecoilStartElapsed = -10f;
        grabRecoilUseLeftArm = false;
        grabThrowStarted = false;
        grabImpactUntil = 0;
        grabHealth = health;
        grabBody = player.GetComponent<CharacterController>();
        priorGrabBodyEnabled = grabBody && grabBody.enabled;
        grabStartPosition = player.transform.position;
        grabFloorY = ArenaFloorY(grabStartPosition);
        // The MC pivot is around the capsule centre, not at the soles. Keep that standing offset.
        float capsuleOffset = grabBody ? (grabBody.height * .5f - grabBody.center.y) * Mathf.Abs(player.transform.lossyScale.y) : .95f;
        grabRootHeight = Mathf.Max(.015f, capsuleOffset + .015f);
        float currentOffset = grabStartPosition.y - grabFloorY;
        if (Mathf.Abs(currentOffset - capsuleOffset) < .2f) grabRootHeight = Mathf.Max(.015f, currentOffset);

        grabHoldPosition = boss.transform.position + shotForward * .88f + Vector3.up * (.35f + grabRootHeight);
        grabHoldPosition.x = Mathf.Clamp(grabHoldPosition.x, -10.2f, 10.2f);
        grabHoldPosition.z = Mathf.Clamp(grabHoldPosition.z, -10.2f, 10.2f);
        grabLanding = boss.transform.position + shotForward * 4.2f;
        grabLanding.x = Mathf.Clamp(grabLanding.x, -10.2f, 10.2f);
        grabLanding.z = Mathf.Clamp(grabLanding.z, -10.2f, 10.2f);
        grabLanding.y = ArenaFloorY(grabLanding) + grabRootHeight;
        grabApex = Vector3.Lerp(grabHoldPosition, grabLanding, .65f);
        grabApex.y = grabFloorY + grabRootHeight + 3.8f;
        var side = Vector3.Cross(Vector3.up, shotForward);
        // Pick once for the whole sequence, considering both its close and wide shots.
        float positiveClearance = GrabSideClearance(side);
        float negativeClearance = GrabSideClearance(-side);
        grabSideSign = negativeClearance > positiveClearance ? -1f : 1f;

        player.SetGrabbedState(true);
        if (grabBody) grabBody.enabled = false;
        grabVictimAnimator = player.GrabAnimator;
        if (grabVictimAnimator)
        {
            priorVictimUpdateMode = grabVictimAnimator.updateMode;
            grabVictimAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
        }
        if (boss.animator)
        {
            priorBossUpdateMode = boss.animator.updateMode;
            priorBossAnimatorSpeed = boss.animator.speed;
            priorBossRootMotion = boss.animator.applyRootMotion;
            boss.animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            boss.animator.speed = 1;
            boss.animator.applyRootMotion = false;
        }
        PlayGrabBossPose("Grab_Idle_A");
        player.PlayGrabAnimation("Grab_Idle_B");
        if (grabHealth) grabHealth.OnDied += GrabVictimDied;
        Time.timeScale = oldScale > 0.05f ? oldScale : 1f;
        return true;
    }

    float ArenaFloorY(Vector3 point)
    {
        // Raycast hits on pillars must never become the landing floor.
        var ground = GameObject.Find("Ground");
        if (ground && ground.scene == gameObject.scene)
        {
            var collider = ground.GetComponent<Collider>();
            if (collider) return collider.bounds.max.y;
        }
        foreach (var hit in Physics.RaycastAll(point + Vector3.up * 20, Vector3.down, 50, ~0, QueryTriggerInteraction.Ignore))
            if (hit.collider.gameObject.scene == gameObject.scene && hit.collider.name == "Ground") return hit.point.y;
        return boss ? boss.transform.position.y : grabFloorY;
    }

    void PlayGrabBossPose(string state, float fade = .045f)
    {
        if (!boss || !boss.animator) return;
        int hash = Animator.StringToHash(state);
        if (boss.animator.HasState(0, hash)) boss.animator.CrossFadeInFixedTime(hash, fade, 0, 0);
    }

    void LoopGrabHoldAnimations(float t)
    {
        if (t >= GrabHoldDurationSeconds - .10f) return;
        if (boss && boss.animator && !boss.animator.IsInTransition(0))
        {
            var info = boss.animator.GetCurrentAnimatorStateInfo(0);
            if (info.IsName("Grab_Idle_A") && info.normalizedTime >= .90f)
                PlayGrabBossPose("Grab_Idle_A", .08f);
        }
        if (grabVictimAnimator && !grabVictimAnimator.IsInTransition(0))
        {
            var info = grabVictimAnimator.GetCurrentAnimatorStateInfo(0);
            if (info.IsName("Grab_Idle_B") && info.normalizedTime >= .90f)
                player.PlayGrabAnimation("Grab_Idle_B");
        }
    }

    void ApplyGrabVictimStruggle(float t)
    {
        float rampIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - .14f) / .22f));
        float rampOut = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((GrabHoldDurationSeconds - t) / .18f));
        float envelope = rampIn * rampOut;
        GrabVictimStruggleAmount = envelope;
        if (envelope <= .001f || !grabVictimAnimator || !grabVictimAnimator.isHuman || !player)
        {
            GrabVictimStruggleBoneAngle = 0f;
            return;
        }

        float urgency = Mathf.Lerp(.85f, 1.18f, Mathf.Clamp01(t / GrabHoldDurationSeconds));
        Vector3 right = player.transform.right;
        Vector3 forward = player.transform.forward;
        Vector3 up = player.transform.up;

        float phaseA = t * 23.5f;
        float phaseB = t * 37.0f;
        float leftWave = Mathf.Sin(phaseA) * .78f + Mathf.Sin(phaseB + .9f) * .22f;
        float rightWave = Mathf.Sin(phaseA + Mathf.PI + .25f) * .78f + Mathf.Sin(phaseB + 3.4f) * .22f;

        var spine = grabVictimAnimator.GetBoneTransform(HumanBodyBones.Spine);
        if (spine)
        {
            float yaw = Mathf.Sin(phaseA * .5f) * 5.5f * envelope * urgency;
            float roll = Mathf.Cos(phaseA * .5f + .4f) * 3.5f * envelope;
            spine.rotation = Quaternion.AngleAxis(yaw, up) * Quaternion.AngleAxis(roll, forward) * spine.rotation;
        }
        var chest = grabVictimAnimator.GetBoneTransform(HumanBodyBones.Chest);
        if (chest)
        {
            float yaw = Mathf.Sin(phaseA * .5f + .6f) * 4.5f * envelope * urgency;
            chest.rotation = Quaternion.AngleAxis(yaw, up) * chest.rotation;
        }

        float angleSum = 0f;
        int legBonesApplied = 0;

        var leftUpperLeg = grabVictimAnimator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        if (leftUpperLeg)
        {
            float pitch = (-8f - leftWave * 24f) * envelope * urgency;
            float roll = (5f + Mathf.Sin(phaseA + 1.1f) * 6.5f) * envelope;
            leftUpperLeg.rotation = Quaternion.AngleAxis(pitch, right) * Quaternion.AngleAxis(roll, forward) * leftUpperLeg.rotation;
            angleSum += Mathf.Abs(pitch);
            legBonesApplied++;
        }

        var rightUpperLeg = grabVictimAnimator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        if (rightUpperLeg)
        {
            float pitch = (-8f - rightWave * 24f) * envelope * urgency;
            float roll = (-5f + Mathf.Sin(phaseA + 4.0f) * 6.5f) * envelope;
            rightUpperLeg.rotation = Quaternion.AngleAxis(pitch, right) * Quaternion.AngleAxis(roll, forward) * rightUpperLeg.rotation;
            angleSum += Mathf.Abs(pitch);
            legBonesApplied++;
        }

        var leftLowerLeg = grabVictimAnimator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        if (leftLowerLeg)
        {
            float kneeWave = .5f + .5f * Mathf.Sin(phaseA - .85f);
            float bend = (14f + kneeWave * 34f) * envelope * urgency;
            leftLowerLeg.rotation = Quaternion.AngleAxis(bend, right) * leftLowerLeg.rotation;
            angleSum += Mathf.Abs(bend);
            legBonesApplied++;
        }

        var rightLowerLeg = grabVictimAnimator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        if (rightLowerLeg)
        {
            float kneeWave = .5f + .5f * Mathf.Sin(phaseA + Mathf.PI - .60f);
            float bend = (14f + kneeWave * 34f) * envelope * urgency;
            rightLowerLeg.rotation = Quaternion.AngleAxis(bend, right) * rightLowerLeg.rotation;
            angleSum += Mathf.Abs(bend);
            legBonesApplied++;
        }

        var leftFoot = grabVictimAnimator.GetBoneTransform(HumanBodyBones.LeftFoot);
        if (leftFoot)
        {
            float pitch = Mathf.Sin(phaseA - 1.4f) * 14f * envelope;
            float roll = Mathf.Cos(phaseB) * 6f * envelope;
            leftFoot.rotation = Quaternion.AngleAxis(pitch, right) * Quaternion.AngleAxis(roll, forward) * leftFoot.rotation;
        }

        var rightFoot = grabVictimAnimator.GetBoneTransform(HumanBodyBones.RightFoot);
        if (rightFoot)
        {
            float pitch = Mathf.Sin(phaseA + Mathf.PI - 1.2f) * 14f * envelope;
            float roll = Mathf.Cos(phaseB + 2.1f) * 6f * envelope;
            rightFoot.rotation = Quaternion.AngleAxis(pitch, right) * Quaternion.AngleAxis(roll, forward) * rightFoot.rotation;
        }

        GrabVictimStruggleBoneAngle = legBonesApplied > 0 ? angleSum / legBonesApplied : 0f;
    }

    float ApplyGrabBossRecoil(float t)
    {
        if (!GrabRecoilActive)
        {
            GrabRecoilAmount = 0f;
            GrabBossRecoilBoneAngle = 0f;
            return 0f;
        }

        float age = t - grabRecoilStartElapsed;
        float impulse;
        if (age < GrabRecoilAttackSeconds)
        {
            float u = Mathf.Clamp01(age / GrabRecoilAttackSeconds);
            impulse = Mathf.Lerp(.35f, 1f, 1f - (1f - u) * (1f - u));
        }
        else
        {
            float s = Mathf.Clamp01((age - GrabRecoilAttackSeconds) / (GrabRecoilDurationSeconds - GrabRecoilAttackSeconds));
            impulse = Mathf.Exp(-4.2f * s) * Mathf.Cos(s * Mathf.PI * 1.35f) * (1f - s * s * s);
        }

        GrabRecoilAmount = impulse;
        float maxAngle = 0f;
        if (boss && boss.animator && boss.animator.isHuman)
        {
            Vector3 bossRight = boss.transform.right;
            Vector3 bossUp = boss.transform.up;
            float armSign = grabRecoilUseLeftArm ? -1f : 1f;

            var spine = boss.animator.GetBoneTransform(HumanBodyBones.Spine);
            if (spine)
            {
                float pitch = -8.5f * impulse;
                float yaw = 6.5f * armSign * impulse;
                spine.rotation = Quaternion.AngleAxis(yaw, bossUp) * Quaternion.AngleAxis(pitch, bossRight) * spine.rotation;
                maxAngle = Mathf.Max(maxAngle, Mathf.Abs(pitch));
            }

            var upperChest = boss.animator.GetBoneTransform(HumanBodyBones.UpperChest);
            if (!upperChest) upperChest = boss.animator.GetBoneTransform(HumanBodyBones.Chest);
            if (upperChest)
            {
                float pitch = -11.5f * impulse;
                float yaw = 10f * armSign * impulse;
                upperChest.rotation = Quaternion.AngleAxis(yaw, bossUp) * Quaternion.AngleAxis(pitch, bossRight) * upperChest.rotation;
                maxAngle = Mathf.Max(maxAngle, Mathf.Abs(pitch));
            }

            var castUpper = boss.animator.GetBoneTransform(grabRecoilUseLeftArm ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            if (castUpper)
            {
                float pitch = -26f * impulse;
                float yaw = 16f * armSign * impulse;
                castUpper.rotation = Quaternion.AngleAxis(yaw, bossUp) * Quaternion.AngleAxis(pitch, bossRight) * castUpper.rotation;
                maxAngle = Mathf.Max(maxAngle, Mathf.Abs(pitch));
            }

            var castLower = boss.animator.GetBoneTransform(grabRecoilUseLeftArm ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            if (castLower)
            {
                float pitch = -22f * impulse;
                float yaw = 10f * armSign * impulse;
                castLower.rotation = Quaternion.AngleAxis(yaw, bossUp) * Quaternion.AngleAxis(pitch, bossRight) * castLower.rotation;
                maxAngle = Mathf.Max(maxAngle, Mathf.Abs(pitch));
            }

            var braceUpper = boss.animator.GetBoneTransform(grabRecoilUseLeftArm ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
            if (braceUpper)
            {
                float pitch = -6f * impulse;
                braceUpper.rotation = Quaternion.AngleAxis(pitch, bossRight) * braceUpper.rotation;
            }
        }

        GrabBossRecoilBoneAngle = maxAngle;
        return impulse;
    }

    void Grab(float t)
    {
        if (!boss || !player || boss.State == LavaBossController.Mode.Dead || !boss.isActiveAndEnabled ||
            !player.isActiveAndEnabled || grabHealth && grabHealth.IsDead)
        {
            Finish(false);
            return;
        }
        Bars(Mathf.Min(t / .15f, (GrabTotalDuration - t) / .3f) * .8f);
        player.transform.rotation = Quaternion.LookRotation(-shotForward, Vector3.up);
        var side = Vector3.Cross(Vector3.up, shotForward) * grabSideSign;
        if (t < GrabHoldDurationSeconds)
        {
            float lift = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / GrabLiftDuration));
            float chokeSway = lift * .018f * Mathf.Sin(t * 4.2f);
            player.transform.position = Vector3.Lerp(grabStartPosition, grabHoldPosition, lift) + Vector3.up * chokeSway;
            LoopGrabHoldAnimations(t);
            ApplyGrabVictimStruggle(t);
        }
        else
        {
            GrabVictimStruggleAmount = 0f;
            GrabVictimStruggleBoneAngle = 0f;
            if (!grabThrowStarted)
            {
                grabThrowStarted = true;
                PlayGrabBossPose("Grab_Throw_A");
                player.PlayGrabAnimation("Grab_Throw_B");
            }
            if (t < GrabThrowEndTime)
            {
                float u = Mathf.Clamp01((t - GrabHoldDurationSeconds) / GrabThrowRiseDuration);
                // Rising half of a parabola: fast release, slowing naturally at the apex.
                var position = Vector3.Lerp(grabHoldPosition, grabApex, u);
                position.y = Mathf.Lerp(grabHoldPosition.y, grabApex.y, 1 - (1 - u) * (1 - u));
                player.transform.position = position;
            }
            else if (t < GrabAirEndTime)
            {
                player.transform.position = grabApex + Vector3.up * (.04f * Mathf.Sin((t - GrabThrowEndTime) * 6));
            }
            else
            {
                float u = Mathf.Clamp01((t - GrabAirEndTime) / GrabLandingDuration);
                player.transform.position = Vector3.Lerp(grabApex, grabLanding, u * u);
            }
        }
        Time.timeScale = t >= GrabThrowEndTime && t < GrabAirEndTime ? .45f : oldScale;
        while (GrabShotsFired < 3 && t >= GrabFirstShotTime + GrabShotsFired * GrabShotInterval) LaunchGrabFireball();
        float bossRecoil = ApplyGrabBossRecoil(t);

        if (followCamera)
        {
            float holdPush = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / GrabHoldDurationSeconds));
            float wide = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - GrabHoldDurationSeconds) / GrabThrowRiseDuration));
            var cameraPosition = GrabCameraPosition(holdPush, wide, side);
            // ThirdPersonCamera deliberately bypasses its normal shake while overridden.
            // Keep the three contact beats and launch micro-kicks visible in this owned camera too.
            float shake = Mathf.Clamp01((grabImpactUntil - Time.unscaledTime) / .12f) * .065f;
            cameraPosition += (side * Mathf.Sin(Time.unscaledTime * 105) + Vector3.up * Mathf.Sin(Time.unscaledTime * 83)) * shake;
            float recoilKick = Mathf.Max(0f, bossRecoil);
            if (recoilKick > .001f)
            {
                float armSign = grabRecoilUseLeftArm ? -1f : 1f;
                cameraPosition += (-shotForward * .14f + Vector3.up * .055f + side * (.045f * armSign)) * recoilKick;
            }
            var focus = GrabCameraFocus(player.transform.position, holdPush, wide);
            float fov = Mathf.Lerp(Mathf.Lerp(49f, 43f, holdPush), 57f, wide) + 1.6f * recoilKick;
            Frame(cameraPosition, focus, fov);
        }
        if (t >= GrabTotalDuration) Finish(false);
    }

    Vector3 GrabCameraPosition(float holdPush, float wide, Vector3 side)
    {
        var holdStart = boss.transform.position + shotForward * 4.7f + side * 3.4f + Vector3.up * .70f;
        var holdClose = boss.transform.position + shotForward * 3.65f + side * 2.65f + Vector3.up * 1.02f;
        var widePos = boss.transform.position + shotForward * 7.4f + side * 4.8f + Vector3.up * 2.0f;
        return Vector3.Lerp(Vector3.Lerp(holdStart, holdClose, holdPush), widePos, wide);
    }

    Vector3 GrabCameraFocus(Vector3 victimPosition, float holdPush, float wide)
    {
        var holdStart = boss.transform.position + Vector3.up * 1.55f;
        var holdClose = boss.transform.position + shotForward * .30f + Vector3.up * 1.66f;
        var wideFocus = (boss.transform.position + victimPosition) * .5f + Vector3.up * .65f;
        return Vector3.Lerp(Vector3.Lerp(holdStart, holdClose, holdPush), wideFocus, wide);
    }

    float GrabSideClearance(Vector3 side)
    {
        float holdStart = CameraClearanceFraction(GrabCameraFocus(grabHoldPosition, 0, 0), GrabCameraPosition(0, 0, side));
        float holdClose = CameraClearanceFraction(GrabCameraFocus(grabHoldPosition, 1, 0), GrabCameraPosition(1, 0, side));
        float wide = CameraClearanceFraction(GrabCameraFocus(grabApex, 1, 1), GrabCameraPosition(1, 1, side));
        // Normalizing prevents the longer wide shot from masking a blocked close shot.
        return Mathf.Min(holdStart, Mathf.Min(holdClose, wide));
    }

    internal Vector3 GrabVictimChest
    {
        get
        {
            if (grabVictimAnimator && grabVictimAnimator.isHuman)
            {
                var chest = grabVictimAnimator.GetBoneTransform(HumanBodyBones.Chest);
                if (chest) return chest.position;
            }
            return player ? player.transform.position + Vector3.up * .45f : grabApex;
        }
    }

    void LaunchGrabFireball()
    {
        PlayGrabBossPose("super blast");
        bool useLeftArm = (GrabShotsFired % 2) == 1;
        Vector3 origin = boss.transform.position + shotForward * .65f + Vector3.up * 1.6f;
        if (boss.animator && boss.animator.isHuman)
        {
            var hand = boss.animator.GetBoneTransform(useLeftArm ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (!hand) hand = boss.animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand) origin = hand.position;
        }
        var instance = fireballPrefab ? Instantiate(fireballPrefab, origin, Quaternion.identity) : new GameObject("Grab magma fireball");
        instance.transform.position = origin;
        var projectile = instance.GetComponent<BossGrabFireball>();
        if (!projectile) projectile = instance.AddComponent<BossGrabFireball>();
        projectile.Launch(this, 18);
        grabFireballs.Add(projectile);
        GrabShotsFired++;
        grabRecoilStartElapsed = Elapsed;
        grabRecoilUseLeftArm = useLeftArm;
        GrabRecoilCount++;
    }

    internal void GrabFireballImpact(BossGrabFireball projectile)
    {
        if (!GrabPlaying || !player || !grabFireballs.Remove(projectile)) return;
        GrabHitsLanded++;
        grabImpactUntil = Time.unscaledTime + .12f;
        if (boss && boss.hitEffect)
        {
            var burst = Instantiate(boss.hitEffect, GrabVictimChest, Quaternion.identity);
            burst.transform.localScale *= .65f;
            Destroy(burst, .8f);
        }
        if (followCamera) followCamera.AddImpactShake(.11f, .13f);
        if (boss) boss.GetComponent<BossAudioController>()?.PlayGrabFireballImpact();
        player.ReceiveGrabFireball(12);
        if (grabHealth && grabHealth.IsDead && GrabPlaying) Finish(false);
    }

    void GrabVictimDied() => Finish(false);

    void ReleaseGrab()
    {
        if (grabHealth) grabHealth.OnDied -= GrabVictimDied;
        foreach (var projectile in grabFireballs) if (projectile) projectile.Cancel();
        grabFireballs.Clear();
        if (player)
        {
            // Cancel, defeat and scene unload all put the capsule safely on the arena floor.
            var landing = player.transform.position;
            landing.x = Mathf.Clamp(landing.x, -10.2f, 10.2f);
            landing.z = Mathf.Clamp(landing.z, -10.2f, 10.2f);
            // This flat arena floor was sampled when the grab began. Scene unload
            // can deactivate Ground before OnDisable, so cleanup must not search it.
            landing.y = grabFloorY + grabRootHeight;
            if (grabBody) grabBody.enabled = false;
            player.transform.position = landing;
            if (grabVictimAnimator) grabVictimAnimator.updateMode = priorVictimUpdateMode;
            player.SetGrabbedState(false);
            if (grabBody) grabBody.enabled = priorGrabBodyEnabled;
        }
        if (boss)
        {
            if (boss.animator)
            {
                boss.animator.updateMode = priorBossUpdateMode;
                boss.animator.speed = priorBossAnimatorSpeed;
                boss.animator.applyRootMotion = priorBossRootMotion;
            }
            boss.EndGrab(.75f);
        }
        GrabRecoilAmount = 0f;
        GrabVictimStruggleAmount = 0f;
        GrabVictimStruggleBoneAngle = 0f;
        GrabBossRecoilBoneAngle = 0f;
        grabRecoilStartElapsed = -10f;
        grabRecoilUseLeftArm = false;
        grabHealth = null;
        grabBody = null;
        grabVictimAnimator = null;
    }

    void EntranceBeat()
    {
        if (!Allowed) return;
        if (boss.embers) boss.embers.Emit(18);
        boss.effects.Burst(1.7f, 12);
    }

    void Update()
    {
        if (ActiveMoment == Moment.None || ActiveMoment == Moment.StructureBreak && PauseMenuController.IsPaused) return;
        if (skipRequested || Keyboard.current != null &&
            (CanSkipSpace && Keyboard.current.spaceKey.wasPressedThisFrame ||
             CanSkipEscape && Keyboard.current.escapeKey.wasPressedThisFrame))
        {
            SkipActiveCinematic();
            return;
        }
        // Preserve short beats across a loading or screenshot stall.
        Elapsed += GrabPlaying ? GrabFrameDelta : Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
    }

    void LateUpdate()
    {
        if (ActiveMoment == Moment.StructureBreak && PauseMenuController.IsPaused) return;
        float t = Elapsed;
        switch (ActiveMoment)
        {
            case Moment.Entrance: Entrance(t); break;
            case Moment.Awakening: Awakening(t); break;
            case Moment.StructureBreak: Break(t); break;
            case Moment.Finisher: Finisher(t); break;
            case Moment.Grab: Grab(t); break;
        }
    }

    Vector3 Head()
    {
        var head = boss.animator && boss.animator.isHuman ? boss.animator.GetBoneTransform(HumanBodyBones.Head) : null;
        return head ? head.position : boss.transform.position + Vector3.up * 1.85f;
    }

    void Frame(Vector3 position, Vector3 focus, float fov, float roll = 0)
    {
        var desiredDirection = focus - position;
        position = ResolveUnobstructedCamera(focus, position);
        var direction = focus - position;
        if (direction.sqrMagnitude < .000001f) direction = desiredDirection;
        var rotation = direction.sqrMagnitude > .000001f ? Quaternion.LookRotation(direction) : Quaternion.identity;
        followCamera.SetCinematicOverride(true, position, rotation, fov, roll);
    }

    Vector3 CameraAboveFloor(Vector3 position)
    {
        position.y = Mathf.Max(position.y, ArenaFloorY(position) + .45f);
        return position;
    }

    float CameraClearanceFraction(Vector3 focus, Vector3 desiredPos)
    {
        desiredPos = CameraAboveFloor(desiredPos);
        float distance = Vector3.Distance(focus, desiredPos);
        return distance < .05f ? 1f : CameraClearance(focus, desiredPos) / distance;
    }

    float CameraClearance(Vector3 focus, Vector3 desiredPos)
    {
        var delta = desiredPos - focus;
        float distance = delta.magnitude;
        if (distance < .05f) return distance;
        var direction = delta / distance;
        int count;
        // NonAlloc results are unordered and may omit the nearest hit when full.
        // Grow/recast only on saturation; subsequent frames reuse the larger buffer.
        while (true)
        {
            count = Physics.SphereCastNonAlloc(focus, .28f, direction, cameraHits, distance, ~0, QueryTriggerInteraction.Ignore);
            if (count < cameraHits.Length) break;
            Array.Resize(ref cameraHits, cameraHits.Length * 2);
        }
        float nearest = distance;
        for (int i = 0; i < count; i++)
        {
            var collider = cameraHits[i].collider;
            if (!collider || boss && collider.transform.IsChildOf(boss.transform) ||
                player && collider.transform.IsChildOf(player.transform)) continue;
            nearest = Mathf.Min(nearest, cameraHits[i].distance);
        }
        CacheDecorativeCameraPillars();
        var ray = new Ray(focus, direction);
        foreach (var pillar in decorativeCameraPillars)
        {
            if (!pillar || !pillar.enabled || !pillar.gameObject.activeInHierarchy) continue;
            // These six static perimeter columns are visual props without colliders.
            // Conservatively expand their bounds by the same camera sphere radius.
            var bounds = pillar.bounds;
            bounds.Expand(.56f);
            if (bounds.Contains(focus)) nearest = 0;
            else if (bounds.IntersectRay(ray, out float hitDistance)) nearest = Mathf.Min(nearest, hitDistance);
        }
        return nearest;
    }

    void CacheDecorativeCameraPillars()
    {
        if (decorativeCameraPillars != null) return;
        var sanctuary = GameObject.Find("KayKit Volcanic Sanctuary");
        var pillars = new List<Renderer>();
        if (sanctuary && sanctuary.scene == gameObject.scene)
            foreach (Transform child in sanctuary.transform)
                if (child.name.StartsWith("Pillar_", StringComparison.Ordinal) ||
                    child.name.StartsWith("Sanctuary decorated pillar ", StringComparison.Ordinal))
                    pillars.AddRange(child.GetComponentsInChildren<Renderer>(true));
        decorativeCameraPillars = pillars.ToArray();
    }

    Vector3 ResolveUnobstructedCamera(Vector3 focus, Vector3 desiredPos)
    {
        // Clamp before casting so lifting the camera cannot change a tested sightline.
        // Cinematic focus points are above this same flat arena floor.
        desiredPos = CameraAboveFloor(desiredPos);
        var delta = desiredPos - focus;
        float distance = delta.magnitude;
        if (distance < .05f) return desiredPos;
        float clearance = CameraClearance(focus, desiredPos);
        if (clearance < distance)
        {
            // Keep the .35m safety margin even when a close obstacle leaves less than
            // the preferred 1.65m framing distance. That minimum must not cross a wall.
            desiredPos = focus + delta / distance * Mathf.Max(0f, clearance - .35f);
        }
        return desiredPos;
    }

    void Bars(float amount)
    {
        LetterboxAmount = Mathf.Clamp01(amount);
        // Scene unload can destroy the presentation before the director releases its state.
        var size = new Vector2(0, 86.4f * LetterboxAmount);
        if (upperBar) upperBar.sizeDelta = size;
        if (lowerBar) lowerBar.sizeDelta = size;
        if (combatHUD) combatHUD.alpha = Mathf.Lerp(oldHud, 0, LetterboxAmount);
    }

    void Entrance(float t)
    {
        Bars(Mathf.Min(t / .25f, (2.5f - t) / .35f));
        float u = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 2.15f));
        var center = boss.transform.position;
        var side = Vector3.Cross(Vector3.up, shotForward);
        Frame(center + shotForward * Mathf.Lerp(5.4f, 3.4f, u) + side * Mathf.Lerp(1.9f, .6f, u) + Vector3.up * .65f,
            center + Vector3.up * 1.4f, 48);
        float fade = Mathf.Clamp01((.32f - t) / .32f);
        inkFade.color = new Color(1, 1, 1, fade);
        wipeMaterial.SetFloat("_WipeProgress", 1 - fade);
        bool title = t > .6f && t < 2.15f;
        heading.text = title ? LocalizationService.Get("cinematicBossName") : "";
        subtitle.text = title ? LocalizationService.Get("cinematicBossTitle") : "";
        heading.rectTransform.anchoredPosition = new Vector2(0, -125);
        subtitle.rectTransform.anchoredPosition = new Vector2(0, -170);
        emblemImage.enabled = title;
        emblemImage.rectTransform.anchoredPosition = new Vector2(-260, -125);
        if (t >= 2.5f) Finish(true);
    }

    void Awakening(float t)
    {
        Bars(Mathf.Min(t / .2f, (2.7f - t) / .35f));
        Time.timeScale = t < .3f ? .25f : 1;
        var head = Head() - Vector3.up * .50f;
        magmaLight.enabled = true;
        magmaLight.transform.position = head - Vector3.up * .6f + shotForward * .4f;
        magmaLight.intensity = t < 1.45f ? Mathf.Lerp(.6f, 1.6f, t / 1.45f) : 1.4f;
        boss.CinematicEmissionMultiplier = t < 1.45f ? .14f : .6f;
        if (t < 1.45f)
        {
            float angle = Mathf.Lerp(-12.5f, 12.5f, Mathf.Clamp01((t - .3f) / 1.15f));
            var direction = Quaternion.AngleAxis(angle, Vector3.up) * shotForward;
            Frame(head + direction * 2.45f - Vector3.up * .35f, head + Vector3.up * .12f, 34);
        }
        else
        {
            if (!detonated) boss.CompletePhaseTwoAwakening();
            float u = 1 - Mathf.Pow(1 - Mathf.Clamp01((t - 1.45f) / .9f), 3);
            var center = boss.transform.position;
            var side = Vector3.Cross(Vector3.up, shotForward);
            var playerBase = player.transform.position;
            playerBase.y = center.y;
            var middle = (center + playerBase) * .5f;
            var orbitEnd = Quaternion.AngleAxis(12.5f, Vector3.up) * shotForward;
            Frame(Vector3.Lerp(head + orbitEnd * 2.45f - Vector3.up * .35f,
                middle + shotForward * 2 + side * 7.4f + Vector3.up * 1.15f, u),
                Vector3.Lerp(head + Vector3.up * .12f, middle + Vector3.up * 1.05f, u), Mathf.Lerp(34, 64, u));
            heading.rectTransform.anchoredPosition = new Vector2(0, 225);
            heading.fontSize = 32;
            heading.text = LocalizationService.Get("bossPhase");
        }
        if (t >= 2.7f) Finish(true);
    }

    void Detonate()
    {
        if (!Allowed) return;
        detonated = true;
        if (awakeningAura) awakeningAura.SetActive(true);
        EscalateArena();
        if (boss.slamEffect)
            Destroy(Instantiate(boss.slamEffect, boss.transform.position + Vector3.up * .04f, Quaternion.identity), 3);
        if (boss.auraEffect && !boss.transform.Find("VFX_Boss_Phase2Aura(Clone)"))
            Instantiate(boss.auraEffect, boss.transform);
        followCamera.AddImpactShake(.14f, .3f);
    }

    void EscalateArena()
    {
        if (Escalated) return;
        Escalated = true;
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(.12f, .018f, .012f);
        RenderSettings.fogDensity = .012f;
        RenderSettings.ambientLight = Color.Lerp(priorAmbient, new Color(.27f, .055f, .035f), .22f);
        for (int i = 0; i < magmaFloor.Length; i++)
        {
            // A property block alone cannot enable URP's emission shader variant.
            hotFloorMaterials[i] = new Material(originalFloorMaterials[i]);
            hotFloorMaterials[i].EnableKeyword("_EMISSION");
            hotFloorMaterials[i].globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            magmaFloor[i].sharedMaterial = hotFloorMaterials[i];
            magmaFloor[i].GetPropertyBlock(floorBlock);
            floorBlock.SetColor("_EmissionColor", floorEmission[i] * 1.45f + new Color(.16f, .018f, .005f));
            magmaFloor[i].SetPropertyBlock(floorBlock);
        }
        var head = boss.animator.GetBoneTransform(HumanBodyBones.Head);
        var parent = head ? head : boss.transform;
        trailMaterial = new Material(trailTemplate);
        EyeTrails = new TrailRenderer[2];
        for (int i = 0; i < 2; i++)
        {
            var anchor = new GameObject("Phase II horn trail");
            anchor.transform.SetParent(parent, false);
            anchor.transform.position = Head() + boss.transform.right * (i == 0 ? -.22f : .22f) + Vector3.up * .23f;
            var trail = anchor.AddComponent<TrailRenderer>();
            trail.sharedMaterial = trailMaterial;
            trail.time = .28f;
            trail.widthCurve = AnimationCurve.Linear(0, .08f, 1, 0);
            trail.minVertexDistance = .035f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.colorGradient = new Gradient {
                colorKeys = new[] {new GradientColorKey(new Color(2.5f, .95f, .12f), 0), new GradientColorKey(new Color(.88f, .08f, .015f), 1)},
                alphaKeys = new[] {new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1)}
            };
            EyeTrails[i] = trail;
        }
        if (boss.embers) boss.embers.Emit(28);
    }

    void Break(float t)
    {
        Time.timeScale = t < .06f ? 0 : oldScale;
        Impact(t >= .06f && t < .12f ? 1 : 0, t);
        heading.rectTransform.anchoredPosition = new Vector2(0, 205);
        heading.fontSize = 38;
        heading.text = LocalizationService.Get("cinematicBreak");
        heading.alpha = Mathf.Clamp01((.48f - t) / .42f);
        breakBacking.color = new Color(11f / 255, 11f / 255, 14f / 255, heading.alpha * .94f);
        if (t >= .48f) Finish(true);
    }

    void Finisher(float t)
    {
        Bars(Mathf.Min(t / .1f, (1.2f - t) / .2f));
        var model = boss.animator.transform;
        model.localPosition = collapseLocalPosition;
        model.localRotation = Quaternion.Euler(Mathf.Lerp(-22, -65, Mathf.Clamp01(t / 1.2f)), 0, 0);
        float lowestPoint = float.PositiveInfinity;
        foreach (var skin in contactSkins) skin.Refresh();
        foreach (var contact in footContacts)
            lowestPoint = Mathf.Min(lowestPoint, contact.skin.WorldPoint(contact.bindPoint, contact.weight).y);
        if (!float.IsPositiveInfinity(lowestPoint))
            model.position += Vector3.up * (boss.transform.position.y + .01f - lowestPoint);
        Time.timeScale = t < .85f ? .22f : 1;
        Impact(t < .09f ? 1 : 0, t);
        var center = boss.transform.position + Vector3.up * 1.15f;
        var direction = Quaternion.AngleAxis(Mathf.Lerp(-12, 15, t / 1.2f), Vector3.up) * shotForward;
        Frame(center + direction * 4.4f - Vector3.up * .35f, center, 46, 6);
        bool show = t >= .55f && t < 1.05f;
        stamp.text = show ? LocalizationService.Get("cinematicSeal") : "";
        stamp.rectTransform.anchoredPosition = new Vector2(300, -10);
        stamp.rectTransform.localRotation = Quaternion.Euler(0, 0, -8);
        stamp.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.45f, 1, Mathf.Clamp01((t - .55f) / .12f));
        emblemImage.enabled = show;
        emblemImage.sprite = seal;
        emblemImage.rectTransform.anchoredPosition = new Vector2(300, -10);
        emblemImage.rectTransform.sizeDelta = new Vector2(215, 215);
        var color = emblemImage.color; color.a = .28f; emblemImage.color = color;
        if (t >= 1.2f)
        {
            boss.effects.Clear();
            if (boss.effects.burstEmbers) boss.effects.burstEmbers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            Finish(true);
        }
    }

    void Impact(float alpha, float beat)
    {
        impact.color = new Color(1, 1, 1, alpha);
        impactMaterial.SetFloat("_Beat", beat);
    }

    public void SkipActiveCinematic() => Finish(true);

    void Finish(bool completePhase)
    {
        if (!ownsState) return;
        if (completePhase && ActiveMoment == Moment.Awakening && !detonated && boss)
            boss.CompletePhaseTwoAwakening();
        ownsState = false;
        skipRequested = false;
        Time.timeScale = oldScale > 0.05f ? oldScale : 1f;
        bool wasGrab = GrabPlaying;
        if (wasGrab) ReleaseGrab();
        if (ActiveMoment != Moment.StructureBreak)
        {
            if (player && !wasGrab) player.SetCinematicLock(false);
            if (boss)
            {
                boss.SetCinematicPause(false);
                boss.CinematicEmissionMultiplier = 1;
            }
            if (followCamera) followCamera.SetCinematicOverride(false, Vector3.zero, Quaternion.identity, 60);
        }
        if (combatHUD) combatHUD.alpha = oldHud;
        if (magmaLight) magmaLight.enabled = false;
        HidePresentation();
        ActiveMoment = Moment.None;
        if (active == this) active = null;
    }

    void HidePresentation()
    {
        Bars(0);
        if (impact) impact.color = Color.clear;
        if (breakBacking) breakBacking.color = Color.clear;
        if (inkFade) inkFade.color = Color.clear;
        if (emblemImage) emblemImage.enabled = false;
        if (heading) { heading.text = ""; heading.alpha = 1; heading.fontSize = 48; }
        if (subtitle) subtitle.text = "";
        if (stamp) stamp.text = "";
    }

    void OnDisable()
    {
        InputSystem.onEvent -= ReadSkip;
        Finish(true);
        if (subscribed && boss)
        {
            boss.OnEntranceBeat -= EntranceBeat;
            boss.OnPhaseTwoAwakeningStart -= BeginAwakening;
            boss.OnPhaseTwoDetonate -= Detonate;
            boss.OnStructureBreak -= BeginBreak;
            boss.OnBossDefeatedImpact -= BeginFinisher;
        }
        subscribed = false;
        if (!Escalated) return;
        RenderSettings.fog = priorFog;
        RenderSettings.fogColor = priorFogColor;
        RenderSettings.fogDensity = priorFogDensity;
        RenderSettings.ambientLight = priorAmbient;
        for (int i = 0; i < magmaFloor.Length; i++)
        {
            if (!magmaFloor[i]) continue;
            magmaFloor[i].GetPropertyBlock(floorBlock);
            floorBlock.SetColor("_EmissionColor", floorEmission[i]);
            magmaFloor[i].SetPropertyBlock(floorBlock);
            magmaFloor[i].sharedMaterial = originalFloorMaterials[i];
            if (hotFloorMaterials[i]) Destroy(hotFloorMaterials[i]);
            hotFloorMaterials[i] = null;
        }
        if (awakeningAura) awakeningAura.SetActive(true);
        if (EyeTrails != null) foreach (var trail in EyeTrails) if (trail) Destroy(trail.gameObject);
        if (trailMaterial) Destroy(trailMaterial);
        trailMaterial = null;
        Escalated = false;
    }

    void OnDestroy()
    {
        if (canvas) Destroy(canvas.gameObject);
        if (magmaLight) Destroy(magmaLight.gameObject);
        if (impactMaterial) Destroy(impactMaterial);
        if (wipeMaterial) Destroy(wipeMaterial);
        if (trailMaterial) Destroy(trailMaterial);
    }
}
