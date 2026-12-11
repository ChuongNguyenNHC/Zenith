using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Builds a tuned Humanoid copy of UAL1_Standard's Armature|Sprint_Loop
/// (Assets/Animators/Custom/UAL1_Sprint_Tuned.anim) with stronger, higher forward arm drive
/// and wires it cleanly into the Sprint slot of PlayerAnimator.controller's Locomotion BlendTree.
/// </summary>
public static class PlayerUalSprintTuner
{
    private const string ControllerPath = "Assets/Animators/PlayerAnimator.controller";
    private const string UalFbxPath = "Assets/Animators/Unity/UAL1_Standard.fbx";
    private const string SourceClipName = "Armature|Sprint_Loop";
    private const string OutputClipPath = "Assets/Animators/Custom/UAL1_Sprint_Tuned.anim";

    [MenuItem("Zenith/Setup/Build & Wire Tuned UAL1 Sprint")]
    public static void BuildAndWireTunedSprint()
    {
        EnsureFolder("Assets/Animators/Custom");

        AnimationClip src = AssetDatabase.LoadAllAssetsAtPath(UalFbxPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => c.name == SourceClipName)
            ?? throw new FileNotFoundException($"Could not find '{SourceClipName}' in {UalFbxPath}");

        AnimationClip tuned = Object.Instantiate(src);
        tuned.name = "UAL1_Sprint_Tuned";

        TuneArmSide(tuned, "Left", armFbCenter: 0.120f, shFbShift: -0.35f);
        TuneArmSide(tuned, "Right", armFbCenter: 0.116f, shFbShift: -0.35f);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(tuned);
        settings.loopTime = true;
        settings.loopBlend = true;
        settings.loopBlendOrientation = true;
        settings.loopBlendPositionY = true;
        settings.loopBlendPositionXZ = true;
        settings.keepOriginalOrientation = true;
        settings.orientationOffsetY = 180f;
        settings.keepOriginalPositionY = false;
        settings.heightFromFeet = true;
        settings.keepOriginalPositionXZ = false;
        AnimationUtility.SetAnimationClipSettings(tuned, settings);

        AnimationClip saved = SaveOrUpdateClip(tuned, OutputClipPath);

        AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath)
            ?? throw new FileNotFoundException("Missing PlayerAnimator.controller at " + ControllerPath);

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState loco = sm.states.FirstOrDefault(s => s.state.name == "Locomotion").state
            ?? throw new System.InvalidOperationException("Locomotion state missing in PlayerAnimator.controller");

        if (loco.motion is BlendTree tree)
        {
            ChildMotion[] children = tree.children;
            bool replaced = false;
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i].motion != null &&
                    (children[i].motion.name == SourceClipName || children[i].motion.name == "UAL1_Sprint_Tuned" || i == children.Length - 1))
                {
                    children[i].motion = saved;
                    replaced = true;
                    break;
                }
            }
            if (replaced)
            {
                tree.children = children;
                EditorUtility.SetDirty(tree);
            }
        }

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[PlayerUalSprintTuner] Built UAL1_Sprint_Tuned.anim with stronger forward arm drive and wired into PlayerAnimator.controller.");
    }

    private static void TuneArmSide(AnimationClip clip, string side, float armFbCenter, float shFbShift)
    {
        AnimationCurve origArmFB = GetCurve(clip, $"{side} Arm Front-Back");
        if (origArmFB == null) return;

        // 1. Amplify Arm Front-Back (~3x stronger pump, shifted forward so forward drive reaches high/strong)
        RemapCurve(clip, $"{side} Arm Front-Back", (v, t) =>
        {
            float centered = v - armFbCenter;
            return Mathf.Clamp(centered * 3.0f - 0.10f, -0.75f, 0.55f);
        });

        // 2. Lift Arm Down-Up during the forward swing phase so the forward fist punches higher toward chest/chin
        RemapCurve(clip, $"{side} Arm Down-Up", (v, t) =>
        {
            float fb = origArmFB.Evaluate(t);
            float forwardPhase = Mathf.Clamp01(Mathf.InverseLerp(armFbCenter + 0.04f, armFbCenter - 0.12f, fb));
            float backPhase = Mathf.Clamp01(Mathf.InverseLerp(armFbCenter, armFbCenter + 0.13f, fb));
            float lifted = v + 0.24f * forwardPhase - 0.08f * backPhase;
            return Mathf.Clamp(lifted, -0.60f, 0.18f);
        });

        // 3. Dynamic elbow pump: tighter crisp bend as arm drives forward-up, slightly more open on backswing
        RemapCurve(clip, $"{side} Forearm Stretch", (v, t) =>
        {
            float fb = origArmFB.Evaluate(t);
            float forwardPhase = Mathf.Clamp01(Mathf.InverseLerp(armFbCenter + 0.02f, armFbCenter - 0.12f, fb));
            float backPhase = Mathf.Clamp01(Mathf.InverseLerp(armFbCenter, armFbCenter + 0.13f, fb));
            return Mathf.Clamp(v - 0.14f * forwardPhase + 0.16f * backPhase, -0.40f, 0.30f);
        });

        // 4. Bring Shoulder Front-Back slightly more forward and dynamic with the arm drive
        RemapCurve(clip, $"{side} Shoulder Front-Back", (v, t) =>
        {
            float fb = origArmFB.Evaluate(t);
            float forwardPhase = Mathf.Clamp01(Mathf.InverseLerp(armFbCenter + 0.04f, armFbCenter - 0.12f, fb));
            return v + shFbShift - 0.22f * forwardPhase;
        });
    }

    private static AnimationCurve GetCurve(AnimationClip clip, string prop)
    {
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
        {
            if (b.type == typeof(Animator) && string.IsNullOrEmpty(b.path) && b.propertyName == prop)
            {
                return AnimationUtility.GetEditorCurve(clip, b);
            }
        }
        return null;
    }

    private static void RemapCurve(AnimationClip clip, string prop, System.Func<float, float, float> fn)
    {
        AnimationCurve c = GetCurve(clip, prop);
        if (c == null) return;
        Keyframe[] keys = c.keys;
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i].value = fn(keys[i].value, keys[i].time);
        }
        AnimationCurve nc = new AnimationCurve(keys);
        for (int i = 0; i < nc.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(nc, i, AnimationUtility.TangentMode.Auto);
            AnimationUtility.SetKeyRightTangentMode(nc, i, AnimationUtility.TangentMode.Auto);
        }
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), prop), nc);
    }

    private static AnimationClip SaveOrUpdateClip(AnimationClip generated, string assetPath)
    {
        AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
        if (existing != null)
        {
            EditorUtility.CopySerialized(generated, existing);
            existing.name = Path.GetFileNameWithoutExtension(assetPath);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(generated);
            return existing;
        }
        AssetDatabase.CreateAsset(generated, assetPath);
        return generated;
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;
        string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
        string name = Path.GetFileName(folderPath);
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }
}
