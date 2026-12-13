using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// One-click Multi-Platform Export Pipeline for ZENITH:
///   - Windows x64 (.exe + itch.io .zip)
///   - Linux x64 (.x86_64 + itch.io .zip)
///   - WebGL / itch.io HTML5 (.zip with Gzip + DecompressionFallback)
///   - Android Mobile (.apk, IL2CPP ARM64, Landscape, Touch UI auto-enabled)
///   - macOS Universal (.app + .zip)
/// Automatically orders MainMenu.unity as scene index 0 and verifies every scene exists before compiling.
/// </summary>
public static class ZenithMultiPlatformExporter
{
    private const string BuildsRoot = "Builds";
    private const string ProductSlug = "Zenith";

    private static readonly string[] ShippedCampaignScenes =
    {
        "Assets/Scenes/MainMenu.unity",
        "Assets/ZenithUnity.unity",
        "Assets/Scenes/Stage1_MountainForest.unity",
        "Assets/Scenes/LavaBossArena.unity"
    };

    [MenuItem("Zenith/Export Builds/Export All Installed Platforms")]
    public static void ExportAllInstalledMenu() => ExportAllInstalledPlatforms();

    [MenuItem("Zenith/Export Builds/Windows x64 (PC & itch.io ZIP)")]
    public static void ExportWindowsMenu() => ExportPlatform(BuildTarget.StandaloneWindows64, zipForItch: true);

    [MenuItem("Zenith/Export Builds/Linux x64 (itch.io ZIP)")]
    public static void ExportLinuxMenu() => ExportPlatform(BuildTarget.StandaloneLinux64, zipForItch: true);

    [MenuItem("Zenith/Export Builds/WebGL (itch.io HTML5 ZIP)")]
    public static void ExportWebGLMenu() => ExportPlatform(BuildTarget.WebGL, zipForItch: true);

    [MenuItem("Zenith/Export Builds/Android Mobile (.apk)")]
    public static void ExportAndroidMenu() => ExportPlatform(BuildTarget.Android, zipForItch: false);

    [MenuItem("Zenith/Export Builds/macOS Universal (.app ZIP)")]
    public static void ExportMacOSMenu() => ExportPlatform(BuildTarget.StandaloneOSX, zipForItch: true);

    public static void ExportWindowsFromCli()
    {
        if (!ExportPlatform(BuildTarget.StandaloneWindows64, zipForItch: true))
        {
            throw new InvalidOperationException("Windows x64 export failed.");
        }
    }

    public static void ExportAllInstalledFromCli()
    {
        ExportAllInstalledPlatforms();
    }

    public static void ExportAllInstalledPlatforms()
    {
        var targets = new (BuildTarget target, bool zip, string label)[]
        {
            (BuildTarget.StandaloneWindows64, true,  "Windows x64"),
            (BuildTarget.StandaloneLinux64,   true,  "Linux x64"),
            (BuildTarget.WebGL,               true,  "WebGL (itch.io)"),
            (BuildTarget.Android,             false, "Android (.apk)"),
            (BuildTarget.StandaloneOSX,       true,  "macOS")
        };

        var built = new List<string>();
        var missingModules = new List<string>();

        foreach (var entry in targets)
        {
            BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(entry.target);
            if (!BuildPipeline.IsBuildTargetSupported(group, entry.target))
            {
                missingModules.Add(entry.label);
                continue;
            }

            if (ExportPlatform(entry.target, entry.zip))
            {
                built.Add(entry.label);
            }
            else
            {
                throw new InvalidOperationException($"Export failed for {entry.label}.");
            }
        }

        Debug.Log($"[ZenithMultiPlatformExporter] Built platforms: [{string.Join(", ", built)}]. " +
                  (missingModules.Count > 0
                      ? $"Install these Unity Hub Build Support modules to export them too: [{string.Join(", ", missingModules)}]."
                      : "ALL 5 platforms exported cleanly!"));
    }

    public static bool ExportPlatform(BuildTarget target, bool zipForItch)
    {
        BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(target);
        if (!BuildPipeline.IsBuildTargetSupported(group, target))
        {
            Debug.LogWarning($"[ZenithMultiPlatformExporter] Unity Build Support module for {target} is not installed in Unity Hub ({Application.unityVersion}). Install it in Unity Hub -> Installs -> Add Modules, then re-run.");
            return false;
        }

        string[] scenes = EnsureOrderedCampaignBuildSettings();
        ConfigureCrossPlatformPlayerSettings(target);

        string folderName = GetPlatformFolderName(target);
        string outputDir = Path.Combine(BuildsRoot, folderName);
        if (Directory.Exists(outputDir)) Directory.Delete(outputDir, recursive: true);
        Directory.CreateDirectory(outputDir);

        string locationPath = GetBuildLocationPath(target, outputDir);
        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = locationPath,
            target = target,
            targetGroup = group,
            options = BuildOptions.None
        };

        Debug.Log($"[ZenithMultiPlatformExporter] Building {target} -> {locationPath} ({scenes.Length} scenes)...");
        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError($"[ZenithMultiPlatformExporter] {target} FAILED: {report.summary.totalErrors} error(s).");
            return false;
        }

        Debug.Log($"[ZenithMultiPlatformExporter] {target} SUCCEEDED in {report.summary.totalTime.TotalSeconds:0.0}s ({report.summary.totalSize / (1024f * 1024f):0.0} MB).");

        if (zipForItch)
        {
            string zipPath = Path.Combine(BuildsRoot, $"{ProductSlug}_{folderName}_itchio.zip");
            if (File.Exists(zipPath)) File.Delete(zipPath);
            ZipFile.CreateFromDirectory(outputDir, zipPath, System.IO.Compression.CompressionLevel.Optimal, includeBaseDirectory: false);
            Debug.Log($"[ZenithMultiPlatformExporter] Created itch.io package: {zipPath}");
        }

        return true;
    }

    public static string[] EnsureOrderedCampaignBuildSettings()
    {
        var validScenes = ShippedCampaignScenes.Where(File.Exists).ToList();
        var list = validScenes.Select(p => new EditorBuildSettingsScene(p, true)).ToList();

        EditorBuildSettings.scenes = list.ToArray();
        return validScenes.ToArray();
    }

    private static void ConfigureCrossPlatformPlayerSettings(BuildTarget target)
    {
        PlayerSettings.productName = "ZENITH";
        PlayerSettings.companyName = "ZenithStudio";
        PlayerSettings.bundleVersion = "1.0.0";
        PlayerSettings.runInBackground = true;

        // Clean stale MCP defines that break non-Editor player builds if ever present
        NamedBuildTarget named = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target));
        string defines = PlayerSettings.GetScriptingDefineSymbols(named);
        if (!string.IsNullOrEmpty(defines) && (defines.Contains("UNITY_MCP_READY") || defines.Contains("UNITY_MCP_DEPS")))
        {
            var cleaned = defines.Split(';')
                .Where(d => !string.IsNullOrWhiteSpace(d) && !d.StartsWith("UNITY_MCP_", StringComparison.Ordinal))
                .ToArray();
            PlayerSettings.SetScriptingDefineSymbols(named, string.Join(";", cleaned));
        }

        if (target == BuildTarget.StandaloneWindows64 ||
            target == BuildTarget.StandaloneLinux64 ||
            target == BuildTarget.StandaloneOSX)
        {
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
        }
        else if (target == BuildTarget.WebGL)
        {
            // itch.io HTML5 safe defaults (Gzip + DecompressionFallback works with zero server header issues!)
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
        }
        else if (target == BuildTarget.Android)
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.zenithstudio.zenith");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
        }
    }

    private static string GetPlatformFolderName(BuildTarget target)
    {
        switch (target)
        {
            case BuildTarget.StandaloneWindows64: return "Windows_x64";
            case BuildTarget.StandaloneLinux64:   return "Linux_x64";
            case BuildTarget.WebGL:               return "WebGL_itchio";
            case BuildTarget.Android:             return "Android_Mobile";
            case BuildTarget.StandaloneOSX:       return "macOS_Universal";
            default:                              return target.ToString();
        }
    }

    private static string GetBuildLocationPath(BuildTarget target, string outputDir)
    {
        switch (target)
        {
            case BuildTarget.StandaloneWindows64: return Path.Combine(outputDir, $"{ProductSlug}.exe");
            case BuildTarget.StandaloneLinux64:   return Path.Combine(outputDir, $"{ProductSlug}.x86_64");
            case BuildTarget.StandaloneOSX:       return Path.Combine(outputDir, $"{ProductSlug}.app");
            case BuildTarget.Android:             return Path.Combine(outputDir, $"{ProductSlug}.apk");
            case BuildTarget.WebGL:               return outputDir;
            default:                              return Path.Combine(outputDir, ProductSlug);
        }
    }
}
