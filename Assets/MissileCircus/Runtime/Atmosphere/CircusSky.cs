using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace MissileCircus
{
    /// Registers our atmosphere with HDRP, so that ambient light and reflections come from the same tables as the picture.
    [VolumeComponentMenu("Sky/Missile Circus Sky")]
    [SupportedOnRenderPipeline(typeof(HDRenderPipelineAsset))]
    [SkyUniqueID(708001)]
    public sealed class CircusSky : SkySettings
    {
        public IntParameter stamp = new IntParameter(0);
        public override int GetHashCode() { unchecked { return base.GetHashCode() * 23 + stamp.GetHashCode(); } }
        public override int GetHashCode(Camera camera) => GetHashCode();
        public override Type GetSkyRendererType() => typeof(CircusSkyRenderer);
    }

    public sealed class CircusSkyRenderer : SkyRenderer
    {
        public static Shader SkyShader;
        Material material; readonly MaterialPropertyBlock block = new();
        static readonly int k_Dir = Shader.PropertyToID("_PixelCoordToViewDirWS");
        public CircusSkyRenderer() { SupportDynamicSunLight = false; }
        public override void Build() { material = CoreUtils.CreateEngineMaterial(SkyShader ? SkyShader : Shader.Find("Hidden/MissileCircus/Sky")); }
        public override void Cleanup() { CoreUtils.Destroy(material); }
        public override void RenderSky(BuiltinSkyParameters p, bool renderForCubemap, bool renderSunDisk)
        {
            block.SetMatrix(k_Dir, p.pixelCoordToViewDirMatrix);
            CoreUtils.DrawFullScreen(p.commandBuffer, material, block, renderForCubemap ? 0 : 1);
        }
    }
}
