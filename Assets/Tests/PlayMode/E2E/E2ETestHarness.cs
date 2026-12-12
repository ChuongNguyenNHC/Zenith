using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Zenith.E2E
{
    /// <summary>
    /// Shared opaque-box E2E test harness for ZENITH PlayMode suites (Tiers 1–4).
    /// Provides full per-test save, settings, InputSystem, cutscene, and static-service
    /// isolation in [SetUp]/[TearDown], plus compile-safe opaque-box helpers for
    /// scenes, player warping, Bonfire/Waystone interaction, UI/slider/HUD inspection,
    /// localization/font verification, spoiler guards, and trailer MP4 validation.
    /// </summary>
    public abstract class E2ETestBase
    {
        private static readonly Regex ForbiddenStageRegex = new Regex(
            @"\b(?:STAGE|MÀN)\s*(?:1|2|I|II)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly string[] InkSplashKeywords =
        {
            "Ink", "Brush", "Splash", "Wipe", "Sumi"
        };

        private static readonly string[] BonfireObjectKeywords =
        {
            "Bonfire", "Waystone", "Campfire", "ShrineBrazier"
        };

        private static readonly string[] ExcludedUiOrServiceSuffixes =
        {
            "UI", "Panel", "Canvas", "HUD", "Service", "Bootstrap", "Manager", "Director", "Overlay", "Visual", "Test", "Tests"
        };

#if UNITY_EDITOR
        private string previousSavePath;
        private string previousSettingsPath;
        private InputSettings.EditorInputBehaviorInPlayMode prevEditorInputBehavior;
#endif
        private string testSavePath;
        private string testSettingsPath;
        private string previousSettingsJson;
        private bool previousSkipAutoPlay;
        private bool previousSuppressAutoSave;
        private InputSettings.BackgroundBehavior prevBackgroundBehavior;
        private readonly List<Keyboard> trackedSyntheticKeyboards = new List<Keyboard>();
        private ILogHandler previousLogHandler;

        private sealed class McpNoiseFilterLogHandler : ILogHandler
        {
            public readonly ILogHandler Inner;
            public McpNoiseFilterLogHandler(ILogHandler inner) { Inner = inner; }

            public void LogFormat(LogType logType, UnityEngine.Object context, string format, params object[] args)
            {
                if (logType == LogType.Error && format != null)
                {
                    string formatted = (args != null && args.Length > 0) ? string.Format(format, args) : format;
                    if (formatted.IndexOf("McpManagerClientHub", StringComparison.Ordinal) >= 0)
                    {
                        Inner.LogFormat(LogType.Warning, context, "{0}", formatted);
                        return;
                    }
                }
                Inner.LogFormat(logType, context, format, args);
            }

            public void LogException(Exception exception, UnityEngine.Object context)
                => Inner.LogException(exception, context);
        }

        /// <summary>
        /// Override to <c>false</c> in cutscene tests that verify automatic MainMenu intro playback.
        /// </summary>
        protected virtual bool SkipAutoIntro => true;

        /// <summary>
        /// Override to <c>true</c> in tests that want to suppress automatic campaign saves.
        /// </summary>
        protected virtual bool SuppressAutoSave => false;

        /// <summary>
        /// Absolute path to the Unity project root directory (parent of <see cref="Application.dataPath"/>).
        /// </summary>
        public static string ProjectRootPath => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [SetUp]
        public virtual void SetUp()
        {
            if (Debug.unityLogger.logHandler is McpNoiseFilterLogHandler existingFilter)
            {
                previousLogHandler = existingFilter.Inner;
            }
            else
            {
                previousLogHandler = Debug.unityLogger.logHandler;
                Debug.unityLogger.logHandler = new McpNoiseFilterLogHandler(previousLogHandler);
            }

            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;

            previousSkipAutoPlay = IntroCutscenePlayer.SkipAutoPlayForTests;
            IntroCutscenePlayer.SkipAutoPlayForTests = SkipAutoIntro;

            previousSuppressAutoSave = ZenithSaveService.SuppressAutoSaveForTests;
            ZenithSaveService.SuppressAutoSaveForTests = true;

            prevBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;

#if UNITY_EDITOR
            prevEditorInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

            previousSavePath = ZenithSaveService.EditorTestSavePath;
            previousSettingsPath = GameSettingsService.EditorTestSavePath;

            testSavePath = Path.Combine(
                Application.temporaryCachePath,
                "zenith-e2e-save-" + Guid.NewGuid().ToString("N") + ".json");
            testSettingsPath = Path.Combine(
                Application.temporaryCachePath,
                "zenith-e2e-settings-" + Guid.NewGuid().ToString("N") + ".json");

            ZenithSaveService.EditorTestSavePath = testSavePath;
            GameSettingsService.EditorTestSavePath = testSettingsPath;
#endif

            previousSettingsJson = GameSettingsService.Data != null
                ? JsonUtility.ToJson(GameSettingsService.Data)
                : null;
            GameSettingsService.Initialize();
            KeybindRebindService.Restore();

            CloseAllModalsAndPause();

            ZenithSaveService.DeleteSaveForTests();
            ZenithProgressionState.IsCampaignSession = false;
            ZenithProgressionState.Reset(notify: false);
            PlayerInventoryService.ResetToDefaults(notify: false);
            PlayerSkillService.ResetToDefaults(notify: false);

            ZenithSaveService.SuppressAutoSaveForTests = SuppressAutoSave;
        }

        [TearDown]
        public virtual void TearDown()
        {
            ZenithSaveService.SuppressAutoSaveForTests = true;
            KeybindRebindService.Cancel();

            if (IntroCutscenePlayer.ActiveInstance != null && IntroCutscenePlayer.IsPlaying)
            {
                IntroCutscenePlayer.ActiveInstance.SkipForTest();
            }

            CloseAllModalsAndPause();
            RemoveTrackedSyntheticKeyboards();

            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;

            ZenithProgressionState.IsCampaignSession = false;
            ZenithProgressionState.Reset(notify: false);
            PlayerInventoryService.ResetToDefaults(notify: false);
            PlayerSkillService.ResetToDefaults(notify: false);

            ZenithSaveService.DeleteSaveForTests();
            DeleteFileAndSiblings(testSavePath);
            DeleteFileAndSiblings(testSettingsPath);

            if (!string.IsNullOrEmpty(previousSettingsJson))
            {
                if (GameSettingsService.Data == null)
                {
                    GameSettingsService.Initialize();
                }

                if (GameSettingsService.Data != null)
                {
                    JsonUtility.FromJsonOverwrite(previousSettingsJson, GameSettingsService.Data);
                }
            }

            InputSystem.settings.backgroundBehavior = prevBackgroundBehavior;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = prevEditorInputBehavior;
            GameSettingsService.EditorTestSavePath = previousSettingsPath;
            ZenithSaveService.EditorTestSavePath = previousSavePath;
#endif

            GameSettingsService.Apply();
            KeybindRebindService.Restore();

            IntroCutscenePlayer.SkipAutoPlayForTests = previousSkipAutoPlay;
            ZenithSaveService.SuppressAutoSaveForTests = previousSuppressAutoSave;

            if (Debug.unityLogger.logHandler is McpNoiseFilterLogHandler filter)
            {
                Debug.unityLogger.logHandler = filter.Inner ?? previousLogHandler;
            }
        }

        // =====================================================================
        // Scene & Player Helpers
        // =====================================================================

        /// <summary>
        /// Loads <paramref name="sceneName"/> cleanly in single mode, waits for readiness,
        /// synchronizes physics transforms, and optionally bypasses boss cinematics.
        /// </summary>
        public IEnumerator LoadSceneAndWaitAsync(
            string sceneName,
            bool bypassBossCinematic = true,
            float timeoutSec = 35f)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(sceneName), "Scene name must not be empty.");
            Time.timeScale = 1f;

            float deadline = Time.realtimeSinceStartup + Mathf.Max(1f, timeoutSec);
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            Assert.IsNotNull(loadOp, $"Failed to start loading scene '{sceneName}'.");

            while (!loadOp.isDone && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsTrue(loadOp.isDone, $"Timed out loading scene '{sceneName}' after {timeoutSec:0.##}s.");
            Assert.AreEqual(sceneName, SceneManager.GetActiveScene().name,
                $"Expected active scene '{sceneName}', got '{SceneManager.GetActiveScene().name}'.");

            yield return null;
            Physics.SyncTransforms();

            if (bypassBossCinematic)
            {
                var director = UnityEngine.Object.FindAnyObjectByType<BossCinematicDirector>();
                if (director != null)
                {
                    director.BypassForCombatTests();
                }
            }

            bool expectPlayer = !string.Equals(sceneName, "MainMenu", StringComparison.OrdinalIgnoreCase);
            while (Time.realtimeSinceStartup < deadline)
            {
                bool hasCam = Camera.main != null;
                bool hasPlayer = !expectPlayer || FindPlayer() != null;
                if (hasCam && hasPlayer)
                {
                    break;
                }

                yield return null;
            }

            Assert.IsNotNull(Camera.main, $"Camera.main not ready in scene '{sceneName}'.");
            if (expectPlayer)
            {
                Assert.IsNotNull(FindPlayer(), $"PlayerController not found in scene '{sceneName}'.");
            }

            if (bypassBossCinematic)
            {
                var director = UnityEngine.Object.FindAnyObjectByType<BossCinematicDirector>();
                if (director != null)
                {
                    director.BypassForCombatTests();
                }
            }

            yield return null;
            Physics.SyncTransforms();
        }

        /// <summary>
        /// Returns the active <see cref="PlayerController"/> in the loaded scene, or null.
        /// </summary>
        public static PlayerController FindPlayer()
        {
            return UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        }

        /// <summary>
        /// Safely teleports <paramref name="player"/> by temporarily disabling its
        /// <see cref="CharacterController"/> and calling <see cref="Physics.SyncTransforms"/>.
        /// </summary>
        public static void WarpPlayer(PlayerController player, Vector3 worldPos, Quaternion? rot = null)
        {
            Assert.IsNotNull(player, "WarpPlayer requires a non-null PlayerController.");

            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;

            player.transform.position = worldPos;
            if (rot.HasValue)
            {
                player.transform.rotation = rot.Value;
            }

            if (cc != null) cc.enabled = true;
            Physics.SyncTransforms();
        }

        /// <summary>
        /// Resolves a valid world-space position inside Stage 2 Zone 1..6 using
        /// <see cref="Stage2ZoneManifest.Zones"/> and active terrain/ground height
        /// (never the (0,0,0) Zone container Transform).
        /// </summary>
        public static Vector3 GetStage2ZoneWorldPos(int zoneIndex1Based)
        {
            Assert.GreaterOrEqual(zoneIndex1Based, 1, "Stage 2 zone index is 1-based (1..6).");
            Assert.LessOrEqual(zoneIndex1Based, Stage2ZoneManifest.Zones.Length,
                $"Stage 2 zone index must be <= {Stage2ZoneManifest.Zones.Length}.");

            Stage2ZoneManifest.ZoneSpec spec = Stage2ZoneManifest.Zones[zoneIndex1Based - 1];
            float y = spec.TargetY;

            var terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                float terrainY = terrain.SampleHeight(new Vector3(spec.CenterXZ.x, 0f, spec.CenterXZ.y))
                                 + terrain.transform.position.y;
                y = terrainY;
            }

            Vector3 rayOrigin = new Vector3(spec.CenterXZ.x, Mathf.Max(y, spec.TargetY) + 18f, spec.CenterXZ.y);
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 45f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.point.y >= y - 0.5f && hit.point.y <= spec.TargetY + 12f)
                {
                    y = hit.point.y;
                }
            }

            return new Vector3(spec.CenterXZ.x, y + 0.2f, spec.CenterXZ.y);
        }

        /// <summary>
        /// Polls <paramref name="predicate"/> in unscaled real time until true or <paramref name="timeoutSec"/> expires.
        /// Fails the test with <paramref name="failureMessage"/> on timeout.
        /// </summary>
        public static IEnumerator WaitRealtimeUntil(
            Func<bool> predicate,
            float timeoutSec,
            string failureMessage = null)
        {
            Assert.IsNotNull(predicate, "WaitRealtimeUntil predicate must not be null.");
            float deadline = Time.realtimeSinceStartup + Mathf.Max(0.05f, timeoutSec);
            while (!predicate() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsTrue(
                predicate(),
                failureMessage ?? $"Condition timed out after {timeoutSec:0.##}s.");
        }

        /// <summary>
        /// Simulates a synthetic Input System key press and release using a temporary
        /// <see cref="Keyboard"/> device with guaranteed cleanup.
        /// </summary>
        public IEnumerator PressKeyAsync(Key key, float holdSeconds = 0.05f)
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            trackedSyntheticKeyboards.Add(keyboard);
            try
            {
                keyboard.MakeCurrent();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                InputSystem.Update();

                float releaseAt = Time.realtimeSinceStartup + Mathf.Max(0f, holdSeconds);
                yield return null;
                while (Time.realtimeSinceStartup < releaseAt)
                {
                    yield return null;
                }

                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
                yield return null;
            }
            finally
            {
                trackedSyntheticKeyboards.Remove(keyboard);
                if (keyboard != null && keyboard.added)
                {
                    InputSystem.RemoveDevice(keyboard);
                }
            }
        }

        // =====================================================================
        // Opaque-Box Bonfire / Waystone Helpers
        // =====================================================================

        /// <summary>
        /// Finds the nearest world-space Bonfire/Waystone <see cref="MonoBehaviour"/>
        /// within <paramref name="maxRadius"/> meters of <paramref name="pos"/>.
        /// </summary>
        public static Component FindBonfireComponentNear(Vector3 pos, float maxRadius = 15f)
        {
            var behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
            Component best = null;
            float bestDistSq = maxRadius * maxRadius;

            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null || !mb.isActiveAndEnabled) continue;
                if (mb.transform is RectTransform) continue;

                string typeName = mb.GetType().Name;
                if (IsExcludedUiOrServiceType(typeName)) continue;

                string goName = mb.gameObject.name;
                bool typeMatches = ContainsIgnoreCase(typeName, "Bonfire") || ContainsIgnoreCase(typeName, "Waystone");
                bool objectWithBonfireComp = ContainsAnyIgnoreCase(goName, BonfireObjectKeywords) &&
                                             (typeMatches ||
                                              ContainsIgnoreCase(typeName, "Checkpoint") ||
                                              ContainsIgnoreCase(typeName, "Shrine") ||
                                              ContainsIgnoreCase(typeName, "Campfire"));

                if (!typeMatches && !objectWithBonfireComp) continue;

                float distSq = (mb.transform.position - pos).sqrMagnitude;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    best = mb;
                }
            }

            return best;
        }

        /// <summary>
        /// Finds all active world-space Bonfire/Waystone components in the current scene.
        /// </summary>
        public static List<Component> FindAllBonfiresInScene()
        {
            var results = new List<Component>();
            var seenObjects = new HashSet<GameObject>();
            var behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);

            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null || !mb.isActiveAndEnabled) continue;
                if (mb.transform is RectTransform) continue;

                string typeName = mb.GetType().Name;
                if (IsExcludedUiOrServiceType(typeName)) continue;

                bool matches = ContainsIgnoreCase(typeName, "Bonfire") || ContainsIgnoreCase(typeName, "Waystone");
                if (!matches) continue;

                if (seenObjects.Add(mb.gameObject))
                {
                    results.Add(mb);
                }
            }

            return results;
        }

        /// <summary>
        /// Verifies that <paramref name="go"/> contains non-empty 3D renderer geometry,
        /// an active/emitting <see cref="ParticleSystem"/>, and an enabled <see cref="Light"/>.
        /// </summary>
        public static bool HasInkAndEmberBonfireVisuals(GameObject go)
        {
            if (go == null) return false;

            bool hasValidMesh = false;
            var meshRenderers = go.GetComponentsInChildren<MeshRenderer>(false);
            for (int i = 0; i < meshRenderers.Length; i++)
            {
                MeshRenderer mr = meshRenderers[i];
                if (mr == null || !mr.enabled || !mr.gameObject.activeInHierarchy) continue;

                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0 && mr.sharedMaterial != null)
                {
                    Shader shader = mr.sharedMaterial.shader;
                    if (shader != null && shader.name != "Hidden/InternalErrorShader")
                    {
                        hasValidMesh = true;
                        break;
                    }
                }
            }

            if (!hasValidMesh)
            {
                var skinnedRenderers = go.GetComponentsInChildren<SkinnedMeshRenderer>(false);
                for (int i = 0; i < skinnedRenderers.Length; i++)
                {
                    SkinnedMeshRenderer smr = skinnedRenderers[i];
                    if (smr != null && smr.enabled && smr.gameObject.activeInHierarchy &&
                        smr.sharedMesh != null && smr.sharedMesh.vertexCount > 0 && smr.sharedMaterial != null)
                    {
                        hasValidMesh = true;
                        break;
                    }
                }
            }

            bool hasActiveParticles = false;
            var particles = go.GetComponentsInChildren<ParticleSystem>(false);
            for (int i = 0; i < particles.Length; i++)
            {
                ParticleSystem ps = particles[i];
                if (ps == null || !ps.gameObject.activeInHierarchy) continue;
                if (ps.isPlaying || ps.isEmitting || ps.emission.enabled)
                {
                    hasActiveParticles = true;
                    break;
                }
            }

            bool hasActiveLight = false;
            var lights = go.GetComponentsInChildren<Light>(false);
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                if (l != null && l.enabled && l.gameObject.activeInHierarchy && l.intensity > 0f)
                {
                    hasActiveLight = true;
                    break;
                }
            }

            return hasValidMesh && hasActiveParticles && hasActiveLight;
        }

        /// <summary>
        /// Moves <paramref name="player"/> adjacent to <paramref name="bonfireGo"/> if needed
        /// and interacts via <see cref="Key.E"/>, <see cref="Key.F"/>, or public interaction
        /// methods via reflection if the Waystone prompt/UI does not respond to key events.
        /// </summary>
        public IEnumerator InteractWithBonfireAsync(PlayerController player, GameObject bonfireGo)
        {
            if (player == null) player = FindPlayer();
            Assert.IsNotNull(player, "InteractWithBonfireAsync requires a valid PlayerController.");
            Assert.IsNotNull(bonfireGo, "InteractWithBonfireAsync requires a valid bonfire GameObject.");

            Vector3 bonfirePos = bonfireGo.transform.position;
            float horizontalDist = Vector2.Distance(
                new Vector2(player.transform.position.x, player.transform.position.z),
                new Vector2(bonfirePos.x, bonfirePos.z));

            if (horizontalDist > 2.0f)
            {
                Vector3 away = player.transform.position - bonfirePos;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f)
                {
                    away = -bonfireGo.transform.forward;
                    away.y = 0f;
                }
                if (away.sqrMagnitude < 0.01f)
                {
                    away = Vector3.back;
                }

                away.Normalize();
                Vector3 targetPos = bonfirePos + away * 1.4f;
                targetPos.y = bonfirePos.y + 0.1f;
                Quaternion lookRot = Quaternion.LookRotation(-away, Vector3.up);
                WarpPlayer(player, targetPos, lookRot);
                yield return null;
                yield return null;
            }

            Component bonfireComp = FindBonfireComponentNear(bonfirePos, 4f);
            float hpBefore = player.Health != null ? player.Health.HP : 0f;
            float structBefore = player.Structure;
            bool wasActivated = TryGetBoolMember(bonfireComp, "IsActivated", out bool act0) && act0 ||
                                TryGetBoolMember(bonfireComp, "IsUnlocked", out bool unl0) && unl0 ||
                                TryGetBoolMember(bonfireComp, "IsLit", out bool lit0) && lit0;

            yield return PressKeyAsync(Key.E, 0.08f);
            yield return null;
            yield return null;

            if (FindWaystoneTeleportUI() != null)
            {
                yield break;
            }

            if (MasterNpcDialogueUI.IsOpen)
            {
                foreach (var dialogue in UnityEngine.Object.FindObjectsByType<MasterNpcDialogueUI>(FindObjectsInactive.Include))
                {
                    dialogue.CloseDialogue();
                }
                yield return null;
            }

            bool interactedAfterE = HasBonfireStateChanged(player, bonfireComp, hpBefore, structBefore, wasActivated);
            if (interactedAfterE)
            {
                yield break;
            }

            // Try Key.F only if Slot 2 (F) has no skill equipped or if prompt/input binds F
            if (PlayerSkillService.GetSkillInSlot(1) == null)
            {
                yield return PressKeyAsync(Key.F, 0.08f);
                yield return null;
                yield return null;

                if (FindWaystoneTeleportUI() != null ||
                    HasBonfireStateChanged(player, bonfireComp, hpBefore, structBefore, wasActivated))
                {
                    yield break;
                }
            }

            if (bonfireComp != null)
            {
                string[] methodNames = { "Interact", "TryInteract", "Activate", "Rest" };
                for (int i = 0; i < methodNames.Length; i++)
                {
                    string m = methodNames[i];
                    if (TryInvokeComponentInteract(bonfireComp, m, player))
                    {
                        yield return null;
                        yield return null;
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Finds the active Waystone fast-travel / teleport UI panel or root Canvas, or null if closed.
        /// </summary>
        public static GameObject FindWaystoneTeleportUI()
        {
            var behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null || !mb.isActiveAndEnabled) continue;

                string typeName = mb.GetType().Name;
                bool isWaystoneUiType =
                    (ContainsIgnoreCase(typeName, "Waystone") || ContainsIgnoreCase(typeName, "BonfireTeleport")) &&
                    (ContainsIgnoreCase(typeName, "UI") ||
                     ContainsIgnoreCase(typeName, "Menu") ||
                     ContainsIgnoreCase(typeName, "Panel") ||
                     ContainsIgnoreCase(typeName, "Teleport"));

                if (!isWaystoneUiType) continue;

                if (TryGetBoolMember(mb, "IsOpen", out bool isOpen) && !isOpen) continue;
                if (TryGetBoolMember(mb, "Visible", out bool visible) && !visible) continue;

                var cg = mb.GetComponent<CanvasGroup>();
                if (cg != null && cg.alpha <= 0.05f) continue;

                return mb.gameObject;
            }

            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude);
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas canvas = canvases[i];
                if (canvas == null || !canvas.isActiveAndEnabled || canvas.renderMode == RenderMode.WorldSpace) continue;

                var cg = canvas.GetComponent<CanvasGroup>();
                if (cg != null && cg.alpha <= 0.05f) continue;

                if (ContainsIgnoreCase(canvas.gameObject.name, "Waystone") ||
                    ContainsIgnoreCase(canvas.gameObject.name, "Teleport"))
                {
                    var buttons = canvas.GetComponentsInChildren<Button>(false);
                    if (buttons != null && buttons.Length > 0)
                    {
                        return canvas.gameObject;
                    }
                }

                var texts = canvas.GetComponentsInChildren<TMP_Text>(false);
                for (int t = 0; t < texts.Length; t++)
                {
                    TMP_Text tmp = texts[t];
                    if (tmp == null || string.IsNullOrEmpty(tmp.text)) continue;

                    if (ContainsIgnoreCase(tmp.text, "Waystone") ||
                        ContainsIgnoreCase(tmp.text, "Teleport") ||
                        ContainsIgnoreCase(tmp.text, "Dịch chuyển"))
                    {
                        var buttons = canvas.GetComponentsInChildren<Button>(false);
                        if (buttons != null && buttons.Length > 0)
                        {
                            return canvas.gameObject;
                        }
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Invokes a method on <c>BonfireCheckpointService</c> via reflection without
        /// compile-time coupling to M1 types. Supports static methods and singleton <c>Instance</c>.
        /// </summary>
        public static bool TryInvokeBonfireServiceMethod(
            string methodName,
            out object result,
            params object[] args)
        {
            result = null;
            if (string.IsNullOrEmpty(methodName)) return false;

            Type serviceType = FindRuntimeTypeByName("BonfireCheckpointService");
            if (serviceType == null) return false;

            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic |
                                       BindingFlags.Static | BindingFlags.Instance;
            MethodInfo[] methods = serviceType.GetMethods(flags);

            object instance = null;
            bool instanceResolved = false;

            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo m = methods[i];
                if (!string.Equals(m.Name, methodName, StringComparison.Ordinal)) continue;

                ParameterInfo[] parameters = m.GetParameters();
                object[] invokeArgs;
                if (!TryBindArguments(parameters, args, out invokeArgs)) continue;

                object target = null;
                if (!m.IsStatic)
                {
                    if (!instanceResolved)
                    {
                        instance = ResolveSingletonInstance(serviceType);
                        instanceResolved = true;
                    }

                    if (instance == null) continue;
                    target = instance;
                }

                result = m.Invoke(target, invokeArgs);
                CopyOutArgumentsBack(parameters, invokeArgs, args);
                return true;
            }

            return false;
        }

        // =====================================================================
        // Opaque-Box UI, Slider, Skill HUD, Localization, Cutscene & R5 Helpers
        // =====================================================================

        /// <summary>
        /// Returns true if <paramref name="c"/> matches legacy ForgedGold (<c>#E5A93C</c>)
        /// or warm orange border hues.
        /// </summary>
        public static bool IsGoldOrOrangeColor(Color c)
        {
            return c.a > 0.05f && c.r > 0.75f && c.g >= 0.48f && c.g <= 0.78f && c.b < 0.40f;
        }

        /// <summary>
        /// Returns true if <paramref name="c"/> is a transparent Ink &amp; Ember obsidian black.
        /// </summary>
        public static bool IsTransparentBlackColor(Color c)
        {
            return c.r < 0.14f && c.g < 0.14f && c.b < 0.16f && c.a >= 0.35f && c.a <= 0.95f;
        }

        /// <summary>
        /// Checks whether <paramref name="g"/> uses an ink/brush/splash/wipe sprite or shader.
        /// </summary>
        public static bool HasInkSplashVisual(Graphic g)
        {
            if (g == null) return false;

            Material mat = g.materialForRendering != null ? g.materialForRendering : g.material;
            if (mat != null)
            {
                if (ContainsAnyIgnoreCase(mat.name, InkSplashKeywords)) return true;
                if (mat.shader != null && ContainsAnyIgnoreCase(mat.shader.name, InkSplashKeywords)) return true;
            }

            if (g is Image img && img.sprite != null)
            {
                if (ContainsAnyIgnoreCase(img.sprite.name, InkSplashKeywords)) return true;
                if (img.sprite.texture != null && ContainsAnyIgnoreCase(img.sprite.texture.name, InkSplashKeywords))
                {
                    return true;
                }
            }

            if (g is RawImage raw && raw.texture != null)
            {
                if (ContainsAnyIgnoreCase(raw.texture.name, InkSplashKeywords)) return true;
            }

            return false;
        }

        /// <summary>
        /// Verifies that a <see cref="ZenithSliderControl"/> uses white track/fill/handle
        /// graphics and a tilted rectangular handle.
        /// </summary>
        public static bool IsSliderWhiteAndTilted(ZenithSliderControl ctrl, out string diagnostic)
        {
            if (ctrl == null || ctrl.slider == null)
            {
                diagnostic = "ZenithSliderControl or its Slider reference is null.";
                return false;
            }

            Canvas.ForceUpdateCanvases();

            Slider slider = ctrl.slider;
            Image trackImg = slider.transform.Find("Track")?.GetComponent<Image>();
            Image fillImg = slider.fillRect != null
                ? slider.fillRect.GetComponent<Image>()
                : slider.transform.Find("FillArea/Fill")?.GetComponent<Image>();
            Image handleImg = slider.handleRect != null
                ? slider.handleRect.GetComponent<Image>()
                : slider.transform.Find("HandleArea/Handle")?.GetComponent<Image>();

            if (trackImg == null)
            {
                diagnostic = $"Slider '{ctrl.gameObject.name}' is missing Track Image.";
                return false;
            }
            if (!IsNearWhite(trackImg.color))
            {
                diagnostic = $"Slider '{ctrl.gameObject.name}' Track color is {trackImg.color}, expected white.";
                return false;
            }

            if (fillImg == null)
            {
                diagnostic = $"Slider '{ctrl.gameObject.name}' is missing Fill Image.";
                return false;
            }
            if (!IsNearWhite(fillImg.color))
            {
                diagnostic = $"Slider '{ctrl.gameObject.name}' Fill color is {fillImg.color}, expected white.";
                return false;
            }

            if (handleImg == null)
            {
                diagnostic = $"Slider '{ctrl.gameObject.name}' is missing Handle Image.";
                return false;
            }
            if (!IsNearWhite(handleImg.color))
            {
                diagnostic = $"Slider '{ctrl.gameObject.name}' Handle color is {handleImg.color}, expected white.";
                return false;
            }

            if (handleImg.sprite != null &&
                (ContainsIgnoreCase(handleImg.sprite.name, "Circle") ||
                 ContainsIgnoreCase(handleImg.sprite.name, "Round") ||
                 ContainsIgnoreCase(handleImg.sprite.name, "Sphere")))
            {
                diagnostic = $"Slider '{ctrl.gameObject.name}' Handle sprite '{handleImg.sprite.name}' looks circular.";
                return false;
            }

            float zAngle = Mathf.DeltaAngle(0f, handleImg.rectTransform.localEulerAngles.z);
            if (Mathf.Abs(zAngle) < 2f || Mathf.Abs(zAngle) > 45f)
            {
                diagnostic = $"Slider '{ctrl.gameObject.name}' Handle Z tilt is {zAngle:0.##} deg, expected tilted rectangular handle.";
                return false;
            }

            Rect handleRect = handleImg.rectTransform.rect;
            if (handleRect.width <= 0.5f || handleRect.height <= 0.5f)
            {
                diagnostic = $"Slider '{ctrl.gameObject.name}' Handle rect has degenerate size {handleRect.size}.";
                return false;
            }

            diagnostic = "OK";
            return true;
        }

        /// <summary>
        /// Switches active game language (<c>"vi"</c> or <c>"en"</c>) and applies settings immediately.
        /// </summary>
        public static void SetLanguage(string code)
        {
            if (GameSettingsService.Data == null)
            {
                GameSettingsService.Initialize();
            }

            GameSettingsService.Data.languageCode = code;
            GameSettingsService.Apply();
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>
        /// Asserts that <paramref name="t"/> has a non-null font, does not fall back to
        /// <c>LiberationSans</c>, and exhibits zero truncation or overflow.
        /// </summary>
        public static void AssertTmpCleanAndNoFallback(TMP_Text t, string context)
        {
            Assert.IsNotNull(t, $"{context}: TMP_Text is null.");
            Assert.IsNotNull(t.font, $"{context} ('{t.gameObject.name}'): TMP_Text.font is null.");
            Assert.IsFalse(
                ContainsIgnoreCase(t.font.name, "LiberationSans"),
                $"{context} ('{t.gameObject.name}'): TMP_Text fell back to '{t.font.name}'.");

            Canvas.ForceUpdateCanvases();
            t.ForceMeshUpdate(true, true);

            if (t.gameObject.activeInHierarchy &&
                t.rectTransform.rect.width > 1f &&
                t.rectTransform.rect.height > 1f)
            {
                Assert.IsFalse(
                    t.isTextTruncated,
                    $"{context} ('{t.gameObject.name}'): Text is truncated: '{t.text}'.");
                Assert.IsFalse(
                    t.isTextOverflowing,
                    $"{context} ('{t.gameObject.name}'): Text is overflowing: '{t.text}'.");
            }
        }

        /// <summary>
        /// Inspects <see cref="ZenithGameplayHUD.Instance"/> (or <c>GameplayHudCanvas</c>)
        /// and returns all currently visible HUD skill slot widgets sorted left-to-right.
        /// </summary>
        public static List<GameObject> FindHudSkillSlotObjects()
        {
            var slots = new List<GameObject>();
            Transform root = null;
            if (ZenithGameplayHUD.Instance != null)
            {
                root = ZenithGameplayHUD.Instance.transform;
            }
            else
            {
                GameObject canvasGo = GameObject.Find("GameplayHudCanvas");
                if (canvasGo != null) root = canvasGo.transform;
            }

            if (root == null) return slots;

            var allTransforms = root.GetComponentsInChildren<Transform>(false);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform tr = allTransforms[i];
                if (tr == null || tr == root || !tr.gameObject.activeInHierarchy) continue;

                string name = tr.gameObject.name;
                if (ContainsIgnoreCase(name, "QuickItem") ||
                    ContainsIgnoreCase(name, "Relic") ||
                    ContainsIgnoreCase(name, "Buff"))
                {
                    continue;
                }

                bool looksLikeSkillSlot =
                    ContainsIgnoreCase(name, "SkillSlot") ||
                    (ContainsIgnoreCase(name, "Skill") &&
                     (ContainsIgnoreCase(name, "Slot") || Regex.IsMatch(name, @"Skill[_-]?\d", RegexOptions.IgnoreCase)));

                if (!looksLikeSkillSlot) continue;

                // Skip parent container objects if they contain child SkillSlot widgets
                bool hasChildSlot = false;
                for (int c = 0; c < tr.childCount; c++)
                {
                    Transform child = tr.GetChild(c);
                    if (child != null &&
                        (ContainsIgnoreCase(child.name, "SkillSlot") ||
                         Regex.IsMatch(child.name, @"Slot[_-]?\d|Skill[_-]?\d", RegexOptions.IgnoreCase)))
                    {
                        hasChildSlot = true;
                        break;
                    }
                }
                if (hasChildSlot) continue;

                var cg = tr.GetComponent<CanvasGroup>();
                if (cg != null && cg.alpha <= 0.05f) continue;

                slots.Add(tr.gameObject);
            }

            slots.Sort((a, b) =>
            {
                float ax = a.transform is RectTransform rta ? rta.position.x : 0f;
                float bx = b.transform is RectTransform rtb ? rtb.position.x : 0f;
                int cmp = ax.CompareTo(bx);
                return cmp != 0 ? cmp : a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex());
            });

            return slots;
        }

        /// <summary>
        /// Extracts the cooldown fill-sweep <see cref="Image"/>, countdown seconds
        /// <see cref="TMP_Text"/>, and keycap <see cref="TMP_Text"/> from a HUD skill slot widget.
        /// </summary>
        public static bool TryFindSkillCooldownVisuals(
            GameObject slotGo,
            out Image sweepImage,
            out TMP_Text secondsText,
            out TMP_Text keycapText)
        {
            sweepImage = null;
            secondsText = null;
            keycapText = null;
            if (slotGo == null) return false;

            var images = slotGo.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                Image img = images[i];
                if (img == null) continue;
                if (img.type == Image.Type.Filled ||
                    ContainsIgnoreCase(img.gameObject.name, "Cooldown") ||
                    ContainsIgnoreCase(img.gameObject.name, "Sweep"))
                {
                    if (sweepImage == null || img.type == Image.Type.Filled)
                    {
                        sweepImage = img;
                    }
                }
            }

            var texts = slotGo.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text tmp = texts[i];
                if (tmp == null) continue;
                string n = tmp.gameObject.name;

                if (ContainsIgnoreCase(n, "Cooldown") ||
                    ContainsIgnoreCase(n, "Timer") ||
                    ContainsIgnoreCase(n, "Sec"))
                {
                    secondsText = tmp;
                }
                else if (ContainsIgnoreCase(n, "Key") ||
                         ContainsIgnoreCase(n, "Bind") ||
                         ContainsIgnoreCase(n, "Cap") ||
                         ContainsIgnoreCase(n, "Hotkey"))
                {
                    keycapText = tmp;
                }
            }

            return sweepImage != null || secondsText != null || keycapText != null;
        }

        /// <summary>
        /// Returns true if <paramref name="text"/> contains forbidden Stage 1/2 or Màn 1/2
        /// spoiler/meta labels.
        /// </summary>
        public static bool ContainsForbiddenStageOrSpoilerText(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return ForbiddenStageRegex.IsMatch(text);
        }

        /// <summary>
        /// Validates that <paramref name="filePath"/> exists, is non-empty, and carries a valid
        /// ISO base media <c>ftyp</c> MP4 box header.
        /// </summary>
        public static bool HasValidMp4Signature(string filePath, out long fileSize)
        {
            fileSize = 0L;
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return false;

            var info = new FileInfo(filePath);
            fileSize = info.Length;
            if (fileSize < 16L) return false;

            byte[] header = new byte[12];
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                int read = fs.Read(header, 0, header.Length);
                if (read < 8) return false;
            }

            return header[4] == (byte)'f' &&
                   header[5] == (byte)'t' &&
                   header[6] == (byte)'y' &&
                   header[7] == (byte)'p';
        }

        /// <summary>
        /// Returns the world-space <see cref="Rect"/> of a <see cref="RectTransform"/>.
        /// </summary>
        public static Rect GetWorldRect(RectTransform rt)
        {
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            return new Rect(
                corners[0].x,
                corners[0].y,
                corners[2].x - corners[0].x,
                corners[2].y - corners[0].y);
        }

        /// <summary>
        /// Reads a public or non-public property or field from <paramref name="target"/> via reflection.
        /// </summary>
        public static bool TryGetMemberValue(object target, string memberName, out object value)
        {
            value = null;
            if (target == null || string.IsNullOrEmpty(memberName)) return false;

            Type type = target as Type ?? target.GetType();
            object instance = target is Type ? null : target;
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic |
                                       BindingFlags.Instance | BindingFlags.Static;

            PropertyInfo prop = type.GetProperty(memberName, flags);
            if (prop != null && prop.CanRead)
            {
                value = prop.GetValue(instance);
                return true;
            }

            FieldInfo field = type.GetField(memberName, flags);
            if (field != null)
            {
                value = field.GetValue(instance);
                return true;
            }

            return false;
        }

        // =====================================================================
        // Private Helpers
        // =====================================================================

        private void CloseAllModalsAndPause()
        {
            foreach (var upgrade in UnityEngine.Object.FindObjectsByType<AccessoryUpgradeUI>(FindObjectsInactive.Include))
            {
                if (upgrade != null) upgrade.Close();
            }

            foreach (var skillLearn in UnityEngine.Object.FindObjectsByType<MasterSkillLearnUI>(FindObjectsInactive.Include))
            {
                if (skillLearn != null) skillLearn.Close();
            }

            foreach (var dialogue in UnityEngine.Object.FindObjectsByType<MasterNpcDialogueUI>(FindObjectsInactive.Include))
            {
                if (dialogue != null) dialogue.CloseDialogue();
            }

            PlayerController.CloseActiveInventory();

            if (PauseMenuController.Instance != null && PauseMenuController.IsPaused)
            {
                PauseMenuController.Instance.Resume();
            }

            PlayerController player = FindPlayer();
            if (player != null)
            {
                player.ClearTestInputOverride();
            }
        }

        private void RemoveTrackedSyntheticKeyboards()
        {
            for (int i = trackedSyntheticKeyboards.Count - 1; i >= 0; i--)
            {
                Keyboard kb = trackedSyntheticKeyboards[i];
                if (kb != null && kb.added)
                {
                    InputSystem.RemoveDevice(kb);
                }
            }
            trackedSyntheticKeyboards.Clear();
        }

        private static void DeleteFileAndSiblings(string path)
        {
            if (string.IsNullOrEmpty(path)) return;

            TryDeleteFile(path);
            TryDeleteFile(path + ".tmp");
            TryDeleteFile(path + ".bak");

            if (Directory.Exists(path + ".tmp"))
            {
                try { Directory.Delete(path + ".tmp", true); }
                catch (IOException) { }
            }
        }

        private static void TryDeleteFile(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            try { File.Delete(path); }
            catch (IOException) { }
        }

        private static bool IsNearWhite(Color c)
        {
            return c.r >= 0.88f && c.g >= 0.88f && c.b >= 0.88f && c.a >= 0.85f;
        }

        private static bool ContainsIgnoreCase(string source, string value)
        {
            return !string.IsNullOrEmpty(source) &&
                   !string.IsNullOrEmpty(value) &&
                   source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool ContainsAnyIgnoreCase(string source, string[] needles)
        {
            if (string.IsNullOrEmpty(source) || needles == null) return false;
            for (int i = 0; i < needles.Length; i++)
            {
                if (ContainsIgnoreCase(source, needles[i])) return true;
            }
            return false;
        }

        private static bool IsExcludedUiOrServiceType(string typeName)
        {
            for (int i = 0; i < ExcludedUiOrServiceSuffixes.Length; i++)
            {
                if (typeName.EndsWith(ExcludedUiOrServiceSuffixes[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool TryGetBoolMember(object target, string memberName, out bool result)
        {
            result = false;
            if (TryGetMemberValue(target, memberName, out object raw) && raw is bool b)
            {
                result = b;
                return true;
            }
            return false;
        }

        private static bool HasBonfireStateChanged(
            PlayerController player,
            Component bonfireComp,
            float hpBefore,
            float structBefore,
            bool wasActivated)
        {
            if (player.Health != null && player.Health.HP > hpBefore + 0.1f) return true;
            if (player.Structure < structBefore - 0.1f) return true;

            if (!wasActivated && bonfireComp != null)
            {
                if (TryGetBoolMember(bonfireComp, "IsActivated", out bool act1) && act1) return true;
                if (TryGetBoolMember(bonfireComp, "IsUnlocked", out bool unl1) && unl1) return true;
                if (TryGetBoolMember(bonfireComp, "IsLit", out bool lit1) && lit1) return true;
            }

            return false;
        }

        private static bool TryInvokeComponentInteract(Component comp, string methodName, PlayerController player)
        {
            Type t = comp.GetType();
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;

            MethodInfo zeroArg = t.GetMethod(methodName, flags, null, Type.EmptyTypes, null);
            if (zeroArg != null)
            {
                zeroArg.Invoke(comp, null);
                return true;
            }

            MethodInfo playerArg = t.GetMethod(methodName, flags, null, new[] { typeof(PlayerController) }, null);
            if (playerArg != null)
            {
                playerArg.Invoke(comp, new object[] { player });
                return true;
            }

            return false;
        }

        private static Type FindRuntimeTypeByName(string typeName)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int a = 0; a < assemblies.Length; a++)
            {
                Assembly asm = assemblies[a];
                if (asm == null) continue;

                Type exact = asm.GetType(typeName, throwOnError: false);
                if (exact != null) return exact;

                Type[] types;
                try
                {
                    types = asm.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types;
                }

                if (types == null) continue;
                for (int t = 0; t < types.Length; t++)
                {
                    Type candidate = types[t];
                    if (candidate != null && string.Equals(candidate.Name, typeName, StringComparison.Ordinal))
                    {
                        return candidate;
                    }
                }
            }

            return null;
        }

        private static object ResolveSingletonInstance(Type serviceType)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            PropertyInfo prop = serviceType.GetProperty("Instance", flags);
            if (prop != null && prop.CanRead) return prop.GetValue(null);

            FieldInfo field = serviceType.GetField("Instance", flags);
            if (field != null) return field.GetValue(null);

            if (typeof(MonoBehaviour).IsAssignableFrom(serviceType))
            {
                var all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && serviceType.IsInstanceOfType(all[i]))
                    {
                        return all[i];
                    }
                }
            }

            return null;
        }

        private static bool TryBindArguments(
            ParameterInfo[] parameters,
            object[] providedArgs,
            out object[] invokeArgs)
        {
            int providedCount = providedArgs != null ? providedArgs.Length : 0;
            if (providedCount > parameters.Length)
            {
                invokeArgs = null;
                return false;
            }

            for (int i = providedCount; i < parameters.Length; i++)
            {
                if (!parameters[i].IsOut && !parameters[i].HasDefaultValue)
                {
                    invokeArgs = null;
                    return false;
                }
            }

            invokeArgs = new object[parameters.Length];
            for (int i = 0; i < providedCount; i++)
            {
                ParameterInfo p = parameters[i];
                object arg = providedArgs[i];
                if (p.IsOut)
                {
                    invokeArgs[i] = null;
                    continue;
                }

                Type paramType = p.ParameterType.IsByRef
                    ? p.ParameterType.GetElementType()
                    : p.ParameterType;

                if (arg == null)
                {
                    if (paramType.IsValueType && Nullable.GetUnderlyingType(paramType) == null)
                    {
                        invokeArgs = null;
                        return false;
                    }
                    invokeArgs[i] = null;
                }
                else if (paramType.IsInstanceOfType(arg))
                {
                    invokeArgs[i] = arg;
                }
                else
                {
                    invokeArgs = null;
                    return false;
                }
            }

            for (int i = providedCount; i < parameters.Length; i++)
            {
                invokeArgs[i] = parameters[i].HasDefaultValue && !parameters[i].IsOut
                    ? parameters[i].DefaultValue
                    : null;
            }

            return true;
        }

        private static void CopyOutArgumentsBack(
            ParameterInfo[] parameters,
            object[] invokeArgs,
            object[] providedArgs)
        {
            if (providedArgs == null) return;
            int count = Mathf.Min(parameters.Length, providedArgs.Length);
            for (int i = 0; i < count; i++)
            {
                if (parameters[i].ParameterType.IsByRef)
                {
                    providedArgs[i] = invokeArgs[i];
                }
            }
        }
    }
}
