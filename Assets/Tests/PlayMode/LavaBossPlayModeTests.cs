using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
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
        hud=Object.FindAnyObjectByType<BossHUDController>();
        boss=hud.boss; player=hud.player; health=hud.health;
        outcome=Object.FindAnyObjectByType<BossOutcomeOverlay>();
        Assert.IsTrue(boss.animator.isHuman && boss.animator.avatar.isValid);
        Assert.AreSame(health,player.GetComponent<PlayerHealth>());
        Assert.IsTrue(boss.CompareTag("Enemy"));
        Assert.AreEqual(1000,boss.HP);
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
        BringBossClose();
        player.TriggerLightAttack();
        yield return Until(()=>boss.HP<1000);
        Assert.AreEqual(972,boss.HP);
        Assert.AreEqual(10,boss.Structure);
        yield return null;
        Assert.Greater(hud.trail.fillAmount,hud.hp.fillAmount);
        yield return new WaitForSeconds(.4f);
        Assert.AreEqual(hud.hp.fillAmount,hud.trail.fillAmount,.001);
    }
    [UnityTest]
    public IEnumerator ParryBreakAndAvoidCounter()
    {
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
        Assert.AreEqual(965,boss.HP); Assert.AreEqual(40.5f,boss.Structure);
        boss.TakeCombatHit(Vector3.forward,5,0,65,true,false);
        Assert.AreEqual(LavaBossController.Mode.Staggered,boss.State);
        boss.TakeHit(Vector3.forward,5);
        Assert.AreEqual(965-28*1.8f,boss.HP,.01);
    }
    [UnityTest]
    public IEnumerator TwoPhasesEruptionAndVictory()
    {
        BringBossClose();
        yield return Capture("Phase1");
        int phases=0;
        boss.Banner+=key=>{if(key=="bossPhase") phases++;};
        boss.TakeCombatHit(Vector3.forward,0,500,0,true,false);
        Assert.IsTrue(boss.PhaseTwo);
        boss.TakeHit(Vector3.forward,2); Assert.AreEqual(500,boss.HP);
        yield return Until(()=>boss.State==LavaBossController.Mode.Windup && boss.CurrentMove==LavaBossController.Move.Eruption);
        yield return new WaitForSeconds(.45f);
        yield return Capture("Phase2-Telegraph");
        player.SetTestInputs(Vector2.zero,false,true);
        yield return Until(()=>boss.State==LavaBossController.Mode.Recovery);
        Assert.AreEqual(66,health.HP);
        boss.TakeCombatHit(Vector3.forward,0,501,0,true,false);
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
    IEnumerator Capture(string name)
    {
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-bossCaptures")<0) yield break;
        if(outcome && outcome.Visible)
        {
            float deadline=Time.realtimeSinceStartup+2.0f;
            while((!outcome.panel.gameObject.activeInHierarchy || outcome.panel.alpha<0.99f) && Time.realtimeSinceStartup<deadline)
                yield return null;
        }
        else yield return new WaitForSecondsRealtime(.37f);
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
            Directory.CreateDirectory("Logs/Boss-Captures");
            File.WriteAllBytes("Logs/Boss-Captures/"+name+".png",pixels.EncodeToPNG());
        }
        finally
        {
            canvas.renderMode=RenderMode.ScreenSpaceOverlay; camera.targetTexture=null; RenderTexture.active=old;
            RenderTexture.ReleaseTemporary(target); Object.Destroy(pixels);
        }
    }
}
