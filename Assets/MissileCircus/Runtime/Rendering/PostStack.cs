using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace MissileCircus
{
    /// The HDRP volume stack, built in code and driven by the look keys.
    public sealed class PostStack : IDisposable
    {
        readonly VolumeProfile profile; readonly GameObject go;
        public readonly CircusSky sky; public readonly Exposure exposure; public readonly Bloom bloom; public readonly Tonemapping tone; public readonly ColorAdjustments color; public readonly WhiteBalance white; public readonly Vignette vignette;
        public readonly FilmGrain grain; public readonly ChromaticAberration chroma; public readonly LensDistortion lens; public readonly MotionBlur blur; public readonly DepthOfField dof; public readonly ScreenSpaceAmbientOcclusion ao; public readonly HDShadowSettings shadow; public readonly ScreenSpaceLensFlare flare;
        public bool enableBlur = true, enableGrain = true, enableChroma = true, enableVignette = true, enableFlare = true; public float bloomScale = 1;

        public PostStack(Transform parent)
        {
            go = new GameObject("Post") { hideFlags = HideFlags.DontSave }; go.transform.SetParent(parent, false); var v = go.AddComponent<Volume>(); v.isGlobal = true; v.priority = 10;
            profile = ScriptableObject.CreateInstance<VolumeProfile>(); profile.hideFlags = HideFlags.HideAndDontSave; v.sharedProfile = profile;
            var env = Add<VisualEnvironment>(); env.skyType.value = SkySettings.GetUniqueID<CircusSky>(); env.skyAmbientMode.value = SkyAmbientMode.Dynamic; env.cloudType.value = 0;
            sky = Add<CircusSky>(); sky.updateMode.value = EnvironmentUpdateMode.OnChanged; sky.skyIntensityMode.value = SkyIntensityMode.Exposure; sky.exposure.value = 0;
            Add<Fog>().enabled.value = false; exposure = Add<Exposure>(); exposure.mode.value = ExposureMode.Fixed; tone = Add<Tonemapping>(); tone.mode.value = TonemappingMode.ACES;
            bloom = Add<Bloom>(); bloom.quality.value = 1; bloom.threshold.value = 0; bloom.scatter.value = .68f; color = Add<ColorAdjustments>(); white = Add<WhiteBalance>(); vignette = Add<Vignette>(); vignette.smoothness.value = .55f; vignette.roundness.value = 1;
            grain = Add<FilmGrain>(); grain.type.value = FilmGrainLookup.Thin1; grain.intensity.value = .12f; grain.response.value = .8f; chroma = Add<ChromaticAberration>(); chroma.intensity.value = .04f; lens = Add<LensDistortion>(); lens.intensity.value = 0;
            blur = Add<MotionBlur>(); blur.intensity.value = .55f; blur.maximumVelocity.value = 160; blur.minimumVelocity.value = 2; dof = Add<DepthOfField>(); dof.focusMode.value = DepthOfFieldMode.Off;
            ao = Add<ScreenSpaceAmbientOcclusion>(); ao.intensity.value = 1.2f; ao.radius.value = 1.2f; ao.directLightingStrength.value = .15f; shadow = Add<HDShadowSettings>(); shadow.maxShadowDistance.value = 260; shadow.cascadeShadowSplitCount.value = 3; shadow.cascadeShadowSplit0.value = .09f; shadow.cascadeShadowSplit1.value = .3f;
            flare = Add<ScreenSpaceLensFlare>(); flare.intensity.value = .25f; flare.bloomMip.value = 1; flare.streaksIntensity.value = .12f; flare.warpedFlareIntensity.value = .3f; flare.firstFlareIntensity.value = .35f; flare.secondaryFlareIntensity.value = .35f;
        }
        /// The exported film can afford more samples along each streak than a live frame.
        public bool FilmBlur { set { blur.quality.value = value ? ScalableSettingLevelParameter.LevelCount : 1; blur.sampleCount = 32; } }
        T Add<T>() where T : VolumeComponent { var c = profile.Add<T>(true); c.hideFlags = HideFlags.HideAndDontSave; return c; }

        public void Apply(in LookKey k, float evBias, VisualStyle style)
        {
            bool cel = style == VisualStyle.Cel; exposure.fixedExposure.value = k.ev - evBias; bloom.intensity.value = k.bloom * bloomScale * (cel ? .55f : 1); white.temperature.value = k.temperature; white.tint.value = k.tint; color.saturation.value = k.saturation + (cel ? 8 : 0); color.contrast.value = cel ? 0 : k.contrast;
            tone.mode.value = cel ? TonemappingMode.Neutral : TonemappingMode.ACES; vignette.intensity.value = enableVignette ? k.vignette * (cel ? .5f : 1) : 0; grain.active = enableGrain && !cel; chroma.active = enableChroma && !cel; blur.active = enableBlur; flare.active = enableFlare && !cel; ao.active = !cel;
        }
        public void Dispose() { foreach (var c in profile.components) CoreUtils.Destroy(c); CoreUtils.Destroy(profile); CoreUtils.Destroy(go); }
    }
}
