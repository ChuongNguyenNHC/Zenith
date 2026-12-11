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

    public void BuildForEditor(Material woodMat, Material clothMat, Material trimMat, Material anchorMat)
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(transform.GetChild(i).gameObject);
        }
        canopyMeshTransform = null;
        shadeCollider = null;
        ropeAnchor = null;
        BuildGeometryInternal(woodMat, clothMat, trimMat, anchorMat, isEditorBuild: true);
        ApplyInitialState();
    }

    private void Awake()
    {
        EnsureGeometry();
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
        UIAudioHooks.Play(UISound.Confirm);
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

    private void EnsureGeometry()
    {
        if (canopyMeshTransform != null && shadeCollider != null)
        {
            deployedScale = savedDeployedScale.sqrMagnitude > 0.01f ? savedDeployedScale : new Vector3(canopySize.x, 0.10f, canopySize.y);
            rolledScale = savedRolledScale.sqrMagnitude > 0.01f ? savedRolledScale : new Vector3(canopySize.x, 0.24f, 0.32f);
            baseLocalPos = savedBaseLocalPos.sqrMagnitude > 0.01f ? savedBaseLocalPos : canopyMeshTransform.localPosition;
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

    private void BuildGeometryInternal(Material woodMat, Material clothMat, Material trimMat, Material anchorMat, bool isEditorBuild)
    {
        float halfX = canopySize.x * 0.5f;
        float halfZ = canopySize.y * 0.5f;

        if (buildSupportPosts)
        {
            // 4 corner timber posts spaced wide (>= 2.5m) so camera boom and player pass cleanly
            Vector3[] corners =
            {
                new Vector3(-halfX + 0.18f, canopyHeight * 0.5f, -halfZ + 0.18f),
                new Vector3( halfX - 0.18f, canopyHeight * 0.5f, -halfZ + 0.18f),
                new Vector3(-halfX + 0.18f, canopyHeight * 0.5f,  halfZ - 0.18f),
                new Vector3( halfX - 0.18f, canopyHeight * 0.5f,  halfZ - 0.18f),
            };
            for (int i = 0; i < corners.Length; i++)
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = $"TimberPost_{i}";
                post.transform.SetParent(transform, false);
                post.transform.localPosition = corners[i];
                post.transform.localScale = new Vector3(0.22f, canopyHeight * 0.5f, 0.22f);
                var r = post.GetComponent<Renderer>();
                r.sharedMaterial = woodMat;
                r.shadowCastingMode = ShadowCastingMode.On;
            }

            // Two horizontal crossbeams at roof edge
            for (int b = 0; b < 2; b++)
            {
                float zOff = b == 0 ? -halfZ + 0.18f : halfZ - 0.18f;
                var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                beam.name = $"CrossBeam_{b}";
                beam.transform.SetParent(transform, false);
                beam.transform.localPosition = new Vector3(0f, canopyHeight - 0.08f, zOff);
                beam.transform.localScale = new Vector3(canopySize.x + 0.35f, 0.16f, 0.18f);
                beam.GetComponent<Renderer>().sharedMaterial = woodMat;
            }
        }

        // Main overhead cloth canopy (solid non-trigger collider -> SunExposureSensor detects real shade!)
        var cloth = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cloth.name = "ShadeClothCanopy";
        cloth.transform.SetParent(transform, false);
        baseLocalPos = new Vector3(0f, canopyHeight + 0.06f, 0f);
        cloth.transform.localPosition = baseLocalPos;
        deployedScale = new Vector3(canopySize.x, 0.10f, canopySize.y);
        rolledScale = new Vector3(canopySize.x, 0.24f, 0.32f);
        savedBaseLocalPos = baseLocalPos;
        savedDeployedScale = deployedScale;
        savedRolledScale = rolledScale;
        cloth.transform.localScale = deployedScale;
        var clothRend = cloth.GetComponent<Renderer>();
        clothRend.sharedMaterial = clothMat;
        clothRend.shadowCastingMode = ShadowCastingMode.On;
        canopyMeshTransform = cloth.transform;
        shadeCollider = cloth.GetComponent<Collider>();

        // Decorative crimson banner trim along front edge
        var trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
        trim.name = "CrimsonTrim";
        trim.transform.SetParent(cloth.transform, false);
        trim.transform.localPosition = new Vector3(0f, -0.55f, 0.48f);
        trim.transform.localScale = new Vector3(1.0f, 1.4f, 0.04f);
        if (isEditorBuild) DestroyImmediate(trim.GetComponent<Collider>());
        else Destroy(trim.GetComponent<Collider>());
        trim.GetComponent<Renderer>().sharedMaterial = trimMat;

        if (!startDeployed && ropeAnchor == null)
        {
            BuildRopeAnchor(anchorMat);
        }
    }

    private void BuildRopeAnchor(Material anchorMatOverride = null)
    {
        float halfX = canopySize.x * 0.5f;
        float halfZ = canopySize.y * 0.5f;
        var anchorGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        anchorGo.name = "CanopyRopeAnchor";
        anchorGo.transform.SetParent(transform, false);
        anchorGo.transform.localPosition = new Vector3(halfX - 0.22f, Mathf.Min(2.35f, canopyHeight - 1.15f), halfZ - 0.22f);
        anchorGo.transform.localScale = Vector3.one * 0.48f;
        Material anchorMat = anchorMatOverride;
        if (anchorMat == null)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            anchorMat = new Material(lit) { color = new Color(0.95f, 0.68f, 0.20f, 1f) };
            if (anchorMat.HasProperty("_EmissionColor"))
            {
                anchorMat.EnableKeyword("_EMISSION");
                anchorMat.SetColor("_EmissionColor", new Color(0.85f, 0.36f, 0.08f) * 1.4f);
            }
            ownedRuntimeAssets.Add(anchorMat);
        }
        anchorGo.GetComponent<Renderer>().sharedMaterial = anchorMat;
        ropeAnchor = anchorGo.AddComponent<CanopyRopeAnchor>();
        ropeAnchor.BindCanopy(this);
    }
}
