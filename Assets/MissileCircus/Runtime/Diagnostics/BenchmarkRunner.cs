using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;

namespace MissileCircus
{
    /// Plays the film under fixed conditions and writes what was measured. Values that the platform does not provide are null, never estimated.
    public sealed class BenchmarkRunner
    {
        readonly CircusApp app; public bool Running { get; private set; } public string Status { get; private set; } = ""; public BenchmarkRunner(CircusApp a) => app = a;
        sealed class Acc { public string name; public readonly List<float> ms = new(16384), cpu = new(16384), gpu = new(16384); public double puffs, missiles; public long maxPuffs, maxLive; public int n, dropped; }
        static string F(double v) => double.IsNaN(v) || double.IsInfinity(v) ? "null" : v.ToString("0.###", CultureInfo.InvariantCulture);
        static double Avg(List<float> l) { if (l.Count == 0) return double.NaN; double s = 0; foreach (var x in l) s += x; return s / l.Count; } static double Pct(float[] sorted, double p) => sorted.Length == 0 ? double.NaN : sorted[Math.Min(sorted.Length - 1, (int)(sorted.Length * p))];
        static void Write(StringBuilder b, Acc a, string ind) { var s = a.ms.ToArray(); Array.Sort(s); int k = Math.Max(1, s.Length / 100); double w = 0; for (int i = 0; i < k && s.Length > 0; i++) w += s[s.Length - 1 - i]; b.Append($"{{ \"name\": \"{a.name}\", \"frames\": {s.Length}, \"fps_avg\": {F(1000 / Avg(a.ms))}, \"ms_avg\": {F(Avg(a.ms))}, \"ms_p50\": {F(Pct(s, .5))}, \"ms_p95\": {F(Pct(s, .95))}, \"ms_p99\": {F(Pct(s, .99))}, \"ms_max\": {F(Pct(s, 1))}, \"fps_low1\": {F(s.Length > 0 ? 1000 * k / w : double.NaN)}, \"cpu_ms\": {F(Avg(a.cpu))}, \"gpu_ms\": {F(Avg(a.gpu))}, \"gpu_samples\": {a.gpu.Count}, \"gpu_dropped\": {a.dropped}, \"smoke_drawn_avg\": {F(a.n > 0 ? a.puffs / a.n : double.NaN)}, \"smoke_drawn_max\": {a.maxPuffs}, \"smoke_live_max\": {a.maxLive}, \"missiles_avg\": {F(a.n > 0 ? a.missiles / a.n : double.NaN)} }}"); }

        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        /// Processor time spent by every other program so far, in seconds. A measurement made next to a busy neighbour has to say so.
        static double Others() { try { if (!GetSystemTimes(out long i, out long k, out long u)) return double.NaN; using var p = System.Diagnostics.Process.GetCurrentProcess(); return (k + u - i) / 1e7 - p.TotalProcessorTime.TotalSeconds; } catch (Exception) { return double.NaN; } }

        /// A size other than zero is drawn off the screen (see CaptureService.DrawOffscreen). FrameTimingManager then returns 0.02 to 0.1 ms for frames that take 9 to 38 ms, so CPU and GPU times are reported as missing. Returns through done: null on success, else the reason.
        public IEnumerator Run(string path, double warmup, double duration, int runs, double start, bool fixedTime, Vector2Int size, Action<string> done)
        {
            if (size.x > 0 && app.capture.DrawOffscreen(size.x, size.y) is string refused) { done?.Invoke(refused); yield break; }
            Running = true; var set = app.settings; bool auto = set.autoResolution; set.autoResolution = false; int vs = QualitySettings.vSyncCount, tf = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; var all = new List<(Acc, List<Acc>, long, double)>(); string error = null; long mem0 = Profiler.GetTotalAllocatedMemoryLong(); var ft = new FrameTiming[1]; int gc0 = GC.CollectionCount(0);
            app.clock.Loop = true; app.clock.Reverse = false; app.clock.SetSpeed(1.0); app.clock.Jump(start); if (fixedTime) app.clock.Pause(); else app.clock.Play(); double t0 = Time.realtimeSinceStartupAsDouble; while (Time.realtimeSinceStartupAsDouble - t0 < warmup) { Status = $"warm-up {Time.realtimeSinceStartupAsDouble - t0:F0}/{warmup:F0} s"; yield return null; }
            for (int r = 0; r < runs; r++)
            {
                app.clock.Jump(start); var total = new Acc { name = "run " + (r + 1) }; var ch = new List<Acc>(); foreach (var c in Score.Chapters) ch.Add(new Acc { name = c.id }); yield return null; yield return null; double last = Time.realtimeSinceStartupAsDouble, begin = last, others = Others();
                while (last - begin < duration)
                {
                    yield return null; double now = Time.realtimeSinceStartupAsDouble; float ms = (float)((now - last) * 1000); last = now; var a = ch[Score.ChapterAt((float)app.clock.Time)]; float cpu = 0, gpu = 0; if (size.x == 0 && FrameTimingManager.GetLatestTimings(1, ft) > 0) { cpu = (float)FrameMeter.Cpu(ft[0]); gpu = (float)ft[0].gpuFrameTime; } int p = app.world.smoke.DrawnPuffs, l = app.world.smoke.LiveEstimate, m = app.world.crafts.MissilesDrawn;
                    foreach (var q in new[] { total, a }) { q.ms.Add(ms); if (FrameMeter.Valid(cpu)) q.cpu.Add(cpu); if (FrameMeter.Valid(gpu)) q.gpu.Add(gpu); else if (gpu > 0) q.dropped++; q.puffs += p; q.missiles += m; q.maxPuffs = Math.Max(q.maxPuffs, p); q.maxLive = Math.Max(q.maxLive, l); q.n++; } Status = $"run {r + 1}/{runs}  {now - begin:F0}/{duration:F0} s";
                }
                all.Add((total, ch, Profiler.GetTotalAllocatedMemoryLong(), (Others() - others) / (last - begin)));
            }
            var b = new StringBuilder("{\n"); var bi = app.report.build; string E(string s) => (s ?? "").Replace("\\", "/").Replace("\"", "'"); var cs = app.world.sky.Size; var ss = app.world.smoke.Size; var px = app.report.Size;
            b.Append($"  \"version\": \"{E(bi.version)}\", \"commit\": \"{E(bi.commit)}\", \"configuration\": \"{E(bi.configuration)}\", \"utc\": \"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}\",\n  \"gpu\": \"{E(SystemInfo.graphicsDeviceName)}\", \"api\": \"{E(AppReport.Api)}\", \"cpu\": \"{E(SystemInfo.processorType.Trim())}\", \"os\": \"{E(SystemInfo.operatingSystem)}\",\n  \"resolution\": \"{px.x}x{px.y}\", \"offscreen\": {(size.x > 0 ? "true" : "false")}, \"cloud_resolution\": \"{cs.x}x{cs.y}\", \"smoke_resolution\": \"{ss.x}x{ss.y}\", \"quality\": \"{app.quality.level}\", \"style\": \"{app.world.style}\", \"camera\": \"{app.rig.mode}\", \"fixed_time\": {(fixedTime ? F(start) : "null")},\n  \"warmup_s\": {F(warmup)}, \"duration_s\": {F(duration)}, \"vsync\": false, \"fps_limit\": null, \"auto_resolution\": false, \"startup_s\": {F(app.StartupSeconds)}, \"world_build_s\": {F(app.WorldSeconds)}, \"music_synthesis_s\": {(app.audioDirector.Ready ? F(app.audioDirector.GenerationSeconds) : "null")},\n  \"memory_start_mb\": {F(mem0 / 1048576.0)}, \"gc_collections\": {GC.CollectionCount(0) - gc0}, \"gc_alloc_per_frame\": {(app.meter.GcPerFrame >= 0 ? app.meter.GcPerFrame.ToString() : "null")}, \"draw_calls\": {(app.meter.DrawCalls >= 0 ? app.meter.DrawCalls.ToString() : "null")}, \"audio_sync_max_ms\": {F(app.audioDirector.SyncErrorMaxMs)},\n  \"runs\": [\n");
            for (int i = 0; i < all.Count; i++) { b.Append("    { \"total\": "); Write(b, all[i].Item1, ""); b.Append($", \"memory_mb\": {F(all[i].Item3 / 1048576.0)}, \"other_cpu_cores\": {F(all[i].Item4)}, \"chapters\": [\n"); bool first = true; foreach (var c in all[i].Item2) { if (c.ms.Count == 0) continue; if (!first) b.Append(",\n"); first = false; b.Append("      "); Write(b, c, ""); } b.Append("\n    ] }").Append(i < all.Count - 1 ? ",\n" : "\n"); }
            b.Append("  ]\n}\n"); try { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, b.ToString()); if (new FileInfo(path).Length < 10) error = "empty report"; } catch (Exception e) { error = e.GetType().Name + " " + e.Message; }
            app.capture.DrawOnScreen(); set.autoResolution = auto; QualitySettings.vSyncCount = vs; Application.targetFrameRate = tf; Running = false; Status = ""; done?.Invoke(error);
        }
    }
}
