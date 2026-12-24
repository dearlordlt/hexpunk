using System;
using System.Linq;
using Hexpunk.View;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Hexpunk.EditorTools
{
    /// Creates the scene and settings, and builds the Linux game. All of it also runs without a window:
    ///   Unity -batchmode -quit -projectPath . -executeMethod Hexpunk.EditorTools.Project.BuildLinux
    public static class Project
    {
        const string Scene = "Assets/Game/Hexpunk.unity";

        [MenuItem("Hexpunk/Set up scene")]
        public static void SetUp()
        {
            KitBaker.Bake();
            Pipeline();
            Audio();
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLCore });
            PlayerSettings.productName = "Hexpunk";
            PlayerSettings.defaultScreenWidth = 1920; PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SplashScreen.show = false;

            const string panelPath = "Assets/Game/Resources/UI/Panel.asset";
            AssetDatabase.DeleteAsset(panelPath);
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/Game/Resources/UI/HexpunkTheme.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 1f;        // by height, so a very wide screen does not blow everything up
            AssetDatabase.CreateAsset(panel, panelPath);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var main = new GameObject("Hexpunk").AddComponent<Main>();
            main.Kit = AssetDatabase.LoadAssetAtPath<TileKit>("Assets/Game/Resources/TileKit.asset");
            Shader S(string n) => Shader.Find("Hexpunk/" + n) ?? throw new Exception("Shader missing: " + n);
            main.CityShader = S("City"); main.HoloShader = S("Holo"); main.SkyShader = S("Sky"); main.SeaShader = S("Sea"); main.RainShader = S("Rain"); main.GlowShader = S("Glow");
            main.Panel = panel;
            main.Style = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Game/Resources/UI/Hexpunk.uss");
            EditorSceneManager.SaveScene(scene, Scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("HEXPUNK set up");
        }

        /// Long pieces stream from disk; short effects stay ready in memory.
        static void Audio()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Game/Resources/Sound" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (AudioImporter)AssetImporter.GetAtPath(path);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                var s = imp.defaultSampleSettings;
                s.loadType = clip.length > 60f ? AudioClipLoadType.Streaming : clip.length > 8f ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.8f;
                imp.defaultSampleSettings = s;
                imp.SaveAndReimport();
            }
        }

        static void Pipeline()
        {
            var urp = (UniversalRenderPipelineAsset)AssetDatabase.LoadMainAssetAtPath("Assets/Settings/PC_RPAsset.asset");
            urp.shadowDistance = 220f; urp.shadowCascadeCount = 4; urp.mainLightShadowmapResolution = 4096;
            urp.supportsHDR = true; urp.msaaSampleCount = 4; urp.supportsCameraDepthTexture = true; urp.renderScale = 1f;
            EditorUtility.SetDirty(urp);
            GraphicsSettings.defaultRenderPipeline = urp;
            var data = (UniversalRendererData)AssetDatabase.LoadMainAssetAtPath("Assets/Settings/PC_Renderer.asset");
            if (!data.rendererFeatures.Any(f => f is ScreenSpaceReflectionRendererFeature))
            {
                var ssr = ScriptableObject.CreateInstance<ScreenSpaceReflectionRendererFeature>();
                ssr.name = "ScreenSpaceReflection";
                AssetDatabase.AddObjectToAsset(ssr, data);
                data.rendererFeatures.Add(ssr);
                data.SetDirty();
                EditorUtility.SetDirty(data);
            }
            // One quality level: the game scales the picture itself.
            for (int i = 0; i < QualitySettings.names.Length; i++)
                if (QualitySettings.names[i] == "PC") QualitySettings.SetQualityLevel(i, true);
        }

        [MenuItem("Hexpunk/Build for Linux")]
        public static void BuildLinux()
        {
            if (Environment.GetCommandLineArgs().Contains("-hexsetup")) SetUp();
            // -hexnext builds beside the game, so that a running one is not disturbed; play.sh moves it in.
            string folder = Environment.GetCommandLineArgs().Contains("-hexnext") ? "Builds/Next" : "Builds/Linux";
            // -hexrelease linux|windows|mac builds a download into Builds/Release; see Tools/release.sh.
            var args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, "-hexrelease");
            string system = at >= 0 && at + 1 < args.Length ? args[at + 1] : null, file = "Hexpunk.x86_64"; var target = BuildTarget.StandaloneLinux64;
            if (system != null) folder = "Builds/Release/" + system;
            if (system == "windows") { file = "Hexpunk.exe"; target = BuildTarget.StandaloneWindows64; }
            if (system == "mac")
            {
                file = "Hexpunk.app"; target = BuildTarget.StandaloneOSX;
                EditorUserBuildSettings.SetPlatformSettings("Standalone", "OSXUniversal", "Architecture", "x64ARM64");
            }
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene }, target = target, locationPathName = folder + "/" + file, options = BuildOptions.None,
            });
            Debug.Log($"HEXPUNK build {r.summary.result} {r.summary.totalErrors} errors {r.summary.totalTime.TotalSeconds:0}s");
            if (r.summary.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(3);
        }
    }
}
