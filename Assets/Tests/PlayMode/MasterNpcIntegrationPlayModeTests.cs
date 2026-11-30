using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class MasterNpcIntegrationPlayModeTests
{
    static IEnumerator Load(string scene)
    {
        Time.timeScale = 1;
        yield return SceneManager.LoadSceneAsync(scene);
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator ReleaseModals()
    {
        foreach (var upgrade in Object.FindObjectsByType<AccessoryUpgradeUI>(FindObjectsInactive.Include)) upgrade.Close();
        foreach (var dialogue in Object.FindObjectsByType<MasterNpcDialogueUI>(FindObjectsInactive.Include)) dialogue.CloseDialogue();
        if (PauseMenuController.IsPaused) PauseMenuController.Instance.Resume();
        Time.timeScale = 1;
        yield return null;
    }

    [UnityTest]
    public IEnumerator TrainingKeepsSuFuDialogueUpgradeAssetsAndPlayerCombatAudio()
    {
        yield return Load("ZenithUnity");
        var npcs = Object.FindObjectsByType<MasterNpcInteractable>(FindObjectsInactive.Include);
        Assert.AreEqual(1, npcs.Length, "Training must retain the teammate's Master NPC.");
        var npc = npcs[0];
        Assert.AreEqual("RiggedSuFu", npc.name);
        var dialogue = npc.GetComponent<MasterNpcDialogueUI>();
        var upgrade = npc.GetComponent<AccessoryUpgradeUI>();
        Assert.IsNotNull(dialogue);
        Assert.IsNotNull(upgrade);
        var animator = npc.GetComponent<Animator>();
        Assert.IsTrue(animator && animator.runtimeAnimatorController, "SuFu's animation controller must remain assigned.");
        foreach (string name in new[] { "SuFuNameplateCanvas", "SuFuInteractPromptCanvas", "SuFuDialogueCanvas", "SuFuAccessoryUpgradeCanvas" })
            Assert.IsTrue(npc.transform.Find(name), "NPC-owned UI missing: " + name);

        var player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player);
        var audio = player.GetComponent<CombatAudioController>();
        Assert.IsTrue(audio && audio.bank, "Audio setup must retain the training player combat bank.");

        dialogue.OpenDialogue();
        Assert.IsTrue(MasterNpcDialogueUI.IsOpen);
        upgrade.Open();
        Assert.IsTrue(AccessoryUpgradeUI.IsOpen && MasterNpcDialogueUI.IsOpen);
        Assert.Greater(upgrade.Accessories.Count, 0);
        Assert.IsTrue(upgrade.Accessories.All(item => item.icon || item.artwork), "Upgrade relic artwork must remain wired.");
        upgrade.Close();
        Assert.IsFalse(AccessoryUpgradeUI.IsOpen);
        Assert.IsTrue(MasterNpcDialogueUI.IsOpen, "Closing upgrade returns to SuFu dialogue.");
        dialogue.CloseDialogue();
        Assert.IsFalse(MasterNpcDialogueUI.IsOpen);
        Assert.AreEqual(1, Time.timeScale);
        yield return null;
    }

    [UnityTest]
    public IEnumerator DialogueBlocksMovementCameraAndEscapePauseUntilClosed()
    {
        yield return Load("ZenithUnity");
        var dialogue = Object.FindAnyObjectByType<MasterNpcDialogueUI>();
        var player = Object.FindAnyObjectByType<PlayerController>();
        var camera = Object.FindAnyObjectByType<ThirdPersonCamera>();
        Assert.IsNotNull(dialogue);
        Assert.IsNotNull(player);
        Assert.IsNotNull(camera);
        Assert.IsNotNull(PauseMenuController.Instance);

        player.SetTestInputs(Vector2.zero, false, false);
        dialogue.OpenDialogue();
        Vector3 position = player.transform.position;
        Vector3 cameraPosition = camera.transform.position;
        Quaternion cameraRotation = camera.transform.rotation;
        player.SetTestInputs(Vector2.up, true, false);
        yield return new WaitForSecondsRealtime(.12f);
        Assert.Less(Vector3.ProjectOnPlane(player.transform.position - position, Vector3.up).magnitude, .03f,
            "NPC dialogue must block normal player locomotion input.");
        Assert.Less(Vector3.Distance(cameraPosition, camera.transform.position), .001f);
        Assert.Less(Quaternion.Angle(cameraRotation, camera.transform.rotation), .1f);

        var keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            InputSystem.Update();
            yield return null;
            Assert.IsFalse(PauseMenuController.IsPaused, "Escape belongs to NPC dialogue while it is open.");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
            yield return null;
            Assert.IsFalse(PauseMenuController.IsPaused);
            Assert.AreEqual(1, Time.timeScale);
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            player.SetTestInputs(Vector2.zero, false, false);
            dialogue.CloseDialogue();
        }
    }

    [UnityTest]
    public IEnumerator BossArenaContainsNoMasterNpcOrUpgradeUiIncludingInactiveObjects()
    {
        yield return Load("LavaBossArena");
        Object.FindAnyObjectByType<BossCinematicDirector>()?.BypassForCombatTests();
        Assert.AreEqual(0, Object.FindObjectsByType<MasterNpcInteractable>(FindObjectsInactive.Include).Length);
        Assert.AreEqual(0, Object.FindObjectsByType<MasterNpcDialogueUI>(FindObjectsInactive.Include).Length);
        Assert.AreEqual(0, Object.FindObjectsByType<AccessoryUpgradeUI>(FindObjectsInactive.Include).Length);
        Assert.IsFalse(MasterNpcDialogueUI.IsOpen || AccessoryUpgradeUI.IsOpen);
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                Assert.IsFalse(child.name == "SuFu" || child.name == "RiggedSuFu" || child.name.StartsWith("SuFu"),
                    "The arena copy must exclude SuFu and all NPC-owned canvases: " + child.name);
        Assert.IsNotNull(Object.FindAnyObjectByType<PlayerController>());
        Assert.IsNotNull(Object.FindAnyObjectByType<LavaBossController>());
        Assert.IsNotNull(Object.FindAnyObjectByType<BossHUDController>());
    }
}
