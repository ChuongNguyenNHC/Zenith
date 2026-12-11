using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Automated visual & mechanical audit runner implementing scenario-unity-world-building Gate 6 & 8:
///   - Captures Level Gym overview & camera-boom doorway clearance metrics
///   - Captures all 7 Stage 2 bookmarks with Fog OFF (layout) and Fog ON (look)
///   - Audits every frame for blank/black/white/magenta pixels & records mesh/triangle counts
///   - Writes Docs/Stage2_Sunburn_World_Audit.md with objective pass/warn/fail verdict
/// </summary>
public static class Stage2SunburnVisualAudit
{
    private const string CaptureDir = "Logs/Stage2-Captures";
    private const string AuditReportPath = "Docs/Stage2_Sunburn_World_Audit.md";

    private struct FrameCheck
    {
        public string Name;
        public string FilePath;
        public float MeanLuma;
        public float MagentaFraction;
        public float MeanSaturation;
        public bool Passed;
    }

    [MenuItem("Zenith/Stage 2 Sunburn/Run Visual & World Audit")]
    public static void CaptureAllMenu()
    {
        CaptureAllInternal();
    }

    public static void CaptureAllFromCli()
    {
        CaptureAllInternal();
        Debug.Log("[Stage2SunburnVisualAudit] CLI visual & world audit completed.");
    }

    private static void CaptureAllInternal()
    {
        Directory.CreateDirectory(CaptureDir);
        Directory.CreateDirectory("Docs");

        var sb = new StringBuilder();
        sb.AppendLine("# Stage 2: Xích Nhật Cốc — World-Building Audit Verdict");
        sb.AppendLine();
        sb.AppendLine($"Generated: `{DateTime.Now:yyyy-MM-dd HH:mm:ss}` | Unity `{Application.unityVersion}` | Seed `{Stage2ZoneManifest.RecipeSeed}`");
        sb.AppendLine();

        // 1. Gym Audit (Arch camera boom clip check + captures)
        sb.AppendLine("## 1. Level Gym (`Stage2_SunburnGym.unity`) — Camera Boom & Metrics");
        sb.AppendLine();
        if (File.Exists(Stage2ZoneManifest.GymScenePath))
        {
            Scene gym = EditorSceneManager.OpenScene(Stage2ZoneManifest.GymScenePath, OpenSceneMode.Single);
            var gymFrames = new List<FrameCheck>();
            gymFrames.Add(CaptureCameraView("gym_overview", new Vector3(18f, 18f, -26f), new Vector3(2f, 2f, 4f), 60f));
            gymFrames.Add(CaptureCameraView("gym_arches", new Vector3(8f, 4.2f, 2.5f), new Vector3(8f, 2.2f, 14f), 62f));

            // Measure ThirdPersonCamera boom (5.0m, 20 deg) clip fraction across all 4 arches
            sb.AppendLine("| Arch Name | Size (W × H) | Camera Boom Clip Fraction | Status |");
            sb.AppendLine("|---|---|---|---|");
            string[] archNames = { "Arch_1.4x2.4m_Tight", "Arch_2.0x3.0m_Marginal", "Arch_2.5x3.2m_Stage2Min", "Arch_3.5x4.0m_MainGate" };
            foreach (string an in archNames)
            {
                GameObject arch = GameObject.Find(an);
                if (arch == null) continue;
                float clipFrac = MeasureDoorCameraClipFraction(arch.transform.position, arch.transform.forward);
                string status = an.Contains("Stage2Min") || an.Contains("MainGate")
                    ? (clipFrac < 0.35f ? "PASS" : "WARN")
                    : "Reference";
                sb.AppendLine($"| `{an}` | From name | `{clipFrac * 100f:0.0}%` | **{status}** |");
            }
            sb.AppendLine();
            AppendFrameTable(sb, gymFrames);
            _ = gym;
        }

        // 2. Stage 2 Full World Audit (Fog OFF Layout + Fog ON Look + Scene Stats)
        sb.AppendLine("## 2. Stage 2: Xích Nhật Cốc (`Stage2_SunburnRidge.unity`)");
        sb.AppendLine();
        if (File.Exists(Stage2ZoneManifest.Stage2ScenePath))
        {
            Scene stage2 = EditorSceneManager.OpenScene(Stage2ZoneManifest.Stage2ScenePath, OpenSceneMode.Single);
            Terrain terrain = Object.FindAnyObjectByType<Terrain>();
            int meshCount = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude).Length;
            int totalTris = EstimateSceneTriangles();
            int missingScripts = CountMissingScripts(stage2);
            int errorShaders = CountErrorShaders();

            sb.AppendLine($"- **TerrainData:** `{(terrain != null && terrain.terrainData != null ? $"{terrain.terrainData.heightmapResolution}×{terrain.terrainData.heightmapResolution}, patch={terrain.terrainData.detailResolutionPerPatch}, layers={terrain.terrainData.terrainLayers.Length}" : "MISSING")}`");
            sb.AppendLine($"- **Renderers / Estimated Mesh Triangles:** `{meshCount}` MeshRenderers, `~{totalTris:N0}` triangles");
            sb.AppendLine($"- **Missing Scripts / Magenta Error Shaders:** `{missingScripts}` / `{errorShaders}`");
            sb.AppendLine($"- **Fog Baseline:** `fog={RenderSettings.fog}`, `mode={RenderSettings.fogMode}`, `density={RenderSettings.fogDensity:0.0000}`, `color=#{ColorUtility.ToHtmlStringRGB(RenderSettings.fogColor)}`");
            sb.AppendLine();

            bool origFog = RenderSettings.fog;
            var fogOffFrames = new List<FrameCheck>();
            var fogOnFrames = new List<FrameCheck>();

            float SampleY(float x, float z) => terrain != null ? terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y : 0f;

            // Fog OFF pass (layout clarity)
            RenderSettings.fog = false;
            foreach (var bm in Stage2ZoneManifest.VisualBookmarks)
            {
                Vector3 camPos = new Vector3(bm.AnchorXZ.x, SampleY(bm.AnchorXZ.x, bm.AnchorXZ.y) + bm.OffsetFromGround.y, bm.AnchorXZ.y);
                Vector3 lookAt = new Vector3(bm.LookAtXZ.x, SampleY(bm.LookAtXZ.x, bm.LookAtXZ.y) + bm.LookAtHeightOffset, bm.LookAtXZ.y);
                fogOffFrames.Add(CaptureCameraView($"{bm.Name}_fogOff", camPos, lookAt, bm.IsAerial ? 55f : 62f));
            }

            // Fog ON pass (atmosphere look)
            RenderSettings.fog = true;
            foreach (var bm in Stage2ZoneManifest.VisualBookmarks)
            {
                Vector3 camPos = new Vector3(bm.AnchorXZ.x, SampleY(bm.AnchorXZ.x, bm.AnchorXZ.y) + bm.OffsetFromGround.y, bm.AnchorXZ.y);
                Vector3 lookAt = new Vector3(bm.LookAtXZ.x, SampleY(bm.LookAtXZ.x, bm.LookAtXZ.y) + bm.LookAtHeightOffset, bm.LookAtXZ.y);
                fogOnFrames.Add(CaptureCameraView($"{bm.Name}_fogOn", camPos, lookAt, bm.IsAerial ? 55f : 62f));
            }

            RenderSettings.fog = origFog;

            sb.AppendLine("### Fog-OFF Layout Sheet");
            sb.AppendLine();
            AppendFrameTable(sb, fogOffFrames);

            sb.AppendLine("### Fog-ON Atmosphere Sheet");
            sb.AppendLine();
            AppendFrameTable(sb, fogOnFrames);

            // Saturation delta check between Fog-OFF and Fog-ON aerial vs eye-level (critique.md Gate 5)
            if (fogOffFrames.Count == fogOnFrames.Count && fogOffFrames.Count > 0)
            {
                var offAerial = fogOffFrames[fogOffFrames.Count - 1];
                var onAerial = fogOnFrames[fogOnFrames.Count - 1];
                var offEye = fogOffFrames[0];
                var onEye = fogOnFrames[0];
                sb.AppendLine("### Atmosphere Fog Delta Check (`critique.md` Section 5)");
                sb.AppendLine($"- Aerial saturation: `{offAerial.MeanSaturation:0.000}` (fog off) → `{onAerial.MeanSaturation:0.000}` (fog on)");
                sb.AppendLine($"- Eye-level Spawn saturation delta: `{Mathf.Abs(offEye.MeanSaturation - onEye.MeanSaturation):0.000}`");
                sb.AppendLine();
            }
            // Extra close-up enemy camp & summit portal captures
            var campFrames = new List<FrameCheck>();
            campFrames.Add(CaptureCameraView("s2_z2_camp_enemies", new Vector3(-118f, SampleY(-118f, -84f) + 3.6f, -84f), new Vector3(-111f, SampleY(-111f, -74f) + 1.2f, -74f), 58f));
            campFrames.Add(CaptureCameraView("s2_z6_vanguard_portal", new Vector3(16f, SampleY(16f, 158f) + 5.8f, 158f), new Vector3(0f, SampleY(0f, 184f) + 2.2f, 184f), 60f));
            sb.AppendLine("### Stage 2 Live Encounters & Summit Portal");
            sb.AppendLine();
            AppendFrameTable(sb, campFrames);
        }

        // 3. Connected Campaign Hub & Stage 1 Visual Audit
        sb.AppendLine("## 3. Connected Campaign Hub (`ZenithUnity`) & Stage 1 (`Stage1_MountainForest`)");
        sb.AppendLine();
        var campaignFrames = new List<FrameCheck>();
        if (File.Exists("Assets/ZenithUnity.unity"))
        {
            Scene dojo = EditorSceneManager.OpenScene("Assets/ZenithUnity.unity", OpenSceneMode.Single);
            campaignFrames.Add(CaptureCameraView("dojo_campaign_hub", new Vector3(0f, 5.2f, -10.5f), new Vector3(0f, 2.0f, 6.0f), 68f));
            campaignFrames.Add(CaptureCameraView("dojo_stage2_gate", new Vector3(2.2f, 2.6f, -1.5f), new Vector3(10.8f, 2.2f, 0f), 62f));
            sb.AppendLine($"- **ZenithUnity Missing Scripts / Error Shaders:** `{CountMissingScripts(dojo)}` / `{CountErrorShaders()}`");
        }
        if (File.Exists("Assets/Scenes/Stage1_MountainForest.unity"))
        {
            Scene s1 = EditorSceneManager.OpenScene("Assets/Scenes/Stage1_MountainForest.unity", OpenSceneMode.Single);
            campaignFrames.Add(CaptureCameraView("stage1_gate_camp", new Vector3(12f, 6.5f, -124f), new Vector3(18f, 3.5f, -112f), 60f));
            campaignFrames.Add(CaptureCameraView("stage1_summit_stage2gate", new Vector3(-4f, 26.5f, 162f), new Vector3(6f, 23.5f, 178f), 62f));
            sb.AppendLine($"- **Stage1_MountainForest Missing Scripts / Error Shaders:** `{CountMissingScripts(s1)}` / `{CountErrorShaders()}`");
        }
        sb.AppendLine();
        AppendFrameTable(sb, campaignFrames);

        File.WriteAllText(AuditReportPath, sb.ToString(), Encoding.UTF8);
        Debug.Log($"[Stage2SunburnVisualAudit] Wrote audit report: {AuditReportPath}");
    }

    private static float MeasureDoorCameraClipFraction(Vector3 archCenter, Vector3 archForward)
    {
        const int samples = 9;
        int blocked = 0;
        Vector3 pivotBase = archCenter + Vector3.up * 1.45f;
        for (int i = 0; i < samples; i++)
        {
            float yawOffset = Mathf.Lerp(-32f, 32f, i / (float)(samples - 1));
            Vector3 backDir = Quaternion.Euler(20f, yawOffset, 0f) * (-archForward.normalized);
            if (Physics.SphereCast(pivotBase, 0.22f, backDir, out _, Stage2ZoneManifest.CameraBoomDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                blocked++;
            }
        }
        return blocked / (float)samples;
    }

    private static FrameCheck CaptureCameraView(string name, Vector3 pos, Vector3 lookAt, float fov)
    {
        const int width = 960;
        const int height = 540;
        string path = Path.Combine(CaptureDir, $"{name}.png");

        var camGo = new GameObject($"AuditCam_{name}");
        var cam = camGo.AddComponent<Camera>();
        cam.transform.position = pos;
        cam.transform.LookAt(lookAt);
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.2f;
        cam.farClipPlane = 900f;
        cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        cam.backgroundColor = RenderSettings.fogColor;

        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);

        RenderTexture prev = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();

        byte[] png = tex.EncodeToPNG();
        File.WriteAllBytes(path, png);

        Color32[] px = tex.GetPixels32();
        double lumaSum = 0;
        double satSum = 0;
        int magentaCount = 0;
        for (int i = 0; i < px.Length; i += 4)
        {
            float r = px[i].r / 255f;
            float g = px[i].g / 255f;
            float b = px[i].b / 255f;
            lumaSum += 0.299 * r + 0.587 * g + 0.114 * b;
            float maxC = Mathf.Max(r, Mathf.Max(g, b));
            float minC = Mathf.Min(r, Mathf.Min(g, b));
            satSum += maxC > 0.001f ? (maxC - minC) / maxC : 0f;
            if (r > 0.85f && g < 0.12f && b > 0.85f) magentaCount++;
        }

        int sampled = Mathf.Max(1, px.Length / 4);
        float meanLuma = (float)(lumaSum / sampled);
        float meanSat = (float)(satSum / sampled);
        float magFrac = magentaCount / (float)sampled;

        cam.targetTexture = null;
        RenderTexture.active = prev;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo);

        bool pass = meanLuma > 0.04f && meanLuma < 0.96f && magFrac < 0.001f;
        return new FrameCheck
        {
            Name = name,
            FilePath = path,
            MeanLuma = meanLuma,
            MagentaFraction = magFrac,
            MeanSaturation = meanSat,
            Passed = pass
        };
    }

    private static void AppendFrameTable(StringBuilder sb, List<FrameCheck> frames)
    {
        sb.AppendLine("| Capture | Mean Luma | Mean Sat | Magenta % | Verdict |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var f in frames)
        {
            sb.AppendLine($"| `{f.Name}.png` | `{f.MeanLuma:0.000}` | `{f.MeanSaturation:0.000}` | `{f.MagentaFraction * 100f:0.00}%` | **{(f.Passed ? "PASS" : "FAIL")}** |");
        }
        sb.AppendLine();
    }

    private static int EstimateSceneTriangles()
    {
        int total = 0;
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude))
        {
            if (mf.sharedMesh != null) total += mf.sharedMesh.triangles.Length / 3;
        }
        return total;
    }

    private static int CountMissingScripts(Scene scene)
    {
        int missing = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject);
            }
        }
        return missing;
    }

    private static int CountErrorShaders()
    {
        int bad = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            var mats = r.sharedMaterials;
            if (mats == null) continue;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || mats[i].shader == null || mats[i].shader.name.Contains("Error") || mats[i].shader.name == "Standard")
                {
                    bad++;
                }
            }
        }
        return bad;
    }
}
