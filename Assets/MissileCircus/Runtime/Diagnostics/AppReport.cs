using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace MissileCircus
{
    /// A line of the About panel. status: 1 running, 0 present but switched off, -1 not available.
    public struct ModuleInfo { public string name, ja, en; public int status; }

    /// Facts about this build and this run. Nothing here identifies a person or a machine: no names, no paths, no serials.
    public sealed class AppReport
    {
        readonly CircusApp app; public readonly BuildInfo build = new(); const string NA = "N/A";
        public AppReport(CircusApp a) { app = a; if (a.assets.buildInfo) try { JsonUtility.FromJsonOverwrite(a.assets.buildInfo.text, build); } catch { } if (Application.isEditor) build.configuration = "Editor"; else build.configuration = Debug.isDebugBuild ? "Development" : "Release"; }
        static string F(double v, string f = "F1") => double.IsNaN(v) || v < 0 ? NA : v.ToString(f, CultureInfo.InvariantCulture); static string N(long v) => v < 0 ? NA : v.ToString("N0", CultureInfo.InvariantCulture);
        public static string Api => SystemInfo.graphicsDeviceType switch { UnityEngine.Rendering.GraphicsDeviceType.Direct3D12 => "Direct3D 12", UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 => "Direct3D 11", var x => x.ToString() };
        /// What is being drawn: the window, or the size asked for while a still or a film is recorded or a benchmark draws off the screen.
        public Vector2Int Size { get { var o = app.capture.Override; return o.x > 0 ? o : new(Screen.width, Screen.height); } }
        public string ShortLine1 => $"Unity {build.unityVersion} · HDRP {build.hdrpVersion} · {Api}"; public string ShortLine2 => $"v{build.version} {build.configuration} · {app.quality.en} · {Size.x}×{Size.y}";

        public List<(string, string)> Build() { bool j = L.Ja; return new() { (j ? "アプリ" : "Application", "MISSILE CIRCUS — BEYOND THE SKY"), (j ? "バージョン" : "Version", build.version), (j ? "ビルド日時" : "Built", build.buildTimeUtc), (j ? "Git コミット" : "Git commit", build.commit), (j ? "ビルド種別" : "Configuration", build.configuration), (j ? "対象" : "Target", build.platform), ("Unity", build.unityVersion), ("HDRP", build.hdrpVersion), ("Unity CLI", build.unityCliVersion), ("Scripting backend", build.scriptingBackend), ("Graphics APIs", build.graphicsApis), (j ? "色空間" : "Colour space", build.colorSpace) }; }
        public List<(string, string)> Runtime()
        {
            bool j = L.Ja; var w = app.world; var c = w.sky.Size; var s = w.smoke.Size; var m = app.meter; return new() { ("OS", SystemInfo.operatingSystem), ("CPU", $"{SystemInfo.processorType.Trim()} ({SystemInfo.processorCount} threads)"), ("GPU", SystemInfo.graphicsDeviceName), ("RAM", SystemInfo.systemMemorySize > 0 ? $"{SystemInfo.systemMemorySize / 1024f:F1} GB" : NA), ("VRAM", SystemInfo.graphicsMemorySize > 0 ? $"{SystemInfo.graphicsMemorySize / 1024f:F1} GB" : NA),
                (j ? "実行中の API" : "Active API", $"{Api} ({SystemInfo.graphicsDeviceVersion})"), (j ? "ドライバ" : "Driver", Driver()), (j ? "表示解像度" : "Output", $"{Size.x} × {Size.y}"), (j ? "内部解像度" : "Internal", $"{(j ? "機体" : "craft")} {Size.x}×{Size.y} / {(j ? "雲" : "clouds")} {c.x}×{c.y} / {(j ? "煙" : "smoke")} {s.x}×{s.y}"), (j ? "画質" : "Quality", (j ? app.quality.ja : app.quality.en) + (app.settings.autoResolution ? (j ? "（自動解像度）" : " (auto resolution)") : "")), ("VSync", QualitySettings.vSyncCount > 0 ? "On" : "Off"), (j ? "FPS 制限" : "FPS limit", Application.targetFrameRate > 0 ? Application.targetFrameRate.ToString() : (j ? "なし" : "None")), ("CPU / GPU", $"{F(m.CpuMs)} / {F(m.GpuMs)} ms"), (j ? "音声" : "Audio", app.audioDirector && app.audioDirector.Ready ? $"{app.audioDirector.OutputRate} Hz stereo, {app.audioDirector.OutputLatency * 1000:F0} ms" : NA) };
        }
        static string Driver() { var v = SystemInfo.graphicsDeviceVersion; int i = v.IndexOf("driver", StringComparison.OrdinalIgnoreCase); return i > 0 ? v.Substring(i).Trim(' ', ']', ')') : NA; }
        public List<(string, string)> Content()
        {
            bool j = L.Ja; var w = app.world; var d = w.score.data; long missiles = 0; foreach (var t in d.tracks) if (t.missile && t.rank < app.quality.rank) missiles++; return new() { (j ? "章" : "Chapters", Score.Chapters.Length.ToString()), (j ? "長さ" : "Length", "180.0 s"), ("Seed", d.seed.ToString()), (j ? "軌跡（この画質 / 全体）" : "Trails (this quality / total)", $"{N(missiles)} / {N(d.missileTracks)}"), (j ? "煙イベント総数" : "Smoke events", N(d.smokeEvents)), (j ? "軌道サンプル" : "Path samples", N(d.samples.Count)), (j ? "いま飛翔中 / 表示" : "Flying now / drawn", $"{w.crafts.MissilesActive} / {w.crafts.MissilesDrawn}"), (j ? "生存する煙（推定）" : "Live smoke (estimate)", N(w.smoke.LiveEstimate)), (j ? "描画した煙" : "Smoke drawn", N(w.smoke.DrawnPuffs)), (j ? "機体" : "Crafts", w.score.crafts.Count.ToString()), (j ? "生成メッシュ" : "Generated meshes", w.crafts.MeshCount.ToString()), (j ? "音符" : "Notes", app.audioDirector ? N(app.audioDirector.NoteCount) : NA), (j ? "表現" : "Style", w.style.ToString()) };
        }
        /// The architecture list is read off the objects that exist, so a feature that is off or missing says so.
        public List<ModuleInfo> Architecture()
        {
            var w = app.world; static int On(bool exists, bool active = true) => !exists ? -1 : active ? 1 : 0; return new()
            {
                new() { name = "DemoClock", ja = "倍精度の演出時計。停止・逆再生・コマ送り", en = "Double precision show clock: pause, reverse, step", status = On(app.clock != null) }, new() { name = "Score", ja = "180秒の軌道・機体・爆発・光を C# の関数から生成", en = "180 s of paths, crafts, bursts and lights from C# functions", status = On(w.score != null) }, new() { name = "CraftFactory", ja = "断面のロフトと翼型から機体メッシュを生成", en = "Craft meshes lofted from profiles and airfoils", status = On(w.crafts != null, w.crafts.showCrafts) }, new() { name = "SkySystem", ja = "大気散乱 LUT、体積雲、海、体積影（Compute）", en = "Scattering tables, volumetric clouds, ocean, shafts (compute)", status = On(w.sky != null, w.showClouds) }, new() { name = "SmokeSystem", ja = "時刻から直接求める GPU 煙、基数ソート、6方向照明", en = "Stateless GPU smoke, radix sort, six-way lighting", status = On(w.smoke != null, w.showSmoke) },
                new() { name = "LightForms", ja = "Infinity 章の光の帯（頂点シェーダー）", en = "Ribbons of light of the Infinity chapter (vertex shader)", status = On(w.forms != null, w.showForms) }, new() { name = "GlowSystem", ja = "推進光、火花、閃光", en = "Engines, sparks, flashes", status = On(w.glow != null, w.showGlow) }, new() { name = "PostStack", ja = "HDRP の露出・ブルーム・ACES・TAA", en = "HDRP exposure, bloom, ACES, TAA", status = On(w.post != null) }, new() { name = "CameraRig", ja = "自動・自由・追従・周回・光跡・俯瞰", en = "Director, free, follow, orbit, trail, overview", status = On(app.rig != null) }, new() { name = "AudioDirector", ja = "Burst で合成した 72 小節と実時間の空間ミックス", en = "72 bars synthesised with Burst, live spatial mix", status = On(app.audioDirector, app.audioDirector && app.audioDirector.Ready && !app.settings.mute) }, new() { name = "ExplorerUI", ja = "UI Toolkit をコードだけで構築", en = "UI Toolkit, built entirely in code", status = On(app.ui != null) }, new() { name = "CaptureService", ja = "静止画と撮影条件 JSON の保存", en = "Stills with their settings as JSON", status = On(app.capture != null) }, new() { name = "BenchmarkRunner", ja = "固定条件の計測", en = "Measurements under fixed conditions", status = On(app.benchmark != null, app.benchmark != null && app.benchmark.Running) },
            };
        }
        public static readonly (string, string)[] Flow = { ("時刻 t", "Time t"), ("C# 評価", "C# evaluate"), ("Compute", "Compute"), ("HDRP GBuffer", "HDRP GBuffer"), ("雲・煙・光の合成", "Clouds, smoke, light"), ("HDRP Post", "HDRP post"), ("UI Toolkit", "UI Toolkit") };

        static string Esc(string s) => s == null ? "null" : "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ") + "\"";
        static void Section(StringBuilder b, string name, List<(string, string)> l, bool last = false) { b.Append("  ").Append(Esc(name)).Append(": {\n"); for (int i = 0; i < l.Count; i++) b.Append("    ").Append(Esc(l[i].Item1)).Append(": ").Append(Esc(l[i].Item2)).Append(i < l.Count - 1 ? ",\n" : "\n"); b.Append(last ? "  }\n" : "  },\n"); }
        public string ToJson() { var b = new StringBuilder("{\n"); Section(b, "build", Build()); Section(b, "runtime", Runtime()); var a = new List<(string, string)>(); foreach (var m in Architecture()) a.Add((m.name, m.status > 0 ? "active" : m.status == 0 ? "off" : "unavailable")); Section(b, "architecture", a); Section(b, "content", Content()); var f = app.meter; f.UpdatePercentiles(); Section(b, "performance", new() { ("fps", F(f.Fps)), ("frame_ms", F(f.Ms, "F2")), ("cpu_ms", F(f.CpuMs, "F2")), ("gpu_ms", F(f.GpuMs, "F2")), ("p95_ms", F(f.P95, "F2")), ("p99_ms", F(f.P99, "F2")), ("low1_fps", F(f.Low1)), ("audio_sync_ms", app.audioDirector ? F(Math.Abs(app.audioDirector.SyncErrorMs), "F1") : NA) }, true); return b.Append("}\n").ToString(); }
        public string Export() { try { Directory.CreateDirectory(SafePath.Diagnostics); string p = Path.Combine(SafePath.Diagnostics, "diagnostics_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".json"); File.WriteAllText(p, ToJson()); return File.Exists(p) ? p : null; } catch (Exception e) { Debug.LogWarning("[Report] " + e.GetType().Name); return null; } }
    }
}
