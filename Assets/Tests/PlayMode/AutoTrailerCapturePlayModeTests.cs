using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// Automated 24fps 1920x1080 trailer frame capture suite.
/// Strictly gated on the -recordZenithTrailer CLI argument so normal PlayMode test runs skip in 0ms.
/// </summary>
public sealed class AutoTrailerCapturePlayModeTests
{
    private const int Width = 1920;
    private const int Height = 1080;
    private const int TargetFps = 24;

    private struct CanvasSnapshot
    {
        public Canvas Canvas;
        public RenderMode RenderMode;
        public Camera WorldCamera;
        public float PlaneDistance;
        public float ScaleFactor;
        public CanvasScaler Scaler;
        public bool ScalerEnabled;
    }

    [Timeout(600000)]
    [UnityTest]
    public IEnumerator RecordFullZenithTrailerFramesWhenRequested()
    {
        if (!Environment.GetCommandLineArgs().Contains("-recordZenithTrailer"))
            yield break;

        string framesDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "Trailer", "Frames");
        if (Directory.Exists(framesDir))
        {
            foreach (string existing in Directory.GetFiles(framesDir, "frame_*.png"))
                File.Delete(existing);
        }
        Directory.CreateDirectory(framesDir);

        float priorCaptureDelta = Time.captureDeltaTime;
        float priorTimeScale = Time.timeScale;
        float priorFixedDelta = Time.fixedDeltaTime;
        string priorLang = GameSettingsService.Data != null ? GameSettingsService.Data.languageCode : "vi";
        bool priorSuppressSave = ZenithSaveService.SuppressAutoSaveForTests;

        RenderTexture rt = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32);
        Texture2D readbackTex = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
        int frameIndex = 0;

        try
        {
            ZenithSaveService.SuppressAutoSaveForTests = true;
            GameSettingsService.Initialize();
            TrailerCinemaDirector.EnableDirectorMode(true);
            Time.captureDeltaTime = 1f / TargetFps;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;

            // 1. MainMenu Intro Cutscene Highlights (NewMC KeyArt/Comic + Title)
            yield return CaptureMainMenuIntroHighlights(framesDir, rt, readbackTex, count => frameIndex = count, frameIndex);

            // 2. Stage1_MountainForest Smooth Sweep showcasing NewMC_Rigged & Bonfire Shrine
            yield return CaptureStage1Sweep(framesDir, rt, readbackTex, count => frameIndex = count, frameIndex);

            // 3. Stage2_SunburnRidge Smooth Canyon Sweep showcasing Repaired Terrain & Sunburn Highlands
            yield return CaptureStage2SunburnSweep(framesDir, rt, readbackTex, count => frameIndex = count, frameIndex);

            // 4. ZenithUnity Combat + Ink & Ember Skill Cooldown HUD + Relics UI
            yield return CaptureZenithCombatAndRelics(framesDir, rt, readbackTex, count => frameIndex = count, frameIndex);

            // 5. LavaBossArena Boss Clash Slow-Mo + 6. Spoiler-Free Post-Boss Beat & Outro Title Card
            yield return CaptureBossClashAndOutro(framesDir, rt, readbackTex, count => frameIndex = count, frameIndex);

            Debug.Log($"TRAILER_FRAMES_CAPTURED count={frameIndex} fps={TargetFps} dir={framesDir}");
            Assert.Greater(frameIndex, 0, "Expected at least one captured trailer frame.");
        }
        finally
        {
            PlayerController.CloseActiveInventory();
            PlayerInventoryService.ResetToDefaults(false);
            PlayerSkillService.ResetToDefaults(false);
            ZenithSaveService.SuppressAutoSaveForTests = priorSuppressSave;

            if (TrailerCinemaDirector.Instance != null)
                TrailerCinemaDirector.Instance.ResetAll();
            TrailerCinemaDirector.EnableDirectorMode(false);
            if (IntroCutscenePlayer.ActiveInstance != null)
                Object.DestroyImmediate(IntroCutscenePlayer.ActiveInstance.gameObject);

            Time.captureDeltaTime = priorCaptureDelta;
            Time.timeScale = priorTimeScale > 0.01f ? priorTimeScale : 1f;
            Time.fixedDeltaTime = priorFixedDelta > 0.001f ? priorFixedDelta : 0.02f;

            if (GameSettingsService.Data != null)
            {
                GameSettingsService.Data.languageCode = priorLang;
                GameSettingsService.Apply();
            }

            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(readbackTex);
        }
    }

    private static IEnumerator CaptureMainMenuIntroHighlights(
        string framesDir,
        RenderTexture rt,
        Texture2D tex,
        Action<int> updateFrameIndex,
        int frameIndex)
    {
        yield return SceneManager.LoadSceneAsync("MainMenu");
        yield return null;

        var menu = Object.FindAnyObjectByType<MainMenuController>();
        Assert.IsNotNull(menu, "MainMenuController missing in MainMenu.");
        Camera cam = ResolveMainCamera();
        Assert.IsNotNull(cam, "Camera.main missing in MainMenu.");

        menu.StartCoroutine(IntroCutscenePlayer.PlayBlocking(menu));

        float wait = 4f;
        while (!IntroCutscenePlayer.IsPlaying && wait > 0f)
        {
            wait -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsTrue(IntroCutscenePlayer.IsPlaying, "IntroCutscenePlayer failed to start.");

        var intro = IntroCutscenePlayer.ActiveInstance;
        Canvas introCanvas = intro.GetRootCanvas();

        // Fade-in frames
        for (int i = 0; i < 8; i++)
        {
            yield return null;
            CaptureFrame(cam, rt, tex, framesDir, ref frameIndex, introCanvas);
        }

        // Highlight panels: Panel 0, Panel 3 (Master/NewMC), Panel 4 (Vow/NewMC), Panel 5 (Ascent/NewMC)
        int[] targetPanels = { 0, 3, 4, 5 };
        for (int p = 0; p < targetPanels.Length; p++)
        {
            while (intro != null && intro.CurrentPanelIndex < targetPanels[p])
            {
                intro.AdvancePanelForTest();
                yield return null;
            }
            // Wait briefly for crossfade ink flash settle
            for (int settle = 0; settle < 10; settle++)
            {
                yield return null;
                if (settle >= 6)
                    CaptureFrame(cam, rt, tex, framesDir, ref frameIndex, introCanvas);
            }
            for (int hold = 0; hold < 18; hold++)
            {
                yield return null;
                CaptureFrame(cam, rt, tex, framesDir, ref frameIndex, introCanvas);
            }
        }

        // Advance into the ZENITH Intro Title Beat
        if (intro != null)
        {
            intro.AdvancePanelForTest();
            for (int i = 0; i < 24; i++)
            {
                yield return null;
                if (i >= 6)
                    CaptureFrame(cam, rt, tex, framesDir, ref frameIndex, introCanvas);
            }
            intro.SkipForTest();
            yield return null;
            yield return null;
        }

        updateFrameIndex(frameIndex);
    }

    private static IEnumerator CaptureStage1Sweep(
        string framesDir,
        RenderTexture rt,
        Texture2D tex,
        Action<int> updateFrameIndex,
        int frameIndex)
    {
        yield return SceneManager.LoadSceneAsync("Stage1_MountainForest");
        yield return WaitForGameplaySceneReady();

        var director = TrailerCinemaDirector.Instance;
        var player = Object.FindAnyObjectByType<PlayerController>();
        var camFollow = Object.FindAnyObjectByType<ThirdPersonCamera>();
        Camera cam = ResolveMainCamera();
        Assert.IsNotNull(director, "TrailerCinemaDirector missing in Stage1_MountainForest.");
        Assert.IsNotNull(cam, "Camera missing in Stage1_MountainForest.");

        director.SetHudHidden(true);
        yield return null;

        Transform anchorTf = player != null ? player.transform : cam.transform;
        Vector3 anchor = anchorTf.position;
        Vector3 fwd = anchorTf.forward.sqrMagnitude > 0.01f ? anchorTf.forward.normalized : Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

        Vector3 posA = anchor - fwd * 6.4f - right * 4.2f + Vector3.up * 3.1f;
        Vector3 posB = anchor - fwd * 3.4f + right * 4.6f + Vector3.up * 2.2f;
        Vector3 lookTarget = anchor + Vector3.up * 1.35f + fwd * 2.4f;

        if (player != null)
            player.SetTestInputs(new Vector2(0f, 0.55f), false, false);

        const int sweepFrames = 120;
        for (int i = 0; i < sweepFrames; i++)
        {
            float t = i / (float)(sweepFrames - 1);
            float smooth = t * t * (3f - 2f * t);
            Vector3 currentAnchor = player != null ? player.transform.position : anchor;
            Vector3 look = Vector3.Lerp(lookTarget, currentAnchor + Vector3.up * 1.35f + fwd * 1.5f, 0.5f);
            Vector3 pos = Vector3.Lerp(posA, posB, smooth);
            Quaternion rot = Quaternion.LookRotation((look - pos).normalized, Vector3.up);
            float fov = Mathf.Lerp(62f, 54f, smooth);

            ApplyCinematicCamera(camFollow, cam, pos, rot, fov);
            yield return null;
            CaptureFrame(cam, rt, tex, framesDir, ref frameIndex);
        }

        if (player != null)
        {
            player.SetTestInputs(Vector2.zero, false, false);
            player.ClearTestInputOverride();
        }
        director.ResetAll();
        updateFrameIndex(frameIndex);
    }

    private static IEnumerator CaptureStage2SunburnSweep(
        string framesDir,
        RenderTexture rt,
        Texture2D tex,
        Action<int> updateFrameIndex,
        int frameIndex)
    {
        yield return SceneManager.LoadSceneAsync("Stage2_SunburnRidge");
        yield return WaitForGameplaySceneReady();

        var director = TrailerCinemaDirector.Instance;
        var player = Object.FindAnyObjectByType<PlayerController>();
        var camFollow = Object.FindAnyObjectByType<ThirdPersonCamera>();
        Camera cam = ResolveMainCamera();
        Assert.IsNotNull(director, "TrailerCinemaDirector missing in Stage2_SunburnRidge.");
        Assert.IsNotNull(cam, "Camera missing in Stage2_SunburnRidge.");

        director.SetHudHidden(true);
        float groundY = Terrain.activeTerrain != null
            ? Terrain.activeTerrain.SampleHeight(new Vector3(0f, 0f, -170f)) + Terrain.activeTerrain.transform.position.y
            : 4f;
        if (player != null)
        {
            Vector3 spawnPos = new Vector3(0f, groundY + 0.08f, -170f);
            TeleportActor(player.gameObject, spawnPos, Quaternion.LookRotation(Vector3.forward, Vector3.up));
        }
        yield return null;

        Vector3 posA = new Vector3(-6.5f, groundY + 2.4f, -177.5f);
        Vector3 posB = new Vector3(5.5f, groundY + 3.0f, -172.5f);
        Vector3 lookTarget = new Vector3(0f, groundY + 2.2f, -154f);

        if (player != null)
            player.SetTestInputs(new Vector2(0f, 0.38f), false, false);

        const int sweepFrames = 96;
        for (int i = 0; i < sweepFrames; i++)
        {
            float t = i / (float)(sweepFrames - 1);
            float smooth = t * t * (3f - 2f * t);
            Vector3 currentAnchor = player != null ? player.transform.position : new Vector3(0f, groundY, -170f);
            Vector3 look = Vector3.Lerp(lookTarget, new Vector3(currentAnchor.x * 0.5f, groundY + 2.0f, -150f), smooth);
            Vector3 pos = Vector3.Lerp(posA, posB, smooth);
            Quaternion rot = Quaternion.LookRotation((look - pos).normalized, Vector3.up);
            float fov = Mathf.Lerp(62f, 54f, smooth);

            ApplyCinematicCamera(camFollow, cam, pos, rot, fov);
            yield return null;
            CaptureFrame(cam, rt, tex, framesDir, ref frameIndex);
        }

        if (player != null)
        {
            player.SetTestInputs(Vector2.zero, false, false);
            player.ClearTestInputOverride();
        }
        director.ResetAll();
        updateFrameIndex(frameIndex);
    }

    private static IEnumerator CaptureZenithCombatAndRelics(
        string framesDir,
        RenderTexture rt,
        Texture2D tex,
        Action<int> updateFrameIndex,
        int frameIndex)
    {
        yield return SceneManager.LoadSceneAsync("ZenithUnity");
        yield return WaitForGameplaySceneReady();

        var director = TrailerCinemaDirector.Instance;
        var player = Object.FindAnyObjectByType<PlayerController>();
        var enemy = Object.FindAnyObjectByType<SparringEnemy>();
        var camFollow = Object.FindAnyObjectByType<ThirdPersonCamera>();
        var hud = ZenithGameplayHUD.Instance;
        Camera cam = ResolveMainCamera();
        Assert.IsNotNull(director, "TrailerCinemaDirector missing in ZenithUnity.");
        Assert.IsNotNull(player, "PlayerController missing in ZenithUnity.");
        Assert.IsNotNull(cam, "Camera missing in ZenithUnity.");

        director.SetHudHidden(false);
        PlayerSkillService.ResetToDefaults(true);
        PlayerSkillService.GrantSkillForTests("five_inch_punch", 0);
        PlayerSkillService.GrantSkillForTests("charge_fist", 2);
        PlayerSkillService.GrantSkillForTests("super_blast", 5);
        player.SyncSkillSlotsFromService();
        yield return null;
        Canvas hudCanvas = hud != null ? hud.GetComponentInChildren<Canvas>(true) : null;

        if (enemy != null)
        {
            Vector3 enemyPos = enemy.transform.position;
            Vector3 toEnemy = player.transform.position - enemyPos;
            toEnemy.y = 0f;
            if (toEnemy.sqrMagnitude < 0.01f) toEnemy = Vector3.back;
            Vector3 spawnPos = enemyPos + toEnemy.normalized * 2.1f;
            spawnPos.y = player.transform.position.y;
            TeleportActor(player.gameObject, spawnPos, Quaternion.LookRotation((enemyPos - spawnPos).normalized, Vector3.up));
        }

        yield return null;

        Vector3 clashCenter = enemy != null
            ? (player.transform.position + enemy.transform.position) * 0.5f + Vector3.up * 1.1f
            : player.transform.position + Vector3.up * 1.1f;
        Vector3 baseDir = player.transform.right * 3.1f - player.transform.forward * 2.4f + Vector3.up * 1.5f;

        // Combat Showcase (108 frames = 4.5s) showcasing Skill Cooldown sweep + Ink HUD
        const int combatFrames = 108;
        for (int i = 0; i < combatFrames; i++)
        {
            if (i == 6) player.TriggerLightAttack();
            if (i == 22) player.UseSkill(0);
            if (i == 42) player.UseSkill(2);
            if (i == 52)
            {
                player.SetTestInputs(Vector2.zero, false, true);
                if (enemy != null)
                    player.ReceiveEnemyAttack(enemy.transform, 1.5f, enemy, AttackHeight.HighMid);
                director.SetSlowMotion(0.35f);
            }
            if (i == 82)
            {
                player.SetTestInputs(Vector2.zero, false, false);
                director.SetSlowMotion(1.0f);
                player.TriggerHeavyAttack();
            }

            Vector3 orbitOffset = Quaternion.Euler(0f, i * 0.45f, 0f) * baseDir;
            Vector3 camPos = clashCenter + orbitOffset;
            Quaternion camRot = Quaternion.LookRotation((clashCenter - camPos).normalized, Vector3.up);
            float fov = (i >= 52 && i < 82) ? 48f : 56f;

            ApplyCinematicCamera(camFollow, cam, camPos, camRot, fov);
            yield return null;
            CaptureFrame(cam, rt, tex, framesDir, ref frameIndex, hudCanvas);
        }

        player.SetTestInputs(Vector2.zero, false, false);
        player.ClearTestInputOverride();
        director.SetSlowMotion(1.0f);

        // Inventory / Relics Glimpse (60 frames = 2.5s) showcasing transparent black Ink Splash UI
        PlayerInventoryService.GrantLoot(new LootPayload { unlockAccessoryId = "jade_pendant" }, "Trailer", ChestTier.Common);
        PlayerInventoryService.GrantLoot(new LootPayload { unlockAccessoryId = "jade_sun_fan" }, "Trailer", ChestTier.Rare);
        PlayerInventoryService.GrantLoot(new LootPayload { unlockAccessoryId = "solar_crown_ring" }, "Trailer", ChestTier.Boss);

        var inv = InventoryPanelUI.EnsureInstance();
        player.SetInventoryOpen(true);
        if (inv != null && !InventoryPanelUI.IsVisible)
            inv.SetOpen(player, true);
        yield return null;
        yield return null;

        if (inv != null)
        {
            inv.SelectTab(InventoryPanelUI.InventoryTab.Items, false);
            inv.RefreshAll();
            Transform invCanvasTf = inv.transform.Find("InventoryCanvas");
            Canvas invCanvas = invCanvasTf != null ? invCanvasTf.GetComponent<Canvas>() : inv.GetComponentInChildren<Canvas>(true);
            CanvasGroup invGroup = invCanvas != null ? invCanvas.GetComponent<CanvasGroup>() : null;
            if (invGroup != null) invGroup.alpha = 1f;
            Assert.IsNotNull(invCanvas);
            Assert.AreEqual("InventoryCanvas", invCanvas.name, "Must capture InventoryCanvas, not sibling LootToastCanvas.");
            Assert.IsTrue(InventoryPanelUI.IsVisible && invCanvas.gameObject.activeInHierarchy,
                "InventoryPanelUI must be open and active for Relics trailer glimpse.");

            for (int i = 0; i < 60; i++)
            {
                if (i == 0) inv.SelectAccessory(0);
                else if (i == 20) inv.SelectAccessory(1);
                else if (i == 40) inv.SelectAccessory(2);
                if (invGroup != null) invGroup.alpha = 1f;
                yield return null;
                CaptureFrame(cam, rt, tex, framesDir, ref frameIndex, invCanvas);
            }
        }

        PlayerController.CloseActiveInventory();
        Time.timeScale = 1.0f;
        director.ResetAll();
        updateFrameIndex(frameIndex);
    }

    private static IEnumerator CaptureBossClashAndOutro(
        string framesDir,
        RenderTexture rt,
        Texture2D tex,
        Action<int> updateFrameIndex,
        int frameIndex)
    {
        yield return SceneManager.LoadSceneAsync("LavaBossArena");
        yield return WaitForGameplaySceneReady();

        var director = TrailerCinemaDirector.Instance;
        var boss = Object.FindAnyObjectByType<LavaBossController>();
        var bossCinematic = Object.FindAnyObjectByType<BossCinematicDirector>();
        var player = Object.FindAnyObjectByType<PlayerController>();
        var camFollow = Object.FindAnyObjectByType<ThirdPersonCamera>();
        Camera cam = ResolveMainCamera();

        Assert.IsNotNull(director, "TrailerCinemaDirector missing in LavaBossArena.");
        Assert.IsNotNull(cam, "Camera missing in LavaBossArena.");

        bossCinematic?.BypassForCombatTests();
        director.SetHudHidden(true);

        if (player != null && boss != null)
        {
            Vector3 bossPos = boss.transform.position;
            Vector3 away = (player.transform.position - bossPos);
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.back;
            Vector3 combatPos = bossPos + away.normalized * 5.0f;
            combatPos.y = player.transform.position.y;
            TeleportActor(player.gameObject, combatPos, Quaternion.LookRotation((bossPos - combatPos).normalized, Vector3.up));
        }
        yield return null;

        Vector3 focus = boss != null && player != null
            ? Vector3.Lerp(player.transform.position, boss.transform.position, 0.50f) + Vector3.up * 1.35f
            : cam.transform.position + cam.transform.forward * 4f;
        Vector3 startOffset = player != null
            ? player.transform.right * 5.2f - player.transform.forward * 4.0f + Vector3.up * 2.1f
            : new Vector3(5.2f, 2.1f, -4.0f);

        const int clashFrames = 168;
        for (int i = 0; i < clashFrames; i++)
        {
            if (i == 8 && boss != null)
                boss.ForceMove(LavaBossController.Move.Slam);
            if (i == 32 && player != null)
                player.TriggerDodge();
            if (i == 54)
            {
                director.SetSlowMotion(0.35f);
                if (player != null) player.TriggerHeavyAttack();
            }
            if (i == 110 && boss != null)
                boss.ForceMove(LavaBossController.Move.Sweep);
            if (i == 132)
                director.SetSlowMotion(0.25f);

            if (boss != null && player != null)
            {
                Vector3 desiredFocus = Vector3.Lerp(player.transform.position, boss.transform.position, 0.50f) + Vector3.up * 1.35f;
                focus = Vector3.Lerp(focus, desiredFocus, 0.18f);
            }
            float sep = (boss != null && player != null) ? Vector3.Distance(player.transform.position, boss.transform.position) : 5f;
            float zoomScale = Mathf.Clamp(sep / 4.2f, 1.05f, 1.55f);

            float angleDeg = -18f + i * 0.42f;
            Vector3 camPos = focus + Quaternion.Euler(0f, angleDeg, 0f) * (startOffset * zoomScale);
            Quaternion camRot = Quaternion.LookRotation((focus - camPos).normalized, Vector3.up);
            float fov = (i >= 54 && i < 110) ? 54f : 60f;

            ApplyCinematicCamera(camFollow, cam, camPos, camRot, fov);
            yield return null;
            CaptureFrame(cam, rt, tex, framesDir, ref frameIndex);
        }

        // 6. Spoiler-Free Post-Boss Horizon Tease ("To be continued...") + ZENITH Title Card Outro
        director.SetSlowMotion(1.0f);
        IntroCutscenePlayer.PlayPostBossInterludeStandalone();
        float waitPost = 3f;
        while (!IntroCutscenePlayer.IsPlaying && waitPost > 0f)
        {
            waitPost -= Time.unscaledDeltaTime;
            yield return null;
        }
        if (IntroCutscenePlayer.IsPlaying)
        {
            var post = IntroCutscenePlayer.ActiveInstance;
            Canvas postCanvas = post.GetRootCanvas();
            int[] postBeats = { 1, 2 };
            for (int b = 0; b < postBeats.Length; b++)
            {
                while (post != null && post.CurrentPanelIndex < postBeats[b])
                {
                    post.AdvancePanelForTest();
                    yield return null;
                }
                for (int settle = 0; settle < 8; settle++)
                {
                    yield return null;
                    if (settle >= 5) CaptureFrame(cam, rt, tex, framesDir, ref frameIndex, postCanvas);
                }
                for (int hold = 0; hold < 18; hold++)
                {
                    yield return null;
                    CaptureFrame(cam, rt, tex, framesDir, ref frameIndex, postCanvas);
                }
            }
            post.SkipForTest();
            yield return null;
            yield return null;
        }

        director.ToggleTitleCard(true);
        Canvas overlayCanvas = director.GetOverlayCanvas();
        yield return null;

        const int outroFrames = 72;
        for (int i = 0; i < outroFrames; i++)
        {
            yield return null;
            CaptureFrame(cam, rt, tex, framesDir, ref frameIndex, overlayCanvas);
        }

        director.ResetAll();
        updateFrameIndex(frameIndex);
    }

    private static IEnumerator WaitForGameplaySceneReady()
    {
        float timeout = 15f;
        while ((TrailerCinemaDirector.Instance == null || Camera.main == null) && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        yield return null;
    }

    private static Camera ResolveMainCamera()
    {
        if (Camera.main != null) return Camera.main;
        return Object.FindAnyObjectByType<Camera>();
    }

    private static void TeleportActor(GameObject actor, Vector3 pos, Quaternion rot)
    {
        var cc = actor.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        actor.transform.SetPositionAndRotation(pos, rot);
        if (cc != null) cc.enabled = true;
        Physics.SyncTransforms();
    }

    private static void ApplyCinematicCamera(ThirdPersonCamera followCam, Camera fallbackCam, Vector3 pos, Quaternion rot, float fov)
    {
        if (followCam != null)
            followCam.SetCinematicOverride(true, pos, rot, fov);
        else if (fallbackCam != null)
        {
            fallbackCam.transform.SetPositionAndRotation(pos, rot);
            fallbackCam.fieldOfView = fov;
        }
    }

    private static void CaptureFrame(
        Camera camera,
        RenderTexture target,
        Texture2D pixels,
        string framesDir,
        ref int frameIndex,
        params Canvas[] overlayCanvases)
    {
        if (camera == null) return;

        var snapshots = new List<CanvasSnapshot>();
        var priorTarget = camera.targetTexture;
        var priorActive = RenderTexture.active;

        try
        {
            if (overlayCanvases != null)
            {
                for (int i = 0; i < overlayCanvases.Length; i++)
                {
                    Canvas c = overlayCanvases[i];
                    if (c == null || !c.gameObject.activeInHierarchy || !c.enabled) continue;

                    var scaler = c.GetComponent<CanvasScaler>();
                    snapshots.Add(new CanvasSnapshot
                    {
                        Canvas = c,
                        RenderMode = c.renderMode,
                        WorldCamera = c.worldCamera,
                        PlaneDistance = c.planeDistance,
                        ScaleFactor = c.scaleFactor,
                        Scaler = scaler,
                        ScalerEnabled = scaler != null && scaler.enabled
                    });

                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = camera;
                    c.planeDistance = Mathf.Max(0.25f, camera.nearClipPlane + 0.08f + i * 0.01f);
                    if (scaler == null) c.scaleFactor = 1.0f;
                }
            }

            if (snapshots.Count > 0)
                Canvas.ForceUpdateCanvases();

            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            pixels.Apply();

            string filePath = Path.Combine(framesDir, $"frame_{frameIndex:D5}.png");
            File.WriteAllBytes(filePath, pixels.EncodeToPNG());
            frameIndex++;
        }
        finally
        {
            for (int i = snapshots.Count - 1; i >= 0; i--)
            {
                var snap = snapshots[i];
                if (snap.Canvas == null) continue;
                snap.Canvas.renderMode = snap.RenderMode;
                snap.Canvas.worldCamera = snap.WorldCamera;
                snap.Canvas.planeDistance = snap.PlaneDistance;
                snap.Canvas.scaleFactor = snap.ScaleFactor;
                if (snap.Scaler != null) snap.Scaler.enabled = snap.ScalerEnabled;
            }
            camera.targetTexture = priorTarget;
            RenderTexture.active = priorActive;
        }
    }
}
