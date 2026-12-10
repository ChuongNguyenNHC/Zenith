using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Zenith.EditorTools
{
    /// <summary>
    /// Freezes shader-driven environment and VFX animations in Edit Mode so the Scene View
    /// remains completely still while editing maps, and restores full animation in Play Mode.
    /// Toggle via Zenith/Freeze Scene View Animations.
    /// </summary>
    [InitializeOnLoad]
    public static class SceneViewAnimationFreeze
    {
        private const string PrefKey = "Zenith_FreezeSceneViewAnimations";
        private const string MenuPath = "Zenith/Freeze Scene View Animations";
        private static readonly int FreezePropId = Shader.PropertyToID("_ZenithEditModeFreeze");

        public static bool IsEnabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            private set => EditorPrefs.SetBool(PrefKey, value);
        }

        private static bool ShouldFreeze =>
            IsEnabled && !EditorApplication.isPlayingOrWillChangePlaymode;

        static SceneViewAnimationFreeze()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneOpened += OnSceneOpened;

            AssemblyReloadEvents.afterAssemblyReload -= OnAfterAssemblyReload;
            AssemblyReloadEvents.afterAssemblyReload += OnAfterAssemblyReload;

            RenderPipelineManager.beginContextRendering -= OnBeginContextRendering;
            RenderPipelineManager.beginContextRendering += OnBeginContextRendering;

            ApplyFreezeState(repaintSceneViews: false);
            EditorApplication.delayCall += () =>
            {
                Menu.SetChecked(MenuPath, IsEnabled);
                ApplyFreezeState(repaintSceneViews: true);
            };
        }

        [MenuItem(MenuPath, priority = 201)]
        public static void Toggle()
        {
            IsEnabled = !IsEnabled;
            Menu.SetChecked(MenuPath, IsEnabled);
            ApplyFreezeState(repaintSceneViews: true);
        }

        [MenuItem(MenuPath, validate = true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, IsEnabled);
            return true;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.EnteredPlayMode)
            {
                Shader.SetGlobalFloat(FreezePropId, 0f);
                SceneView.RepaintAll();
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                ApplyFreezeState(repaintSceneViews: true);
            }
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            ApplyFreezeState(repaintSceneViews: true);
        }

        private static void OnAfterAssemblyReload()
        {
            ApplyFreezeState(repaintSceneViews: true);
        }

        private static void OnBeginContextRendering(ScriptableRenderContext context, List<Camera> cameras)
        {
            Shader.SetGlobalFloat(FreezePropId, ShouldFreeze ? 1f : 0f);
        }

        private static void ApplyFreezeState(bool repaintSceneViews)
        {
            bool freeze = ShouldFreeze;
            Shader.SetGlobalFloat(FreezePropId, freeze ? 1f : 0f);

            if (freeze)
            {
                foreach (SceneView sv in SceneView.sceneViews)
                {
                    if (sv != null && sv.sceneViewState != null && sv.sceneViewState.alwaysRefresh)
                    {
                        sv.sceneViewState.alwaysRefresh = false;
                    }
                }
            }

            if (repaintSceneViews)
            {
                SceneView.RepaintAll();
            }
        }
    }
}
