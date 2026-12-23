using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MissileCircus.Editor
{
    /// Regenerates every derived asset. Meshes, textures, clouds, paths and sound are made at run time from the same seed, so there is little to store.
    public static class Generation
    {
        public const string Thumbs = Setup.Root + "/Generated/Thumbs", ThumbSource = "Reports/Captures/thumbs";

        public static void GenerateAll()
        {
            if (Directory.Exists(ThumbSource) && Directory.GetFiles(ThumbSource, "thumb_*.png").Length > 0) MakeThumbs();
            Build.WriteInfo(false); Setup.Configure(); Validation.ValidateProject();
        }

        /// Chapter and timeline pictures: stills of the real player, reduced. Capture them with Scripts/capture-thumbs.json first.
        public static string MakeThumbs()
        {
            var files = Directory.GetFiles(ThumbSource, "thumb_*.png").OrderBy(f => f, StringComparer.Ordinal).ToArray(); if (files.Length == 0) throw new Exception("No captures in " + ThumbSource); Directory.CreateDirectory(Thumbs); const int W = 400, H = 225;
            foreach (var f in files)
            {
                var src = new Texture2D(2, 2, TextureFormat.RGBA32, false); src.LoadImage(File.ReadAllBytes(f)); var px = src.GetPixels(); var dst = new Color[W * H]; float sx = src.width / (float)W, sy = src.height / (float)H;
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int x0 = (int)(x * sx), x1 = Mathf.Max(x0 + 1, (int)((x + 1) * sx)), y0 = (int)(y * sy), y1 = Mathf.Max(y0 + 1, (int)((y + 1) * sy)); Color c = default; for (int j = y0; j < y1; j++) for (int i = x0; i < x1; i++) c += px[j * src.width + i].linear; c /= (x1 - x0) * (y1 - y0); dst[y * W + x] = c.gamma; }
                var o = new Texture2D(W, H, TextureFormat.RGB24, false); o.SetPixels(dst); File.WriteAllBytes(Thumbs + "/" + Path.GetFileNameWithoutExtension(f) + ".jpg", o.EncodeToJPG(88)); UnityEngine.Object.DestroyImmediate(src); UnityEngine.Object.DestroyImmediate(o);
            }
            AssetDatabase.Refresh(); foreach (var p in Directory.GetFiles(Thumbs, "*.jpg")) { var im = (TextureImporter)AssetImporter.GetAtPath(p.Replace('\\', '/')); if (!im.mipmapEnabled && im.npotScale == TextureImporterNPOTScale.None) continue; im.mipmapEnabled = false; im.npotScale = TextureImporterNPOTScale.None; im.wrapMode = TextureWrapMode.Clamp; im.textureCompression = TextureImporterCompression.CompressedHQ; im.SaveAndReimport(); }
            Setup.CreateLibrary(); return files.Length + " thumbnails";
        }
    }
}
