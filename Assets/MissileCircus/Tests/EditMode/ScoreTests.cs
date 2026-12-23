using System.Collections.Generic;
using System.Linq;
using MissileCircus.Editor;
using NUnit.Framework;
using UnityEngine;

namespace MissileCircus.Tests
{
    public class ScoreTests
    {
        static Score score; static Score S => score ??= new Score();
        static ulong Hash(Score s) { ulong h = 1469598103934665603; void M(float x) { h = (h ^ (uint)System.BitConverter.SingleToInt32Bits(x)) * 1099511628211; } foreach (var v in s.data.samples) { M(v.x); M(v.y); M(v.z); M(v.w); } foreach (var t in s.data.tracks) { M(t.gpu.t0); M(t.gpu.t1); M(t.gpu.seed); } foreach (var b in s.data.bursts) { M(b.pos.x); M(b.t0); M(b.size); } return h; }

        [Test] public void SameSeedSameShow() => Assert.AreEqual(Hash(S), Hash(new Score()));
        [Test] public void AnotherSeedAnotherShow() => Assert.AreNotEqual(Hash(S), Hash(new Score(709)));
        [Test] public void EventIdsAreUnique() { var ids = new HashSet<int>(); foreach (var t in S.data.tracks) Assert.IsTrue(ids.Add(t.id), $"id {t.id} twice"); }
        [Test] public void SamplesAreFiniteAndInRange()
        {
            foreach (var t in S.data.tracks) { Assert.Greater(t.gpu.t1, t.gpu.t0, t.label); Assert.GreaterOrEqual(t.gpu.count, 2, t.label); Assert.GreaterOrEqual(t.gpu.first, 0); Assert.LessOrEqual(t.gpu.first + t.gpu.count, S.data.samples.Count, t.label); }
            foreach (var v in S.data.samples) Assert.IsTrue(float.IsFinite(v.x + v.y + v.z + v.w) && Mathf.Abs(v.x) < 1e6f && Mathf.Abs(v.y) < 1e6f && Mathf.Abs(v.z) < 1e6f);
        }
        [Test] public void TracksAreOrderedInTime() { float last = -1; foreach (var t in S.data.tracks) { Assert.GreaterOrEqual(t.gpu.t0, last); last = t.gpu.t0; } }
        [Test] public void CountsReachTheHighTarget() { Assert.GreaterOrEqual(S.data.missileTracks, 3200); Assert.Greater(S.data.bursts.Count, 100); Assert.Greater(S.data.smokeEvents, 300000); }
        [Test] public void AtLeastThreePathStylesFly() => Assert.GreaterOrEqual(S.data.tracks.Where(t => t.missile).Select(t => t.gpu.style).Distinct().Count(), 3);
        [Test] public void CraftsNeverSnap() { var f = Continuity.Crafts(S, 1300, 2.6f).Where(x => x.what != "deg/s jump").ToList(); Assert.IsEmpty(f, string.Join("\n", f.Take(8))); }
        [Test] public void PathsHaveNoSharpCorners() { var f = Continuity.Paths(S, 80); Assert.IsEmpty(f, string.Join("\n", f.Take(8))); }
        [Test] public void CamerasTurnSmoothlyAndStayOutOfCrafts() { var f = Continuity.Cameras(S, 900).Where(x => x.what != "deg/s jump").ToList(); Assert.IsEmpty(f, string.Join("\n", f.Take(8))); }
        [Test] public void ShotsCoverTheFilm() { var l = new ShotList(S).shots; Assert.AreEqual(0, l[0].t0, 1e-4f); for (int i = 1; i < l.Count; i++) Assert.AreEqual(l[i - 1].t1, l[i].t0, 1e-3f, l[i].name); Assert.GreaterOrEqual(l[^1].t1, 180); }
        /// The light may jump only on a cut, and must then be the final one at once (one frame of an in-between sun was visible at 11 s).
        [Test] public void LightJumpsOnlyOnCuts()
        {
            Vector3 Sun(float t) => Look.SunDirection(Look.At(t)); var list = new ShotList(S);
            foreach (var k in Look.Keys) if (k.cut) Assert.IsTrue(list.shots.Any(x => x.t0 == k.time), $"key at {k.time} is not on a cut");
            for (float t = 0; t < 179.9f; t += 1 / 240f) if (list.IndexAt(t) == list.IndexAt(t + 1 / 240f)) { Assert.Less(Vector3.Angle(Sun(t), Sun(t + 1 / 240f)), .5f, $"sun at {t}"); Assert.Less(Mathf.Abs(Look.At(t).ev - Look.At(t + 1 / 240f).ev), .05f, $"exposure at {t}"); }
        }
        [Test] public void PosesDoNotDependOnHistory() { foreach (var c in S.crafts) { var a = c.Pose(74.5f); for (float t = 0; t < 180; t += 7.3f) c.Pose(t); var b = c.Pose(74.5f); Assert.AreEqual(a.position, b.position); Assert.AreEqual(a.rotation, b.rotation); } }
    }
}
