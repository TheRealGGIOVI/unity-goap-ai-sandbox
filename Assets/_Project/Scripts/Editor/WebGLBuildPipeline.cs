#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GoapSandbox.EditorTools
{
    /// <summary>
    /// One-click WebGL (itch.io) and Windows 64-bit build pipeline with shader-strip protection.
    /// </summary>
    public static class WebGLBuildPipeline
    {
        private const string MainScenePath = "Assets/Scenes/CyberpunkSandbox.unity";
        private const string WebGLOutputDir = "Builds/WebGL";
        private const string WindowsOutputDir = "Builds/Windows";
        private const string WindowsOutputExe = "Builds/Windows/NEON_PROTOCOL.exe";

        [MenuItem("Tools/GOAP Sandbox/Apply WebGL Release Settings (itch.io)")]
        public static void ApplyWebGLSettings()
        {
            ApplyCommonReleaseSettings();

            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.Medium);

            AssetDatabase.SaveAssets();
            Debug.Log("[WebGLBuildPipeline] Applied itch.io WebGL release settings (Gzip + DecompressionFallback + Stripping + Core Shaders).");
        }

        [MenuItem("Tools/GOAP Sandbox/Build WebGL (Builds/WebGL)")]
        public static void BuildWebGL()
        {
            ApplyWebGLSettings();

            if (!Directory.Exists(WebGLOutputDir))
            {
                Directory.CreateDirectory(WebGLOutputDir);
            }
            else
            {
                ClearReadOnlyAttributes(WebGLOutputDir);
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

        [MenuItem("Tools/GOAP Sandbox/Build Windows 64-bit (Builds/Windows)")]
        public static void BuildWindows64()
        {
            ApplyCommonReleaseSettings();
            AssetDatabase.SaveAssets();

            if (!Directory.Exists(WindowsOutputDir))
            {
                Directory.CreateDirectory(WindowsOutputDir);
            }
            else
            {
                ClearReadOnlyAttributes(WindowsOutputDir);
            }

            var options = new BuildPlayerOptions
            {
                scenes = new string[] { MainScenePath },
                locationPathName = WindowsOutputExe,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                double mb = summary.totalSize / (1024.0 * 1024.0);
                Debug.Log($"[WebGLBuildPipeline] Windows 64-bit build succeeded at '{WindowsOutputExe}' ({mb:0.00} MB in {summary.totalTime.TotalSeconds:0.0}s). Zip the '{WindowsOutputDir}' folder to share.");
            }
            else
            {
                Debug.LogError($"[WebGLBuildPipeline] Windows build failed with result: {summary.result} ({summary.totalErrors} errors).");
            }
        }

        private static void ApplyCommonReleaseSettings()
        {
            ClearReadOnlyAndDeleteDir("Temp/BurstOutput");
            EnsureBuildSceneConfigured();
            EnsureCoreShadersIncluded();

            PlayerSettings.productName = "NEON PROTOCOL";
            PlayerSettings.companyName = "GoapSandbox";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
        }

        private static void ClearReadOnlyAttributes(string relativeDir)
        {
            try
            {
                if (!Directory.Exists(relativeDir)) return;
                var rootInfo = new DirectoryInfo(relativeDir);
                rootInfo.Attributes &= ~FileAttributes.ReadOnly;

                foreach (DirectoryInfo dir in rootInfo.GetDirectories("*", SearchOption.AllDirectories))
                {
                    dir.Attributes &= ~FileAttributes.ReadOnly;
                }

                foreach (FileInfo file in rootInfo.GetFiles("*", SearchOption.AllDirectories))
                {
                    file.Attributes &= ~FileAttributes.ReadOnly;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[WebGLBuildPipeline] Could not clear ReadOnly attributes on '{relativeDir}': {ex.Message}");
            }
        }

        private static void ClearReadOnlyAndDeleteDir(string relativeDir)
        {
            try
            {
                if (!Directory.Exists(relativeDir)) return;
                ClearReadOnlyAttributes(relativeDir);
                Directory.Delete(relativeDir, true);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[WebGLBuildPipeline] Could not clean '{relativeDir}': {ex.Message}");
            }
        }

        private static void EnsureCoreShadersIncluded()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (assets == null || assets.Length == 0) return;

            SerializedObject so = new SerializedObject(assets[0]);
            SerializedProperty prop = so.FindProperty("m_AlwaysIncludedShaders");
            if (prop == null) return;

            string[] requiredShaders = new string[]
            {
                "Universal Render Pipeline/Lit",
                "Universal Render Pipeline/Unlit",
                "Sprites/Default"
            };

            bool changed = false;
            for (int s = 0; s < requiredShaders.Length; s++)
            {
                Shader shader = Shader.Find(requiredShaders[s]);
                if (shader == null) continue;

                bool alreadyPresent = false;
                for (int i = 0; i < prop.arraySize; i++)
                {
                    if (prop.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                    {
                        alreadyPresent = true;
                        break;
                    }
                }

                if (!alreadyPresent)
                {
                    int idx = prop.arraySize;
                    prop.InsertArrayElementAtIndex(idx);
                    prop.GetArrayElementAtIndex(idx).objectReferenceValue = shader;
                    changed = true;
                }
            }

            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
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
