using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class LavaArenaMechanicsPlayModeTests
{
    LavaBossController boss;
    PlayerController player;
    BossHUDController hud;
    float previousCaptureStep, previousMaximumStep;
    bool Capturing => Array.IndexOf(Environment.GetCommandLineArgs(), "-arenaCaptures") >= 0;

    [UnitySetUp]
    public IEnumerator Load()
    {
        Time.timeScale = 1;
        previousCaptureStep = Time.captureDeltaTime;
        previousMaximumStep = Time.maximumDeltaTime;
        if (Capturing)
        {
            // Cap stalls from PNG readback without accelerating scaled time relative to hit-flash time.
            Time.captureDeltaTime = 0;
            Time.maximumDeltaTime = 1f / 30f;
        }
        yield return SceneManager.LoadSceneAsync("LavaBossArena");
        yield return null;
        Object.FindAnyObjectByType<BossCinematicDirector>().BypassForCombatTests();
        boss = Object.FindAnyObjectByType<LavaBossController>();
        player = Object.FindAnyObjectByType<PlayerController>();
        hud = Object.FindAnyObjectByType<BossHUDController>();
        player.SetTestInputs(Vector2.zero, false, false);
    }

    [TearDown]
    public void RestoreClock()
    {
        Time.timeScale = 1;
        Time.captureDeltaTime = previousCaptureStep;
        Time.maximumDeltaTime = previousMaximumStep;
    }

    static IEnumerator Until(Func<bool> condition, float timeout = 10)
    {
        float deadline = Time.realtimeSinceStartup + timeout;
        while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsTrue(condition(), "Arena mechanic condition timed out.");
    }

    static void Place(GameObject target, Vector3 position, Quaternion rotation)
    {
        var body = target.GetComponent<CharacterController>();
        if (body) body.enabled = false;
        target.transform.SetPositionAndRotation(position, rotation);
        if (body) body.enabled = true;
        Physics.SyncTransforms();
    }

    void HoldBossInRecovery()
    {
        boss.ForceMove(LavaBossController.Move.Haymaker);
        boss.OpenCounterPunishWindow(30);
    }

    void BringBossClose()
    {
        var direction = Quaternion.AngleAxis(26, Vector3.up) * player.transform.forward;
        var position = player.transform.position + direction * 1.55f;
        position.y = .02f;
        Place(boss.gameObject, position, Quaternion.LookRotation(-direction));
    }

    [UnityTest]
    public IEnumerator ArenaContainsFourColumnsAndVolcanicSanctuary()
    {
        HoldBossInRecovery();
        var pillars = Object.FindObjectsByType<BossDestructiblePillar>();
        Assert.AreEqual(4, pillars.Length);
        foreach (var pillar in pillars)
        {
            Assert.IsFalse(pillar.IsBroken);
            Assert.IsTrue(pillar.intactCollider.enabled && pillar.intactVisual.activeSelf);
            Assert.IsFalse(pillar.brokenRubble.activeSelf);
            Assert.AreEqual(0, pillar.brokenRubble.GetComponentsInChildren<Collider>(true).Length);
            Assert.AreEqual(6.2f, Mathf.Abs(pillar.transform.position.x), .01f);
            Assert.AreEqual(6.2f, Mathf.Abs(pillar.transform.position.z), .01f);
            var renderer = pillar.intactVisual.GetComponentInChildren<MeshRenderer>();
            Assert.AreEqual(3.8f, renderer.bounds.size.y, .05f);
            Assert.IsTrue(renderer.GetComponent<MeshFilter>().sharedMesh.name.Contains("column"));
        }
        var dressing = GameObject.Find("KayKit Volcanic Sanctuary");
        Assert.IsNotNull(dressing);
        foreach (var renderer in dressing.GetComponentsInChildren<Renderer>(true))
        foreach (var mat in renderer.sharedMaterials)
        {
            Assert.IsNotNull(mat, renderer.name);
            Assert.IsTrue(mat.shader.isSupported, mat.name);
            Assert.AreNotEqual("Hidden/InternalErrorShader", mat.shader.name);
            if (renderer is MeshRenderer)
            {
                Assert.AreEqual("Universal Render Pipeline/Lit", mat.shader.name);
                Assert.AreEqual("dungeon_texture", mat.GetTexture("_BaseMap").name);
            }
        }
        var floor = GameObject.Find("Ground").GetComponent<Renderer>().sharedMaterial;
        Assert.IsTrue(floor.IsKeywordEnabled("_EMISSION"));
        Assert.AreNotEqual(0, (int)(floor.globalIlluminationFlags & UnityEngine.MaterialGlobalIlluminationFlags.AnyEmissive));
        Assert.AreEqual(8, dressing.GetComponentsInChildren<BossArenaTorch>().Length);
        Assert.IsNotNull(GameObject.Find("Crimson sanctuary banner -1"));
        yield return new WaitForSeconds(.4f);
        Capture("Arena_Overview_KayKit", new Vector3(17, 17, -21), new Vector3(0, 1, 1));
    }

    [UnityTest]
    public IEnumerator RushLocksLaneShattersColumnAndGrantsTwoPointFiveSecondPunish()
    {
        var pillar = GameObject.Find("BossPillar_4").GetComponent<BossDestructiblePillar>();
        Place(boss.gameObject, new Vector3(6.2f, .02f, 1.2f), Quaternion.identity);
        Place(player.gameObject, new Vector3(6.2f, player.transform.position.y, 9.8f), Quaternion.Euler(0, 180, 0));
        int breaks = 0;
        boss.OnStructureBreak += () => breaks++;
        boss.ForceMove(LavaBossController.Move.Rush);
        yield return Until(() => boss.ChargeDirection.sqrMagnitude > .9f);
        var locked = boss.ChargeDirection;
        Place(player.gameObject, new Vector3(10, player.transform.position.y, 9.8f), Quaternion.Euler(0, 180, 0));
        yield return Until(() => boss.State == LavaBossController.Mode.Charging);
        Assert.Greater(Vector3.Dot(locked, boss.ChargeDirection), .999f);
        yield return new WaitForSeconds(.09f);
        Assert.AreEqual(LavaBossController.Mode.Charging, boss.State);
        Capture("Boss_Pillar_Charge", new Vector3(11, 4.8f, -.5f), new Vector3(6.2f, 1.6f, 5.3f));
        yield return Until(() => pillar.IsBroken);
        float crashTime = Time.time;
        Assert.AreEqual(LavaBossController.Mode.Staggered, boss.State);
        Assert.AreEqual(boss.config.maxStructure, boss.Structure);
        Assert.AreEqual(1, breaks);
        Assert.IsFalse(pillar.intactCollider.enabled || pillar.intactVisual.activeSelf);
        Assert.IsTrue(pillar.brokenRubble.activeSelf);
        Assert.IsFalse(pillar.TryShatter(Vector3.forward));
        Assert.IsFalse(player.IsCinematicLocked || boss.CinematicPaused);
        float before = boss.HP;
        boss.TakeCombatHit(Vector3.forward, 0, 20, 0, false, false);
        Assert.AreEqual(30, before - boss.HP, .01f);
        yield return new WaitForSeconds(.12f);
        Capture("Boss_Pillar_Shatter_Stun", new Vector3(10, 3.2f, 1.5f), new Vector3(6.2f, 1.4f, 5.6f));
        yield return Until(() => Time.time - crashTime >= 2.35f);
        Assert.AreEqual(LavaBossController.Mode.Staggered, boss.State);
        yield return Until(() => boss.State != LavaBossController.Mode.Staggered);
        Assert.That(Time.time - crashTime, Is.InRange(2.45f, 2.7f));
    }

    [UnityTest]
    public IEnumerator ParryDuringChargeInterruptsItWithoutShatteringAnUnreachedPillar()
    {
        Place(boss.gameObject, new Vector3(0, .02f, 0), Quaternion.identity);
        Place(player.gameObject, new Vector3(0, player.transform.position.y, 3), Quaternion.Euler(0, 180, 0));
        boss.ForceMove(LavaBossController.Move.Rush);
        yield return Until(() => boss.State == LavaBossController.Mode.Charging);
        player.SetTestInputs(Vector2.zero, false, true);
        yield return Until(() => boss.State == LavaBossController.Mode.Recovery);
        Assert.AreEqual(1, player.ParriesLanded);
        Assert.IsTrue(player.HasCritCounterBuff);
        foreach (var pillar in Object.FindObjectsByType<BossDestructiblePillar>()) Assert.IsFalse(pillar.IsBroken);
    }

    [UnityTest]
    public IEnumerator RushAppearsNaturallyInBothPhases()
    {
        Place(boss.gameObject, new Vector3(0, .02f, 5), Quaternion.Euler(0, 180, 0));
        Place(player.gameObject, new Vector3(0, player.transform.position.y, -3), Quaternion.identity);
        yield return Until(() => boss.State == LavaBossController.Mode.Windup && boss.CurrentMove == LavaBossController.Move.Rush);
        boss.TakeCombatHit(Vector3.forward, 0, boss.config.maxHP * .5f, 0, false, false);
        Assert.IsTrue(boss.PhaseTwo);
        yield return Until(() => boss.State == LavaBossController.Mode.Recovery);
        // A fresh ranged approach must offer a Rush even after the last Phase 1 move was Rush.
        yield return Until(() => boss.State == LavaBossController.Mode.Windup && boss.CurrentMove == LavaBossController.Move.Rush);
    }

    [UnityTest]
    public IEnumerator PerfectParryGrantsAndConsumesOneCriticalMeleeHit()
    {
        BringBossClose();
        HoldBossInRecovery();
        player.SetTestInputs(Vector2.zero, false, true);
        player.ReceiveEnemyAttack(boss.transform, 0, null, AttackHeight.HighMid, 16);
        Assert.IsTrue(player.HasCritCounterBuff);
        Assert.IsTrue(GameObject.Find("Critical counter hand ember").activeSelf);
        player.SetTestInputs(Vector2.zero, false, false);
        float maxHp = boss.config.maxHP;
        player.TriggerLightAttack();
        yield return Until(() => boss.HP < maxHp);
        float critDmg = maxHp - boss.HP;
        Assert.GreaterOrEqual(critDmg, 28f * 1.50f, $"Critical parry counter must deal >=1.5x base damage (got {critDmg:0.00}).");
        Assert.IsFalse(player.HasCritCounterBuff);
        Assert.IsFalse(player.ConsumeCritCounter());
        yield return null;
        Assert.AreEqual(LocalizationService.Get("critCounter"), hud.banner.text);
        yield return new WaitForSeconds(.045f);
        var center = (boss.transform.position + player.transform.position) * .5f + Vector3.up * 1.2f;
        Capture("Player_Crit_Counter", center + new Vector3(4.5f, 1.4f, -4), center);
        yield return Until(() => !player.IsAttacking);
        float before = boss.HP;
        player.TriggerLightAttack();
        yield return Until(() => boss.HP < before);
        float followUpDmg = before - boss.HP;
        Assert.Greater(followUpDmg, 20f, "Follow-up light strike must still connect cleanly.");
        Assert.Less(followUpDmg, critDmg * 0.85f, "Only one hit consumes the critical reward.");
    }

    [UnityTest]
    public IEnumerator PerfectAvoidCriticalReplacesRatherThanStacksAvoidBonus()
    {
        BringBossClose();
        HoldBossInRecovery();
        player.SetTestInputs(Vector2.zero, false, true);
        player.TriggerAvoid(AvoidDirection.Down);
        player.ReceiveEnemyAttack(boss.transform, 0, null, AttackHeight.HighMid, 16);
        Assert.AreEqual(1, player.AvoidsLanded);
        Assert.IsTrue(player.HasCritCounterBuff && player.HasAvoidCounterWindow);
        player.SetTestInputs(Vector2.zero, false, false);
        float maxHp = boss.config.maxHP;
        player.TriggerLightAttack();
        yield return Until(() => boss.HP < maxHp);
        float critDmg = maxHp - boss.HP;
        Assert.GreaterOrEqual(critDmg, 28f * 1.50f, $"Critical counter must apply >=1.5x base damage (got {critDmg:0.00}).");
        Assert.Less(critDmg, 28f * 2.50f, $"Avoid bonus must replace rather than stack above single crit (got {critDmg:0.00}).");
        Assert.IsFalse(player.HasCritCounterBuff);
    }

    [UnityTest]
    public IEnumerator CriticalRewardExpiresAndWrongAvoidDoesNotGrantIt()
    {
        HoldBossInRecovery();
        player.SetTestInputs(Vector2.zero, false, true);
        player.TriggerAvoid(AvoidDirection.Down);
        player.ReceiveEnemyAttack(boss.transform, 0, null, AttackHeight.Low, 0);
        Assert.IsFalse(player.HasCritCounterBuff);
        player.SetTestInputs(Vector2.zero, false, false);
        yield return new WaitForSeconds(.6f);
        player.SetTestInputs(Vector2.zero, false, true);
        player.ReceiveEnemyAttack(boss.transform, 0, null, AttackHeight.HighMid, 0);
        Assert.IsTrue(player.HasCritCounterBuff);
        yield return new WaitForSeconds(1.65f);
        Assert.IsFalse(player.HasCritCounterBuff);
        Assert.IsFalse(GameObject.Find("Critical counter hand ember"));
    }

    void Capture(string name, Vector3 position, Vector3 focus)
    {
        if (!Capturing) return;
        var camera = Camera.main;
        var previousPosition = camera.transform.position;
        var previousRotation = camera.transform.rotation;
        float fov = camera.fieldOfView;
        var oldTarget = camera.targetTexture;
        var oldActive = RenderTexture.active;
        var canvases = Object.FindObjectsByType<Canvas>();
        var modes = new RenderMode[canvases.Length];
        var cameras = new Camera[canvases.Length];
        var distances = new float[canvases.Length];
        var target = RenderTexture.GetTemporary(1280, 720, 24);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
            camera.fieldOfView = name == "Arena_Overview_KayKit" ? 55 : 48;
            camera.targetTexture = target;
            for (int i = 0; i < canvases.Length; i++)
            {
                modes[i] = canvases[i].renderMode; cameras[i] = canvases[i].worldCamera; distances[i] = canvases[i].planeDistance;
                if (modes[i] != RenderMode.ScreenSpaceOverlay) continue;
                canvases[i].renderMode = RenderMode.ScreenSpaceCamera; canvases[i].worldCamera = camera;
                canvases[i].planeDistance = camera.nearClipPlane + .1f;
            }
            var floorMaterial = GameObject.Find("Ground").GetComponent<Renderer>().sharedMaterial;
            Debug.Log($"Arena capture {name}: pipeline={UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name}, colorSpace={QualitySettings.activeColorSpace}, sRGB={target.sRGB}, floor={floorMaterial.name}, emission={floorMaterial.GetColor("_EmissionColor")}, emissionEnabled={floorMaterial.IsKeywordEnabled("_EMISSION")}, emissionMap={floorMaterial.GetTexture("_EmissionMap")?.name}, bounce={GameObject.Find("Sanctuary bounce fill").GetComponent<Light>().intensity}");
            Canvas.ForceUpdateCanvases(); camera.Render(); RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
            Directory.CreateDirectory("Logs/Arena-Captures");
            File.WriteAllBytes("Logs/Arena-Captures/" + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            for (int i = 0; i < canvases.Length; i++)
            { canvases[i].renderMode = modes[i]; canvases[i].worldCamera = cameras[i]; canvases[i].planeDistance = distances[i]; }
            camera.transform.SetPositionAndRotation(previousPosition, previousRotation); camera.fieldOfView = fov;
            camera.targetTexture = oldTarget; RenderTexture.active = oldActive;
            RenderTexture.ReleaseTemporary(target); Object.Destroy(image);
        }
    }
}
