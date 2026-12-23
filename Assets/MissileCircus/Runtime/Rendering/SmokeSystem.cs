using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace MissileCircus
{
    /// Smoke, fire and vapour. The CPU only names the 32-puff chunks that can be alive at the current time; the GPU derives every
    /// particle from (track, index, time), culls, lights, sorts and draws. Nothing is integrated from the previous frame.
    public sealed class SmokeSystem : IDisposable
    {
        const int Chunk = 32, SG = 512, Atlas = 256, VolXY = 208, VolZ = 104; const float VolSize = 3600;
        readonly ComputeShader cs, atlasCS; readonly Material mat; readonly ShowData show; readonly MaterialPropertyBlock mpb = new();
        readonly GraphicsBuffer tracks, bursts, samples, chunks, stat, dispArgs, drawArgs; GraphicsBuffer puffs, keyA, keyB, valA, valB, table; NativeArray<Vector2Int> chunkCpu;
        readonly RenderTexture atlasA, atlasB, splat, vol; RenderTexture col, dep; bool atlasReady; int maxPuffs, w, h; float scale = .65f; readonly Vector4[] planes = new Vector4[6]; readonly Plane[] planeTmp = new Plane[6];
        public Matrix4x4 VolumeMatrix = Matrix4x4.identity; public Vector4 VolumeScale; public int LiveEstimate { get; private set; } public int ActiveTracks { get; private set; } public int DrawnPuffs { get; private set; } public int LivePuffs { get; private set; } public int DroppedPuffs { get; private set; } public int MaxPuffs => maxPuffs;
        public float lodBias = 1, rank = 2; public GraphicsBuffer Tracks => tracks; public GraphicsBuffer Samples => samples; public Vector2Int Size => new(w, h); bool readPending;

        public SmokeSystem(CircusAssets a, ShowData show)
        {
            this.show = show; cs = a.Compute("Smoke"); atlasCS = a.Compute("SmokeAtlas"); mat = CoreUtils.CreateEngineMaterial(a.Shader("Hidden/MissileCircus/Smoke"));
            var t = new TrackGPU[Mathf.Max(1, show.tracks.Count)]; for (int i = 0; i < show.tracks.Count; i++) t[i] = show.tracks[i].gpu;
            tracks = Buf(t.Length, 64, t); bursts = Buf(Mathf.Max(1, show.bursts.Count), 64, show.bursts.Count > 0 ? show.bursts.ToArray() : new BurstGPU[1]); samples = Buf(Mathf.Max(1, show.samples.Count), 16, show.samples.Count > 0 ? show.samples.ToArray() : new Vector4[1]);
            chunkCpu = new NativeArray<Vector2Int>(48000, Allocator.Persistent); chunks = new GraphicsBuffer(GraphicsBuffer.Target.Structured, chunkCpu.Length, 8);
            stat = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 4, 4); stat.SetData(new uint[4]); dispArgs = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments | GraphicsBuffer.Target.Raw, 3, 4); drawArgs = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments | GraphicsBuffer.Target.Structured, 4, 4); drawArgs.SetData(new uint[] { 6, 0, 0, 0 });
            atlasA = SkySystem.Tex2(Atlas * 8, Atlas * 4, GraphicsFormat.R8G8B8A8_UNorm, "PuffA", true); atlasB = SkySystem.Tex2(Atlas * 8, Atlas * 4, GraphicsFormat.R8G8B8A8_UNorm, "PuffB", true); atlasA.wrapMode = atlasB.wrapMode = TextureWrapMode.Clamp;
            splat = SkySystem.Tex3(VolXY, VolXY, VolZ, GraphicsFormat.R32_UInt, "SmokeSplat"); vol = SkySystem.Tex3(VolXY, VolXY, VolZ, GraphicsFormat.R16_SFloat, "SmokeVolume");
        }
        static GraphicsBuffer Buf(int n, int stride, Array d) { var b = new GraphicsBuffer(GraphicsBuffer.Target.Structured, n, stride); b.SetData(d); return b; }

        public void Configure(int budget, float resolution, float lod) { lodBias = lod; scale = resolution; budget = (budget + SG - 1) / SG * SG; if (budget == maxPuffs) return; ReleaseParticles(); maxPuffs = budget; puffs = new GraphicsBuffer(GraphicsBuffer.Target.Structured, budget, 64); GraphicsBuffer U(int n) => new(GraphicsBuffer.Target.Structured, n, 4); keyA = U(budget); keyB = U(budget); valA = U(budget); valB = U(budget); table = U(budget / SG * 64 + 1024); }

        void BakeAtlas(CommandBuffer cmd)
        {
            RenderTexture T(GraphicsFormat f, string n) => SkySystem.Tex3(96, 96, 96, f, n); var d = T(GraphicsFormat.R16_SFloat, "AtlasD"); var x = T(GraphicsFormat.R16G16_SFloat, "AtlasX"); var y = T(GraphicsFormat.R16G16_SFloat, "AtlasY"); var z = T(GraphicsFormat.R16G16_SFloat, "AtlasZ");
            cmd.SetComputeIntParam(atlasCS, "_TilePx", Atlas); cmd.SetComputeIntParam(atlasCS, "_Cols", 8);
            for (int i = 0; i < 32; i++)
            {
                cmd.SetComputeIntParam(atlasCS, "_Tile", i); cmd.SetComputeTextureParam(atlasCS, 0, "_D", d); cmd.DispatchCompute(atlasCS, 0, 24, 24, 24);
                cmd.SetComputeTextureParam(atlasCS, 1, "_D", d); cmd.SetComputeTextureParam(atlasCS, 1, "_SX", x); cmd.DispatchCompute(atlasCS, 1, 12, 12, 1); cmd.SetComputeTextureParam(atlasCS, 2, "_D", d); cmd.SetComputeTextureParam(atlasCS, 2, "_SY", y); cmd.DispatchCompute(atlasCS, 2, 12, 12, 1); cmd.SetComputeTextureParam(atlasCS, 3, "_D", d); cmd.SetComputeTextureParam(atlasCS, 3, "_SZ", z); cmd.DispatchCompute(atlasCS, 3, 12, 12, 1);
                cmd.SetComputeTextureParam(atlasCS, 4, "_DT", d); cmd.SetComputeTextureParam(atlasCS, 4, "_TX", x); cmd.SetComputeTextureParam(atlasCS, 4, "_TY", y); cmd.SetComputeTextureParam(atlasCS, 4, "_TZ", z); cmd.SetComputeTextureParam(atlasCS, 4, "_A", atlasA); cmd.SetComputeTextureParam(atlasCS, 4, "_B", atlasB); cmd.DispatchCompute(atlasCS, 4, Atlas / 8, Atlas / 8, 1);
            }
            cmd.GenerateMips(atlasA); cmd.GenerateMips(atlasB); Graphics.ExecuteCommandBuffer(cmd); cmd.Clear(); foreach (var t in new[] { d, x, y, z }) { t.Release(); CoreUtils.Destroy(t); } atlasReady = true;
        }
        public void Warmup() { if (atlasReady) return; var c = new CommandBuffer { name = "MC Atlas" }; BakeAtlas(c); c.Release(); }

        public Vector2Int Resize(int sw, int sh)
        {
            int nw = Mathf.RoundToInt(sw * scale), nh = Mathf.RoundToInt(sh * scale); if (nw == w && nh == h && col) return new(w, h); ReleaseScreen(); w = nw; h = nh;
            col = new RenderTexture(w, h, 0, GraphicsFormat.R16G16B16A16_SFloat) { name = "MC SmokeCol", hideFlags = HideFlags.HideAndDontSave }; dep = new RenderTexture(w, h, 0, GraphicsFormat.R32G32_SFloat) { name = "MC SmokeZ", hideFlags = HideFlags.HideAndDontSave }; col.Create(); dep.Create(); return new(w, h);
        }

        public void PlaceVolume(Vector3 focus, Vector3 sun)
        {
            if (sun.y < .03f) sun = new Vector3(sun.x, .03f, sun.z).normalized; Vector3 u = Vector3.Cross(Vector3.up, sun).normalized, v = Vector3.Cross(sun, u); float du = VolSize / VolXY, dw = VolSize / VolZ;
            float a = Mathf.Round(Vector3.Dot(focus, u) / du) * du, b = Mathf.Round(Vector3.Dot(focus, v) / du) * du, c = Mathf.Round(Vector3.Dot(focus, sun) / dw) * dw; Vector3 o = u * (a - VolSize / 2) + v * (b - VolSize / 2) + sun * (c + VolSize / 2);
            var m = Matrix4x4.identity; m.SetColumn(0, u * VolSize); m.SetColumn(1, v * VolSize); m.SetColumn(2, -sun * VolSize); m.SetColumn(3, new Vector4(o.x, o.y, o.z, 1)); VolumeMatrix = m.inverse; VolumeScale = new Vector4(0, dw, du * du, 0);
        }

        int BuildChunks(float t)
        {
            int n = 0, live = 0, act = 0; var list = show.tracks;
            for (int i = 0; i < list.Count; i++)
            {
                var k = list[i]; ref var g = ref k.gpu; if (t <= g.t0) { if (k.id >= 0 && g.t0 > t + 200) break; continue; } if (k.rank >= rank) continue; if (t < g.t1) act++; if (!k.smoke || t >= g.t1 + g.life) continue;
                int a = Mathf.Max(0, (int)((t - g.life - g.t0) / g.step)), b = (int)((Mathf.Min(t, g.t1) - g.t0) / g.step); live += b - a; for (int c = a / Chunk; c <= b / Chunk && n < chunkCpu.Length; c++) chunkCpu[n++] = new Vector2Int(i, c * Chunk);
            }
            var bl = show.bursts; for (int i = 0; i < bl.Count; i++) { var b = bl[i]; if (t <= b.t0 || t >= b.t0 + b.life) continue; int cnt = (int)b.count; live += cnt; for (int c = 0; c * Chunk < cnt && n < chunkCpu.Length; c++) chunkCpu[n++] = new Vector2Int(i | int.MinValue, c * Chunk); }
            LiveEstimate = live; ActiveTracks = act; return n;
        }

        /// Records particle generation, light volume and sort. The globals and the cloud volume must already be bound.
        public void Prepare(CommandBuffer cmd, Camera cam, float t, int height, bool firstFrame)
        {
            int n = BuildChunks(t); if (n > 0) cmd.SetBufferData(chunks, chunkCpu, 0, 0, n);
            GeometryUtility.CalculateFrustumPlanes(cam, planeTmp); for (int i = 0; i < 6; i++) { var p = planeTmp[i]; planes[i] = new Vector4(p.normal.x, p.normal.y, p.normal.z, p.distance); }
            cmd.SetComputeVectorArrayParam(cs, "_Frustum", planes); cmd.SetComputeVectorParam(cs, "_CamFwd", cam.transform.forward); cmd.SetComputeFloatParam(cs, "_PixK", height * scale * .5f / Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad)); cmd.SetComputeFloatParam(cs, "_Time0", t); cmd.SetComputeFloatParam(cs, "_LodBias", lodBias); cmd.SetComputeIntParam(cs, "_MaxPuffs", maxPuffs); cmd.SetGlobalTexture("_MCSmokeVol", vol);
            // The volume holds this frame's smoke before the particles that sample it are lit, so a seek needs no warm-up.
            for (int pass = 0; pass < 2; pass++)
            {
                bool volume = pass == 0; cmd.SetComputeBufferParam(cs, 0, "_Stat", stat); cmd.DispatchCompute(cs, 0, 1, 1, 1);
                if (volume) { cmd.SetComputeTextureParam(cs, 6, "_Splat", splat); cmd.DispatchCompute(cs, 6, VolXY / 8, VolXY / 8, VolZ / 8); }
                cmd.SetComputeIntParam(cs, "_VolOn", volume ? 1 : 0); cmd.SetComputeBufferParam(cs, 1, "_Tracks", tracks); cmd.SetComputeBufferParam(cs, 1, "_Bursts", bursts); cmd.SetComputeBufferParam(cs, 1, "_Samples", samples); cmd.SetComputeBufferParam(cs, 1, "_Chunks", chunks); cmd.SetComputeBufferParam(cs, 1, "_Puffs", puffs); cmd.SetComputeBufferParam(cs, 1, "_Keys", keyA); cmd.SetComputeBufferParam(cs, 1, "_Stat", stat); cmd.SetComputeTextureParam(cs, 1, "_Splat", splat);
                if (n > 0) cmd.DispatchCompute(cs, 1, n, 1, 1);
                if (volume) { cmd.SetComputeTextureParam(cs, 7, "_SplatIn", splat); cmd.SetComputeTextureParam(cs, 7, "_VolOut", vol); cmd.DispatchCompute(cs, 7, VolXY / 8, VolXY / 8, 1); }
            }
            cmd.SetComputeBufferParam(cs, 2, "_Stat", stat); cmd.SetComputeBufferParam(cs, 2, "_DispArgs", dispArgs); cmd.SetComputeBufferParam(cs, 2, "_DrawArgs", drawArgs); cmd.DispatchCompute(cs, 2, 1, 1, 1);
            var (ki, ko, vi, vo) = (keyA, keyB, valA, valB);
            for (int p = 0; p < 3; p++)
            {
                cmd.SetComputeIntParam(cs, "_Shift", p * 6); foreach (int k in new[] { 3, 4, 5 }) { cmd.SetComputeBufferParam(cs, k, "_StatIn", stat); cmd.SetComputeBufferParam(cs, k, "_Table", table); }
                cmd.SetComputeBufferParam(cs, 3, "_KIn", ki); cmd.DispatchCompute(cs, 3, dispArgs, 0); cmd.DispatchCompute(cs, 4, 1, 1, 1);
                cmd.SetComputeBufferParam(cs, 5, "_KIn", ki); cmd.SetComputeBufferParam(cs, 5, "_VIn", vi); cmd.SetComputeBufferParam(cs, 5, "_KOut", ko); cmd.SetComputeBufferParam(cs, 5, "_VOut", vo); cmd.DispatchCompute(cs, 5, dispArgs, 0); (ki, ko) = (ko, ki); (vi, vo) = (vo, vi);
            }
            mpb.SetBuffer("_PuffsR", puffs); mpb.SetBuffer("_Order", vi); mpb.SetTexture("_MCPuffA", atlasA); mpb.SetTexture("_MCPuffB", atlasB);
        }

        readonly RenderTargetIdentifier[] mrt = new RenderTargetIdentifier[2];
        public void Draw(CommandBuffer cmd)
        {
            mrt[0] = col; mrt[1] = dep; cmd.SetRenderTarget(mrt, col.depthBuffer); cmd.ClearRenderTarget(false, true, Color.clear); cmd.DrawProceduralIndirect(Matrix4x4.identity, mat, 0, MeshTopology.Triangles, drawArgs, 0, mpb); cmd.SetGlobalTexture("_MCSmokeCol", col); cmd.SetGlobalTexture("_MCSmokeZ", dep);
        }

        /// Asynchronous statistics for the HUD, never a stall.
        public void PollStats() { if (readPending) return; readPending = true; AsyncGPUReadback.Request(stat, r => { readPending = false; if (r.hasError) return; var d = r.GetData<uint>(); DrawnPuffs = (int)d[3]; LivePuffs = (int)d[1]; DroppedPuffs = (int)d[2]; }); }

        static void Kill(RenderTexture t) { if (t) { t.Release(); CoreUtils.Destroy(t); } }
        void ReleaseScreen() { Kill(col); Kill(dep); }
        void ReleaseParticles() { foreach (var b in new[] { puffs, keyA, keyB, valA, valB, table }) b?.Dispose(); }
        public void Dispose() { ReleaseScreen(); ReleaseParticles(); foreach (var b in new[] { tracks, bursts, samples, chunks, stat, dispArgs, drawArgs }) b.Dispose(); if (chunkCpu.IsCreated) chunkCpu.Dispose(); Kill(atlasA); Kill(atlasB); Kill(splat); Kill(vol); CoreUtils.Destroy(mat); }
    }
}
