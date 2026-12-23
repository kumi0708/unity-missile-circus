using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MissileCircus.Tests
{
    public class MeshTests
    {
        static IEnumerable<TestCaseData> Meshes()
        {
            for (int l = 0; l < 3; l++) { int lod = l; TestCaseData C(string n, Func<Mesh> f) => new TestCaseData(f).SetName($"{n} lod {lod}");
                yield return C("Lead body", () => CraftFactory.Hero(lod).body); yield return C("Lead wing", () => CraftFactory.Hero(lod).wing); yield return C("Lead canard", () => CraftFactory.Hero(lod).canard); yield return C("Lead fin", () => CraftFactory.Hero(lod).fin);
                yield return C("Rival", () => CraftFactory.Rival(lod)); yield return C("Escort", () => CraftFactory.Escort(lod)); yield return C("Drone", () => CraftFactory.Drone(lod)); yield return C("Carrier", () => CraftFactory.Heavy(lod)); for (int k = 0; k < 3; k++) { int kind = k; yield return C("Projectile " + k, () => CraftFactory.Projectile(kind, lod)); } }
        }
        [TestCaseSource(nameof(Meshes))] public void IsSound(Func<Mesh> make)
        {
            var m = make(); var v = m.vertices; var n = m.normals; var uv = m.uv; var t = m.triangles; Assert.Greater(t.Length, 0); Assert.AreEqual(v.Length, n.Length); Assert.AreEqual(v.Length, uv.Length);
            for (int i = 0; i < v.Length; i++) { Assert.IsTrue(float.IsFinite(v[i].x + v[i].y + v[i].z), "vertex " + i); Assert.AreEqual(1, n[i].magnitude, .02f, "normal " + i); Assert.IsTrue(float.IsFinite(uv[i].x + uv[i].y), "uv " + i); }
            int flat = 0, wrong = 0; double volume = 0; for (int i = 0; i < t.Length; i += 3) { Assert.IsTrue(t[i] < v.Length && t[i + 1] < v.Length && t[i + 2] < v.Length && t[i] >= 0); Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]], f = Vector3.Cross(b - a, c - a); if (f.sqrMagnitude < 1e-16f) { flat++; continue; } if (Vector3.Dot(f.normalized, n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) < -.3f) wrong++; volume += Vector3.Dot(a, Vector3.Cross(b, c)) / 6; }
            Assert.AreEqual(0, flat, "degenerate triangles"); Assert.Less(wrong, t.Length / 3 * .01f + 1, "normals against the winding"); Assert.Greater(volume, 0, "inside out");
            Assert.IsTrue(m.bounds.size.x > 0 && m.bounds.size.magnitude < 300); foreach (var p in v) Assert.IsTrue(m.bounds.SqrDistance(p) < 1e-3f); UnityEngine.Object.DestroyImmediate(m);
        }
    }
}
