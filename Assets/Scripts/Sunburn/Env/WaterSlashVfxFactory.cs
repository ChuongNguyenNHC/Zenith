using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Studio-grade stylized 3D Water Slash &amp; Water Splash VFX factory grounded in Real-Time VFX
/// techniques (tapered trough-curved 3D slash ribbon meshes + dual-panning UV flow + Voronoi foam crest
/// + dynamic alpha erosion + ballistic stretched teardrop droplets — ZERO flat baby-blue discs or square quads!).
/// </summary>
public static class WaterSlashVfxFactory
{
    private static Mesh cachedSlashRibbonMesh;
    private static Mesh cachedRingSplashMesh;
    private static Material cachedSlashMat;
    private static Material cachedDropletMat;
    private static Material cachedShardMat;

    /// <summary>
    /// Spawns a snappy stylized 3D animated Water Slash burst (3 interleaved curved liquid ribbons +
    /// ballistic stretched teardrop droplets + ceramic shards + ground splash ring) when a Water Jar shatters.
    /// </summary>
    public static void SpawnJarWaterSlashBurst(Vector3 origin, Vector3 hitDir)
    {
        Vector3 dir = new Vector3(hitDir.x, 0f, hitDir.z);
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
        dir.Normalize();

        var root = new GameObject("WaterSlashBurstVFX");
        root.transform.position = origin;
        root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

        // 1. Primary 3-layer curved 3D Water Slash Ribbons whipping outward & upward in a crisp anime arc!
        Material slashMat = GetWaterSlashMaterial();
        Mesh ribbonMesh = GetTroughSlashRibbonMesh();
        if (slashMat != null && ribbonMesh != null)
        {
            // Arc A: Wide sweeping horizontal crescent slash following the punch/kunai momentum
            SpawnAnimatedRibbon(root.transform, "WaterSlashArc_Primary", ribbonMesh, slashMat,
                localPos: Vector3.up * 0.22f,
                localEuler: new Vector3(12f, -35f, 8f),
                spinAxis: Vector3.up, spinDegPerSec: 210f,
                startScale: new Vector3(0.45f, 0.55f, 0.45f),
                endScale: new Vector3(2.35f, 1.35f, 2.35f),
                duration: 0.44f, delay: 0f,
                tint: new Color(0.95f, 1.0f, 1.0f, 1f));

            // Arc B: Rising diagonal water-wave whip curling over the hero's shoulders
            SpawnAnimatedRibbon(root.transform, "WaterSlashArc_Whip", ribbonMesh, slashMat,
                localPos: Vector3.up * 0.35f,
                localEuler: new Vector3(-28f, 95f, 34f),
                spinAxis: Vector3.up, spinDegPerSec: -250f,
                startScale: new Vector3(0.38f, 0.48f, 0.38f),
                endScale: new Vector3(1.95f, 1.50f, 1.95f),
                duration: 0.48f, delay: 0.03f,
                tint: new Color(0.82f, 0.98f, 1.0f, 0.95f));

            // Arc C: Low ground splash crown whipping outward at base
            SpawnAnimatedRibbon(root.transform, "WaterSlashArc_Crown", ribbonMesh, slashMat,
                localPos: Vector3.up * 0.08f,
                localEuler: new Vector3(6f, 200f, -14f),
                spinAxis: Vector3.up, spinDegPerSec: 175f,
                startScale: new Vector3(0.55f, 0.35f, 0.55f),
                endScale: new Vector3(2.60f, 0.95f, 2.60f),
                duration: 0.42f, delay: 0.02f,
                tint: new Color(0.75f, 0.96f, 1.0f, 0.90f));
        }

        // 2. Ballistic elongated teardrop water droplets & velocity-stretched splash wisps (ZERO square quads!)
        SpawnBallisticDroplets(root.transform, Vector3.up * 0.25f, burstCount: 30, speedMin: 3.0f, speedMax: 6.4f, sizeMin: 0.09f, sizeMax: 0.22f);

        // 3. Terracotta ceramic clay shards tumbling outward with gravity
        SpawnCeramicShards(root.transform, Vector3.up * 0.20f, burstCount: 14);

        Object.Destroy(root, 1.35f);
    }

    private static void SpawnAnimatedRibbon(
        Transform parent, string name, Mesh mesh, Material mat,
        Vector3 localPos, Vector3 localEuler, Vector3 spinAxis, float spinDegPerSec,
        Vector3 startScale, Vector3 endScale, float duration, float delay, Color tint)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(localEuler);
        go.transform.localScale = startScale;

        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        var anim = go.AddComponent<WaterSlashRibbonAnimator>();
        anim.Initialize(spinAxis, spinDegPerSec, startScale, endScale, duration, delay, tint);
    }

    private static void SpawnBallisticDroplets(Transform parent, Vector3 localPos, int burstCount,
        float speedMin, float speedMax, float sizeMin, float sizeMax)
    {
        var go = new GameObject("WaterDroplets");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.65f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.56f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.gravityModifier = 1.85f;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.88f, 0.99f, 1.0f, 0.95f),
            new Color(0.32f, 0.85f, 0.96f, 0.88f));
        main.maxParticles = Mathf.Max(32, burstCount + 8);

        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 58f;
        shape.radius = 0.24f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        // Snappy anime pop-in and tapered shrink over ballistic arc
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.35f),
            new Keyframe(0.14f, 1.0f),
            new Keyframe(0.75f, 0.65f),
            new Keyframe(1f, 0.05f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(0.92f, 1.0f, 1.0f), 0f), new GradientColorKey(new Color(0.30f, 0.84f, 0.95f), 1f) },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.82f, 0.55f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.lengthScale = 2.6f;
        rend.velocityScale = 0.08f;
        rend.sharedMaterial = GetDropletMaterial();
        rend.shadowCastingMode = ShadowCastingMode.Off;
        rend.receiveShadows = false;
        ps.Play();
    }

    private static void SpawnCeramicShards(Transform parent, Vector3 localPos, int burstCount)
    {
        var go = new GameObject("CeramicShards");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.65f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.60f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 2.1f;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.56f, 0.30f, 0.17f, 1f),
            new Color(0.32f, 0.52f, 0.52f, 1f));
        main.maxParticles = 20;

        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.25f;

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = GetShardMaterial();
        rend.shadowCastingMode = ShadowCastingMode.Off;
        rend.receiveShadows = false;
        ps.Play();
    }

    public static Material GetWaterSlashMaterial()
    {
        if (cachedSlashMat != null) return cachedSlashMat;
        Material anchor = Resources.Load<Material>("SunburnVFX/Mat_WaterSlash");
        if (anchor != null)
        {
            cachedSlashMat = new Material(anchor);
            return cachedSlashMat;
        }
        Shader s = Shader.Find("Zenith/VFX/WaterSlash") ?? Shader.Find("Zenith/URP/SoftParticle") ?? Shader.Find("Sprites/Default");
        if (s == null) return null;
        cachedSlashMat = new Material(s);
        Texture2D slashTex = Resources.Load<Texture2D>("SunburnVFX/FX_Slash");
        Texture2D noiseTex = Resources.Load<Texture2D>("SunburnVFX/FX_Tileable_PerlinNoise") ?? Resources.Load<Texture2D>("SunburnVFX/T_Sunburn_EmberNoise");
        Texture2D foamTex = Resources.Load<Texture2D>("SunburnVFX/FX_Tileable_VoronoiCracks") ?? noiseTex;
        if (slashTex != null && cachedSlashMat.HasProperty("_MainTex")) cachedSlashMat.SetTexture("_MainTex", slashTex);
        if (noiseTex != null && cachedSlashMat.HasProperty("_NoiseTex")) cachedSlashMat.SetTexture("_NoiseTex", noiseTex);
        if (foamTex != null && cachedSlashMat.HasProperty("_FoamTex")) cachedSlashMat.SetTexture("_FoamTex", foamTex);
        return cachedSlashMat;
    }

    private static Material GetDropletMaterial()
    {
        if (cachedDropletMat != null) return cachedDropletMat;
        Shader s = Shader.Find("Zenith/URP/SoftParticle") ?? Shader.Find("Sprites/Default");
        cachedDropletMat = new Material(s);
        Texture2D tex = Resources.Load<Texture2D>("SunburnVFX/FX_Spark") ?? Resources.Load<Texture2D>("SunburnVFX/T_VFX_CoolMistSwirl");
        if (tex != null && cachedDropletMat.HasProperty("_BaseMap")) cachedDropletMat.SetTexture("_BaseMap", tex);
        if (cachedDropletMat.HasProperty("_BaseColor")) cachedDropletMat.SetColor("_BaseColor", Color.white);
        if (cachedDropletMat.HasProperty("_EdgeFeather")) cachedDropletMat.SetFloat("_EdgeFeather", 0.55f);
        if (cachedDropletMat.HasProperty("_SrcBlend")) cachedDropletMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (cachedDropletMat.HasProperty("_DstBlend")) cachedDropletMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        return cachedDropletMat;
    }

    private static Material GetShardMaterial()
    {
        if (cachedShardMat != null) return cachedShardMat;
        Shader s = Shader.Find("Zenith/URP/SoftParticle") ?? Shader.Find("Sprites/Default");
        cachedShardMat = new Material(s);
        Texture2D tex = Resources.Load<Texture2D>("SunburnVFX/FX_InkSplash_Mask");
        if (tex != null && cachedShardMat.HasProperty("_BaseMap")) cachedShardMat.SetTexture("_BaseMap", tex);
        if (cachedShardMat.HasProperty("_BaseColor")) cachedShardMat.SetColor("_BaseColor", Color.white);
        if (cachedShardMat.HasProperty("_EdgeFeather")) cachedShardMat.SetFloat("_EdgeFeather", 0.25f);
        if (cachedShardMat.HasProperty("_SrcBlend")) cachedShardMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (cachedShardMat.HasProperty("_DstBlend")) cachedShardMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        return cachedShardMat;
    }

    /// <summary>
    /// Procedural tapered, trough-curved 3D crescent ribbon mesh (220° arc with 3 cross-section rings
    /// forming a semi-cylindrical wave crest so it reads volumetrically from every camera angle!).
    /// </summary>
    public static Mesh GetTroughSlashRibbonMesh()
    {
        if (cachedSlashRibbonMesh != null) return cachedSlashRibbonMesh;
        const int segs = 28;
        const int cols = 3; // inner trough, bowed wave crest, outer sharp tip
        var verts = new Vector3[(segs + 1) * cols];
        var norms = new Vector3[verts.Length];
        var uvs = new Vector2[verts.Length];
        var colors = new Color[verts.Length];
        var tris = new int[segs * (cols - 1) * 6];

        for (int i = 0; i <= segs; i++)
        {
            float u = i / (float)segs;
            float angle = Mathf.Lerp(-0.35f, 3.65f, u); // ~230° dynamic whip sweep
            float radius = Mathf.Lerp(0.55f, 1.12f, Mathf.Sin(u * Mathf.PI * 0.85f));
            float width = 0.06f + Mathf.Pow(Mathf.Max(0f, Mathf.Sin(u * Mathf.PI)), 0.72f) * 0.42f;
            float rise = Mathf.Sin(u * Mathf.PI) * 0.34f + (u - 0.5f) * 0.16f;

            Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 center = radial * radius + Vector3.up * rise;

            for (int c = 0; c < cols; c++)
            {
                float v = c / (float)(cols - 1); // 0 = inner base, 0.5 = bowed crest, 1 = sharp outer splash edge
                float radOff = (v - 0.5f) * width;
                float crestArch = Mathf.Sin(v * Mathf.PI) * width * 0.38f;
                int idx = i * cols + c;
                verts[idx] = center + radial * radOff + Vector3.up * crestArch;
                norms[idx] = (Vector3.up * 0.75f + radial * (v - 0.35f)).normalized;
                uvs[idx] = new Vector2(u, v);
                colors[idx] = Color.white;
            }
        }

        int t = 0;
        for (int i = 0; i < segs; i++)
        {
            for (int c = 0; c < cols - 1; c++)
            {
                int a = i * cols + c;
                int b = a + 1;
                int d = (i + 1) * cols + c;
                int e = d + 1;
                tris[t++] = a; tris[t++] = d; tris[t++] = b;
                tris[t++] = b; tris[t++] = d; tris[t++] = e;
            }
        }

        cachedSlashRibbonMesh = new Mesh { name = "Zenith_WaterSlashTroughRibbon" };
        cachedSlashRibbonMesh.vertices = verts;
        cachedSlashRibbonMesh.normals = norms;
        cachedSlashRibbonMesh.uv = uvs;
        cachedSlashRibbonMesh.colors = colors;
        cachedSlashRibbonMesh.triangles = tris;
        cachedSlashRibbonMesh.RecalculateBounds();
        return cachedSlashRibbonMesh;
    }

    private sealed class WaterSlashRibbonAnimator : MonoBehaviour
    {
        private Vector3 spinAxis;
        private float spinSpeed;
        private Vector3 startScale;
        private Vector3 endScale;
        private float duration;
        private float delay;
        private Color baseTint;
        private float elapsed;
        private MeshRenderer mr;
        private MeshFilter mf;
        private Color[] vertColors;

        public void Initialize(Vector3 axis, float degPerSec, Vector3 s0, Vector3 s1, float dur, float del, Color tint)
        {
            spinAxis = axis.normalized;
            spinSpeed = degPerSec;
            startScale = s0;
            endScale = s1;
            duration = Mathf.Max(0.12f, dur);
            delay = Mathf.Max(0f, del);
            baseTint = tint;
            mr = GetComponent<MeshRenderer>();
            mf = GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                // Clone tiny mesh (~87 verts) so vertex alpha drives per-ribbon erosion independently
                var clone = Object.Instantiate(mf.sharedMesh);
                mf.sharedMesh = clone;
                vertColors = new Color[clone.vertexCount];
            }
            if (mr != null && delay > 0f) mr.enabled = false;
        }

        private void OnDestroy()
        {
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh != cachedSlashRibbonMesh)
            {
                Object.Destroy(mf.sharedMesh);
            }
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed < delay) return;
            if (mr != null && !mr.enabled) mr.enabled = true;

            float u = Mathf.Clamp01((elapsed - delay) / duration);
            if (u >= 1f)
            {
                if (mr != null) mr.enabled = false;
                enabled = false;
                return;
            }

            // Snappy anime burst-out (ease-out quintic) then graceful spin + erosion fade
            float easeOut = 1f - Mathf.Pow(1f - u, 4f);
            transform.localScale = Vector3.LerpUnclamped(startScale, endScale, easeOut);
            transform.Rotate(spinAxis, spinSpeed * Time.deltaTime * (1.25f - u * 0.65f), Space.Self);

            // Fast pop-in (0..0.15), rich hold (0.15..0.48), crisp liquid erosion dissolve (0.48..1.0)
            float alpha = u < 0.15f
                ? u / 0.15f
                : (u < 0.45f ? 1f : 1f - Mathf.Pow((u - 0.45f) / 0.55f, 1.4f));

            if (vertColors != null && mf != null && mf.sharedMesh != null)
            {
                Color c = new Color(baseTint.r, baseTint.g, baseTint.b, baseTint.a * Mathf.Clamp01(alpha));
                for (int i = 0; i < vertColors.Length; i++) vertColors[i] = c;
                mf.sharedMesh.colors = vertColors;
            }
        }
    }
}
