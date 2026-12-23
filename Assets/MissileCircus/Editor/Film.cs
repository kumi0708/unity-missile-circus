using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEditor.Media;
using UnityEngine;

namespace MissileCircus.Editor
{
    /// Turns the stills and the WAV written by the player (--demo-sequence) into one MP4 with the encoder that ships with the Editor.
    /// The stills are decoded by Windows (GDI+): Texture2D.LoadImage would upload every one of them to the GPU, which runs out of memory inside one long call.
    public static unsafe class Film
    {
        [Serializable] sealed class Info { public int frames, fps, width, height; }
        [StructLayout(LayoutKind.Sequential)] struct StartupInput { public uint version; public IntPtr callback; public int a, b; }
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int x, y, w, h; }
        [StructLayout(LayoutKind.Sequential)] struct BitmapData { public uint width, height; public int stride, format; public IntPtr scan0, reserved; }
        [DllImport("gdiplus.dll")] static extern int GdiplusStartup(out IntPtr token, ref StartupInput input, IntPtr output);
        [DllImport("gdiplus.dll")] static extern void GdiplusShutdown(IntPtr token);
        [DllImport("gdiplus.dll", CharSet = CharSet.Unicode)] static extern int GdipCreateBitmapFromFile(string file, out IntPtr bitmap);
        [DllImport("gdiplus.dll")] static extern int GdipBitmapLockBits(IntPtr bitmap, ref Rect rect, uint flags, int format, ref BitmapData data);
        [DllImport("gdiplus.dll")] static extern int GdipBitmapUnlockBits(IntPtr bitmap, ref BitmapData data);
        [DllImport("gdiplus.dll")] static extern int GdipDisposeImage(IntPtr bitmap);
        const int Bgr32 = 0x00022009, Ahead = 8;

        /// Entry point for Scripts/film.ps1.
        public static void EncodeFilm() { try { Debug.Log("[Film] " + Encode(Build.Argument)); } catch (Exception e) { Build.Fail(e.Message); } }

        /// Writes only the sound of the film again, next to stills that already exist: "dir"
        public static string Sound(string dir)
        {
            var info = JsonUtility.FromJson<Info>(File.ReadAllText(Path.Combine(dir, "film.json"))); var go = new GameObject("Sound") { hideFlags = HideFlags.HideAndDontSave }; var d = go.AddComponent<AudioDirector>();
            try { d.Begin(new Score()); d.Complete(); CaptureService.WriteWav(Path.Combine(dir, "film.wav"), d.FilmMix(0, info.frames / (float)info.fps)); return $"{info.frames / (float)info.fps:F1} s, peak {d.MusicPeak:F3}, synthesis {d.GenerationSeconds:F1} s"; } finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        /// "dir|out.mp4|megabits"
        public static string Encode(string spec)
        {
            var a = spec.Split('|'); string dir = a[0], output = a[1]; double mbit = a.Length > 2 ? double.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 12; var info = JsonUtility.FromJson<Info>(File.ReadAllText(Path.Combine(dir, "film.json"))); if (info.frames < 1) throw new Exception("empty film");
            for (int i = 0; i < info.frames; i++) if (!File.Exists(Name(dir, i))) throw new Exception("missing frame " + i);
            var wav = File.ReadAllBytes(Path.Combine(dir, "film.wav")); const int rate = AudioDirector.Rate; int total = (wav.Length - 44) / 4, W = info.width, H = info.height;
            var video = new VideoTrackEncoderAttributes(new H264EncoderAttributes { gopSize = (uint)info.fps * 2, numConsecutiveBFrames = 2, profile = UnityEditor.VideoEncodingProfile.H264High }) { frameRate = new MediaRational(info.fps), width = (uint)W, height = (uint)H, includeAlpha = false, targetBitRate = (uint)(mbit * 1e6) };
            var audio = new AudioTrackAttributes { sampleRate = new MediaRational(rate), channelCount = 2, language = "en" }; Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            var ring = new NativeArray<byte>[Ahead]; var jobs = new Task[Ahead]; for (int i = 0; i < Ahead; i++) ring[i] = new NativeArray<byte>(W * H * 4, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            var start = new StartupInput { version = 1 }; if (GdiplusStartup(out var token, ref start, IntPtr.Zero) != 0) throw new Exception("GDI+ is not available"); var clock = System.Diagnostics.Stopwatch.StartNew(); double waited = 0;
            try
            {
                void Load(int i) { if (i >= info.frames) return; var p = (IntPtr)ring[i % Ahead].GetUnsafePtr(); string f = Name(dir, i); jobs[i % Ahead] = Task.Run(() => Decode(f, (uint*)p, W, H)); }
                for (int i = 0; i < Ahead; i++) Load(i);
                using var enc = new MediaEncoder(output, video, audio);
                for (int i = 0; i < info.frames; i++)
                {
                    double t0 = clock.Elapsed.TotalSeconds; jobs[i % Ahead].Wait(); waited += clock.Elapsed.TotalSeconds - t0; if (!enc.AddFrame(W, H, W * 4, TextureFormat.RGBA32, ring[i % Ahead])) throw new Exception("encoder refused frame " + i); Load(i + Ahead);
                    int s0 = (int)((long)i * rate / info.fps), s1 = Math.Min((int)((long)(i + 1) * rate / info.fps), total); using var pcm = new NativeArray<float>(Math.Max(0, s1 - s0) * 2, Allocator.Temp); var q = pcm; for (int k = 0; k < q.Length; k++) q[k] = BitConverter.ToInt16(wav, 44 + (s0 * 2 + k) * 2) / 32768f; if (q.Length > 0) enc.AddSamples(q);
                }
            }
            finally { foreach (var j in jobs) try { j?.Wait(); } catch (Exception) { } GdiplusShutdown(token); foreach (var r in ring) r.Dispose(); }
            return $"{output} {info.frames} frames, {new FileInfo(output).Length / 1048576.0:F1} MB in {clock.Elapsed.TotalSeconds:F0} s (waited {waited:F0} s for stills)";
        }

        /// One still as RGBA, bottom row first, as textures are laid out.
        static void Decode(string file, uint* dst, int w, int h)
        {
            if (GdipCreateBitmapFromFile(file, out var bmp) != 0) throw new Exception("cannot read " + Path.GetFileName(file));
            try
            {
                var r = new Rect { w = w, h = h }; var d = new BitmapData(); if (GdipBitmapLockBits(bmp, ref r, 1, Bgr32, ref d) != 0) throw new Exception("cannot decode " + Path.GetFileName(file));
                for (int y = 0; y < h; y++) { uint* s = (uint*)((byte*)d.scan0 + (long)d.stride * y), o = dst + (long)w * (h - 1 - y); for (int x = 0; x < w; x++) { uint c = s[x]; o[x] = 0xFF000000u | (c & 0xFF) << 16 | (c & 0xFF00) | (c >> 16 & 0xFF); } }
                GdipBitmapUnlockBits(bmp, ref d);
            }
            finally { GdipDisposeImage(bmp); }
        }
        static string Name(string dir, int i) => Path.Combine(dir, $"f{i:00000}.jpg");
    }
}
