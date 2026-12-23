using System;
using UnityEngine;
using UnityEngine.Profiling;
using Unity.Profiling;

namespace MissileCircus
{
    /// Measures real rendered frames on the monotonic clock. Independent of the demo clock, so pausing or slow motion never changes it.
    public sealed class FrameMeter : IDisposable
    {
        public const double Window = .5; const int N = 2048;
        readonly float[] ring = new float[N], tmp = new float[N]; int head, filled; double last = -1, winStart, winTime; int winFrames; double publish;
        readonly FrameTiming[] ft = new FrameTiming[1]; double cpuSum, gpuSum; int cpuN, gpuN;
        /// Zero until the first window is complete.
        public double Fps { get; private set; } public double Ms { get; private set; } public double CpuMs { get; private set; } = double.NaN; public double GpuMs { get; private set; } = double.NaN;
        public double LastFrame { get; private set; } public int Version { get; private set; } public long Frames { get; private set; }
        public float P95 { get; private set; } public float P99 { get; private set; } public float Low1 { get; private set; }
        ProfilerRecorder draws, tris, gc; public long DrawCalls => Value(draws); public long Triangles => Value(tris); public long GcPerFrame => Value(gc);
        static long Value(ProfilerRecorder r) => r.Valid && r.Count > 0 ? r.LastValue : -1;

        public FrameMeter() { draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"); tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"); gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"); }

        /// Focus loss, suspend and window changes: whatever happened in between is not a frame time.
        public void ResetWindow() { last = -1; winFrames = 0; winTime = 0; cpuSum = gpuSum = 0; cpuN = gpuN = 0; }
        public void ClearHistory() { ResetWindow(); filled = 0; head = 0; Fps = 0; Ms = 0; Version++; }

        /// Now and then the driver returns a pair of time stamps in the wrong order, and their difference wraps to a huge number. Such a sample is dropped, not averaged.
        public static bool Valid(double ms) => ms > 0 && ms < 1000;
        public static double Cpu(in FrameTiming f) => Math.Max(f.cpuMainThreadFrameTime - f.cpuMainThreadPresentWaitTime, f.cpuRenderThreadFrameTime);

        /// Call once per rendered frame. Returns true when a new window has been published.
        public bool Sample(double now)
        {
            if (last < 0) { last = now; winStart = now; winFrames = 0; return false; }
            double dt = now - last; last = now; if (dt <= 0) return false; LastFrame = dt; Frames++; ring[head] = (float)(dt * 1000); head = (head + 1) % N; if (filled < N) filled++; winFrames++; winTime += dt;
            FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, ft) > 0) { double c = Cpu(ft[0]), g = ft[0].gpuFrameTime; if (Valid(c)) { cpuSum += c; cpuN++; } if (Valid(g)) { gpuSum += g; gpuN++; } }
            if (winTime < Window) return false;
            Fps = winFrames / winTime; Ms = 1000 * winTime / winFrames; CpuMs = cpuN > 0 ? cpuSum / cpuN : double.NaN; GpuMs = gpuN > 0 ? gpuSum / gpuN : double.NaN; winFrames = 0; winTime = 0; cpuSum = gpuSum = 0; cpuN = gpuN = 0; Version++; return true;
        }
        /// Percentiles over the last (up to) 2048 frames. Sorting is only paid while a view asks for it.
        public void UpdatePercentiles() { if (filled < 20) { P95 = P99 = Low1 = 0; return; } Array.Copy(ring, tmp, filled); Array.Sort(tmp, 0, filled); P95 = tmp[(int)(filled * .95f)]; P99 = tmp[(int)(filled * .99f)]; int k = Mathf.Max(1, filled / 100); float s = 0; for (int i = 0; i < k; i++) s += tmp[filled - 1 - i]; Low1 = 1000 * k / s; }
        public int Copy(float[] dst) { int n = Mathf.Min(dst.Length, filled); for (int i = 0; i < n; i++) dst[n - 1 - i] = ring[(head - 1 - i + N) % N]; return n; }
        public static string Text(double fps, double ms) => fps <= 0 ? "-- FPS | -- ms" : string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:F1} FPS | {1:F1} ms", fps, ms);
        public void Dispose() { draws.Dispose(); tris.Dispose(); gc.Dispose(); }
    }
}
