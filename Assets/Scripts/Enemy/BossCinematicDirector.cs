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
    public enum Moment { None, Entrance, Awakening, StructureBreak, Finisher }
    public LavaBossController boss;
    public PlayerController player;
    public ThirdPersonCamera followCamera;
    public BossOutcomeOverlay outcome;
    public CanvasGroup combatHUD;
    public TMP_FontAsset displayFont;
    public Sprite emblem, seal;
    public Material impactTemplate, wipeTemplate, trailTemplate;
    public Renderer[] magmaFloor;

    public Moment ActiveMoment { get; private set; }
    public float Elapsed { get; private set; }
    public float LetterboxAmount { get; private set; }
    public float ImpactAlpha => impact ? impact.color.a : 0;
    public bool HandlesPhaseBanner => isActiveAndEnabled && Allowed;
    public bool FinisherPlaying => ActiveMoment == Moment.Finisher;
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
        SkipActiveCinematic();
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

    bool CanSkipSpace => ActiveMoment != Moment.None && ActiveMoment != Moment.StructureBreak &&
        (ActiveMoment == Moment.Finisher || Elapsed >= .35f);
    bool CanSkipEscape => ActiveMoment != Moment.None && ActiveMoment != Moment.StructureBreak;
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
            player.SetCinematicLock(true);
        }
        HidePresentation();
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
        Elapsed += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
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
        }
    }

    Vector3 Head()
    {
        var head = boss.animator && boss.animator.isHuman ? boss.animator.GetBoneTransform(HumanBodyBones.Head) : null;
        return head ? head.position : boss.transform.position + Vector3.up * 1.85f;
    }

    void Frame(Vector3 position, Vector3 focus, float fov, float roll = 0)
    {
        followCamera.SetCinematicOverride(true, position, Quaternion.LookRotation(focus - position), fov, roll);
    }

    void Bars(float amount)
    {
        LetterboxAmount = Mathf.Clamp01(amount);
        upperBar.sizeDelta = lowerBar.sizeDelta = new Vector2(0, 86.4f * LetterboxAmount);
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
        Time.timeScale = oldScale;
        if (ActiveMoment != Moment.StructureBreak)
        {
            if (player) player.SetCinematicLock(false);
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
