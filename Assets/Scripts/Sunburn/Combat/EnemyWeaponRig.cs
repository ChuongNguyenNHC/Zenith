using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Mounts distinct 3D weapons onto an enemy's Humanoid hand bones (RightHand + optional LeftHand
/// for Twin Daggers) with zero collider interference, drives active weapon slash trails, and
/// emits burning Hyper-Armor / steel Blade-Guard visual feedback.
/// </summary>
public sealed class EnemyWeaponRig : MonoBehaviour
{
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("Weapon Configuration")]
    [SerializeField] private EnemyWeaponKind weaponKind = EnemyWeaponKind.SteelSword;
    [SerializeField] private GameObject primaryWeaponPrefab;
    [SerializeField] private GameObject offhandWeaponPrefab;
    [SerializeField] private Material weaponMaterial;

    public EnemyWeaponKind WeaponKind => weaponKind;
    public int MountedWeaponCount => mountedWeapons.Count;
    public bool HasActiveTrail => trails.Count > 0 && trails[0] != null && trails[0].emitting;
    public IReadOnlyList<GameObject> MountedWeapons => mountedWeapons;

    private readonly List<GameObject> mountedWeapons = new List<GameObject>(2);
    private readonly List<TrailRenderer> trails = new List<TrailRenderer>(2);
    private readonly List<Renderer> weaponRenderers = new List<Renderer>(4);
    private readonly List<UnityEngine.Object> runtimeOwned = new List<UnityEngine.Object>(6);
    private MaterialPropertyBlock mpb;
    private bool initialized;

    public void Configure(EnemyWeaponKind kind, GameObject primaryPrefab = null, GameObject offhandPrefab = null, Material mat = null)
    {
        weaponKind = kind;
        if (primaryPrefab != null) primaryWeaponPrefab = primaryPrefab;
        if (offhandPrefab != null) offhandWeaponPrefab = offhandPrefab;
        if (mat != null) weaponMaterial = mat;
    }

    private void Start()
    {
        EnsureWeaponsMounted();
    }

    public void EnsureWeaponsMounted()
    {
        if (initialized) return;
        initialized = true;
        mpb = new MaterialPropertyBlock();

        // Collect any pre-baked weapon children placed by Editor wiring first
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform t = children[i];
            if (t == null) continue;
            if (t.name.StartsWith("EnemyWeapon_"))
            {
                mountedWeapons.Add(t.gameObject);
                StripAllColliders(t.gameObject);
                CacheWeaponRenderersAndTrail(t.gameObject);
            }
        }

        if (mountedWeapons.Count > 0)
        {
            SetTrailEmitting(false);
            return;
        }

        // Runtime mount (for spawned test enemies or dynamically created units)
        Animator anim = GetComponentInChildren<Animator>();
        Transform rightHand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
        Transform leftHand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftHand) : null;

        if (rightHand == null) rightHand = transform;
        if (leftHand == null) leftHand = transform;

        MountSingleWeapon(rightHand, "EnemyWeapon_Right", primaryWeaponPrefab, isOffhand: false, hasHumanoidHand: rightHand != transform);
        if (weaponKind == EnemyWeaponKind.TwinDaggers)
        {
            MountSingleWeapon(leftHand, "EnemyWeapon_Left", offhandWeaponPrefab != null ? offhandWeaponPrefab : primaryWeaponPrefab, isOffhand: true, hasHumanoidHand: leftHand != transform);
        }

        SetTrailEmitting(false);
    }

    public void SetTrailEmitting(bool emitting)
    {
        for (int i = 0; i < trails.Count; i++)
        {
            if (trails[i] != null)
            {
                trails[i].emitting = emitting;
            }
        }
    }

    public void SetWeaponGlow(Color emissionColor, float intensity)
    {
        if (mpb == null) mpb = new MaterialPropertyBlock();
        Color hdr = emissionColor * intensity;
        for (int i = 0; i < weaponRenderers.Count; i++)
        {
            Renderer r = weaponRenderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(mpb);
            mpb.SetColor(EmissionColorId, hdr);
            r.SetPropertyBlock(mpb);
        }
    }

    public void ClearWeaponGlow()
    {
        SetWeaponGlow(Color.black, 0f);
    }

    private void MountSingleWeapon(Transform hand, string objName, GameObject prefab, bool isOffhand, bool hasHumanoidHand)
    {
        GameObject weaponGo;
        if (prefab != null)
        {
            weaponGo = Instantiate(prefab, hand, false);
            weaponGo.name = objName;
        }
        else
        {
            weaponGo = BuildFallbackWeaponMesh(hand, objName, weaponKind);
        }

        StripAllColliders(weaponGo);
        ApplyWeaponTransform(weaponGo.transform, weaponKind, isOffhand, hasHumanoidHand);

        Material mat = weaponMaterial != null ? weaponMaterial : CreateRuntimeWeaponMaterial(weaponKind);
        if (mat != null)
        {
            foreach (var r in weaponGo.GetComponentsInChildren<Renderer>(true))
            {
                if (r is TrailRenderer) continue;
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }

        mountedWeapons.Add(weaponGo);
        CacheWeaponRenderersAndTrail(weaponGo);
    }

    private void CacheWeaponRenderersAndTrail(GameObject weaponGo)
    {
        foreach (var r in weaponGo.GetComponentsInChildren<Renderer>(true))
        {
            if (r is TrailRenderer existingTrail)
            {
                trails.Add(existingTrail);
            }
            else
            {
                weaponRenderers.Add(r);
            }
        }

        if (weaponGo.GetComponentInChildren<TrailRenderer>(true) == null)
        {
            var tipGo = new GameObject("WeaponSlashTrail");
            tipGo.transform.SetParent(weaponGo.transform, false);
            tipGo.transform.localPosition = GetTrailTipLocalOffset(weaponKind);

            var tr = tipGo.AddComponent<TrailRenderer>();
            tr.time = weaponKind == EnemyWeaponKind.TwinDaggers ? 0.13f : (weaponKind == EnemyWeaponKind.SteelSword ? 0.18f : 0.22f);
            tr.minVertexDistance = 0.05f;
            tr.startWidth = weaponKind == EnemyWeaponKind.TwinDaggers ? 0.10f : (weaponKind == EnemyWeaponKind.SteelSword ? 0.19f : 0.30f);
            tr.endWidth = 0.0f;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.emitting = false;

            Shader trailShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var trailMat = new Material(trailShader);
            Color trailColor = GetTrailColor(weaponKind);
            if (trailMat.HasProperty("_Color")) trailMat.SetColor("_Color", Color.white);
            runtimeOwned.Add(trailMat);
            tr.sharedMaterial = trailMat;

            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(trailColor, 0f), new GradientColorKey(trailColor * 0.55f, 1f) },
                new[] { new GradientAlphaKey(0.86f, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = grad;
            trails.Add(tr);
        }
    }

    public static void ApplyWeaponTransform(Transform t, EnemyWeaponKind kind, bool isOffhand, bool hasHumanoidHand)
    {
        if (!hasHumanoidHand)
        {
            t.localPosition = new Vector3(isOffhand ? -0.42f : 0.42f, 1.05f, 0.35f);
            t.localRotation = Quaternion.Euler(25f, 0f, 0f);
            t.localScale = Vector3.one * GetWeaponScale(kind);
            return;
        }

        switch (kind)
        {
            case EnemyWeaponKind.TwinDaggers:
                t.localPosition = new Vector3(isOffhand ? -0.02f : 0.02f, 0.05f, 0.04f);
                t.localRotation = isOffhand ? Quaternion.Euler(85f, 180f, 15f) : Quaternion.Euler(85f, 0f, -15f);
                t.localScale = Vector3.one * 0.72f;
                break;
            case EnemyWeaponKind.SteelSword:
                t.localPosition = new Vector3(0.02f, 0.06f, 0.03f);
                t.localRotation = Quaternion.Euler(82f, 0f, -8f);
                t.localScale = Vector3.one * 0.92f;
                break;
            case EnemyWeaponKind.HeavyGreatAxe:
            case EnemyWeaponKind.HeavyWarHammer:
                t.localPosition = new Vector3(0.03f, 0.07f, 0.04f);
                t.localRotation = Quaternion.Euler(80f, 15f, -10f);
                t.localScale = Vector3.one * 1.18f;
                break;
        }
    }

    private static float GetWeaponScale(EnemyWeaponKind kind)
    {
        return kind == EnemyWeaponKind.TwinDaggers ? 0.72f
            : (kind == EnemyWeaponKind.SteelSword ? 0.92f : 1.18f);
    }

    private static Vector3 GetTrailTipLocalOffset(EnemyWeaponKind kind)
    {
        return kind switch
        {
            EnemyWeaponKind.TwinDaggers => new Vector3(0f, 0.55f, 0f),
            EnemyWeaponKind.SteelSword => new Vector3(0f, 1.05f, 0f),
            _ => new Vector3(0f, 1.25f, 0f)
        };
    }

    private static Color GetTrailColor(EnemyWeaponKind kind)
    {
        return kind switch
        {
            EnemyWeaponKind.TwinDaggers => new Color(0.42f, 0.92f, 0.74f, 0.90f),
            EnemyWeaponKind.SteelSword => new Color(0.98f, 0.93f, 0.76f, 0.92f),
            _ => new Color(1.00f, 0.34f, 0.14f, 0.95f)
        };
    }

    private GameObject BuildFallbackWeaponMesh(Transform parent, string objName, EnemyWeaponKind kind)
    {
        var root = new GameObject(objName);
        root.transform.SetParent(parent, false);

        var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
        blade.name = "Blade";
        blade.transform.SetParent(root.transform, false);
        StripAllColliders(blade);

        switch (kind)
        {
            case EnemyWeaponKind.TwinDaggers:
                blade.transform.localPosition = new Vector3(0f, 0.28f, 0f);
                blade.transform.localScale = new Vector3(0.06f, 0.52f, 0.12f);
                break;
            case EnemyWeaponKind.SteelSword:
                blade.transform.localPosition = new Vector3(0f, 0.52f, 0f);
                blade.transform.localScale = new Vector3(0.06f, 1.02f, 0.14f);
                break;
            default:
                blade.transform.localPosition = new Vector3(0f, 0.58f, 0f);
                blade.transform.localScale = new Vector3(0.11f, 1.18f, 0.11f);
                var head = GameObject.CreatePrimitive(PrimitiveType.Cube);
                head.name = "HeavyHead";
                head.transform.SetParent(root.transform, false);
                head.transform.localPosition = new Vector3(0f, 1.05f, 0f);
                head.transform.localScale = new Vector3(0.42f, 0.34f, 0.22f);
                StripAllColliders(head);
                break;
        }

        return root;
    }

    private Material CreateRuntimeWeaponMaterial(EnemyWeaponKind kind)
    {
        Shader urp = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(urp);
        Color baseCol = kind switch
        {
            EnemyWeaponKind.TwinDaggers => new Color(0.18f, 0.26f, 0.24f, 1f),
            EnemyWeaponKind.SteelSword => new Color(0.76f, 0.78f, 0.82f, 1f),
            EnemyWeaponKind.HeavyGreatAxe => new Color(0.26f, 0.22f, 0.20f, 1f),
            _ => new Color(0.36f, 0.24f, 0.16f, 1f)
        };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.75f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.62f);
        mat.EnableKeyword("_EMISSION");
        runtimeOwned.Add(mat);
        return mat;
    }

    public static void StripAllColliders(GameObject go)
    {
        if (go == null) return;
        var cols = go.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] == null) continue;
            if (Application.isPlaying) Destroy(cols[i]);
            else DestroyImmediate(cols[i]);
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < runtimeOwned.Count; i++)
        {
            if (runtimeOwned[i] != null) Destroy(runtimeOwned[i]);
        }
        runtimeOwned.Clear();
    }
}
