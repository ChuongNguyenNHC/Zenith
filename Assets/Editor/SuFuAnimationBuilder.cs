using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Generates a serene standing floating meditation idle clip and AnimatorController for RiggedSuFu.
/// </summary>
public static class SuFuAnimationBuilder
{
    public const string SuFuFbxPath = "Assets/Characters/RiggedSuFu.fbx";
    public const string ClipPath = "Assets/Animators/Custom/SuFu_FloatIdle.anim";
    public const string ControllerPath = "Assets/Animators/SuFuAnimator.controller";

    private const float ClipLength = 3.6f;
    private const int SampleCount = 36;
    private const float BaseHoverHeight = 0.28f;
    private const float HoverAmplitude = 0.08f;

    [MenuItem("Zenith/Generate SuFu Floating Idle")]
    public static void GenerateSuFuFloatingIdleMenu()
    {
        GenerateAndAssign(assignInOpenScene: true);
    }

    public static void GenerateAndAssign(bool assignInOpenScene = true)
    {
        EnsureFolder("Assets/Animators");
        EnsureFolder("Assets/Animators/Custom");

        GameObject sufuPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SuFuFbxPath);
        if (sufuPrefab == null)
        {
            Debug.LogError($"[SuFuAnim] Missing model at {SuFuFbxPath}");
            return;
        }

        AnimationClip clip = BuildFloatingIdleClip(sufuPrefab);
        AnimationClip savedClip = CreateOrUpdateClip(clip);
        AnimatorController controller = CreateOrUpdateController(savedClip);

        if (assignInOpenScene)
        {
            GameObject sceneSuFu = GameObject.Find("RiggedSuFu");
            if (sceneSuFu != null)
            {
                Animator anim = sceneSuFu.GetComponent<Animator>();
                if (anim == null)
                {
                    anim = sceneSuFu.AddComponent<Animator>();
                }
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                EditorUtility.SetDirty(anim);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[SuFuAnim] Generated {ClipPath} and {ControllerPath}");
    }

    private static AnimationClip BuildFloatingIdleClip(GameObject sufuPrefab)
    {
        AnimationClip clip = new AnimationClip
        {
            name = "SuFu_FloatIdle",
            frameRate = 30f
        };

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        settings.loopBlend = true;
        settings.loopBlendOrientation = true;
        settings.loopBlendPositionY = true;
        settings.loopBlendPositionXZ = true;
        settings.keepOriginalOrientation = true;
        settings.keepOriginalPositionY = true;
        settings.keepOriginalPositionXZ = true;
        settings.stopTime = ClipLength;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        GameObject previewGo = (GameObject)PrefabUtility.InstantiatePrefab(sufuPrefab);
        previewGo.hideFlags = HideFlags.HideAndDontSave;
        previewGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        try
        {
            Animator anim = previewGo.GetComponent<Animator>();
            using HumanPoseHandler handler = new HumanPoseHandler(anim.avatar, previewGo.transform);

            Dictionary<string, int> muscleIndex = new Dictionary<string, int>(HumanTrait.MuscleCount);
            for (int i = 0; i < HumanTrait.MuscleCount; i++)
            {
                muscleIndex[HumanTrait.MuscleName[i]] = i;
            }

            Transform leftFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);

            List<string> curveNames = BuildChannelNames();
            Dictionary<string, List<Keyframe>> tracks = new Dictionary<string, List<Keyframe>>(curveNames.Count);
            foreach (string name in curveNames)
            {
                tracks[name] = new List<Keyframe>(SampleCount + 1);
            }

            for (int s = 0; s <= SampleCount; s++)
            {
                float p = (float)s / SampleCount;
                float t = p * ClipLength;
                float phase = p * Mathf.PI * 2f;

                // Smooth cosine levitation + slightly lagged chest breath for weightless calm
                float floatWave = -Mathf.Cos(phase);
                float breathWave = -Mathf.Cos(phase - 0.55f);
                float armSway = Mathf.Sin(phase - 0.35f);

                Dictionary<string, float> pose = CreateMeditationPose(floatWave, breathWave, armSway);

                // Calibrate RootT.y so lowest foot/toe hovers cleanly at BaseHoverHeight + HoverAmplitude * floatWave
                ApplyHumanPose(handler, muscleIndex, pose);
                Transform leftToes = anim.GetBoneTransform(HumanBodyBones.LeftToes);
                Transform rightToes = anim.GetBoneTransform(HumanBodyBones.RightToes);
                float lfY = previewGo.transform.InverseTransformPoint(leftFoot.position).y;
                float rfY = previewGo.transform.InverseTransformPoint(rightFoot.position).y;
                float ltY = leftToes != null ? previewGo.transform.InverseTransformPoint(leftToes.position).y : lfY;
                float rtY = rightToes != null ? previewGo.transform.InverseTransformPoint(rightToes.position).y : rfY;
                float minFootY = Mathf.Min(Mathf.Min(lfY, rfY), Mathf.Min(ltY, rtY));
                float targetFootY = BaseHoverHeight + HoverAmplitude * floatWave;
                pose["RootT.y"] += targetFootY - minFootY;

                foreach (string key in curveNames)
                {
                    float val = pose.TryGetValue(key, out float v) ? v : 0f;
                    tracks[key].Add(new Keyframe(t, val));
                }
            }

            foreach (string key in curveNames)
            {
                AnimationCurve curve = new AnimationCurve(tracks[key].ToArray());
                for (int k = 0; k < curve.length; k++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, k, AnimationUtility.TangentMode.Auto);
                    AnimationUtility.SetKeyRightTangentMode(curve, k, AnimationUtility.TangentMode.Auto);
                }
                EditorCurveBinding binding = EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), key);
                AnimationUtility.SetEditorCurve(clip, binding, curve);
            }
        }
        finally
        {
            Object.DestroyImmediate(previewGo);
        }

        return clip;
    }

    private static Dictionary<string, float> CreateMeditationPose(float floatWave, float breathWave, float armSway)
    {
        Dictionary<string, float> pose = new Dictionary<string, float>();

        // Root transform (gentle forward leanless posture, minimal upright sway)
        pose["RootT.x"] = 0f;
        pose["RootT.y"] = 1.0f;
        pose["RootT.z"] = 0f;

        Quaternion rootRot = Quaternion.AngleAxis(1.2f * floatWave, Vector3.right);
        pose["RootQ.x"] = rootRot.x;
        pose["RootQ.y"] = rootRot.y;
        pose["RootQ.z"] = rootRot.z;
        pose["RootQ.w"] = rootRot.w;

        // Dignified upright torso + gentle breathing expansion
        pose["Spine Front-Back"] = 0.04f - 0.02f * breathWave;
        pose["Spine Left-Right"] = 0f;
        pose["Spine Twist Left-Right"] = 0f;
        pose["Chest Front-Back"] = 0.06f + 0.03f * breathWave;
        pose["Chest Left-Right"] = 0f;
        pose["Chest Twist Left-Right"] = 0f;
        pose["UpperChest Front-Back"] = 0.04f + 0.03f * breathWave;
        pose["UpperChest Left-Right"] = 0f;
        pose["UpperChest Twist Left-Right"] = 0f;

        // Calm, dignified gaze slightly forward/down
        pose["Neck Nod Down-Up"] = -0.02f + 0.015f * breathWave;
        pose["Neck Tilt Left-Right"] = 0f;
        pose["Neck Turn Left-Right"] = 0f;
        pose["Head Nod Down-Up"] = -0.04f + 0.02f * breathWave;
        pose["Head Tilt Left-Right"] = 0f;
        pose["Head Turn Left-Right"] = 0f;

        // Levitating legs: natural hip-aligned spacing, parallel pointed toes, subtle stagger like effortless levitation
        pose["Left Upper Leg Front-Back"] = 0.44f + 0.015f * floatWave;
        pose["Left Upper Leg In-Out"] = -0.05f;
        pose["Left Upper Leg Twist In-Out"] = 0.08f;
        pose["Left Lower Leg Stretch"] = 0.84f + 0.015f * floatWave;
        pose["Left Lower Leg Twist In-Out"] = 0f;
        pose["Left Foot Up-Down"] = 0.92f + 0.04f * floatWave;
        pose["Left Foot Twist In-Out"] = -0.50f;
        pose["Left Toes Up-Down"] = 0.55f;

        pose["Right Upper Leg Front-Back"] = 0.56f + 0.015f * floatWave;
        pose["Right Upper Leg In-Out"] = -0.05f;
        pose["Right Upper Leg Twist In-Out"] = 0.08f;
        pose["Right Lower Leg Stretch"] = 0.98f;
        pose["Right Lower Leg Twist In-Out"] = 0f;
        pose["Right Foot Up-Down"] = 0.92f + 0.04f * floatWave;
        pose["Right Foot Twist In-Out"] = -0.50f;
        pose["Right Toes Up-Down"] = 0.55f;

        // Grandmaster hands resting calmly behind the lower back
        ApplyBehindBackArm(pose, "Left", breathWave, armSway, isRight: false);
        ApplyBehindBackArm(pose, "Right", breathWave, armSway, isRight: true);

        return pose;
    }

    private static void ApplyBehindBackArm(Dictionary<string, float> pose, string side, float breathWave, float armSway, bool isRight)
    {
        pose[$"{side} Shoulder Down-Up"] = -0.35f + 0.02f * breathWave;
        pose[$"{side} Shoulder Front-Back"] = -0.35f;

        // Upper arms hang down and sweep back behind the waist
        pose[$"{side} Arm Down-Up"] = -0.95f + 0.015f * breathWave;
        pose[$"{side} Arm Front-Back"] = 0.50f + 0.02f * armSway;
        pose[$"{side} Arm Twist In-Out"] = -0.48f;

        // Gentle elbow bend so hands rest together behind the lower back without clipping the robe
        pose[$"{side} Forearm Stretch"] = 0.42f + 0.02f * breathWave;
        pose[$"{side} Forearm Twist In-Out"] = 0.05f;

        pose[$"{side} Hand Down-Up"] = -0.05f;
        pose[$"{side} Hand In-Out"] = 0.05f;

        string handPrefix = isRight ? "RightHand" : "LeftHand";
        pose[$"{handPrefix}.Thumb.1 Stretched"] = 0.25f;
        pose[$"{handPrefix}.Thumb.Spread"] = -0.20f;
        pose[$"{handPrefix}.Thumb.2 Stretched"] = 0.15f;
        pose[$"{handPrefix}.Thumb.3 Stretched"] = 0.10f;

        string[] fingers = { "Index", "Middle", "Ring", "Little" };
        for (int i = 0; i < fingers.Length; i++)
        {
            float extra = i * 0.05f;
            pose[$"{handPrefix}.{fingers[i]}.1 Stretched"] = 0.35f + extra;
            pose[$"{handPrefix}.{fingers[i]}.Spread"] = -0.25f;
            pose[$"{handPrefix}.{fingers[i]}.2 Stretched"] = 0.32f + extra;
            pose[$"{handPrefix}.{fingers[i]}.3 Stretched"] = 0.24f + extra;
        }
    }

    private static void ApplyHumanPose(HumanPoseHandler handler, Dictionary<string, int> muscleIndex, Dictionary<string, float> pose)
    {
        HumanPose hp = new HumanPose
        {
            bodyPosition = new Vector3(
                pose.TryGetValue("RootT.x", out float rx) ? rx : 0f,
                pose.TryGetValue("RootT.y", out float ry) ? ry : 1.0f,
                pose.TryGetValue("RootT.z", out float rz) ? rz : 0f),
            bodyRotation = new Quaternion(
                pose.TryGetValue("RootQ.x", out float qx) ? qx : 0f,
                pose.TryGetValue("RootQ.y", out float qy) ? qy : 0f,
                pose.TryGetValue("RootQ.z", out float qz) ? qz : 0f,
                pose.TryGetValue("RootQ.w", out float qw) ? qw : 1f),
            muscles = new float[HumanTrait.MuscleCount]
        };

        foreach (KeyValuePair<string, float> kv in pose)
        {
            string traitKey = ClipKeyToMuscleName(kv.Key);
            if (muscleIndex.TryGetValue(traitKey, out int idx))
            {
                hp.muscles[idx] = kv.Value;
            }
        }

        handler.SetHumanPose(ref hp);
    }

    private static string ClipKeyToMuscleName(string clipKey)
    {
        if (clipKey.StartsWith("LeftHand."))
        {
            return "Left " + clipKey.Substring("LeftHand.".Length).Replace('.', ' ');
        }
        if (clipKey.StartsWith("RightHand."))
        {
            return "Right " + clipKey.Substring("RightHand.".Length).Replace('.', ' ');
        }
        return clipKey;
    }

    private static List<string> BuildChannelNames()
    {
        List<string> names = new List<string>(102)
        {
            "RootT.x", "RootT.y", "RootT.z",
            "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w"
        };

        for (int i = 0; i < HumanTrait.MuscleCount; i++)
        {
            string m = HumanTrait.MuscleName[i];
            if (m.StartsWith("Left Thumb ") || m.StartsWith("Left Index ") ||
                m.StartsWith("Left Middle ") || m.StartsWith("Left Ring ") || m.StartsWith("Left Little "))
            {
                string rest = m.Substring("Left ".Length);
                int sp = rest.IndexOf(' ');
                string finger = rest.Substring(0, sp);
                string suffix = rest.Substring(sp + 1);
                if (suffix.Length > 2 && char.IsDigit(suffix[0]) && suffix[1] == ' ')
                {
                    suffix = suffix[0] + "." + suffix.Substring(2);
                }
                names.Add($"LeftHand.{finger}.{suffix}");
            }
            else if (m.StartsWith("Right Thumb ") || m.StartsWith("Right Index ") ||
                     m.StartsWith("Right Middle ") || m.StartsWith("Right Ring ") || m.StartsWith("Right Little "))
            {
                string rest = m.Substring("Right ".Length);
                int sp = rest.IndexOf(' ');
                string finger = rest.Substring(0, sp);
                string suffix = rest.Substring(sp + 1);
                if (suffix.Length > 2 && char.IsDigit(suffix[0]) && suffix[1] == ' ')
                {
                    suffix = suffix[0] + "." + suffix.Substring(2);
                }
                names.Add($"RightHand.{finger}.{suffix}");
            }
            else
            {
                names.Add(m);
            }
        }

        return names;
    }

    private static AnimationClip CreateOrUpdateClip(AnimationClip generatedClip)
    {
        AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (existing != null)
        {
            EditorUtility.CopySerialized(generatedClip, existing);
            existing.name = "SuFu_FloatIdle";
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(generatedClip);
            return existing;
        }

        AssetDatabase.CreateAsset(generatedClip, ClipPath);
        return generatedClip;
    }

    private static AnimatorController CreateOrUpdateController(AnimationClip floatIdleClip)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        }

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState state = null;
        foreach (ChildAnimatorState child in sm.states)
        {
            if (child.state.name == "FloatIdle")
            {
                state = child.state;
                break;
            }
        }

        if (state == null)
        {
            state = sm.AddState("FloatIdle");
        }

        state.motion = floatIdleClip;
        state.speed = 1f;
        sm.defaultState = state;
        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;
        int slash = folderPath.LastIndexOf('/');
        string parent = folderPath.Substring(0, slash);
        string name = folderPath.Substring(slash + 1);
        AssetDatabase.CreateFolder(parent, name);
    }
}
