using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class ZenithPlayModeTests
{
    private const string SprintClipName = "Armature|Sprint_Loop";
    private PlayerController player;
    private ThirdPersonCamera thirdPersonCamera;
    private DummyEnemy dummy;
    private SparringEnemy sparringEnemy;
    private Animator playerAnimator;

    private IEnumerator LoadShowcaseScene()
    {
        AsyncOperation op = SceneManager.LoadSceneAsync("ZenithUnity", LoadSceneMode.Single);
        Assert.IsNotNull(op, "Failed to start loading primary scene (index 0: Assets/ZenithUnity.unity).");
        while (!op.isDone)
        {
            yield return null;
        }

        // Wait 2 frames for Awake/Start initialization
        yield return null;
        yield return null;

        player = Object.FindAnyObjectByType<PlayerController>();
        thirdPersonCamera = Object.FindAnyObjectByType<ThirdPersonCamera>();
        dummy = GameObject.Find("Dummy")?.GetComponent<DummyEnemy>();
        sparringEnemy = Object.FindAnyObjectByType<SparringEnemy>();
        playerAnimator = player != null ? player.GetComponentInChildren<Animator>() : null;

        Assert.IsNotNull(player, "PlayerController not found in ZenithUnity scene.");
        Assert.IsNotNull(thirdPersonCamera, "ThirdPersonCamera not found in ZenithUnity scene.");
        Assert.IsNotNull(playerAnimator, "Player Animator not found.");
    }

    [UnityTest]
    public IEnumerator EarlyGuardDuringAttackBuffersIntoPerfectParry()
    {
        yield return LoadShowcaseScene();
        sparringEnemy.enabled = false;
        float captureStep = Time.captureDeltaTime;
        Time.captureDeltaTime = 1f / 60f;
        try
        {
            // Use the same guard transition as keyboard polling, with deterministic frame timing.
            player.SetTestInputs(Vector2.zero, false, false);
            player.TriggerLightAttack();
            Assert.IsTrue(player.IsAttacking);
            yield return UntilCombat(() => player.AttackProgress >= .10f);
            Assert.Less(player.AttackProgress, .15f, "Input arrives inside the uncancelable attack gate.");
            player.SetTestInputs(Vector2.zero, false, true);
            Assert.IsFalse(player.IsGuarding, "The early gate must reject the first attempt.");
            yield return UntilCombat(() => player.IsGuarding);
            Assert.IsFalse(player.IsAttacking);
            Assert.IsTrue(player.IsParryWindowActive);
            int before = player.ParriesLanded;
            player.ReceiveEnemyAttack(sparringEnemy.transform, 0, sparringEnemy, AttackHeight.HighMid);
            Assert.AreEqual(before + 1, player.ParriesLanded);
        }
        finally
        {
            player.SetTestInputs(Vector2.zero, false, false);
            player.ClearTestInputOverride();
            Time.captureDeltaTime = captureStep;
        }
    }

    [UnityTest]
    public IEnumerator HeldGuardThroughDodgeRaisesGuardWithoutRenewingParry()
    {
        yield return LoadShowcaseScene();
        sparringEnemy.enabled = false;
        float captureStep = Time.captureDeltaTime;
        Time.captureDeltaTime = 1f / 60f;
        try
        {
            player.SetTestInputs(Vector2.zero, false, false);
            player.TriggerDodge();
            player.SetTestInputs(Vector2.zero, false, true);
            Assert.IsFalse(player.IsGuarding);
            yield return UntilCombat(() => player.IsGuarding);
            Assert.IsFalse(player.IsDodging);
            Assert.IsFalse(player.IsParryWindowActive, "A hold beyond the .20s buffer grants Guard.");
            int before = player.BlocksLanded;
            player.ReceiveEnemyAttack(sparringEnemy.transform, 0, sparringEnemy, AttackHeight.HighMid);
            Assert.AreEqual(before + 1, player.BlocksLanded);
        }
        finally
        {
            player.SetTestInputs(Vector2.zero, false, false);
            player.ClearTestInputOverride();
            Time.captureDeltaTime = captureStep;
        }
    }

    [UnityTest]
    public IEnumerator HeldGuardThroughHitReactionRaisesGuardAsSoonAsRecoveryEnds()
    {
        yield return LoadShowcaseScene();
        sparringEnemy.enabled = false;
        float captureStep = Time.captureDeltaTime;
        Time.captureDeltaTime = 1f / 60f;
        try
        {
            player.SetTestInputs(Vector2.zero, false, false);
            player.ReceiveEnemyAttack(sparringEnemy.transform, 0, sparringEnemy, AttackHeight.HighMid);
            player.SetTestInputs(Vector2.zero, false, true);
            yield return null;
            Assert.IsFalse(player.IsGuarding);
            yield return UntilCombat(() => player.IsGuarding);
            Assert.IsFalse(player.IsParryWindowActive);
            int before = player.BlocksLanded;
            player.ReceiveEnemyAttack(sparringEnemy.transform, 0, sparringEnemy, AttackHeight.HighMid);
            Assert.AreEqual(before + 1, player.BlocksLanded);
        }
        finally
        {
            player.SetTestInputs(Vector2.zero, false, false);
            player.ClearTestInputOverride();
            Time.captureDeltaTime = captureStep;
        }
    }

    IEnumerator UntilCombat(System.Func<bool> condition, float timeout = 8)
    {
        float deadline = Time.realtimeSinceStartup + timeout;
        while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsTrue(condition(), $"Guard timeout: attacking={player.IsAttacking} progress={player.AttackProgress:F2} dodge={player.IsDodging} guard={player.IsGuarding} paused={PauseMenuController.IsPaused} scale={Time.timeScale} locked={player.IsCinematicLocked}");
    }

    [UnityTest]
    public IEnumerator MainCharacterKeepsGuardWhileStrafing()
    {
        yield return LoadShowcaseScene();
        AssertMainCharacter(playerAnimator);
        int layer = playerAnimator.GetLayerIndex("UpperBody");
        Assert.AreEqual(1, layer);
#if UNITY_EDITOR
        var controller = (UnityEditor.Animations.AnimatorController)playerAnimator.runtimeAnimatorController;
        var overlay = controller.layers[layer];
        Assert.AreEqual("Fight_Idle", overlay.stateMachine.defaultState.motion.name);
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
        {
            var part = (AvatarMaskBodyPart)i;
            bool expected = part != AvatarMaskBodyPart.Root && part != AvatarMaskBodyPart.LeftLeg &&
                part != AvatarMaskBodyPart.RightLeg && part != AvatarMaskBodyPart.LeftFootIK && part != AvatarMaskBodyPart.RightFootIK;
            Assert.AreEqual(expected, overlay.avatarMask.GetHumanoidBodyPartActive(part), part.ToString());
        }
#endif
        player.SetLockOnTarget(sparringEnemy.transform);
        foreach (int direction in new[] { -1, 1 })
        {
            player.SetTestInputs(new Vector2(direction, 0), false, false);
            yield return new WaitForSeconds(.35f);
            Assert.Greater(playerAnimator.GetLayerWeight(layer), .5f);
            var facing = player.transform.forward;
            var center = player.transform.position;
            CaptureMC(direction < 0 ? "MC_LockOn_StrafeLeft" : "MC_LockOn_StrafeRight",
                center + facing * 3.2f + player.transform.right * 1.1f + Vector3.up * .32f, center);
        }
        player.SetTestInputs(Vector2.up, true, false);
        yield return new WaitForSeconds(.25f);
        Assert.Less(playerAnimator.GetLayerWeight(layer), .1f);
        player.SetTestInputs(Vector2.right, false, false);
        yield return new WaitForSeconds(.25f);
        Assert.Greater(playerAnimator.GetLayerWeight(layer), .5f);
        player.TriggerLightAttack();
        yield return new WaitForSeconds(.14f);
        Assert.Less(playerAnimator.GetLayerWeight(layer), .2f);
        yield return SceneManager.LoadSceneAsync("LavaBossArena");
        yield return null;
        player = Object.FindAnyObjectByType<PlayerController>();
        AssertMainCharacter(player.GetComponentInChildren<Animator>());
        var boss = Object.FindAnyObjectByType<LavaBossController>();
        player.SetLockOnTarget(boss.transform);
        yield return new WaitForSeconds(.35f);
        var toBoss = boss.transform.position - player.transform.position;
        toBoss.y = 0;
        var middle = player.transform.position + toBoss * .5f;
        CaptureMC("MC_LavaBoss_Arena", middle + Vector3.Cross(Vector3.up, toBoss.normalized) * 6f + Vector3.up, middle);
    }

    static void AssertMainCharacter(Animator animator)
    {
        Assert.AreEqual("TrueMCRigged", animator.name);
        Assert.IsTrue(animator.isHuman && animator.avatar.isValid);
        Assert.IsFalse(animator.applyRootMotion);
        var skins = animator.GetComponentsInChildren<SkinnedMeshRenderer>();
        Assert.IsNotEmpty(skins);
        foreach (var skin in skins)
            foreach (var mat in skin.sharedMaterials)
                Assert.IsTrue(mat && mat.shader.isSupported && mat.shader.name.StartsWith("Universal Render Pipeline/"), skin.name);
    }

    static void CaptureMC(string name, Vector3 position, Vector3 focus)
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mcCaptures") < 0) return;
        var camera = Camera.main;
        var pose = camera.transform;
        var previousPosition = pose.position;
        var previousRotation = pose.rotation;
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var target = RenderTexture.GetTemporary(1280, 720, 24);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            pose.position = position;
            pose.LookAt(focus);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            System.IO.Directory.CreateDirectory("Logs/MC-Captures");
            System.IO.File.WriteAllBytes("Logs/MC-Captures/" + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            pose.SetPositionAndRotation(previousPosition, previousRotation);
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(image);
        }
    }

    [UnityTest]
    public IEnumerator SceneSetup_AllObjectsAndSifuAnimationsPresent()
    {
        yield return LoadShowcaseScene();

        Assert.IsFalse(playerAnimator.applyRootMotion, "Player Animator.applyRootMotion must be disabled so CharacterController owns movement cleanly.");
        Assert.IsNotNull(GameObject.Find("ShowcaseArena"), "ShowcaseArena object missing from scene.");
        Assert.IsNotNull(Object.FindAnyObjectByType<ShowcaseHUD>(), "ShowcaseHUD missing from scene.");
        Assert.IsNotNull(dummy, "Base Dummy not found.");
        Assert.IsNotNull(GameObject.Find("Dummy_Left"), "Dummy_Left not found.");
        Assert.IsNotNull(GameObject.Find("Dummy_Right"), "Dummy_Right not found.");
        Assert.IsNotNull(sparringEnemy, "Ninja_Sparring (SparringEnemy) not found.");

        string[] requiredStates =
        {
            "Locomotion",
            "LockOnLocomotion",
            "Quickstep_F",
            "Quickstep_B",
            "Quickstep_L",
            "Quickstep_R",
            "Avoid_Left",
            "Avoid_Right",
            "Avoid_Duck",
            "Avoid_Hop",
            "Guard_Idle",
            "Guard_Hit",
            "Hit_F",
            "hp_straight_A",
            "hp_straight_right_A",
            "ho_hook_left_A",
            "hp_upper_right_A",
            "hk_rh_right_A",
            "knee strike",
            "spinning elbow",
            "front sweep"
        };

        foreach (string stateName in requiredStates)
        {
            Assert.IsTrue(
                playerAnimator.HasState(0, Animator.StringToHash(stateName)),
                $"PlayerAnimator is missing required state '{stateName}'."
            );
        }

        bool hasRunClipAsset = false;
        foreach (AnimationClip clip in playerAnimator.runtimeAnimatorController.animationClips)
        {
            if (clip != null && clip.name == SprintClipName)
            {
                hasRunClipAsset = true;
                break;
            }
        }
        Assert.IsTrue(hasRunClipAsset, $"PlayerAnimator must reference the dedicated sprint clip '{SprintClipName}'.");

        Animator enemyAnim = sparringEnemy.GetComponentInChildren<Animator>();
        Assert.IsNotNull(enemyAnim, "SparringEnemy Animator missing.");
        Assert.IsFalse(enemyAnim.applyRootMotion, "SparringEnemy Animator.applyRootMotion must be false.");
        Assert.IsTrue(enemyAnim.HasState(0, Animator.StringToHash("Locomotion")), "EnemyAnimator missing Locomotion.");
        Assert.IsTrue(enemyAnim.HasState(0, Animator.StringToHash("Atk_P_1")), "EnemyAnimator missing Atk_P_1.");
        Assert.IsTrue(enemyAnim.HasState(0, Animator.StringToHash("front sweep")), "EnemyAnimator missing front sweep.");
        Assert.IsTrue(enemyAnim.HasState(0, Animator.StringToHash("Hit_F")), "EnemyAnimator missing Hit_F.");
    }

    [UnityTest]
    public IEnumerator Movement_WalkSprintTurnAndStopInertiaFeelResponsive()
    {
        yield return LoadShowcaseScene();

        // Walk along open -Z lane (away from sparring opponent) for 0.45s
        player.SetTestInputs(new Vector2(0f, -1f), sprint: false, guard: false);
        float elapsed = 0f;
        while (elapsed < 0.45f)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        float walkSpeedObserved = player.CurrentPlanarSpeed;
        Assert.AreEqual(2.7f, walkSpeedObserved, 0.15f,
            $"Walk speed should converge to the current 2.7 m/s locomotion tuning, got {walkSpeedObserved:F2}");
        Assert.IsFalse(player.IsSprinting, "Player should not report sprinting while walking.");

        // Sprint along open -Z lane for 0.55s
        player.SetTestInputs(new Vector2(0f, -1f), sprint: true, guard: false);
        elapsed = 0f;
        while (elapsed < 0.55f)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        float sprintSpeedObserved = player.CurrentPlanarSpeed;
        float sprintAnimSpeed = playerAnimator.speed;
        float sprintLean = player.CurrentForwardLean;
        float sprintFov = thirdPersonCamera.CurrentFov;

        Debug.Log($"[Telemetry][Sprint] speed={sprintSpeedObserved:F2} animSpeed={sprintAnimSpeed:F2} lean={sprintLean:F1}deg fov={sprintFov:F1}");

        Assert.Greater(sprintSpeedObserved, 6.0f, $"Sprint speed should reach >6.0 m/s, got {sprintSpeedObserved:F2}");
        Assert.IsTrue(player.IsSprinting, "Player.IsSprinting should be true.");
        Assert.AreEqual(1.0f, sprintAnimSpeed, 0.02f, $"Sprint uses {SprintClipName} at natural 1.0x speed.");
        Assert.AreEqual(-11f, sprintLean, 0.8f,
            "Sprint should approach ZenithUnity's -11-degree NewMC pose compensation.");
        Assert.Greater(sprintFov, 60.5f, "Dynamic FOV should boost slightly during sprint.");

        // Release keys -> verify crisp grounded deceleration back to stop (not lingering slide)
        Vector3 posAtRelease = player.transform.position;
        player.SetTestInputs(Vector2.zero, sprint: false, guard: false);
        yield return null;
        float oneFrameAfterReleaseSpeed = player.CurrentPlanarSpeed;
        Assert.Greater(oneFrameAfterReleaseSpeed, 0.5f, "Movement should decelerate smoothly over ~0.1-0.2s instead of snapping dead on frame 1.");

        elapsed = 0f;
        while (elapsed < 0.45f)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        float settledSpeed = player.CurrentPlanarSpeed;
        float slideDist = Vector3.Distance(posAtRelease, player.transform.position);
        Debug.Log($"[Telemetry][Stop] settledSpeed={settledSpeed:F3} stopSlideDist={slideDist:F2}m");

        Assert.Less(settledSpeed, 0.1f, $"Player failed to come to a crisp stop within 0.45s (speed={settledSpeed:F2}).");
        Assert.Less(slideDist, 1.8f, $"Stop inertia slid too far ({slideDist:F2}m) — feels icy.");
        player.ClearTestInputOverride();
    }

    [UnityTest]
    public IEnumerator Dodge_CancelsAttackGrantsIFramesAndEvadesEnemyBlow()
    {
        yield return LoadShowcaseScene();

        Vector3 startPos = player.transform.position;
        player.SetTestInputs(new Vector2(1f, 0f), sprint: false, guard: false);
        player.TriggerLightAttack();
        yield return null;

        Assert.IsTrue(player.IsAttacking, "Attack did not start.");

        // Dodge immediately mid-swing to verify Sifu attack-cancel
        player.TriggerDodge();
        yield return null;

        Assert.IsFalse(player.IsAttacking, "Dodge should cancel active attack immediately.");
        Assert.IsTrue(player.IsDodging, "Player should enter dodging state.");
        Assert.IsTrue(player.IsInvulnerable, "Dodge should grant evade i-frames.");

        // Simulated incoming enemy blow during dodge i-frames
        player.ReceiveEnemyAttack(sparringEnemy.transform, 5.5f, sparringEnemy);
        Assert.AreEqual(1, player.EvadesLanded, "Incoming hit during dodge i-frames should count as EVADE!");
        Assert.AreEqual("EVADE!", player.LastDefenseEvent);

        float elapsed = 0f;
        while (elapsed < 0.30f)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        float dodgeDisplacement = Vector3.Distance(startPos, player.transform.position);
        Debug.Log($"[Telemetry][Dodge] displacement={dodgeDisplacement:F2}m");
        Assert.Greater(dodgeDisplacement, 1.4f, $"Quickstep dodge displacement too short ({dodgeDisplacement:F2}m).");
        Assert.IsFalse(player.IsDodging, "Dodge should complete cleanly after dodgeDuration.");

        // Wait past dodge cooldown, then test neutral backstep (no directional input -> Quickstep_B backward)
        yield return new WaitForSeconds(0.18f);
        player.SetTestInputs(Vector2.zero, sprint: false, guard: false);
        Vector3 backStartPos = player.transform.position;
        Vector3 forwardBeforeBackstep = player.transform.forward;
        player.TriggerDodge();
        yield return null;
        Assert.IsTrue(player.IsDodging, "Neutral dodge should trigger Quickstep_B.");
        yield return new WaitForSeconds(0.30f);

        float backDot = Vector3.Dot(player.transform.position - backStartPos, -forwardBeforeBackstep);
        Debug.Log($"[Telemetry][Backstep] backwardDisplacement={backDot:F2}m");
        Assert.Greater(backDot, 1.0f, $"Neutral backstep should move cleanly backward ({backDot:F2}m).");
        player.ClearTestInputOverride();
    }

    [UnityTest]
    public IEnumerator GuardAndParry_DeflectsSparringEnemyAttack()
    {
        yield return LoadShowcaseScene();

        player.SetTestInputs(Vector2.zero, sprint: false, guard: true);
        yield return null;

        Assert.IsTrue(player.IsGuarding, "Player should be in Guard stance.");
        Assert.IsTrue(player.IsParryWindowActive, "Pressing Guard should open timed Deflect/Parry window.");

        player.ReceiveEnemyAttack(sparringEnemy.transform, 6.0f, sparringEnemy);

        Assert.AreEqual(1, player.ParriesLanded, "Attack during parry window should trigger PARRY.");
        Assert.AreEqual("PARRY!", player.LastDefenseEvent);
        Assert.AreEqual(SparringEnemy.AIState.Parried, sparringEnemy.CurrentState, "SparringEnemy should enter Parried stagger state.");
        Assert.AreEqual(1, sparringEnemy.ParryStaggerCount);

        player.SetTestInputs(Vector2.zero, sprint: false, guard: false);
        player.ClearTestInputOverride();
        yield return null;
        Assert.IsFalse(player.IsGuarding, "Releasing guard should return cleanly out of Guard stance.");
    }

    [UnityTest]
    public IEnumerator Combos_LightAndHeavyAttacksAcquireSoftLockRespectStopDistanceAndHitDummy()
    {
        yield return LoadShowcaseScene();

        // Isolate training dummy soft-lock combo test from the roaming sparring opponent
        if (sparringEnemy != null) sparringEnemy.enabled = false;

        // Position player within 3.2m of Dummy_Left so soft-lock engages cleanly
        GameObject leftDummyObj = GameObject.Find("Dummy_Left");
        Assert.IsNotNull(leftDummyObj);
        DummyEnemy leftDummy = leftDummyObj.GetComponent<DummyEnemy>();
        int initialHits = leftDummy.HitCount;

        // Place player ~2.8m in front of Dummy_Left facing it (preserve player's grounded Y)
        CharacterController cc = player.GetComponent<CharacterController>();
        cc.enabled = false;
        player.transform.position = new Vector3(leftDummyObj.transform.position.x, player.transform.position.y, leftDummyObj.transform.position.z - 2.8f);
        player.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, 1f));
        cc.enabled = true;
        yield return null;

        // Chain Light 1 -> Light 2 -> Heavy 1 -> Heavy 2 -> Heavy 3 (front sweep), buffering right after each hit connects
        float minDistanceObserved = float.MaxValue;
        bool[] heavySequence = { false, true, true, true };

        player.TriggerLightAttack();
        yield return null;
        Transform acquiredTarget = player.TargetEnemy;

        for (int nextIdx = 0; nextIdx < heavySequence.Length; nextIdx++)
        {
            float waitElapsed = 0f;
            while (player.IsAttacking && !player.HasDealtDamage && waitElapsed < 1.2f)
            {
                float d = Vector3.Distance(
                    new Vector3(player.transform.position.x, 0f, player.transform.position.z),
                    new Vector3(leftDummyObj.transform.position.x, 0f, leftDummyObj.transform.position.z));
                if (d < minDistanceObserved) minDistanceObserved = d;
                waitElapsed += Time.deltaTime;
                yield return null;
            }

            if (heavySequence[nextIdx]) player.TriggerHeavyAttack();
            else player.TriggerLightAttack();

            // Wait for current step to transition into next buffered step
            string currentMove = player.CurrentMoveName;
            waitElapsed = 0f;
            while (player.IsAttacking && player.CurrentMoveName == currentMove && waitElapsed < 1.0f)
            {
                float d = Vector3.Distance(
                    new Vector3(player.transform.position.x, 0f, player.transform.position.z),
                    new Vector3(leftDummyObj.transform.position.x, 0f, leftDummyObj.transform.position.z));
                if (d < minDistanceObserved) minDistanceObserved = d;
                waitElapsed += Time.deltaTime;
                yield return null;
            }
        }

        // Wait for final finisher Heavy 3 to connect and wrap up
        float elapsed = 0f;
        while (player.IsAttacking && elapsed < 1.2f)
        {
            float dist = Vector3.Distance(
                new Vector3(player.transform.position.x, 0f, player.transform.position.z),
                new Vector3(leftDummyObj.transform.position.x, 0f, leftDummyObj.transform.position.z));
            if (dist < minDistanceObserved) minDistanceObserved = dist;
            elapsed += Time.deltaTime;
            yield return null;
        }

        Debug.Log($"[Telemetry][Combo] target={acquiredTarget?.name} hits={leftDummy.HitCount - initialHits} minDist={minDistanceObserved:F2}m");

        Assert.AreEqual(leftDummyObj.transform, acquiredTarget, "Soft-lock should acquire closest Dummy_Left.");
        Assert.GreaterOrEqual(leftDummy.HitCount - initialHits, 4, "Chained light + heavy sweep combo should land at least 4 hits on Dummy_Left.");
        Assert.Greater(minDistanceObserved, 0.70f, "Soft-lock approach clamped improperly — clipped inside Dummy!");
    }

    [UnityTest]
    public IEnumerator Movement_180DegreePivotSnapsWithoutSluggishness()
    {
        yield return LoadShowcaseScene();

        player.SetTestInputs(new Vector2(0f, 1f), sprint: true, guard: false);
        yield return new WaitForSeconds(0.35f);
        Vector3 forwardBeforeTurn = player.transform.forward;

        // Slam opposite direction (180-degree reversal)
        player.SetTestInputs(new Vector2(0f, -1f), sprint: true, guard: false);
        yield return new WaitForSeconds(0.28f);

        float dot = Vector3.Dot(forwardBeforeTurn, player.transform.forward);
        Debug.Log($"[Telemetry][Pivot180] dotAfter0.28s={dot:F2}");
        Assert.Less(dot, -0.5f, $"180-degree reversal should turn cleanly past 120 deg within 0.28s (dot={dot:F2}).");
        player.ClearTestInputOverride();
    }

    [UnityTest]
    public IEnumerator SparringEnemy_ApproachesStrikesPlayerAndRespondsToCounterHit()
    {
        yield return LoadShowcaseScene();

        // Place player 2.8m in front of Ninja_Sparring preserving player's grounded Y
        CharacterController cc = player.GetComponent<CharacterController>();
        cc.enabled = false;
        player.transform.position = new Vector3(sparringEnemy.transform.position.x, player.transform.position.y, sparringEnemy.transform.position.z - 2.8f);
        player.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, 1f));
        cc.enabled = true;

        player.SetTestInputs(Vector2.zero, sprint: false, guard: true);
        float elapsed = 0f;
        while (elapsed < 3.5f && (player.BlocksLanded + player.ParriesLanded) == 0)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        Vector3 p = player.transform.position;
        Vector3 e = sparringEnemy.transform.position;
        float planar = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(e.x, e.z));
        Debug.Log($"[Telemetry][SparringAI] elapsed={elapsed:F2}s blocks={player.BlocksLanded} parries={player.ParriesLanded} enemyState={sparringEnemy.CurrentState} planar={planar:F2}m p={p} e={e}");
        Assert.Greater(player.BlocksLanded + player.ParriesLanded, 0, $"SparringEnemy failed to approach and strike Player within 3.5s (state={sparringEnemy.CurrentState}, planar={planar:F2}m).");

        // Release guard and counter with Heavy Strike!
        int hitsBefore = sparringEnemy.HitCount;
        player.SetTestInputs(Vector2.zero, sprint: false, guard: false);
        yield return null;
        player.TriggerHeavyAttack();
        yield return new WaitForSeconds(0.65f);

        Assert.Greater(sparringEnemy.HitCount, hitsBefore, "Counter-hit should connect cleanly on SparringEnemy using planar reach!");
        player.ClearTestInputOverride();
    }

    [UnityTest]
    public IEnumerator Camera_FollowsSmoothlyWithoutClippingOrViolentZoomOnNearbyEnemies()
    {
        yield return LoadShowcaseScene();

        // Move player right next to Dummies and sprint forward
        player.SetTestInputs(new Vector2(0f, 1f), sprint: true, guard: false);
        float elapsed = 0f;
        float minCamDist = float.MaxValue;
        while (elapsed < 0.8f)
        {
            if (thirdPersonCamera.CurrentDistance < minCamDist)
            {
                minCamDist = thirdPersonCamera.CurrentDistance;
            }
            elapsed += Time.deltaTime;
            yield return null;
        }

        Debug.Log($"[Telemetry][Camera] minDist={minCamDist:F2}m currentDist={thirdPersonCamera.CurrentDistance:F2}m");
        Assert.Greater(minCamDist, 4.0f, "Camera SphereCast should ignore Player/Enemy colliders and keep spacious ~5.0m follow distance near dummies.");
        player.ClearTestInputOverride();
    }

    [UnityTest]
    public IEnumerator Attack_RecoveryMoveCancelReturnsToLocomotionBeforeClipEnd()
    {
        yield return LoadShowcaseScene();

        player.SetTestInputs(Vector2.zero, sprint: false, guard: false);
        player.TriggerLightAttack();
        yield return null;

        Assert.IsTrue(player.IsAttacking, "Light attack should enter attacking state.");

        // Wait past active hit frame before supplying directional move input to trigger recovery cancel
        while (player.IsAttacking && !player.HasDealtDamage)
        {
            yield return null;
        }

        Assert.IsTrue(player.IsAttacking, "Attack should still be playing right after hit frame.");
        player.SetTestInputs(new Vector2(1f, 0f), sprint: false, guard: false);

        float maxProgressWhileAttacking = player.AttackProgress;
        float watchElapsed = 0f;
        while (player.IsAttacking && watchElapsed < 1.2f)
        {
            if (player.AttackProgress > maxProgressWhileAttacking)
            {
                maxProgressWhileAttacking = player.AttackProgress;
            }
            watchElapsed += Time.deltaTime;
            yield return null;
        }

        float speedAtExit = player.CurrentPlanarSpeed;
        // Current main uses 16 m/s² acceleration and a 2.7 m/s walk target.
        // Require half walking speed within 100ms, while retaining the immediate-cancel checks below.
        yield return new WaitForSeconds(0.10f);
        float speedAfterRamp = player.CurrentPlanarSpeed;

        Debug.Log($"[Telemetry][RecoveryCancel] maxProgressObserved={maxProgressWhileAttacking:F2} speedAtExit={speedAtExit:F3} speedAfter0.10s={speedAfterRamp:F2}");
        Assert.IsFalse(player.IsAttacking, "Recovery cancel should exit attacking state.");
        Assert.GreaterOrEqual(maxProgressWhileAttacking, 0.70f, "Cancel should wait until recoveryCancelRatio (~0.72) rather than canceling mid-hit.");
        Assert.Less(maxProgressWhileAttacking, 0.96f, $"Directional input should cancel attack recovery early instead of waiting until clip end ({maxProgressWhileAttacking:F2}).");
        Assert.Greater(speedAtExit, 0.0f, "HandleFreeMovement should begin accelerating immediately on the cancel frame.");
        Assert.GreaterOrEqual(speedAfterRamp, 1.35f, $"Player should reach half walking speed within 100ms after recovery cancel (observed={speedAfterRamp:F2}).");
        player.ClearTestInputOverride();
    }

    [UnityTest]
    public IEnumerator Sprint_PlaysDedicatedRunClipWithNaturalCadenceAndArmSwing()
    {
        yield return LoadShowcaseScene();

        player.SetTestInputs(new Vector2(0f, -1f), sprint: true, guard: false);
        yield return new WaitForSeconds(0.45f);

        Assert.AreEqual(1.0f, playerAnimator.speed, 0.02f, "Sprint should play the dedicated sprint clip at 1.0x speed.");

        AnimatorClipInfo[] clips = playerAnimator.GetCurrentAnimatorClipInfo(0);
        float runWeight = 0f;
        foreach (AnimatorClipInfo info in clips)
        {
            if (info.clip != null && info.clip.name == SprintClipName)
            {
                runWeight += info.weight;
            }
        }
        Assert.Greater(runWeight, 0.75f, $"Sprinting BlendTree should strongly weight {SprintClipName} (observed weight={runWeight:F2}).");

        Transform lHand = playerAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
        Transform lFoot = playerAnimator.GetBoneTransform(HumanBodyBones.LeftFoot);
        float minHandZ = float.MaxValue, maxHandZ = float.MinValue;
        float minFootZ = float.MaxValue, maxFootZ = float.MinValue;

        float elapsed = 0f;
        while (elapsed < 0.65f)
        {
            float hz = player.transform.InverseTransformPoint(lHand.position).z;
            float fz = player.transform.InverseTransformPoint(lFoot.position).z;
            if (hz < minHandZ) minHandZ = hz;
            if (hz > maxHandZ) maxHandZ = hz;
            if (fz < minFootZ) minFootZ = fz;
            if (fz > maxFootZ) maxFootZ = fz;
            elapsed += Time.deltaTime;
            yield return null;
        }

        float handSwing = maxHandZ - minHandZ;
        float footStride = maxFootZ - minFootZ;
        Debug.Log($"[Telemetry][RunClip] runWeight={runWeight:F2} animSpeed={playerAnimator.speed:F2} handSwing={handSwing:F2}m footStride={footStride:F2}m");
        Assert.Greater(handSwing, 0.12f, $"Sprint should visibly pump arms forward/back (handSwing={handSwing:F2}m).");
        Assert.Greater(footStride, 0.35f, $"Sprint should drive full front-to-back running stride (footStride={footStride:F2}m).");
        player.ClearTestInputOverride();
    }

    [UnityTest]
    public IEnumerator FootIK_PreservesSprintStrideComparedWithAnimatedPose()
    {
        yield return LoadShowcaseScene();
        var footIK = playerAnimator.GetComponent<PlayerFootIK>();
        Assert.IsNotNull(footIK, "The current player rig should have the slope-placement solver.");
        var foot = playerAnimator.GetBoneTransform(HumanBodyBones.LeftFoot);
        Assert.IsNotNull(foot);
        Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate, playerAnimator.cullingMode,
            "Player combat and foot placement must continue when the renderer is culled.");
        var skins = playerAnimator.GetComponentsInChildren<SkinnedMeshRenderer>();
        bool[] rendererStates = new bool[skins.Length];
        for (int i = 0; i < skins.Length; i++)
        {
            rendererStates[i] = skins[i].enabled;
            skins[i].enabled = false;
        }
        player.SetTestInputs(new Vector2(0f, -1f), sprint: true, guard: false);
        float[] stride = new float[2];
        try
        {
            for (int phase = 0; phase < stride.Length; phase++)
            {
                if (phase == 1)
                {
                    footIK.enabled = false;
                    playerAnimator.Rebind();
                }
                yield return new WaitForSeconds(0.5f);
                float minZ = float.MaxValue, maxZ = float.MinValue;
                for (float elapsed = 0f; elapsed < 0.65f; elapsed += Time.deltaTime)
                {
                    float z = player.transform.InverseTransformPoint(foot.position).z;
                    minZ = Mathf.Min(minZ, z);
                    maxZ = Mathf.Max(maxZ, z);
                    yield return null;
                }
                stride[phase] = maxZ - minZ;
            }

            Debug.Log($"[Telemetry][FootIK] hiddenRendererSolved={stride[0]:F3}m animated={stride[1]:F3}m");
            Assert.Greater(stride[1], 0.35f, "The source sprint itself must have a full animated stride.");
            Assert.Greater(stride[0], 0.35f, "The normal player startup must preserve stride with hidden renderers.");
            Assert.Greater(stride[0], stride[1] * 0.65f, "Ground placement must preserve most animated foot travel.");
        }
        finally
        {
            footIK.enabled = true;
            for (int i = 0; i < skins.Length; i++) skins[i].enabled = rendererStates[i];
            player.ClearTestInputOverride();
        }
    }

    [UnityTest]
    public IEnumerator SifuAvoid_HighVsLowStaysInPlaceRestoresStructureAndOpensPunish()
    {
        yield return LoadShowcaseScene();

        // Keep sparring AI paused during deterministic high/low height-matching checks
        sparringEnemy.enabled = false;

        CharacterController cc = player.GetComponent<CharacterController>();
        cc.enabled = false;
        player.transform.position = new Vector3(sparringEnemy.transform.position.x, player.transform.position.y, sparringEnemy.transform.position.z - 1.55f);
        player.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, 1f));
        cc.enabled = true;

        // 1. Hold late Guard to absorb one blocked hit and build Player Structure
        player.SetTestInputs(Vector2.zero, sprint: false, guard: true);
        yield return new WaitForSeconds(0.30f); // Past 0.24s parry window -> pure Block
        player.ReceiveEnemyAttack(sparringEnemy.transform, 5.5f, sparringEnemy, AttackHeight.HighMid);
        float structureAfterBlock = player.Structure;
        Assert.Greater(structureAfterBlock, 15f, "Blocking should build Player Structure meter.");

        yield return new WaitForSeconds(0.08f);
        Vector3 pocketPosBeforeAvoid = player.transform.position;

        // 2. Sifu Avoid (Duck) against High/Mid strike
        player.TriggerAvoid(AvoidDirection.Down);
        yield return null;
        Assert.IsTrue(player.IsAvoiding, "TriggerAvoid should enter Avoiding state.");
        Assert.AreEqual(AvoidDirection.Down, player.CurrentAvoidDirection);

        player.ReceiveEnemyAttack(sparringEnemy.transform, 5.5f, sparringEnemy, AttackHeight.HighMid);
        Assert.AreEqual(1, player.AvoidsLanded, "Ducking Avoid should cleanly evade High/Mid strike.");
        Assert.AreEqual("AVOID!", player.LastDefenseEvent);
        Assert.IsTrue(player.HasAvoidCounterWindow, "Successful Avoid must open Counter-Punish window.");
        Assert.Less(player.Structure, structureAfterBlock, "Sifu Avoid must restore Player Structure.");

        while (player.IsAvoiding)
        {
            yield return null;
        }
        yield return new WaitForSeconds(0.08f);

        float pocketDrift = Vector2.Distance(
            new Vector2(pocketPosBeforeAvoid.x, pocketPosBeforeAvoid.z),
            new Vector2(player.transform.position.x, player.transform.position.z));
        Debug.Log($"[Telemetry][Avoid] drift={pocketDrift:F3}m structAfterBlock={structureAfterBlock:F1} structAfterAvoid={player.Structure:F1}");
        Assert.Less(pocketDrift, 0.20f, $"Sifu Avoid must stay firmly in pocket range rather than sliding out (drift={pocketDrift:F2}m).");

        // 3. Hop Avoid cleanly clears Low Sweep
        player.TriggerAvoid(AvoidDirection.Hop);
        yield return null;
        Assert.IsTrue(player.IsAvoiding, "Hop Avoid should enter Avoiding state cleanly.");
        player.ReceiveEnemyAttack(sparringEnemy.transform, 5.5f, sparringEnemy, AttackHeight.Low);
        Assert.AreEqual(2, player.AvoidsLanded, "Hop Avoid should cleanly evade Low Sweep.");
        Assert.AreEqual("AVOID!", player.LastDefenseEvent);

        while (player.IsAvoiding)
        {
            yield return null;
        }
        yield return new WaitForSeconds(0.08f);

        // 4. Wrong height check: Duck Avoid must NOT evade a Low Sweep
        int avoidsBeforeWrong = player.AvoidsLanded;
        player.TriggerAvoid(AvoidDirection.Down);
        yield return null;
        player.ReceiveEnemyAttack(sparringEnemy.transform, 5.5f, sparringEnemy, AttackHeight.Low);
        Assert.AreEqual(avoidsBeforeWrong, player.AvoidsLanded, "Ducking into a Low Sweep must get caught cleanly (height match enforced).");

        // 5. Also verify Hop Avoid does NOT evade a High/Mid strike
        while (player.IsAvoiding)
        {
            yield return null;
        }
        yield return new WaitForSeconds(0.45f); // clear hitReactionTimer cleanly
        player.TriggerAvoid(AvoidDirection.Hop);
        yield return null;
        player.ReceiveEnemyAttack(sparringEnemy.transform, 5.5f, sparringEnemy, AttackHeight.HighMid);
        Assert.AreEqual(avoidsBeforeWrong, player.AvoidsLanded, "Hopping Avoid should not evade a High/Mid strike.");

        player.ClearTestInputOverride();
    }

    [UnityTest]
    public IEnumerator StepDodge_LockedOnSidestepsLaterallyWithCrispStopBrake()
    {
        yield return LoadShowcaseScene();

        // Lock onto SparringEnemy cleanly
        player.SetLockOnTarget(sparringEnemy.transform);
        yield return new WaitForSeconds(0.10f);
        Assert.IsTrue(player.IsLockedOn);

        Vector3 startPos = player.transform.position;
        player.SetTestInputs(new Vector2(1f, 0f), sprint: false, guard: false);
        yield return null;
        player.TriggerDodge();
        yield return null;

        Assert.IsTrue(player.IsDodging, "TriggerDodge should start Step-Dodge.");
        Assert.IsTrue(player.IsInvulnerable, "Step-Dodge startup should grant i-frames.");

        while (player.IsDodging)
        {
            yield return null;
        }

        // Release move input and confirm hard foot-plant stop without generic sliding tail
        player.SetTestInputs(Vector2.zero, sprint: false, guard: false);
        yield return null;
        float speedRightAfterDodge = player.CurrentPlanarSpeed;
        float displacement = Vector2.Distance(
            new Vector2(startPos.x, startPos.z),
            new Vector2(player.transform.position.x, player.transform.position.z));

        Vector3 toLocked = (sparringEnemy.transform.position - player.transform.position);
        toLocked.y = 0f;
        float facingDot = Vector3.Dot(player.transform.forward, toLocked.normalized);

        Debug.Log($"[Telemetry][StepDodgeLock] disp={displacement:F2}m endSpeed={speedRightAfterDodge:F3} facingDot={facingDot:F2}");
        Assert.Greater(displacement, 1.25f, "Locked-on Step-Dodge should still cover crisp evasive space.");
        Assert.Less(speedRightAfterDodge, 0.05f, $"Step-Dodge should brake cleanly to zero without lingering slide (endSpeed={speedRightAfterDodge:F2}).");
        Assert.Greater(facingDot, 0.70f, $"Locked-on sidestep should keep facing LockedTarget rather than spinning away (dot={facingDot:F2}).");
        player.ClearTestInputOverride();
    }

    [UnityTest]
    public IEnumerator LockOn_TogglesStrafesBreaksForSprintCyclesTargetsAndUnlocks()
    {
        yield return LoadShowcaseScene();

        // 1. Toggle Lock-On
        player.ToggleLockOn();
        yield return new WaitForSeconds(0.25f);
        Assert.IsTrue(player.IsLockedOn, "ToggleLockOn should lock onto nearest/aligned enemy.");
        Assert.IsTrue(thirdPersonCamera.IsLockedOn, "ThirdPersonCamera should mirror player Lock-On state.");
        Transform firstLocked = player.LockedTarget;

        // 2. Strafe sideways while locked -> uses LockOnLocomotion & keeps facing target
        player.SetTestInputs(new Vector2(1f, 0f), sprint: false, guard: false);
        yield return new WaitForSeconds(0.30f);
        Assert.IsTrue(player.IsActivelyLockOnStrafing, "Walking sideways while locked should use lock-on strafing.");
        Assert.IsTrue(
            playerAnimator.GetCurrentAnimatorStateInfo(0).IsName("LockOnLocomotion"),
            "Animator should switch to LockOnLocomotion 2D BlendTree while strafing locked target.");

        Vector3 toFirst = firstLocked.position - player.transform.position;
        toFirst.y = 0f;
        float strafeFacingDot = Vector3.Dot(player.transform.forward, toFirst.normalized);
        Assert.Greater(strafeFacingDot, 0.80f, $"Lock-on strafe should face locked target (dot={strafeFacingDot:F2}).");

        // 3. Holding Sprint breaks cleanly into forward Run_F locomotion
        player.SetTestInputs(new Vector2(0f, -1f), sprint: true, guard: false);
        yield return new WaitForSeconds(0.25f);
        Assert.IsFalse(player.IsActivelyLockOnStrafing, "Sprinting should break free from slow lock-on strafe.");
        Assert.IsTrue(playerAnimator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"), "Sprint while locked should switch back to forward Locomotion (Run_F).");

        // 4. Cycle target switches cleanly to another enemy
        player.SetTestInputs(Vector2.zero, sprint: false, guard: false);
        yield return null;
        player.CycleLockOnTarget(1);
        yield return new WaitForSeconds(0.10f);
        Assert.IsTrue(player.IsLockedOn);
        Assert.AreNotSame(firstLocked, player.LockedTarget, $"CycleLockOnTarget should switch to next available arena enemy (stayed on '{firstLocked?.name}').");

        // 5. Toggle Lock-On off releases camera & player
        player.ToggleLockOn();
        yield return new WaitForSeconds(0.10f);
        Assert.IsFalse(player.IsLockedOn, "Second ToggleLockOn call should disengage lock-on.");
        Assert.IsFalse(thirdPersonCamera.IsLockedOn, "ThirdPersonCamera should release lock-on when disengaged.");
        player.ClearTestInputOverride();
    }

    [UnityTest]
    public IEnumerator RebindableControls_ShiftHoldTapCtrlToggleRmbParrySkillsItemsAndInventoryWork()
    {
        yield return LoadShowcaseScene();
        if (sparringEnemy != null) sparringEnemy.enabled = false;
        player.ClearTestInputOverride();

        string prevRebinds = GameSettingsService.Data != null ? GameSettingsService.Data.inputRebindsJson : "";
        var prevBgBehavior = InputSystem.settings.backgroundBehavior;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var mouse = InputSystem.AddDevice<Mouse>();
#if UNITY_EDITOR
        var prevRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        try
        {
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
            KeybindRebindService.Reset();
            yield return null;

            // 1. Tap Shift (<0.22s) -> Step-Dodge
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftShift));
            yield return null;
            bool shiftPressedMid = keyboard.leftShiftKey.isPressed;
            bool sysDownMid = InputSystem.actions != null && InputSystem.actions.FindAction("Player/Dodge").IsPressed();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return null;
            Assert.IsTrue(player.IsDodging,
                $"Tap Shift failed: isPaused={PauseMenuController.IsPaused}, cine={player.IsCinematicLocked}, shiftMid={shiftPressedMid}, sysDownMid={sysDownMid}, sprintDisp={player.GetBindingDisplay("Sprint")}, dodgeDisp={player.GetBindingDisplay("Dodge")}");
            while (player.IsDodging) yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(0.20f);

            // 2. Hold Shift (>=0.18s) -> Sprint without triggering Dodge on release
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S, Key.LeftShift));
            yield return new WaitForSeconds(0.28f);
            Assert.IsTrue(player.IsSprinting, "Holding Shift >= 0.18s while moving should Sprint.");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            Assert.IsFalse(player.IsDodging, "Releasing Shift after a Sprint hold must NOT trigger Dodge.");

            // 3. Tap LeftCtrl -> Toggle Run on, Move sprints, Tap Shift while Ctrl-running -> immediate Dodge
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftCtrl));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            Assert.IsTrue(player.IsCtrlSprintToggled, "Quick LeftCtrl tap should toggle Sprint on.");

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
            yield return new WaitForSeconds(0.05f);
            Assert.IsTrue(player.IsSprinting, "Moving with Ctrl sprint toggled should run.");

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S, Key.LeftShift));
            yield return null;
            Assert.IsTrue(player.IsDodging, "Pressing Shift while Ctrl-sprinting should Dodge immediately on press.");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            while (player.IsDodging) yield return null;
            yield return new WaitForSeconds(0.25f);
            if (player.IsCtrlSprintToggled) player.SimulateCtrlTapToggle();

            // 4. RMB -> Guard & Parry Window + Hold RMB + A -> Sifu Avoid Left
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right, true));
            yield return null;
            Assert.IsTrue(player.IsGuarding, "Holding RMB should enter Guard.");
            Assert.IsTrue(player.IsParryWindowActive, "Pressing RMB should open Deflect/Parry window.");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A));
            yield return null;
            Assert.IsTrue(player.IsAvoiding, "Pressing A while holding RMB should trigger Sifu Avoid.");
            Assert.AreEqual(AvoidDirection.Left, player.CurrentAvoidDirection);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right, false));
            while (player.IsAvoiding) yield return null;
            yield return null;
            Assert.IsFalse(player.IsGuarding, "Releasing RMB should exit Guard.");

            // 5. Empty skill slots start inactive; after learning & equipping, Skill Q (Skill1), H (Skill4), then Item 2 -> Focus Tea resets cooldown
            Assert.AreEqual(8, player.SkillCount);
            Assert.AreEqual(4, player.ItemSlotCount);
            Assert.IsFalse(player.UseSkill(0), "Unlearned Skill 1 slot must start empty.");
            PlayerInventoryService.AddResources(1000);
            Assert.IsTrue(PlayerSkillService.TryLearnSkill("five_inch_punch", out _));
            Assert.IsTrue(PlayerSkillService.TryLearnSkill("crescent_kick", out _));
            Assert.IsTrue(PlayerSkillService.TryEquipSkillToSlot("crescent_kick", 3, out _));

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Assert.IsTrue(player.IsAttacking, "Pressing Q should trigger Skill 1.");
            Assert.AreEqual("5 inch punch", player.CurrentMoveName);
            Assert.Greater(player.GetSkillSlot(0).CooldownRemaining, 0.5f);
            while (player.IsAttacking) yield return null;

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.H));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Assert.IsTrue(player.IsAttacking, "Pressing H should trigger Skill 4 cleanly without HUD conflict.");
            Assert.AreEqual("cressent kick", player.CurrentMoveName);
            while (player.IsAttacking) yield return null;

            int teaBefore = player.GetItemSlot(1).Count;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit2));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Assert.AreEqual(teaBefore - 1, player.GetItemSlot(1).Count, "Pressing 2 should consume Focus Tea.");
            Assert.AreEqual(0f, player.GetSkillSlot(0).CooldownRemaining, 0.001f, "Focus Tea should reset Skill cooldowns.");

            // 6. Live Rebind Skill1 -> T & Dodge -> Space via KeybindRebindService, then verify new keys work!
            var skill1Row = System.Linq.Enumerable.First(KeybindRebindService.Bindings(), r => r.action.name == "Skill1");
            skill1Row.action.ApplyBindingOverride(skill1Row.index, "<Keyboard>/t");
            var dodgeRow = System.Linq.Enumerable.First(KeybindRebindService.Bindings(), r => r.action.name == "Dodge");
            dodgeRow.action.ApplyBindingOverride(dodgeRow.index, "<Keyboard>/space");
            GameSettingsService.Data.inputRebindsJson = KeybindRebindService.Actions.SaveBindingOverridesAsJson();
            GameSettingsService.Save();
            yield return null;

            Assert.AreEqual("T", player.GetBindingDisplay("Skill1", ""));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.T));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Assert.IsTrue(player.IsAttacking, "Rebound Skill1 hotkey [T] should trigger Skill1.");
            while (player.IsAttacking) yield return null;

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Assert.IsTrue(player.IsDodging, "Rebound Dodge hotkey [Space] should Dodge immediately on press.");
            while (player.IsDodging) yield return null;

            // 7. Tab -> Toggle Inventory (and Esc closes Inventory cleanly without opening PauseMenu)
            Assert.IsFalse(player.IsInventoryOpen);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Tab));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Assert.IsTrue(player.IsInventoryOpen, "Pressing Tab should open Inventory.");
            Assert.IsFalse(player.UseSkill(3), "Skills should be blocked while Inventory is open.");

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            Assert.IsFalse(player.IsInventoryOpen, "Pressing Escape should close Inventory cleanly.");
            Assert.IsFalse(PauseMenuController.IsPaused, "Closing Inventory with Escape must not pause the game.");
        }
        finally
        {
            if (player != null && player.IsInventoryOpen) player.SetInventoryOpen(false);
            PlayerSkillService.ResetToDefaults(notify: false);
            PlayerInventoryService.ResetToDefaults(notify: false);
            if (GameSettingsService.Data != null) GameSettingsService.Data.inputRebindsJson = prevRebinds;
            KeybindRebindService.Restore();
            if (GameSettingsService.Data != null) GameSettingsService.Save();
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            InputSystem.settings.backgroundBehavior = prevBgBehavior;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = prevRouting;
#endif
        }
    }

    [UnityTest]
    public IEnumerator SpaceKey_TriggersJump_ArcsAndLands()
    {
        yield return LoadShowcaseScene();
        if (sparringEnemy != null) sparringEnemy.enabled = false;
        player.ClearTestInputOverride();

        float captureStep = Time.captureDeltaTime;
        Time.captureDeltaTime = 1f / 60f;
        var prevBgBehavior = InputSystem.settings.backgroundBehavior;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        var keyboard = InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
        var prevRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        try
        {
            keyboard.MakeCurrent();
            KeybindRebindService.Restore();
            // Settle onto ground
            for (int i = 0; i < 6; i++) yield return null;

            float startY = player.transform.position.y;
            Assert.IsTrue(player.IsGrounded, "Player should start grounded before jumping.");
            Assert.AreEqual("Space", player.GetBindingDisplay("Jump", ""));

            // Press Space
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());

            Assert.IsTrue(player.IsJumping, "Pressing Space should start Jump.");
            Assert.IsFalse(player.IsDodging, "Pressing Space must not trigger Dodge by default.");

            float peakY = startY;
            bool sawAirborne = false;
            bool sawJumpAnim = false;
            int jumpBeginHash = Animator.StringToHash("Jump_Begin");
            int jumpFallHash = Animator.StringToHash("Jump_Fall");

            for (int f = 0; f < 120; f++)
            {
                yield return null;
                float y = player.transform.position.y;
                if (y > peakY) peakY = y;
                if (!player.IsGrounded) sawAirborne = true;

                AnimatorStateInfo st = playerAnimator.GetCurrentAnimatorStateInfo(0);
                AnimatorStateInfo next = playerAnimator.GetNextAnimatorStateInfo(0);
                if (st.shortNameHash == jumpBeginHash || st.shortNameHash == jumpFallHash ||
                    next.shortNameHash == jumpBeginHash || next.shortNameHash == jumpFallHash)
                {
                    sawJumpAnim = true;
                }

                if (sawAirborne && player.IsGrounded && !player.IsJumping && f > 12)
                {
                    break;
                }
            }

            Assert.IsTrue(sawAirborne, "Player should become airborne during jump.");
            Assert.IsTrue(sawJumpAnim, "PlayerAnimator should enter Jump_Begin or Jump_Fall during jump.");
            Assert.Greater(peakY - startY, 1.0f, $"Jump arc should rise > 1.0m (rose {peakY - startY:F2}m).");
            Assert.IsFalse(player.IsJumping, "Player should finish jumping upon landing.");
            Assert.IsTrue(player.IsGrounded, "Player should be grounded after landing.");
            Assert.AreEqual(startY, player.transform.position.y, 0.08f, "Player should land cleanly at floor level.");
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = prevBgBehavior;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = prevRouting;
#endif
            Time.captureDeltaTime = captureStep;
        }
    }
}
