using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Real 3D sculpted Throwing Kunai projectile with beveled leaf-blade geometry, forged-gold guard,
/// crimson-wrapped handle, pommel ring, Ink & Ember TrailRenderer, spark shower, anti-tunneling
/// SphereCast hit detection, impact damage on arrival, and physical wall/floor embedding with quiver.
/// </summary>
public sealed class ThrowingKunaiProjectile : MonoBehaviour
{
    public enum FlightState { Flying, Embedded, Done }

    [Header("Ballistics")]
    [SerializeField] private float speed = 30f;
    [SerializeField] private float maxFlightTime = 1.15f;
    [SerializeField] private float hitRadius = 0.22f;
    [SerializeField] private float freeAimGravity = 5.5f;
    [SerializeField] private float homingTurnRateDeg = 240f;
    [SerializeField] private float spinSpeedDeg = 780f;
    [SerializeField] private float embedLifetime = 4.2f;

    [Header("Visual Hooks")]
    [SerializeField] private Transform visualSpinRoot;
    [SerializeField] private TrailRenderer ribbonTrail;
    [SerializeField] private ParticleSystem flightSparks;
    [SerializeField] private Light glintLight;

    public FlightState State { get; private set; } = FlightState.Done;
    public bool HitEnemy { get; private set; }
    public bool HitSurface { get; private set; }
    public Vector3 ImpactPoint { get; private set; }

    private Transform ownerRoot;
    private Transform homingTarget;
    private GameObject impactVfxPrefab;
    private CombatAudioController ownerAudio;
    private ThirdPersonCamera ownerCam;

    private Vector3 velocity;
    private float hpDamage;
    private float postureDamage;
    private float postureBonusPct;
    private bool isAvoidCounter;
    private float elapsed;
    private float embedElapsed;
    private Vector3 embedBaseScale;
    private Quaternion embedBaseRot;

    private readonly List<Object> ownedRuntimeAssets = new List<Object>();

    public static ThrowingKunaiProjectile Spawn(
        ThrowingKunaiProjectile prefab,
        Vector3 spawnPos,
        Vector3 initialDir,
        Transform owner,
        Transform target,
        float hpDmg,
        float postureDmg,
        float extraPosturePct,
        bool avoidCounter,
        GameObject hitEffectPrefab,
        CombatAudioController audio,
        ThirdPersonCamera cam)
    {
        ThrowingKunaiProjectile instance;
        if (prefab != null)
        {
            instance = Instantiate(prefab, spawnPos, Quaternion.LookRotation(initialDir.sqrMagnitude > 0.0001f ? initialDir.normalized : Vector3.forward));
        }
        else
        {
            var go = new GameObject("ThrowingKunai_Projectile");
            go.transform.SetPositionAndRotation(spawnPos, Quaternion.LookRotation(initialDir.sqrMagnitude > 0.0001f ? initialDir.normalized : Vector3.forward));
            instance = go.AddComponent<ThrowingKunaiProjectile>();
            instance.BuildSculptedGeometry(trackForCleanup: true);
        }

        instance.Launch(initialDir, owner, target, hpDmg, postureDmg, extraPosturePct, avoidCounter, hitEffectPrefab, audio, cam);
        return instance;
    }

    public void Launch(
        Vector3 initialDir,
        Transform owner,
        Transform target,
        float hpDmg,
        float postureDmg,
        float extraPosturePct,
        bool avoidCounter,
        GameObject hitEffectPrefab,
        CombatAudioController audio,
        ThirdPersonCamera cam)
    {
        if (visualSpinRoot == null)
        {
            BuildSculptedGeometry(trackForCleanup: true);
        }

        ownerRoot = owner;
        homingTarget = target;
        hpDamage = hpDmg;
        postureDamage = postureDmg;
        postureBonusPct = extraPosturePct;
        isAvoidCounter = avoidCounter;
        impactVfxPrefab = hitEffectPrefab;
        ownerAudio = audio;
        ownerCam = cam;

        Vector3 dir = initialDir.sqrMagnitude > 0.0001f ? initialDir.normalized : Vector3.forward;
        velocity = dir * speed;
        transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

        elapsed = 0f;
        embedElapsed = 0f;
        HitEnemy = false;
        HitSurface = false;
        State = FlightState.Flying;

        if (ribbonTrail != null) ribbonTrail.Clear();
        if (flightSparks != null) flightSparks.Play();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (State == FlightState.Flying)
        {
            UpdateFlight(dt);
        }
        else if (State == FlightState.Embedded)
        {
            UpdateEmbedded(dt);
        }
    }

    private void UpdateFlight(float dt)
    {
        elapsed += dt;
        if (elapsed >= maxFlightTime)
        {
            State = FlightState.Done;
            Destroy(gameObject);
            return;
        }

        // Subtle homing assist toward locked/auto-aimed enemy torso, or crisp realistic arc in free-aim
        if (homingTarget != null && homingTarget.gameObject.activeInHierarchy)
        {
            Vector3 aimPoint = ResolveTargetCenter(homingTarget);
            Vector3 toTarget = aimPoint - transform.position;
            float dist = toTarget.magnitude;
            if (dist > 0.05f)
            {
                Vector3 desiredDir = toTarget / dist;
                Vector3 curDir = velocity.normalized;
                float maxRad = homingTurnRateDeg * Mathf.Deg2Rad * dt;
                Vector3 nextDir = Vector3.RotateTowards(curDir, desiredDir, maxRad, 0f);
                velocity = nextDir * speed;
            }
        }
        else
        {
            velocity += Vector3.down * (freeAimGravity * dt);
        }

        Vector3 step = velocity * dt;
        float stepDist = step.magnitude;
        if (stepDist > 0.0001f)
        {
            Vector3 dir = step / stepDist;
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            // Spin blade around longitudinal Z axis for sharp kinetic shimmer
            if (visualSpinRoot != null)
            {
                visualSpinRoot.Rotate(0f, 0f, spinSpeedDeg * dt, Space.Self);
            }

            // Anti-tunneling sweep checking both Enemy colliders and Arena walls/floor/pillars
            if (SweepForImpact(transform.position, dir, stepDist + 0.12f, out RaycastHit hit))
            {
                ResolveImpact(hit, dir);
                return;
            }

            // Direct proximity fallback for moving homing targets whose CharacterController capsule shifted
            if (homingTarget != null && homingTarget.gameObject.activeInHierarchy)
            {
                Vector3 aimPoint = ResolveTargetCenter(homingTarget);
                if (Vector3.Distance(transform.position + step, aimPoint) <= hitRadius + 0.35f)
                {
                    ApplyEnemyHit(homingTarget.gameObject, aimPoint, dir);
                    return;
                }
            }

            transform.position += step;
        }
    }

    private bool SweepForImpact(Vector3 origin, Vector3 dir, float distance, out RaycastHit bestHit)
    {
        bestHit = default;
        RaycastHit[] hits = Physics.SphereCastAll(origin, hitRadius, dir, distance, SunShadeMeshCaster.NonShadeMask, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0) return false;

        float closest = float.MaxValue;
        bool found = false;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;
            if (ownerRoot != null && (col.transform == ownerRoot || col.transform.IsChildOf(ownerRoot))) continue;
            if (hits[i].distance < closest)
            {
                closest = hits[i].distance;
                bestHit = hits[i];
                found = true;
            }
        }
        return found;
    }

    private void ResolveImpact(RaycastHit hit, Vector3 flightDir)
    {
        ImpactPoint = hit.point;
        GameObject hitGo = hit.collider != null ? hit.collider.gameObject : null;
        if (hitGo != null)
        {
            var dmg = hitGo.GetComponentInParent<IDamageable>();
            if (dmg != null)
            {
                ApplyEnemyHit(((Component)dmg).gameObject, hit.point, flightDir);
                return;
            }
        }

        // Embed physically into wall / floor / pillar with quiver & steel spark burst!
        HitSurface = true;
        State = FlightState.Embedded;
        transform.position = hit.point - flightDir * 0.08f;
        transform.rotation = Quaternion.LookRotation(flightDir, Vector3.up);
        embedBaseRot = transform.rotation;
        embedBaseScale = transform.localScale;
        if (hit.collider != null && !hit.collider.gameObject.isStatic)
        {
            transform.SetParent(hit.collider.transform, true);
        }

        if (flightSparks != null) flightSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (ribbonTrail != null) ribbonTrail.emitting = false;
        if (glintLight != null) glintLight.intensity = 0f;

        SpawnImpactBurst(hit.point, hit.normal.sqrMagnitude > 0.01f ? hit.normal : -flightDir, isEnemy: false);
        ownerAudio?.PlayBlock();
    }

    private void ApplyEnemyHit(GameObject enemyGo, Vector3 point, Vector3 flightDir)
    {
        HitEnemy = true;
        ImpactPoint = point;

        Vector3 flatDir = new Vector3(flightDir.x, 0f, flightDir.z);
        Vector3 hitDir = flatDir.sqrMagnitude > 0.001f ? flatDir.normalized : transform.forward;

        if (enemyGo.TryGetComponent(out IBossDamageable boss))
        {
            if (!(boss is LavaBossController lava) || lava.CanReceiveCombatHit)
            {
                boss.TakeCombatHit(hitDir, 9.0f, hpDamage, postureDamage, isHeavy: true, isAvoidCounter: isAvoidCounter);
            }
        }
        else if (enemyGo.TryGetComponent(out SparringEnemy sparring))
        {
            sparring.TakeHit(hitDir, 9.0f, false);
            if (postureBonusPct > 0.01f)
            {
                sparring.ApplyBonusStructureDamage(9.0f * 2.2f * (postureBonusPct * 0.01f), hitDir);
            }
        }
        else if (enemyGo.TryGetComponent(out IDamageable dmg))
        {
            dmg.TakeHit(hitDir, 9.0f);
        }

        SpawnImpactBurst(point, -flightDir, isEnemy: true);
        ownerAudio?.PlayLightHit();
        ownerCam?.AddImpactShake(0.085f, 0.075f);

        // Briefly stick into enemy silhouette for tactile impact feedback, then fade cleanly
        State = FlightState.Embedded;
        embedLifetime = 0.85f;
        transform.position = point - flightDir * 0.12f;
        transform.rotation = Quaternion.LookRotation(flightDir, Vector3.up);
        embedBaseRot = transform.rotation;
        embedBaseScale = transform.localScale;
        transform.SetParent(enemyGo.transform, true);

        if (flightSparks != null) flightSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (ribbonTrail != null) ribbonTrail.emitting = false;
        if (glintLight != null) glintLight.intensity = 0f;
    }

    private void UpdateEmbedded(float dt)
    {
        embedElapsed += dt;
        // Tactile metallic quiver ("twang") on first 0.24s after embedding
        if (embedElapsed < 0.24f)
        {
            float damp = 1f - (embedElapsed / 0.24f);
            float wobble = Mathf.Sin(embedElapsed * 72f) * 9.5f * damp * damp;
            transform.rotation = embedBaseRot * Quaternion.Euler(wobble, wobble * 0.35f, 0f);
        }
        else
        {
            transform.rotation = embedBaseRot;
        }

        // Smooth shrink-out in last 0.35s
        float fadeStart = Mathf.Max(0.25f, embedLifetime - 0.35f);
        if (embedElapsed >= fadeStart)
        {
            float t = Mathf.Clamp01((embedElapsed - fadeStart) / 0.35f);
            transform.localScale = embedBaseScale * (1f - t * t);
        }

        if (embedElapsed >= embedLifetime)
        {
            State = FlightState.Done;
            Destroy(gameObject);
        }
    }

    private void SpawnImpactBurst(Vector3 pos, Vector3 normal, bool isEnemy)
    {
        Quaternion rot = normal.sqrMagnitude > 0.001f ? Quaternion.LookRotation(normal) : Quaternion.identity;
        if (isEnemy && impactVfxPrefab != null)
        {
            var fx = Instantiate(impactVfxPrefab, pos, rot);
            fx.transform.localScale *= 0.85f;
            Destroy(fx, 1.1f);
            return;
        }

        // Crisp additive spark shower fallback (for walls/floor or scenes lacking hitEffect prefab)
        var go = new GameObject("FX_KunaiSparks");
        go.transform.SetPositionAndRotation(pos, rot);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.45f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 9.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.085f);
        main.gravityModifier = 1.4f;
        main.startColor = isEnemy
            ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.90f, 0.55f), new Color(0.95f, 0.28f, 0.14f))
            : new ParticleSystem.MinMaxGradient(Color.white, new Color(0.95f, 0.72f, 0.28f));

        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, isEnemy ? (short)22 : (short)14) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 52f;
        shape.radius = 0.04f;

        var mat = CreateAdditiveMat(new Color(1f, 0.82f, 0.42f, 1f), null);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.08f;
        rend.lengthScale = 1.6f;
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var lightGo = new GameObject("Flash", typeof(Light));
        lightGo.transform.SetParent(go.transform, false);
        var l = lightGo.GetComponent<Light>();
        l.type = LightType.Point;
        l.color = isEnemy ? new Color(1f, 0.42f, 0.18f) : new Color(1f, 0.82f, 0.45f);
        l.range = 3.2f;
        l.intensity = 4.2f;
        l.shadows = LightShadows.None;

        var cleaner = go.AddComponent<OneShotSparkCleanup>();
        cleaner.Init(mat, l, 0.45f);
        ps.Play();
    }

    private sealed class OneShotSparkCleanup : MonoBehaviour
    {
        private Material mat;
        private Light flash;
        private float life;
        private float t;
        public void Init(Material m, Light l, float d) { mat = m; flash = l; life = d; }
        private void Update()
        {
            t += Time.deltaTime;
            if (flash != null) flash.intensity = Mathf.Lerp(4.2f, 0f, Mathf.Clamp01(t / 0.11f));
            if (t >= life) Destroy(gameObject);
        }
        private void OnDestroy() { if (mat != null) Destroy(mat); }
    }

    private static Vector3 ResolveTargetCenter(Transform target)
    {
        var anim = target.GetComponentInChildren<Animator>();
        if (anim != null && anim.isHuman)
        {
            var chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            if (chest != null) return chest.position;
        }
        var col = target.GetComponent<Collider>();
        if (col != null) return col.bounds.center + Vector3.up * 0.12f;
        return target.position + Vector3.up * 1.15f;
    }

    /// <summary>
    /// Builds a genuine beveled 3D Kunai leaf-blade mesh + guard + crimson grip + pommel ring +
    /// additive glowing TrailRenderer + flight ember particles. Used both for prefab authoring and runtime spawn.
    /// </summary>
    public void BuildSculptedGeometry(
        Material bladeMatOverride = null,
        Material goldMatOverride = null,
        Material gripMatOverride = null,
        Material trailMatOverride = null,
        Material sparkMatOverride = null,
        Mesh bladeMeshOverride = null,
        Texture2D sparkTex = null,
        bool trackForCleanup = false)
    {
        Transform old = transform.Find("KunaiVisual");
        if (old != null)
        {
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }

        var root = new GameObject("KunaiVisual").transform;
        root.SetParent(transform, false);
        // Scale slightly generously (~1.35x realistic kunai) so it reads unmistakably in third-person combat!
        root.localScale = Vector3.one * 1.38f;
        visualSpinRoot = root;

        Material bladeMat = bladeMatOverride != null
            ? bladeMatOverride
            : CreateLitMat(new Color(0.86f, 0.89f, 0.94f), 0.94f, 0.86f, new Color(0.95f, 0.72f, 0.30f) * 0.45f, trackForCleanup);
        Material goldMat = goldMatOverride != null
            ? goldMatOverride
            : CreateLitMat(new Color(0.90f, 0.67f, 0.24f), 0.90f, 0.80f, new Color(0.90f, 0.67f, 0.24f) * 0.8f, trackForCleanup);
        Material gripMat = gripMatOverride != null
            ? gripMatOverride
            : CreateLitMat(new Color(0.58f, 0.11f, 0.09f), 0.15f, 0.42f, Color.black, trackForCleanup);

        // 1. Sculpted 4-sided diamond beveled leaf-blade (+Z is tip!)
        Mesh bladeMesh = bladeMeshOverride != null ? bladeMeshOverride : CreateLeafBladeMesh();
        if (bladeMeshOverride == null && trackForCleanup) ownedRuntimeAssets.Add(bladeMesh);

        var bladeGo = new GameObject("Blade", typeof(MeshFilter), typeof(MeshRenderer));
        bladeGo.transform.SetParent(root, false);
        bladeGo.GetComponent<MeshFilter>().sharedMesh = bladeMesh;
        var bRend = bladeGo.GetComponent<MeshRenderer>();
        bRend.sharedMaterial = bladeMat;
        bRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // 2. Forged-gold collar / tsuba guard
        AddMiniBox(root, "Guard", new Vector3(0f, 0f, -0.02f), new Vector3(0.088f, 0.036f, 0.028f), goldMat);

        // 3. Crimson silk-wrapped handle
        AddMiniBox(root, "Grip", new Vector3(0f, 0f, -0.145f), new Vector3(0.034f, 0.028f, 0.22f), gripMat);
        // Diagonal gold wrap rings along grip
        AddMiniBox(root, "Wrap1", new Vector3(0f, 0f, -0.085f), new Vector3(0.039f, 0.033f, 0.018f), goldMat);
        AddMiniBox(root, "Wrap2", new Vector3(0f, 0f, -0.145f), new Vector3(0.039f, 0.033f, 0.018f), goldMat);
        AddMiniBox(root, "Wrap3", new Vector3(0f, 0f, -0.205f), new Vector3(0.039f, 0.033f, 0.018f), goldMat);

        // 4. Forged-gold pommel ring (4 beveled bars forming an open diamond ring)
        var ring = new GameObject("PommelRing").transform;
        ring.SetParent(root, false);
        ring.localPosition = new Vector3(0f, 0f, -0.305f);
        const float r = 0.044f;
        AddMiniBox(ring, "R0", new Vector3(r, 0f, 0f), new Vector3(0.014f, 0.014f, 0.064f), goldMat, new Vector3(0f, 45f, 0f));
        AddMiniBox(ring, "R1", new Vector3(-r, 0f, 0f), new Vector3(0.014f, 0.014f, 0.064f), goldMat, new Vector3(0f, -45f, 0f));
        AddMiniBox(ring, "R2", new Vector3(0f, 0f, r), new Vector3(0.064f, 0.014f, 0.014f), goldMat, new Vector3(0f, 45f, 0f));
        AddMiniBox(ring, "R3", new Vector3(0f, 0f, -r), new Vector3(0.064f, 0.014f, 0.014f), goldMat, new Vector3(0f, -45f, 0f));

        // 5. Sleek glowing Ink & Ember ribbon trail (non-spinning parent so ribbon stays silky smooth)
        var trailGo = new GameObject("RibbonTrail", typeof(TrailRenderer));
        trailGo.transform.SetParent(transform, false);
        trailGo.transform.localPosition = new Vector3(0f, 0f, 0.08f);
        ribbonTrail = trailGo.GetComponent<TrailRenderer>();
        ribbonTrail.time = 0.16f;
        ribbonTrail.minVertexDistance = 0.06f;
        ribbonTrail.widthCurve = new AnimationCurve(
            new Keyframe(0f, 0.11f),
            new Keyframe(0.35f, 0.06f),
            new Keyframe(1f, 0.0f));
        var grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.96f, 0.80f), 0f),
                new GradientColorKey(new Color(0.95f, 0.68f, 0.22f), 0.35f),
                new GradientColorKey(new Color(0.88f, 0.22f, 0.12f), 0.78f),
                new GradientColorKey(new Color(0.18f, 0.06f, 0.05f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0.75f, 0.45f),
                new GradientAlphaKey(0f, 1f)
            });
        ribbonTrail.colorGradient = grad;
        Material trailMat = trailMatOverride != null ? trailMatOverride : CreateAdditiveMat(Color.white, null, trackForCleanup);
        ribbonTrail.sharedMaterial = trailMat;
        ribbonTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ribbonTrail.receiveShadows = false;

        // 6. Trailing micro-sparks in flight
        var sparkGo = new GameObject("FlightSparks", typeof(ParticleSystem));
        sparkGo.transform.SetParent(transform, false);
        sparkGo.transform.localPosition = Vector3.zero;
        flightSparks = sparkGo.GetComponent<ParticleSystem>();
        flightSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = flightSparks.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.55f), new Color(0.92f, 0.28f, 0.14f));
        var em = flightSparks.emission;
        em.rateOverTime = 55f;
        var sh = flightSparks.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.03f;
        var sRend = sparkGo.GetComponent<ParticleSystemRenderer>();
        sRend.sharedMaterial = sparkMatOverride != null ? sparkMatOverride : CreateAdditiveMat(Color.white, sparkTex, trackForCleanup);
        sRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // 7. Subtle warm blade glint light
        var lGo = new GameObject("GlintLight", typeof(Light));
        lGo.transform.SetParent(transform, false);
        glintLight = lGo.GetComponent<Light>();
        glintLight.type = LightType.Point;
        glintLight.color = new Color(1f, 0.72f, 0.28f);
        glintLight.range = 2.6f;
        glintLight.intensity = 1.9f;
        glintLight.shadows = LightShadows.None;
    }

    public static Mesh CreateLeafBladeMesh()
    {
        var mesh = new Mesh { name = "KunaiLeafBlade" };
        // Classic diamond cross-section double-edged Kunai leaf blade pointing toward +Z
        Vector3 tip = new Vector3(0f, 0f, 0.40f);
        Vector3 basePt = new Vector3(0f, 0f, -0.01f);
        Vector3 midL = new Vector3(-0.072f, 0f, 0.095f);
        Vector3 midR = new Vector3(0.072f, 0f, 0.095f);
        Vector3 midTop = new Vector3(0f, 0.022f, 0.115f);
        Vector3 midBot = new Vector3(0f, -0.022f, 0.115f);

        // Flat-shaded triangles for razor-sharp metallic facets
        Vector3[] verts =
        {
            // Front 4 facets (to tip)
            tip, midL, midTop,
            tip, midTop, midR,
            tip, midR, midBot,
            tip, midBot, midL,
            // Rear 4 bevel facets (to base/guard)
            basePt, midTop, midL,
            basePt, midR, midTop,
            basePt, midBot, midR,
            basePt, midL, midBot
        };
        int[] tris = new int[verts.Length];
        for (int i = 0; i < tris.Length; i++) tris[i] = i;

        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void AddMiniBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (go.TryGetComponent(out Collider c))
        {
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private Material CreateLitMat(Color baseCol, float metallic, float smooth, Color emission, bool track)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(s);
        m.color = baseCol;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (emission.maxColorComponent > 0.01f && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
        }
        if (track) ownedRuntimeAssets.Add(m);
        return m;
    }

    private Material CreateAdditiveMat(Color tint, Texture2D tex, bool track = false)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
        var m = new Material(s);
        m.color = tint;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
        if (tex != null)
        {
            m.mainTexture = tex;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        }
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);
        if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        if (track) ownedRuntimeAssets.Add(m);
        return m;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < ownedRuntimeAssets.Count; i++)
        {
            if (ownedRuntimeAssets[i] != null) Destroy(ownedRuntimeAssets[i]);
        }
        ownedRuntimeAssets.Clear();
    }
}
