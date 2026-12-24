using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace MissileCircus
{
    /// Stills from the running player. The frame is rendered at the requested size, settled for a number of frames, read back and only reported as saved once the file exists.
    public sealed class CaptureService
    {
        readonly CircusApp app; public bool Busy { get; private set; } public Vector2Int Override { get; private set; } public CaptureService(CircusApp a) => app = a;
        public bool Freeze => Busy;
        /// A batch mode editor has no game view: it never reaches the end of a frame and draws no camera by itself (see CircusApp.LateUpdate).
        public static object EndOfFrame() => Application.isBatchMode ? null : new WaitForEndOfFrame();

        RenderTexture offscreen;
        /// Draws at a size the display cannot show, into a texture instead of the window. Windows keeps a window within the desktop, so this is the only honest way to measure 4K on a smaller panel.
        public string DrawOffscreen(int width, int height)
        {
            if (Busy || Recording || offscreen) return "busy"; int max = SystemInfo.maxTextureSize; if (width < 16 || height < 16 || width > max || height > max) return "size"; var rt = new RenderTexture(width, height, 0, GraphicsFormat.R8G8B8A8_SRGB) { name = "MC Offscreen", hideFlags = HideFlags.HideAndDontSave }; if (!rt.Create()) { UnityEngine.Object.Destroy(rt); return "render texture"; }
            offscreen = rt; app.world.camera.targetTexture = rt; Override = new Vector2Int(width, height); app.world.Cut(); return null;
        }
        public void DrawOnScreen() { if (!offscreen) return; app.world.camera.targetTexture = null; offscreen.Release(); UnityEngine.Object.Destroy(offscreen); offscreen = null; Override = default; app.world.Cut(); }

        /// done(error, path): error is null on success.
        public IEnumerator Take(string path, int width, int height, bool ui, int warm, Action<string, string> done, bool writeJson = true)
        {
            if (Busy) { done?.Invoke("busy", path); yield break; } if (!SafePath.TryResolve(path, out string full)) { done?.Invoke("path not allowed", path); yield break; }
            int max = SystemInfo.maxTextureSize; if (width < 16 || height < 16 || width > max || height > max) { done?.Invoke("size", path); yield break; }
            Busy = true; Override = new Vector2Int(width, height); var cam = app.world.camera; var beauty = new RenderTexture(width, height, 0, GraphicsFormat.R8G8B8A8_SRGB) { name = "MC Capture", hideFlags = HideFlags.HideAndDontSave }; var final = new RenderTexture(width, height, 24, GraphicsFormat.R8G8B8A8_SRGB) { name = "MC CaptureUI", hideFlags = HideFlags.HideAndDontSave }; string error = null;
            if (!beauty.Create() || !final.Create()) error = "render texture"; cam.targetTexture = beauty; app.world.Cut(); app.ui?.SetCapturing(true); var src = beauty;
            for (int i = 0; i < warm && error == null; i++) yield return null;
            if (ui && error == null)
            {   // the panel is drawn on top of a fresh copy of the picture each frame, at the size of the capture
                app.ui.SetCapturing(false); app.ui.SetTarget(final); for (int i = 0; i < 6; i++) { yield return EndOfFrame(); Graphics.Blit(beauty, final); } yield return EndOfFrame(); src = final;
            }
            if (error == null) { yield return EndOfFrame(); var req = AsyncGPUReadback.Request(src, 0, TextureFormat.RGBA32); while (!req.done) yield return null; if (req.hasError) error = "readback"; else { try { var data = req.GetData<byte>(); if (LooksBroken(data, width, height, out string why)) error = why; for (int i = 3; i < data.Length; i += 4) data[i] = 255; bool jpg = full.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase); using var enc = jpg ? ImageConversion.EncodeNativeArrayToJPG(data, GraphicsFormat.R8G8B8A8_SRGB, (uint)width, (uint)height, 0, 92) : ImageConversion.EncodeNativeArrayToPNG(data, GraphicsFormat.R8G8B8A8_SRGB, (uint)width, (uint)height); Directory.CreateDirectory(Path.GetDirectoryName(full)); using (var f = File.Create(full)) f.Write(enc.AsSpan()); if (new FileInfo(full).Length != enc.Length) error = "write"; else if (writeJson) File.WriteAllText(Path.ChangeExtension(full, ".json"), Metadata(width, height, warm)); } catch (Exception e) { error = e.GetType().Name + ": " + e.Message; } } }
            if (ui) app.ui.SetTarget(null); app.ui?.SetCapturing(false); cam.targetTexture = null; beauty.Release(); UnityEngine.Object.Destroy(beauty); final.Release(); UnityEngine.Object.Destroy(final); Override = default; Busy = false; app.world.Cut(); app.meter.ResetWindow(); done?.Invoke(error, full);
        }

        public bool Recording { get; private set; } public double FilmTime { get; private set; } public float FilmStep { get; private set; }

        /// The film as numbered stills and a WAV file. The show clock is stepped by the frame number instead of real time, so no frame is ever dropped, however long it takes to draw.
        public IEnumerator Sequence(string dir, int w, int h, int fps, double start, double seconds, int settle, Action<string> done)
        {
            Directory.CreateDirectory(dir); var rt = new RenderTexture(w, h, 0, GraphicsFormat.R8G8B8A8_SRGB) { name = "MC Film", hideFlags = HideFlags.HideAndDontSave }; rt.Create(); var cam = app.world.camera; cam.targetTexture = rt; Override = new Vector2Int(w, h); app.ui.SetCapturing(true); app.clock.Jump(start); app.clock.Play(); FilmTime = start; FilmStep = 1f / fps; Recording = true; app.world.post.FilmBlur = true;
            int count = (int)Math.Round(Math.Min(seconds, DemoClock.Duration - start) * fps), pending = 0, failed = 0, shot = -1; string error = null; var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < count && failed == 0; i++)
            {
                FilmTime = start + i / (double)fps; yield return EndOfFrame(); if (app.world.shotIndex != shot) { shot = app.world.shotIndex; for (int k = 0; k < settle; k++) yield return EndOfFrame(); } // after a cut the temporal filters settle before the first frame is kept
                while (Volatile.Read(ref pending) > 7) yield return EndOfFrame(); string file = Path.Combine(dir, $"f{i:00000}.jpg"); Interlocked.Increment(ref pending);
                AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32, r =>
                {
                    if (r.hasError) { Interlocked.Increment(ref failed); Interlocked.Decrement(ref pending); return; } var px = r.GetData<byte>().ToArray();
                    Task.Run(() => { try { File.WriteAllBytes(file, ImageConversion.EncodeArrayToJPG(px, GraphicsFormat.R8G8B8A8_SRGB, (uint)w, (uint)h, 0, 92)); } catch (Exception) { Interlocked.Increment(ref failed); } finally { Interlocked.Decrement(ref pending); } });
                });
                if (i % (fps * 10) == 0) Debug.Log($"[Sequence] {FilmTime:F0} s of film after {clock.Elapsed.TotalSeconds:F0} s");
            }
            while (Volatile.Read(ref pending) > 0) yield return null; Recording = false; app.world.post.FilmBlur = false; cam.targetTexture = null; rt.Release(); UnityEngine.Object.Destroy(rt); Override = default; app.ui.SetCapturing(false); app.clock.Pause(); if (failed > 0) error = failed + " frames failed";
            if (error == null) { app.audioDirector.Complete(); while (!app.audioDirector.Ready) yield return null; WriteWav(Path.Combine(dir, "film.wav"), app.audioDirector.FilmMix((float)start, count / (float)fps)); File.WriteAllText(Path.Combine(dir, "film.json"), $"{{ \"frames\": {count}, \"fps\": {fps}, \"width\": {w}, \"height\": {h}, \"commit\": \"{app.report.build.commit}\", \"quality\": \"{app.quality.level}\", \"style\": \"{app.world.style}\" }}\n"); }
            done?.Invoke(error);
        }
        public static void WriteWav(string path, short[] s) { using var f = new BinaryWriter(File.Create(path)); int n = s.Length * 2, rate = AudioDirector.Rate; f.Write(0x46464952); f.Write(36 + n); f.Write(0x45564157); f.Write(0x20746d66); f.Write(16); f.Write((short)1); f.Write((short)2); f.Write(rate); f.Write(rate * 4); f.Write((short)4); f.Write((short)16); f.Write(0x61746164); f.Write(n); var b = new byte[n]; Buffer.BlockCopy(s, 0, b, 0, n); f.Write(b); }

        /// Catches the failures a file size cannot show: an all black frame (outside the epilogue), the magenta of a missing shader, or NaN blocks.
        bool LooksBroken(Unity.Collections.NativeArray<byte> d, int w, int h, out string why) { long sum = 0; int mag = 0, n = 0; for (int i = 0; i + 3 < d.Length; i += 4 * 97) { int r = d[i], g = d[i + 1], b = d[i + 2]; sum += r + g + b; if (r > 245 && g < 12 && b > 245) mag++; n++; } why = sum == 0 ? "black image" : mag > n / 50 ? "magenta image" : null; return why != null; }

        string Metadata(int w, int h, int warm)
        {
            var c = app.world.camera.transform; var ci = CultureInfo.InvariantCulture; string V(Vector3 v) => string.Format(ci, "[{0:0.###}, {1:0.###}, {2:0.###}]", v.x, v.y, v.z); var cl = app.world.sky.Size; var sm = app.world.smoke.Size; var q = c.rotation; string S(string s) => (s ?? "").Replace("\\", "/").Replace("\"", "'");
            return "{\n" + string.Format(ci, "  \"time\": {0:0.####}, \"chapter\": \"{1}\", \"shot\": \"{2}\", \"seed\": {3},\n", app.clock.Time, Score.Chapters[Score.ChapterAt((float)app.clock.Time)].id, app.world.shots.NameAt((float)app.clock.Time), app.world.score.data.seed) + string.Format(ci, "  \"camera\": {{ \"mode\": \"{0}\", \"position\": {1}, \"rotation\": [{2:0.#####}, {3:0.#####}, {4:0.#####}, {5:0.#####}], \"fov\": {6:0.##} }},\n", app.rig.mode, V(c.position), q.x, q.y, q.z, q.w, app.world.camera.fieldOfView)
                + $"  \"quality\": \"{app.quality.level}\", \"style\": \"{app.world.style}\", \"size\": \"{w}x{h}\", \"clouds\": \"{cl.x}x{cl.y}\", \"smoke\": \"{sm.x}x{sm.y}\", \"settle_frames\": {warm},\n  \"smoke_drawn\": {app.world.smoke.DrawnPuffs}, \"missiles\": {app.world.crafts.MissilesDrawn}, \"gpu\": \"{S(SystemInfo.graphicsDeviceName)}\", \"api\": \"{AppReport.Api}\",\n  \"version\": \"{S(app.report.build.version)}\", \"commit\": \"{S(app.report.build.commit)}\", \"unity\": \"{S(app.report.build.unityVersion)}\"\n}}\n";
        }
        public static string PhotoName(double t) => Path.Combine(SafePath.Photos, string.Format(CultureInfo.InvariantCulture, "MissileCircus_{0:yyyyMMdd_HHmmss}_{1:000.00}s.png", DateTime.Now, t));
    }
}
