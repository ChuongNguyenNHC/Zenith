using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Marker placed on exact triangle-accurate non-convex MeshColliders living on dedicated
/// non-colliding ShadeLayer (Layer 30). Mirrors shadow-casting trees, canopies, roofs, arches,
/// and boulders 1:1 with the exact triangles URP renders into the real-time directional shadow map,
/// without ever colliding physically with Player, Enemies, Camera, or Projectiles.
/// </summary>
[DisallowMultipleComponent]
public sealed class SunShadeMeshCaster : MonoBehaviour
{
    public const int ShadeLayer = 30;
    public const int ShadeLayerMask = 1 << ShadeLayer;
    public const int NonShadeMask = ~ShadeLayerMask;

    private static bool sceneHookRegistered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticsForDomainReloadOff()
    {
        // EnterPlayModeOptions.DisableDomainReload keeps static fields across Play sessions while
        // Unity resets the Physics layer matrix back to DynamicsManager.asset — always re-apply!
        sceneHookRegistered = false;
        EnsureLayerCollisionsIgnored();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void EnsureLayerCollisionsIgnored()
    {
        for (int other = 0; other < 32; other++)
        {
            Physics.IgnoreLayerCollision(ShadeLayer, other, true);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterSceneSanitizer()
    {
        EnsureLayerCollisionsIgnored();
        if (!sceneHookRegistered)
        {
            sceneHookRegistered = true;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }
        SanitizeActiveSceneColliders(SceneManager.GetActiveScene());
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureLayerCollisionsIgnored();
        SanitizeActiveSceneColliders(scene);
    }

    private void Awake()
    {
        EnsureLayerCollisionsIgnored();
        if (gameObject.layer != ShadeLayer)
        {
            gameObject.layer = ShadeLayer;
        }

        // Guard against legacy atmospheric Sunbeam quads (11x44x1) accidentally cloned as ShadeMeshes.
        if (IsErroneousSunbeamQuadProxy())
        {
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
        }
    }

    private bool IsErroneousSunbeamQuadProxy()
    {
        var mc = GetComponent<MeshCollider>();
        if (mc == null || mc.sharedMesh == null) return false;
        Vector3 s = transform.lossyScale;
        return mc.sharedMesh.name == "Quad" &&
               Mathf.Abs(s.y) > 25f &&
               Mathf.Abs(s.z) <= 1.5f;
    }

    /// <summary>
    /// Runtime safety pass guaranteeing:
    /// 1) Layer 30 never collides with any actor CharacterController.
    /// 2) Transparent atmospheric Sunbeams never cast fake shade or act as ShadeMesh blockers.
    /// 3) Static prop BoxColliders whose child visual meshes were offset (detached invisible walls,
    ///    e.g., Waystone_Zone1Plaza/Rubble 2.79m off-center on the road) are refit tightly to their mesh.
    /// </summary>
    public static void SanitizeActiveSceneColliders(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        EnsureLayerCollisionsIgnored();

        // 1. Exclude ShadeLayer directly on every CharacterController in the scene
        var controllers = FindObjectsByType<CharacterController>(FindObjectsInactive.Include);
        for (int i = 0; i < controllers.Length; i++)
        {
            var cc = controllers[i];
            if (cc != null && cc.gameObject.scene == scene)
            {
                cc.excludeLayers |= ShadeLayerMask;
            }
        }

        // 2. Disable any legacy Sunbeam quad ShadeMesh proxies & strip ShadowCastingMode from Sunbeam visuals
        var casters = FindObjectsByType<SunShadeMeshCaster>(FindObjectsInactive.Include);
        for (int i = 0; i < casters.Length; i++)
        {
            var c = casters[i];
            if (c == null || c.gameObject.scene != scene) continue;
            if (c.gameObject.layer != ShadeLayer) c.gameObject.layer = ShadeLayer;
            if (c.IsErroneousSunbeamQuadProxy())
            {
                var col = c.GetComponent<Collider>();
                if (col != null) col.enabled = false;
            }
        }

        var renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
        for (int i = 0; i < renderers.Length; i++)
        {
            var r = renderers[i];
            if (r == null || r.gameObject.scene != scene) continue;
            if (IsAtmosphericSunbeamTransform(r.transform) && r.shadowCastingMode != ShadowCastingMode.Off)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // 3. Refit detached or bloated static prop BoxColliders (eliminates invisible road blockers!)
        Physics.SyncTransforms();
        var boxes = FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude);
        for (int i = 0; i < boxes.Length; i++)
        {
            BoxCollider box = boxes[i];
            if (box == null || !box.enabled || box.isTrigger || box.gameObject.scene != scene) continue;
            if (box.gameObject.layer == ShadeLayer) continue;
            if (box.GetComponent<Renderer>() != null) continue;
            if (box.GetComponentInParent<PlayerController>() != null ||
                box.GetComponentInParent<DesertEnemyController>() != null ||
                box.GetComponentInParent<SunShadeCanopy>() != null ||
                box.GetComponentInParent<MapBoundaryClamp>() != null ||
                box.GetComponentInParent<WaterJarInteractable>() != null ||
                box.GetComponentInParent<LootChest>() != null ||
                box.GetComponentInParent<BonfireWaystoneInteractable>() != null)
            {
                continue;
            }

            var childRends = box.GetComponentsInChildren<Renderer>(false);
            if (childRends == null || childRends.Length == 0) continue;

            Bounds vb = childRends[0].bounds;
            bool hasMeshRend = false;
            for (int rIdx = 0; rIdx < childRends.Length; rIdx++)
            {
                Renderer cr = childRends[rIdx];
                if (cr == null || !cr.enabled || cr is ParticleSystemRenderer || cr is TrailRenderer) continue;
                if (!hasMeshRend)
                {
                    vb = cr.bounds;
                    hasMeshRend = true;
                }
                else
                {
                    vb.Encapsulate(cr.bounds);
                }
            }
            if (!hasMeshRend) continue;
            // Safety guard: never refit against a gigantic combined-batch bounds volume
            if (vb.size.x > 30f || vb.size.y > 30f || vb.size.z > 30f) continue;

            Bounds cb = box.bounds;
            float offsetXZ = Vector2.Distance(new Vector2(cb.center.x, cb.center.z), new Vector2(vb.center.x, vb.center.z));
            float offsetY = Mathf.Abs(cb.center.y - vb.center.y);
            bool isDetached = offsetXZ > 0.35f || offsetY > 0.50f;
            bool isOversized = cb.size.x > vb.size.x * 1.40f + 0.35f ||
                               cb.size.y > vb.size.y * 1.40f + 0.35f ||
                               cb.size.z > vb.size.z * 1.40f + 0.35f;

            if (isDetached || isOversized)
            {
                RefitBoxColliderToChildMeshes(box, vb, isDetached, isOversized);
            }
        }
        Physics.SyncTransforms();
    }

    public static bool IsAtmosphericSunbeamTransform(Transform t)
    {
        Transform cur = t;
        while (cur != null)
        {
            string n = cur.name;
            if (n.IndexOf("Sunbeam", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("RayPlane", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("SunRay", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("LightShaft", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("LivingWorldAtmosphere", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            cur = cur.parent;
        }
        return false;
    }

    private static void RefitBoxColliderToChildMeshes(BoxCollider box, Bounds visualWorldBounds, bool isDetached, bool isOversized)
    {
        var filters = box.GetComponentsInChildren<MeshFilter>(false);
        bool anyStaticBatched = false;
        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter mf = filters[i];
            if (mf == null || mf.sharedMesh == null) continue;
            var r = mf.GetComponent<Renderer>();
            if (r == null || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer) continue;
            if (r.isPartOfStaticBatch ||
                mf.sharedMesh.name.StartsWith("Combined Mesh", System.StringComparison.OrdinalIgnoreCase))
            {
                anyStaticBatched = true;
                break;
            }
        }

        // If child meshes were static-batched at runtime, mf.sharedMesh is the scene-wide Combined Mesh (~400m)!
        // Renderer.bounds (visualWorldBounds) remains accurate per-object — safely move center onto visualWorldBounds
        // and shrink (never expand!) collider size using the per-object Renderer bounds.
        if (anyStaticBatched)
        {
            box.center = box.transform.InverseTransformPoint(visualWorldBounds.center);
            if (isOversized)
            {
                Vector3 lossy = box.transform.lossyScale;
                float sx = Mathf.Max(0.01f, Mathf.Abs(lossy.x));
                float sy = Mathf.Max(0.01f, Mathf.Abs(lossy.y));
                float sz = Mathf.Max(0.01f, Mathf.Abs(lossy.z));
                Vector3 maxLocal = new Vector3(visualWorldBounds.size.x / sx, visualWorldBounds.size.y / sy, visualWorldBounds.size.z / sz);
                box.size = new Vector3(
                    Mathf.Min(box.size.x, maxLocal.x),
                    Mathf.Min(box.size.y, maxLocal.y),
                    Mathf.Min(box.size.z, maxLocal.z));
            }
            return;
        }

        bool hasBounds = false;
        Bounds localBounds = default;
        Matrix4x4 rootWorldToLocal = box.transform.worldToLocalMatrix;

        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter mf = filters[i];
            if (mf == null || mf.sharedMesh == null) continue;
            var r = mf.GetComponent<Renderer>();
            if (r == null || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer) continue;

            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 toRoot = rootWorldToLocal * mf.transform.localToWorldMatrix;
            Vector3 c = mb.center;
            Vector3 e = mb.extents;

            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 corner = toRoot.MultiplyPoint3x4(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                if (!hasBounds)
                {
                    localBounds = new Bounds(corner, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    localBounds.Encapsulate(corner);
                }
            }
        }

        if (!hasBounds || localBounds.size.sqrMagnitude < 0.0001f) return;
        // Hard invariant guard: never allow a refit to blow up a prop collider past its visible bounds
        if (localBounds.size.x > 25f || localBounds.size.y > 25f || localBounds.size.z > 25f) return;

        box.center = localBounds.center;
        if (isOversized || !isDetached)
        {
            box.size = localBounds.size;
        }
        else
        {
            box.size = Vector3.Min(box.size, localBounds.size);
        }
    }
}
