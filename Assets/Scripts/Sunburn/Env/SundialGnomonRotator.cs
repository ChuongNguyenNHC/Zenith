using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Monumental rotating Sundial Gnomon (Kim Nhat Quy) for Zone 6 (Thien Dinh Dai) and Zone 5 Wind Banner.
/// Rotates smoothly around Y casting both real URP directional shadows and a solid overhead shade blade
/// directly detected by SunExposureSensor with zero baked trigger volumes.
/// </summary>
public sealed class SundialGnomonRotator : MonoBehaviour
{
    [Header("Rotation")]
    [SerializeField] private float degreesPerSecond = 18.0f; // full 360° every 20s
    [SerializeField] private float bladeLength = 18.0f;
    [SerializeField] private float bladeWidth = 4.2f;
    [SerializeField] private float bladeHeightY = 4.6f;
    [SerializeField] private float obeliskHeight = 22.0f;
    [SerializeField] private bool buildMonumentGeometry = true;

    public float CurrentYawDeg { get; private set; }
    public Transform BladeTransform => bladeRoot;

    [SerializeField] private Transform bladeRoot;
    private readonly List<UnityEngine.Object> ownedRuntimeAssets = new List<UnityEngine.Object>();

    public void Configure(float degPerSec, float length, float width, float heightY, float obeliskH, bool buildGeo = true)
    {
        degreesPerSecond = degPerSec;
        bladeLength = Mathf.Max(6f, length);
        bladeWidth = Mathf.Max(2.5f, width);
        bladeHeightY = Mathf.Max(3.4f, heightY);
        obeliskHeight = Mathf.Max(6f, obeliskH);
        buildMonumentGeometry = buildGeo;

        if (bladeRoot != null)
        {
            var arm = bladeRoot.Find("GnomonShadeArm");
            if (arm != null)
            {
                arm.localPosition = new Vector3(0f, bladeHeightY, bladeLength * 0.5f);
                arm.localScale = new Vector3(bladeWidth, 0.42f, bladeLength);
            }
            var sail = bladeRoot.Find("GnomonCrimsonSail");
            if (sail != null)
            {
                sail.localPosition = new Vector3(0f, bladeHeightY + 0.30f, bladeLength * 0.55f);
                sail.localScale = new Vector3(bladeWidth * 0.85f, 0.14f, bladeLength * 0.82f);
            }
        }
    }

    public void BuildForEditor(Material stoneMat, Material bronzeMat, Material bannerMat)
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(transform.GetChild(i).gameObject);
        }
        bladeRoot = null;
        BuildGeometryInternal(stoneMat, bronzeMat, bannerMat, isEditorBuild: true);
    }

    private void Awake()
    {
        if (buildMonumentGeometry) EnsureGeometry();
        else if (bladeRoot == null) bladeRoot = transform;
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
        Step(Time.deltaTime);
    }

    public void Step(float dt)
    {
        if (dt <= 0f) return;
        CurrentYawDeg = Mathf.Repeat(CurrentYawDeg + degreesPerSecond * dt, 360f);
        if (bladeRoot != null)
        {
            bladeRoot.localRotation = Quaternion.Euler(0f, CurrentYawDeg, 0f);
        }
    }

    public void SetYawImmediate(float yawDeg)
    {
        CurrentYawDeg = Mathf.Repeat(yawDeg, 360f);
        if (bladeRoot != null)
        {
            bladeRoot.localRotation = Quaternion.Euler(0f, CurrentYawDeg, 0f);
        }
        Physics.SyncTransforms();
    }

    private void EnsureGeometry()
    {
        if (bladeRoot != null) return;

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material stoneMat = new Material(lit) { color = new Color(0.58f, 0.42f, 0.30f, 1f) };
        Material bronzeMat = new Material(lit) { color = new Color(0.74f, 0.54f, 0.24f, 1f) };
        if (bronzeMat.HasProperty("_Metallic")) bronzeMat.SetFloat("_Metallic", 0.78f);
        Material bannerMat = new Material(lit) { color = new Color(0.68f, 0.18f, 0.12f, 1f) };
        ownedRuntimeAssets.Add(stoneMat);
        ownedRuntimeAssets.Add(bronzeMat);
        ownedRuntimeAssets.Add(bannerMat);
        BuildGeometryInternal(stoneMat, bronzeMat, bannerMat, isEditorBuild: false);
    }

    private void BuildGeometryInternal(Material stoneMat, Material bronzeMat, Material bannerMat, bool isEditorBuild)
    {
        // Tall static summit landmark spire (visible from Zone 1 Spawn -> dot >= 0.70 sightline!)
        var obelisk = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obelisk.name = "SundialObeliskSpire";
        obelisk.transform.SetParent(transform, false);
        obelisk.transform.localPosition = new Vector3(0f, obeliskHeight * 0.5f, 0f);
        obelisk.transform.localScale = new Vector3(2.8f, obeliskHeight, 2.8f);
        var oRend = obelisk.GetComponent<Renderer>();
        oRend.sharedMaterial = stoneMat;
        oRend.shadowCastingMode = ShadowCastingMode.On;

        // Golden solar crown ring atop the obelisk (unmistakable landmark silhouette)
        var crown = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        crown.name = "SolarCrownRing";
        crown.transform.SetParent(transform, false);
        crown.transform.localPosition = new Vector3(0f, obeliskHeight + 1.4f, 0f);
        crown.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        crown.transform.localScale = new Vector3(5.2f, 0.45f, 5.2f);
        if (isEditorBuild) DestroyImmediate(crown.GetComponent<Collider>()); else Destroy(crown.GetComponent<Collider>());
        crown.GetComponent<Renderer>().sharedMaterial = bronzeMat;

        // Rotating shade blade root
        var rotObj = new GameObject("RotatingShadowBlade");
        rotObj.transform.SetParent(transform, false);
        bladeRoot = rotObj.transform;

        // Wide elevated bronze-and-cloth gnomon arm casting moving shadow over the arena floor
        var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
        arm.name = "GnomonShadeArm";
        arm.transform.SetParent(bladeRoot, false);
        arm.transform.localPosition = new Vector3(0f, bladeHeightY, bladeLength * 0.5f);
        arm.transform.localScale = new Vector3(bladeWidth, 0.42f, bladeLength);
        var armRend = arm.GetComponent<Renderer>();
        armRend.sharedMaterial = bronzeMat;
        armRend.shadowCastingMode = ShadowCastingMode.On;

        // Crimson cloth sail hanging slightly along edges for dramatic visual movement
        var sail = GameObject.CreatePrimitive(PrimitiveType.Cube);
        sail.name = "GnomonCrimsonSail";
        sail.transform.SetParent(bladeRoot, false);
        sail.transform.localPosition = new Vector3(0f, bladeHeightY + 0.30f, bladeLength * 0.55f);
        sail.transform.localScale = new Vector3(bladeWidth * 0.85f, 0.14f, bladeLength * 0.82f);
        if (isEditorBuild) DestroyImmediate(sail.GetComponent<Collider>()); else Destroy(sail.GetComponent<Collider>());
        sail.GetComponent<Renderer>().sharedMaterial = bannerMat;
    }
}
