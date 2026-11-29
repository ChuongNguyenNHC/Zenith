using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class BossGrabAttackPlayModeTests
{
    LavaBossController boss;
    PlayerController player;
    PlayerHealth health;
    BossCinematicDirector director;
    ThirdPersonCamera cameraRig;
    CharacterController playerBody;
    float standingHeight, bossFloorHeight;
    float oldCaptureStep, oldMaximumStep;

    bool Capturing => Array.IndexOf(Environment.GetCommandLineArgs(), "-grabCaptures") >= 0;

    [UnitySetUp]
    public IEnumerator LoadArena()
    {
        oldCaptureStep = Time.captureDeltaTime;
        oldMaximumStep = Time.maximumDeltaTime;
        Time.timeScale = 1;
        if (Capturing)
        {
            // PNG readback can stall a frame. Cap simulation without advancing scaled time
            // faster than the director, which deliberately uses unscaled cinematic timing.
            Time.captureDeltaTime = 0;
            Time.maximumDeltaTime = 1f / 30f;
        }
        yield return SceneManager.LoadSceneAsync("LavaBossArena");
        yield return null;
        director = Object.FindAnyObjectByType<BossCinematicDirector>();
        Assert.IsNotNull(director);
        director.BypassForCombatTests();
        boss = director.boss;
        player = director.player;
        cameraRig = director.followCamera;
        health = player.GetComponent<PlayerHealth>();
        playerBody = player.GetComponent<CharacterController>();
        standingHeight = player.transform.position.y;
        bossFloorHeight = boss.transform.position.y;
        player.SetTestInputs(Vector2.zero, false, false);
        Assert.IsNotNull(director.fireballPrefab, "Arena setup must wire the reusable fireball prefab.");
    }

    [TearDown]
    public void RestoreClock()
    {
        // This also releases an in-progress grab after an assertion fails.
        if (director) director.enabled = false;
        if (player) player.SetTestInputs(Vector2.zero, false, false);
        Time.timeScale = 1;
        Time.captureDeltaTime = oldCaptureStep;
        Time.maximumDeltaTime = oldMaximumStep;
    }

    static IEnumerator Until(Func<bool> condition, float timeout = 12)
    {
        float deadline = Time.realtimeSinceStartup + timeout;
        while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsTrue(condition(), "Timed out waiting for grab gameplay/cinematic state.");
    }

    static void Place(GameObject target, Vector3 position, Quaternion rotation)
    {
        var body = target.GetComponent<CharacterController>();
        bool enabled = body && body.enabled;
        if (body) body.enabled = false;
        target.transform.SetPositionAndRotation(position, rotation);
        if (body) body.enabled = enabled;
        Physics.SyncTransforms();
    }

    void FaceOff(float distance = 3.2f)
    {
        Place(boss.gameObject, new Vector3(0, bossFloorHeight, 0), Quaternion.identity);
        Place(player.gameObject, new Vector3(0, standingHeight, distance), Quaternion.Euler(0, 180, 0));
    }

    void AssertReleased(bool alive = true)
    {
        Assert.IsFalse(player.IsGrabbed || player.IsCinematicLocked);
        Assert.IsTrue(playerBody.enabled, "CharacterController must be restored after a lifted pose.");
        Assert.IsFalse(health.CinematicInvulnerable, "Grab must never grant cinematic damage immunity.");
        Assert.IsFalse(director.GrabPlaying || boss.CinematicPaused || cameraRig.CinematicOverrideActive);
        Assert.IsFalse(BossCinematicDirector.BlocksPause);
        Assert.AreEqual(1, Time.timeScale, .001f);
        Assert.That(Mathf.Abs(player.transform.position.x), Is.LessThanOrEqualTo(10.25f));
        Assert.That(Mathf.Abs(player.transform.position.z), Is.LessThanOrEqualTo(10.25f));
        Assert.That(player.transform.position.y, Is.InRange(standingHeight - .12f, standingHeight + .18f),
            "The player root must return to its standing height, not bury the capsule at floor Y.");
        if (alive) Assert.IsTrue(player.enabled);
    }

    static void AssertHumanoidState(Animator animator, string state)
    {
        Assert.IsTrue(animator && animator.isHuman && animator.avatar && animator.avatar.isValid,
            "The paired grab must run on a valid Humanoid avatar.");
        Assert.IsTrue(animator.HasState(0, Animator.StringToHash(state)), state + " is missing from Base Layer.");
        var current = animator.GetCurrentAnimatorStateInfo(0);
        var next = animator.GetNextAnimatorStateInfo(0);
        Assert.IsTrue(current.IsName(state) || animator.IsInTransition(0) && next.IsName(state),
            "The real animator must be evaluating " + state + ", not an empty/bind-pose fallback.");
        var clips = animator.IsInTransition(0) && next.IsName(state)
            ? animator.GetNextAnimatorClipInfo(0) : animator.GetCurrentAnimatorClipInfo(0);
        Assert.Greater(clips.Length, 0, state + " must contain an animation clip.");
        Assert.IsTrue(Array.Exists(clips, info => info.clip && info.clip.humanMotion),
            state + " must evaluate Humanoid motion.");
        Assert.Greater(animator.speed, 0, "Grab must not freeze animation through SetCinematicLock.");
    }

    [UnityTest]
    public IEnumerator DodgeIFramesEvadeGrabAndLeaveAWhiffPunishWindow()
    {
        // Ensure contact occurs during the active i-frame window rather than after
        // a premature backward dodge has already finished along the lunge lane.
        FaceOff(1.4f);
        boss.ForceMove(LavaBossController.Move.Grab);
        yield return Until(() => boss.State == LavaBossController.Mode.GrabLunge);
        player.TriggerDodge();
        Assert.IsTrue(player.IsInvulnerable && player.CanEvadeGrab);
        yield return Until(() => boss.State == LavaBossController.Mode.Recovery);
        Assert.AreEqual(100, health.HP);
        Assert.IsFalse(player.IsGrabbed || director.GrabPlaying);
        Assert.AreEqual(0, director.GrabShotsFired);
        float whiffStart = Time.time;
        yield return new WaitForSeconds(.7f);
        Assert.AreEqual(LavaBossController.Mode.Recovery, boss.State,
            "A dodged grab must leave the advertised .95 second punish window.");
        Assert.GreaterOrEqual(Time.time - whiffStart, .69f);
        Assert.IsTrue(playerBody.enabled);
        Assert.IsFalse(cameraRig.CinematicOverrideActive);
        Assert.AreEqual(1, Time.timeScale);
    }

    [UnityTest]
    public IEnumerator GuardCannotBlockLiftAndThreeRealFireballHitsRestoreControl()
    {
        FaceOff();
        player.SetTestInputs(Vector2.zero, false, true);
        Assert.IsTrue(player.IsGuarding);
        boss.ForceMove(LavaBossController.Move.Grab);
        yield return new WaitForSeconds(.24f);
        Assert.AreEqual(LavaBossController.Mode.Windup, boss.State);
        Capture("Grab_RedWarning", new Vector3(3.3f, 2.8f, 4.8f), new Vector3(0, 1.4f, 1.1f));
        yield return Until(() => director.GrabPlaying && director.GrabElapsed >= .25f);
        Assert.IsTrue(player.IsGrabbed);
        Assert.IsFalse(playerBody.enabled || player.IsGuarding || player.IsCinematicLocked);
        Assert.IsFalse(health.CinematicInvulnerable);
        Assert.AreEqual(LavaBossController.Mode.GrabCinematic, boss.State);
        // A coroutine resumes before LateUpdate. Allow the actual paired pose/camera to be applied.
        yield return null;
        AssertHumanoidState(boss.animator, "Grab_Idle_A");
        AssertHumanoidState(player.GrabAnimator, "Grab_Idle_B");
        Assert.IsTrue(cameraRig.CinematicOverrideActive);
        Capture("Grab_Hold_Lift");

        yield return Until(() => director.GrabPlaying && player.transform.position.y > 2.5f);
        Assert.IsFalse(playerBody.enabled);
        AssertHumanoidState(player.GrabAnimator, "Grab_Throw_B");
        yield return Until(() => director.GrabShotsFired >= 2 && director.GrabElapsed >= 1.48f);
        Assert.AreEqual(.45f, Time.timeScale, .001f);
        AssertHumanoidState(boss.animator, "super blast");
        if (Capturing)
            yield return Until(() => director.GrabShotsFired == 3 && HasVisibleFireball(),
                12);
        Capture("Grab_Air_3Fireballs");
        yield return Until(() => director.GrabHitsLanded == 3);
        Assert.AreEqual(3, director.GrabShotsFired);
        Assert.AreEqual(64, health.HP, .01f, "Three actual fireball impacts must each deal 12 HP through Guard.");
        yield return Until(() => !director.GrabPlaying);
        player.SetTestInputs(Vector2.zero, false, false);
        AssertReleased();
        Assert.AreEqual(LavaBossController.Mode.Recovery, boss.State);
        yield return null;
        Assert.AreEqual(0, Object.FindObjectsByType<BossGrabFireball>().Length, "No live fireball may leak after landing.");
    }

    [UnityTest]
    public IEnumerator ActiveAvoidEvadesWithoutDodgeInvulnerability()
    {
        FaceOff(1.95f);
        boss.ForceMove(LavaBossController.Move.Grab);
        yield return Until(() => boss.State == LavaBossController.Mode.GrabLunge);
        player.TriggerAvoid(AvoidDirection.Down);
        Assert.IsFalse(player.IsInvulnerable, "This test must exercise Avoid rather than Dodge i-frames.");
        Assert.IsTrue(player.CanEvadeGrab);
        yield return Until(() => boss.State == LavaBossController.Mode.Recovery);
        Assert.AreEqual(100, health.HP);
        Assert.AreEqual(0, director.GrabShotsFired);
        Assert.IsFalse(player.IsGrabbed || director.GrabPlaying);
        Assert.IsTrue(playerBody.enabled);
    }

    [UnityTest]
    public IEnumerator LeavingTheLockedLungeLaneWhiffsWithoutStartingACinematic()
    {
        FaceOff();
        boss.ForceMove(LavaBossController.Move.Grab);
        yield return new WaitForSeconds(.54f);
        // Direction tracking ends at .42 seconds of the .70 second warning.
        Place(player.gameObject, new Vector3(8, standingHeight, 3.2f), Quaternion.Euler(0, 180, 0));
        yield return Until(() => boss.State == LavaBossController.Mode.Recovery);
        Assert.Less(Mathf.Abs(boss.transform.position.x), .2f, "The late move must not bend the locked lunge toward the player.");
        Assert.AreEqual(100, health.HP);
        Assert.AreEqual(0, director.GrabShotsFired);
        Assert.IsFalse(player.IsGrabbed || director.GrabPlaying || cameraRig.CinematicOverrideActive);
        Assert.AreEqual(1, Time.timeScale);
    }

    [UnityTest]
    public IEnumerator DisableWithFireballInFlightAndSceneReloadReleaseOwnedState()
    {
        FaceOff();
        boss.ForceMove(LavaBossController.Move.Grab);
        yield return Until(() => director.GrabShotsFired > 0);
        Assert.IsTrue(player.IsGrabbed && !playerBody.enabled);
        director.enabled = false;
        AssertReleased();
        float hp = health.HP;
        yield return null;
        Assert.AreEqual(0, Object.FindObjectsByType<BossGrabFireball>().Length);
        yield return new WaitForSeconds(.35f);
        Assert.AreEqual(hp, health.HP, "A canceled projectile must not hit after the grab has released the player.");

        director.enabled = true;
        boss.ForceMove(LavaBossController.Move.Grab);
        yield return Until(() => director.GrabPlaying);
        Assert.IsFalse(playerBody.enabled);
        yield return SceneManager.LoadSceneAsync("LavaBossArena");
        yield return null;
        var replacement = Object.FindAnyObjectByType<BossCinematicDirector>();
        replacement.BypassForCombatTests();
        Assert.AreNotSame(director, replacement);
        Assert.AreEqual(1, Time.timeScale);
        Assert.IsFalse(BossCinematicDirector.BlocksPause || replacement.GrabPlaying);
        Assert.IsFalse(replacement.player.IsGrabbed || replacement.followCamera.CinematicOverrideActive);
        Assert.IsTrue(replacement.player.GetComponent<CharacterController>().enabled);
        Assert.AreEqual(0, Object.FindObjectsByType<BossGrabFireball>().Length);
    }

    [UnityTest]
    public IEnumerator DestroyedPresentationDoesNotPreventGrabCleanup()
    {
        FaceOff();
        boss.ForceMove(LavaBossController.Move.Grab);
        yield return Until(() => director.GrabPlaying);
        var presentation = GameObject.Find("Boss Cinematic Presentation");
        Assert.IsNotNull(presentation);
        Object.DestroyImmediate(presentation);
        director.enabled = false;
        AssertReleased();
        yield return null;
        Assert.AreEqual(0, Object.FindObjectsByType<BossGrabFireball>().Length);
    }

    [UnityTest]
    public IEnumerator LethalFireballDropsPlayerAndReleasesCameraBeforeDefeatModalPauses()
    {
        FaceOff();
        health.TakeDamage(90);
        boss.ForceMove(LavaBossController.Move.Grab);
        yield return Until(() => health.IsDead);
        Assert.AreEqual(0, health.HP);
        Assert.AreEqual(1, director.GrabHitsLanded);
        AssertReleased(false);
        Assert.IsTrue(director.outcome.Visible);
        Assert.AreEqual(LocalizationService.Get("bossLoss"), director.outcome.title.text);
        yield return Until(() => director.outcome.panel.gameObject.activeSelf && director.outcome.panel.alpha > .99f);
        Assert.AreEqual(0, Time.timeScale, "The Defeat modal intentionally pauses after grab cleanup restores normal time.");
        Assert.IsFalse(player.IsGrabbed || cameraRig.CinematicOverrideActive || BossCinematicDirector.BlocksPause);
        Assert.IsTrue(playerBody.enabled);
        Assert.AreEqual(0, Object.FindObjectsByType<BossGrabFireball>().Length);
    }

    [UnityTest]
    public IEnumerator ThrowLandingClampsToArenaAtTheOuterCorner()
    {
        var direction = new Vector3(1, 0, 1).normalized;
        var start = new Vector3(7.1f, bossFloorHeight, 7.1f);
        Place(boss.gameObject, start, Quaternion.LookRotation(direction));
        var victim = start + direction * 2;
        victim.y = standingHeight;
        Place(player.gameObject, victim, Quaternion.LookRotation(-direction));
        boss.ForceMove(LavaBossController.Move.Grab);
        yield return Until(() => director.GrabPlaying);
        yield return Until(() => director.GrabHitsLanded == 3);
        yield return Until(() => !director.GrabPlaying);
        AssertReleased();
        Assert.AreEqual(64, health.HP, .01f);
        Assert.Greater(player.transform.position.x, 9, "The throw must travel toward the boundary rather than teleport to arena center.");
        Assert.Greater(player.transform.position.z, 9);
    }

    bool HasVisibleFireball()
    {
        var camera = Camera.main;
        if (!camera) return false;
        var hand = boss.animator.GetBoneTransform(HumanBodyBones.RightHand);
        var chest = player.GrabAnimator.GetBoneTransform(HumanBodyBones.Chest);
        foreach (var projectile in Object.FindObjectsByType<BossGrabFireball>())
        {
            if (!projectile.IsFlying) continue;
            var viewport = camera.WorldToViewportPoint(projectile.transform.position);
            if (viewport.z <= 0 || viewport.x < .05f || viewport.x > .95f || viewport.y < .05f || viewport.y > .95f) continue;
            if (hand && Vector3.Distance(hand.position, projectile.transform.position) < 1.8f) continue;
            if (chest && Vector3.Distance(chest.position, projectile.transform.position) < .6f) continue;
            var trail = projectile.GetComponent<TrailRenderer>();
            if (!trail || trail.positionCount < 2) continue;
            foreach (var particles in projectile.GetComponentsInChildren<ParticleSystem>())
                if (particles.particleCount > 0) return true;
        }
        return false;
    }

    void Capture(string name, Vector3? position = null, Vector3? focus = null)
    {
        if (!Capturing) return;
        var camera = Camera.main;
        Assert.IsNotNull(camera);
        Vector3 oldPosition = camera.transform.position;
        Quaternion oldRotation = camera.transform.rotation;
        float oldFov = camera.fieldOfView;
        var oldTarget = camera.targetTexture;
        var oldActive = RenderTexture.active;
        var canvases = Object.FindObjectsByType<Canvas>();
        var modes = new RenderMode[canvases.Length];
        var cameras = new Camera[canvases.Length];
        var distances = new float[canvases.Length];
        for (int i = 0; i < canvases.Length; i++)
        {
            modes[i] = canvases[i].renderMode;
            cameras[i] = canvases[i].worldCamera;
            distances[i] = canvases[i].planeDistance;
        }
        var target = RenderTexture.GetTemporary(1280, 720, 24);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            if (position.HasValue)
            {
                camera.transform.SetPositionAndRotation(position.Value, Quaternion.LookRotation(focus.Value - position.Value));
                camera.fieldOfView = 48;
            }
            camera.targetTexture = target;
            for (int i = 0; i < canvases.Length; i++)
            {
                if (modes[i] != RenderMode.ScreenSpaceOverlay) continue;
                canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                canvases[i].worldCamera = camera;
                canvases[i].planeDistance = camera.nearClipPlane + .1f;
            }
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            string directory = Path.Combine(Application.dataPath, "../Logs/Grab-Captures");
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
            Debug.Log($"Grab capture {name}: t={director.GrabElapsed:F3}, shots={director.GrabShotsFired}, hits={director.GrabHitsLanded}, player={player.transform.position}, HP={health.HP}");
            foreach (var projectile in Object.FindObjectsByType<BossGrabFireball>())
            {
                var trail = projectile.GetComponent<TrailRenderer>();
                Debug.Log($"Grab projectile capture: flying={projectile.IsFlying}, position={projectile.transform.position}, viewport={camera.WorldToViewportPoint(projectile.transform.position)}, trailPoints={(trail ? trail.positionCount : 0)}, trailBounds={(trail ? trail.bounds.ToString() : "none")}");
                foreach (var particles in projectile.GetComponentsInChildren<ParticleSystem>())
                {
                    var renderer = particles.GetComponent<ParticleSystemRenderer>();
                    Debug.Log($"Grab particles {particles.name}: count={particles.particleCount}, playing={particles.isPlaying}, enabled={renderer.enabled}, bounds={renderer.bounds}, material={renderer.sharedMaterial.name}, shader={renderer.sharedMaterial.shader.name}");
                }
            }
        }
        finally
        {
            for (int i = 0; i < canvases.Length; i++)
            {
                if (!canvases[i]) continue;
                canvases[i].renderMode = modes[i];
                canvases[i].worldCamera = cameras[i];
                canvases[i].planeDistance = distances[i];
            }
            camera.transform.SetPositionAndRotation(oldPosition, oldRotation);
            camera.fieldOfView = oldFov;
            camera.targetTexture = oldTarget;
            RenderTexture.active = oldActive;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(image);
        }
    }
}
