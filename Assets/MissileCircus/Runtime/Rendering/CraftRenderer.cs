using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace MissileCircus
{
    /// Places crafts and projectiles for the current time and feeds their lights to the glow layer.
    public sealed class CraftRenderer : IDisposable
    {
        /// A projectile close enough to be heard.
        public struct Near { public int id; public Vector3 pos, vel; public float t0; }
        public readonly List<Near> near = new(64); public float rank = 2; readonly Dictionary<Mesh, Mesh> wires = new(); int shownDebug; readonly MaterialPropertyBlock lodBlock = new();
        sealed class Piece { public Transform t; public MeshFilter f; public MeshRenderer r; public Mesh[] lods; }
        sealed class View { public Craft craft; public GameObject go; public readonly List<Piece> pieces = new(); public Material mat; public int lod = -1; public float size; }
        readonly List<View> views = new(); readonly List<UnityEngine.Object> owned = new(); readonly Transform root; readonly Material[] missileMats; readonly Mesh[,] missiles = new Mesh[3, 2];
        readonly struct Inst { public readonly Matrix4x4 objectToWorld, prevObjectToWorld; public readonly uint renderingLayerMask; public Inst(in Matrix4x4 a, in Matrix4x4 b) { objectToWorld = a; prevObjectToWorld = b; renderingLayerMask = 1; } }
        readonly List<Inst>[] batches = new List<Inst>[24]; readonly List<Inst> chunk = new(512);
        static readonly int k_P = Shader.PropertyToID("_HullP"), k_Q = Shader.PropertyToID("_HullQ"), k_S = Shader.PropertyToID("_HullSec"), k_Cull = Shader.PropertyToID("_HullCull"); static readonly Vector3 WingPivot = new(1.95f, 0, -1.6f), CanardPivot = new(1.02f, .12f, 4.1f), FinPivot = new(1.18f, .42f, -5.1f);
        public int MissilesDrawn { get; private set; } public int MissilesActive { get; private set; } public int debug; public bool showCrafts = true, showMissiles = true; public int maxMissiles = 800; public int Triangles { get; private set; } public int MeshCount => owned.Count;
        public static Color Hex(string s) { ColorUtility.TryParseHtmlString(s, out var c); return c; }

        public CraftRenderer(CircusAssets a, Transform parent, List<Craft> crafts)
        {
            var sh = a.Shader("MissileCircus/Hull"); root = new GameObject("Crafts") { hideFlags = HideFlags.DontSave }.transform; root.SetParent(parent, false);
            T Own<T>(T o) where T : UnityEngine.Object { owned.Add(o); return o; }
            Material Mat(string hull, string accent, string stripe, string dark, Vector3 glow, float panel, float wear, float coat, float pilot, float seed) { var m = Own(CoreUtils.CreateEngineMaterial(sh)); m.enableInstancing = true; m.SetColor("_HullColor", Hex(hull)); m.SetColor("_AccentColor", Hex(accent)); m.SetColor("_StripeColor", Hex(stripe)); m.SetColor("_DarkColor", Hex(dark)); m.SetVector("_GlowColor", glow); m.SetVector(k_P, new Vector4(panel, wear, coat, 1)); m.SetVector(k_Q, new Vector4(pilot, seed, 1, 0)); return m; }
            var blue = new Vector3(.30f, .62f, 1f); var amber = new Vector3(1f, .52f, .16f); var red = new Vector3(1f, .24f, .10f);
            var hero = new CraftFactory.HeroMeshes[3]; var esc = new Mesh[3]; var hev = new Mesh[3]; var riv = new Mesh[3]; var dro = new Mesh[3]; for (int i = 0; i < 3; i++) { hero[i] = CraftFactory.Hero(i); esc[i] = Own(CraftFactory.Escort(i)); hev[i] = Own(CraftFactory.Heavy(i)); riv[i] = Own(CraftFactory.Rival(i)); dro[i] = Own(CraftFactory.Drone(i)); foreach (var q in new[] { hero[i].body, hero[i].wing, hero[i].canard, hero[i].fin }) Own(q); }
            for (int k = 0; k < 3; k++) for (int l = 0; l < 2; l++) missiles[k, l] = Own(CraftFactory.Projectile(k, l)); for (int i = 0; i < batches.Length; i++) batches[i] = new List<Inst>(256);
            missileMats = new[] { Mat("#E9E7E1", "#C8361E", "#222831", "#33363C", amber, .55f, .35f, .5f, 0, 3), Mat("#D9DEE4", "#1E5FB8", "#222831", "#2A2E36", amber, .55f, .35f, .5f, 0, 5), Mat("#3A3D44", "#F0A020", "#222831", "#24262B", amber, .55f, .5f, .3f, 0, 7) };
            foreach (var c in crafts)
            {
                var v = new View { craft = c, go = new GameObject(c.name) { hideFlags = HideFlags.DontSave } }; v.go.transform.SetParent(root, false); views.Add(v);
                void Add(string n, Mesh[] l) { var g = new GameObject(n) { hideFlags = HideFlags.DontSave }; g.transform.SetParent(v.go.transform, false); var p = new Piece { t = g.transform, f = g.AddComponent<MeshFilter>(), r = g.AddComponent<MeshRenderer>(), lods = l }; p.r.sharedMaterial = v.mat; p.r.shadowCastingMode = ShadowCastingMode.On; p.r.motionVectorGenerationMode = MotionVectorGenerationMode.Object; p.r.lightProbeUsage = LightProbeUsage.Off; p.r.reflectionProbeUsage = ReflectionProbeUsage.Off; v.pieces.Add(p); }
                switch (c.kind)
                {
                    case CraftKind.Hero: v.size = 10; v.mat = Mat("#E6E3DA", "#F0620F", "#141E3C", "#1E2128", blue, 1, .42f, .85f, 1, 0); Add("Body", Array.ConvertAll(hero, x => x.body)); foreach (var s in new[] { "R", "L" }) { Add("Wing" + s, Array.ConvertAll(hero, x => x.wing)); Add("Canard" + s, Array.ConvertAll(hero, x => x.canard)); Add("Fin" + s, Array.ConvertAll(hero, x => x.fin)); } break;
                    case CraftKind.Rival: v.size = 7; v.mat = Mat("#23262E", "#D0162A", "#E8E4DA", "#101216", red, .9f, .35f, .9f, 0, 11); Add("Body", riv); break;
                    case CraftKind.Drone: v.size = 3.4f; v.mat = Mat("#E9ECEF", c.id % 2 == 0 ? "#2F7FE0" : "#F07A1E", "#1B2432", "#262B33", c.id % 2 == 0 ? blue : amber, .55f, .3f, .8f, 0, 31 + c.id); Add("Body", dro); break;
                    case CraftKind.Heavy: v.size = 115; v.mat = Mat("#7C848E", "#B4491C", "#20242C", "#23272E", amber, 7.5f, .75f, .12f, 0, 23); Add("Body", hev); break;
                    default: v.size = 7; v.mat = Mat("#A9B4C0", "#F3EFE6", "#14305E", "#1D2229", blue, .9f, .45f, .7f, 0, 17 + c.id); Add("Body", esc); break;
                }
            }
        }

        public void Evaluate(float w, float wPrev, Vector3 cam, float fovScale, GlowSystem glow, ShowData show, float sunLum)
        {
            float flick = 1 + .06f * Mathf.Sin(w * 211) + .05f * Mathf.Sin(w * 97.3f); bool relod = debug != shownDebug; shownDebug = debug; near.Clear();
            foreach (var v in views)
            {
                var p = v.craft.Pose(w); bool on = p.visible && showCrafts; if (v.go.activeSelf != on) v.go.SetActive(on); if (!on) continue;
                v.go.transform.SetPositionAndRotation(p.position, p.rotation); float d = (p.position - cam).magnitude * fovScale / v.size; int lod = debug == 5 ? (d < .35f ? 0 : d < .8f ? 1 : 2) : d < 16 ? 0 : d < 60 ? 1 : 2; /* the full mesh is so fine that its wires close up into a solid */ if (lod != v.lod || relod) { v.lod = lod; foreach (var q in v.pieces) q.f.sharedMesh = debug == 5 ? Wire(q.lods[lod]) : q.lods[lod]; v.mat.SetFloat(k_Cull, debug == 6 ? 0 : 2); }
                v.mat.SetVector(k_P, With(v.mat.GetVector(k_P), 3, p.thrust * flick)); v.mat.SetVector(k_Q, With(v.mat.GetVector(k_Q), 3, debug == 7 ? 7 + lod * .1f : debug)); if (debug == 6) { var ax = p.rotation * Vector3.right; v.mat.SetVector(k_S, new Vector4(ax.x, ax.y, ax.z, Vector3.Dot(ax, p.position - cam) + v.size * .02f)); }
                if (v.craft.kind == CraftKind.Hero) PoseHero(v, p); Engines(v.craft.kind, p, w, glow, flick);
            }
            foreach (var b in batches) b.Clear(); int active = 0, drawn = 0; var list = show.tracks; float hiR = 90 / fovScale;
            for (int i = 0; i < list.Count; i++)
            {
                var k = list[i]; if (w < k.gpu.t0) break; if (w >= k.gpu.t1 || !k.missile || k.rank >= rank) continue; active++; if (!showMissiles || drawn >= maxMissiles) continue; drawn++; Sample(show, k, w, out var pos, out var rot, out float em); Sample(show, k, wPrev, out var pp, out var pr, out _); float ds = (pos - cam).magnitude; if (ds < 450 && near.Count < 96) near.Add(new Near { id = k.id, pos = pos, vel = rot * Vector3.forward * Speed(show, k, w), t0 = k.gpu.t0 });
                if (ds < 5200 / fovScale) { float s = k.scale * 1.35f; int mesh = Mathf.Clamp(k.mesh, 0, 2), l = ds < hiR ? 0 : 1; batches[mesh * 2 + l].Add(new Inst(Matrix4x4.TRS(pos, rot, Vector3.one * s), Matrix4x4.TRS(pp, pr, Vector3.one * s))); }
                if (em > .02f) { var f = rot * Vector3.forward; var tail = pos - f * (2.4f * k.scale); float fl = flick * em * k.gpu.glow; glow.Add(tail, 1.5f * k.scale, new Vector3(1, .50f, .16f) * (26 * fl), 0, default, 1.5f); glow.Add(tail - f * 2.9f, .62f * k.scale, new Vector3(1, .62f, .28f) * (34 * fl), 1, f * 3.0f, .6f); }
            }
            MissilesActive = active; MissilesDrawn = drawn; Triangles = 0;
            for (int m = 0; m < 3; m++) for (int l = 0; l < 2; l++)
            {
                var b = batches[m * 2 + l]; if (b.Count == 0) continue; missileMats[m].SetVector(k_Q, With(missileMats[m].GetVector(k_Q), 3, debug == 7 ? 7 + l * .1f : debug)); missileMats[m].SetVector(k_S, new Vector4(0, 0, 0, -1)); missileMats[m].SetFloat(k_Cull, debug == 6 ? 0 : 2); var mesh = debug == 5 ? Wire(missiles[m, l]) : missiles[m, l]; if (debug == 7) lodBlock.SetVector(k_Q, missileMats[m].GetVector(k_Q)); var rp = new RenderParams(missileMats[m]) { worldBounds = new Bounds(cam, Vector3.one * 60000), shadowCastingMode = l == 0 ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true, motionVectorMode = MotionVectorGenerationMode.Object, layer = 0, matProps = debug == 7 ? lodBlock : null };
                for (int s = 0; s < b.Count; s += 400) { chunk.Clear(); for (int i = s; i < Mathf.Min(s + 400, b.Count); i++) chunk.Add(b[i]); Graphics.RenderMeshInstanced(rp, mesh, 0, chunk); }
            }
        }
        static float Speed(ShowData d, Track k, float w) { float dt = 1 / k.gpu.rate; Sample(d, k, w - dt, out var a, out _, out _); Sample(d, k, w + dt, out var b, out _, out _); return (b - a).magnitude / (2 * dt); }
        /// Edge list of a mesh, made the first time somebody asks to see it.
        Mesh Wire(Mesh m)
        {
            if (wires.TryGetValue(m, out var w)) return w; var t = m.triangles; var set = new HashSet<ulong>(); var l = new List<int>(t.Length); for (int i = 0; i < t.Length; i += 3) for (int k = 0; k < 3; k++) { int a = t[i + k], b = t[i + (k + 1) % 3]; if (set.Add((ulong)(uint)Mathf.Min(a, b) << 32 | (uint)Mathf.Max(a, b))) { l.Add(a); l.Add(b); } }
            w = UnityEngine.Object.Instantiate(m); w.name = m.name + " Wire"; w.hideFlags = HideFlags.HideAndDontSave; w.indexFormat = IndexFormat.UInt32; w.SetIndices(l, MeshTopology.Lines, 0, false); owned.Add(w); wires[m] = w; return w;
        }
        static Vector4 With(Vector4 v, int i, float x) { v[i] = x; return v; }

        public static void Sample(ShowData d, Track k, float w, out Vector3 pos, out Quaternion rot, out float em)
        {
            ref var g = ref k.gpu; float x = Mathf.Clamp((w - g.t0) * g.rate, 0, g.count - 1.001f); int i = (int)x; float f = x - i; int a = g.first, n = g.count - 1; Vector4 p0 = d.samples[a + Mathf.Max(i - 1, 0)], p1 = d.samples[a + i], p2 = d.samples[a + Mathf.Min(i + 1, n)], p3 = d.samples[a + Mathf.Min(i + 2, n)];
            Vector3 q0 = p0, q1 = p1, q2 = p2, q3 = p3; pos = q1 + .5f * f * (q2 - q0 + f * (2 * q0 - 5 * q1 + 4 * q2 - q3 + f * (3 * (q1 - q2) + q3 - q0))); var v = q2 - q0 + 2 * f * (2 * q0 - 5 * q1 + 4 * q2 - q3) + 3 * f * f * (3 * (q1 - q2) + q3 - q0); rot = v.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(v) : Quaternion.identity; em = Mathf.Lerp(p1.w, p2.w, f);
        }

        static void PoseHero(View v, in CraftPose p)
        {
            // wings: 0 folded along the fuselage, .5 cruise, 1 fully forward and raised like a bird of prey
            float sweep = Mathf.Lerp(-52, 0, Mathf.Clamp01(p.wings / .5f)) + Mathf.Lerp(0, 9, Mathf.Clamp01((p.wings - .5f) * 2)), dih = Mathf.Lerp(-3, 11, p.wings) + p.flap * 4; for (int s = 0; s < 2; s++)
            {
                float k = s == 0 ? 1 : -1; var mir = new Vector3(k, 1, 1); Transform W = v.pieces[1 + s * 3].t, C = v.pieces[2 + s * 3].t, T = v.pieces[3 + s * 3].t;
                Set(W, WingPivot, Quaternion.Euler(0, -sweep * -1 * -k, k * dih), mir); Set(C, CanardPivot, Quaternion.Euler(-p.flap * 16 - 2, k * Mathf.Lerp(34, 0, p.wings * 1.6f), k * 5), mir); Set(T, FinPivot, Quaternion.Euler(0, 0, -k * Mathf.Lerp(26, 0, Mathf.Clamp01(p.wings * 1.5f))), mir);
            }
            static void Set(Transform t, Vector3 pivot, Quaternion r, Vector3 mir) { t.localPosition = Vector3.Scale(pivot, mir); t.localRotation = r; t.localScale = mir; }
        }

        static void Engines(CraftKind kind, CraftPose p, float w, GlowSystem g, float flick)
        {
            var f = p.Forward; Vector3 P(float x, float y, float z) => p.position + p.rotation * new Vector3(x, y, z); float th = p.thrust * flick;
            if (kind == CraftKind.Hero) for (int s = -1; s <= 1; s += 2)
            {
                var n = P(1.03f * s, -.04f, -8.5f); g.Add(n, 1.1f, new Vector3(.36f, .62f, 1) * (22 * th), 0, default, 1); float len = 1.2f + 6.5f * th * th; g.Add(n - f * len * .5f, .50f, new Vector3(.42f, .66f, 1) * (30 * th), 1, f * len * .5f, .5f); g.Add(n - f * len * .28f, .24f, new Vector3(.9f, .95f, 1) * (90 * th), 1, f * len * .28f, .3f);
                for (int i = 1; i <= 5; i++) { float q = i * .92f; if (q > len) break; g.Add(n - f * q, .30f * (1 - i * .12f), new Vector3(.75f, .86f, 1) * (46 * th * (1 - i * .15f)), 0, default, .4f); }
            }
            else if (kind == CraftKind.Heavy) for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 3; i++) { var n = P((11 + i * 5.2f) * s, 2 + (i == 1 ? 3.4f : -1.6f), -119); g.Add(n, 8, new Vector3(1, .55f, .20f) * (13 * th), 0, default, 6); g.Add(n - f * 16, 2.3f, new Vector3(1, .60f, .28f) * (15 * th), 1, f * 16, 2); }
            else if (kind == CraftKind.Drone) { var n = P(0, 0, -3.1f); var c = new Vector3(.55f, .74f, 1); g.Add(n, .8f, c * (18 * th), 0, default, 1); float len = .8f + 2.4f * th; g.Add(n - f * len * .5f, .26f, c * (34 * th), 1, f * len * .5f, .5f); }
            else { var c = kind == CraftKind.Rival ? new Vector3(1, .26f, .12f) : new Vector3(.40f, .66f, 1); var n = P(0, 0, -6.1f); g.Add(n, 1.0f, c * (22 * th), 0, default, 1); float len = 1 + 5 * th; g.Add(n - f * len * .5f, .42f, c * (34 * th), 1, f * len * .5f, .5f); }
            if (kind != CraftKind.Heavy) { float b = Mathf.Repeat(w, 1.25f) < .09f ? 1 : 0; if (b > 0) g.Add(P(0, .9f, -3.2f), .30f, new Vector3(1, .95f, .9f) * 60, 2, default, .3f); }
        }
        public void Dispose() { foreach (var o in owned) CoreUtils.Destroy(o); if (root) CoreUtils.Destroy(root.gameObject); }
    }
}
