using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Builds and wires the Volcanic Boss Arena Portal in Assets/ZenithUnity.unity
/// without modifying teammate Chest, Skill Learning, or Inventory systems.
/// </summary>
public static class BossPortalSetup
{
    private const string DojoScenePath = "Assets/ZenithUnity.unity";
    private const string HeaderFontPath = "Assets/UI/Fonts/BarlowCondensed-ExtraBold SDF.asset";
    private const string BodyFontPath = "Assets/UI/Fonts/BeVietnamPro-SemiBold SDF.asset";
    private const string SkewFrameSpritePath = "Assets/UI/Art/UI_Button_SkewFrame.png";
    private const string SkewMaskSpritePath = "Assets/UI/Art/UI_Button_SkewMask.png";
    private const string KeycapSpritePath = "Assets/UI/Art/UI_Keycap_Frame.png";
    private const string BrushDividerSpritePath = "Assets/UI/Art/UI_Brush_Divider.png";

    private const string KayKitDir = "Assets/Boss/Environment/KayKit/";
    private const string BossMatDir = "Assets/Boss/VFX/Materials/";

    [MenuItem("Zenith/Setup/Wire Dojo Boss Portal")]
    public static void WireDojoPortalMenu()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        WireDojoPortal();
    }

    public static void WireDojoPortalBatchmode()
    {
        try
        {
            WireDojoPortal();
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }

    public static void WireDojoPortal()
    {
        Scene dojo = EditorSceneManager.OpenScene(DojoScenePath, OpenSceneMode.Single);
        if (Object.FindAnyObjectByType<PlayerController>() == null)
        {
            throw new InvalidOperationException("PlayerController missing in ZenithUnity.");
        }

        WireBossArenaPortalInOpenScene();
        EnsureBuildSettingsOrder();

        EditorSceneManager.MarkSceneDirty(dojo);
        if (!EditorSceneManager.SaveScene(dojo)) throw new IOException("Failed to save " + DojoScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[BossPortalSetup] ZenithUnity wired cleanly with BossArenaPortal.");
    }

    public static BossArenaPortalInteractable WireBossArenaPortalInOpenScene()
    {
        foreach (var existing in Object.FindObjectsByType<BossArenaPortalInteractable>(FindObjectsInactive.Include))
        {
            Object.DestroyImmediate(existing.gameObject);
        }
        var oldNamed = GameObject.Find("BossArenaPortal");
        if (oldNamed != null) Object.DestroyImmediate(oldNamed);

        // North edge of Dojo (Wall_North is at Z = 12), opposite player spawn (0, 0, 0),
        // clear of RiggedSuFu, LootChests, and sparring dummies
        var portalRoot = new GameObject("BossArenaPortal");
        portalRoot.transform.position = new Vector3(0f, 0f, 10.95f);
        portalRoot.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

        var stoneMat = AssetDatabase.LoadAssetAtPath<Material>(BossMatDir + "KayKit_VolcanicStone.mat")
            ?? AssetDatabase.LoadAssetAtPath<Material>(BossMatDir + "Basalt.mat");
        var basaltMat = AssetDatabase.LoadAssetAtPath<Material>(BossMatDir + "Basalt.mat") ?? stoneMat;
        var bannerMat = AssetDatabase.LoadAssetAtPath<Material>(BossMatDir + "KayKit_CrimsonBanner.mat");
        var ironMat = AssetDatabase.LoadAssetAtPath<Material>(BossMatDir + "KayKit_TorchIron.mat");
        var lavaCrustMat = AssetDatabase.LoadAssetAtPath<Material>(BossMatDir + "Lava crust.mat");
        var emberMat = AssetDatabase.LoadAssetAtPath<Material>(BossMatDir + "Embers.mat");
        var flameMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/VFX/Materials/Rising flame.mat");

        for (int side = -1; side <= 1; side += 2)
        {
            PlaceKayKitProp(portalRoot.transform, $"PortalPillar_{(side < 0 ? "L" : "R")}", "pillar_decorated", stoneMat,
                portalRoot.transform.TransformPoint(new Vector3(side * 1.95f, 0f, 0f)), 4.1f, 0f);

            PlaceKayKitProp(portalRoot.transform, $"PortalBanner_{(side < 0 ? "L" : "R")}", "banner_red", bannerMat,
                portalRoot.transform.TransformPoint(new Vector3(side * 2.75f, 1.45f, -0.45f)), 2.25f, 180f);

            PlaceKayKitProp(portalRoot.transform, $"PortalRubble_{(side < 0 ? "L" : "R")}", "rubble_large", stoneMat,
                portalRoot.transform.TransformPoint(new Vector3(side * 2.55f, 0f, 0.25f)), 0.55f, side * 34f);

            var torchPos = portalRoot.transform.TransformPoint(new Vector3(side * 1.55f, 2.05f, 0.35f));
            PlaceKayKitProp(portalRoot.transform, $"PortalTorch_{(side < 0 ? "L" : "R")}", "torch_mounted", ironMat,
                torchPos, 1.05f, 180f);

            if (flameMat != null)
            {
                CreateFlameParticles(portalRoot.transform, $"TorchFlame_{(side < 0 ? "L" : "R")}",
                    torchPos + Vector3.up * 0.85f + Vector3.back * 0.14f, flameMat);
            }
        }

        var lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lintel.name = "PortalLintel";
        Object.DestroyImmediate(lintel.GetComponent<Collider>());
        lintel.transform.SetParent(portalRoot.transform, false);
        lintel.transform.localPosition = new Vector3(0f, 3.78f, 0f);
        lintel.transform.localScale = new Vector3(4.65f, 0.42f, 0.78f);
        var lintelRenderer = lintel.GetComponent<Renderer>();
        if (basaltMat != null) lintelRenderer.sharedMaterial = basaltMat;

        var seam = GameObject.CreatePrimitive(PrimitiveType.Cube);
        seam.name = "PortalMoltenSeam";
        Object.DestroyImmediate(seam.GetComponent<Collider>());
        seam.transform.SetParent(portalRoot.transform, false);
        seam.transform.localPosition = new Vector3(0f, 3.55f, 0.34f);
        seam.transform.localScale = new Vector3(3.45f, 0.08f, 0.16f);
        var seamRenderer = seam.GetComponent<Renderer>();
        if (lavaCrustMat != null) seamRenderer.sharedMaterial = lavaCrustMat;

        var threshold = GameObject.CreatePrimitive(PrimitiveType.Cube);
        threshold.name = "PortalThresholdPlate";
        Object.DestroyImmediate(threshold.GetComponent<Collider>());
        threshold.transform.SetParent(portalRoot.transform, false);
        threshold.transform.localPosition = new Vector3(0f, 0.025f, 0.25f);
        threshold.transform.localScale = new Vector3(3.55f, 0.05f, 1.35f);
        var thresholdRenderer = threshold.GetComponent<Renderer>();
        if (lavaCrustMat != null) thresholdRenderer.sharedMaterial = lavaCrustMat;

        var lightGo = new GameObject("PortalEmberLight");
        lightGo.transform.SetParent(portalRoot.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 2.2f, 0.85f);
        var ptLight = lightGo.AddComponent<Light>();
        ptLight.type = LightType.Point;
        ptLight.color = new Color(1.0f, 0.36f, 0.12f);
        ptLight.range = 8.5f;
        ptLight.intensity = 5.5f;

        if (emberMat != null)
        {
            var psGo = new GameObject("PortalRisingEmbers");
            psGo.transform.SetParent(portalRoot.transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.45f, 0.2f);
            psGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 2.1f;
            main.startSpeed = 0.85f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.startColor = new Color(1f, 0.44f, 0.14f, 0.9f);
            main.maxParticles = 40;

            var emission = ps.emission;
            emission.rateOverTime = 14f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.8f, 0.45f, 0.3f);

            var overLife = ps.colorOverLifetime;
            overLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.82f, 0.35f), 0f),
                    new GradientColorKey(new Color(0.95f, 0.28f, 0.06f), 0.55f),
                    new GradientColorKey(new Color(0.45f, 0.05f, 0.02f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.15f),
                    new GradientAlphaKey(0.75f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                });
            overLife.color = grad;

            psGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = emberMat;
        }

        var interactable = portalRoot.AddComponent<BossArenaPortalInteractable>();
        interactable.ConfigureAssets(
            LoadRequired<TMP_FontAsset>(HeaderFontPath),
            LoadRequired<TMP_FontAsset>(BodyFontPath),
            LoadRequired<Sprite>(KeycapSpritePath),
            LoadRequired<Sprite>(SkewFrameSpritePath),
            LoadRequired<Sprite>(SkewMaskSpritePath),
            LoadRequired<Sprite>(BrushDividerSpritePath));

        EditorUtility.SetDirty(interactable);
        EditorUtility.SetDirty(portalRoot);
        return interactable;
    }

    private static void PlaceKayKitProp(Transform parent, string name, string fbxName, Material mat, Vector3 worldPos, float height, float yaw)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KayKitDir + fbxName + ".fbx");
        if (prefab == null)
        {
            Debug.LogWarning($"[BossPortalSetup] Missing KayKit prop: {fbxName}");
            return;
        }

        var root = new GameObject(name);
        root.transform.SetParent(parent, true);
        root.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));

        var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
        var renderers = visual.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            var bounds = renderers[0].bounds;
            foreach (var r in renderers)
            {
                bounds.Encapsulate(r.bounds);
                if (mat != null)
                {
                    r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
                }
            }
            visual.transform.localScale *= height / Mathf.Max(0.001f, bounds.size.y);
            bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            visual.transform.position += new Vector3(worldPos.x - bounds.center.x, worldPos.y - bounds.min.y, worldPos.z - bounds.center.z);
        }
    }

    private static void CreateFlameParticles(Transform parent, string name, Vector3 worldPos, Material flameMat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, true);
        go.transform.position = worldPos;
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 0.65f;
        main.startSpeed = 0.55f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.22f);
        main.startColor = new Color(1f, 0.56f, 0.16f, 0.85f);
        main.maxParticles = 24;

        var emission = ps.emission;
        emission.rateOverTime = 14f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.045f;

        var overLife = ps.colorOverLifetime;
        overLife.enabled = true;
        overLife.color = new Gradient
        {
            colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.7f, 0.16f, 0.04f), 1f) },
            alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
        };

        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = flameMat;
    }

    private static void EnsureBuildSettingsOrder()
    {
        string[] required =
        {
            "Assets/Scenes/MainMenu.unity",
            "Assets/ZenithUnity.unity",
            "Assets/Scenes/LavaBossArena.unity"
        };

        var existing = EditorBuildSettings.scenes.ToList();
        var others = existing.Where(s => !required.Contains(s.path)).ToList();

        EditorBuildSettings.scenes = required
            .Select(path => new EditorBuildSettingsScene(path, true))
            .Concat(others)
            .ToArray();
    }

    private static T LoadRequired<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) throw new FileNotFoundException("Missing required Ink & Ember asset: " + path);
        return asset;
    }
}
