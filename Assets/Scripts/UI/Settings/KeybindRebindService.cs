using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public static class KeybindRebindService
{
    static InputActionRebindingExtensions.RebindingOperation pending;
    public static bool Listening => pending != null;
    public static int EndFrame { get; private set; } = -1;
    public static InputActionAsset Actions => InputSystem.actions;

    public static IEnumerable<(InputAction action, int index)> Bindings()
    {
        if (Actions == null) yield break;
        var map = Actions.FindActionMap("Player", false);
        if (map == null) yield break;
        foreach (var action in map.actions)
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var b = action.bindings[i];
                if (!b.isComposite && (b.path.StartsWith("<Keyboard>/") ||
                    b.path.StartsWith("<Mouse>/") && b.path != "<Mouse>/delta" && b.path != "<Mouse>/position"))
                    yield return (action, i);
            }
    }

    public static void Begin(InputAction action, int index, Action<bool> finished)
    {
        Cancel();
        bool enabled = action.enabled;
        action.Disable();
        void Finish(bool accepted)
        {
            pending.Dispose();
            pending = null;
            EndFrame = Time.frameCount;
            if (enabled) action.Enable();
            if (accepted)
            {
                GameSettingsService.Data.inputRebindsJson = Actions.SaveBindingOverridesAsJson();
                SyncPlayers();
                GameSettingsService.Save();
                UIAudioHooks.Play(UISound.RebindComplete);
            }
            finished?.Invoke(accepted);
        }
        pending = action.PerformInteractiveRebinding(index)
            .WithControlsHavingToMatchPath("<Keyboard>/*")
            .WithControlsHavingToMatchPath("<Mouse>/*")
            .WithControlsExcluding("<Mouse>/position")
            .WithControlsExcluding("<Mouse>/delta")
            .WithControlsExcluding("<Mouse>/scroll")
            .WithControlsExcluding("<Keyboard>/anyKey")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnCancel(_ => Finish(false)).OnComplete(_ => Finish(true));
        pending.Start();
        UIAudioHooks.Play(UISound.RebindStart);
    }

    public static string GetDisplayLabel(string actionName, string fallback = "")
    {
        var action = Actions?.FindAction("Player/" + actionName, false);
        if (action == null) return fallback;
        for (int i = 0; i < action.bindings.Count; i++)
        {
            var b = action.bindings[i];
            if (!b.isComposite && (b.path.StartsWith("<Keyboard>/") ||
                (b.path.StartsWith("<Mouse>/") && b.path != "<Mouse>/delta" && b.path != "<Mouse>/position")))
            {
                string display = action.GetBindingDisplayString(i);
                return string.IsNullOrEmpty(display) ? fallback : display;
            }
        }
        return fallback;
    }

    public static void Cancel() => pending?.Cancel();
    public static void Reset()
    {
        Cancel();
        GameSettingsService.Data.inputRebindsJson = "";
        Restore();
        GameSettingsService.Save();
    }

    public static void Restore()
    {
        if (Actions == null) return;
        ApplyTo(Actions);
        SyncPlayers();
    }

    public static void ApplyTo(InputActionAsset asset)
    {
        if (asset == null) return;
        asset.RemoveAllBindingOverrides();
        var json = GameSettingsService.Data.inputRebindsJson;
        if (!string.IsNullOrWhiteSpace(json))
        {
            try { asset.LoadBindingOverridesFromJson(json); }
            catch (ArgumentException e) { Debug.LogWarning(e.Message); }
        }
    }

    static void SyncPlayers()
    {
        foreach (var player in PlayerInput.all)
            if (player.actions != Actions) ApplyTo(player.actions);
    }
}
