using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class CampaignSceneEditModeTests
{
    [Test]
    public void BuildSettings_IncludeOnlyReachableScenes()
    {
        var scenes = EditorBuildSettings.scenes;
        CollectionAssert.AreEqual(new[]
        {
            "Assets/Scenes/MainMenu.unity",
            "Assets/ZenithUnity.unity",
            "Assets/Scenes/Stage1_MountainForest.unity",
            "Assets/Scenes/LavaBossArena.unity"
        }, System.Array.ConvertAll(scenes, scene => scene.path));
        foreach (var scene in scenes)
        {
            Assert.IsTrue(scene.enabled && File.Exists(scene.path), scene.path);
            var opened = EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
            foreach (var root in opened.GetRootGameObjects())
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                Assert.Zero(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject), tr.name);
        }
    }

    [Test]
    public void GameplayScenes_NoOversizedSolidColliders()
    {
        string[] strictScenes =
        {
            "Assets/ZenithUnity.unity",
            "Assets/Scenes/LavaBossArena.unity",
            "Assets/Scenes/Stage1_MountainForest.unity"
        };

        foreach (string scenePath in strictScenes)
        {
            if (!File.Exists(scenePath)) continue;
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();

            foreach (var col in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
            {
                if (col == null || !col.enabled || col.isTrigger) continue;
                if (col is TerrainCollider || col is CharacterController) continue;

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

                if (!visBounds.HasValue) continue;
                Bounds cb = col.bounds;
                Bounds vb = visBounds.Value;

                Assert.LessOrEqual(cb.size.y, vb.size.y * 1.45f + 0.45f,
                    $"Oversized/domed Y collider on '{col.name}' ({col.GetType().Name}) in {scenePath}: colY={cb.size.y:0.00} vs visY={vb.size.y:0.00}.");
                Assert.LessOrEqual(cb.size.x, vb.size.x * 1.45f + 0.45f,
                    $"Oversized X collider on '{col.name}' ({col.GetType().Name}) in {scenePath}: colX={cb.size.x:0.00} vs visX={vb.size.x:0.00}.");
                Assert.LessOrEqual(cb.size.z, vb.size.z * 1.45f + 0.45f,
                    $"Oversized Z collider on '{col.name}' ({col.GetType().Name}) in {scenePath}: colZ={cb.size.z:0.00} vs visZ={vb.size.z:0.00}.");
            }
        }
    }
}
