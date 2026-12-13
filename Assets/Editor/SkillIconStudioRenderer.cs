using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Studio renderer for Sifu-style monochrome white-silhouette + charcoal ink contour +
/// smoky sumi-ink motion plume skill icons.
/// Poses the real 3D player character (NewMC_Rigged) at each skill's true peak impact frame,
/// runs a 2-pass render (Sifu white silhouette + linear view-space depth), extracts crisp
/// limb-overlap & outer ink contours, and composites smoky charcoal ink-wash plumes behind
/// the figure into 512x512 transparent RGBA PNGs.
/// </summary>
public static class SkillIconStudioRenderer
{
    private const int StudioSize = 1024;
    private const int OutputSize = 512;
    private const int IsolatedLayer = 31;
    private const string ShaderPath = "Assets/UI/Materials/Zenith_SkillIcon_InkRim.shader";
    private const string AnimRoot = "Assets/Animators/AttackVariants/FreeFighterAnimations/Animations/";
    private const string IconRoot = "Assets/UI/Art/SkillIcons/";
    private const string FallbackModelPath = "Assets/Characters/TrueMCRigged.fbx";

    private static readonly Color InkCharcoal   = new Color(0.135f, 0.140f, 0.165f, 1f);
    private static readonly Color SmokeDark     = new Color(0.105f, 0.110f, 0.135f, 1f);
    private static readonly Color SmokeMid      = new Color(0.245f, 0.255f, 0.295f, 1f);
    private static readonly Color SmokeLight    = new Color(0.410f, 0.425f, 0.470f, 1f);
    private static readonly Color SifuWhiteFill = new Color(0.985f, 0.980f, 0.970f, 1f);
    private static readonly Color SifuShadeCol  = new Color(0.855f, 0.860f, 0.890f, 1f);
    private static readonly Color SifuEdgeCol   = new Color(0.195f, 0.205f, 0.245f, 1f);

    private enum SkillShotKind
    {
        FiveInchPunch,
        CrescentKick,
        ChargeFist,
        JumpingUppercut,
        WebsterSideKick,
        SuperBlast
    }

    private struct SkillShotSpec
    {
        public string SkillId;
        public string ClipFile;
        public float FixedPeakRatio;
        public bool AutoScanPeak;
        public float CamYaw;
        public float CamPitch;
        public float FillFactor;
        public Vector2 FrameShift;
        public Vector3 LocalKeyDir;
        public float BottomFadeFrac;
        public SkillShotKind Kind;
    }

    private static readonly SkillShotSpec[] Shots =
    {
        new SkillShotSpec
        {
            SkillId = "five_inch_punch",
            ClipFile = "5 inch punch.anim",
            FixedPeakRatio = 0.55f,
            AutoScanPeak = true,
            CamYaw = 122f,
            CamPitch = 8f,
            FillFactor = 0.74f,
            FrameShift = new Vector2(0.05f, -0.02f),
            LocalKeyDir = new Vector3(0.65f, 0.65f, -0.40f),
            BottomFadeFrac = 0.15f,
            Kind = SkillShotKind.FiveInchPunch
        },
        new SkillShotSpec
        {
            SkillId = "crescent_kick",
            ClipFile = "cressent kick.anim",
            FixedPeakRatio = 0.38f,
            AutoScanPeak = false,
            CamYaw = 152f,
            CamPitch = 7f,
            FillFactor = 0.75f,
            FrameShift = new Vector2(0.0f, -0.02f),
            LocalKeyDir = new Vector3(0.55f, 0.72f, -0.42f),
            BottomFadeFrac = 0.06f,
            Kind = SkillShotKind.CrescentKick
        },
        new SkillShotSpec
        {
            SkillId = "charge_fist",
            ClipFile = "charge fist.anim",
            FixedPeakRatio = 0.66f,
            AutoScanPeak = false,
            CamYaw = 116f,
            CamPitch = 8f,
            FillFactor = 0.74f,
            FrameShift = new Vector2(0.06f, -0.02f),
            LocalKeyDir = new Vector3(0.68f, 0.60f, -0.42f),
            BottomFadeFrac = 0.15f,
            Kind = SkillShotKind.ChargeFist
        },
        new SkillShotSpec
        {
            SkillId = "jumping_uppercut",
            ClipFile = "jumping uppercut.anim",
            FixedPeakRatio = 0.50f,
            AutoScanPeak = true,
            CamYaw = 138f,
            CamPitch = -8f,
            FillFactor = 0.74f,
            FrameShift = new Vector2(0.0f, -0.02f),
            LocalKeyDir = new Vector3(0.50f, 0.78f, -0.38f),
            BottomFadeFrac = 0.07f,
            Kind = SkillShotKind.JumpingUppercut
        },
        new SkillShotSpec
        {
            SkillId = "webster_side_kick",
            ClipFile = "webster side kick.anim",
            FixedPeakRatio = 0.46f,
            AutoScanPeak = false,
            CamYaw = 104f,
            CamPitch = 4f,
            FillFactor = 0.76f,
            FrameShift = new Vector2(0.03f, 0.0f),
            LocalKeyDir = new Vector3(0.65f, 0.60f, -0.46f),
            BottomFadeFrac = 0.05f,
            Kind = SkillShotKind.WebsterSideKick
        },
        new SkillShotSpec
        {
            SkillId = "super_blast",
            ClipFile = "super blast.anim",
            FixedPeakRatio = 0.56f,
            AutoScanPeak = true,
            CamYaw = 160f,
            CamPitch = 8f,
            FillFactor = 0.73f,
            FrameShift = new Vector2(0.0f, -0.02f),
            LocalKeyDir = new Vector3(0.35f, 0.75f, -0.56f),
            BottomFadeFrac = 0.14f,
            Kind = SkillShotKind.SuperBlast
        }
    };

    [MenuItem("Zenith/Render 3D Skill Icons (Sifu Ink Style)")]
    public static void RenderMenu()
    {
        string summary = RenderAllStyle1Icons();
        Debug.Log(summary);
    }

    public static string RenderAllStyle1Icons()
    {
        Shader inkRimShader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (inkRimShader == null) inkRimShader = Shader.Find("Zenith/UI/SkillIconInkRim");
        if (inkRimShader == null) throw new FileNotFoundException($"Could not load shader at {ShaderPath}");

        if (!Directory.Exists(IconRoot)) Directory.CreateDirectory(IconRoot);

        GameObject sourceModel = FindSourceCharacter();
        if (sourceModel == null) throw new InvalidOperationException("Could not find Player/NewMC_Rigged or Assets/Characters/NewMC_Rigged.fbx.");

        GameObject clone = null;
        GameObject camObj = null;
        Material rimMat = null;
        RenderTexture colorRt = null;
        RenderTexture depthRt = null;
        Texture2D readColorTex = null;
        Texture2D readDepthTex = null;
        var results = new List<string>();

        try
        {
            clone = UnityEngine.Object.Instantiate(sourceModel, new Vector3(0f, 5000f, 0f), Quaternion.identity);
            clone.name = "__SkillIconStudioClone";
            clone.hideFlags = HideFlags.HideAndDontSave;
            clone.SetActive(true);

            foreach (MonoBehaviour mb in clone.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
            foreach (Collider col in clone.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            foreach (Rigidbody rb in clone.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;
            foreach (AudioSource aud in clone.GetComponentsInChildren<AudioSource>(true)) aud.enabled = false;
            foreach (Light lgt in clone.GetComponentsInChildren<Light>(true)) lgt.enabled = false;
            foreach (Transform t in clone.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = IsolatedLayer;

            rimMat = new Material(inkRimShader) { hideFlags = HideFlags.HideAndDontSave };
            foreach (Renderer r in clone.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                int matCount = Mathf.Max(1, r.sharedMaterials.Length);
                Material[] mats = new Material[matCount];
                for (int m = 0; m < matCount; m++) mats[m] = rimMat;
                r.sharedMaterials = mats;
            }

            Animator animator = clone.GetComponentInChildren<Animator>(true);

            camObj = new GameObject("__SkillIconStudioCamera") { hideFlags = HideFlags.HideAndDontSave };
            Camera cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.cullingMask = 1 << IsolatedLayer;
            cam.fieldOfView = 26f;
            cam.aspect = 1f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 50f;
            cam.enabled = false;

            UniversalAdditionalCameraData camData = camObj.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = false;
            camData.renderShadows = false;
            camData.requiresColorOption = CameraOverrideOption.Off;
            camData.requiresDepthOption = CameraOverrideOption.Off;
            camData.antialiasing = AntialiasingMode.None;

            RenderTextureDescriptor colorRtd = new RenderTextureDescriptor(StudioSize, StudioSize, RenderTextureFormat.ARGB32, 24)
            {
                sRGB = true,
                msaaSamples = 4
            };
            colorRt = new RenderTexture(colorRtd) { hideFlags = HideFlags.HideAndDontSave };
            colorRt.Create();

            RenderTextureDescriptor depthRtd = new RenderTextureDescriptor(StudioSize, StudioSize, RenderTextureFormat.ARGBFloat, 24)
            {
                sRGB = false,
                msaaSamples = 1
            };
            depthRt = new RenderTexture(depthRtd) { hideFlags = HideFlags.HideAndDontSave };
            depthRt.Create();

            readColorTex = new Texture2D(StudioSize, StudioSize, TextureFormat.RGBA32, false, false);
            readDepthTex = new Texture2D(StudioSize, StudioSize, TextureFormat.RGBAFloat, false, true);

            for (int i = 0; i < Shots.Length; i++)
            {
                SkillShotSpec shot = Shots[i];
                string clipPath = AnimRoot + shot.ClipFile;
                AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                if (clip == null)
                {
                    Debug.LogWarning($"[SkillIconStudioRenderer] Missing clip {clipPath}");
                    continue;
                }

                float peakRatio = shot.AutoScanPeak
                    ? FindPeakActionRatio(clip, clone, animator, shot.Kind, shot.FixedPeakRatio)
                    : shot.FixedPeakRatio;

                clone.transform.position = new Vector3(0f, 5000f, 0f);
                clone.transform.rotation = Quaternion.identity;
                clip.SampleAnimation(clone, clip.length * peakRatio);

                foreach (SkinnedMeshRenderer smr in clone.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.forceMatrixRecalculationPerRender = true;
                }

                Bounds poseBounds = ComputePoseBounds(clone, animator);
                float camDist = FrameCamera(cam, poseBounds, shot);

                Vector3 worldKeyDir = cam.transform.TransformDirection(shot.LocalKeyDir).normalized;
                rimMat.SetColor("_FillColor", SifuWhiteFill);
                rimMat.SetColor("_ShadeColor", SifuShadeCol);
                rimMat.SetColor("_ContourColor", SifuEdgeCol);
                rimMat.SetVector("_KeyLightDir", new Vector4(worldKeyDir.x, worldKeyDir.y, worldKeyDir.z, 0f));
                rimMat.SetFloat("_ShadeStrength", 0.24f);
                rimMat.SetFloat("_ContourPower", 3.2f);
                rimMat.SetFloat("_ContourStrength", 0.62f);

                float boundSpan = poseBounds.extents.magnitude + 0.35f;
                rimMat.SetFloat("_DepthNear", Mathf.Max(0.1f, camDist - boundSpan));
                rimMat.SetFloat("_DepthFar", camDist + boundSpan);

                RenderTexture prevActive = RenderTexture.active;

                // Pass A: Smooth white-ivory silhouette
                rimMat.SetFloat("_RenderMode", 0f);
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.targetTexture = colorRt;
                cam.Render();
                RenderTexture.active = colorRt;
                readColorTex.ReadPixels(new Rect(0, 0, StudioSize, StudioSize), 0, 0, false);
                readColorTex.Apply(false, false);

                // Pass B: Linear view-space depth for crisp limb-overlap ink lines
                rimMat.SetFloat("_RenderMode", 1f);
                cam.backgroundColor = new Color(1f, 1f, 1f, 0f);
                cam.targetTexture = depthRt;
                cam.Render();
                RenderTexture.active = depthRt;
                readDepthTex.ReadPixels(new Rect(0, 0, StudioSize, StudioSize), 0, 0, false);
                readDepthTex.Apply(false, false);

                RenderTexture.active = prevActive;
                cam.targetTexture = null;

                Color32[] silhouettePixels = readColorTex.GetPixels32();
                Color[] depthPixels = readDepthTex.GetPixels();
                EnsureCleanBackgroundAlpha(silhouettePixels);

                StrikeAnchors anchors = ResolveStrikeAnchors(cam, clone, animator, poseBounds, shot.Kind);

                string outPath = Path.Combine(IconRoot, $"Icon_Skill_{shot.SkillId}.png");
                byte[] pngBytes = CompositeAndEncodePng(silhouettePixels, depthPixels, anchors, shot);
                File.WriteAllBytes(outPath, pngBytes);
                results.Add($"{outPath} (peak={peakRatio:F2})");
            }
        }
        finally
        {
            if (readColorTex != null) UnityEngine.Object.DestroyImmediate(readColorTex);
            if (readDepthTex != null) UnityEngine.Object.DestroyImmediate(readDepthTex);
            if (colorRt != null)
            {
                colorRt.Release();
                UnityEngine.Object.DestroyImmediate(colorRt);
            }
            if (depthRt != null)
            {
                depthRt.Release();
                UnityEngine.Object.DestroyImmediate(depthRt);
            }
            if (rimMat != null) UnityEngine.Object.DestroyImmediate(rimMat);
            if (camObj != null) UnityEngine.Object.DestroyImmediate(camObj);
            if (clone != null) UnityEngine.Object.DestroyImmediate(clone);
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
        return $"[SkillIconStudioRenderer] Rendered {results.Count} Sifu-style icons:\n- " + string.Join("\n- ", results);
    }

    private static float FindPeakActionRatio(AnimationClip clip, GameObject clone, Animator anim, SkillShotKind kind, float fallback)
    {
        if (anim == null || !anim.isHuman) return fallback;

        Transform rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
        Transform lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
        Transform chest = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest);
        Transform hips  = anim.GetBoneTransform(HumanBodyBones.Hips);
        Transform head  = anim.GetBoneTransform(HumanBodyBones.Head);
        if (hips == null || chest == null) return fallback;

        float bestRatio = fallback;
        float bestScore = float.MinValue;
        const int steps = 25;

        for (int s = 0; s <= steps; s++)
        {
            float ratio = Mathf.Lerp(0.25f, 0.85f, (float)s / steps);
            clone.transform.position = new Vector3(0f, 5000f, 0f);
            clone.transform.rotation = Quaternion.identity;
            clip.SampleAnimation(clone, clip.length * ratio);

            float score = float.MinValue;
            Vector3 fwd = clone.transform.forward;

            if (kind == SkillShotKind.FiveInchPunch || kind == SkillShotKind.ChargeFist)
            {
                // Maximize horizontal extension + forward reach of the punching hand away from torso
                float rDist = rHand != null ? HorizontalReach(chest.position, rHand.position, fwd) : 0f;
                float lDist = lHand != null ? HorizontalReach(chest.position, lHand.position, fwd) : 0f;
                score = Mathf.Max(rDist, lDist);
            }
            else if (kind == SkillShotKind.JumpingUppercut)
            {
                // Maximize upward leap + uppercut hand elevation above head
                float handY = Mathf.Max(rHand != null ? rHand.position.y : 0f, lHand != null ? lHand.position.y : 0f);
                float headY = head != null ? head.position.y : chest.position.y;
                score = handY + (handY - headY) * 0.65f + (hips.position.y - 5000f) * 0.5f;
            }
            else if (kind == SkillShotKind.SuperBlast)
            {
                // Maximize dramatic Qi release: hands wide apart or thrust forward + elevated above hips
                if (rHand != null && lHand != null)
                {
                    float spread = Vector3.Distance(rHand.position, lHand.position);
                    float fwdPush = (Vector3.Dot(rHand.position - chest.position, fwd) + Vector3.Dot(lHand.position - chest.position, fwd)) * 0.5f;
                    float heightBonus = ((rHand.position.y + lHand.position.y) * 0.5f - hips.position.y) * 0.6f;
                    score = Mathf.Max(spread * 0.8f, fwdPush * 1.2f) + heightBonus;
                }
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestRatio = ratio;
            }
        }

        return bestRatio;
    }

    private static float HorizontalReach(Vector3 torso, Vector3 hand, Vector3 fwd)
    {
        Vector3 delta = hand - torso;
        delta.y = 0f;
        float horizDist = delta.magnitude;
        float fwdProj = Vector3.Dot(delta, new Vector3(fwd.x, 0f, fwd.z).normalized);
        return horizDist + fwdProj * 0.65f;
    }

    private static GameObject FindSourceCharacter()
    {
        GameObject player = GameObject.Find("Player");
        if (player != null)
        {
            Transform child = player.transform.Find("NewMC_Rigged");
            if (child != null) return child.gameObject;
        }

        GameObject direct = GameObject.Find("NewMC_Rigged");
        if (direct != null) return direct;

        return AssetDatabase.LoadAssetAtPath<GameObject>(FallbackModelPath);
    }

    private static Bounds ComputePoseBounds(GameObject root, Animator animator)
    {
        bool initialized = false;
        Bounds b = new Bounds(root.transform.position + Vector3.up * 0.9f, Vector3.one * 0.5f);

        if (animator != null && animator.isHuman)
        {
            foreach (HumanBodyBones bone in (HumanBodyBones[])Enum.GetValues(typeof(HumanBodyBones)))
            {
                if (bone == HumanBodyBones.LastBone) continue;
                Transform bt = animator.GetBoneTransform(bone);
                if (bt == null) continue;
                if (!initialized) { b = new Bounds(bt.position, Vector3.zero); initialized = true; }
                else b.Encapsulate(bt.position);
            }
        }

        if (!initialized)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!initialized) { b = r.bounds; initialized = true; }
                else b.Encapsulate(r.bounds);
            }
        }

        b.Expand(new Vector3(0.36f, 0.38f, 0.36f));
        return b;
    }

    private static float FrameCamera(Camera cam, Bounds b, SkillShotSpec shot)
    {
        Quaternion camRot = Quaternion.Euler(shot.CamPitch, shot.CamYaw, 0f);
        Vector3 forward = camRot * Vector3.forward;
        Vector3 right = camRot * Vector3.right;
        Vector3 up = camRot * Vector3.up;

        Vector3 ext = b.extents;
        float maxRight = 0f, maxUp = 0f, maxDepth = 0f;
        for (int sx = -1; sx <= 1; sx += 2)
        for (int sy = -1; sy <= 1; sy += 2)
        for (int sz = -1; sz <= 1; sz += 2)
        {
            Vector3 corner = new Vector3(ext.x * sx, ext.y * sy, ext.z * sz);
            maxRight = Mathf.Max(maxRight, Mathf.Abs(Vector3.Dot(corner, right)));
            maxUp    = Mathf.Max(maxUp,    Mathf.Abs(Vector3.Dot(corner, up)));
            maxDepth = Mathf.Max(maxDepth, Mathf.Abs(Vector3.Dot(corner, forward)));
        }

        float halfSpan = Mathf.Max(maxRight, maxUp);
        float tanHalfFov = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float dist = halfSpan / (tanHalfFov * shot.FillFactor) + maxDepth;

        Vector3 target = b.center + right * (shot.FrameShift.x * halfSpan * 2f) + up * (shot.FrameShift.y * halfSpan * 2f);
        cam.transform.position = target - forward * dist;
        cam.transform.rotation = Quaternion.LookRotation(forward, up);
        return dist;
    }

    private static void EnsureCleanBackgroundAlpha(Color32[] pixels)
    {
        if (pixels == null || pixels.Length == 0) return;
        Color32 corner = pixels[0];
        if (corner.a > 10 && corner.r <= 2 && corner.g <= 2 && corner.b <= 2)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 c = pixels[i];
                if (c.r <= 2 && c.g <= 2 && c.b <= 2) pixels[i] = new Color32(0, 0, 0, 0);
            }
        }
    }

    private struct StrikeAnchors
    {
        public Vector2 Center;
        public Vector2 StrikePoint;
        public Vector2 OriginPoint;
        public Vector2 StrikeDir;
    }

    private static StrikeAnchors ResolveStrikeAnchors(Camera cam, GameObject clone, Animator anim, Bounds poseBounds, SkillShotKind kind)
    {
        Vector2 ToPx(Vector3 worldPos)
        {
            Vector3 vp = cam.WorldToViewportPoint(worldPos);
            return new Vector2(vp.x * StudioSize, vp.y * StudioSize);
        }

        Vector2 centerPx = ToPx(poseBounds.center);
        Vector2 strikePx = centerPx + new Vector2(180f, 40f);
        Vector2 originPx = centerPx;

        if (anim != null && anim.isHuman)
        {
            Transform rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            Transform lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform rFore = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Transform rFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform lFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rLeg  = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            Transform lLeg  = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform hips  = anim.GetBoneTransform(HumanBodyBones.Hips);
            Transform chest = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest);
            Vector3 fwd = clone.transform.forward;

            if (kind == SkillShotKind.FiveInchPunch || kind == SkillShotKind.ChargeFist)
            {
                Transform leadHand = PickMostHorizontalReach(rHand, lHand, chest != null ? chest.position : clone.transform.position, fwd) ?? rHand ?? chest;
                Transform leadArm = (leadHand == lHand ? anim.GetBoneTransform(HumanBodyBones.LeftLowerArm) : rFore) ?? chest;
                if (leadHand != null) strikePx = ToPx(leadHand.position);
                if (leadArm != null) originPx = ToPx(leadArm.position);
            }
            else if (kind == SkillShotKind.JumpingUppercut)
            {
                Transform highHand = PickHighest(rHand, lHand) ?? rHand ?? chest;
                Transform arm = (highHand == lHand ? anim.GetBoneTransform(HumanBodyBones.LeftLowerArm) : rFore) ?? hips;
                if (highHand != null) strikePx = ToPx(highHand.position);
                if (arm != null) originPx = ToPx(arm.position);
            }
            else if (kind == SkillShotKind.CrescentKick || kind == SkillShotKind.WebsterSideKick)
            {
                Transform highFoot = PickHighest(rFoot, lFoot) ?? rFoot ?? hips;
                Transform leg = (highFoot == lFoot ? lLeg : rLeg) ?? hips;
                if (highFoot != null) strikePx = ToPx(highFoot.position);
                if (leg != null) originPx = ToPx(leg.position);
            }
            else
            {
                if (rHand != null && lHand != null) strikePx = ToPx((rHand.position + lHand.position) * 0.5f);
                else if (chest != null) strikePx = ToPx(chest.position + fwd * 0.35f);
                originPx = chest != null ? ToPx(chest.position) : centerPx;
            }
        }

        Vector2 dir = strikePx - originPx;
        if (dir.sqrMagnitude < 4f) dir = new Vector2(1f, 0.3f);
        dir.Normalize();

        return new StrikeAnchors { Center = centerPx, StrikePoint = strikePx, OriginPoint = originPx, StrikeDir = dir };
    }

    private static Transform PickMostHorizontalReach(Transform a, Transform b, Vector3 torso, Vector3 fwd)
    {
        if (a == null) return b;
        if (b == null) return a;
        return HorizontalReach(torso, a.position, fwd) >= HorizontalReach(torso, b.position, fwd) ? a : b;
    }

    private static Transform PickHighest(Transform a, Transform b)
    {
        if (a == null) return b;
        if (b == null) return a;
        return a.position.y >= b.position.y ? a : b;
    }

    // =========================================================================
    //  2D Anti-Aliased Premultiplied Compositor (1024x1024 -> 512x512 RGBA PNG)
    // =========================================================================

    private sealed class LayerBuffer
    {
        public readonly int W;
        public readonly int H;
        public readonly float[] R;
        public readonly float[] G;
        public readonly float[] B;
        public readonly float[] A;

        public LayerBuffer(int w, int h)
        {
            W = w; H = h;
            int len = w * h;
            R = new float[len]; G = new float[len]; B = new float[len]; A = new float[len];
        }

        public void BlendPixel(int x, int y, float pr, float pg, float pb, float pa)
        {
            if ((uint)x >= (uint)W || (uint)y >= (uint)H || pa <= 0.0001f) return;
            int idx = y * W + x;
            float invA = 1f - pa;
            R[idx] = R[idx] * invA + pr;
            G[idx] = G[idx] * invA + pg;
            B[idx] = B[idx] * invA + pb;
            A[idx] = A[idx] * invA + pa;
        }

        public void CompositeOver(LayerBuffer dst)
        {
            int len = W * H;
            for (int i = 0; i < len; i++)
            {
                float sa = A[i];
                if (sa <= 0.0001f) continue;
                float inv = 1f - sa;
                dst.R[i] = dst.R[i] * inv + R[i];
                dst.G[i] = dst.G[i] * inv + G[i];
                dst.B[i] = dst.B[i] * inv + B[i];
                dst.A[i] = Mathf.Min(1f, dst.A[i] * inv + sa);
            }
        }
    }

    private static byte[] CompositeAndEncodePng(Color32[] silhouette, Color[] depthPixels, StrikeAnchors anchors, SkillShotSpec shot)
    {
        LayerBuffer backSmokeSoft = new LayerBuffer(StudioSize, StudioSize);
        LayerBuffer backSmokeCrisp = new LayerBuffer(StudioSize, StudioSize);
        LayerBuffer silHalo = new LayerBuffer(StudioSize, StudioSize);
        LayerBuffer mid = new LayerBuffer(StudioSize, StudioSize);

        // 1. Back Layer ONLY: Sifu smoky charcoal ink-wash motion plumes behind the fighter
        DrawSifuSmokePlumes(backSmokeSoft, backSmokeCrisp, anchors, shot);

        // 2. Find vertical bbox of the posed silhouette for clean subtle bottom dissolve
        int minY = StudioSize - 1, maxY = 0;
        for (int y = 0; y < StudioSize; y++)
        {
            int row = y * StudioSize;
            for (int x = 0; x < StudioSize; x++)
            {
                if (silhouette[row + x].a > 30)
                {
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }
        float figHeight = Mathf.Max(1f, maxY - minY);

        // 3. Extract crisp outer ink contour + depth-discontinuity internal limb ink lines
        float[] outerContour = new float[StudioSize * StudioSize];
        float[] innerLine = new float[StudioSize * StudioSize];

        for (int y = 3; y < StudioSize - 3; y++)
        {
            int row = y * StudioSize;
            for (int x = 3; x < StudioSize - 3; x++)
            {
                int idx = row + x;
                float aC = silhouette[idx].a / 255f;

                // Outer charcoal ink outline just outside/around alpha boundary
                if (aC < 0.85f)
                {
                    float maxNeighA = 0f;
                    for (int dy = -3; dy <= 3; dy++)
                    {
                        for (int dx = -3; dx <= 3; dx++)
                        {
                            if (dx * dx + dy * dy > 10) continue;
                            float na = silhouette[(y + dy) * StudioSize + (x + dx)].a / 255f;
                            if (na > maxNeighA) maxNeighA = na;
                        }
                    }
                    if (maxNeighA > 0.25f)
                    {
                        outerContour[idx] = Mathf.Clamp01((maxNeighA - aC * 0.6f) * 1.15f);
                    }
                }

                // Internal limb-overlap ink lines from Pass B linear depth Sobel (only inside solid figure)
                if (aC > 0.80f)
                {
                    float aL = silhouette[idx - 1].a / 255f;
                    float aR = silhouette[idx + 1].a / 255f;
                    float aD = silhouette[idx - StudioSize].a / 255f;
                    float aU = silhouette[idx + StudioSize].a / 255f;
                    if (aL > 0.80f && aR > 0.80f && aD > 0.80f && aU > 0.80f)
                    {
                        float d00 = depthPixels[(y - 1) * StudioSize + (x - 1)].r;
                        float d10 = depthPixels[(y - 1) * StudioSize + x].r;
                        float d20 = depthPixels[(y - 1) * StudioSize + (x + 1)].r;
                        float d01 = depthPixels[y * StudioSize + (x - 1)].r;
                        float d21 = depthPixels[y * StudioSize + (x + 1)].r;
                        float d02 = depthPixels[(y + 1) * StudioSize + (x - 1)].r;
                        float d12 = depthPixels[(y + 1) * StudioSize + x].r;
                        float d22 = depthPixels[(y + 1) * StudioSize + (x + 1)].r;

                        float gx = (-d00 + d20) + 2f * (-d01 + d21) + (-d02 + d22);
                        float gy = (-d00 - 2f * d10 - d20) + (d02 + 2f * d12 + d22);
                        float grad = Mathf.Sqrt(gx * gx + gy * gy);
                        // Threshold tuned to catch arm-over-torso / hood / leg overlaps, ignoring flat mesh triangles
                        innerLine[idx] = Mathf.Clamp01((grad - 0.042f) / 0.065f);
                    }
                }
            }
        }

        // Smooth 1px anti-alias on internal ink lines so they look hand-inked
        float[] smoothInner = new float[StudioSize * StudioSize];
        for (int y = 1; y < StudioSize - 1; y++)
        {
            int row = y * StudioSize;
            for (int x = 1; x < StudioSize - 1; x++)
            {
                int idx = row + x;
                float sum = innerLine[idx] * 0.40f
                          + (innerLine[idx - 1] + innerLine[idx + 1] + innerLine[idx - StudioSize] + innerLine[idx + StudioSize]) * 0.15f;
                smoothInner[idx] = Mathf.Clamp01(sum * 1.35f);
            }
        }

        // 4. Populate Mid Layer (white fill + charcoal contour/limb lines + soft bottom fade + dark drop halo)
        for (int y = 0; y < StudioSize; y++)
        {
            float bottomFade = 1f;
            if (shot.BottomFadeFrac > 0.001f && y >= minY)
            {
                float normY = (y - minY) / figHeight;
                if (normY < shot.BottomFadeFrac)
                {
                    bottomFade = Mathf.SmoothStep(0f, 1f, normY / shot.BottomFadeFrac);
                }
            }

            int row = y * StudioSize;
            for (int x = 0; x < StudioSize; x++)
            {
                int idx = row + x;
                Color32 c = silhouette[idx];
                float figA = (c.a / 255f) * bottomFade;
                float outA = outerContour[idx] * bottomFade * 0.88f;

                if (figA <= 0.002f && outA <= 0.002f) continue;

                float r = c.r / 255f;
                float g = c.g / 255f;
                float b = c.b / 255f;

                // Blend internal limb-overlap ink line over white figure
                float lineMix = smoothInner[idx] * 0.82f;
                r = Mathf.Lerp(r, InkCharcoal.r, lineMix);
                g = Mathf.Lerp(g, InkCharcoal.g, lineMix);
                b = Mathf.Lerp(b, InkCharcoal.b, lineMix);

                // Composite white figure over outer charcoal outline
                float finalA = Mathf.Clamp01(figA + outA * (1f - figA));
                float pmR = InkCharcoal.r * outA * (1f - figA) + r * figA;
                float pmG = InkCharcoal.g * outA * (1f - figA) + g * figA;
                float pmB = InkCharcoal.b * outA * (1f - figA) + b * figA;

                mid.R[idx] = pmR;
                mid.G[idx] = pmG;
                mid.B[idx] = pmB;
                mid.A[idx] = finalA;

                // Soft dark charcoal ambient shadow directly behind the white figure
                float shA = finalA * 0.42f;
                silHalo.R[idx] = SmokeDark.r * shA;
                silHalo.G[idx] = SmokeDark.g * shA;
                silHalo.B[idx] = SmokeDark.b * shA;
                silHalo.A[idx] = shA;
            }
        }

        LayerBuffer blurredSmokeSoft = BlurBuffer(backSmokeSoft, 24);
        LayerBuffer blurredSmokeCrisp = BlurBuffer(backSmokeCrisp, 9);
        LayerBuffer blurredSilHalo = BlurBuffer(silHalo, 16);

        LayerBuffer composed = new LayerBuffer(StudioSize, StudioSize);
        blurredSmokeSoft.CompositeOver(composed);
        blurredSmokeCrisp.CompositeOver(composed);
        blurredSilHalo.CompositeOver(composed);
        mid.CompositeOver(composed);

        Color32[] outPixels = new Color32[OutputSize * OutputSize];
        for (int y = 0; y < OutputSize; y++)
        {
            for (int x = 0; x < OutputSize; x++)
            {
                int i00 = (y * 2) * StudioSize + (x * 2);
                int i10 = i00 + 1;
                int i01 = i00 + StudioSize;
                int i11 = i01 + 1;

                float aSum = composed.A[i00] + composed.A[i10] + composed.A[i01] + composed.A[i11];
                float aAvg = aSum * 0.25f;
                int di = y * OutputSize + x;

                if (aAvg <= 0.002f)
                {
                    outPixels[di] = new Color32(0, 0, 0, 0);
                }
                else
                {
                    float rPremul = (composed.R[i00] + composed.R[i10] + composed.R[i01] + composed.R[i11]) * 0.25f;
                    float gPremul = (composed.G[i00] + composed.G[i10] + composed.G[i01] + composed.G[i11]) * 0.25f;
                    float bPremul = (composed.B[i00] + composed.B[i10] + composed.B[i01] + composed.B[i11]) * 0.25f;
                    float invA = 1f / aAvg;
                    outPixels[di] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(rPremul * invA * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(gPremul * invA * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(bPremul * invA * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(aAvg * 255f), 0, 255)
                    );
                }
            }
        }

        Texture2D outTex = new Texture2D(OutputSize, OutputSize, TextureFormat.RGBA32, false, false);
        try
        {
            outTex.SetPixels32(outPixels);
            outTex.Apply(false, false);
            return outTex.EncodeToPNG();
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(outTex);
        }
    }

    private static void DrawSifuSmokePlumes(LayerBuffer softBuf, LayerBuffer crispBuf, StrikeAnchors a, SkillShotSpec shot)
    {
        Vector2 center = a.Center;
        Vector2 sp = new Vector2(
            Mathf.Clamp(a.StrikePoint.x, StudioSize * 0.14f, StudioSize * 0.86f),
            Mathf.Clamp(a.StrikePoint.y, StudioSize * 0.14f, StudioSize * 0.86f));
        Vector2 dir = a.StrikeDir.sqrMagnitude > 0.01f ? a.StrikeDir.normalized : Vector2.right;
        Vector2 trail = -dir;
        Vector2 perp = new Vector2(-dir.y, dir.x);

        // Soft charcoal backdrop wash centered behind the fighter
        DrawRadialGlow(softBuf, center + trail * (StudioSize * 0.04f), StudioSize * 0.40f,
            WithAlpha(SmokeDark, 0.72f), WithAlpha(SmokeMid, 0.24f));

        switch (shot.Kind)
        {
            case SkillShotKind.FiveInchPunch:
            {
                // Smoky ink plumes rushing backward from the punch & subtle mist puff ahead of knuckles
                for (int s = 0; s < 6; s++)
                {
                    float offset = (s - 2.5f) * StudioSize * 0.056f;
                    float curve = (s - 2.5f) * StudioSize * 0.025f;
                    Vector2 p0 = sp + perp * (offset * 0.45f) + trail * (StudioSize * 0.02f);
                    Vector2 p1 = center + perp * offset + trail * (StudioSize * (0.20f + (s % 2) * 0.05f));
                    Vector2 p2 = center + perp * (offset + curve) + trail * (StudioSize * (0.38f + (s % 3) * 0.04f));
                    var plume = SampleQuadBezier(p0, p1, p2, 32);
                    Color col = s % 2 == 0 ? WithAlpha(SmokeDark, 0.62f) : WithAlpha(SmokeMid, 0.48f);
                    LayerBuffer target = s < 3 ? crispBuf : softBuf;
                    DrawSmoothBrushRibbon(target, plume, t => StudioSize * (0.040f - t * 0.032f) * Mathf.Sin(Mathf.Pow(t, 0.55f) * Mathf.PI), col, 110 + s, 0.22f);
                }
                DrawRadialGlow(softBuf, sp + dir * (StudioSize * 0.055f), StudioSize * 0.13f,
                    WithAlpha(SmokeLight, 0.42f), WithAlpha(SmokeMid, 0.12f));
                break;
            }

            case SkillShotKind.CrescentKick:
            {
                // Sweeping curved smoky ink-wash swirl trailing behind the spinning kick
                Vector2 swirlCenter = center;
                float footAngle = Mathf.Atan2(sp.y - swirlCenter.y, sp.x - swirlCenter.x) * Mathf.Rad2Deg;
                for (int s = 0; s < 5; s++)
                {
                    float rad = StudioSize * (0.21f + s * 0.045f);
                    float span = 145f + s * 18f;
                    var arc = SampleArc(swirlCenter, rad, rad * 0.88f, footAngle - span, footAngle + 15f, 48, 0f);
                    Color col = s % 2 == 0 ? WithAlpha(SmokeDark, 0.60f) : WithAlpha(SmokeMid, 0.44f);
                    LayerBuffer target = s < 2 ? crispBuf : softBuf;
                    DrawSmoothBrushRibbon(target, arc, t => StudioSize * (0.012f + t * 0.034f) * Mathf.Sin(t * Mathf.PI), col, 210 + s, 0.24f);
                }
                break;
            }

            case SkillShotKind.ChargeFist:
            {
                // Heavy diagonal smoky wash streaks streaming back from shoulder & fist
                for (int s = 0; s < 7; s++)
                {
                    float offset = (s - 3f) * StudioSize * 0.052f;
                    Vector2 p0 = sp + perp * (offset * 0.4f);
                    Vector2 p1 = center + perp * (offset * 0.9f) + trail * (StudioSize * 0.18f);
                    Vector2 p2 = center + perp * (offset * 1.25f) + trail * (StudioSize * (0.36f + (s % 2) * 0.07f));
                    var plume = SampleQuadBezier(p0, p1, p2, 32);
                    Color col = s % 2 == 0 ? WithAlpha(SmokeDark, 0.64f) : WithAlpha(SmokeMid, 0.50f);
                    LayerBuffer target = s % 3 == 0 ? crispBuf : softBuf;
                    DrawSmoothBrushRibbon(target, plume, t => StudioSize * (0.044f - t * 0.036f) * Mathf.Sin(Mathf.Pow(t, 0.5f) * Mathf.PI), col, 310 + s, 0.25f);
                }
                break;
            }

            case SkillShotKind.JumpingUppercut:
            {
                // Soaring upward smoky ink wisps billowing downward/behind the leaping uppercut
                for (int s = 0; s < 6; s++)
                {
                    float xOff = (s - 2.5f) * StudioSize * 0.062f;
                    Vector2 p0 = new Vector2(sp.x + xOff * 0.4f, Mathf.Min(StudioSize * 0.84f, sp.y + StudioSize * 0.02f));
                    Vector2 p1 = new Vector2(center.x + xOff * 1.1f + Mathf.Sin(s) * StudioSize * 0.04f, center.y);
                    Vector2 p2 = new Vector2(center.x + xOff * 1.4f, StudioSize * (0.12f + (s % 2) * 0.06f));
                    var plume = SampleQuadBezier(p0, p1, p2, 34);
                    Color col = s % 2 == 0 ? WithAlpha(SmokeDark, 0.62f) : WithAlpha(SmokeMid, 0.46f);
                    LayerBuffer target = s < 3 ? crispBuf : softBuf;
                    DrawSmoothBrushRibbon(target, plume, t => StudioSize * (0.042f - t * 0.028f) * Mathf.Sin(t * Mathf.PI), col, 410 + s, 0.24f);
                }
                break;
            }

            case SkillShotKind.WebsterSideKick:
            {
                // Sleek diagonal wind-swept smoky ink streaks trailing behind flying side kick
                for (int s = 0; s < 6; s++)
                {
                    float offset = (s - 2.5f) * StudioSize * 0.058f;
                    Vector2 p0 = sp + perp * (offset * 0.35f) + trail * (StudioSize * 0.04f);
                    Vector2 p1 = center + perp * (offset * 0.95f) + trail * (StudioSize * 0.20f);
                    Vector2 p2 = center + perp * (offset * 1.25f) + trail * (StudioSize * (0.39f + (s % 2) * 0.05f));
                    var plume = SampleQuadBezier(p0, p1, p2, 32);
                    Color col = s % 2 == 0 ? WithAlpha(SmokeDark, 0.62f) : WithAlpha(SmokeLight, 0.42f);
                    LayerBuffer target = s % 2 == 0 ? crispBuf : softBuf;
                    DrawSmoothBrushRibbon(target, plume, t => StudioSize * (0.038f - t * 0.030f) * Mathf.Sin(t * Mathf.PI), col, 510 + s, 0.20f);
                }
                break;
            }

            case SkillShotKind.SuperBlast:
            {
                // Billowing curved Qi smoke arcs rising & sweeping outward behind dual-palm blast stance
                for (int s = 0; s < 6; s++)
                {
                    float side = s < 3 ? -1f : 1f;
                    int idx = s % 3;
                    float spread = (idx - 1f) * StudioSize * 0.085f;
                    Vector2 p0 = center + new Vector2(side * StudioSize * 0.04f, -StudioSize * 0.04f + spread * 0.3f);
                    Vector2 p1 = center + new Vector2(side * StudioSize * (0.20f + idx * 0.04f), StudioSize * (0.06f + idx * 0.05f));
                    Vector2 p2 = center + new Vector2(side * StudioSize * (0.34f + idx * 0.03f), StudioSize * (0.24f - idx * 0.14f));
                    var plume = SampleQuadBezier(p0, p1, p2, 34);
                    Color col = idx % 2 == 0 ? WithAlpha(SmokeDark, 0.58f) : WithAlpha(SmokeMid, 0.44f);
                    LayerBuffer target = idx == 0 ? crispBuf : softBuf;
                    DrawSmoothBrushRibbon(target, plume, t => StudioSize * (0.018f + 0.034f * Mathf.Sin(t * Mathf.PI)), col, 610 + s, 0.24f);
                }
                break;
            }
        }
    }

    private static List<Vector2> SampleQuadBezier(Vector2 p0, Vector2 p1, Vector2 p2, int steps)
    {
        var pts = new List<Vector2>(steps + 1);
        for (int i = 0; i <= steps; i++)
        {
            float t = (float)i / steps;
            float u = 1f - t;
            pts.Add(u * u * p0 + 2f * u * t * p1 + t * t * p2);
        }
        return pts;
    }

    // =========================================================================
    //  Low-level Smooth Polygon & Anti-Aliased Raster Helpers
    // =========================================================================

    private static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));

    private static float Hash(int n)
    {
        n = (n << 13) ^ n;
        return 1f - ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 1073741824f;
    }

    private static float Noise1D(float x, int seed)
    {
        int i = Mathf.FloorToInt(x);
        float f = x - i;
        f = f * f * (3f - 2f * f);
        float a = Hash(i + seed * 1013);
        float b = Hash(i + 1 + seed * 1013);
        return a + (b - a) * f;
    }

    private static List<Vector2> SampleArc(Vector2 center, float rx, float ry, float startDeg, float endDeg, int steps, float rotDeg)
    {
        var pts = new List<Vector2>(steps + 1);
        float rad = rotDeg * Mathf.Deg2Rad;
        float cosR = Mathf.Cos(rad), sinR = Mathf.Sin(rad);
        for (int i = 0; i <= steps; i++)
        {
            float t = (float)i / steps;
            float ang = Mathf.Lerp(startDeg, endDeg, t) * Mathf.Deg2Rad;
            float lx = Mathf.Cos(ang) * rx;
            float ly = Mathf.Sin(ang) * ry;
            pts.Add(new Vector2(center.x + lx * cosR - ly * sinR, center.y + lx * sinR + ly * cosR));
        }
        return pts;
    }

    private static void DrawRadialGlow(LayerBuffer buf, Vector2 c, float radius, Color inner, Color mid)
    {
        int minX = Mathf.Max(0, Mathf.FloorToInt(c.x - radius));
        int maxX = Mathf.Min(buf.W - 1, Mathf.CeilToInt(c.x + radius));
        int minY = Mathf.Max(0, Mathf.FloorToInt(c.y - radius));
        int maxY = Mathf.Min(buf.H - 1, Mathf.CeilToInt(c.y + radius));
        float invR = 1f / Mathf.Max(1f, radius);

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float d = Mathf.Sqrt((x - c.x) * (x - c.x) + (y - c.y) * (y - c.y)) * invR;
                if (d >= 1f) continue;
                float falloff = Mathf.Pow(1f - d, 2.0f);
                Color col = d < 0.45f ? Color.Lerp(inner, mid, d / 0.45f) : Color.Lerp(mid, new Color(mid.r, mid.g, mid.b, 0f), (d - 0.45f) / 0.55f);
                float a = col.a * falloff;
                buf.BlendPixel(x, y, col.r * a, col.g * a, col.b * a, a);
            }
        }
    }

    // Silky-smooth continuous ribbon polygon (zero overlapping joint circles/beading!)
    private static void DrawSmoothBrushRibbon(LayerBuffer buf, List<Vector2> pts, Func<float, float> widthFn, Color col, int seed, float roughAmp)
    {
        if (pts == null || pts.Count < 2) return;
        int n = pts.Count;
        Vector2[] left = new Vector2[n];
        Vector2[] right = new Vector2[n];

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / (n - 1);
            Vector2 prev = pts[Mathf.Max(0, i - 1)];
            Vector2 next = pts[Mathf.Min(n - 1, i + 1)];
            Vector2 tan = next - prev;
            float len = tan.magnitude;
            if (len < 0.0001f) tan = Vector2.right;
            else tan /= len;
            Vector2 norm = new Vector2(-tan.y, tan.x);

            float baseW = Mathf.Max(0.25f, widthFn(t));
            float nL = 1f + roughAmp * Noise1D(t * 14f, seed);
            float nR = 1f + roughAmp * Noise1D(t * 14f, seed + 77);
            left[i]  = pts[i] + norm * (baseW * nL);
            right[i] = pts[i] - norm * (baseW * nR);
        }

        // Rasterize quad strip cleanly without double-blending overlapping joints (coverage buffer)
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        for (int i = 0; i < n; i++)
        {
            minX = Mathf.Min(minX, left[i].x, right[i].x);
            maxX = Mathf.Max(maxX, left[i].x, right[i].x);
            minY = Mathf.Min(minY, left[i].y, right[i].y);
            maxY = Mathf.Max(maxY, left[i].y, right[i].y);
        }

        int x0 = Mathf.Max(0, Mathf.FloorToInt(minX - 2f));
        int x1 = Mathf.Min(buf.W - 1, Mathf.CeilToInt(maxX + 2f));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(minY - 2f));
        int y1 = Mathf.Min(buf.H - 1, Mathf.CeilToInt(maxY + 2f));
        int bw = x1 - x0 + 1;
        int bh = y1 - y0 + 1;
        if (bw <= 0 || bh <= 0) return;

        float[] cov = new float[bw * bh];
        for (int i = 0; i < n - 1; i++)
        {
            Vector2[] quad = { left[i], left[i + 1], right[i + 1], right[i] };
            float qMinX = Mathf.Min(quad[0].x, quad[1].x, quad[2].x, quad[3].x);
            float qMaxX = Mathf.Max(quad[0].x, quad[1].x, quad[2].x, quad[3].x);
            float qMinY = Mathf.Min(quad[0].y, quad[1].y, quad[2].y, quad[3].y);
            float qMaxY = Mathf.Max(quad[0].y, quad[1].y, quad[2].y, quad[3].y);

            int qx0 = Mathf.Max(x0, Mathf.FloorToInt(qMinX - 1.5f));
            int qx1 = Mathf.Min(x1, Mathf.CeilToInt(qMaxX + 1.5f));
            int qy0 = Mathf.Max(y0, Mathf.FloorToInt(qMinY - 1.5f));
            int qy1 = Mathf.Min(y1, Mathf.CeilToInt(qMaxY + 1.5f));

            for (int y = qy0; y <= qy1; y++)
            {
                for (int x = qx0; x <= qx1; x++)
                {
                    float c = SampleQuadCoverage(x + 0.5f, y + 0.5f, quad);
                    if (c > 0f)
                    {
                        int ci = (y - y0) * bw + (x - x0);
                        if (c > cov[ci]) cov[ci] = c; // Max prevents ANY seam/joint doubling!
                    }
                }
            }
        }

        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                float c = cov[(y - y0) * bw + (x - x0)];
                if (c > 0.001f)
                {
                    float pa = col.a * c;
                    buf.BlendPixel(x, y, col.r * pa, col.g * pa, col.b * pa, pa);
                }
            }
        }
    }

    private static float SampleQuadCoverage(float px, float py, Vector2[] quad)
    {
        if (PointInPolygon(px, py, quad)) return 1f;
        float minDist = float.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            float d = DistanceToSegment(px, py, quad[i], quad[(i + 1) & 3]);
            if (d < minDist) minDist = d;
        }
        return Mathf.Clamp01(1.1f - minDist);
    }

    private static float DistanceToSegment(float px, float py, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 0.0001f) return Vector2.Distance(new Vector2(px, py), a);
        float t = Mathf.Clamp01(((px - a.x) * ab.x + (py - a.y) * ab.y) / lenSq);
        float dx = px - (a.x + ab.x * t);
        float dy = py - (a.y + ab.y * t);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    private static void DrawTaperedSegment(LayerBuffer buf, Vector2 a, Vector2 b, float wa, float wb, Color col)
    {
        float maxW = Mathf.Max(wa, wb) + 2f;
        int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - maxW));
        int maxX = Mathf.Min(buf.W - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + maxW));
        int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - maxW));
        int maxY = Mathf.Min(buf.H - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + maxW));

        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 0.0001f) return;

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                Vector2 ap = new Vector2(x - a.x, y - a.y);
                float t = Mathf.Clamp01(Vector2.Dot(ap, ab) / lenSq);
                Vector2 closest = a + ab * t;
                float dist = Vector2.Distance(new Vector2(x, y), closest);
                float w = Mathf.Lerp(wa, wb, t);
                float cov = Mathf.Clamp01(w + 0.75f - dist);
                if (cov > 0.001f)
                {
                    float pa = col.a * cov;
                    buf.BlendPixel(x, y, col.r * pa, col.g * pa, col.b * pa, pa);
                }
            }
        }
    }

    private static void DrawLineGlow(LayerBuffer buf, Vector2 a, Vector2 b, float width, Color col)
    {
        DrawTaperedSegment(buf, a, b, width, width, col);
    }

    private static void DrawDiamondStar(LayerBuffer fg, LayerBuffer glow, Vector2 c, float rx, float ry, Color glowCol, Color coreCol)
    {
        Vector2[] star =
        {
            new Vector2(c.x, c.y + ry),
            new Vector2(c.x + rx * 0.17f, c.y + ry * 0.17f),
            new Vector2(c.x + rx, c.y),
            new Vector2(c.x + rx * 0.17f, c.y - ry * 0.17f),
            new Vector2(c.x, c.y - ry),
            new Vector2(c.x - rx * 0.17f, c.y - ry * 0.17f),
            new Vector2(c.x - rx, c.y),
            new Vector2(c.x - rx * 0.17f, c.y + ry * 0.17f)
        };
        DrawPolygon(glow, star, glowCol);
        DrawPolygon(fg, star, coreCol);
    }

    private static void DrawPolygon(LayerBuffer buf, Vector2[] poly, Color col)
    {
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        for (int i = 0; i < poly.Length; i++)
        {
            if (poly[i].x < minX) minX = poly[i].x;
            if (poly[i].x > maxX) maxX = poly[i].x;
            if (poly[i].y < minY) minY = poly[i].y;
            if (poly[i].y > maxY) maxY = poly[i].y;
        }
        int x0 = Mathf.Max(0, Mathf.FloorToInt(minX - 1));
        int x1 = Mathf.Min(buf.W - 1, Mathf.CeilToInt(maxX + 1));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(minY - 1));
        int y1 = Mathf.Min(buf.H - 1, Mathf.CeilToInt(maxY + 1));

        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                if (PointInPolygon(x + 0.5f, y + 0.5f, poly))
                {
                    float pa = col.a;
                    buf.BlendPixel(x, y, col.r * pa, col.g * pa, col.b * pa, pa);
                }
            }
        }
    }

    private static void DrawPolygonOutline(LayerBuffer buf, Vector2[] poly, float width, Color col)
    {
        for (int i = 0; i < poly.Length; i++)
        {
            DrawLineGlow(buf, poly[i], poly[(i + 1) % poly.Length], width, col);
        }
    }

    private static bool PointInPolygon(float px, float py, Vector2[] poly)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            if (((poly[i].y > py) != (poly[j].y > py)) &&
                (px < (poly[j].x - poly[i].x) * (py - poly[i].y) / (poly[j].y - poly[i].y + 1e-6f) + poly[i].x))
            {
                inside = !inside;
            }
        }
        return inside;
    }

    private static void DrawInkSplatters(LayerBuffer fg, Vector2 origin, float baseDeg, float spreadDeg, int count, float minDistN, float maxDistN, Color col, int seed)
    {
        for (int i = 0; i < count; i++)
        {
            float h1 = (Hash(seed + i * 17) + 1f) * 0.5f;
            float h2 = (Hash(seed + i * 31) + 1f) * 0.5f;
            float h3 = (Hash(seed + i * 53) + 1f) * 0.5f;
            float ang = (baseDeg + (h1 - 0.5f) * spreadDeg) * Mathf.Deg2Rad;
            float dist = StudioSize * Mathf.Lerp(minDistN, maxDistN, h2);
            Vector2 p = origin + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
            float r = StudioSize * (0.0028f + 0.0065f * h3);
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            DrawTaperedSegment(fg, p - dir * r, p + dir * r, r * 0.8f, r * 0.3f, col);
        }
    }

    private static void DrawEmberSparks(LayerBuffer fg, LayerBuffer glow, Vector2 origin, float baseDeg, float spreadDeg, int count, float minDistN, float maxDistN, Color glowCol, Color coreCol, int seed)
    {
        for (int i = 0; i < count; i++)
        {
            float h1 = (Hash(seed + i * 19) + 1f) * 0.5f;
            float h2 = (Hash(seed + i * 41) + 1f) * 0.5f;
            float h3 = (Hash(seed + i * 67) + 1f) * 0.5f;
            float ang = (baseDeg + (h1 - 0.5f) * spreadDeg) * Mathf.Deg2Rad;
            float dist = StudioSize * Mathf.Lerp(minDistN, maxDistN, h2);
            Vector2 p = origin + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
            float len = StudioSize * (0.008f + 0.018f * h3);
            float wid = StudioSize * (0.0020f + 0.0032f * h1);
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            Vector2 perp = new Vector2(-dir.y, dir.x);
            Vector2[] diamond =
            {
                p + dir * len, p + perp * wid, p - dir * (len * 0.6f), p - perp * wid
            };
            DrawPolygon(glow, diamond, glowCol);
            DrawPolygon(fg, diamond, coreCol);
        }
    }

    private static LayerBuffer BlurBuffer(LayerBuffer src, int radius)
    {
        int w = src.W, h = src.H;
        LayerBuffer tmp = new LayerBuffer(w, h);
        LayerBuffer dst = new LayerBuffer(w, h);
        Array.Copy(src.R, dst.R, src.R.Length);
        Array.Copy(src.G, dst.G, src.G.Length);
        Array.Copy(src.B, dst.B, src.B.Length);
        Array.Copy(src.A, dst.A, src.A.Length);

        for (int pass = 0; pass < 2; pass++)
        {
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                float sr = 0, sg = 0, sb = 0, sa = 0;
                int cnt = 0;
                for (int x = 0; x <= Mathf.Min(radius, w - 1); x++)
                {
                    sr += dst.R[row + x]; sg += dst.G[row + x]; sb += dst.B[row + x]; sa += dst.A[row + x]; cnt++;
                }
                for (int x = 0; x < w; x++)
                {
                    float inv = 1f / cnt;
                    tmp.R[row + x] = sr * inv; tmp.G[row + x] = sg * inv; tmp.B[row + x] = sb * inv; tmp.A[row + x] = sa * inv;
                    int addX = x + radius + 1;
                    if (addX < w) { sr += dst.R[row + addX]; sg += dst.G[row + addX]; sb += dst.B[row + addX]; sa += dst.A[row + addX]; cnt++; }
                    int remX = x - radius;
                    if (remX >= 0) { sr -= dst.R[row + remX]; sg -= dst.G[row + remX]; sb -= dst.B[row + remX]; sa -= dst.A[row + remX]; cnt--; }
                }
            }
            for (int x = 0; x < w; x++)
            {
                float sr = 0, sg = 0, sb = 0, sa = 0;
                int cnt = 0;
                for (int y = 0; y <= Mathf.Min(radius, h - 1); y++)
                {
                    int idx = y * w + x;
                    sr += tmp.R[idx]; sg += tmp.G[idx]; sb += tmp.B[idx]; sa += tmp.A[idx]; cnt++;
                }
                for (int y = 0; y < h; y++)
                {
                    int idx = y * w + x;
                    float inv = 1f / cnt;
                    dst.R[idx] = sr * inv; dst.G[idx] = sg * inv; dst.B[idx] = sb * inv; dst.A[idx] = sa * inv;
                    int addY = y + radius + 1;
                    if (addY < h) { int i2 = addY * w + x; sr += tmp.R[i2]; sg += tmp.G[i2]; sb += tmp.B[i2]; sa += tmp.A[i2]; cnt++; }
                    int remY = y - radius;
                    if (remY >= 0) { int i2 = remY * w + x; sr -= tmp.R[i2]; sg -= tmp.G[i2]; sb -= tmp.B[i2]; sa -= tmp.A[i2]; cnt--; }
                }
            }
        }
        return dst;
    }

    public static void RenderNewMcReferenceFromCli()
    {
        GameObject sourceModel = AssetDatabase.LoadAssetAtPath<GameObject>(FallbackModelPath);
        if (sourceModel == null)
        {
            throw new InvalidOperationException("Missing model at " + FallbackModelPath);
        }

        string outDir = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "Logs", "McReference"));
        Directory.CreateDirectory(outDir);

        GameObject clone = null;
        GameObject camObj = null;
        GameObject lightObj = null;
        RenderTexture rt = null;
        Texture2D tex = null;

        try
        {
            clone = UnityEngine.Object.Instantiate(sourceModel, Vector3.zero, Quaternion.identity);
            clone.name = "__NewMcRefClone";
            clone.hideFlags = HideFlags.HideAndDontSave;
            clone.SetActive(true);
            foreach (Transform t in clone.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = IsolatedLayer;
            }

            AnimationClip idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(
                "Assets/Animators/Custom/Zenith_Walk_Flow.anim");
            if (idleClip != null)
            {
                idleClip.SampleAnimation(clone, 0.1f);
            }

            Bounds b = new Bounds(Vector3.up * 0.9f, Vector3.one);
            bool hasBounds = false;
            foreach (Renderer r in clone.GetComponentsInChildren<Renderer>(true))
            {
                if (!hasBounds) { b = r.bounds; hasBounds = true; }
                else b.Encapsulate(r.bounds);
            }

            lightObj = new GameObject("__McRefLight");
            lightObj.hideFlags = HideFlags.HideAndDontSave;
            Light dirLight = lightObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.6f;
            dirLight.color = new Color(1f, 0.97f, 0.92f, 1f);
            lightObj.transform.rotation = Quaternion.Euler(32f, -145f, 0f);

            camObj = new GameObject("__McRefCam");
            camObj.hideFlags = HideFlags.HideAndDontSave;
            Camera cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.17f, 0.20f, 1f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;
            cam.cullingMask = 1 << IsolatedLayer;

            rt = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32);
            tex = new Texture2D(1024, 1024, TextureFormat.RGBA32, false);
            cam.targetTexture = rt;

            Vector3 center = b.center;
            float dist = Mathf.Max(2.8f, b.size.y * 2.15f);

            void Snap(string fileName, Vector3 dirFromCenter)
            {
                cam.transform.position = center + dirFromCenter.normalized * dist;
                cam.transform.LookAt(center, Vector3.up);
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, fileName), tex.EncodeToPNG());
                RenderTexture.active = null;
            }

            Snap("NewMC_Front.png", new Vector3(0f, 0.08f, 1f));
            Snap("NewMC_ThreeQuarter.png", new Vector3(0.55f, 0.12f, 0.85f));
            Snap("NewMC_Back.png", new Vector3(-0.35f, 0.14f, -0.92f));
            Debug.Log("[SkillIconStudioRenderer] Rendered NewMC reference sheets to " + outDir);
        }
        finally
        {
            if (camObj != null) UnityEngine.Object.DestroyImmediate(camObj);
            if (lightObj != null) UnityEngine.Object.DestroyImmediate(lightObj);
            if (clone != null) UnityEngine.Object.DestroyImmediate(clone);
            if (rt != null) UnityEngine.Object.DestroyImmediate(rt);
            if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
