using System.Linq;
using System.Runtime.InteropServices;
using MissileCircus.Editor;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace MissileCircus.Tests
{
    public class AudioTests
    {
        [Test] public void EveryNoteIsPlayable() { var n = new Composer().Write(new Score()).notes; Assert.Greater(n.Count, 1000); foreach (var x in n) { Assert.IsTrue(float.IsFinite(x.t + x.dur + x.freq + x.vel) && x.t >= 0 && x.t < 180 && x.dur > 0, $"{x.inst} at {x.t}"); if (x.inst != Inst.Hat && x.inst != Inst.Snare) Assert.IsTrue(x.freq is >= 0 and < 20000, $"{x.inst} {x.freq} Hz"); } }
        [Test] public void BarsAndChaptersShareTheGrid() { Assert.AreEqual(2.5f, Composer.Bar, 1e-5f); Assert.AreEqual(72, 180 / Composer.Bar, 1e-3f); foreach (var c in Score.Chapters) Assert.AreEqual(0, Mathf.Repeat(c.start / Composer.Bar + .001f, 1), .01f, c.id); }
        [Test] public void SameScoreSameMusic() { var a = new Composer().Write(new Score()).notes; var b = new Composer().Write(new Score()).notes; Assert.AreEqual(a.Count, b.Count); for (int i = 0; i < a.Count; i++) Assert.IsTrue(a[i].t == b[i].t && a[i].freq == b[i].freq && a[i].seed == b[i].seed); }
        [Test] public void SynthesisIsAudibleAndNeverClips()
        {
            var go = new GameObject("audio test"); try
            {
                var d = go.AddComponent<AudioDirector>(); d.Begin(new Score()); d.Complete(); Assert.IsTrue(d.Ready);
                for (int s = 0; s < 2; s++) { NativeArray<short> p = d.Stem(s); int peak = 0; double sum = 0; long over = 0; for (int i = 0; i < p.Length; i++) { int v = Mathf.Abs((int)p[i]); if (v > peak) peak = v; if (v >= 32700) over++; sum += (double)p[i] * p[i]; } Assert.Greater(peak, 3000, "stem " + s); Assert.AreEqual(0, over, "clipped samples in stem " + s); Assert.Greater(System.Math.Sqrt(sum / p.Length), 100, "stem " + s); }
                TestContext.WriteLine($"synthesis {d.GenerationSeconds:F2} s, peak {d.MusicPeak:F3}, rms {d.MusicRms:F3}");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
    public class ProjectTests
    {
        [Test] public void ProjectIsValid() { var p = Validation.Problems(); Assert.IsEmpty(p, string.Join("\n", p)); }
        [Test] public void NoForeignArt() { var f = Validation.ForeignFiles().ToList(); Assert.IsEmpty(f, string.Join("\n", f)); }
        [Test] public void LibraryIsStableWhenGeneratedTwice() { Setup.CreateLibrary(); string a = System.IO.File.ReadAllText(Setup.LibraryPath); Setup.CreateLibrary(); Assert.AreEqual(a, System.IO.File.ReadAllText(Setup.LibraryPath)); }
        [Test] public void GpuLayoutsMatchTheShaders() { Assert.AreEqual(64, Marshal.SizeOf<TrackGPU>()); Assert.AreEqual(64, Marshal.SizeOf<BurstGPU>()); Assert.AreEqual(32, Marshal.SizeOf<CloudStamp>()); }
        [Test] public void EveryTextHasBothLanguages() { foreach (var k in L.Table.Keys) { L.Ja = true; string ja = L.T(k); L.Ja = false; string en = L.T(k); Assert.IsNotEmpty(ja, k); Assert.IsNotEmpty(en, k); Assert.IsFalse(en.Any(c => c >= 0x3040 && c <= 0x9fff && k != "language_ja"), k + ": " + en); } }
        [Test] public void QualityLevelsOnlyEverAdd() { for (int i = 1; i < Quality.Presets.Length; i++) { var a = Quality.Presets[i - 1]; var b = Quality.Presets[i]; Assert.Greater(b.missiles, a.missiles); Assert.Greater(b.livePuffs, a.livePuffs); Assert.Greater(b.smokeScale, a.smokeScale); Assert.Greater(b.cloudScale, a.cloudScale); } }
        [Test] public void OverlayTextNeverInventsANumber() { Assert.AreEqual("-- FPS | -- ms", FrameMeter.Text(0, 0)); Assert.AreEqual("60.0 FPS | 16.7 ms", FrameMeter.Text(60, 16.6667)); }
        [Test] public void BrokenTimeStampsAreNotAveraged() { Assert.IsTrue(FrameMeter.Valid(7.2)); Assert.IsFalse(FrameMeter.Valid(0)); Assert.IsFalse(FrameMeter.Valid(-3)); Assert.IsFalse(FrameMeter.Valid(double.NaN)); Assert.IsFalse(FrameMeter.Valid(ulong.MaxValue / 1e6)); }
        [Test] public void MeterMeasuresRealTime() { using var m = new FrameMeter(); for (int i = 0; i <= 120; i++) m.Sample(100 + i / 50.0); Assert.AreEqual(50, m.Fps, .5); m.UpdatePercentiles(); Assert.AreEqual(20, m.P95, .1f); }
    }
}
