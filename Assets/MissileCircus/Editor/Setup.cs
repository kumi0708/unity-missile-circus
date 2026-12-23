using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.UIElements;

namespace MissileCircus.Editor
{
    /// Creates the HDRP asset, project settings, asset library and bootstrap scene. Idempotent.
    public static class Setup
    {
        public const string Root = "Assets/MissileCircus";
        public const string HdrpPath = Root + "/Settings/CircusHDRP.asset";
        public const string ScenePath = Root + "/Scenes/Circus.unity";
        public const string LibraryPath = Root + "/Settings/CircusAssets.asset";
        public const string Product = "MissileCircus";

        public static void Configure()
        {
            var hdrp = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(HdrpPath);
            if (hdrp == null)
            {
                hdrp = ScriptableObject.CreateInstance<HDRenderPipelineAsset>();
                AssetDatabase.CreateAsset(hdrp, HdrpPath);
            }
            ApplyHdrp(hdrp);
            GraphicsSettings.defaultRenderPipeline = hdrp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = hdrp;
                QualitySettings.vSyncCount = 0;
            }
            QualitySettings.SetQualityLevel(current, false);

            PlayerSettings.companyName = "kumi0708";
            PlayerSettings.productName = Product;
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D12, GraphicsDeviceType.Direct3D11 });
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").First());
            var input = ps.FindProperty("activeInputHandler");
            if (input != null) input.intValue = 1; // Input System only
            ps.ApplyModifiedPropertiesWithoutUndo();

            CreateLibrary();
            CreateScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Configure complete");
        }

        static void ApplyHdrp(HDRenderPipelineAsset asset)
        {
            var s = asset.currentPlatformRenderPipelineSettings;
            s.supportedLitShaderMode = RenderPipelineSettings.SupportedLitShaderMode.DeferredOnly;
            s.colorBufferFormat = RenderPipelineSettings.ColorBufferFormat.R16G16B16A16;
            s.supportSSR = false;
            s.supportSSRTransparent = false;
            s.supportSSAO = true;
            s.supportSSGI = false;
            s.supportSubsurfaceScattering = false;
            s.supportVolumetrics = false;       // clouds, haze and smoke are one custom volume, see Docs/TECHNIQUES.md
            s.supportVolumetricClouds = false;
            s.supportWater = false;
            s.supportLightLayers = false;
            s.supportDecals = false;
            s.supportDistortion = false;
            s.supportTransparentBackface = false;
            s.supportTransparentDepthPrepass = false;
            s.supportTransparentDepthPostpass = false;
            s.supportCustomPass = true;
            s.supportMotionVectors = true;
            s.supportRayTracing = false;
            s.supportShadowMask = false;
            s.supportDitheringCrossFade = false;
            s.supportTerrainHole = false;
            s.supportScreenSpaceLensFlare = true;
            s.supportDataDrivenLensFlare = false;
            s.hdShadowInitParams.supportScreenSpaceShadows = false;
            s.lightLoopSettings.skyReflectionSize = SkyResolution.SkyResolution256;
            s.lightLoopSettings.cookieAtlasSize = CookieAtlasResolution.CookieResolution1024;
            asset.currentPlatformRenderPipelineSettings = s;
            EditorUtility.SetDirty(asset);
        }

        public static void CreateLibrary()
        {
            var lib = AssetDatabase.LoadAssetAtPath<CircusAssets>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<CircusAssets>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            T[] All<T>(string filter) where T : Object => AssetDatabase.FindAssets(filter, new[] { Root })
                .Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p, System.StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<T>).Where(x => x).ToArray();
            lib.shaders = All<Shader>("t:Shader");
            lib.computes = All<ComputeShader>("t:ComputeShader");
            lib.clips = All<AudioClip>("t:AudioClip");
            lib.thumbnails = All<Texture2D>("t:Texture2D").Where(t => t.name.StartsWith("thumb_")).ToArray();
            lib.theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Root + "/Settings/MissileCircus.tss");
            lib.style = AssetDatabase.LoadAssetAtPath<StyleSheet>(Root + "/Settings/Circus.uss");
            if (!System.IO.File.Exists(Build.InfoPath)) Build.WriteInfo(false);
            lib.buildInfo = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/Generated/BuildInfo.json");
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssetIfDirty(lib);
        }

        static bool SceneIsCurrent(CircusAssets library)
        {
            if (!System.IO.File.Exists(ScenePath)) return false;
            var roots = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single).GetRootGameObjects();
            return roots.Length == 1 && roots[0].TryGetComponent(out Bootstrap b) && b.assets == library;
        }

        static void CreateScene()
        {
            var library = AssetDatabase.LoadAssetAtPath<CircusAssets>(LibraryPath);
            if (!SceneIsCurrent(library)) // a rewritten scene gets new object ids, which would mark every build as locally modified
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var go = new GameObject("MissileCircus");
                go.AddComponent<Bootstrap>().assets = library;
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }
}
