using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class BossCinematicsPlayModeTests
{
    BossCinematicDirector director;
    LavaBossController boss;
    PlayerController player;
    ThirdPersonCamera cameraRig;

    [UnitySetUp]
    public IEnumerator Load()
    {
        Time.timeScale = 1;
        yield return SceneManager.LoadSceneAsync("LavaBossArena");
        yield return null;
        director = Object.FindAnyObjectByType<BossCinematicDirector>();
        Assert.IsNotNull(director);
        director.RunInTests = true;
        boss = director.boss;
        player = director.player;
        cameraRig = director.followCamera;
    }

    static IEnumerator Until(Func<bool> condition, float timeout = 8)
    {
        float deadline = Time.realtimeSinceStartup + timeout;
        while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsTrue(condition(), "Cinematic condition timed out.");
    }

    void Restored()
    {
        Assert.AreEqual(BossCinematicDirector.Moment.None, director.ActiveMoment);
        Assert.IsFalse(cameraRig.CinematicOverrideActive);
        Assert.IsFalse(player.IsCinematicLocked);
        Assert.IsFalse(boss.CinematicPaused);
        Assert.AreEqual(0, director.ImpactAlpha);
        Assert.AreEqual(0, director.LetterboxAmount);
        Assert.AreEqual(1, Time.timeScale);
    }

    [UnityTest]
    public IEnumerator EntranceFramesTitleAndSpaceSkipsWithoutOpeningPause()
    {
        director.PlayEntrance();
        Assert.IsTrue(player.IsCinematicLocked);
        float hp = boss.HP;
        float playerHp = player.GetComponent<PlayerHealth>().HP;
        boss.TakeHit(Vector3.forward, 4);
        player.GetComponent<PlayerHealth>().TakeDamage(50);
        Assert.AreEqual(hp, boss.HP);
        Assert.AreEqual(playerHp, player.GetComponent<PlayerHealth>().HP);
        yield return Until(() => director.Elapsed >= 1);
        Assert.IsTrue(cameraRig.CinematicOverrideActive);
        Assert.Greater(director.LetterboxAmount, .95f);
        Capture("Intro_Title");
        var keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            InputSystem.Update();
            yield return null;
            Restored();
            Assert.IsFalse(PauseMenuController.IsPaused);
            director.PlayEntrance();
            Assert.AreEqual(BossCinematicDirector.Moment.None, director.ActiveMoment, "Entrance is once per encounter.");
        }
        finally { InputSystem.RemoveDevice(keyboard); }
    }

    [UnityTest]
    public IEnumerator EntranceAndAwakeningPlayThroughAndPersistArenaEscalation()
    {
        director.PlayEntrance();
        yield return Until(() => director.ActiveMoment == BossCinematicDirector.Moment.None);
        Restored();
        boss.TakeCombatHit(Vector3.forward, 0, 500, 0, true, false);
        Assert.AreEqual(BossCinematicDirector.Moment.Awakening, director.ActiveMoment);
        yield return Until(() => director.Elapsed >= .8f);
        Assert.AreEqual(34, cameraRig.CurrentFov, .1f);
        Assert.AreEqual(BossCinematicDirector.Moment.Awakening, director.ActiveMoment);
        Capture("Phase2_CloseUp_3D");
        yield return Until(() => director.Escalated && director.Elapsed >= 2.1f);
        Assert.Greater(cameraRig.CurrentFov, 50);
        Assert.AreEqual(BossCinematicDirector.Moment.Awakening, director.ActiveMoment);
        Assert.Greater(director.LetterboxAmount, .9f);
        foreach (var floor in director.magmaFloor)
            Assert.IsTrue(floor.sharedMaterial.IsKeywordEnabled("_EMISSION"), "Phase II floor must use the emissive shader variant.");
        Assert.AreEqual(2, director.EyeTrails.Length);
        foreach (var trail in director.EyeTrails)
        {
            Assert.IsTrue(trail.emitting);
            Assert.IsTrue(trail.sharedMaterial.shader.isSupported);
            Assert.AreEqual(.28f, trail.time);
        }
        Capture("Phase2_Detonation_Wide");
        yield return Until(() => director.ActiveMoment == BossCinematicDirector.Moment.None);
        Restored();
        Assert.IsTrue(RenderSettings.fog);
        Assert.IsTrue(director.Escalated);
    }

    [UnityTest]
    public IEnumerator EscapeDuringAwakeningCompletesPhaseAndUnlocksActors()
    {
        boss.TakeCombatHit(Vector3.forward, 0, 500, 0, true, false);
        yield return null;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            InputSystem.Update();
            yield return null;
            Restored();
            Assert.IsTrue(director.Escalated);
            Assert.AreEqual(LavaBossController.Mode.Recovery, boss.State);
            Assert.IsFalse(PauseMenuController.IsPaused);
        }
        finally { InputSystem.RemoveDevice(keyboard); }
    }

    [UnityTest]
    public IEnumerator StructureBreakStopsTimeThenShowsInkAndRestoresControl()
    {
        var body = boss.GetComponent<CharacterController>();
        body.enabled = false;
        boss.transform.position = player.transform.position + player.transform.forward * 2.2f - Vector3.up * .947f;
        boss.transform.rotation = Quaternion.LookRotation(-player.transform.forward);
        body.enabled = true;
        yield return null;
        boss.TakeCombatHit(Vector3.forward, 0, 0, 100, true, false);
        Assert.AreEqual(BossCinematicDirector.Moment.StructureBreak, director.ActiveMoment);
        Assert.AreEqual(0, Time.timeScale);
        yield return Until(() => director.ImpactAlpha > .9f);
        Assert.AreEqual(1, Time.timeScale);
        Assert.AreEqual(BossCinematicDirector.Moment.StructureBreak, director.ActiveMoment);
        Capture("StructureBreak_Impact");
        yield return Until(() => director.ActiveMoment == BossCinematicDirector.Moment.None);
        Restored();
    }

    [UnityTest]
    public IEnumerator LethalHitShowsSealBeforeInteractiveVictory()
    {
        boss.TakeCombatHit(Vector3.forward, 0, 1001, 0, true, false);
        Assert.IsTrue(director.outcome.Visible);
        Assert.AreEqual(LocalizationService.Get("bossWin"), director.outcome.title.text);
        Assert.IsTrue(director.FinisherPlaying);
        Assert.AreEqual(.22f, Time.timeScale);
        yield return null;
        Assert.IsTrue(cameraRig.CinematicOverrideActive);
        Assert.Greater(director.ImpactAlpha, .9f);
        Assert.IsFalse(director.outcome.panel.gameObject.activeSelf);
        yield return Until(() => director.Elapsed >= .72f);
        float lowestPoint = float.PositiveInfinity;
        var posedMesh = new Mesh();
        try
        {
            foreach (var renderer in boss.animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                renderer.BakeMesh(posedMesh);
                foreach (var vertex in posedMesh.vertices)
                    lowestPoint = Mathf.Min(lowestPoint, renderer.transform.TransformPoint(vertex).y);
            }
        }
        finally { Object.Destroy(posedMesh); }
        Assert.AreEqual(boss.transform.position.y + .01f, lowestPoint, .025f,
            "The actual skinned geometry must contact the floor during collapse.");
        Capture("Finisher_Seal");
        yield return Until(() => director.outcome.panel.gameObject.activeSelf && director.outcome.panel.alpha >= .99f);
        Assert.IsFalse(director.FinisherPlaying);
        Assert.IsFalse(cameraRig.CinematicOverrideActive);
        Assert.AreEqual(0, director.ImpactAlpha);
        Assert.AreEqual(0, Time.timeScale);
    }

    [UnityTest]
    public IEnumerator DisableAndSceneReloadReleaseTimeCameraAndOverlays()
    {
        director.PlayEntrance();
        yield return null;
        director.enabled = false;
        Restored();
        director.enabled = true;
        boss.TakeCombatHit(Vector3.forward, 0, 500, 0, true, false);
        yield return null;
        director.enabled = false;
        Restored();
        Assert.IsFalse(director.Escalated);
        director.enabled = true;
        boss.TakeCombatHit(Vector3.forward, 0, 1001, 0, true, false);
        yield return null;
        director.SkipActiveCinematic();
        Assert.IsFalse(director.FinisherPlaying);
        Assert.AreEqual(1, Time.timeScale);
        yield return SceneManager.LoadSceneAsync("ZenithUnity");
        yield return null;
        Assert.AreEqual(1, Time.timeScale);
        Assert.IsFalse(BossCinematicDirector.BlocksPause);
    }

    [TearDown]
    public void Cleanup()
    {
        if (director) director.SkipActiveCinematic();
        Time.timeScale = 1;
    }

    static void Capture(string name)
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-cinematicCaptures") < 0) return;
        var camera = Camera.main;
        var target = RenderTexture.GetTemporary(1280, 720, 24);
        var oldTarget = camera.targetTexture;
        var oldActive = RenderTexture.active;
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        var canvases = Object.FindObjectsByType<Canvas>();
        var modes = new List<RenderMode>();
        var cameras = new List<Camera>();
        var distances = new List<float>();
        try
        {
            foreach (var canvas in canvases)
            {
                modes.Add(canvas.renderMode);
                cameras.Add(canvas.worldCamera);
                distances.Add(canvas.planeDistance);
                if (canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = camera.nearClipPlane + .1f;
            }
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            Directory.CreateDirectory("Logs/Cinematic-Captures");
            File.WriteAllBytes("Logs/Cinematic-Captures/" + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            for (int i = 0; i < canvases.Length; i++)
            {
                canvases[i].renderMode = modes[i];
                canvases[i].worldCamera = cameras[i];
                canvases[i].planeDistance = distances[i];
            }
            camera.targetTexture = oldTarget;
            RenderTexture.active = oldActive;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(image);
        }
    }
}
