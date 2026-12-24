using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.TestTools;

namespace MissileCircus.Tests
{
    /// The complete app inside the editor's play mode, rendering on the GPU.
    public class ShowTests
    {
        CircusApp app; GameObject go;
        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        [UnitySetUp] public IEnumerator Open()
        {
            Application.runInBackground = true; CircusAssets lib = null;
#if UNITY_EDITOR
            lib = AssetDatabase.LoadAssetAtPath<CircusAssets>("Assets/MissileCircus/Settings/CircusAssets.asset");
#endif
            Assert.IsNotNull(lib); go = new GameObject("Circus"); app = go.AddComponent<CircusApp>(); app.Init(lib, new AppArgs { hosted = true, mute = true, language = "en", ui = "film" }); app.clock.Pause(); yield return Frames(4);
        }
        [UnityTearDown] public IEnumerator Close() { Object.Destroy(go); yield return Frames(2); }

        ulong State(double t) { app.world.Evaluate(t); ulong h = 1469598103934665603; void M(float x) { h = (h ^ (uint)System.BitConverter.SingleToInt32Bits(x)) * 1099511628211; } foreach (var c in app.world.score.crafts) { var p = c.Pose(app.world.world); if (!p.visible) continue; M(p.position.x); M(p.position.y); M(p.position.z); M(p.rotation.x); M(p.rotation.w); } var s = app.world.score.data; foreach (var k in s.tracks) { if (k.gpu.t0 > app.world.world) break; if (app.world.world >= k.gpu.t1 || !k.missile) continue; CraftRenderer.Sample(s, k, app.world.world, out var p, out var d, out _); M(p.x); M(p.y); M(d.z); } M(app.world.look.ev); M(app.world.sunDir.y); return h; }

        [UnityTest] public IEnumerator SameInstantSameStateInAnyOrder()
        {
            var ts = new double[] { 8, 28, 42, 66, 74.5, 88, 101, 122, 143, 157, 178 }; var f = new Dictionary<double, ulong>(); foreach (var t in ts) f[t] = State(t); for (int i = ts.Length - 1; i >= 0; i--) Assert.AreEqual(f[ts[i]], State(ts[i]), "backwards " + ts[i]); var r = new System.Random(5); for (int i = 0; i < 40; i++) { double t = ts[r.Next(ts.Length)]; State(r.NextDouble() * 180); Assert.AreEqual(f[t], State(t), "random " + t); } yield return null;
        }
        [UnityTest] public IEnumerator StyleCameraAndQualityNeverMoveTheClock()
        {
            app.clock.Jump(42); double t = app.clock.Time; app.SetStyle(VisualStyle.Cel); yield return Frames(3); foreach (CameraMode m in System.Enum.GetValues(typeof(CameraMode))) { app.rig.SetMode(m); yield return Frames(2); Assert.AreEqual(t, app.clock.Time); } foreach (QualityLevel q in System.Enum.GetValues(typeof(QualityLevel))) { app.SetQuality(q); yield return Frames(3); Assert.AreEqual(t, app.clock.Time); Assert.LessOrEqual(app.world.crafts.MissilesDrawn, app.quality.missiles); Assert.LessOrEqual(app.world.smoke.DrawnPuffs, app.quality.livePuffs); }
        }
        [UnityTest] public IEnumerator FreeFlightWhileStoppedThenBackToTheFilm()
        {
            app.clock.Jump(101); app.rig.SetMode(CameraMode.Director, true); yield return Frames(3); var p = app.rig.position; app.rig.SetMode(CameraMode.Free); yield return null; Assert.Less((app.rig.position - p).magnitude, .05f); for (int i = 0; i < 30; i++) app.rig.Update(new CameraInput { move = Vector3.forward }, 1 / 30f, false); Assert.Greater((app.rig.position - p).magnitude, 5); Assert.AreEqual(101, app.clock.Time); app.rig.SetMode(CameraMode.Director, true); yield return Frames(2); Assert.Less((app.rig.position - p).magnitude, .5f);
        }
        [UnityTest] public IEnumerator VanishedTargetKeepsAFiniteCamera() { app.clock.Jump(30); yield return Frames(2); app.rig.Select(2, CameraMode.Orbit); yield return Frames(5); foreach (var t in new double[] { 60, 179, 0, 143 }) { app.clock.Jump(t); yield return Frames(3); Assert.IsTrue(float.IsFinite(app.rig.position.x + app.rig.position.y + app.rig.position.z + app.rig.rotation.x)); } }
        [UnityTest] public IEnumerator EveryChapterDrawsAPicture()
        {
            foreach (var c in Score.Chapters) { app.rig.SetMode(CameraMode.Director, true); app.clock.Jump(c.hero); yield return Frames(3); /* a capture freezes the view it starts with */ Assert.Less((app.world.camera.transform.position - app.world.shots.Evaluate(c.hero, app.world.shake, out _).pos).magnitude, 1, c.id); string f = Path.GetFullPath("Library/playmode_" + c.id + ".png"), err = "none"; yield return app.capture.Take(f, 640, 360, false, 12, (e, _) => err = e); Assert.IsNull(err, c.id); var tx = new Texture2D(2, 2); Assert.IsTrue(tx.LoadImage(File.ReadAllBytes(f))); double s = 0, s2 = 0; var px = tx.GetPixels32(); foreach (var q in px) { double l = (q.r + q.g + q.b) / 765.0; s += l; s2 += l * l; } s /= px.Length; double sd = System.Math.Sqrt(System.Math.Max(0, s2 / px.Length - s * s)); Assert.IsTrue(s is > .02 and < .95, $"{c.id} mean {s:F3}"); Assert.Greater(sd, .03, c.id + " is flat"); Object.Destroy(tx); }
        }
        /// Found by watching the exported film: the frame after a cut was smeared by the motion of the view before it.
        [UnityTest] public IEnumerator EveryCutForgetsThePreviousView()
        {
            app.rig.SetMode(CameraMode.Director, true); app.clock.Pause(); int cuts = 0; foreach (var shot in app.world.shots.shots) { if (shot.t0 < 1) continue; app.clock.Jump(shot.t0 - .02); yield return Frames(3); int before = app.world.Resets, index = app.world.shotIndex; app.clock.Seek(shot.t0 + .01); yield return Frames(3); Assert.AreEqual(index + 1, app.world.shotIndex, shot.name); Assert.AreEqual(before + 1, app.world.Resets, shot.name); cuts++; } Assert.AreEqual(38, cuts);
        }
        [UnityTest] public IEnumerator RefusesToWriteOutsideKnownFolders() { string err = null; LogAssert.ignoreFailingMessages = true; yield return app.capture.Take("C:/Windows/no.png", 640, 360, false, 2, (e, _) => err = e); Assert.IsNotNull(err); LogAssert.ignoreFailingMessages = false; }
        /// Found in the reports: a 4K run had been drawn at 1920x1080, because Windows keeps a window within the desktop.
        [UnityTest] public IEnumerator BenchmarkDrawsAtTheSizeAskedFor()
        {
            string f = Path.GetFullPath("Library/playmode_benchmark.json"), err = "none"; if (File.Exists(f)) File.Delete(f); yield return app.benchmark.Run(f, .2, .6, 1, 30, false, new Vector2Int(2560, 1440), e => err = e); Assert.IsNull(err); var s = File.ReadAllText(f); StringAssert.Contains("\"resolution\": \"2560x1440\", \"offscreen\": true", s); StringAssert.Contains("\"cloud_resolution\": \"1536x864\"", s); StringAssert.Contains("\"gpu_ms\": null", s); Assert.IsNull(app.world.camera.targetTexture); yield return Frames(2);
            yield return app.benchmark.Run(f, .1, .3, 1, 30, false, default, e => err = e); Assert.IsNull(err); StringAssert.Contains($"\"resolution\": \"{Screen.width}x{Screen.height}\", \"offscreen\": false", File.ReadAllText(f));
        }
        [UnityTest] public IEnumerator PanelsOpenAndCloseInBothLanguages() { foreach (bool ja in new[] { true, false }) { app.SetLanguage(ja); foreach (var id in new[] { "settings", "about", "help" }) { app.ui.Open(id); yield return Frames(3); Assert.AreEqual(id, app.ui.Overlay); app.ui.Close(); yield return null; Assert.IsNull(app.ui.Overlay); } } Assert.AreEqual(0, app.ErrorCount); }
        [UnityTest] public IEnumerator OverlayKeepsMeasuringWhileStopped() { app.clock.Pause(); int v = app.meter.Version; double t = Time.realtimeSinceStartupAsDouble; while (Time.realtimeSinceStartupAsDouble - t < 1.6) yield return null; Assert.Greater(app.meter.Version, v); Assert.Greater(app.meter.Fps, 0); }
    }
}
