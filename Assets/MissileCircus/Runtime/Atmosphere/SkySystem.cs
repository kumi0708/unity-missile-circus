using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace MissileCircus
{
    /// Owns every generated sky texture: noises, atmosphere tables, light-space cloud volume, froxels and the ray marched clouds.
    public sealed class SkySystem : IDisposable
    {
        const int VU = 176, VV = 72, VW = 144; const float HalfExtent = 15000, SlabCentre = 3000, SlabHalf = 2300;
        readonly ComputeShader noise, atmo, march;
        readonly RenderTexture baseNoise, detailNoise, weather, wave, trans, multi, skyView, cloudVol, air, dist;
        RenderTexture cur, curZ, outZ; readonly RenderTexture[] hist = new RenderTexture[2]; int flip; bool baked, historyValid; float scale = -1; int w, h;
        public Matrix4x4 CloudVolume { get; private set; } Matrix4x4 cloudVolInv; public float CloudSlice { get; private set; }
        public Vector2Int CloudSize => new(w, h); public GraphicsBuffer stamps; public int stampCount;

        public SkySystem(CircusAssets a)
        {
            noise = a.Compute("NoiseGen"); atmo = a.Compute("Atmosphere"); march = a.Compute("CloudMarch");
            baseNoise = Tex3(128, 128, 128, GraphicsFormat.R8G8_UNorm, "NoiseBase", true); detailNoise = Tex3(64, 64, 64, GraphicsFormat.R8G8_UNorm, "NoiseDetail", true);
            weather = Tex2(1024, 1024, GraphicsFormat.R16G16B16A16_UNorm, "Weather", true); wave = Tex2(512, 512, GraphicsFormat.R16G16B16A16_SFloat, "Wave", true);
            trans = Tex2(256, 64, GraphicsFormat.R16G16B16A16_SFloat, "Transmittance"); multi = Tex2(32, 32, GraphicsFormat.R16G16B16A16_SFloat, "MultiScatter"); skyView = Tex2(192, 128, GraphicsFormat.R16G16B16A16_SFloat, "SkyView");
            cloudVol = Tex3(VU, VV, VW, GraphicsFormat.R16_SFloat, "CloudVolume"); air = Tex3(160, 90, 64, GraphicsFormat.R16G16B16A16_SFloat, "Air"); dist = Tex3(160, 90, 64, GraphicsFormat.R16G16_SFloat, "CloudDist");
        }

        public static RenderTexture Tex2(int w, int h, GraphicsFormat f, string name, bool mips = false)
        {
            var t = new RenderTexture(new RenderTextureDescriptor(w, h, f, 0) { enableRandomWrite = true, useMipMap = mips, autoGenerateMips = false }) { name = "MC " + name, wrapMode = mips ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
            t.Create(); return t;
        }
        public static RenderTexture Tex3(int w, int h, int d, GraphicsFormat f, string name, bool mips = false)
        {
            var t = new RenderTexture(new RenderTextureDescriptor(w, h, f, 0) { dimension = TextureDimension.Tex3D, volumeDepth = d, enableRandomWrite = true, useMipMap = mips, autoGenerateMips = false }) { name = "MC " + name, wrapMode = mips ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
            t.Create(); return t;
        }

        /// Light-space frame of the cloud volume: +w runs away from the sun.
        public void PlaceVolume(Vector3 focus, Vector3 sun)
        {
            if (sun.y < .02f) sun = new Vector3(sun.x, .02f, sun.z).normalized;
            Vector3 u = Vector3.Cross(Vector3.up, sun).normalized, v = Vector3.Cross(sun, u); float c = new Vector2(sun.x, sun.z).magnitude, s = sun.y;
            float hv = HalfExtent * s + SlabHalf * c, hw = HalfExtent * c + SlabHalf * s; float su = 2 * HalfExtent / VU * 4;
            var o = new Vector3(Mathf.Round(focus.x / su) * su, SlabCentre, Mathf.Round(focus.z / su) * su);
            var m = Matrix4x4.identity; m.SetColumn(0, u * 2 * HalfExtent); m.SetColumn(1, v * 2 * hv); m.SetColumn(2, -sun * 2 * hw); Vector3 org = o - u * HalfExtent - v * hv + sun * hw; m.SetColumn(3, new Vector4(org.x, org.y, org.z, 1));
            cloudVolInv = m; CloudVolume = m.inverse; CloudSlice = 2 * hw / VW;
        }

        public void SetScale(float s) { if (Mathf.Abs(s - scale) > 1e-3f) { scale = s; w = 0; } }
        public void ResetHistory() => historyValid = false;
        public bool HistoryValid => historyValid;

        void Ensure(int sw, int sh)
        {
            int nw = Mathf.Max(16, Mathf.RoundToInt(sw * scale)), nh = Mathf.Max(16, Mathf.RoundToInt(sh * scale)); if (nw == w && nh == h) return;
            ReleaseScreen(); w = nw; h = nh; historyValid = false;
            cur = Tex2(w, h, GraphicsFormat.R16G16B16A16_SFloat, "CloudCur"); curZ = Tex2(w, h, GraphicsFormat.R32_SFloat, "CloudCurZ"); outZ = Tex2(w, h, GraphicsFormat.R32_SFloat, "CloudZ");
            for (int i = 0; i < 2; i++) hist[i] = Tex2(w, h, GraphicsFormat.R16G16B16A16_SFloat, "CloudHist" + i);
        }
        public Vector2Int Resize(int sw, int sh) { Ensure(sw, sh); return new(w, h); }

        /// Camera independent work. Runs before HDRP renders the frame.
        public void Prepare(CommandBuffer cmd)
        {
            if (!baked)
            {
                cmd.SetComputeBufferParam(noise, 2, "_Stamps", stamps); cmd.SetComputeIntParam(noise, "_StampCount", stampCount);
                Bake(cmd, 0, baseNoise, "_Out3", 32, 32, 32); Bake(cmd, 1, detailNoise, "_Out3", 16, 16, 16); Bake(cmd, 2, weather, "_Out2", 128, 128, 1); Bake(cmd, 3, wave, "_Out2", 64, 64, 1);
                cmd.SetComputeTextureParam(atmo, 0, "_Out", trans); cmd.DispatchCompute(atmo, 0, 32, 8, 1); cmd.SetGlobalTexture("_MCTransmittance", trans);
                cmd.SetComputeTextureParam(atmo, 1, "_Out", multi); cmd.DispatchCompute(atmo, 1, 4, 4, 1); baked = true;
            }
            cmd.SetGlobalTexture("_MCTransmittance", trans); cmd.SetGlobalTexture("_MCMultiScatter", multi); cmd.SetGlobalTexture("_MCNoiseBase", baseNoise); cmd.SetGlobalTexture("_MCNoiseDetail", detailNoise); cmd.SetGlobalTexture("_MCWeather", weather); cmd.SetGlobalTexture("_MCWave", wave);
            cmd.SetComputeTextureParam(atmo, 2, "_Out", skyView); cmd.DispatchCompute(atmo, 2, 24, 16, 1); cmd.SetGlobalTexture("_MCSkyView", skyView);
            cmd.SetComputeMatrixParam(atmo, "_CloudVolInv", cloudVolInv); cmd.SetComputeTextureParam(atmo, 3, "_OutVol", cloudVol); cmd.DispatchCompute(atmo, 3, VU / 8, VV / 8, 1); cmd.SetGlobalTexture("_MCCloudVol", cloudVol);
        }
        void Bake(CommandBuffer cmd, int k, RenderTexture t, string slot, int x, int y, int z) { cmd.SetComputeIntParam(noise, "_Seed", 708); cmd.SetComputeTextureParam(noise, k, slot, t); cmd.DispatchCompute(noise, k, x, y, z); cmd.GenerateMips(t); }

        /// Camera dependent work, inside HDRP's frame once depth and matrices exist.
        public void RenderView(CommandBuffer cmd)
        {
            cmd.SetComputeTextureParam(atmo, 4, "_OutAir", air); cmd.SetComputeTextureParam(atmo, 4, "_OutDist", dist); cmd.DispatchCompute(atmo, 4, 20, 12, 1);
            cmd.SetGlobalTexture("_MCAir", air); cmd.SetGlobalTexture("_MCCloudDist", dist);
            int gx = (w + 7) / 8, gy = (h + 7) / 8;
            cmd.SetComputeTextureParam(march, 0, "_OutCol", cur); cmd.SetComputeTextureParam(march, 0, "_OutDepth", curZ); cmd.DispatchCompute(march, 0, gx, gy, 1);
            cmd.SetComputeTextureParam(march, 1, "_CurCol", cur); cmd.SetComputeTextureParam(march, 1, "_CurDepth", curZ); cmd.SetComputeTextureParam(march, 1, "_HistCol", hist[flip]);
            cmd.SetComputeTextureParam(march, 1, "_OutCol", hist[1 - flip]); cmd.SetComputeTextureParam(march, 1, "_OutDepth", outZ); cmd.DispatchCompute(march, 1, gx, gy, 1);
            flip = 1 - flip; historyValid = true; cmd.SetGlobalTexture("_MCCloudCol", hist[flip]); cmd.SetGlobalTexture("_MCCloudDepth", outZ);
        }

        static void Kill(RenderTexture t) { if (t) { t.Release(); CoreUtils.Destroy(t); } }
        void ReleaseScreen() { Kill(cur); Kill(curZ); Kill(outZ); Kill(hist[0]); Kill(hist[1]); }
        public void Dispose() { ReleaseScreen(); foreach (var t in new[] { baseNoise, detailNoise, weather, wave, trans, multi, skyView, cloudVol, air, dist }) Kill(t); }
    }
}
