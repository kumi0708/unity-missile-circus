using UnityEngine;
using R = MissileCircus.MeshBuilder.Ring;
using F = MissileCircus.MeshBuilder.Foil;

namespace MissileCircus
{
    /// Every flying shape of the film. All designs are original fiction; proportions follow the silhouette, not any real aircraft.
    public static class CraftFactory
    {
        public sealed class HeroMeshes { public Mesh body, wing, canard, fin; }
        static int L(int lod, int a) => Mathf.Max(4, a >> lod);

        // ---- hero "KESTREL ZERO": needle nose, sharp chines, forward swept wings that fold like a swift
        static readonly R[] Fuselage =
        {
            new(9.60f, .012f, .012f, .012f, -.10f, 2, 2), new(9.0f, .10f, .085f, .08f, -.095f, 1.9f, 2), new(7.6f, .30f, .23f, .20f, -.06f, 1.75f, 2), new(5.9f, .56f, .42f, .33f, 0, 1.6f, 2.1f), new(4.2f, .86f, .60f, .44f, .04f, 1.5f, 2.3f), new(2.4f, 1.22f, .72f, .52f, .05f, 1.42f, 2.7f),
            new(.4f, 1.62f, .78f, .58f, .03f, 1.4f, 3.2f), new(-1.8f, 1.86f, .74f, .60f, 0, 1.45f, 3.4f), new(-4.0f, 1.78f, .64f, .56f, -.02f, 1.5f, 3.2f), new(-6.0f, 1.42f, .50f, .46f, -.03f, 1.6f, 2.8f), new(-7.6f, .72f, .34f, .30f, -.02f, 1.8f, 2.2f), new(-8.9f, .16f, .12f, .10f, 0, 2, 2)
        };
        static readonly R[] Canopy = { new(5.75f, .02f, .02f, .05f, .34f), new(5.2f, .22f, .20f, .10f, .40f, 2.2f), new(4.4f, .36f, .42f, .10f, .46f, 2.3f), new(3.4f, .42f, .54f, .10f, .53f, 2.3f), new(2.3f, .38f, .48f, .10f, .60f, 2.2f), new(1.2f, .24f, .28f, .10f, .66f, 2.1f), new(.2f, .03f, .04f, .05f, .74f) };
        static readonly R[] Nacelle = { new(2.9f, .46f, .40f, .40f, -.42f, 5, 5, 1.22f), new(2.0f, .52f, .46f, .46f, -.42f, 5, 5, 1.24f), new(0, .60f, .54f, .52f, -.36f, 4, 4.5f, 1.26f), new(-3, .66f, .60f, .54f, -.22f, 3, 3.6f, 1.22f), new(-5.6f, .62f, .60f, .56f, -.12f, 2.3f, 2.6f, 1.14f), new(-7.4f, .56f, .55f, .54f, -.06f, 2, 2, 1.06f) };

        public static HeroMeshes Hero(int lod)
        {
            var h = new HeroMeshes(); int a = L(lod, 96), b = L(lod, 72); var m = new MeshBuilder();
            m.Loft(Fuselage, a, b, Part.Hull, (z, t) => { float s = Mathf.Sin(t), c = Mathf.Abs(Mathf.Cos(t)); if (z > 8.55f) return Part.Dark; if (z < 6.2f && z > 1.1f && s > .80f) return Part.Dark; if (z < 6.8f && z > -5.5f && c > .965f) return Part.Accent; return z < -7.4f ? Part.Metal : Part.Hull; });
            m.Loft(Canopy, L(lod, 40), L(lod, 36), Part.Glass, (z, t) => Mathf.Abs(z - 3.95f) < .05f || Mathf.Abs(z - 1.55f) < .06f || Mathf.Sin(t) < .16f ? Part.Dark : z < 1.5f ? Part.Hull : Part.Glass);
            // dorsal spine, breathing slits and sensor ridge
            m.Loft(new[] { new R(.9f, .02f, .02f, .1f, .80f), new R(-.4f, .20f, .20f, .1f, .72f, 1.7f), new R(-3, .26f, .24f, .1f, .60f, 1.6f), new R(-6, .16f, .16f, .1f, .44f, 1.7f), new R(-8.2f, .02f, .03f, .1f, .28f) }, L(lod, 36), L(lod, 24), Part.Accent);
            m.Mirror(() =>
            {
                m.Loft(Nacelle, L(lod, 60), L(lod, 40), Part.Hull, (z, t) => z > 2.72f ? Part.Metal : z < -6.5f ? Part.Metal : Mathf.Sin(t) < -.93f && z < 1 && z > -4 ? Part.Dark : Part.Hull);
                var lip = Nacelle[0]; var inner = new[] { new R(2.9f, lip.w, lip.hu, lip.hd, lip.y, 5, 5, lip.x), new R(2.86f, lip.w * .90f, lip.hu * .88f, lip.hd * .88f, lip.y, 5, 5, lip.x), new R(1.2f, .40f, .34f, .34f, -.40f, 3, 3, 1.24f), new R(-.8f, .34f, .32f, .32f, -.36f, 2, 2, 1.25f) }; System.Array.Reverse(inner);
                m.Loft(inner, L(lod, 20), L(lod, 32), Part.Intake, null, true); m.glow = 2; m.Cap(inner[0], 48, Part.Intake, true); m.glow = 1;
                // nozzle: outer petals ring, inner cone, burner disc
                var nz = new[] { new R(-8.45f, .455f, .455f, .455f, -.04f, 2, 2, 1.03f), new R(-8.0f, .52f, .52f, .52f, -.05f, 2, 2, 1.04f), new R(-7.35f, .575f, .575f, .565f, -.06f, 2, 2, 1.06f) }; m.Loft(nz, L(lod, 14), L(lod, 48), Part.Nozzle);
                var ni = new[] { new R(-8.45f, .455f, .455f, .455f, -.04f, 2, 2, 1.03f), new R(-8.0f, .43f, .43f, .43f, -.05f, 2, 2, 1.04f), new R(-7.0f, .36f, .36f, .36f, -.06f, 2, 2, 1.06f) }; m.glow = .55f; m.Loft(ni, L(lod, 16), L(lod, 40), Part.Glow, null, true); m.glow = 1; m.Cap(ni[2], 32, Part.Glow, false);
                // chine strake running into the wing root
                m.Wing(new[] { new F(new Vector3(.62f, .08f, 5.4f), 6.6f, .020f, Vector3.up), new F(new Vector3(1.55f, .02f, 2.6f), 5.4f, .028f, Vector3.up), new F(new Vector3(2.05f, -.02f, .9f), 4.6f, .034f, Vector3.up) }, L(lod, 14), L(lod, 24), Part.Hull, (s, c) => c < .05f ? Part.Accent : Part.Hull);
                // ventral keel
                m.Wing(new[] { new F(new Vector3(1.05f, -.72f, -3.8f), 2.6f, .05f, new Vector3(.9f, -.3f, 0)), new F(new Vector3(1.38f, -1.55f, -5.0f), 1.3f, .04f, new Vector3(.9f, -.3f, 0)) }, L(lod, 8), L(lod, 14), Part.Hull, (s, c) => s > .82f ? Part.Accent : Part.Hull);
                // formation light strips and a small sensor blister
                m.glow = .5f; m.Box(new Vector3(1.50f, .30f, 1.1f), new Vector3(.03f, .045f, .55f), Part.Glow, .3f); m.glow = 1; m.Box(new Vector3(.52f, .52f, -.2f), new Vector3(.09f, .05f, .45f), Part.Dark, .3f);
            });
            h.body = m.Build("HeroBody" + lod);

            // forward swept wing about its root pivot (0,0,0) = body (1.95, 0, -1.6)
            var w = new MeshBuilder(); int ws = L(lod, 44), wc = L(lod, 34);
            w.Wing(new[] { new F(new Vector3(-.35f, 0, 1.9f), 4.5f, .052f, Vector3.up), new F(new Vector3(1.5f, .06f, 1.75f), 3.55f, .046f, Vector3.up, .4f), new F(new Vector3(3.5f, .20f, 2.35f), 2.55f, .040f, Vector3.up, .8f), new F(new Vector3(5.6f, .44f, 3.20f), 1.55f, .036f, new Vector3(-.1f, 1, 0), 1.2f), new F(new Vector3(6.3f, .66f, 3.32f), .95f, .034f, new Vector3(-.45f, 1, 0), 1.4f) }, ws, wc, Part.Hull,
                (s, c) => c < .045f ? Part.Accent : s > .90f ? Part.Accent : s > .70f && s < .735f ? Part.Stripe : c > .76f && s > .16f && s < .62f ? Part.Dark : Part.Hull);
            w.Loft(new[] { new R(3.95f, .01f, .01f, .01f, .62f, 2, 2, 6.34f), new R(3.4f, .07f, .07f, .07f, .63f, 2, 2, 6.34f), new R(2.2f, .075f, .075f, .075f, .64f, 2, 2, 6.33f), new R(1.5f, .02f, .02f, .02f, .64f, 2, 2, 6.32f) }, L(lod, 14), L(lod, 14), Part.Metal); w.glow = 1.2f; w.Box(new Vector3(6.44f, .66f, 2.9f), new Vector3(.02f, .025f, .20f), Part.Glow, .3f); w.glow = 1;
            for (int i = 0; i < 3; i++) w.Loft(new[] { new R(.1f, .01f, .01f, .05f, -.10f + i * .03f, 2, 2, 1.0f + i * 1.25f), new R(-.7f, .06f, .05f, .10f, -.11f + i * .05f, 2, 2, 1.0f + i * 1.25f), new R(-2.0f + i * .5f, .05f, .05f, .08f, -.06f + i * .05f, 2, 2, 1.0f + i * 1.25f), new R(-2.75f + i * .72f, .01f, .01f, .01f, .0f + i * .05f, 2, 2, 1.0f + i * 1.25f) }, L(lod, 14), L(lod, 12), Part.Dark);
            h.wing = w.Build("HeroWing" + lod);
            var cn = new MeshBuilder(); cn.Wing(new[] { new F(new Vector3(0, 0, .75f), 1.65f, .045f, Vector3.up), new F(new Vector3(1.55f, .12f, .10f), .85f, .04f, Vector3.up), new F(new Vector3(1.95f, .17f, -.20f), .45f, .035f, Vector3.up) }, L(lod, 18), L(lod, 18), Part.Hull, (s, c) => s > .80f ? Part.Accent : c < .05f ? Part.Metal : Part.Hull); h.canard = cn.Build("HeroCanard" + lod);
            var fn = new MeshBuilder(); var fu = new Vector3(-.86f, .5f, 0); fn.Wing(new[] { new F(new Vector3(0, 0, 1.6f), 3.1f, .045f, fu), new F(new Vector3(.62f, 1.05f, .55f), 2.2f, .04f, fu), new F(new Vector3(1.32f, 2.30f, -.95f), 1.15f, .035f, fu), new F(new Vector3(1.42f, 2.48f, -1.25f), .7f, .03f, fu) }, L(lod, 24), L(lod, 22), Part.Hull, (s, c) => s > .80f ? Part.Accent : s > .62f && s < .67f ? Part.Stripe : c > .74f && s > .12f && s < .58f ? Part.Dark : Part.Hull); h.fin = fn.Build("HeroFin" + lod);
            return h;
        }

        /// Slim showpiece projectile. Three heads and fin sets tell the choreographic families apart.
        public static Mesh Projectile(int kind, int lod)
        {
            var m = new MeshBuilder(); int a = lod == 0 ? 26 : 7, b = lod == 0 ? 18 : 6; float len = kind == 1 ? 4.6f : kind == 2 ? 3.4f : 3.9f, r = kind == 1 ? .19f : kind == 2 ? .22f : .17f;
            m.Loft(new[] { new R(-len * .5f, r * .78f, r * .78f, r * .78f), new R(-len * .44f, r, r, r), new R(len * .24f, r, r, r), new R(len * (kind == 2 ? .40f : .36f), r * .80f, r * .80f, r * .80f), new R(len * .46f, r * .40f, r * .40f, r * .40f), new R(len * .5f, .004f, .004f, .004f) }, a, b, Part.Hull, (z, t) => z > len * .33f ? Part.Dark : Mathf.Abs(z - len * .18f) < len * .02f || Mathf.Abs(z + len * .2f) < len * .012f ? Part.Accent : Part.Hull);
            m.Cap(new R(-len * .5f, r * .78f, r * .78f, r * .78f), b, Part.Nozzle, false); if (lod == 0) { m.glow = 1.4f; m.Cap(new R(-len * .5f - .004f, r * .55f, r * .55f, r * .55f), 12, Part.Glow, false); m.glow = 1; }
            int n = kind == 2 ? 6 : 4; for (int i = 0; i < n; i++) { m.m = Matrix4x4.Rotate(Quaternion.Euler(0, 0, 360f / n * i + 45)); m.Wing(new[] { new F(new Vector3(r * .8f, 0, -len * .28f), len * .17f, .06f, Vector3.up), new F(new Vector3(r + .30f, 0, -len * .37f), len * .10f, .05f, Vector3.up) }, lod == 0 ? 3 : 1, lod == 0 ? 5 : 2, Part.Accent); if (kind != 2 && lod == 0) m.Wing(new[] { new F(new Vector3(r * .8f, 0, len * .16f), len * .09f, .06f, Vector3.up), new F(new Vector3(r + .17f, 0, len * .10f), len * .04f, .05f, Vector3.up) }, 2, 4, Part.Metal); }
            m.m = Matrix4x4.identity; return m.Build($"Projectile{kind}_{lod}");
        }

        /// Dart shaped wingman.
        public static Mesh Escort(int lod)
        {
            var m = new MeshBuilder(); int a = L(lod, 64), b = L(lod, 48);
            m.Loft(new[] { new R(6.2f, .01f, .01f, .01f, 0), new R(5.0f, .20f, .16f, .12f, 0, 1.7f), new R(3.0f, .50f, .40f, .28f, .02f, 1.6f, 2.4f), new R(.6f, .86f, .52f, .40f, .02f, 1.5f, 3), new R(-2.4f, .98f, .48f, .42f, 0, 1.6f, 3), new R(-4.8f, .66f, .40f, .38f, 0, 2, 2.4f), new R(-5.6f, .46f, .40f, .40f, 0, 2, 2) }, a, b, Part.Hull, (z, t) => z > 5.4f ? Part.Dark : Mathf.Abs(Mathf.Cos(t)) > .96f && z > -4 ? Part.Accent : z < -5.0f ? Part.Metal : Part.Hull);
            m.Loft(new[] { new R(4.0f, .02f, .02f, .05f, .26f), new R(3.0f, .24f, .28f, .1f, .34f, 2.2f), new R(1.8f, .27f, .32f, .1f, .42f, 2.2f), new R(.4f, .04f, .05f, .05f, .52f) }, L(lod, 24), L(lod, 24), Part.Glass, (z, t) => Mathf.Sin(t) < .15f || Mathf.Abs(z - 2.9f) < .05f ? Part.Dark : Part.Glass);
            m.Mirror(() => { m.Wing(new[] { new F(new Vector3(.45f, 0, 2.6f), 6.0f, .035f, Vector3.up), new F(new Vector3(1.7f, -.02f, .2f), 3.9f, .034f, Vector3.up), new F(new Vector3(4.1f, -.22f, -2.6f), 1.55f, .03f, Vector3.up), new F(new Vector3(4.5f, -.30f, -3.3f), .7f, .03f, Vector3.up) }, L(lod, 26), L(lod, 24), Part.Hull, (s, c) => c < .04f ? Part.Accent : s > .84f ? Part.Accent : c > .8f && s > .2f && s < .7f ? Part.Dark : Part.Hull); var u = new Vector3(-.8f, .55f, 0); m.Wing(new[] { new F(new Vector3(.62f, .22f, -2.4f), 2.4f, .045f, u), new F(new Vector3(1.32f, 1.75f, -4.2f), .95f, .035f, u) }, L(lod, 14), L(lod, 16), Part.Hull, (s, c) => s > .75f ? Part.Accent : Part.Hull); });
            m.Loft(new[] { new R(-6.05f, .34f, .34f, .34f), new R(-5.5f, .42f, .40f, .40f) }, 6, L(lod, 32), Part.Nozzle); var ni = new[] { new R(-6.05f, .34f, .34f, .34f), new R(-5.2f, .27f, .27f, .27f) }; m.glow = .55f; m.Loft(ni, 6, L(lod, 28), Part.Glow, null, true); m.glow = 1; m.Cap(ni[1], 24, Part.Glow, false); return m.Build("Escort" + lod);
        }

        /// Night-black manta with hooked canards, a slit visor and drooping wing tips.
        public static Mesh Rival(int lod)
        {
            var m = new MeshBuilder(); int a = L(lod, 80), b = L(lod, 56);
            var hull = new[] { new R(7.7f, .01f, .01f, .01f, -.12f), new R(6.4f, .13f, .10f, .09f, -.10f, 1.5f), new R(4.4f, .36f, .32f, .20f, -.04f, 1.35f, 2.2f), new R(1.8f, .92f, .50f, .32f, 0, 1.25f, 2.6f), new R(-1.2f, 1.42f, .50f, .38f, .02f, 1.25f, 3), new R(-3.8f, 1.10f, .44f, .40f, 0, 1.5f, 2.8f), new R(-5.6f, .46f, .41f, .41f, 0, 2, 2) };
            m.Loft(hull, a, b, Part.Hull, (z, t) => { float s = Mathf.Sin(t), c = Mathf.Abs(Mathf.Cos(t)); if (z > 6.9f) return Part.Metal; if (c > .97f && z > -4.4f) return Part.Accent; if (s > .55f && s < .75f && z < -.4f && z > -3.0f) return Part.Dark; return z < -5.0f ? Part.Metal : Part.Hull; });
            m.Loft(new[] { new R(5.2f, .02f, .02f, .05f, .14f), new R(4.3f, .17f, .20f, .1f, .20f, 1.8f), new R(3.0f, .25f, .27f, .1f, .32f, 1.7f), new R(1.5f, .22f, .20f, .1f, .44f, 1.6f), new R(-.6f, .03f, .04f, .05f, .52f) }, L(lod, 40), L(lod, 28), Part.Glass, (z, t) => { float s = Mathf.Sin(t); return s < .22f || z < 1.7f ? Part.Hull : s > .86f ? Part.Stripe : Part.Glass; });
            m.Mirror(() =>
            {
                m.Wing(new[] { new F(new Vector3(.55f, -.02f, 3.9f), 7.8f, .030f, Vector3.up), new F(new Vector3(1.9f, .10f, .9f), 5.0f, .034f, Vector3.up), new F(new Vector3(3.2f, .06f, -.9f), 2.7f, .032f, new Vector3(.1f, 1, 0)), new F(new Vector3(4.2f, -.18f, -2.1f), 1.9f, .030f, new Vector3(.45f, 1, 0)), new F(new Vector3(4.6f, -.62f, -3.4f), .8f, .030f, new Vector3(.9f, .7f, 0)) }, L(lod, 34), L(lod, 26), Part.Hull, (s, c) => c < .035f ? Part.Accent : s > .80f ? Part.Accent : s > .70f && s < .725f ? Part.Stripe : c > .80f && s > .22f && s < .66f ? Part.Dark : Part.Hull);
                m.Wing(new[] { new F(new Vector3(.30f, .04f, 4.6f), 1.5f, .05f, Vector3.up), new F(new Vector3(1.15f, .20f, 4.5f), .75f, .045f, Vector3.up), new F(new Vector3(1.62f, .30f, 4.95f), .25f, .04f, Vector3.up) }, L(lod, 14), L(lod, 14), Part.Hull, (s, c) => s > .7f ? Part.Accent : Part.Hull);
                var u = new Vector3(-.82f, .57f, 0); m.Wing(new[] { new F(new Vector3(1.05f, .26f, -1.7f), 3.1f, .04f, u), new F(new Vector3(1.62f, 1.15f, -3.5f), 1.7f, .036f, u), new F(new Vector3(1.86f, 1.95f, -5.2f), .6f, .03f, u) }, L(lod, 18), L(lod, 18), Part.Hull, (s, c) => s > .78f ? Part.Accent : s > .60f && s < .64f ? Part.Stripe : Part.Hull);
                var v = new Vector3(.85f, .5f, 0); m.Wing(new[] { new F(new Vector3(.80f, -.30f, -3.0f), 2.0f, .045f, v), new F(new Vector3(1.40f, -1.25f, -4.7f), .7f, .035f, v) }, L(lod, 10), L(lod, 14), Part.Dark);
                var intake = new[] { new R(-1.4f, .26f, .20f, .20f, -.34f, 2.5f, 2.5f, .92f), new R(.6f, .36f, .22f, .26f, -.36f, 4, 4, .94f), new R(2.0f, .34f, .17f, .24f, -.30f, 5, 5, .86f) }; m.Loft(intake, L(lod, 14), L(lod, 28), Part.Hull, (z, t) => z > 1.8f ? Part.Metal : Part.Hull); m.Cap(new R(1.9f, .30f, .14f, .20f, -.30f, 5, 5, .86f), 24, Part.Intake, true);
                m.glow = .5f; m.Box(new Vector3(.62f, .30f, 1.9f), new Vector3(.018f, .02f, .62f), Part.Glow, .3f); m.glow = 1;
            });
            m.Loft(new[] { new R(-6.05f, .34f, .34f, .34f), new R(-5.5f, .43f, .41f, .41f) }, 6, L(lod, 36), Part.Nozzle); var ni = new[] { new R(-6.05f, .34f, .34f, .34f), new R(-5.2f, .27f, .27f, .27f) }; m.glow = .55f; m.Loft(ni, 6, L(lod, 30), Part.Glow, null, true); m.glow = 1; m.Cap(ni[1], 24, Part.Glow, false); return m.Build("Rival" + lod);
        }

        /// Unmanned dancer: a teardrop carried by a swept, closed ring wing.
        public static Mesh Drone(int lod)
        {
            var m = new MeshBuilder(); m.Loft(new[] { new R(3.4f, .01f, .01f, .01f), new R(2.6f, .24f, .24f, .24f), new R(1.2f, .46f, .46f, .46f), new R(-.8f, .44f, .44f, .44f), new R(-2.6f, .27f, .27f, .27f) }, L(lod, 40), L(lod, 32), Part.Hull, (z, t) => z > 2.2f && z < 2.75f ? Part.Glass : Mathf.Abs(z - .2f) < .10f ? Part.Accent : z < -2.2f ? Part.Metal : Part.Hull);
            const int N = 64; var ring = new F[N + 1]; for (int i = 0; i <= N; i++) { float a = i / (float)N * Mathf.PI * 2; var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); ring[i] = new F(o * 2.15f + Vector3.forward * (.2f - 1.1f * Mathf.Abs(Mathf.Cos(a))), 1.15f + .25f * Mathf.Abs(Mathf.Cos(a)), .075f, o); }
            m.Wing(ring, L(lod, 128), L(lod, 16), Part.Hull, (s, c) => c < .06f ? Part.Accent : c > .82f ? Part.Dark : Mathf.Abs(Mathf.Repeat(s * 4 + .5f, 1) - .5f) < .05f ? Part.Stripe : Part.Hull);
            for (int i = 0; i < 4; i++) { m.m = Matrix4x4.Rotate(Quaternion.Euler(0, 0, 45 + i * 90)); m.Wing(new[] { new F(new Vector3(.36f, 0, .9f), 1.7f, .06f, Vector3.up), new F(new Vector3(2.12f, 0, -.55f), .95f, .05f, Vector3.up) }, L(lod, 10), L(lod, 12), Part.Hull); } m.m = Matrix4x4.identity;
            m.Loft(new[] { new R(-3.05f, .22f, .22f, .22f), new R(-2.55f, .28f, .28f, .28f) }, 5, L(lod, 28), Part.Nozzle); var ni = new[] { new R(-3.05f, .22f, .22f, .22f), new R(-2.4f, .17f, .17f, .17f) }; m.glow = .55f; m.Loft(ni, 5, L(lod, 24), Part.Glow, null, true); m.glow = 1; m.Cap(ni[1], 20, Part.Glow, false); return m.Build("Drone" + lod);
        }

        /// 220 m flying carrier: a split whale-backed hull with a lit canyon between the halves and rows of launch cells.
        public static Mesh Heavy(int lod)
        {
            var m = new MeshBuilder(); int a = L(lod, 90), b = L(lod, 48); var rng = new Rng(4242);
            var hull = new[] { new R(112, .6f, .6f, .6f, -4, 2, 2, 11), new R(100, 6, 4, 4, -3, 2.4f, 2.4f, 13), new R(70, 13, 9, 8, -1, 2.8f, 3, 16), new R(20, 18, 14, 11, 0, 3.0f, 3.6f, 19), new R(-40, 19, 15, 12, 1, 3.0f, 3.8f, 20), new R(-85, 14, 12, 10, 2, 2.8f, 3, 18), new R(-108, 9, 8, 8, 2, 2.4f, 2.4f, 16) };
            m.Mirror(() =>
            {
                m.Loft(hull, a, b, Part.Hull, (z, t) => { float c = Mathf.Cos(t), s = Mathf.Sin(t); if (c < -.90f) return Part.Dark; if (Mathf.Abs(s) < .10f && c > 0) return Part.Accent; return z < -98 ? Part.Metal : s > .5f && s < .78f && z > -60 && z < 60 && c > 0 ? Part.Dark : Part.Hull; });
                for (int i = 0; i < 3; i++) { float x = 11 + i * 5.2f, y = 2 + (i == 1 ? 3.4f : -1.6f); var nz = new[] { new R(-119, 2.5f, 2.5f, 2.5f, y, 2, 2, x), new R(-106, 3.0f, 3.0f, 3.0f, y, 2, 2, x) }; m.Loft(nz, 6, 28, Part.Nozzle); var ni = new[] { new R(-119, 2.5f, 2.5f, 2.5f, y, 2, 2, x), new R(-110, 1.9f, 1.9f, 1.9f, y, 2, 2, x) }; m.glow = .7f; m.Loft(ni, 5, 24, Part.Glow, null, true); m.Cap(ni[1], 20, Part.Glow, false); m.glow = 1; }
                m.Wing(new[] { new F(new Vector3(34, 1, 18), 74, .06f, Vector3.up), new F(new Vector3(62, 4, -18), 44, .05f, Vector3.up), new F(new Vector3(88, 13, -56), 18, .045f, Vector3.up) }, L(lod, 24), L(lod, 24), Part.Hull, (s, c) => c < .05f ? Part.Metal : s > .86f ? Part.Accent : c > .7f && s > .1f ? Part.Dark : Part.Hull);
                var fu = new Vector3(-.9f, .35f, 0); m.Wing(new[] { new F(new Vector3(24, 12, -52), 42, .06f, fu), new F(new Vector3(34, 38, -86), 15, .045f, fu) }, L(lod, 12), L(lod, 16), Part.Hull, (s, c) => s > .8f ? Part.Accent : Part.Hull);
                if (lod < 2) for (int i = 0; i < 13; i++) for (int j = 0; j < 2; j++) m.Box(new Vector3(17 + j * 5.0f, 14.2f - j * 1.6f, 48 - i * 8.2f), new Vector3(1.8f, .7f, 2.9f), i % 4 == 1 ? Part.Accent : Part.Dark, .14f);
                if (lod < 2) for (int i = 0; i < 46; i++) { float z = rng.R(-92, 92); var q = MeshBuilder.Sample(hull, z); float t = rng.R(-1.2f, 1.9f); var p = MeshBuilder.OnRing(q, t); m.Box(p, new Vector3(rng.R(.5f, 1.9f), rng.R(.3f, 1.0f), rng.R(.9f, 4.6f)), rng.F() < .7f ? Part.Hull : Part.Dark, .16f); }
                m.glow = .30f; for (int i = 0; i < 18; i++) m.Box(new Vector3(1.6f, -1.5f + (i % 3) * 2.4f, 62 - i * 8.2f), new Vector3(.18f, .16f, 2.2f), Part.Glow, .3f); m.glow = 1;
            });
            m.Loft(new[] { new R(66, .5f, .5f, .5f, 3), new R(46, 5, 5, 4, 3, 2.6f, 3), new R(0, 8, 7, 6, 3, 3, 4), new R(-60, 8, 7, 6, 3, 3, 4), new R(-96, 3, 3, 3, 3) }, L(lod, 48), L(lod, 32), Part.Dark);
            m.Loft(new[] { new R(-8, 2, 2, 4, 19, 3), new R(-14, 4.5f, 4, 9, 19, 3.4f, 4), new R(-34, 5, 5, 9, 19, 3.4f, 4), new R(-46, 2, 2, 6, 18, 3) }, 18, 28, Part.Hull, (z, t) => Mathf.Sin(t) > .15f && Mathf.Sin(t) < .5f && z > -30 ? Part.Glass : Part.Hull); return m.Build("Heavy" + lod);
        }
    }
}
