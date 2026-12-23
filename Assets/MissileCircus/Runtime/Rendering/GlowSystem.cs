using System;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace MissileCircus
{
    public sealed class GlowSystem : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] public struct Sprite { public Vector3 pos; public float size; public Vector3 axis; public float kind; public Vector3 color; public float soft; }
        const int Max = 8192; NativeArray<Sprite> cpu = new(Max, Allocator.Persistent); readonly GraphicsBuffer gpu = new(GraphicsBuffer.Target.Structured, Max, 48); readonly Material mat; readonly MaterialPropertyBlock mpb = new(); int n; public int Count => n;
        public GlowSystem(CircusAssets a) { mat = CoreUtils.CreateEngineMaterial(a.Shader("Hidden/MissileCircus/Glow")); mpb.SetBuffer("_Sprites", gpu); }
        public void Begin() => n = 0;
        public void Add(Vector3 p, float size, Vector3 color, int kind = 0, Vector3 axis = default, float soft = 1) { if (n < Max && color.sqrMagnitude > 1e-8f) cpu[n++] = new Sprite { pos = p, size = size, color = color, kind = kind, axis = axis, soft = soft }; }
        public void Upload(CommandBuffer cmd) { if (n > 0) cmd.SetBufferData(gpu, cpu, 0, 0, n); }
        public void Draw(CommandBuffer cmd) { if (n > 0) cmd.DrawProcedural(Matrix4x4.identity, mat, 0, MeshTopology.Triangles, 6, n, mpb); }
        public void Dispose() { cpu.Dispose(); gpu.Dispose(); CoreUtils.Destroy(mat); }
    }
}
