using System;
using System.Collections.Generic;
using System.Globalization;

namespace MissileCircus
{
    /// The --demo-* contract of MASTER_SPEC 17.4. Unknown or malformed values are errors, never silently ignored.
    public sealed class AppArgs
    {
        public static readonly string[] Layers = { "clouds", "smoke", "glow", "forms", "crafts", "ao", "blur", "post" }; public string[] hide = Array.Empty<string>(); public string chapter, camera, style, quality, capture, capturePlan, sequence, benchmark, ui, language, soakOnly; public double soakEvery = 30; public double? time; public double duration = 180, warmup = 30; public int runs = 1, fps = 60, settle = 12; public bool paused, autoExit, selfTest, soak, mute; public float[] pose; public float fov; public int warmFrames = 48, width, height, stress; public readonly List<string> errors = new();
        public bool hosted; public bool Automated => hosted || soak || capture != null || capturePlan != null || sequence != null || benchmark != null || selfTest;

        public static AppArgs Parse(string[] a)
        {
            var r = new AppArgs();
            for (int i = 0; i < a.Length; i++)
            {
                if (!a[i].StartsWith("--demo-", StringComparison.Ordinal)) continue; string k = a[i];
                string Next() { if (i + 1 < a.Length && !a[i + 1].StartsWith("--", StringComparison.Ordinal)) return a[++i]; r.errors.Add(k + " needs a value"); return ""; }
                double Num(double min, double max) { string s = Next(); if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v >= min && v <= max) return v; r.errors.Add($"{k} {s}: expected {min.ToString(CultureInfo.InvariantCulture)}..{max.ToString(CultureInfo.InvariantCulture)}"); return min; }
                string One(params string[] ok) { string s = Next(); foreach (var o in ok) if (string.Equals(o, s, StringComparison.OrdinalIgnoreCase)) return o; r.errors.Add($"{k} {s}: expected {string.Join("|", ok)}"); return ok[0]; }
                switch (k)
                {
                    case "--demo-chapter": r.chapter = One(Array.ConvertAll(Score.Chapters, c => c.id)); break;
                    case "--demo-time": r.time = Num(0, 180); break;
                    case "--demo-camera": r.camera = One("director", "free", "follow", "orbit", "trail", "overview", "photo"); break;
                    case "--demo-style": r.style = One("Cinematic", "Cel"); break;
                    case "--demo-quality": r.quality = One("Low", "Medium", "High", "Ultra"); break;
                    case "--demo-paused": r.paused = true; break;
                    case "--demo-capture": r.capture = Next(); break;
                    case "--demo-capture-plan": r.capturePlan = Next(); break;
                    case "--demo-sequence": r.sequence = Next(); break;
                    case "--demo-fps": r.fps = (int)Num(1, 120); break;
                    case "--demo-settle": r.settle = (int)Num(0, 120); break;
                    case "--demo-benchmark": r.benchmark = Next(); break;
                    case "--demo-duration": r.duration = Num(1, 7200); break;
                    case "--demo-warmup": r.warmup = Num(0, 600); break;
                    case "--demo-runs": r.runs = (int)Num(1, 20); break;
                    case "--demo-ui": r.ui = One("film", "explore", "studio", "hidden"); break;
                    case "--demo-hide": r.hide = Next().Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries); foreach (var h in r.hide) if (Array.IndexOf(Layers, h) < 0) r.errors.Add($"{k} {h}: expected {string.Join("|", Layers)}"); break;
                    case "--demo-language": r.language = One("ja", "en"); break;
                    case "--demo-auto-exit": r.autoExit = true; break;
                    case "--demo-self-test": r.selfTest = true; break;
                    case "--demo-soak": r.soak = true; break;
                    case "--demo-soak-every": r.soakEvery = Num(.5, 600); break;
                    case "--demo-soak-only": r.soakOnly = One(SoakRunner.Moves); break;
                    case "--demo-mute": r.mute = true; break;
                    case "--demo-warm-frames": r.warmFrames = (int)Num(1, 600); break;
                    case "--demo-size": { var s = Next().Split('x'); if (s.Length == 2 && int.TryParse(s[0], out int w) && int.TryParse(s[1], out int h) && w is >= 320 and <= 7680 && h is >= 180 and <= 4320) { r.width = w; r.height = h; } else r.errors.Add(k + ": expected WxH"); break; }
                    case "--demo-pose": { var s = Next().Split(','); var p = new float[s.Length]; bool ok = s.Length is 5 or 6; for (int j = 0; j < s.Length && ok; j++) ok = float.TryParse(s[j], NumberStyles.Float, CultureInfo.InvariantCulture, out p[j]); if (ok) r.pose = p; else r.errors.Add(k + ": expected x,y,z,yaw,pitch[,fov]"); break; }
                    default: r.errors.Add("unknown argument " + k); break;
                }
            }
            return r;
        }
    }
}
