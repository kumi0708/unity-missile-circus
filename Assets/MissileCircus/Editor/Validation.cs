using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace MissileCircus.Editor
{
    /// Checks what a build silently depends on, and that nothing in the project was made outside of it.
    public static class Validation
    {
        static readonly string[] Allowed = { ".cs", ".hlsl", ".shader", ".compute", ".asset", ".unity", ".asmdef", ".tss", ".uss", ".json", ".meta" };
        public static void ValidateProject() { var e = Problems(); foreach (var x in e) Debug.LogError("[Validation] " + x); if (e.Count > 0) throw new Exception(string.Join("; ", e)); Debug.Log("[Validation] ok"); }

        public static List<string> Problems()
        {
            var e = new List<string>(); void Need(bool ok, string s) { if (!ok) e.Add(s); }
            var hdrp = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(Setup.HdrpPath); Need(hdrp, "HDRP asset missing"); Need(GraphicsSettings.defaultRenderPipeline == hdrp, "HDRP asset is not the default pipeline"); Need(PlayerSettings.colorSpace == ColorSpace.Linear, "colour space is not linear");
            var api = PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64); Need(api.Length == 2 && api[0] == GraphicsDeviceType.Direct3D12 && api[1] == GraphicsDeviceType.Direct3D11, "graphics APIs differ from D3D12, D3D11");
            var lib = AssetDatabase.LoadAssetAtPath<CircusAssets>(Setup.LibraryPath); Need(lib, "asset library missing"); if (lib) { Need(lib.theme, "UI theme missing"); Need(lib.style, "style sheet missing"); Need(lib.shaders.Length >= 7 && lib.shaders.All(x => x), "shader references"); Need(lib.computes.Length >= 5 && lib.computes.All(x => x), "compute shader references"); Need(lib.thumbnails.All(x => x), "thumbnail references"); Need(lib.buildInfo, "BuildInfo.json missing"); }
            Need(EditorBuildSettings.scenes.Length == 1 && EditorBuildSettings.scenes[0].path == Setup.ScenePath && File.Exists(Setup.ScenePath), "bootstrap scene is not the only scene"); e.AddRange(ForeignFiles().Select(f => "not generated here: " + f)); return e;
        }
        /// Models, images, sounds, fonts and prefabs do not belong in this project. The only pictures are the player's own stills.
        public static IEnumerable<string> ForeignFiles() => Directory.GetFiles(Setup.Root, "*", SearchOption.AllDirectories).Select(f => f.Replace('\\', '/')).Where(f => !Allowed.Contains(Path.GetExtension(f).ToLowerInvariant()) && !(f.StartsWith(Generation.Thumbs + "/thumb_") && f.EndsWith(".jpg")));
    }
}
