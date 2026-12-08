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
    bool CapturingPillar => Array.IndexOf(Environment.GetCommandLineArgs(), "-grabPillarCapture") >= 0;

    [UnitySetUp]
    public IEnumerator LoadArena()
    {
        oldCaptureStep = Time.captureDeltaTime;
        oldMaximumStep = Time.maximumDeltaTime;
        Time.timeScale = 1;
        if (Capturing || CapturingPillar)
        {
            // PNG readback can stall a frame. Cap simulation without advancing scaled time
            // faster than the director, which deliberately uses unscaled cinematic timing.
            Time.captureDeltaTime = 0;
            Time.maximumDeltaTime = 1f / 30f;
        }
        yield return SceneManager.LoadSceneAsync("LavaBossArena");
        yield return null;
        BindArenaActors();
    }

    void BindArenaActors(bool bypassCinematics = true)
    {
        director = Object.FindAnyObjectByType<BossCinematicDirector>();
        Assert.IsNotNull(director);
        if (bypassCinematics) director.BypassForCombatTests();
        else director.RunInTests = true;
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

    IEnumerator LoadArenaForCinematicTest()
    {
        // Prevent automatic entrance playback before the fixture positions are ready,
        // including when run from the Editor Test Runner without a -runTests argument.
        void DisableBeforeStart(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "LavaBossArena")
                Object.FindAnyObjectByType<BossCinematicDirector>().enabled = false;
        }
        SceneManager.sceneLoaded += DisableBeforeStart;
        try
        {
            yield return SceneManager.LoadSceneAsync("LavaBossArena");
            yield return null;
        }
        finally { SceneManager.sceneLoaded -= DisableBeforeStart; }
        BindArenaActors(bypassCinematics: false);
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
        yield return Until(() => director.GrabShotsFired >= 2 && director.GrabElapsed >= director.GrabHoldDuration + .93f);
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
    public IEnumerator GrabBesideIntactPillarChoosesClearSideForHoldAndSkyLaunch()
    {
        BossDestructiblePillar pillar = null;
        foreach (var candidate in Object.FindObjectsByType<BossDestructiblePillar>())
            if (!candidate.IsBroken && candidate.transform.position.x > 0 && candidate.transform.position.z > 0)
            {
                pillar = candidate;
                break;
            }
        Assert.IsTrue(pillar && pillar.intactCollider && pillar.intactCollider.enabled);
        // Put the intact pillar directly across the authored +side hold shot. Starting
        // within grab range avoids any lunge displacement changing this regression setup.
        var center = pillar.transform.position - new Vector3(1.5f, 0, 2f);
        center.y = bossFloorHeight;
        Place(boss.gameObject, center, Quaternion.identity);
        var victim = center + Vector3.forward * 1.35f;
        victim.y = standingHeight;
        Place(player.gameObject, victim, Quaternion.Euler(0, 180, 0));
        var focus = boss.transform.position + Vector3.up * 1.55f;
        var defaultCamera = boss.transform.position + new Vector3(3.4f, .70f, 4.7f);
        var defaultRay = defaultCamera - focus;
        Assert.IsTrue(pillar.intactCollider.Raycast(new Ray(focus, defaultRay.normalized), out _, defaultRay.magnitude),
            "Regression setup must genuinely place the intact pillar across the old fixed-side camera.");

        boss.ForceMove(LavaBossController.Move.Grab);
        yield return Until(() => director.GrabPlaying && director.GrabElapsed >= .30f);
        yield return null; // Apply this frame's paired pose and camera in LateUpdate.
        Assert.IsFalse(pillar.IsBroken);
        Assert.Less(Vector3.Dot(Camera.main.transform.position - boss.transform.position, Vector3.right), 0,
            "The hold shot must choose the open -side rather than remain behind the +side pillar.");
        AssertCameraSightlineClear(boss.transform.position + Vector3.up * 1.55f);
        var bossChest = boss.animator.GetBoneTransform(HumanBodyBones.Chest);
        var victimChest = player.GrabAnimator.GetBoneTransform(HumanBodyBones.Chest);
        AssertActorVisible(bossChest ? bossChest.position : boss.transform.position + Vector3.up * 1.55f);
        AssertActorVisible(victimChest ? victimChest.position : player.transform.position + Vector3.up * .45f);
        Capture("Grab_NearPillar_Unobstructed");

        yield return Until(() => director.GrabPlaying && director.GrabElapsed >= director.GrabHoldDuration + .85f);
        yield return null;
        Assert.IsFalse(pillar.IsBroken);
        Assert.Less(Vector3.Dot(Camera.main.transform.position - boss.transform.position, Vector3.right), 0,
            "The chosen grab side must remain consistent while widening for the sky throw.");
        AssertCameraSightlineClear((boss.transform.position + player.transform.position) * .5f + Vector3.up * .65f);
        yield return Until(() => !director.GrabPlaying);
        AssertReleased();
        Assert.AreEqual(64, health.HP, .01f);
    }

    [UnityTest]
    public IEnumerator EntranceCameraStopsBeforeCloseWallInsteadOfForcingMinimumDistance()
    {
        yield return LoadArenaForCinematicTest();
        FaceOff();
        var focus = boss.transform.position + Vector3.up * 1.4f;
        var desired = boss.transform.position + new Vector3(1.9f, .65f, 5.4f);
        var direction = (desired - focus).normalized;
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "Cinematic close wall test fixture";
        wall.transform.position = focus + direction * 1.15f;
        wall.transform.localScale = new Vector3(.65f, 4, .65f);
        Physics.SyncTransforms();
        try
        {
            director.enabled = true;
            director.PlayEntrance();
            Assert.AreEqual(BossCinematicDirector.Moment.Entrance, director.ActiveMoment);
            yield return Until(() => director.Elapsed >= .15f);
            yield return null;
            AssertCameraSightlineClear(focus);
            Assert.Less(Vector3.Distance(focus, Camera.main.transform.position), 1.15f,
                "The preferred 1.65m framing distance must not push the camera through a closer wall.");
        }
        finally
        {
            director.SkipActiveCinematic();
            Object.Destroy(wall);
        }
        yield return null;
        Assert.IsFalse(cameraRig.CinematicOverrideActive || player.IsCinematicLocked || boss.CinematicPaused);
        Assert.AreEqual(1, Time.timeScale);
    }

    [UnityTest]
    public IEnumerator EntranceCameraAvoidsRealPerimeterColumnWithoutCollider()
    {
        yield return LoadArenaForCinematicTest();
        var column = GameObject.Find("Pillar_4");
        Assert.IsNotNull(column);
        Assert.AreEqual(0, column.GetComponentsInChildren<Collider>().Length,
            "This regression must exercise the arena's real decorative column without a physics collider.");
        var renderers = column.GetComponentsInChildren<Renderer>();
        Assert.Greater(renderers.Length, 0);
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        var center = new Vector3(bounds.center.x - .95f, bossFloorHeight, bounds.center.z - 2.7f);
        Place(boss.gameObject, center, Quaternion.identity);
        var victim = center + Vector3.forward * 1.35f;
        victim.y = standingHeight;
        Place(player.gameObject, victim, Quaternion.Euler(0, 180, 0));
        var focus = boss.transform.position + Vector3.up * 1.4f;
        var desired = boss.transform.position + new Vector3(1.9f, .65f, 5.4f);
        var defaultDelta = desired - focus;
        Assert.IsTrue(bounds.IntersectRay(new Ray(focus, defaultDelta.normalized), out float defaultEntry) && defaultEntry < defaultDelta.magnitude,
            "The original entrance camera must genuinely look through the visible perimeter column.");
        director.enabled = true;
        director.PlayEntrance();
        yield return Until(() => director.Elapsed >= .15f);
        yield return null;
        AssertCameraSightlineClear(focus);
        var actualDelta = Camera.main.transform.position - focus;
        bounds.Expand(.54f);
        Assert.IsFalse(bounds.IntersectRay(new Ray(focus, actualDelta.normalized), out float actualEntry) && actualEntry < actualDelta.magnitude,
            "A decorative column must not hide an entrance shot just because it has no collider.");
        director.SkipActiveCinematic();
        Assert.AreEqual(1, Time.timeScale);
        Assert.IsFalse(cameraRig.CinematicOverrideActive || player.IsCinematicLocked || boss.CinematicPaused);
    }

    bool IsActorCollider(Collider collider) => collider.transform.IsChildOf(boss.transform) || collider.transform.IsChildOf(player.transform);

    void AssertCameraSightlineClear(Vector3 focus)
    {
        var camera = Camera.main;
        var delta = camera.transform.position - focus;
        Assert.Greater(delta.magnitude, .05f);
        foreach (var hit in Physics.SphereCastAll(focus, .27f, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (!IsActorCollider(hit.collider))
                Assert.Fail($"Cinematic sightline blocked by {hit.collider.name} at {hit.distance:F3}m; focus={focus}, camera={camera.transform.position}.");
        Assert.GreaterOrEqual(camera.transform.position.y, GameObject.Find("Ground").GetComponent<Collider>().bounds.max.y + .45f - .01f);
    }

    void AssertActorVisible(Vector3 point)
    {
        var camera = Camera.main;
        var viewport = camera.WorldToViewportPoint(point);
        Assert.Greater(viewport.z, camera.nearClipPlane);
        Assert.That(viewport.x, Is.InRange(.02f, .98f));
        Assert.That(viewport.y, Is.InRange(.02f, .98f));
        var delta = camera.transform.position - point;
        foreach (var hit in Physics.RaycastAll(point, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (!IsActorCollider(hit.collider)) Assert.Fail("A world obstacle hides a grab actor: " + hit.collider.name);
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

    [UnityTest]
    public IEnumerator GrabExtendsNeckHoldWithStrugglingLegsAndThreeFireballRecoilKicks()
    {
        FaceOff();
        boss.ForceMove(LavaBossController.Move.Grab);
        yield return Until(() => director.GrabPlaying && director.GrabElapsed >= .25f);
        yield return null;

        Assert.That(director.GrabHoldDuration, Is.InRange(2.0f, 3.0f),
            "The choke/neck-hold window must last between 2.0 and 3.0 seconds.");
        Assert.AreEqual(2.30f, director.GrabHoldDuration, .01f);

        var leftUpperLeg = player.GrabAnimator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        var rightUpperLeg = player.GrabAnimator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        var leftLowerLeg = player.GrabAnimator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        var rightLowerLeg = player.GrabAnimator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        Assert.IsTrue(leftUpperLeg && rightUpperLeg && leftLowerLeg && rightLowerLeg,
            "MC humanoid avatar must expose upper/lower leg bones for procedural struggle motion.");

        float earlyCameraDist = Vector3.Distance(Camera.main.transform.position, boss.transform.position);
        float earlyFov = cameraRig.CurrentFov;
        float lateCameraDist = earlyCameraDist;
        float lateFov = earlyFov;
        bool sampledLateHold = false;
        bool capturedBaselineLegs = false;
        Quaternion baselineLeftLeg = Quaternion.identity;
        Quaternion baselineRightLeg = Quaternion.identity;
        float maxLeftLegSwing = 0f;
        float maxRightLegSwing = 0f;
        float peakStruggle = 0f;
        float peakStruggleAngle = 0f;

        float holdDeadline = Time.realtimeSinceStartup + 12f;
        while (director.GrabPlaying && director.GrabElapsed < director.GrabHoldDuration - .12f && Time.realtimeSinceStartup < holdDeadline)
        {
            yield return null;
            if (!director.GrabPlaying || director.GrabElapsed >= director.GrabHoldDuration) break;

            peakStruggle = Mathf.Max(peakStruggle, director.GrabVictimStruggleAmount);
            peakStruggleAngle = Mathf.Max(peakStruggleAngle, director.GrabVictimStruggleBoneAngle);

            if (director.GrabElapsed >= .45f)
            {
                if (!capturedBaselineLegs)
                {
                    capturedBaselineLegs = true;
                    baselineLeftLeg = leftUpperLeg.localRotation;
                    baselineRightLeg = rightUpperLeg.localRotation;
                }
                else
                {
                    maxLeftLegSwing = Mathf.Max(maxLeftLegSwing, Quaternion.Angle(baselineLeftLeg, leftUpperLeg.localRotation));
                    maxRightLegSwing = Mathf.Max(maxRightLegSwing, Quaternion.Angle(baselineRightLeg, rightUpperLeg.localRotation));
                }
            }

            if (director.GrabElapsed >= 1.20f)
            {
                Assert.Less(player.transform.position.y, 2.2f,
                    "MC must remain held in the neck-hold past 1.2s rather than being thrown at the old 0.55s timing.");
                Assert.AreEqual(0, director.GrabShotsFired);
                Assert.AreEqual(0, director.GrabRecoilCount);
            }

            if (!sampledLateHold && director.GrabElapsed >= 1.95f)
            {
                sampledLateHold = true;
                AssertHumanoidState(boss.animator, "Grab_Idle_A");
                AssertHumanoidState(player.GrabAnimator, "Grab_Idle_B");
                lateCameraDist = Vector3.Distance(Camera.main.transform.position, boss.transform.position);
                lateFov = cameraRig.CurrentFov;
            }
        }

        Assert.IsTrue(sampledLateHold, "The extended neck-hold must remain active through at least 1.95 seconds.");
        Assert.Greater(peakStruggle, .85f, "MC struggle intensity must ramp up cleanly during neck-hold.");
        Assert.Greater(peakStruggleAngle, 15f, "Procedural leg struggle must rotate MC leg bones during neck-hold.");
        Assert.Greater(maxLeftLegSwing, 10f, "Left leg must visibly kick/dangle while suspended by the neck.");
        Assert.Greater(maxRightLegSwing, 10f, "Right leg must visibly kick/dangle while suspended by the neck.");
        Assert.Less(lateCameraDist, earlyCameraDist - .45f, "Camera must slowly push in closer during the choke-hold.");
        Assert.Less(lateFov, earlyFov - 2.5f, "Camera FOV must tighten during the slow choke push-in.");

        yield return Until(() => director.GrabPlaying && director.GrabElapsed >= director.GrabHoldDuration + .12f);
        yield return null;
        Assert.AreEqual(0f, director.GrabVictimStruggleAmount, .001f,
            "Procedural leg struggle must stop cleanly once the skyward throw begins.");
        Assert.AreEqual(0f, director.GrabVictimStruggleBoneAngle, .001f);

        int recoilShotObservedMask = 0;
        float peakRecoilAmount = 0f;
        float peakRecoilAngle = 0f;
        float finishDeadline = Time.realtimeSinceStartup + 12f;
        while (director.GrabPlaying && Time.realtimeSinceStartup < finishDeadline)
        {
            if (director.GrabRecoilActive && director.GrabRecoilCount >= 1 && director.GrabRecoilCount <= 3 &&
                director.GrabBossRecoilBoneAngle > 5f)
            {
                recoilShotObservedMask |= 1 << (director.GrabRecoilCount - 1);
            }
            peakRecoilAmount = Mathf.Max(peakRecoilAmount, director.GrabRecoilAmount);
            peakRecoilAngle = Mathf.Max(peakRecoilAngle, director.GrabBossRecoilBoneAngle);
            yield return null;
        }

        Assert.IsFalse(director.GrabPlaying, "Grab sequence must finish within timeout.");
        Assert.AreEqual(3, director.GrabShotsFired);
        Assert.AreEqual(3, director.GrabHitsLanded);
        Assert.AreEqual(3, director.GrabRecoilCount, "Each of the 3 fireball launches must trigger a boss recoil impulse.");
        Assert.AreEqual(7, recoilShotObservedMask, "All 3 fireball launch beats must produce observable casting arm/upper-body recoil.");
        Assert.Greater(peakRecoilAmount, .5f);
        Assert.Greater(peakRecoilAngle, 14f);
        Assert.AreEqual(64f, health.HP, .01f, "Total grab damage must remain 36 HP across 3 hits.");
        Assert.IsFalse(director.GrabRecoilActive);
        Assert.AreEqual(0f, director.GrabRecoilAmount, .001f);
        Assert.AreEqual(0f, director.GrabVictimStruggleAmount, .001f);
        Assert.AreEqual(0f, director.GrabBossRecoilBoneAngle, .001f);
        AssertReleased();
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
        if (name == "Grab_NearPillar_Unobstructed" ? !CapturingPillar : !Capturing) return;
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
