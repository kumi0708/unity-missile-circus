using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace MissileCircus
{
    /// Strands of light that morph between closed curves (Infinity). Fully analytic: a draw call and two vectors.
    public sealed class LightForms : IDisposable
    {
        readonly Material mat; public int strands = 420, segments = 420; public float gain = 1; public bool Active { get; private set; }
        public LightForms(CircusAssets a) => mat = CoreUtils.CreateEngineMaterial(a.Shader("Hidden/MissileCircus/LightForms"));
        public void Evaluate(float film, float world) { Active = film > 146.4f && film < 175.6f; if (!Active) return; mat.SetVector("_Form", new Vector4(film, strands, segments, gain * .115f)); mat.SetVector("_Heart", new Vector4(Score.Heart.x, Score.Heart.y, Score.Heart.z, world)); }
        public void Hide() => Active = false;
        public void Draw(CommandBuffer cmd) { if (Active) cmd.DrawProcedural(Matrix4x4.identity, mat, 0, MeshTopology.Triangles, segments * 6, strands); }
        public void Dispose() => CoreUtils.Destroy(mat);
    }
}
