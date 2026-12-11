using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Builds a Sifu-style athletic martial-arts run clip (Assets/Animators/Custom/Zenith_Run_Sifu.anim)
/// from HumanM@Run01_Forward (phase-locked at 0.000 with Zenith_Walk_Flow) and wires it cleanly into
/// the Locomotion BlendTree of Assets/Animators/PlayerAnimator.controller.
/// </summary>
public static class PlayerSifuRunSetup
{
    private const string ControllerPath = "Assets/Animators/PlayerAnimator.controller";
    private const string CustomAnimDir = "Assets/Animators/Custom";
    private const string OutputClipPath = "Assets/Animators/Custom/Zenith_Run_Sifu.anim";

    private const string FightIdlePath = "Assets/Animators/Brawler Animations Sample/Animations/Fight_Idle.fbx";
    private const string WalkFlowPath = "Assets/Animators/Custom/Zenith_Walk_Flow.anim";
    private const string RunForwardPath = "Assets/Kevin Iglesias/Human Animations/Animations/Male/Movement/Run/HumanM@Run01_Forward.fbx";
    private const string HandsClosedPath = "Assets/Kevin Iglesias/Human Animations/Animations/Masked Poses/Human@HandsClosed01.fbx";
    private const string PreviewRigPath = "Assets/Characters/NewMC_Rigged.fbx";
    private const string FallbackRigPath = "Assets/Characters/RiggedNinja.fbx";

    private const float FootSoleOffset = 0.105f;

    [MenuItem("Zenith/Setup/Wire Sifu Run Animation")]
    public static void BuildAndWireSifuRun()
    {
        EnsureFolder(CustomAnimDir);

        AnimationClip fightIdle = LoadClip(FightIdlePath);
        AnimationClip walkFlow = LoadClip(WalkFlowPath);
        AnimationClip runSource = LoadClip(RunForwardPath);
        AnimationClip handsClosed = LoadClip(HandsClosedPath);

        AnimationClip generated = BuildSifuRunClip(runSource, handsClosed);
        AnimationClip savedClip = SaveOrUpdateClipAsset(generated, OutputClipPath);

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath)
            ?? throw new FileNotFoundException("Missing PlayerAnimator.controller at " + ControllerPath);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState locoState = sm.states.FirstOrDefault(s => s.state.name == "Locomotion").state
            ?? throw new System.InvalidOperationException("Locomotion state missing in PlayerAnimator.controller");

        BlendTree tree = locoState.motion as BlendTree;
        if (tree == null)
        {
            tree = new BlendTree { name = "LocomotionBlendTree" };
            AssetDatabase.AddObjectToAsset(tree, controller);
            locoState.motion = tree;
        }

        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Speed";
        tree.blendParameterY = "Blend";
        tree.useAutomaticThresholds = false;
        tree.children = new[]
        {
            new ChildMotion { motion = fightIdle, threshold = 0.0f, timeScale = 1.0f },
            new ChildMotion { motion = walkFlow, threshold = 1.0f, timeScale = 0.78f },
            new ChildMotion { motion = savedClip, threshold = 1.68f, timeScale = 1.08f },
        };

        EditorUtility.SetDirty(tree);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[PlayerSifuRunSetup] Built Zenith_Run_Sifu.anim and wired Locomotion BlendTree (0.0 Fight_Idle -> 1.0 Zenith_Walk_Flow -> 1.8 Zenith_Run_Sifu).");
    }

    private static AnimationClip BuildSifuRunClip(AnimationClip runSource, AnimationClip handsClosed)
    {
        AnimationClip clip = Object.Instantiate(runSource);
        clip.name = "Zenith_Run_Sifu";

        // Strip foreign non-Humanoid transform curves (e.g. B-spineProxy, B-handProp)
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
        {
            if (b.type != typeof(Animator) || !string.IsNullOrEmpty(b.path))
            {
                AnimationUtility.SetEditorCurve(clip, b, null);
            }
        }

        // 1. Pelvis pitch: upright athletic ~8° forward lean (instead of ~20.6° hunched sprint)
        {
            AnimationCurve cx = GetCurve(clip, "RootQ.x");
            AnimationCurve cy = GetCurve(clip, "RootQ.y");
            AnimationCurve cz = GetCurve(clip, "RootQ.z");
            AnimationCurve cw = GetCurve(clip, "RootQ.w");
            if (cx != null && cy != null && cz != null && cw != null)
            {
                Keyframe[] kx = cx.keys;
                Keyframe[] ky = cy.keys;
                Keyframe[] kz = cz.keys;
                Keyframe[] kw = cw.keys;
                for (int i = 0; i < kx.Length; i++)
                {
                    float t = kx[i].time;
                    Quaternion q = new Quaternion(cx.Evaluate(t), cy.Evaluate(t), cz.Evaluate(t), cw.Evaluate(t));
                    Vector3 euler = q.eulerAngles;
                    float px = euler.x > 180f ? euler.x - 360f : euler.x;
                    float py = euler.y > 180f ? euler.y - 360f : euler.y;
                    float pz = euler.z > 180f ? euler.z - 360f : euler.z;

                    px = 8.0f + (px - 20.6f) * 0.42f;
                    Quaternion nq = Quaternion.Euler(px, py, pz);
                    if (nq.w < 0f) nq = new Quaternion(-nq.x, -nq.y, -nq.z, -nq.w);
                    kx[i].value = nq.x;
                    ky[i].value = nq.y;
                    kz[i].value = nq.z;
                    kw[i].value = nq.w;
                }
                SetCurve(clip, "RootQ.x", MakeAutoCurve(kx));
                SetCurve(clip, "RootQ.y", MakeAutoCurve(ky));
                SetCurve(clip, "RootQ.z", MakeAutoCurve(kz));
                SetCurve(clip, "RootQ.w", MakeAutoCurve(kw));
            }
        }

        // 2. Upright athletic Sifu torso & level eyes-forward head
        RemapCurve(clip, "Spine Front-Back", (v, _) => Mathf.Clamp((v + 0.373f) * 0.45f - 0.05f, -1f, 1f));
        RemapCurve(clip, "Chest Front-Back", (v, _) => Mathf.Clamp((v + 0.202f) * 0.45f, -1f, 1f));
        SetConstantCurve(clip, "UpperChest Front-Back", clip.length, 0f);
        RemapCurve(clip, "Neck Nod Down-Up", (v, _) => Mathf.Clamp((v - 0.179f) * 0.40f + 0.08f, -1f, 1f));
        RemapCurve(clip, "Head Nod Down-Up", (v, _) => Mathf.Clamp((v - 0.469f) * 0.40f + 0.34f, -1f, 1f));

        // 3. Signature Sifu arms: relaxed compact shoulders, elbows tucked close to ribs, crisp guard-pump forearms
        RemapCurve(clip, "Left Shoulder Down-Up", (v, _) => Mathf.Clamp(-0.36f + (v + 0.384f) * 0.35f, -1f, 1f));
        RemapCurve(clip, "Right Shoulder Down-Up", (v, _) => Mathf.Clamp(-0.36f + (v + 0.344f) * 0.35f, -1f, 1f));
        RemapCurve(clip, "Left Shoulder Front-Back", (v, _) => Mathf.Clamp((v - 0.023f) * 0.25f, -1f, 1f));
        RemapCurve(clip, "Right Shoulder Front-Back", (v, _) => Mathf.Clamp((v + 0.218f) * 0.25f, -1f, 1f));

        RemapCurve(clip, "Left Arm Down-Up", (v, _) => Mathf.Clamp(-0.54f + (v + 0.191f) * 0.28f, -0.72f, -0.38f));
        RemapCurve(clip, "Right Arm Down-Up", (v, _) => Mathf.Clamp(-0.54f + (v + 0.205f) * 0.28f, -0.72f, -0.38f));

        RemapCurve(clip, "Left Arm Front-Back", (v, _) => Mathf.Clamp((v - 0.404f) * 0.68f - 0.02f, -1f, 1f));
        RemapCurve(clip, "Right Arm Front-Back", (v, _) => Mathf.Clamp((v - 0.364f) * 0.68f - 0.02f, -1f, 1f));

        RemapCurve(clip, "Left Arm Twist In-Out", (v, _) => Mathf.Clamp(0.34f + (v - 0.165f) * 0.40f, 0.10f, 0.62f));
        RemapCurve(clip, "Right Arm Twist In-Out", (v, _) => Mathf.Clamp(0.34f + (v - 0.232f) * 0.40f, 0.10f, 0.62f));

        RemapCurve(clip, "Left Forearm Stretch", (v, _) => Mathf.Clamp(0.15f + (v - 0.181f) * 0.42f, -0.05f, 0.35f));
        RemapCurve(clip, "Right Forearm Stretch", (v, _) => Mathf.Clamp(0.15f + (v - 0.160f) * 0.42f, -0.05f, 0.35f));

        SetConstantCurve(clip, "Left Forearm Twist In-Out", clip.length, 0.28f);
        SetConstantCurve(clip, "Right Forearm Twist In-Out", clip.length, 0.28f);
        SetConstantCurve(clip, "Left Hand Down-Up", clip.length, 0.02f);
        SetConstantCurve(clip, "Right Hand Down-Up", clip.length, 0.02f);
        RemapCurve(clip, "Left Hand In-Out", (v, _) => Mathf.Clamp(v * 0.35f, -0.2f, 0.2f));
        RemapCurve(clip, "Right Hand In-Out", (v, _) => Mathf.Clamp(v * 0.35f, -0.2f, 0.2f));

        // Closed fists from Human@HandsClosed01 for Humanoid rigs with finger bones
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(handsClosed))
        {
            if (b.type == typeof(Animator) && string.IsNullOrEmpty(b.path) && b.propertyName.Contains("Hand."))
            {
                AnimationCurve fc = AnimationUtility.GetEditorCurve(handsClosed, b);
                if (fc != null) SetConstantCurve(clip, b.propertyName, clip.length, fc.Evaluate(0f));
            }
        }

        // 4. Subtle leg stance polish
        RemapCurve(clip, "Left Lower Leg Stretch", (v, _) => Mathf.Clamp(v + (v > 0.3f ? 0.07f : 0.02f), -1f, 1f));
        RemapCurve(clip, "Right Lower Leg Stretch", (v, _) => Mathf.Clamp(v + (v > 0.3f ? 0.07f : 0.02f), -1f, 1f));

        // 5. Dense head yaw stabilization & ground height calibration on NewMC_Rigged
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(PreviewRigPath)
                           ?? AssetDatabase.LoadAssetAtPath<GameObject>(FallbackRigPath);
        if (model != null)
        {
            GameObject preview = (GameObject)PrefabUtility.InstantiatePrefab(model);
            preview.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                Animator pAnim = preview.GetComponent<Animator>();
                Transform uchest = pAnim.GetBoneTransform(HumanBodyBones.UpperChest) ?? pAnim.GetBoneTransform(HumanBodyBones.Chest);
                Transform lFoot = pAnim.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform rFoot = pAnim.GetBoneTransform(HumanBodyBones.RightFoot);

                AnimationCurve refCurve = GetCurve(clip, "Chest Twist Left-Right");
                if (refCurve != null && uchest != null)
                {
                    Keyframe[] keys = refCurve.keys;
                    Keyframe[] neckKeys = new Keyframe[keys.Length];
                    Keyframe[] headKeys = new Keyframe[keys.Length];
                    for (int i = 0; i < keys.Length; i++)
                    {
                        float t = keys[i].time;
                        preview.transform.position = Vector3.zero;
                        preview.transform.rotation = Quaternion.identity;
                        clip.SampleAnimation(preview, t);
                        Vector3 fwd = preview.transform.InverseTransformDirection(uchest.forward);
                        float yawDeg = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                        float counter = Mathf.Clamp(-yawDeg / 65f, -0.45f, 0.45f);
                        neckKeys[i] = new Keyframe(t, counter * 0.45f);
                        headKeys[i] = new Keyframe(t, counter * 0.55f);
                    }
                    SetCurve(clip, "Neck Turn Left-Right", MakeAutoCurve(neckKeys));
                    SetCurve(clip, "Head Turn Left-Right", MakeAutoCurve(headKeys));
                }

                AnimationCurve ry = GetCurve(clip, "RootT.y");
                if (ry != null && lFoot != null && rFoot != null)
                {
                    float hScale = pAnim.humanScale > 0.01f ? pAnim.humanScale : 1f;
                    float lowestFoot = float.MaxValue;
                    for (int i = 0; i < ry.length; i++)
                    {
                        preview.transform.position = Vector3.zero;
                        preview.transform.rotation = Quaternion.identity;
                        clip.SampleAnimation(preview, ry.keys[i].time);
                        float lfY = preview.transform.InverseTransformPoint(lFoot.position).y;
                        float rfY = preview.transform.InverseTransformPoint(rFoot.position).y;
                        lowestFoot = Mathf.Min(lowestFoot, Mathf.Min(lfY, rfY));
                    }
                    float lift = FootSoleOffset - lowestFoot;
                    Keyframe[] keys = ry.keys;
                    for (int i = 0; i < keys.Length; i++) keys[i].value += lift / hScale;
                    SetCurve(clip, "RootT.y", MakeAutoCurve(keys));
                }
            }
            finally
            {
                Object.DestroyImmediate(preview);
            }
        }

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        settings.keepOriginalOrientation = true;
        settings.keepOriginalPositionY = true;
        settings.keepOriginalPositionXZ = true;
        settings.heightFromFeet = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        return clip;
    }

    private static AnimationClip SaveOrUpdateClipAsset(AnimationClip generated, string assetPath)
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

    private static void SetCurve(AnimationClip clip, string prop, AnimationCurve curve)
    {
        EditorCurveBinding binding = EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), prop);
        AnimationUtility.SetEditorCurve(clip, binding, curve);
    }

    private static void SetConstantCurve(AnimationClip clip, string prop, float length, float val)
    {
        AnimationCurve curve = new AnimationCurve(
            new Keyframe(0f, val),
            new Keyframe(length, val));
        SetCurve(clip, prop, MakeAutoCurve(curve.keys));
    }

    private static void RemapCurve(AnimationClip clip, string prop, System.Func<float, float, float> fn)
    {
        AnimationCurve c = GetCurve(clip, prop);
        if (c == null) return;
        Keyframe[] keys = c.keys;
        for (int i = 0; i < keys.Length; i++)
        {
            float p = clip.length > 0f ? keys[i].time / clip.length : 0f;
            keys[i].value = fn(keys[i].value, p);
        }
        SetCurve(clip, prop, MakeAutoCurve(keys));
    }

    private static AnimationCurve MakeAutoCurve(Keyframe[] keys)
    {
        AnimationCurve nc = new AnimationCurve(keys);
        for (int i = 0; i < nc.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(nc, i, AnimationUtility.TangentMode.Auto);
            AnimationUtility.SetKeyRightTangentMode(nc, i, AnimationUtility.TangentMode.Auto);
        }
        return nc;
    }

    private static AnimationClip LoadClip(string path)
    {
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (clip == null) throw new FileNotFoundException("No AnimationClip found at " + path);
        return clip;
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;
        string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
        string name = Path.GetFileName(folderPath);
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
        {
            EnsureFolder(parent);
        }
        AssetDatabase.CreateFolder(parent, name);
    }
}
