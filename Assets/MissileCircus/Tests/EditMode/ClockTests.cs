using System;
using NUnit.Framework;

namespace MissileCircus.Tests
{
    public class ClockTests
    {
        [Test] public void ClampsToTheFilm() { var c = new DemoClock(); c.Jump(-5); Assert.AreEqual(0, c.Time); c.Jump(1e9); Assert.AreEqual(180, c.Time); c.Jump(double.NaN); Assert.AreEqual(0, c.Time); }
        [Test] public void PauseHoldsTheInstant() { var c = new DemoClock(); c.Jump(42.5); c.Pause(); for (int i = 0; i < 100; i++) c.Tick(.016); Assert.AreEqual(42.5, c.Time); }
        [Test] public void StopsAtTheEndAndTellsOnce() { var c = new DemoClock(); int n = 0; c.Ended += () => n++; c.Jump(179.95); c.Play(); for (int i = 0; i < 20; i++) c.Tick(.05); Assert.AreEqual(180, c.Time); Assert.IsFalse(c.Playing); Assert.AreEqual(1, n); }
        [Test] public void LoopWrapsInBothDirections() { var c = new DemoClock { Loop = true }; c.Jump(179.95); c.Play(); c.Tick(.1); Assert.AreEqual(.05, c.Time, 1e-9); c.Reverse = true; c.Tick(.1); Assert.AreEqual(179.95, c.Time, 1e-9); Assert.IsTrue(c.Playing); }
        [Test] public void ReverseUndoesForward() { var c = new DemoClock(); c.Jump(60); c.Play(); for (int i = 0; i < 120; i++) c.Tick(1 / 60.0); double f = c.Time; c.Reverse = true; for (int i = 0; i < 120; i++) c.Tick(1 / 60.0); Assert.AreEqual(62, f, 1e-9); Assert.AreEqual(60, c.Time, 1e-9); }
        [Test] public void EverySpeedScalesExactly([Values(.03, .1, .25, .5, 1, 2)] double s) { var c = new DemoClock(); Assert.IsTrue(c.SetSpeed(s)); c.Jump(10); c.Play(); for (int i = 0; i < 60; i++) c.Tick(1 / 60.0); Assert.AreEqual(10 + s, c.Time, 1e-9); }
        [Test] public void FrameStepsReturnToTheSameInstant() { var c = new DemoClock(); c.Jump(42); double a = c.Time; c.Step(10); Assert.AreEqual(42 + 10 / 60.0, c.Time, 1e-9); c.Step(-10); Assert.AreEqual(a, c.Time, 1e-9); }
        [Test] public void JumpsAreAnnouncedSmallSeeksAreNot() { var c = new DemoClock(); c.Jump(10); int e = c.Epoch; c.Seek(10.1); Assert.AreEqual(e, c.Epoch); c.Seek(40); Assert.AreEqual(e + 1, c.Epoch); }
        [Test] public void TimeWarpIsMonotonicAndInvertible() { float last = -1; for (float t = 0; t <= 180; t += .01f) { float w = TimeWarp.ToWorld(t); Assert.Greater(w, last); last = w; Assert.AreEqual(t, TimeWarp.ToFilm(w), .004f); } }
        [Test] public void ChaptersCoverTheFilmWithoutGaps() { Assert.AreEqual(0, Score.Chapters[0].start); Assert.AreEqual(180, Score.Chapters[^1].end); for (int i = 1; i < Score.Chapters.Length; i++) { Assert.AreEqual(Score.Chapters[i - 1].end, Score.Chapters[i].start); Assert.AreEqual(i, Score.ChapterAt(Score.Chapters[i].start)); Assert.AreEqual(i - 1, Score.ChapterAt(Score.Chapters[i].start - .001f)); } }
    }
    public class ArgumentTests
    {
        static AppArgs P(string s) => AppArgs.Parse(s.Split(' '));
        [Test] public void HiddenLayersAreChecked() { CollectionAssert.AreEqual(new[] { "clouds", "ao" }, P("--demo-hide clouds,ao").hide); Assert.AreEqual(0, P("--demo-hide clouds,ao").errors.Count); Assert.AreEqual(1, P("--demo-hide sky").errors.Count); Assert.AreEqual(0, P("--demo-time 5").hide.Length); }
        [Test] public void ReadsTheContract() { var a = P("x.exe --demo-time 42.5 --demo-style cel --demo-quality ultra --demo-camera orbit --demo-paused --demo-size 1920x1080"); Assert.IsEmpty(a.errors); Assert.AreEqual(42.5, a.time); Assert.AreEqual("Cel", a.style); Assert.AreEqual("Ultra", a.quality); Assert.AreEqual("orbit", a.camera); Assert.IsTrue(a.paused); Assert.AreEqual(1920, a.width); }
        [TestCase("--demo-time 999")] [TestCase("--demo-time abc")] [TestCase("--demo-time")] [TestCase("--demo-style oil")] [TestCase("--demo-size 10x10")] [TestCase("--demo-nonsense")] [TestCase("--demo-pose 1,2")] public void RejectsNonsense(string s) => Assert.IsNotEmpty(P(s).errors);
        [Test] public void OutputPathsStayInKnownFolders() { Assert.IsTrue(SafePath.TryResolve("Reports/x.json", out _)); Assert.IsFalse(SafePath.TryResolve("C:/Windows/x.json", out _)); Assert.IsFalse(SafePath.TryResolve("../../x.json", out _)); Assert.IsFalse(SafePath.TryResolve("", out _)); }
        [Test] public void BrokenSettingsBecomeUsable() { var s = new AppSettings { master = float.NaN, uiScale = 50, quality = "Extreme", style = "x", mouse = -3, language = "xx" }; s.Sanitize(); Assert.IsTrue(s.master is >= 0 and <= 1); Assert.LessOrEqual(s.uiScale, 2); Assert.AreEqual("High", s.quality); Assert.AreEqual("Cinematic", s.style); Assert.Greater(s.mouse, 0); Assert.IsTrue(s.language is "ja" or "en"); }
    }
}
