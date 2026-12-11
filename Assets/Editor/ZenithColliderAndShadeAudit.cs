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
/// Full PhysX collider & Sunburn shade diagnostic across every playable Zenith scene.
/// Detects invisible walls, domed flattened-cylinder CapsuleColliders, oversized BoxColliders,
/// mid-air surfaces above terrain, and shade-raycast coverage gaps.
/// </summary>
public static class ZenithColliderAndShadeAudit
{
    private static readonly string[] ScenePaths =
    {
        "Assets/ZenithUnity.unity",
        "Assets/Scenes/Stage1_MountainForest.unity",
        "Assets/Scenes/Stage2_SunburnGym.unity",
        "Assets/Scenes/Stage2_SunburnRidge.unity",
        "Assets/Scenes/LavaBossArena.unity"
    };

    [MenuItem("Zenith/Diagnostics/Audit All Colliders And Stage 2 Shade")]
    public static void RunMenu() => RunInternal();

    public static void RunFromCli() => RunInternal();

    private static void RunInternal()
    {
        var sb = new StringBuilder();
        sb.AppendLine("================ ZENITH COLLIDER & SHADE AUDIT ================");

        foreach (string path in ScenePaths)
        {
            if (!File.Exists(path)) continue;
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Physics.SyncTransforms();

            sb.AppendLine($"\n--- SCENE: {path} ---");
            AuditPlayer(sb);
            AuditSceneColliders(sb, scene);

            if (path.EndsWith("Stage2_SunburnRidge.unity", StringComparison.OrdinalIgnoreCase))
            {
                AuditStage2AirStepsAndShade(sb);
            }
        }

        string report = sb.ToString();
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/collider_shade_audit.txt", report, Encoding.UTF8);
        Debug.Log(report);
    }

    private static void AuditPlayer(StringBuilder sb)
    {
        var pc = Object.FindAnyObjectByType<PlayerController>();
        if (pc == null) { sb.AppendLine("  Player: NONE"); return; }
        var cc = pc.GetComponent<CharacterController>();
        var anim = pc.GetComponentInChildren<Animator>();
        sb.AppendLine($"  Player pos={pc.transform.position} scale={pc.transform.lossyScale} animRootMotion={(anim != null ? anim.applyRootMotion.ToString() : "null")}");
        if (cc != null)
        {
            sb.AppendLine($"  Player CC: center={cc.center} h={cc.height} r={cc.radius} step={cc.stepOffset} skin={cc.skinWidth} boundsMinY={cc.bounds.min.y:0.00} boundsMaxY={cc.bounds.max.y:0.00}");
        }
        foreach (var col in pc.GetComponentsInChildren<Collider>(true))
        {
            if (col == cc) continue;
            sb.AppendLine($"  Player child collider: {GetPath(col.transform)} type={col.GetType().Name} trigger={col.isTrigger} enabled={col.enabled} boundsSize={col.bounds.size}");
        }
    }

    private static void AuditSceneColliders(StringBuilder sb, Scene scene)
    {
        var cols = Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude);
        int oversized = 0;
        int invisible = 0;
        int totalNonTrigger = 0;

        foreach (var col in cols)
        {
            if (col == null || !col.enabled || col.isTrigger) continue;
            if (col is TerrainCollider || col is CharacterController) continue;
            totalNonTrigger++;

            Renderer ownRend = col.GetComponent<Renderer>();
            Bounds? visBounds = null;
            if (ownRend != null && ownRend.enabled)
            {
                visBounds = ownRend.bounds;
            }
            else
            {
                var childRends = col.GetComponentsInChildren<Renderer>(false);
                if (childRends.Length > 0)
                {
                    Bounds b = childRends[0].bounds;
                    for (int i = 1; i < childRends.Length; i++) b.Encapsulate(childRends[i].bounds);
                    visBounds = b;
                }
            }

            Bounds cb = col.bounds;
            if (!visBounds.HasValue)
            {
                invisible++;
                sb.AppendLine($"  [INVISIBLE_COLLIDER] {GetPath(col.transform)} ({col.GetType().Name}) center={cb.center} size={cb.size}");
                continue;
            }

            Bounds vb = visBounds.Value;
            bool badY = cb.size.y > vb.size.y * 1.45f + 0.45f;
            bool badX = cb.size.x > vb.size.x * 1.45f + 0.45f;
            bool badZ = cb.size.z > vb.size.z * 1.45f + 0.45f;
            if (badX || badY || badZ)
            {
                oversized++;
                sb.AppendLine($"  [OVERSIZED_COLLIDER] {GetPath(col.transform)} ({col.GetType().Name}) colSize={cb.size} vs visSize={vb.size} colCenter={cb.center} visCenter={vb.center} localScale={col.transform.localScale}");
            }
        }

        sb.AppendLine($"  Summary: nonTriggerColliders={totalNonTrigger}, oversized={oversized}, invisible={invisible}");
    }

    private static void AuditStage2AirStepsAndShade(StringBuilder sb)
    {
        Terrain terrain = Object.FindAnyObjectByType<Terrain>();
        if (terrain == null) return;

        float GroundY(float x, float z) => terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;

        sb.AppendLine("\n  [AIR-STEP SURFACE SCAN: Road & Zone Centers (drop ray from +35m down)]");
        Vector2[] probes =
        {
            new Vector2(0f, -162f), // Z1 Spawn
            new Vector2(0f, -155f), // Z1 Gate
            new Vector2(-12.5f, -162.5f), // Z1 West Pergola
            new Vector2(-114f, -76f), // Z2 Center
            new Vector2(-125f, -85f), // Z2 Teahouse
            new Vector2(-116f, 42f), // Z3 Center
            new Vector2(0f, 46f), // Z4 Center
            new Vector2(122f, 34f), // Z5 Center
            new Vector2(0f, 138f), // Z6 Approach
            new Vector2(0f, 148f), // Z6 Outer Rim
            new Vector2(0f, 158f), // Z6 Mid Dais
            new Vector2(0f, 170f), // Z6 Center
            new Vector2(12f, 170f), // Z6 Inner Dais East
            new Vector2(-18f, 170f), // Z6 Outer Dais West
        };

        foreach (var p in probes)
        {
            float gy = GroundY(p.x, p.y);
            var hits = Physics.RaycastAll(new Vector3(p.x, gy + 35f, p.y), Vector3.down, 45f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => b.point.y.CompareTo(a.point.y));
            var hitDesc = new List<string>();
            foreach (var h in hits)
            {
                if (h.collider is TerrainCollider) continue;
                float above = h.point.y - gy;
                hitDesc.Add($"{h.collider.name}({h.collider.GetType().Name})@+{above:0.00}m");
            }
            if (hitDesc.Count > 0)
            {
                sb.AppendLine($"    XZ=({p.x:0.0},{p.y:0.0}) terrainY={gy:0.00} => {string.Join(" | ", hitDesc)}");
            }
        }

        // Shade audit with real Stage 2 Directional Light
        Light sun = RenderSettings.sun;
        Vector3 toSun = sun != null ? (-sun.transform.forward).normalized : Vector3.up;
        sb.AppendLine($"\n  [SHADE SENSOR PROBE: Sun={(sun != null ? sun.name : "NULL")} rot={(sun != null ? sun.transform.eulerAngles.ToString() : "N/A")} toSun={toSun}]");

        // Compute ground shadow offset for a 3.6m high object
        Vector3 sunForward = sun != null ? sun.transform.forward.normalized : Vector3.down;
        Vector2 shadowShift36 = new Vector2(sunForward.x, sunForward.z) * (3.6f / Mathf.Max(0.1f, -sunForward.y));
        sb.AppendLine($"  3.6m roof ground shadow shift XZ = ({shadowShift36.x:0.00}, {shadowShift36.y:0.00})");

        (string label, Vector2 xz)[] shadeSpots =
        {
            ("Z1_UnderWestPergolaCenter", new Vector2(-12.5f, -162.5f)),
            ("Z1_WestPergolaGroundShadowCenter", new Vector2(-12.5f, -162.5f) + shadowShift36),
            ("Z1_WestPergolaGroundShadowFarEdge", new Vector2(-12.5f, -162.5f) + shadowShift36 * 1.25f),
            ("Z1_UnderNorthPergolaCenter", new Vector2(0f, -140f)),
            ("Z1_SunGateGroundShadow", new Vector2(0f, -155f) + shadowShift36 * 1.4f),
            ("Z2_TeahouseGroundShadow", new Vector2(-125f, -85f) + shadowShift36 * 1.15f),
            ("Z2_UnderSouthPergola", new Vector2(-107.5f, -90f)),
            ("Z3_Arch0GroundShadow", new Vector2(-125f, 15f) + shadowShift36 * 1.15f),
            ("Z4_PavilionInterior", new Vector2(-17.5f, 47.5f)),
            ("Z4_PavilionGroundShadow", new Vector2(-17.5f, 47.5f) + shadowShift36 * 1.2f),
            ("Z6_OpenMidDais", new Vector2(0f, 158f)),
            ("Z1_OpenSunSpawn", new Vector2(0f, -162f)),
        };

        foreach (var s in shadeSpots)
        {
            float gy = GroundY(s.xz.x, s.xz.y);
            string hFeet = ProbeRay(new Vector3(s.xz.x, gy + 0.20f, s.xz.y), toSun, 400f);
            string hWaist = ProbeRay(new Vector3(s.xz.x, gy + 0.95f, s.xz.y), toSun, 400f);
            string hOldBug = ProbeRay(new Vector3(s.xz.x, gy + 2.15f, s.xz.y), toSun, 120f);
            string hUp = ProbeRay(new Vector3(s.xz.x, gy + 0.95f, s.xz.y), Vector3.up, 9.0f);
            sb.AppendLine($"    {s.label,-34} XZ=({s.xz.x:0.0},{s.xz.y:0.0}) | feet(+0.2)={hFeet} | waist(+0.95)={hWaist} | OLD(+2.15)={hOldBug} | up={hUp}");
        }
    }

    private static string ProbeRay(Vector3 origin, Vector3 dir, float dist)
    {
        if (Physics.Raycast(origin, dir, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
        {
            return $"{hit.collider.name}({hit.distance:0.1}m)";
        }
        return "SUN";
    }

    private static string GetPath(Transform t)
    {
        var names = new List<string>();
        while (t != null) { names.Add(t.name); t = t.parent; }
        names.Reverse();
        return string.Join("/", names);
    }
}
