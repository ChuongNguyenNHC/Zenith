using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

public sealed class LavaBossPlayModeTests
{
    LavaBossController boss;
    PlayerController player;
    PlayerHealth health;
    BossHUDController hud;
    BossOutcomeOverlay outcome;

    [UnitySetUp]
    public IEnumerator LoadArena()
    {
        Time.timeScale=1;
        yield return SceneManager.LoadSceneAsync("LavaBossArena");
        yield return null;
        Object.FindAnyObjectByType<BossCinematicDirector>()?.BypassForCombatTests();
        hud=Object.FindAnyObjectByType<BossHUDController>();
        boss=hud.boss; player=hud.player; health=hud.health;
        outcome=Object.FindAnyObjectByType<BossOutcomeOverlay>();
        Assert.IsTrue(boss.animator.isHuman && boss.animator.avatar.isValid);
        Assert.AreSame(health,player.GetComponent<PlayerHealth>());
        Assert.IsTrue(boss.CompareTag("Enemy"));
        Assert.AreEqual(1450f,boss.config.maxHP,.01f);
        Assert.AreEqual(135f,boss.config.maxStructure,.01f);
        Assert.AreEqual(2.4f,boss.config.breakDuration,.01f);
        Assert.AreEqual(1.65f,boss.config.vulnerability,.01f);
        Assert.AreEqual(1.22f,boss.config.phaseTwoSpeed,.01f);
        Assert.AreEqual(7f,boss.config.structureRegen,.01f);
        Assert.AreEqual(3.2f,boss.config.regenDelay,.01f);
        Assert.AreEqual(12f,boss.config.grabCooldown,.01f);
        Assert.AreEqual(boss.config.maxHP,boss.HP);
    }
    [TearDown] public void RestoreClock()=>Time.timeScale=1;

    void BringBossClose()
    {
        var cc=boss.GetComponent<CharacterController>();
        cc.enabled=false;
        Vector3 direction=Quaternion.AngleAxis(26,Vector3.up)*player.transform.forward;
        var pos=player.transform.position+direction*1.55f;
        boss.transform.position=new Vector3(pos.x,.02f,pos.z);
        boss.transform.rotation=Quaternion.LookRotation(-direction);
        cc.enabled=true;
    }
    static IEnumerator Until(Func<bool> condition,float timeout=5)
    {
        float deadline=Time.realtimeSinceStartup+timeout;
        while(!condition() && Time.realtimeSinceStartup<deadline) yield return null;
        Assert.IsTrue(condition(),"Timed out waiting for encounter state.");
    }
    [UnityTest]
    public IEnumerator PlayerComboDamagesPostureAndTrail()
    {
        float maxHp=boss.config.maxHP;
        BringBossClose();
        player.TriggerLightAttack();
        yield return Until(()=>boss.HP<maxHp);
        Assert.AreEqual(maxHp-28f,boss.HP,.01f);
        Assert.AreEqual(10,boss.Structure);
        yield return null;
        Assert.Greater(hud.trail.fillAmount,hud.hp.fillAmount);
        yield return new WaitForSeconds(.4f);
        Assert.AreEqual(hud.hp.fillAmount,hud.trail.fillAmount,.001);
    }
    [UnityTest]
    public IEnumerator ParryBreakAndAvoidCounter()
    {
        float maxHp=boss.config.maxHP;
        BringBossClose();
        yield return Until(()=>boss.State==LavaBossController.Mode.Windup);
        player.SetTestInputs(Vector2.zero,false,true);
        player.ReceiveEnemyAttack(boss.transform,5,boss,AttackHeight.HighMid,16);
        Assert.AreEqual(28,boss.Structure); Assert.AreEqual(100,health.HP);
        Assert.AreEqual(LavaBossController.Mode.Recovery,boss.State);
        player.TriggerAvoid(AvoidDirection.Down);
        player.ReceiveEnemyAttack(boss.transform,5,boss,AttackHeight.HighMid,16);
        Assert.IsTrue(player.HasAvoidCounterWindow);
        boss.TakeCombatHit(Vector3.forward,5,28,10,false,player.HasAvoidCounterWindow);
        float afterAvoidHp=maxHp-35f;
        Assert.AreEqual(afterAvoidHp,boss.HP,.01f); Assert.AreEqual(40.5f,boss.Structure);
        boss.TakeCombatHit(Vector3.forward,5,0,boss.config.maxStructure-boss.Structure+5f,true,false);
        Assert.AreEqual(LavaBossController.Mode.Staggered,boss.State);
        boss.TakeHit(Vector3.forward,5);
        Assert.AreEqual(afterAvoidHp-28f*boss.config.vulnerability,boss.HP,.01);
    }
    [UnityTest]
    public IEnumerator TwoPhasesEruptionAndVictory()
    {
        float halfHp=boss.config.maxHP*.5f;
        BringBossClose();
        yield return Capture("Phase1");
        int phases=0;
        boss.Banner+=key=>{if(key=="bossPhase") phases++;};
        boss.TakeCombatHit(Vector3.forward,0,halfHp,0,true,false);
        Assert.IsTrue(boss.PhaseTwo);
        boss.TakeHit(Vector3.forward,2); Assert.AreEqual(halfHp,boss.HP,.01f);
        yield return Until(()=>boss.State==LavaBossController.Mode.Windup && boss.CurrentMove==LavaBossController.Move.Eruption);
        yield return new WaitForSeconds(.45f);
        yield return Capture("Phase2-Telegraph");
        player.SetTestInputs(Vector2.zero,false,true);
        yield return Until(()=>boss.State==LavaBossController.Mode.Recovery);
        Assert.AreEqual(66,health.HP);
        boss.TakeCombatHit(Vector3.forward,0,halfHp+1f,0,true,false);
        Assert.AreEqual(1,phases); Assert.IsTrue(outcome.Visible);
        Assert.AreEqual(LocalizationService.Get("bossWin"),outcome.title.text);
        yield return Capture("Victory");
    }
    [UnityTest]
    public IEnumerator DodgeEruptionAndDefeat()
    {
        player.TriggerDodge(); Assert.IsTrue(player.IsInvulnerable);
        player.ReceiveUnblockableAoE(boss.transform.position,34,10);
        Assert.AreEqual(100,health.HP); Assert.AreEqual("EVADE!",player.LastDefenseEvent);
        yield return Until(()=>!player.IsInvulnerable);
        player.ReceiveUnblockableAoE(boss.transform.position,100,10);
        Assert.IsTrue(health.IsDead && outcome.Visible);
        Assert.AreEqual(LocalizationService.Get("bossLoss"),outcome.title.text);
        yield return Capture("Defeat");
    }
    [UnityTest]
    public IEnumerator StylizedEffectsFollowCombatEvents()
    {
        // Keep synchronous PNG readback from consuming an entire short-lived impact on the next frame.
        float previousStep = Time.captureDeltaTime;
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-vfxCaptures") >= 0)
            Time.captureDeltaTime = 1f / 60f;
        try { yield return ObserveCombatEffects(); }
        finally { Time.captureDeltaTime = previousStep; }
    }

    IEnumerator ObserveCombatEffects()
    {
        foreach (var prefab in new[]{boss.slamEffect,boss.swingEffect,boss.auraEffect,boss.hitEffect,player.parryEffect})
        {
            Assert.IsNotNull(prefab);
            foreach(var renderer in prefab.GetComponentsInChildren<ParticleSystemRenderer>())
            {
                Assert.IsTrue(renderer.sharedMaterial.shader.isSupported, renderer.name);
                string shaderName = renderer.sharedMaterial.shader.name;
                Assert.IsTrue(shaderName.StartsWith("Zenith/VFX/") || shaderName.StartsWith("Universal Render Pipeline/Particles/"), renderer.name);
            }
        }
        Assert.AreSame(player.hitEffect,boss.hitEffect);
        BringBossClose();
        yield return Until(()=>boss.State==LavaBossController.Mode.Windup);
        yield return Capture("Phase1_Combat",true);
        player.SetTestInputs(Vector2.zero,false,true);
        player.ReceiveEnemyAttack(boss.transform,5,boss,AttackHeight.HighMid,16);
        var parry = GameObject.Find("VFX_Combat_ParryBurst(Clone)");
        Assert.IsNotNull(parry);
        var flare = parry.transform.Find("Cross flare").GetComponent<ParticleSystem>();
        yield return Until(() => flare && flare.particleCount > 0);
        yield return new WaitForSeconds(.065f);
        yield return Capture("Parry_Or_Hit_Burst",true);
        boss.TakeCombatHit(Vector3.forward,0,boss.config.maxHP*.5f,0,true,false);
        Assert.IsNotNull(boss.transform.Find("VFX_Boss_Phase2Aura(Clone)"));
        Assert.IsNotNull(GameObject.Find("VFX_Combat_HitImpact(Clone)"));
        yield return Until(() => boss.State == LavaBossController.Mode.Recovery, 20);
        yield return new WaitForSeconds(.55f);
        yield return Capture("Phase2_Aura",true);
        yield return Until(()=>GameObject.Find("VFX_Boss_LavaSlam(Clone)")!=null,7);
        yield return new WaitForSeconds(.24f);
        yield return Capture("Boss_LavaSlam_Impact",true);
    }

    IEnumerator Capture(string name,bool vfx=false)
    {
        if(Array.IndexOf(Environment.GetCommandLineArgs(),vfx?"-vfxCaptures":"-bossCaptures")<0) yield break;
        if(outcome && outcome.Visible)
        {
            float deadline=Time.realtimeSinceStartup+2.0f;
            while((!outcome.panel.gameObject.activeInHierarchy || outcome.panel.alpha<0.99f) && Time.realtimeSinceStartup<deadline)
                yield return null;
        }
        else if(!vfx) yield return new WaitForSecondsRealtime(.37f);
        var canvas=hud.GetComponent<Canvas>();
        var camera=Camera.main;
        var target=RenderTexture.GetTemporary(1280,720,24);
        var old=RenderTexture.active;
        var pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture=target;
            canvas.renderMode=RenderMode.ScreenSpaceCamera; canvas.worldCamera=camera; canvas.planeDistance=camera.nearClipPlane+.1f;
            Canvas.ForceUpdateCanvases(); camera.Render(); RenderTexture.active=target;
            pixels.ReadPixels(new Rect(0,0,1280,720),0,0); pixels.Apply();
            string folder=vfx?"Logs/VFX-Captures":"Logs/Boss-Captures";
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder,name+".png"),pixels.EncodeToPNG());
            if (vfx && name == "Boss_LavaSlam_Impact") CheckBloom(camera, target, pixels);
        }
        finally
        {
            canvas.renderMode=RenderMode.ScreenSpaceOverlay; camera.targetTexture=null; RenderTexture.active=old;
            RenderTexture.ReleaseTemporary(target); Object.Destroy(pixels);
        }
    }

    // Compare two renders of the same impact frame. Only the runtime volume instance changes.
    static void CheckBloom(Camera camera, RenderTexture target, Texture2D pixels)
    {
        var arenaVolume = GameObject.Find("LavaArena PostProcess Volume");
        Assert.IsNotNull(arenaVolume);
        var volume = arenaVolume.GetComponent<Volume>();
        Assert.IsTrue(volume.profile.TryGet(out Bloom bloom) && bloom.active && bloom.IsActive());
        var withBloom = pixels.GetPixels32();
        try
        {
            bloom.active = false;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, pixels.width, pixels.height), 0, 0);
            var withoutBloom = pixels.GetPixels32();
            int brighterPixels = 0;
            for (int i = 0; i < withBloom.Length; i++)
            {
                var a = withBloom[i];
                var b = withoutBloom[i];
                if (a.r + a.g + a.b > b.r + b.g + b.b + 6) brighterPixels++;
            }
            Debug.Log($"Slam capture: Bloom brightened {brighterPixels} pixels.");
            Assert.Greater(brighterPixels, 32, "Bloom must contribute to the captured arena frame.");
        }
        finally { bloom.active = true; }
    }
}
