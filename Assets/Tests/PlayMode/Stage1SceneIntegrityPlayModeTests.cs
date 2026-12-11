using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class Stage1SceneIntegrityPlayModeTests
{
    [UnityTest]
    public IEnumerator Stage1HasPauseMenuAndZeroMissingShaders()
    {
        float priorTimeScale = Time.timeScale;
        try
        {
            yield return SceneManager.LoadSceneAsync("Stage1_MountainForest");

            float timeout = 15f;
            while ((PauseMenuController.Instance == null
                    || ZenithGameplayHUD.Instance == null
                    || Camera.main == null)
                   && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsNotNull(PauseMenuController.Instance, "PauseMenuController.Instance must be present in Stage1_MountainForest.");
            Assert.IsNotNull(ZenithGameplayHUD.Instance, "ZenithGameplayHUD.Instance must be active in Stage1_MountainForest.");
            Assert.IsTrue(ZenithGameplayHUD.Instance.IsCanvasActive, "ZenithGameplayHUD canvas must be active in Stage1_MountainForest.");
            Assert.IsNotNull(Camera.main, "Camera.main must exist in Stage1_MountainForest.");

            var renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                for (int mIdx = 0; mIdx < mats.Length; mIdx++)
                {
                    var mat = mats[mIdx];
                    if (mat == null) continue;
                    Assert.IsNotNull(mat.shader, $"Material '{mat.name}' on '{r.gameObject.name}' has null shader.");
                    Assert.AreNotEqual(
                        "Hidden/InternalErrorShader",
                        mat.shader.name,
                        $"Material '{mat.name}' on '{r.gameObject.name}' uses broken InternalErrorShader.");
                }
            }

            PauseMenuController.Instance.Pause();
            yield return new WaitForSecondsRealtime(0.30f);
            Assert.IsTrue(PauseMenuController.IsPaused, "PauseMenuController.Pause() must enter paused state in Stage1.");
            Assert.AreEqual(0f, Time.timeScale, 0.001f, "Time.timeScale must freeze to 0 when paused.");

            bool captureVisuals = Environment.GetCommandLineArgs().Contains("-stage1VisualCapture");
            string captureFolder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "UI-Polish", "Stage1");
            if (captureVisuals)
            {
                Directory.CreateDirectory(captureFolder);
                var pauseCanvas = PauseMenuController.Instance.GetComponentInChildren<Canvas>(true)
                                  ?? PauseMenuController.Instance.GetComponentInParent<Canvas>(true);
                Assert.IsNotNull(pauseCanvas, "PauseMenu Canvas not found.");
                CaptureOverlayCanvasToPng(pauseCanvas, Camera.main, captureFolder, "Stage1_PauseMenu_vi");
            }

            PauseMenuController.Instance.Resume();
            yield return new WaitForSecondsRealtime(0.30f);
            Assert.IsFalse(PauseMenuController.IsPaused, "PauseMenuController.Resume() must unpause cleanly.");
            Assert.Greater(Time.timeScale, 0.5f, "Time.timeScale must restore after Resume().");

            if (captureVisuals)
            {
                var hudCanvas = ZenithGameplayHUD.Instance.GetComponentInChildren<Canvas>(true);
                Assert.IsNotNull(hudCanvas, "GameplayHudCanvas not found.");
                CaptureOverlayCanvasToPng(hudCanvas, Camera.main, captureFolder, "Stage1_Gameplay_HUD_vi");
            }
        }
        finally
        {
            if (PauseMenuController.IsPaused && PauseMenuController.Instance != null)
                PauseMenuController.Instance.Resume();
            Time.timeScale = priorTimeScale > 0.01f ? priorTimeScale : 1f;
        }
    }

    private static void CaptureOverlayCanvasToPng(Canvas canvas, Camera camera, string folder, string fileBase)
    {
        const int width = 1920;
        const int height = 1080;

        var mode = canvas.renderMode;
        var priorCamera = canvas.worldCamera;
        var plane = canvas.planeDistance;
        var scale = canvas.scaleFactor;
        var scaler = canvas.GetComponent<CanvasScaler>();
        bool scalerEnabled = scaler != null && scaler.enabled;
        var priorTarget = camera.targetTexture;
        var priorActive = RenderTexture.active;

        var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
        var pixels = new Texture2D(width, height, TextureFormat.RGBA32, false);
        try
        {
            if (scaler != null) scaler.enabled = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1.0f;
            canvas.scaleFactor = 1.0f;
            Canvas.ForceUpdateCanvases();

            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(folder, fileBase + ".png"), pixels.EncodeToPNG());
        }
        finally
        {
            canvas.renderMode = mode;
            canvas.worldCamera = priorCamera;
            canvas.planeDistance = plane;
            canvas.scaleFactor = scale;
            if (scaler != null) scaler.enabled = scalerEnabled;
            camera.targetTexture = priorTarget;
            RenderTexture.active = priorActive;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(pixels);
        }
    }
}
