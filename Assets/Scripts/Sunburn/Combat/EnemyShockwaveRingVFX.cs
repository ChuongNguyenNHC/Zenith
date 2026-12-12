using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Expanding ground danger telegraph ring and seismic shockwave burst for Heavy Brute / Enforcer
/// Seismic Shade-Breaker Slam (3.2m AoE). Self-cleans automatically with zero leaks.
/// </summary>
public sealed class EnemyShockwaveRingVFX : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private Mesh ringMesh;
    private Material ringMat;
    private float duration;
    private float elapsed;
    private float startRadius;
    private float endRadius;
    private Color baseColor;

    public static EnemyShockwaveRingVFX Spawn(Vector3 center, float startRad, float endRad, float dur, Color col)
    {
        var go = new GameObject("EnemyShockwaveRingVFX");
        go.transform.position = center + Vector3.up * 0.08f;
        var vfx = go.AddComponent<EnemyShockwaveRingVFX>();
        vfx.Initialize(startRad, endRad, dur, col);
        return vfx;
    }

    private void Initialize(float sRad, float eRad, float dur, Color col)
    {
        startRadius = Mathf.Max(0.2f, sRad);
        endRadius = Mathf.Max(startRadius, eRad);
        duration = Mathf.Max(0.12f, dur);
        baseColor = col;

        ringMesh = BuildFlatRingMesh(0.84f, 1.0f, 36);
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        ringMat = new Material(unlit);
        SetColor(baseColor);

        var mf = gameObject.AddComponent<MeshFilter>();
        mf.sharedMesh = ringMesh;
        var mr = gameObject.AddComponent<MeshRenderer>();
        mr.sharedMaterial = ringMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        transform.localScale = Vector3.one * startRadius;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float ease = 1f - Mathf.Pow(1f - t, 2.2f);
        float rad = Mathf.Lerp(startRadius, endRadius, ease);
        transform.localScale = Vector3.one * rad;

        Color c = baseColor;
        c.a = Mathf.Lerp(baseColor.a, 0f, t * t);
        SetColor(c * (1.25f - 0.35f * t));

        if (elapsed >= duration)
        {
            Destroy(gameObject);
        }
    }

    private void SetColor(Color c)
    {
        if (ringMat == null) return;
        if (ringMat.HasProperty(BaseColorId)) ringMat.SetColor(BaseColorId, c);
        if (ringMat.HasProperty(ColorId)) ringMat.SetColor(ColorId, c);
    }

    private static Mesh BuildFlatRingMesh(float innerR, float outerR, int segs)
    {
        var verts = new Vector3[segs * 2];
        var tris = new int[segs * 6];
        for (int i = 0; i < segs; i++)
        {
            float ang = (i / (float)segs) * Mathf.PI * 2f;
            float cx = Mathf.Cos(ang);
            float cz = Mathf.Sin(ang);
            verts[i * 2] = new Vector3(cx * innerR, 0f, cz * innerR);
            verts[i * 2 + 1] = new Vector3(cx * outerR, 0f, cz * outerR);

            int next = (i + 1) % segs;
            int ti = i * 6;
            tris[ti] = i * 2;
            tris[ti + 1] = next * 2 + 1;
            tris[ti + 2] = i * 2 + 1;
            tris[ti + 3] = i * 2;
            tris[ti + 4] = next * 2;
            tris[ti + 5] = next * 2 + 1;
        }
        var m = new Mesh { name = "EnemyShockwaveRing" };
        m.vertices = verts;
        m.triangles = tris;
        m.RecalculateNormals();
        return m;
    }

    private void OnDestroy()
    {
        if (ringMesh != null) Destroy(ringMesh);
        if (ringMat != null) Destroy(ringMat);
    }
}
