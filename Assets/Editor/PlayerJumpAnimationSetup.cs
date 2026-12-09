using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Idempotently wires the Kevin Iglesias Humanoid Jump animations (Jump_Begin, Jump_Fall, Jump_Land)
/// into Layer 0 of Assets/Animators/PlayerAnimator.controller.
/// </summary>
public static class PlayerJumpAnimationSetup
{
    private const string ControllerPath = "Assets/Animators/PlayerAnimator.controller";
    private const string JumpBeginPath = "Assets/Kevin Iglesias/Human Animations/Animations/Male/Movement/Jump/HumanM@Jump01 - Begin.fbx";
    private const string JumpFallPath = "Assets/Kevin Iglesias/Human Animations/Animations/Male/Movement/Jump/HumanM@Fall01.fbx";
    private const string JumpLandPath = "Assets/Kevin Iglesias/Human Animations/Animations/Male/Movement/Jump/HumanM@Jump01 - Land.fbx";

    [MenuItem("Zenith/Setup/Wire Player Jump Animations")]
    public static void WireJumpAnimations()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath)
            ?? throw new FileNotFoundException("Missing PlayerAnimator.controller at " + ControllerPath);

        AnimationClip beginClip = LoadClip(JumpBeginPath);
        AnimationClip fallClip = LoadClip(JumpFallPath);
        AnimationClip landClip = LoadClip(JumpLandPath);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState locomotionState = FindState(sm, "Locomotion")
            ?? throw new System.InvalidOperationException("Locomotion state missing in PlayerAnimator.controller");

        AnimatorState beginState = GetOrCreateState(sm, "Jump_Begin", new Vector3(460f, 120f, 0f));
        AnimatorState fallState = GetOrCreateState(sm, "Jump_Fall", new Vector3(460f, 200f, 0f));
        AnimatorState landState = GetOrCreateState(sm, "Jump_Land", new Vector3(460f, 280f, 0f));

        beginState.motion = beginClip;
        fallState.motion = fallClip;
        landState.motion = landClip;

        // Clear transitions on jump states before adding deterministic ones
        ClearTransitions(beginState);
        ClearTransitions(fallState);
        ClearTransitions(landState);

        // Jump_Begin -> Jump_Fall automatically near peak of takeoff
        AnimatorStateTransition toFall = beginState.AddTransition(fallState);
        toFall.hasExitTime = true;
        toFall.exitTime = 0.72f;
        toFall.hasFixedDuration = true;
        toFall.duration = 0.12f;

        // Jump_Fall loops while airborne; PlayerController crossfades on landing

        // Jump_Land -> Locomotion smoothly
        AnimatorStateTransition toLoco = landState.AddTransition(locomotionState);
        toLoco.hasExitTime = true;
        toLoco.exitTime = 0.72f;
        toLoco.hasFixedDuration = true;
        toLoco.duration = 0.12f;

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("[PlayerJumpAnimationSetup] Wired Jump_Begin, Jump_Fall, Jump_Land into PlayerAnimator.controller.");
    }

    private static AnimationClip LoadClip(string fbxPath)
    {
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (clip == null) throw new FileNotFoundException("No AnimationClip found in " + fbxPath);
        return clip;
    }

    private static AnimatorState FindState(AnimatorStateMachine sm, string name)
    {
        return sm.states.FirstOrDefault(s => s.state.name == name).state;
    }

    private static AnimatorState GetOrCreateState(AnimatorStateMachine sm, string name, Vector3 pos)
    {
        AnimatorState existing = FindState(sm, name);
        if (existing != null) return existing;
        return sm.AddState(name, pos);
    }

    private static void ClearTransitions(AnimatorState state)
    {
        foreach (AnimatorStateTransition tr in state.transitions.ToArray())
        {
            state.RemoveTransition(tr);
        }
    }
}
