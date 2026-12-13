using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Overhead desert cloth canopy casting real URP directional shadow AND a solid collider visible
/// to SunExposureSensor. Supports both permanently deployed shade pergolas and rolled-up awnings
/// unfurled by striking the hanging CanopyRopeAnchor (via ThrowingKunaiProjectile [4] or melee).
/// </summary>
public sealed class SunShadeCanopy : MonoBehaviour
{
    [Header("Canopy Configuration")]
    [SerializeField] private bool startDeployed = true;
    [SerializeField] private Vector2 canopySize = new Vector2(5.2f, 5.2f);
    [SerializeField] private float canopyHeight = 3.6f;
    [SerializeField] private float unfurlDuration = 0.32f;
    [SerializeField] private bool buildSupportPosts = true;
    [SerializeField] private bool allowRuntimeProceduralBuild = false;

    [Header("Optional Custom Visuals")]
    [SerializeField] private Transform canopyMeshTransform;
    [SerializeField] private Collider shadeCollider;
    [SerializeField] private CanopyRopeAnchor ropeAnchor;
    [SerializeField] private Vector3 savedDeployedScale;
    [SerializeField] private Vector3 savedRolledScale;
    [SerializeField] private Vector3 savedBaseLocalPos;

    public bool IsDeployed { get; private set; }
    public Vector2 CanopySize => canopySize;
    public float CanopyHeight => canopyHeight;
    public CanopyRopeAnchor RopeAnchor => ropeAnchor;
    public Collider ShadeCollider => shadeCollider;

    public event Action<SunShadeCanopy> OnDeployed;

    private float deployProgress;
    private Vector3 deployedScale;
    private Vector3 rolledScale;
    private Vector3 baseLocalPos;
    private readonly List<UnityEngine.Object> ownedRuntimeAssets = new List<UnityEngine.Object>();

    public void Configure(bool deployedOnStart, Vector2 size, float height, bool withPosts = true)
    {
        startDeployed = deployedOnStart;
        canopySize = new Vector2(Mathf.Max(2.5f, size.x), Mathf.Max(2.5f, size.y));
        canopyHeight = Mathf.Max(3.2f, height); // clears ThirdPersonCamera boom + Player height
        buildSupportPosts = withPosts;
        allowRuntimeProceduralBuild = true;

        EnsureGeometry(forceProcedural: true);

        if (canopyMeshTransform != null)
        {
            baseLocalPos = new Vector3(0f, canopyHeight + 0.06f, 0f);
            canopyMeshTransform.localPosition = baseLocalPos;
            deployedScale = new Vector3(canopySize.x, 0.10f, canopySize.y);
            rolledScale = new Vector3(canopySize.x, 0.24f, 0.32f);
            if (!startDeployed && ropeAnchor == null)
            {
                BuildRopeAnchor();
            }
            ApplyInitialState();
        }
    }

    public void BuildForEditor(
        Material woodMat, Material clothMat, Material trimMat, Material anchorMat,
        GameObject columnPrefab = null, GameObject plinthPrefab = null, GameObject lanternPrefab = null)
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(transform.GetChild(i).gameObject);
        }
        canopyMeshTransform = null;
        shadeCollider = null;
        ropeAnchor = null;
        BuildGeometryInternal(woodMat, clothMat, trimMat, anchorMat, isEditorBuild: true,
            columnPrefab: columnPrefab, plinthPrefab: plinthPrefab, lanternPrefab: lanternPrefab);
        ApplyInitialState();
    }

    private void Awake()
    {
        EnsureGeometry(forceProcedural: false);
        ApplyInitialState();
    }

    private void OnDestroy()
    {
        for (int i = 0; i < ownedRuntimeAssets.Count; i++)
        {
            if (ownedRuntimeAssets[i] != null) Destroy(ownedRuntimeAssets[i]);
        }
        ownedRuntimeAssets.Clear();
    }

    private void Update()
    {
        if (canopyMeshTransform == null) return;

        if (IsDeployed && deployProgress < 1f)
        {
            deployProgress = Mathf.MoveTowards(deployProgress, 1f, Time.deltaTime / Mathf.Max(0.05f, unfurlDuration));
            float ease = 1f - Mathf.Pow(1f - deployProgress, 3f);
            canopyMeshTransform.localScale = Vector3.Lerp(rolledScale, deployedScale, ease);
        }

        // Subtle desert wind ripple on deployed fabric
        if (IsDeployed && deployProgress >= 0.99f)
        {
            float sway = Mathf.Sin(Time.time * 2.2f + transform.position.x * 0.35f) * 0.035f;
            canopyMeshTransform.localPosition = baseLocalPos + new Vector3(0f, sway, 0f);
        }
    }

    public void DeployImmediate(bool instant = false)
    {
        if (IsDeployed) return;
        IsDeployed = true;
        deployProgress = instant ? 1f : 0.05f;

        if (shadeCollider != null) shadeCollider.enabled = true;
        if (canopyMeshTransform != null)
        {
            canopyMeshTransform.localScale = instant ? deployedScale : Vector3.Lerp(rolledScale, deployedScale, 0.2f);
        }
        if (ropeAnchor != null) ropeAnchor.MarkReleased();

        Physics.SyncTransforms();
        UIAudioHooks.PlayScaled(UISound.Confirm, 0.32f);
        OnDeployed?.Invoke(this);
    }

    private void ApplyInitialState()
    {
        IsDeployed = startDeployed;
        deployProgress = startDeployed ? 1f : 0f;

        if (canopyMeshTransform != null)
        {
            canopyMeshTransform.localScale = startDeployed ? deployedScale : rolledScale;
        }
        if (shadeCollider != null)
        {
            shadeCollider.enabled = startDeployed;
        }
        if (ropeAnchor != null)
        {
            ropeAnchor.BindCanopy(this);
            if (startDeployed) ropeAnchor.gameObject.SetActive(false);
        }
    }

    private void EnsureGeometry(bool forceProcedural = false)
    {
        // Auto-bind scene-authored children if references were cleared while editing in Scene
        if (canopyMeshTransform == null)
        {
            Transform foundCloth = transform.Find("ShadeClothCanopy");
            if (foundCloth != null) canopyMeshTransform = foundCloth;
        }
        if (shadeCollider == null && canopyMeshTransform != null)
        {
            shadeCollider = canopyMeshTransform.GetComponent<Collider>();
        }
        if (ropeAnchor == null)
        {
            ropeAnchor = GetComponentInChildren<CanopyRopeAnchor>(true);
        }

        if (canopyMeshTransform != null)
        {
            // Always respect the Scene-authored position & scale instead of overwriting with hardcoded values
            baseLocalPos = canopyMeshTransform.localPosition;
            Vector3 sceneScale = canopyMeshTransform.localScale;

            // If the user already stretched the canopy roof open in the Scene (rolled cloth is narrow: z ~ 0.24),
            // automatically treat it as deployed so its shadeCollider stays enabled and cools Sunburn!
            if (!startDeployed && sceneScale.x >= 2.0f && sceneScale.z >= 1.5f)
            {
                startDeployed = true;
            }

            if (startDeployed)
            {
                deployedScale = sceneScale;
                rolledScale = savedRolledScale.sqrMagnitude > 0.01f ? savedRolledScale : new Vector3(deployedScale.x * 0.92f, 0.18f, 0.24f);
            }
            else
            {
                rolledScale = sceneScale;
                deployedScale = savedDeployedScale.sqrMagnitude > 0.01f ? savedDeployedScale : new Vector3(canopySize.x + 0.25f, 0.09f, canopySize.y + 0.25f);
            }
            return;
        }

        // Never auto-spawn primitive geometry at runtime unless explicitly opted in (or via Configure() in tests)
        if (!forceProcedural && !allowRuntimeProceduralBuild)
        {
            return;
        }

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material woodMat = new Material(lit) { color = new Color(0.28f, 0.19f, 0.13f, 1f) };
        Material clothMat = new Material(lit) { color = new Color(0.76f, 0.56f, 0.36f, 1f) };
        Material trimMat = new Material(lit) { color = new Color(0.58f, 0.16f, 0.11f, 1f) };
        ownedRuntimeAssets.Add(woodMat);
        ownedRuntimeAssets.Add(clothMat);
        ownedRuntimeAssets.Add(trimMat);
        BuildGeometryInternal(woodMat, clothMat, trimMat, null, isEditorBuild: false);
    }

    private void BuildGeometryInternal(
        Material woodMat, Material clothMat, Material trimMat, Material anchorMat, bool isEditorBuild,
        GameObject columnPrefab = null, GameObject plinthPrefab = null, GameObject lanternPrefab = null)
    {
        float halfX = canopySize.x * 0.5f;
        float halfZ = canopySize.y * 0.5f;

        // 4 corner dark-cedar square timber posts grounded on carved light-granite plinths
        // (matching Stage 1's native lantern-pole architecture, ZERO blocking colliders!)
        if (buildSupportPosts)
        {
            Shader litFallback = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material stonePlinthMat = new Material(litFallback) { color = new Color(0.72f, 0.70f, 0.65f, 1f) };
            if (stonePlinthMat.HasProperty("_Smoothness")) stonePlinthMat.SetFloat("_Smoothness", 0.12f);
            if (!isEditorBuild) ownedRuntimeAssets.Add(stonePlinthMat);

            Vector3[] corners =
            {
                new Vector3(-halfX + 0.22f, 0f, -halfZ + 0.22f),
                new Vector3( halfX - 0.22f, 0f, -halfZ + 0.22f),
                new Vector3(-halfX + 0.22f, 0f,  halfZ - 0.22f),
                new Vector3( halfX - 0.22f, 0f,  halfZ - 0.22f),
            };
            for (int i = 0; i < corners.Length; i++)
            {
                // Carved stone base plinth seated cleanly on ground (sinks 0.15m below y=0 so hills never show gaps!)
                var pl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pl.name = $"StonePlinth_{i}";
                pl.transform.SetParent(transform, false);
                pl.transform.localPosition = corners[i] + Vector3.up * 0.12f;
                pl.transform.localScale = new Vector3(0.42f, 0.54f, 0.42f);
                StripColliders(pl, isEditorBuild);
                var pr = pl.GetComponent<Renderer>();
                pr.sharedMaterial = stonePlinthMat;
                pr.shadowCastingMode = ShadowCastingMode.On;

                // Grounded dark-cedar square timber column rising solidly from stone plinth up to roof beam
                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = $"TimberPost_{i}";
                post.transform.SetParent(transform, false);
                post.transform.localPosition = corners[i] + Vector3.up * (canopyHeight * 0.5f);
                post.transform.localScale = new Vector3(0.20f, canopyHeight, 0.20f);
                StripColliders(post, isEditorBuild);
                var r = post.GetComponent<Renderer>();
                r.sharedMaterial = woodMat;
                r.shadowCastingMode = ShadowCastingMode.On;
            }

            // Perimeter dark cedar roof beams (4-sided timber frame, zero blocking colliders!)
            for (int b = 0; b < 2; b++)
            {
                float zOff = b == 0 ? -halfZ + 0.22f : halfZ - 0.22f;
                var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                beam.name = $"CrossBeam_X_{b}";
                beam.transform.SetParent(transform, false);
                beam.transform.localPosition = new Vector3(0f, canopyHeight - 0.08f, zOff);
                beam.transform.localScale = new Vector3(canopySize.x + 0.42f, 0.16f, 0.18f);
                StripColliders(beam, isEditorBuild);
                beam.GetComponent<Renderer>().sharedMaterial = woodMat;
            }
            for (int b = 0; b < 2; b++)
            {
                float xOff = b == 0 ? -halfX + 0.22f : halfX - 0.22f;
                var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                beam.name = $"CrossBeam_Z_{b}";
                beam.transform.SetParent(transform, false);
                beam.transform.localPosition = new Vector3(xOff, canopyHeight - 0.08f, 0f);
                beam.transform.localScale = new Vector3(0.18f, 0.16f, canopySize.y + 0.42f);
                StripColliders(beam, isEditorBuild);
                beam.GetComponent<Renderer>().sharedMaterial = woodMat;
            }
        }

        // Main overhead woven canopy on non-colliding ShadeLayer (30): casts 1:1 real URP shadow & SunExposureSensor shade
        // without EVER physically blocking jumping or camera movement!
        var cloth = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cloth.name = "ShadeClothCanopy";
        cloth.layer = SunShadeMeshCaster.ShadeLayer;
        cloth.transform.SetParent(transform, false);
        baseLocalPos = new Vector3(0f, canopyHeight + 0.05f, 0f);
        cloth.transform.localPosition = baseLocalPos;
        deployedScale = new Vector3(canopySize.x + 0.25f, 0.09f, canopySize.y + 0.25f);
        rolledScale = new Vector3(canopySize.x * 0.92f, 0.18f, 0.24f);
        savedBaseLocalPos = baseLocalPos;
        savedDeployedScale = deployedScale;
        savedRolledScale = rolledScale;
        cloth.transform.localScale = deployedScale;
        var clothRend = cloth.GetComponent<Renderer>();
        clothRend.sharedMaterial = clothMat;
        clothRend.shadowCastingMode = ShadowCastingMode.On;
        canopyMeshTransform = cloth.transform;
        shadeCollider = cloth.GetComponent<Collider>();

        // Subtle traditional dark-terracotta eave valance trim along awning edge
        var trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
        trim.name = "CrimsonTrim";
        trim.transform.SetParent(cloth.transform, false);
        trim.transform.localPosition = new Vector3(0f, -0.52f, 0.49f);
        trim.transform.localScale = new Vector3(1.0f, 1.15f, 0.03f);
        StripColliders(trim, isEditorBuild);
        trim.GetComponent<Renderer>().sharedMaterial = trimMat;

        if (!startDeployed && ropeAnchor == null)
        {
            BuildRopeAnchor(anchorMat, woodMat, lanternPrefab, isEditorBuild);
        }
    }

    private static void StripColliders(GameObject go, bool isEditorBuild)
    {
        foreach (var c in go.GetComponentsInChildren<Collider>(true))
        {
            if (isEditorBuild) DestroyImmediate(c);
            else Destroy(c);
        }
    }

    private static void SetShadows(GameObject go, ShadowCastingMode mode)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r != null) r.shadowCastingMode = mode;
        }
    }

    private static void NormalizePropHeight(GameObject inst, float targetHeight, bool isEditorBuild)
    {
        // Compute local mesh bounds directly (100% deterministic in EditMode — never uses stale world bounds!)
        var filters = inst.GetComponentsInChildren<MeshFilter>(true);
        if (filters.Length == 0) return;
        bool hasAny = false;
        Bounds localB = default;
        for (int i = 0; i < filters.Length; i++)
        {
            var mf = filters[i];
            if (mf == null || mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 toRoot = inst.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            Vector3 c = toRoot.MultiplyPoint3x4(mb.center);
            Vector3 e = mb.extents;
            Vector3 sx = toRoot.MultiplyVector(new Vector3(e.x, 0, 0));
            Vector3 sy = toRoot.MultiplyVector(new Vector3(0, e.y, 0));
            Vector3 sz = toRoot.MultiplyVector(new Vector3(0, 0, e.z));
            Vector3 ext = new Vector3(
                Mathf.Abs(sx.x) + Mathf.Abs(sy.x) + Mathf.Abs(sz.x),
                Mathf.Abs(sx.y) + Mathf.Abs(sy.y) + Mathf.Abs(sz.y),
                Mathf.Abs(sx.z) + Mathf.Abs(sy.z) + Mathf.Abs(sz.z));
            var tb = new Bounds(c, ext * 2f);
            if (!hasAny) { localB = tb; hasAny = true; }
            else localB.Encapsulate(tb);
        }
        if (!hasAny) return;
        float h = Mathf.Max(0.05f, localB.size.y);
        float s = Mathf.Clamp(targetHeight / h, 0.05f, 12.0f);
        inst.transform.localScale = Vector3.one * s;
        // Ground exact bottom of local mesh cleanly onto y = 0 (zero floating roofs or sunken posts!)
        inst.transform.localPosition += new Vector3(0f, -localB.min.y * s, 0f);
    }

    private void BuildRopeAnchor(Material anchorMatOverride = null, Material cordMat = null, GameObject lanternPrefab = null, bool isEditorBuild = false)
    {
        float halfX = canopySize.x * 0.5f;
        float halfZ = canopySize.y * 0.5f;
        float anchorY = Mathf.Min(2.45f, canopyHeight - 1.10f);
        Vector3 anchorPos = new Vector3(halfX - 0.22f, anchorY, halfZ - 0.22f);

        // Slender vertical rope cord connecting the eave crossbeam down to the hanging lantern release
        var cord = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cord.name = "RopeCord";
        cord.transform.SetParent(transform, false);
        float cordLen = Mathf.Max(0.25f, canopyHeight - anchorY);
        cord.transform.localPosition = new Vector3(anchorPos.x, anchorY + cordLen * 0.5f, anchorPos.z);
        cord.transform.localScale = new Vector3(0.032f, cordLen * 0.5f, 0.032f);
        StripColliders(cord, isEditorBuild);
        if (cordMat != null) cord.GetComponent<Renderer>().sharedMaterial = cordMat;

        // Traditional crimson paper hanging lantern release target (matches Stage 1's native red lanterns!)
        var anchorGo = new GameObject("CanopyRopeAnchor");
        anchorGo.transform.SetParent(transform, false);
        anchorGo.transform.localPosition = anchorPos;

        Material lanternBodyMat = anchorMatOverride;
        if (lanternBodyMat == null)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            lanternBodyMat = new Material(lit) { color = new Color(0.84f, 0.24f, 0.12f, 1f) };
            if (lanternBodyMat.HasProperty("_EmissionColor"))
            {
                lanternBodyMat.EnableKeyword("_EMISSION");
                lanternBodyMat.SetColor("_EmissionColor", new Color(0.85f, 0.26f, 0.06f) * 1.15f);
            }
            if (!isEditorBuild) ownedRuntimeAssets.Add(lanternBodyMat);
        }

        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "LanternBody";
        body.transform.SetParent(anchorGo.transform, false);
        body.transform.localPosition = Vector3.zero;
        body.transform.localScale = new Vector3(0.30f, 0.24f, 0.30f);
        StripColliders(body, isEditorBuild);
        body.GetComponent<Renderer>().sharedMaterial = lanternBodyMat;

        var topCap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        topCap.name = "LanternCapTop";
        topCap.transform.SetParent(anchorGo.transform, false);
        topCap.transform.localPosition = Vector3.up * 0.21f;
        topCap.transform.localScale = new Vector3(0.22f, 0.03f, 0.22f);
        StripColliders(topCap, isEditorBuild);
        if (cordMat != null) topCap.GetComponent<Renderer>().sharedMaterial = cordMat;

        var botCap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        botCap.name = "LanternCapBot";
        botCap.transform.SetParent(anchorGo.transform, false);
        botCap.transform.localPosition = Vector3.down * 0.21f;
        botCap.transform.localScale = new Vector3(0.20f, 0.03f, 0.20f);
        StripColliders(botCap, isEditorBuild);
        if (cordMat != null) botCap.GetComponent<Renderer>().sharedMaterial = cordMat;

        var hitCol = anchorGo.AddComponent<SphereCollider>();
        hitCol.radius = 0.42f;
        hitCol.isTrigger = false;

        ropeAnchor = anchorGo.AddComponent<CanopyRopeAnchor>();
        ropeAnchor.BindCanopy(this);
    }
}
