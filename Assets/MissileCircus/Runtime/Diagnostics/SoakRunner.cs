using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;

namespace MissileCircus
{
    /// Loops the show for a long time, disturbs it the way a visitor would once per lap, and records memory and frame times so that a leak shows as a slope.
    public sealed class SoakRunner
    {
        /// What a visitor does, one move per interval. A single kind can be repeated quickly to find which one a growing number belongs to.
        public static readonly string[] Moves = { "camera", "cel", "cinematic", "medium", "high", "reverse", "style", "quality", "seek", "none" };
        readonly CircusApp app; public SoakRunner(CircusApp a) => app = a;
        struct Row { public double t, film, ms, p99; public long alloc, reserved, mono, gfx, gpuBuffers; public int errors; public string note; }
        static string F(double v) => double.IsNaN(v) || double.IsInfinity(v) ? "null" : v.ToString("0.###", CultureInfo.InvariantCulture);

        public IEnumerator Run(string path, double seconds, double every, int only, Action<string> done)
        {
            var rows = new List<Row>(); var c = app.clock; c.Loop = true; c.SetSpeed(1.0); c.Jump(0); c.Play(); double begin = Time.realtimeSinceStartupAsDouble, next = begin + every, disturb = begin + every * .5; int step = 0; string note = "", error = null; var ms = new List<float>(8192); double last = begin; bool stoppedMoves = true; int laps = 0; double prevFilm = 0;
            while (last - begin < seconds)
            {
                yield return null; double now = Time.realtimeSinceStartupAsDouble; ms.Add((float)((now - last) * 1000)); last = now; if (c.Time < prevFilm - 100) laps++; prevFilm = c.Time;
                if (now >= disturb)
                {
                    disturb += every; step++; switch (only >= 0 ? only : (step - 1) % 6)
                    {
                        case 0: // the show stops, the camera keeps flying
                            { c.Pause(); double at = c.Time; app.rig.SetMode(CameraMode.Free); yield return null; var p = app.rig.position; for (int i = 0; i < 90; i++) { app.rig.Update(new CameraInput { move = Vector3.forward, look = new Vector2(2, 0) }, 1 / 60f, false); yield return null; } bool ok = (app.rig.position - p).magnitude > 1 && c.Time == at; stoppedMoves &= ok; note = ok ? "free camera moved while stopped" : "FREE CAMERA DID NOT MOVE"; app.rig.SetMode(CameraMode.Director); c.Play(); break; }
                        case 1: app.SetStyle(VisualStyle.Cel); note = "cel"; break;
                        case 2: app.SetStyle(VisualStyle.Cinematic); c.Jump(143); note = "cinematic, seek"; break;
                        case 3: app.SetQuality(QualityLevel.Medium); note = "medium"; break;
                        case 4: app.SetQuality(QualityLevel.High); note = "high"; break;
                        case 5: c.Reverse = true; yield return new WaitForSecondsRealtime(4); c.Reverse = false; note = "reverse 4 s"; break;
                        case 6: app.SetStyle(step % 2 == 0 ? VisualStyle.Cinematic : VisualStyle.Cel); note = "style"; break;
                        case 7: app.SetQuality(step % 2 == 0 ? QualityLevel.High : QualityLevel.Medium); note = "quality"; break;
                        case 8: c.Jump(step * 37 % 170); note = "seek"; break;
                    }
                    last = Time.realtimeSinceStartupAsDouble; ms.Clear();
                }
                if (now < next) continue; next += every; var a = ms.ToArray(); Array.Sort(a); double sum = 0; foreach (var x in a) sum += x;
                rows.Add(new Row { t = now - begin, film = c.Time, ms = a.Length > 0 ? sum / a.Length : double.NaN, p99 = a.Length > 0 ? a[(int)(a.Length * .99f)] : double.NaN, alloc = Profiler.GetTotalAllocatedMemoryLong(), reserved = Profiler.GetTotalReservedMemoryLong(), mono = Profiler.GetMonoUsedSizeLong(), gfx = Profiler.GetAllocatedMemoryForGraphicsDriver(), errors = app.ErrorCount, note = note }); note = ""; ms.Clear(); Debug.Log($"[Soak] {rows.Count} {F(rows[^1].t)} s, {F(rows[^1].ms)} ms, {rows[^1].alloc >> 20} MB, errors {app.ErrorCount}");
            }
            // slope over the second half: start-up caches are filled by then
            double Slope(Func<Row, double> f) { int s = rows.Count / 2, n = rows.Count - s; if (n < 3) return double.NaN; double mx = 0, my = 0; for (int i = s; i < rows.Count; i++) { mx += rows[i].t; my += f(rows[i]); } mx /= n; my /= n; double xy = 0, xx = 0; for (int i = s; i < rows.Count; i++) { xy += (rows[i].t - mx) * (f(rows[i]) - my); xx += (rows[i].t - mx) * (rows[i].t - mx); } return xy / xx * 60 / 1048576; }
            var b = new StringBuilder("{\n"); b.Append($"  \"version\": \"{app.report.build.version}\", \"commit\": \"{app.report.build.commit}\", \"utc\": \"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}\", \"resolution\": \"{Screen.width}x{Screen.height}\", \"seconds\": {F(last - begin)}, \"laps\": {laps}, \"errors\": {app.ErrorCount}, \"free_camera_while_stopped\": {(stoppedMoves ? "true" : "false")},\n  \"alloc_mb_per_min\": {F(Slope(r => r.alloc))}, \"gfx_mb_per_min\": {F(Slope(r => r.gfx))}, \"mono_mb_per_min\": {F(Slope(r => r.mono))},\n  \"rows\": [\n");
            for (int i = 0; i < rows.Count; i++) { var r = rows[i]; b.Append($"    {{ \"t\": {F(r.t)}, \"film\": {F(r.film)}, \"ms\": {F(r.ms)}, \"p99\": {F(r.p99)}, \"alloc_mb\": {F(r.alloc / 1048576.0)}, \"reserved_mb\": {F(r.reserved / 1048576.0)}, \"mono_mb\": {F(r.mono / 1048576.0)}, \"gfx_mb\": {(r.gfx > 0 ? F(r.gfx / 1048576.0) : "null")}, \"errors\": {r.errors}, \"note\": \"{r.note}\" }}{(i < rows.Count - 1 ? "," : "")}\n"); }
            b.Append("  ]\n}\n"); try { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, b.ToString()); } catch (Exception e) { error = e.GetType().Name; }
            if (error == null && (rows.Count == 0 || !stoppedMoves)) error = "incomplete"; done?.Invoke(error);
        }
    }
}
