using System;
using System.Collections;
using System.Globalization;
using System.IO;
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
