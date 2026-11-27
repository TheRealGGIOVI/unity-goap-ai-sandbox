#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GoapSandbox.EditorTools
{
    /// <summary>
    /// One-click WebGL release configuration and build pipeline for itch.io deployment.
    /// </summary>
    public static class WebGLBuildPipeline
    {
        private const string MainScenePath = "Assets/Scenes/CyberpunkSandbox.unity";
        private const string WebGLOutputDir = "Builds/WebGL";

        [MenuItem("Tools/GOAP Sandbox/Apply WebGL Release Settings (itch.io)")]
        public static void ApplyWebGLSettings()
        {
            EnsureBuildSceneConfigured();

            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.Medium);

            AssetDatabase.SaveAssets();
            Debug.Log("[WebGLBuildPipeline] Applied itch.io WebGL release settings (Gzip + DecompressionFallback + Stripping).");
        }

        [MenuItem("Tools/GOAP Sandbox/Build WebGL (Builds/WebGL)")]
        public static void BuildWebGL()
        {
            ApplyWebGLSettings();

            if (!Directory.Exists(WebGLOutputDir))
            {
                Directory.CreateDirectory(WebGLOutputDir);
            }

            var options = new BuildPlayerOptions
            {
                scenes = new string[] { MainScenePath },
                locationPathName = WebGLOutputDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                double mb = summary.totalSize / (1024.0 * 1024.0);
                Debug.Log($"[WebGLBuildPipeline] WebGL build succeeded at '{WebGLOutputDir}' ({mb:0.00} MB in {summary.totalTime.TotalSeconds:0.0}s). Zip '{WebGLOutputDir}' contents for itch.io.");
            }
            else
            {
                Debug.LogError($"[WebGLBuildPipeline] WebGL build failed with result: {summary.result} ({summary.totalErrors} errors).");
            }
        }

        private static void EnsureBuildSceneConfigured()
        {
            EditorBuildSettings.scenes = new EditorBuildSettingsScene[]
            {
                new EditorBuildSettingsScene(MainScenePath, true)
            };
        }
    }
}
#endif
