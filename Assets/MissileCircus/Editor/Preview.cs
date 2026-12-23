using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace MissileCircus.Editor
{
    /// Renders single moments of the show in edit mode through the same DemoWorld the player uses.
    public static class Preview
    {
        static DemoWorld world;
        static Dictionary<string, string> Parse(string s) { var d = new Dictionary<string, string>(); foreach (var p in s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) { int i = p.IndexOf('='); d[i < 0 ? p : p.Substring(0, i)] = i < 0 ? "1" : p.Substring(i + 1); } return d; }
        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        public static DemoWorld World()
        {
            if (world != null && world.root) return world;
            Setup.CreateLibrary(); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            world = new DemoWorld(AssetDatabase.LoadAssetAtPath<CircusAssets>(Setup.LibraryPath)); AssemblyReloadEvents.beforeAssemblyReload += () => { world?.Dispose(); world = null; };
            return world;
        }

        /// "t=8 pos=0,3000,0 look=yaw,pitch fov=50 w=1280 h=720 n=24 out=name style=cel"
        public static string Shot(string spec)
        {
            if (spec.StartsWith("fresh ")) { world?.Dispose(); world = null; spec = spec.Substring(6); }
            if (spec.StartsWith("sheet")) return Sheet(spec);
            var log = new List<string>();
            foreach (var one in spec.Split(';')) log.Add(Single(Parse(one)));
            return string.Join("\n", log);
        }

        /// "sheet cols=2 out=name w=800 h=450;shot;shot;..."  one contact sheet instead of many files
        static string Sheet(string spec)
        {
            World(); var parts = spec.Split(';'); var a = Parse(parts[0]); string G(string k, string d) => a.TryGetValue(k, out var v) ? v : d;
            int cols = int.Parse(G("cols", "2")), W = int.Parse(G("w", "800")), H = int.Parse(G("h", "450")), n = parts.Length - 1, rows = (n + cols - 1) / cols; var tex = new Texture2D(W * cols, H * rows, TextureFormat.RGB24, false); var log = "";
            for (int i = 0; i < n; i++)
            {
                log += Single(Parse(parts[i + 1] + $" w={W} h={H} out=_s" + (G("n", "") != "" ? " n=" + G("n", "") : ""))) + "\n"; var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes("Library/MCDev/img/_s.jpg"));
                tex.SetPixels(W * (i % cols), H * (rows - 1 - i / cols), W, H, t.GetPixels()); UnityEngine.Object.DestroyImmediate(t);
            }
            string outp = "Library/MCDev/img/" + G("out", "sheet") + ".jpg"; File.WriteAllBytes(outp, tex.EncodeToJPG(88)); UnityEngine.Object.DestroyImmediate(tex); return log + outp;
        }

        /// Index, film time, position and size of every fireball, to aim a camera at one.
        public static string Bursts() { var l = World().score.data.bursts; var o = new List<string>(); for (int i = 0; i < l.Count; i++) if (l[i].style == 0) o.Add(string.Format(CultureInfo.InvariantCulture, "{0} t={1:F2} pos={2:F0},{3:F0},{4:F0} size={5:F0}", i, TimeWarp.ToFilm(l[i].t0), l[i].pos.x, l[i].pos.y, l[i].pos.z, l[i].size)); return string.Join("\n", o); }

        /// The three generated cloud noises side by side: shape, detail, weather map.
        public static string Noise()
        {
            const int H = 640; var w = World(); w.Evaluate(8); var rt = new RenderTexture(H * 3, H, 0, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm); rt.Create(); Shot("t=8 w=640 h=360 n=2 out=_s"); w.RenderNoise(rt, H);
            RenderTexture.active = rt; var tex = new Texture2D(H * 3, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, H * 3, H), 0, 0); tex.Apply(); RenderTexture.active = null; string o = "Library/MCDev/img/noise.jpg"; File.WriteAllBytes(o, tex.EncodeToJPG(90)); UnityEngine.Object.DestroyImmediate(tex); rt.Release(); UnityEngine.Object.DestroyImmediate(rt); return o;
        }

        static string Single(Dictionary<string, string> a)
        {
            string G(string k, string d) => a.TryGetValue(k, out var v) ? v : d;
            var w = World(); int W = int.Parse(G("w", "1280")), H = int.Parse(G("h", "720")), n = int.Parse(G("n", "20")); double t = F(G("t", "8"));
            w.style = G("style", "") == "cel" ? VisualStyle.Cel : VisualStyle.Cinematic; w.evBias = F(G("ev", "0")); w.showSmoke = !a.ContainsKey("nosmoke"); w.showGlow = !a.ContainsKey("noglow"); w.crafts.showMissiles = !a.ContainsKey("nomissiles"); w.Evaluate(t); w.Cut();
            if (a.ContainsKey("burst")) { var q = G("burst", "").Split(','); var b = w.score.data.bursts[int.Parse(q[0])]; t = TimeWarp.ToFilm(b.t0 + F(q[1])); w.Evaluate(t); float yaw = F(q[3]) * Mathf.Deg2Rad; var at = b.pos + b.vel * (1 - Mathf.Exp(-F(q[1]))); var cp = at + new Vector3(Mathf.Sin(yaw), .12f, Mathf.Cos(yaw)) * (b.size * F(q[2])); a["pos"] = "x"; w.camera.transform.SetPositionAndRotation(cp, Quaternion.LookRotation(at - cp)); w.camera.fieldOfView = 45; }
            w.crafts.debug = int.Parse(G("debug", "0")); w.shake = 0; if (!a.ContainsKey("pos") && !a.ContainsKey("ride")) { w.shotIndex = -1; w.Direct(); } else if (a.ContainsKey("ride")) { var q = G("ride", "").Split(','); var c = w.score.crafts[int.Parse(q[0])].Pose(w.world); var o = new Vector3(F(q[1]), F(q[2]), F(q[3])); var at = c.position + c.rotation * new Vector3(q.Length > 4 ? F(q[4]) : 0, q.Length > 5 ? F(q[5]) : 0, q.Length > 6 ? F(q[6]) : 0); var cp = c.position + c.rotation * o; w.camera.transform.SetPositionAndRotation(cp, Quaternion.LookRotation(at - cp, Mathf.Abs(o.y) > 30 * Mathf.Abs(o.x) + 30 * Mathf.Abs(o.z) ? c.rotation * Vector3.forward : Vector3.up)); w.camera.fieldOfView = F(G("fov", "40")); }
            else if (!a.ContainsKey("burst")) { var p = G("pos", "0,3000,0").Split(','); var l = G("look", "20,-4").Split(','); w.camera.transform.SetPositionAndRotation(new Vector3(F(p[0]), F(p[1]), F(p[2])), Quaternion.Euler(-F(l[1]), F(l[0]), 0)); w.camera.fieldOfView = F(G("fov", "50")); }
            var rt = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); w.camera.targetTexture = rt; w.post.enableBlur = false;
            var sw = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < n; i++) { w.BeforeRender(W, H); w.camera.Render(); }
            RenderTexture.active = rt; var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(); RenderTexture.active = null; w.camera.targetTexture = null;
            string outp = "Library/MCDev/img/" + G("out", "shot") + ".jpg"; Directory.CreateDirectory(Path.GetDirectoryName(outp)); File.WriteAllBytes(outp, tex.EncodeToJPG(90)); double ms = sw.Elapsed.TotalMilliseconds / n;
            UnityEngine.Object.DestroyImmediate(tex); rt.Release(); UnityEngine.Object.DestroyImmediate(rt); return $"{outp} {ms:F1} ms/frame missiles={w.crafts.MissilesActive} tracks={w.smoke.ActiveTracks} live~{w.smoke.LiveEstimate} lights={w.LightsActive} glow={w.glow.Count}";
        }
    }
}
