using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Tangible, non-magical combat VFX suite inspired by Sébastien Gabriel's SIFU - Combat VFX:
/// 1. Push Back VFX: dark-grey directional air wisps, sparse crisp pale-white sparks, and grounded slide dust.
/// 2. Dizzy Impact: concussive horizontally-split afterimage silhouettes bursting outward on guard-break / parry stagger / crit.
/// 3. Dizzy State: looping shadowy trailing silhouette afterimages while an enemy is stunned / guard-broken.
/// 4. Last Man Standing: pale-white translucent rising wispy aura around the head/shoulders of the final standing enemy in a camp.
/// </summary>
public static class SifuCombatVFX
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private static Texture2D softDotTex;
    private static Texture2D wispTex;
    private static Material matPushSmoke;
    private static Material matPushDust;
    private static Material matPushSpark;
    private static Material matLastManWisp;

    private static void EnsureSharedAssets()
    {
        if (softDotTex == null) softDotTex = BuildSoftRadialTexture(64);
        if (wispTex == null) wispTex = BuildWispyRibbonTexture(64, 128);

        if (matPushSmoke == null)
        {
            matPushSmoke = CreateParticleMaterial(softDotTex, new Color(0.22f, 0.22f, 0.24f, 0.65f), additive: false);
        }
        if (matPushDust == null)
        {
            matPushDust = CreateParticleMaterial(softDotTex, new Color(0.74f, 0.70f, 0.63f, 0.58f), additive: false);
        }
        if (matPushSpark == null)
        {
            matPushSpark = CreateParticleMaterial(softDotTex, new Color(1.55f, 1.52f, 1.46f, 1.0f), additive: true);
        }
        if (matLastManWisp == null)
        {
            matLastManWisp = CreateParticleMaterial(wispTex, new Color(0.92f, 0.94f, 0.98f, 0.55f), additive: true);
        }
    }

    // =========================================================================
    // 1. SIFU PUSH BACK VFX
    //    Subtle dark-grey air wisps + sparse crisp pale-white sparks + foot slide dust
    // =========================================================================
    public static void PlayPushBackVFX(Vector3 impactPos, Vector3 enemyFootPos, Vector3 pushDir)
    {
        EnsureSharedAssets();

        Vector3 dir = new Vector3(pushDir.x, 0f, pushDir.z);
        if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
        dir.Normalize();

        var root = new GameObject("VFX_SifuPushBack");
        root.transform.SetPositionAndRotation(impactPos, Quaternion.LookRotation(dir, Vector3.up));

        // 1. Subtle dark-grey directional air wisps streaming along the push vector
        {
            var go = new GameObject("PushWisps");
            go.transform.SetParent(root.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.35f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.34f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.2f, 7.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.46f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.28f, 0.28f, 0.31f, 0.46f),
                new Color(0.14f, 0.14f, 0.16f, 0.34f));

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 7) });

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 20f;
            sh.radius = 0.12f;

            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.limit = 0.85f;
            lim.dampen = 0.28f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(AlphaCurve(0.25f));

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(1f, 1.95f)));

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 2.4f;
            rend.velocityScale = 0.08f;
            rend.sharedMaterial = matPushSmoke;
            ps.Play();
        }

        // 2. Sparse crisp pale-white kinetic sparks in a tight cone
        {
            var go = new GameObject("PushSparks");
            go.transform.SetParent(root.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.28f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5.5f, 10.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.058f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.99f, 0.96f, 1.0f),
                new Color(0.84f, 0.86f, 0.90f, 0.85f));
            main.gravityModifier = 0.45f;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 24f;
            sh.radius = 0.08f;

            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.limit = 1.6f;
            lim.dampen = 0.22f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(AlphaCurve(0.35f));

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 2.6f;
            rend.velocityScale = 0.05f;
            rend.sharedMaterial = matPushSpark;
            ps.Play();
        }

        // 3. Grounded foot slide dust puffs as the target stumbles backward
        {
            var go = new GameObject("SlideDust");
            go.transform.SetParent(root.transform, false);
            go.transform.position = enemyFootPos + Vector3.up * 0.12f;
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.48f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.30f, 0.50f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.42f, 0.82f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.76f, 0.72f, 0.65f, 0.48f);

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.00f, 5),
                new ParticleSystem.Burst(0.08f, 4)
            });

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 32f;
            sh.radius = 0.22f;

            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.limit = 0.35f;
            lim.dampen = 0.32f;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 2.0f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(AlphaCurve(0.20f));

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.sharedMaterial = matPushDust;
            ps.Play();
        }

        Object.Destroy(root, 0.65f);
    }

    // =========================================================================
    // 2. SIFU DIZZY IMPACT (Concussive split-silhouette afterimage)
    //    Bakes target SkinnedMeshRenderers into twin ghosts splitting left & right
    // =========================================================================
    public static void PlayDizzyImpact(Transform target, Vector3? splitAxis = null)
    {
        if (target == null) return;

        Vector3 rightAxis;
        if (splitAxis.HasValue && splitAxis.Value.sqrMagnitude > 0.001f)
        {
            rightAxis = splitAxis.Value.normalized;
        }
        else if (Camera.main != null)
        {
            rightAxis = Camera.main.transform.right;
            rightAxis.y = 0f;
            rightAxis = rightAxis.sqrMagnitude > 0.001f ? rightAxis.normalized : target.right;
        }
        else
        {
            rightAxis = target.right;
        }

        // Warm skin/bone-toned concussive twin silhouettes splitting horizontally outward (GIF 5 Left)
        Color warmTint = new Color(0.92f, 0.80f, 0.70f, 1.0f);
        SpawnSplitGhost(target, rightAxis, 0.24f, warmTint, peakAlpha: 0.44f, duration: 0.30f);
        SpawnSplitGhost(target, -rightAxis, 0.24f, warmTint, peakAlpha: 0.44f, duration: 0.30f);
    }

    // =========================================================================
    // 3. SIFU DIZZY STATE (Looping shadowy trailing silhouette while stunned)
    // =========================================================================
    public static void SetDizzyState(Transform target, bool active)
    {
        if (target == null) return;
        var driver = target.GetComponent<SifuDizzyStateDriver>();
        if (active)
        {
            if (driver == null) driver = target.gameObject.AddComponent<SifuDizzyStateDriver>();
            driver.SetActive(true);
        }
        else if (driver != null)
        {
            driver.SetActive(false);
        }
    }

    // =========================================================================
    // 4. SIFU "LAST MAN STANDING" AURA (Pale-white wispy rising upper-body aura)
    // =========================================================================
    public static void SetLastManStanding(Transform target, bool active)
    {
        if (target == null) return;
        EnsureSharedAssets();
        var driver = target.GetComponent<SifuLastManStandingDriver>();
        if (active)
        {
            if (driver == null) driver = target.gameObject.AddComponent<SifuLastManStandingDriver>();
            driver.SetActive(true, matLastManWisp);
        }
        else if (driver != null)
        {
            driver.SetActive(false, null);
        }
    }

    // ---- Internal Afterimage Helpers ----

    internal static void SpawnSplitGhost(Transform target, Vector3 driftDir, float maxOffset, Color tint, float peakAlpha, float duration)
    {
        var skinned = target.GetComponentsInChildren<SkinnedMeshRenderer>(false);
        if (skinned == null || skinned.Length == 0) return;

        var ghostRoot = new GameObject("VFX_SifuDizzyGhost");
        ghostRoot.transform.position = target.position;
        ghostRoot.transform.rotation = target.rotation;

        var mat = CreateSilhouetteMaterial(tint, peakAlpha);
        var meshes = new List<Mesh>(skinned.Length);
        int built = 0;

        for (int i = 0; i < skinned.Length; i++)
        {
            var smr = skinned[i];
            if (smr == null || !smr.enabled || smr.sharedMesh == null) continue;
            var snap = new Mesh { name = "SifuDizzySnap" };
            smr.BakeMesh(snap, true);
            meshes.Add(snap);

            var part = new GameObject($"Part_{i}", typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(ghostRoot.transform, false);
            part.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
            part.GetComponent<MeshFilter>().sharedMesh = snap;
            var mr = part.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            built++;
        }

        if (built == 0)
        {
            Object.Destroy(mat);
            Object.Destroy(ghostRoot);
            return;
        }

        ghostRoot.AddComponent<DizzyGhostFadeDriver>().Init(mat, meshes, driftDir, maxOffset, tint, peakAlpha, duration);
    }

    private static Material CreateSilhouetteMaterial(Color color, float alpha)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        var mat = new Material(sh);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = 3050;
        Color c = new Color(color.r, color.g, color.b, alpha);
        if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, c);
        if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, c);
        return mat;
    }

    private static Material CreateParticleMaterial(Texture2D tex, Color color, bool additive)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
        var mat = new Material(sh);
        mat.SetTexture("_BaseMap", tex);
        mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
        if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, color);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", additive ? 2f : 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (additive) mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = 3100;
        return mat;
    }

    private static Gradient AlphaCurve(float peakHold)
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.95f, peakHold), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    private static Texture2D BuildSoftRadialTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "SifuSoftDot",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float ny = ((y + 0.5f) / size) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = ((x + 0.5f) / size) * 2f - 1f;
                float r = Mathf.Clamp01(1f - Mathf.Sqrt(nx * nx + ny * ny));
                float a = r * r * (3f - 2f * r);
                byte ab = (byte)Mathf.RoundToInt(a * 255f);
                px[y * size + x] = new Color32(255, 255, 255, ab);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return tex;
    }

    private static Texture2D BuildWispyRibbonTexture(int width, int height)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "SifuLastManWisp",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var px = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            float v = (y + 0.5f) / height;
            float waveCenter = Mathf.Sin(v * Mathf.PI * 2.2f) * 0.22f;
            float verticalEnv = Mathf.Sin(v * Mathf.PI);
            for (int x = 0; x < width; x++)
            {
                float u = ((x + 0.5f) / width) * 2f - 1f;
                float dist = Mathf.Abs(u - waveCenter);
                float horiz = Mathf.Clamp01(1f - dist / Mathf.Lerp(0.62f, 0.34f, v));
                float a = horiz * horiz * verticalEnv * verticalEnv;
                byte ab = (byte)Mathf.RoundToInt(a * 255f);
                px[y * width + x] = new Color32(255, 255, 255, ab);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return tex;
    }

    private sealed class DizzyGhostFadeDriver : MonoBehaviour
    {
        private Material mat;
        private List<Mesh> meshes;
        private Vector3 startPos;
        private Vector3 driftDir;
        private float maxOffset;
        private Color tint;
        private float peakAlpha;
        private float duration;
        private float elapsed;

        public void Init(Material m, List<Mesh> ms, Vector3 dir, float offset, Color col, float alpha, float dur)
        {
            mat = m;
            meshes = ms;
            startPos = transform.position;
            driftDir = dir;
            maxOffset = offset;
            tint = col;
            peakAlpha = alpha;
            duration = Mathf.Max(0.05f, dur);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float n = Mathf.Clamp01(elapsed / duration);
            float easeOut = 1f - (1f - n) * (1f - n);
            transform.position = startPos + driftDir * (maxOffset * easeOut);

            if (mat != null)
            {
                float a = peakAlpha * (1f - n) * (1f - n);
                Color c = new Color(tint.r, tint.g, tint.b, a);
                if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, c);
                if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, c);
            }

            if (n >= 1f) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (mat != null) Destroy(mat);
            if (meshes != null)
            {
                for (int i = 0; i < meshes.Count; i++)
                {
                    if (meshes[i] != null) Destroy(meshes[i]);
                }
            }
        }
    }

    /// <summary>
    /// Emits pulsing shadowy dark-grey trailing silhouettes behind a dizzy / guard-broken enemy (SIFU GIF 5 Right).
    /// </summary>
    private sealed class SifuDizzyStateDriver : MonoBehaviour
    {
        private bool isActive;
        private float pulseTimer;
        private int sideSign = 1;

        public void SetActive(bool active)
        {
            isActive = active;
            if (!active) pulseTimer = 0f;
        }

        private void Update()
        {
            if (!isActive) return;
            pulseTimer -= Time.deltaTime;
            if (pulseTimer > 0f) return;

            pulseTimer = 0.24f;
            sideSign = -sideSign;
            Vector3 swayDir = (transform.right * sideSign * 0.55f - transform.forward * 0.85f).normalized;
            SpawnSplitGhost(transform, swayDir, 0.14f, new Color(0.14f, 0.14f, 0.17f, 1.0f), peakAlpha: 0.36f, duration: 0.34f);
        }
    }

    /// <summary>
    /// Pale-white translucent rising wavy aura around the head & shoulders of the last standing enemy (SIFU GIF 6).
    /// </summary>
    private sealed class SifuLastManStandingDriver : MonoBehaviour
    {
        private GameObject auraRoot;
        private ParticleSystem wispPs;
        private Transform anchorBone;

        public void SetActive(bool active, Material wispMat)
        {
            if (!active)
            {
                if (auraRoot != null) auraRoot.SetActive(false);
                if (wispPs != null) wispPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }

            if (auraRoot == null)
            {
                var anim = GetComponentInChildren<Animator>();
                if (anim != null && anim.isHuman)
                {
                    anchorBone = anim.GetBoneTransform(HumanBodyBones.UpperChest)
                        ?? anim.GetBoneTransform(HumanBodyBones.Chest);
                }

                auraRoot = new GameObject("VFX_SifuLastManStanding");
                auraRoot.transform.SetParent(anchorBone != null ? anchorBone : transform, false);
                auraRoot.transform.localPosition = anchorBone != null ? new Vector3(0f, 0.14f, 0f) : new Vector3(0f, 1.38f, 0f);

                wispPs = auraRoot.AddComponent<ParticleSystem>();
                wispPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = wispPs.main;
                main.loop = true;
                main.duration = 2.0f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.48f);
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.96f, 0.98f, 1.0f, 0.42f),
                    new Color(0.76f, 0.80f, 0.86f, 0.24f));
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 28;

                var em = wispPs.emission;
                em.rateOverTime = 16f;

                var sh = wispPs.shape;
                sh.shapeType = ParticleSystemShapeType.Circle;
                sh.radius = 0.28f;
                sh.rotation = new Vector3(-90f, 0f, 0f);

                var vel = wispPs.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.y = new ParticleSystem.MinMaxCurve(0.35f, 0.70f);

                var noise = wispPs.noise;
                noise.enabled = true;
                noise.strength = 0.32f;
                noise.frequency = 1.8f;
                noise.scrollSpeed = 0.9f;

                var sol = wispPs.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 0.45f), new Keyframe(0.35f, 1.0f), new Keyframe(1f, 1.35f)));

                var col = wispPs.colorOverLifetime;
                col.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0f, 1f) });
                col.color = new ParticleSystem.MinMaxGradient(grad);

                var rend = auraRoot.GetComponent<ParticleSystemRenderer>();
                rend.renderMode = ParticleSystemRenderMode.VerticalBillboard;
                rend.sharedMaterial = wispMat;
            }

            auraRoot.SetActive(true);
            if (!wispPs.isPlaying) wispPs.Play();
        }

        private void OnDestroy()
        {
            if (auraRoot != null) Destroy(auraRoot);
        }
    }
}
