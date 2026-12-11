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
    public float DegreesPerSecond => degreesPerSecond;
    public Transform BladeTransform => bladeRoot;

    public void SetRotationSpeed(float degPerSec)
    {
        degreesPerSecond = Mathf.Max(0f, degPerSec);
    }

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
        void StripCol(GameObject g)
        {
            var c = g.GetComponent<Collider>();
            if (c == null) return;
            if (isEditorBuild) DestroyImmediate(c);
            else Destroy(c);
        }

        // Stepped Imperial Solar Stele base plinth (solid anchor at obelisk center)
        var basePlinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
        basePlinth.name = "ObeliskPedestalBase";
        basePlinth.transform.SetParent(transform, false);
        basePlinth.transform.localPosition = new Vector3(0f, 0.55f, 0f);
        basePlinth.transform.localScale = new Vector3(4.2f, 1.10f, 4.2f);
        basePlinth.GetComponent<Renderer>().sharedMaterial = bannerMat;
        basePlinth.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;

        var baseCollar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseCollar.name = "ObeliskPedestalGoldTrim";
        baseCollar.transform.SetParent(transform, false);
        baseCollar.transform.localPosition = new Vector3(0f, 1.24f, 0f);
        baseCollar.transform.localScale = new Vector3(3.65f, 0.28f, 3.65f);
        StripCol(baseCollar);
        baseCollar.GetComponent<Renderer>().sharedMaterial = bronzeMat;

        // Tall tapered multi-tier summit landmark spire (visible from Zone 1 Spawn -> dot >= 0.70 sightline!)
        var obelisk = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obelisk.name = "SundialObeliskSpire";
        obelisk.transform.SetParent(transform, false);
        obelisk.transform.localPosition = new Vector3(0f, obeliskHeight * 0.5f, 0f);
        obelisk.transform.localScale = new Vector3(2.55f, obeliskHeight, 2.55f);
        var oRend = obelisk.GetComponent<Renderer>();
        oRend.sharedMaterial = stoneMat;
        oRend.shadowCastingMode = ShadowCastingMode.On;

        // Upper tapered tier & crimson-gold temple relief ribs so spire reads as carved monument, never a plain box
        float upperH = obeliskHeight * 0.42f;
        var upperSpire = GameObject.CreatePrimitive(PrimitiveType.Cube);
        upperSpire.name = "ObeliskUpperTier";
        upperSpire.transform.SetParent(transform, false);
        upperSpire.transform.localPosition = new Vector3(0f, obeliskHeight * 0.79f, 0f);
        upperSpire.transform.localScale = new Vector3(1.95f, upperH, 1.95f);
        StripCol(upperSpire);
        upperSpire.GetComponent<Renderer>().sharedMaterial = stoneMat;

        // 5 burnished Imperial Gold temple collar bands wrapping the stele
        int ringCount = obeliskHeight >= 20f ? 5 : 3;
        for (int i = 0; i < ringCount; i++)
        {
            float t = (i + 1f) / (ringCount + 1f);
            float y = obeliskHeight * t;
            float w = Mathf.Lerp(3.05f, 2.35f, t);
            var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
            band.name = $"ObeliskGoldBand_{i}";
            band.transform.SetParent(transform, false);
            band.transform.localPosition = new Vector3(0f, y, 0f);
            band.transform.localScale = new Vector3(w, 0.34f, w);
            StripCol(band);
            band.GetComponent<Renderer>().sharedMaterial = bronzeMat;
        }

        // 4 inlaid vertical vermilion temple lacquer ribs along the 4 faces
        for (int f = 0; f < 4; f++)
        {
            float yaw = f * 90f;
            var rib = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rib.name = $"ObeliskCrimsonInlay_{f}";
            rib.transform.SetParent(transform, false);
            rib.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            rib.transform.localPosition = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, obeliskHeight * 0.48f, 1.30f);
            rib.transform.localScale = new Vector3(0.55f, obeliskHeight * 0.78f, 0.14f);
            StripCol(rib);
            rib.GetComponent<Renderer>().sharedMaterial = bannerMat;
        }

        // Golden capstone & double orthogonal Solar Armillary Crown atop the obelisk (unmistakable landmark silhouette!)
        var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cap.name = "ObeliskGoldCapstone";
        cap.transform.SetParent(transform, false);
        cap.transform.localPosition = new Vector3(0f, obeliskHeight + 0.32f, 0f);
        cap.transform.localScale = new Vector3(3.15f, 0.56f, 3.15f);
        StripCol(cap);
        cap.GetComponent<Renderer>().sharedMaterial = bronzeMat;

        var crown = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        crown.name = "SolarCrownRing";
        crown.transform.SetParent(transform, false);
        crown.transform.localPosition = new Vector3(0f, obeliskHeight + 2.8f, 0f);
        crown.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        crown.transform.localScale = new Vector3(5.8f, 0.32f, 5.8f);
        StripCol(crown);
        crown.GetComponent<Renderer>().sharedMaterial = bronzeMat;

        var crownCross = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        crownCross.name = "SolarCrownRing_Cross";
        crownCross.transform.SetParent(transform, false);
        crownCross.transform.localPosition = new Vector3(0f, obeliskHeight + 2.8f, 0f);
        crownCross.transform.localRotation = Quaternion.Euler(90f, 90f, 0f);
        crownCross.transform.localScale = new Vector3(4.6f, 0.28f, 4.6f);
        StripCol(crownCross);
        crownCross.GetComponent<Renderer>().sharedMaterial = bannerMat;

        var sunCore = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sunCore.name = "SolarCrownCoreOrb";
        sunCore.transform.SetParent(transform, false);
        sunCore.transform.localPosition = new Vector3(0f, obeliskHeight + 2.8f, 0f);
        sunCore.transform.localScale = Vector3.one * 2.15f;
        StripCol(sunCore);
        sunCore.GetComponent<Renderer>().sharedMaterial = bronzeMat;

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

        // Sculpted crimson cloth war-sail + gilded spear tip finial on the rotating gnomon arm
        var sail = GameObject.CreatePrimitive(PrimitiveType.Cube);
        sail.name = "GnomonCrimsonSail";
        sail.transform.SetParent(bladeRoot, false);
        sail.transform.localPosition = new Vector3(0f, bladeHeightY + 0.30f, bladeLength * 0.54f);
        sail.transform.localScale = new Vector3(bladeWidth * 0.82f, 0.16f, bladeLength * 0.84f);
        StripCol(sail);
        sail.GetComponent<Renderer>().sharedMaterial = bannerMat;

        var tipFinial = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tipFinial.name = "GnomonGoldFinial";
        tipFinial.transform.SetParent(bladeRoot, false);
        tipFinial.transform.localPosition = new Vector3(0f, bladeHeightY + 0.12f, bladeLength + 0.85f);
        tipFinial.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        tipFinial.transform.localScale = new Vector3(1.55f, 0.52f, 1.55f);
        StripCol(tipFinial);
        tipFinial.GetComponent<Renderer>().sharedMaterial = bronzeMat;
    }
}
