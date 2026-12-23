using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace MissileCircus
{
    public enum VisualStyle { Cinematic, Cel }

    /// The whole show as a function of time. Evaluate(t) is the only way state changes, so any moment can be visited in any order.
    public sealed class DemoWorld : IDisposable
    {
        public const double Duration = 180.0;
        public readonly GameObject root; public readonly Camera camera; public readonly HDAdditionalCameraData cameraData; public readonly PostStack post; public readonly SkySystem sky;
        public readonly Score score; public readonly ShotList shots; public readonly SmokeSystem smoke; public readonly CraftRenderer crafts; public readonly GlowSystem glow; public readonly LightForms forms; readonly GraphicsBuffer stamps; readonly RenderTexture cookie; readonly HDAdditionalLightData sunData; const float CookieSize = 700;
        readonly CircusAssets assets; readonly Light sun; readonly Material composite, pathMat; readonly GraphicsBuffer pathIds; readonly uint[] pathList = new uint[2048]; int pathCount; readonly Light[] near = new Light[4]; readonly CommandBuffer pre = new() { name = "MC Prepare" };
        public LookKey look; public Vector3 sunDir; public double time; public VisualStyle style; public float evBias; public float world; public int shotIndex = -1; public bool showSmoke = true, showGlow = true, showForms = true, showClouds = true, showOutline = true, showPaths, smokeAge, noiseSlice; public RenderTexture NoiseSlice { get; } = new(256, 256, 0, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm) { name = "MC NoiseSlice", hideFlags = HideFlags.HideAndDontSave }; public Quality quality { get; private set; } = Quality.Presets[(int)QualityLevel.High]; float cloudSteps = 1; public float shake = 1, flash = 1; public int LightsActive { get; private set; }
        readonly ShowLight[] picked = new ShowLight[CircusGlobals.MaxLights]; float prevWorld;
        int frame; bool reset = true; CircusGlobals g; static readonly int k_Globals = Shader.PropertyToID("MCGlobals");

        public DemoWorld(CircusAssets assets)
        {
            this.assets = assets; root = new GameObject("World") { hideFlags = HideFlags.DontSave };
            CircusSkyRenderer.SkyShader = assets.Shader("Hidden/MissileCircus/Sky"); composite = CoreUtils.CreateEngineMaterial(assets.Shader("Hidden/MissileCircus/Composite")); pathMat = CoreUtils.CreateEngineMaterial(assets.Shader("Hidden/MissileCircus/Paths")); pathIds = new GraphicsBuffer(GraphicsBuffer.Target.Structured, pathList.Length, 4); NoiseSlice.Create();
            score = new Score(); shots = new ShotList(score); stamps = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.Max(1, score.data.stamps.Count), 32); stamps.SetData(score.data.stamps);
            sky = new SkySystem(assets) { stamps = stamps, stampCount = score.data.stamps.Count }; smoke = new SmokeSystem(assets, score.data); smoke.Warmup(); glow = new GlowSystem(assets); forms = new LightForms(assets); crafts = new CraftRenderer(assets, root.transform, score.crafts);
            post = new PostStack(root.transform);
            var cg = Child("Camera"); camera = cg.AddComponent<Camera>(); cameraData = cg.AddComponent<HDAdditionalCameraData>(); ConfigureCamera();
            var sg = Child("Sun"); sun = sg.AddComponent<Light>(); sun.type = LightType.Directional; var sd = sg.AddComponent<HDAdditionalLightData>(); sun.shadows = LightShadows.Soft; sun.useColorTemperature = false; sd.angularDiameter = .6f; sd.SetShadowResolution(2048); sunData = sd; cookie = SkySystem.Tex2(256, 256, UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat, "SunCookie"); sd.SetCookie(cookie, new Vector2(CookieSize, CookieSize));
            for (int i = 0; i < near.Length; i++) { var lg = Child("Blast light " + i); near[i] = lg.AddComponent<Light>(); near[i].type = LightType.Point; near[i].shadows = LightShadows.None; near[i].enabled = false; var hd = lg.AddComponent<HDAdditionalLightData>(); hd.affectsVolumetric = false; hd.applyRangeAttenuation = true; }
            ApplyQuality(quality, 1);
            var pg = Child("Pass"); var v = pg.AddComponent<CustomPassVolume>(); v.isGlobal = true; v.injectionPoint = CustomPassInjectionPoint.BeforePostProcess; v.customPasses.Add(new CircusPass { world = this, name = "MC Medium", targetColorBuffer = CustomPass.TargetBuffer.Camera, targetDepthBuffer = CustomPass.TargetBuffer.Camera });
        }
        GameObject Child(string n) { var o = new GameObject(n) { hideFlags = HideFlags.DontSave }; o.transform.SetParent(root.transform, false); return o; }

        void ConfigureCamera()
        {
            camera.nearClipPlane = .25f; camera.farClipPlane = 60000; camera.fieldOfView = 50; camera.allowHDR = true;
            cameraData.clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky; cameraData.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing; cameraData.TAAQuality = HDAdditionalCameraData.TAAQualityLevel.High; cameraData.taaSharpenStrength = .35f; cameraData.stopNaNs = true; cameraData.dithering = true;
        }

        /// Densities and resolutions of a preset. autoScale only ever touches the internal resolution of clouds and smoke.
        public void ApplyQuality(Quality q, float autoScale)
        {
            quality = q; sky.SetScale(q.cloudScale * autoScale); smoke.Configure(q.drawnPuffs, q.smokeScale * autoScale, 1 / q.puffLod); smoke.rank = crafts.rank = q.rank; crafts.maxMissiles = q.missiles; forms.strands = q.forms; forms.gain = 420f / q.forms; cloudSteps = q.cloudSteps / 128f; sunData.SetShadowResolution(q.shadow); post.bloom.quality.value = q.bloom; Cut();
        }

        /// Leaves layers out of the picture, to see what each of them costs. Names are those of AppArgs.Layers.
        public void Hide(string[] names)
        {
            void Off(FrameSettingsField f) { cameraData.customRenderingSettings = true; cameraData.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f] = true; cameraData.renderingPathCustomFrameSettings.SetEnabled(f, false); }
            foreach (var n in names) switch (n) { case "clouds": showClouds = false; break; case "smoke": showSmoke = false; break; case "glow": showGlow = false; break; case "forms": showForms = false; break; case "crafts": crafts.showCrafts = crafts.showMissiles = false; break; case "ao": Off(FrameSettingsField.SSAO); break; case "blur": Off(FrameSettingsField.MotionBlur); break; case "post": Off(FrameSettingsField.Postprocess); break; }
        }

        public void Cut() { reset = true; }
        /// Places the camera on the authored shot of the current time. Returns true on a cut.
        public bool Direct() { var c = shots.Evaluate((float)time, shake, out int i); camera.transform.SetPositionAndRotation(c.pos, c.rot); camera.fieldOfView = c.fov; bool cut = i != shotIndex; Shot(i, true); return cut; }
        /// The director is on shot i. A hard cut forgets everything that was accumulated for the previous view: anti-aliasing, clouds, motion.
        public void Shot(int i, bool hard) { if (i == shotIndex) return; shotIndex = i; if (hard) Cut(); } public int Resets { get; private set; }

        public void Evaluate(double t)
        {
            time = t; prevWorld = world; world = TimeWarp.ToWorld((float)t); look = Look.At((float)t); sunDir = Look.SunDirection(look);
            post.Apply(look, evBias, style);
        }

        /// Call once per rendered frame after the camera has been placed.
        public void BeforeRender(int width, int height)
        {
            frame++; var cam = camera.transform.position; if (reset) { prevWorld = world; post.blur.active = false; Resets++; /* the crafts still remember where they were for the previous view */ } float fovScale = Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad) / .4663f;
            glow.Begin(); crafts.Evaluate(world, prevWorld, cam, fovScale, glow, score.data, 1); forms.Evaluate((float)time, world); if (!showForms) forms.Hide(); int nl = PickLights(cam);
            if (reset) { sky.ResetHistory(); HDCamera.GetOrCreate(camera).Reset(); }
            Vector3 trans = Look.SunTransmittance(Look.AtmosphereKm(cam.y), sunDir.y); float E = 10 * look.sunPower; var col = trans * E; float m = Mathf.Max(col.x, Mathf.Max(col.y, col.z), 1e-5f);
            sun.transform.rotation = Quaternion.LookRotation(-sunDir); sun.color = new Color(col.x / m, col.y / m, col.z / m).gamma; sun.intensity = m; sun.enabled = m > .002f;
            sky.PlaceVolume(cam, sunDir); var cs = sky.Resize(width, height);
            g.camPos = V(cam, camera.nearClipPlane); g.time = new Vector4((float)time, style == VisualStyle.Cel ? 1 : 0, frame, sky.HistoryValid ? 1 : 0); g.sunDir = V(sunDir, .0062f); g.sunRad = new Vector4(E, E * .98f, E * .95f, look.stars); g.sunLocal = V(col, 1.35f);
            g.atmo = new Vector4(Look.AtmosphereKm(cam.y), 1, look.haze, look.hazeHeight); g.cloudA = new Vector4(1100, 260, 900, showClouds ? look.seaCover : -2); g.cloudB = new Vector4(look.towerHeight, showClouds ? look.towers : 0, .032f, .46f); g.cloudC = new Vector4((float)time * 6 + 5200, (float)time * 2.5f + 1200, look.cirrus, cloudSteps);
            g.ambTop = V(look.ambientTint, look.ambient); g.cloudRes = R(cs.x, cs.y);  g.screen = R(width, height); var focus = Focus(cam); smoke.PlaceVolume(focus, sunDir); var ss = smoke.Resize(width, height); g.smokeVol = smoke.VolumeMatrix; g.focus = V(focus, nl); g.smokeP = new Vector4(Look.SmokeAmbient(look.time), 1, showSmoke ? 1 : 0, 1); g.celP = new Vector4(Mathf.Max(1, height / 720f), 0, smokeAge ? 1 : 0, 0); g.smokeRes = R(ss.x, ss.y); g.cloudVol = sky.CloudVolume; g.volP = new Vector4(sky.CloudSlice, smoke.VolumeScale.y, smoke.VolumeScale.z, 0);
            pre.Clear(); ConstantBuffer.PushGlobal(pre, g, k_Globals); if (!showSmoke) pre.SetGlobalTexture("_MCSmokeVol", Texture3DBlack); pre.SetGlobalTexture("_MCSmokeCol", Texture2D.blackTexture); pre.SetGlobalTexture("_MCSmokeZ", Texture2D.blackTexture); sky.Prepare(pre); if (showSmoke) smoke.Prepare(pre, camera, world, height, reset); smoke.PollStats(); glow.Upload(pre); if (showPaths) ListPaths(pre, cam); if (noiseSlice) { CoreUtils.SetRenderTarget(pre, NoiseSlice); pre.SetGlobalFloat("_MCSliceSplit", 0); CoreUtils.DrawFullScreen(pre, composite, null, 3); }
            var cc = SubjectNear(cam); sun.transform.position = cc; var atmo = assets.Compute("Atmosphere"); pre.SetComputeVectorParam(atmo, "_CookieO", cc); pre.SetComputeVectorParam(atmo, "_CookieU", sun.transform.right * CookieSize); pre.SetComputeVectorParam(atmo, "_CookieV", sun.transform.up * CookieSize); pre.SetComputeTextureParam(atmo, 5, "_OutCookie", cookie); if (!showSmoke) pre.SetComputeTextureParam(atmo, 5, "_MCSmokeVol", Texture3DBlack); pre.DispatchCompute(atmo, 5, 32, 32, 1); Graphics.ExecuteCommandBuffer(pre); cookie.IncrementUpdateCount();
            // the environment probe is expensive: refresh it when the light has visibly moved
            post.sky.stamp.value = HashCode.Combine(Mathf.RoundToInt(look.sunElevation * 3), Mathf.RoundToInt(look.sunAzimuth / 4), Mathf.RoundToInt(cam.y / 300), Mathf.RoundToInt(look.seaCover * 20)); reset = false;
        }
        /// The light volume follows whatever the picture is about: the nearest craft in view, else the middle distance.
        Vector3 Focus(Vector3 cam) { var f = camera.transform.forward; var best = cam + f * 1100; float bd = 1400; foreach (var c in score.crafts) { if (c.kind == CraftKind.Heavy) continue; var p = c.Pose(world); if (!p.visible) continue; var d = p.position - cam; float l = d.magnitude; if (l < bd && Vector3.Dot(d, f) > l * .55f) { bd = l; best = Vector3.Lerp(p.position, cam + f * 500, .35f); } } return best; }

        Vector3 SubjectNear(Vector3 cam) { var best = cam + camera.transform.forward * 60; float bd = 3000; foreach (var c in score.crafts) { var p = c.Pose(world); if (!p.visible) continue; float l = (p.position - cam).magnitude; if (l < bd) { bd = l; best = p.position; } } return best; }
        /// Strongest transient lights of this instant. Explosions come from the timeline, engines from the crafts.
        unsafe int PickLights(Vector3 cam)
        {
            int n = 0; void Put(ShowLight l) { if (n < picked.Length) { picked[n++] = l; return; } int w = 0; for (int i = 1; i < n; i++) if (picked[i].weight < picked[w].weight) w = i; if (picked[w].weight < l.weight) picked[w] = l; }
            foreach (var e in score.data.lights) { float a = world - e.time; if (a < 0 || a > e.duration) continue; float k = Mathf.Min(1, a / e.attack) * Mathf.Exp(-Mathf.Max(0, a - e.attack) * 3.2f) * Mathf.Clamp01((e.duration - a) * 5) * flash; var c = e.color * k; float d = (e.position - cam).sqrMagnitude; Put(new ShowLight { position = e.position, radius = e.radius, color = c, weight = c.x / (d + 40000) }); if (k > .02f) glow.Add(e.position, e.radius * 3.2f, new Vector3(1, .55f, .22f) * (7 * k), 0, default, e.radius); }
            float ft = (float)time; if (ft > 171) { float q = Stage.S5((ft - 171.5f) / 3.5f) * (1 - .35f * Stage.S01((ft - 176) / 4)); float tw = 1 + .06f * Mathf.Sin(ft * 5.1f) + .04f * Mathf.Sin(ft * 11.3f); glow.Add(Score.Heart, 620 * tw, new Vector3(1, .66f, .34f) * (.55f * q), 2, default, 10); glow.Add(Score.Heart, 1500, new Vector3(1, .52f, .24f) * (.045f * q), 0, default, 10); glow.Add(Score.Heart, 70, new Vector3(1, .84f, .62f) * (6 * q), 0, default, 10); }
            var h = score.hero.Pose(world); if (h.visible) Put(new ShowLight { position = h.position - h.Forward * 11, radius = 4, color = new Vector3(.40f, .62f, 1) * (130 * h.thrust * h.thrust), weight = 1e3f }); LightsActive = n; PlaceBlastLights(n, cam);
            for (int i = 0; i < n; i++) { g.lightPos[i * 4] = picked[i].position.x; g.lightPos[i * 4 + 1] = picked[i].position.y; g.lightPos[i * 4 + 2] = picked[i].position.z; g.lightPos[i * 4 + 3] = picked[i].radius; g.lightCol[i * 4] = picked[i].color.x; g.lightCol[i * 4 + 1] = picked[i].color.y; g.lightCol[i * 4 + 2] = picked[i].color.z; } return n;
        }
        /// The brightest explosions near the picture also light the crafts through HDRP, as shadowless point lights.
        void PlaceBlastLights(int n, Vector3 cam)
        {
            var at = SubjectNear(cam); int used = 0; Span<int> best = stackalloc int[4]; for (int k = 0; k < near.Length; k++) { int b = -1; float bw = .6f; for (int i = 0; i < n; i++) { bool taken = false; for (int j = 0; j < used; j++) taken |= best[j] == i; if (taken || picked[i].weight >= 1e3f) continue; float w = picked[i].color.x / ((picked[i].position - at).sqrMagnitude + 400); if (w > bw) { bw = w; b = i; } } if (b < 0) break; best[used++] = b; }
            for (int k = 0; k < near.Length; k++) { var l = near[k]; bool on = k < used; if (l.enabled != on) l.enabled = on; if (!on) continue; var s = picked[best[k]]; float m = Mathf.Max(s.color.x, Mathf.Max(s.color.y, s.color.z)); l.transform.position = s.position; l.color = new Color(s.color.x / m, s.color.y / m, s.color.z / m).gamma; l.intensity = m * .8f; l.range = Mathf.Clamp(Mathf.Sqrt(m) * 1.4f, 50, 2500); }
        }
        void ListPaths(CommandBuffer cmd, Vector3 cam) { pathCount = 0; var l = score.data.tracks; for (int i = 0; i < l.Count && pathCount < pathList.Length; i++) { var t = l[i]; if (t.gpu.t0 > world) break; if (world > t.gpu.t1 + 1.5f || t.rank >= quality.rank) continue; pathList[pathCount++] = (uint)i; } cmd.SetBufferData(pathIds, pathList, 0, 0, Mathf.Max(1, pathCount)); pathMat.SetBuffer("_Ids", pathIds); pathMat.SetBuffer("_TracksR", smoke.Tracks); pathMat.SetBuffer("_SamplesR", smoke.Samples); pathMat.SetVector("_Path", new Vector4(world, 96, 7, 0)); }
        static Vector4 V(Vector3 v, float w) => new(v.x, v.y, v.z, w); static Vector4 R(int w, int h) => new(w, h, 1f / w, 1f / h);
        static Texture3D black3; static Texture3D Texture3DBlack { get { if (!black3) { black3 = new Texture3D(1, 1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave }; black3.SetPixels32(new Color32[1]); black3.Apply(); } return black3; } }

        internal void RenderMedium(CustomPassContext ctx)
        {
            var cmd = ctx.cmd; sky.RenderView(cmd);
            CoreUtils.SetRenderTarget(cmd, ctx.cameraColorBuffer); CoreUtils.DrawFullScreen(cmd, composite, null, 0); if (style == VisualStyle.Cel && showOutline) { cmd.SetGlobalTexture("_MCNormal", ctx.cameraNormalBuffer); CoreUtils.DrawFullScreen(cmd, composite, null, 4); }
            if (showSmoke) { smoke.Draw(cmd); CoreUtils.SetRenderTarget(cmd, ctx.cameraColorBuffer); CoreUtils.DrawFullScreen(cmd, composite, null, 1); }
            CoreUtils.SetRenderTarget(cmd, ctx.cameraColorBuffer, ctx.cameraDepthBuffer); forms.Draw(cmd); if (showGlow) glow.Draw(cmd); if (showPaths && pathCount > 0) cmd.DrawProcedural(Matrix4x4.identity, pathMat, 0, MeshTopology.Triangles, 96 * 6, pathCount);
            CoreUtils.SetRenderTarget(cmd, ctx.cameraMotionVectorsBuffer); CoreUtils.DrawFullScreen(cmd, composite, null, 2);
        }

        /// Shape noise, detail noise and weather map as three square panels, for the documents.
        public void RenderNoise(RenderTexture target, int panel) { var c = new CommandBuffer { name = "MC Noise" }; c.SetGlobalFloat("_MCSliceSplit", panel); CoreUtils.SetRenderTarget(c, target); CoreUtils.DrawFullScreen(c, composite, null, 3); Graphics.ExecuteCommandBuffer(c); c.Release(); }
        public void Dispose() { smoke.Dispose(); glow.Dispose(); forms.Dispose(); crafts.Dispose(); stamps.Dispose(); cookie.Release(); CoreUtils.Destroy(cookie); sky.Dispose(); post.Dispose(); pre.Release(); pathIds.Dispose(); NoiseSlice.Release(); CoreUtils.Destroy(NoiseSlice); CoreUtils.Destroy(pathMat); CoreUtils.Destroy(composite); CoreUtils.Destroy(root); }
    }
}
