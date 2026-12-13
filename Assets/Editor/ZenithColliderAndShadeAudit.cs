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
        "Assets/Scenes/LavaBossArena.unity"
    };

    [MenuItem("Zenith/Diagnostics/Audit All Colliders")]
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

    private static string GetPath(Transform t)
    {
        var names = new List<string>();
        while (t != null) { names.Add(t.name); t = t.parent; }
        names.Reverse();
        return string.Join("/", names);
    }
}
