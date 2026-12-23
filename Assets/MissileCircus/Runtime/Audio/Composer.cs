using System;
using System.Collections.Generic;
using UnityEngine;

namespace MissileCircus
{
    /// The 72 bars of music as data: 96 BPM, 4/4, D minor to D major, one bar is 2.5 seconds, every chapter starts on a bar line.
    public sealed class Composer
    {
        public const float Bpm = 96, Beat = 60 / Bpm, Bar = Beat * 4; public readonly List<Note> notes = new(8192); uint seed = 1;
        static readonly string[] Harmony = ("Dm9 Dm9 Bbmaj9 Bbmaj9 Gm9 Gm9 Asus4 A | Dm Dm F C Bb Bb Gm A Dm F Gm7 A | Dm Dm Eb/D Eb/D Gm Gm/F Ebmaj7 Bb/D A7 D Gmaj7 A | D A/C# Bm7 Gmaj7 D/F# Gmaj7 Em9 A Bm F#m7 Gadd9 A | "
            + "Bm G D A Bm G D/F# A G A Bm A/C# D G/D Bm A | Gmaj9 Gmaj9 A6 F#m7 Bm9 Bm9 Gmaj9 D/F# Em9 Asus4 | Dadd9 Dadd9").Replace("| ", "").Split(' ');
        struct Chord { public int bass; public int[] pcs; }
        readonly Chord[] ch = new Chord[72]; static float Hz(float m) => 440 * Mathf.Pow(2, (m - 69) / 12);

        static Chord Parse(string s)
        {
            int slash = s.IndexOf('/'); string b = slash > 0 ? s.Substring(slash + 1) : null; if (slash > 0) s = s.Substring(0, slash); int i = 0; int Root(string q, ref int k) { int r = "C D EF G A B".IndexOf(q[k++]); if (k < q.Length && q[k] == '#') { r++; k++; } else if (k < q.Length && q[k] == 'b') { r--; k++; } return (r + 12) % 12; }
            int root = Root(s, ref i); var iv = s.Substring(i) switch { "" => new[] { 0, 4, 7 }, "m" => new[] { 0, 3, 7 }, "m7" => new[] { 0, 3, 7, 10 }, "m9" => new[] { 0, 3, 7, 10, 14 }, "maj7" => new[] { 0, 4, 7, 11 }, "maj9" => new[] { 0, 4, 7, 11, 14 }, "7" => new[] { 0, 4, 7, 10 }, "6" => new[] { 0, 4, 7, 9 }, "sus4" => new[] { 0, 5, 7 }, "add9" => new[] { 0, 4, 7, 14 }, var x => throw new ArgumentException(x) };
            int k2 = 0; return new Chord { bass = b != null ? Root(b, ref k2) : root, pcs = Array.ConvertAll(iv, x => (root + x) % 12) };
        }
        /// Chord tone k above a floor, so voicings stay close from bar to bar.
        int Tone(int bar, int k, int floor) { var p = ch[bar].pcs; int n = p.Length; var s = new int[n]; for (int i = 0; i < n; i++) s[i] = floor + (p[i] - floor % 12 + 12) % 12; Array.Sort(s); return s[k % n] + 12 * (k / n); }
        int BassAt(int bar, int floor) => floor + (ch[bar].bass - floor % 12 + 12) % 12;

        void N(Inst i, float bar, float beat, float beats, float midi, float vel, float pan = 0, float a = 0, float b = 0, int bus = 1) => notes.Add(new Note { inst = i, t = Mathf.Max(0, bar * Bar + beat * Beat), dur = beats * Beat, freq = Hz(midi), vel = vel, pan = pan, a = a, b = b, bus = bus, seed = seed++ * 7919 });
        void H(Inst i, float t, float dur, float freq, float vel, float a = 0, float b = 0, float pan = 0, int bus = 2) => notes.Add(new Note { inst = i, t = Mathf.Max(0, t), dur = dur, freq = freq, vel = vel, pan = pan, a = a, b = b, bus = bus, seed = seed++ * 7919 });
        void Melody(Inst i, float bar, float shift, string line, float vel, float pan, float a, float b = 0, float legato = .95f, float stretch = 1)
        {
            float x = 0; foreach (var tok in line.Split(' ')) { var q = tok.Split(':'); float d = float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture) * stretch; if (q[0] != "r") { int o = q[0][^1] - '0'; int pc = "C D EF G A B".IndexOf(q[0][0]) + (q[0].Contains("#") ? 1 : q[0].Contains("b") ? -1 : 0); N(i, bar, x, d * legato, 12 * (o + 1) + pc + shift, vel * (x % 4 < .01f ? 1 : .88f), pan, a, b); } x += d; }
        }
        void Pads(int from, int to, float vel, float cut, float attack, int floor = 50, int voices = 4) { for (int b = from; b < to; b++) { if (b > from && Harmony[b] == Harmony[b - 1]) continue; int e = b + 1; while (e < to && Harmony[e] == Harmony[b]) e++; for (int k = 0; k < voices; k++) N(Inst.Pad, b, 0, (e - b) * 4 - .2f, Tone(b, k, floor), vel, (k - 1.5f) * .3f, attack, cut); } }
        void Choir(int from, int to, float vel, float vowel, float attack, int floor = 57, int voices = 3) { for (int b = from; b < to; b++) for (int k = 0; k < voices; k++) N(Inst.Choir, b, 0, 3.9f, Tone(b, k, floor), vel, (k - 1) * .45f, attack, vowel); }
        void Drums(int bar, string pat, Inst inst, float midi, float vel, float pan, float a, float spread = 0) { for (int i = 0; i < 16; i++) { char c = pat[i % pat.Length]; if (c == '.') continue; float v = c == 'X' ? 1 : c == 'x' ? .68f : .38f; N(inst, bar, i * .25f, .2f, midi + (c == 'X' ? 0 : spread), vel * v, pan * ((i & 1) == 0 ? 1 : -1), a, 0, 0); } }
        void Ostinato(int from, int to, float vel, float bright, int floor, int[] figure, Inst inst = Inst.Strings, float pan = .35f, float beats = .25f)
        { for (int b = from; b < to; b++) for (int i = 0; i * beats < 4 - 1e-3f; i++) { int k = figure[i % figure.Length]; if (k < 0) continue; float ac = i % (int)(1 / beats) == 0 ? 1 : .72f; N(inst, b, i * beats, beats * .8f, Tone(b, k, floor), vel * ac, pan * ((i & 1) == 0 ? 1 : -1), bright, .4f); } }
        void BassLine(int from, int to, float vel, float bright, string pat, int floor = 31) { for (int b = from; b < to; b++) for (int i = 0; i < 16; i++) { char c = pat[i % pat.Length]; if (c == '.') continue; N(Inst.Bass, b, i * .25f, c == 'L' ? .9f : .22f, BassAt(b, floor) + (c == 'o' ? 12 : 0), vel * (i % 4 == 0 ? 1 : .8f), 0, bright, 0, 0); } }

        public Composer Write(Score score)
        {
            for (int i = 0; i < 72; i++) ch[i] = Parse(Harmony[i]);
            const string theme = "D4:1.5 E4:.5 F4:1 A4:1 D5:3 C5:.5 Bb4:.5 A4:2 C5:1 F5:1 E5:3 C5:1 D5:1.5 C5:.5 Bb4:1 F5:1 D5:2 F5:1 G5:1 G5:1.5 F5:.5 D5:1 Bb4:1 C#5:2 E5:2";
            const string major = "D4:1.5 E4:.5 F#4:1 A4:1 C#5:3 B4:.5 A4:.5 D5:2 F#5:1 E5:1 D5:3 B4:1 A4:1.5 B4:.5 D5:1 F#5:1 G5:2 F#5:1 D5:1 E5:1.5 D5:.5 B4:1 G4:1 A4:2 C#5:2";

            // ---- Prelude: air, a drone, a felt piano remembering the theme before it has been heard
            Pads(0, 8, .55f, 900, 2.2f); for (int b = 0; b < 8; b += 2) N(Inst.Sub, b, 0, 7.8f, BassAt(b, 26), .5f, 0, 1.4f); N(Inst.Pad, 0, 0, 15.5f, 74, .12f, .5f, 4, 2600);
            Melody(Inst.Piano, 1, 0, "D5:1.5 E5:.5 F5:2 r:4 D5:1 A4:1 C5:1 Bb4:1 r:4 G4:1 Bb4:1 D5:1.5 F5:.5", .62f, -.1f, .55f, 0, 1.6f); Melody(Inst.Piano, 6, 0, "E5:2 D5:2 C#5:4", .6f, .1f, .5f, 0, 1.6f);
            for (int b = 0; b < 8; b++) { N(Inst.Piano, b, 0, 4, BassAt(b, 38), .34f, -.25f, .3f); if (b > 2) for (int i = 0; i < 8; i++) N(Inst.Glass, b, i * .5f + .25f, .4f, Tone(b, (i * 3) % 7, 74), .07f + .012f * b, (i & 1) * 1.2f - .6f, 4.5f); }
            Choir(4, 8, .16f, .05f, 1.4f, 62, 2); Ostinato(6, 8, .16f, 900, 50, new[] { 0, 1, 2, 1 }); Drums(7, "x...x...x.x.xxXX", Inst.Taiko, 33, .45f, .2f, .5f); H(Inst.Riser, 7 * Bar, Bar, 73, .34f, 4, .5f, 0, 1);

            // ---- Swarm: engine room. Sixteenths, taiko, the theme in the brass
            Pads(8, 20, .34f, 1500, .25f); BassLine(8, 14, .62f, 900, "O..o..O.O..o..Oo"); BassLine(15, 20, .68f, 1300, "O.oO.oO.O.oO.oOo"); Ostinato(8, 14, .36f, 3000, 57, new[] { 0, 1, 2, 1, 3, 1, 2, 1 }); Ostinato(15, 20, .42f, 4200, 57, new[] { 0, 2, 1, 2, 3, 2, 4, 2 }); Ostinato(10, 14, .20f, 3600, 69, new[] { 2, 1, 0, 1 }, Inst.Strings, -.5f); Ostinato(15, 20, .24f, 4600, 69, new[] { 3, 2, 1, 2 }, Inst.Strings, -.5f);
            for (int b = 8; b < 20; b++) { if (b == 14) continue; bool full = b >= 10; Drums(b, full ? "X..x..X.x.X..xx." : "X.....x...X.....", Inst.Taiko, 31, full ? .85f : .75f, .12f, .15f, 7); Drums(b, "..o.o..oo.o.o.oo", Inst.Taiko, 45, .32f, .6f, .8f, 3); if (full) { Drums(b, "x.o.x.o.x.o.x.oo", Inst.Hat, 80, .34f, .45f, 0); Drums(b, "....X.......X..o", Inst.Snare, 54, .42f, .1f, 15); } if (b % 4 == 3) Drums(b, "............xxXX", Inst.Taiko, 38, .7f, .5f, .4f, 4); }
            Melody(Inst.Brass, 9, -12, theme.Substring(0, theme.IndexOf(" D5:1.5 C5")), .50f, -.15f, 2600); Melody(Inst.Brass, 9, 0, theme.Substring(0, theme.IndexOf(" D5:1.5 C5")), .22f, .25f, 3200); // answered after the breath
            for (int k = 0; k < 3; k++) N(Inst.Choir, 14, 0, 3.8f, Tone(14, k, 57), .30f, (k - 1) * .5f, .3f, .1f); N(Inst.Piano, 14, 0, 3, 81, .5f, 0, .6f); N(Inst.Piano, 14, 1.5f, 3, 77, .42f, .2f, .6f); N(Inst.Heart, 14, 0, .5f, 33, .55f, 0, 0, 0, 0); N(Inst.Heart, 14, 2, .5f, 33, .5f, 0, 0, 0, 0); H(Inst.Swell, 14.4f * Bar, .6f * Bar, 0, .42f, 2.4f, 0, 0, 1);
            Melody(Inst.Brass, 15, 0, "A4:1 C#5:1 E5:2 F5:1.5 E5:.5 D5:1 A4:1 C5:2 F5:1 A5:1 G5:1.5 F5:.5 D5:1 G5:1 A5:2 C#5:1 E5:1", .46f, .1f, 3600); Melody(Inst.Brass, 15, -12, "A4:1 C#5:1 E5:2 F5:1.5 E5:.5 D5:1 A4:1 C5:2 F5:1 A5:1 G5:1.5 F5:.5 D5:1 G5:1 A5:2 C#5:1 E5:1", .42f, -.2f, 2600);

            // ---- Breakthrough: half time, low metal, the floor keeps falling away
            Pads(20, 28, .40f, 620, .3f, 45); BassLine(20, 28, .85f, 1700, "L...o.L...o.O.oo", 26); for (int b = 20; b < 28; b++)
            {
                Drums(b, "X......x..X....x", Inst.Taiko, 28, 1.0f, 0, 0, 5); Drums(b, "........X.....oo", Inst.Snare, 50, .72f, .05f, 9); Drums(b, b < 24 ? "o.x.o.x.o.x.o.x." : "x.oox.oox.oox.oo", Inst.Hat, 80, .36f, .5f, 30); N(Inst.Brass, b, 0, 1.4f, BassAt(b, 38), .52f, -.3f, 1500); N(Inst.Brass, b, 0, 1.4f, BassAt(b, 45), .40f, .3f, 1500); if (b % 2 == 1) { N(Inst.Brass, b, 2.5f, .4f, Tone(b, 1, 50), .5f, -.2f, 2200); N(Inst.Brass, b, 3, .9f, Tone(b, 2, 50), .5f, .2f, 2200); }
                N(Inst.Crash, b, 0, .5f, 60, b % 4 == 0 ? .7f : .25f, b % 2 == 0 ? -.4f : .4f, 1.3f, 0, 0);
            }
            Ostinato(22, 28, .30f, 2600, 50, new[] { 0, 0, 1, 0, 2, 0, 1, 0 }); Ostinato(24, 28, .26f, 4200, 62, new[] { 0, 1, 2, 3, 2, 1 }, Inst.Strings, -.5f); Melody(Inst.Strings, 24, 0, "G5:4 F5:4 Eb5:2 D5:2 F5:4", .34f, .1f, 2600); Choir(24, 28, .34f, .3f, .5f, 50);
            for (int i = 0; i < 16; i++) N(Inst.Snare, 28, i * .25f, .1f, 52, .16f + .035f * i, 0, 22, 0, 0); for (int k = 0; k < 3; k++) N(Inst.Pad, 28, 0, 3.9f, Tone(28, k, 57), .3f, k - 1, 1.2f, 2600); H(Inst.Riser, 27 * Bar, 2 * Bar + .08f, 55, .62f, 8, 1, 0, 1); H(Inst.Swell, 28 * Bar, Bar + .08f, 0, .6f, 1.6f, 0, 0, 1);
            for (int k = 0; k < 5; k++) { N(Inst.Brass, 29, .1f, 3.6f, Tone(29, k, 50), .42f, (k - 2) * .3f, 4200); N(Inst.Strings, 29, .1f, 3.7f, Tone(29, k, 62), .40f, (2 - k) * .3f, 4200); } Pads(29, 32, .5f, 2600, .05f, 50, 5); Choir(29, 32, .55f, 1, .08f, 62, 4); N(Inst.Sub, 29, 0, 7.5f, 26, .8f, 0, .02f); N(Inst.Sub, 31, 0, 3.8f, 33, .5f, 0, .1f);
            for (int i = 0; i < 16; i++) N(Inst.Glass, 30, i * .25f, .5f, Tone(30, (i * 2) % 9, 74), .16f, (i & 1) * 1.4f - .7f, 2.4f); Melody(Inst.Choir, 29, 0, "A5:4 B5:2 D6:2 C#6:4", .30f, 0, .4f, 1); Drums(31, "........x.x.xxXX", Inst.Taiko, 36, .6f, .3f, .4f, 4);

            // ---- Counterpoint: lighter, transparent. The theme against itself, one bar apart
            Pads(32, 44, .30f, 1700, .6f); Ostinato(32, 42, .40f, .55f, 62, new[] { 0, 2, 4, 1, 3, 5, 2, 4 }, Inst.Pluck, .6f, .5f); Ostinato(34, 42, .20f, .7f, 74, new[] { 4, 2, 0, 3, 1, 2, 5, 3 }, Inst.Pluck, -.7f, .25f); BassLine(33, 42, .46f, 700, "O.....o...O...o.");
            Melody(Inst.Strings, 32, 12, major, .30f, -.4f, 3400); Melody(Inst.Glass, 33, 12, major.Substring(0, major.LastIndexOf(" A4:2")), .28f, .5f, 1.4f); Melody(Inst.Piano, 34, 0, "F#4:2 E4:2 D4:2 B3:2 A3:3 D4:1 B3:4 G3:2 B3:2 C#4:4", .42f, 0, .6f, 0, 1.2f);
            for (int b = 32; b < 42; b++) { Drums(b, "o.oxo.oxo.oxo.ox", Inst.Hat, 80, .22f, .55f, 60); if (b >= 34) Drums(b, "X.....x...x.....", Inst.Taiko, 36, .48f, .1f, .5f, 5); if (b >= 36) Drums(b, "....x..o....x.o.", Inst.Snare, 58, .24f, .2f, 24); if (b >= 38) Drums(b, "..x..x..x..x.xxx", Inst.Taiko, 50, .24f, .7f, 1, 3); }
            Choir(38, 42, .22f, .7f, .8f, 66, 2); H(Inst.Riser, 40.8f * Bar, 1.6f * Bar - .4f, 73, .40f, 4, .6f, 0, 1); for (int k = 0; k < 4; k++) N(Inst.Choir, 42, 0, 4, Tone(42, k, 62), .34f, (k - 1.5f) * .4f, 1.2f, .85f); for (int i = 0; i < 8; i++) N(Inst.Heart, 42, i * .5f, .4f, 30, .30f + .03f * i, 0, 0, 0, 0); Drums(43, "X.x.X.x.X.xxXXXX", Inst.Taiko, 34, .8f, .2f, .3f, 3); for (int i = 0; i < 16; i++) N(Inst.Snare, 43, i * .25f, .1f, 54, .10f + .03f * i, 0, 24, 0, 0);

            // ---- Ascension: one long crescendo on a rising line
            for (int b = 44; b < 60; b++)
            {
                float g = Mathf.Clamp01((b - 44) / 11f); for (int k = 0; k < 4; k++) N(Inst.Pad, b, 0, 3.9f, Tone(b, k, 50), .30f + .14f * g, (k - 1.5f) * .35f, .35f, Mathf.Lerp(900, 4200, g)); N(Inst.Sub, b, 0, 3.8f, BassAt(b, 26), .5f, 0, .06f); for (int i = 0; i < 4; i++) N(Inst.Taiko, b, i, .2f, 29, .55f + .3f * g, 0, .25f, 0, 0);
                if (b >= 46) Drums(b, "..x...x...x...x.", Inst.Hat, 80, .30f + .2f * g, .3f, 26); if (b >= 48) { Drums(b, "o.o.x.o.o.o.x.oo", Inst.Taiko, 46, .3f + .2f * g, .6f, .9f, 4); Drums(b, "....X.......X...", Inst.Snare, 53, .3f + .3f * g, 0, 12); } if (b >= 52) Drums(b, "xoxoxoxoxoxoxoxo", Inst.Hat, 84, .22f + .1f * g, .6f, 70);
            }
            Ostinato(44, 60, .22f, 2200, 57, new[] { 0, 1, 2, 3, 4, 3, 2, 1 }); Ostinato(48, 60, .26f, 3800, 69, new[] { 0, 2, 1, 3, 2, 4, 3, 5 }, Inst.Strings, -.6f); BassLine(48, 60, .55f, 1300, "O.O.O.O.O.O.O.O.");
            Melody(Inst.Brass, 44, 0, "D4:3 E4:1 G4:3 B4:1 A4:3 F#4:1 E4:4", .34f, -.2f, 1800); Melody(Inst.Brass, 48, 0, "F#4:3 A4:1 B4:3 D5:1 D5:2 A4:2 C#5:4", .42f, .2f, 2600); Melody(Inst.Brass, 52, 0, "D5:3 B4:1 E5:3 C#5:1 F#5:3 D5:1 E5:2 G5:2", .48f, -.1f, 3400); Melody(Inst.Brass, 52, -12, "D5:3 B4:1 E5:3 C#5:1 F#5:3 D5:1 E5:2 G5:2", .40f, .3f, 2600); Choir(52, 56, .42f, .9f, .4f, 62, 3);
            for (int i = 0; i < 16; i++) N(Inst.Snare, 55, i * .25f, .1f, 54, .15f + .04f * i, 0, 24, 0, 0); H(Inst.Riser, 53.5f * Bar, 2.5f * Bar + .55f, 55, .55f, 8, 1, 0, 1); H(Inst.Swell, 55 * Bar, Bar + .55f, 0, .6f, 1.4f, 0, 0, 1);
            Melody(Inst.Brass, 56, 0, "A5:3 F#5:1 G5:3 B5:1 F#5:3 D5:1 E5:4", .50f, 0, 5200); Melody(Inst.Brass, 56, -12, "A5:3 F#5:1 G5:3 B5:1 F#5:3 D5:1 E5:4", .46f, -.3f, 3600); Melody(Inst.Choir, 56, 12, "A4:4 B4:4 D5:4 C#5:4", .40f, 0, .2f, 1); Choir(56, 60, .50f, 1, .15f, 57, 4); for (int b = 56; b < 60; b++) { N(Inst.Crash, b, 0, 1, 60, .6f, (b & 1) * .8f - .4f, .9f, 0, 0); N(Inst.Crash, b, 2, 1, 60, .3f, (b & 1) * -.8f + .4f, 1.6f, 0, 0); }

            // ---- Infinity: weightless. Glass, voices, slow air
            Pads(60, 70, .42f, 2100, 1.4f, 55, 5); Choir(60, 70, .30f, .55f, 1.1f, 62, 4); for (int b = 60; b < 70; b++) { N(Inst.Sub, b, 0, 3.7f, BassAt(b, 26), .42f, 0, .5f); N(Inst.Heart, b, 0, .4f, 31, .34f, 0, 0, 0, 0); N(Inst.Heart, b, .5f, .4f, 31, .22f, 0, 0, 0, 0); for (int i = 0; i < 16; i++) { int k = (i * 5 + b * 3) % 11; N(Inst.Glass, b, i * .25f, .4f, Tone(b, k, 69), .10f + .05f * ((i * 7 + b) % 5 == 0 ? 1 : 0), Mathf.Sin(i * 1.9f + b) * .85f, 2.6f); } }
            Melody(Inst.Piano, 61, 0, "F#5:3 D5:1 E5:3 C#5:1 A4:4 B4:2 D5:2 F#5:4 A5:2 G5:2 F#5:4 D5:4", .56f, -.1f, .7f, 0, 1.5f); Melody(Inst.Strings, 64, 0, "D5:4 F#5:4 B5:4 A5:4 G5:4 E5:4", .22f, .3f, 1500); H(Inst.Swell, 68.5f * Bar, 1.5f * Bar, 0, .40f, 1.1f, 0, 0, 1);

            // ---- Epilogue: the first two notes again
            for (int k = 0; k < 5; k++) N(Inst.Pad, 70, 0, 4.2f, Tone(70, k, 50), .30f, (k - 2) * .35f, .4f, 1300); N(Inst.Sub, 70, 0, 4, 26, .5f, 0, .2f); Melody(Inst.Piano, 70, 0, "D5:1.5 E5:.5 F#5:2 A5:4", .62f, 0, .5f, 0, 2.5f); N(Inst.Piano, 70, 0, 8, 38, .5f, -.2f, .4f); N(Inst.Piano, 71, 0, 4, 50, .35f, .2f, .4f);

            Designed(score); notes.Sort((a, b) => a.t != b.t ? a.t.CompareTo(b.t) : a.seed.CompareTo(b.seed)); return this;
        }

        /// Hits, sweeps and passes that belong to the edit. Their times come from the same score as the pictures.
        void Designed(Score s)
        {
            void Boom(float t, float v, float f = 38, float a = 1) { H(Inst.Boom, t, .4f, f, v, a); } void Pass(float t, float dur, float v, float f, float dir, float at = .5f) => H(Inst.Whoosh, t - dur * at, dur, f, v, at, dir);
            Pass(4.5f, 3.2f, .8f, 900, 1); Pass(6.5f, 1.6f, .25f, 700, -1); H(Inst.Riser, 10.9f, 1.7f, 65, .28f, 3, .4f); Boom(12.6f, .65f, 44, .9f); Pass(12.9f, 2.6f, .5f, 1200, -1, .25f); Boom(16.6f, .4f, 30, .5f);
            for (int i = 0; i < 26; i++) { float t = 20.7f + i * .105f + (i % 3) * .021f; H(Inst.Whoosh, t, .9f, 1500 + i % 5 * 260, .30f, .12f, (i & 1) == 0 ? .8f : -.8f); } Boom(20.7f, .9f, 36); Boom(21.95f, .6f, 40); Boom(25, .5f, 42, .6f);
            Pass(30.5f, 2, .7f, 1000, 1); H(Inst.Swell, 33.4f, 1.6f, 0, .4f, 2); Pass(37.7f, 1.6f, .6f, 1400, -1); Pass(41.2f, 1.2f, .6f, 1100, 1); for (int i = 0; i < 7; i++) Boom(44.4f + i * .38f, .55f + .05f * (i % 3), 40 - i, .8f + .1f * i);
            H(Inst.Riser, 49.4f, 1.85f, 49, .5f, 4, .6f); Boom(51.25f, 1, 32); foreach (var b in s.data.bursts) { float t = TimeWarp.ToFilm(b.t0); if (b.style == 0 && t > 52 && t < 72 && b.size > 40) Boom(t, Mathf.Clamp(b.size / 190, .15f, .55f), 44, .9f); }
            Pass(58.9f, 1.4f, .8f, 1000, 1); Pass(63, 1.8f, .7f, 800, -1); Boom(72.6f, 1.15f, 30, 1.3f); H(Inst.Crash, 72.6f, 1, 60, .9f, .55f); Slow(74.0f, 77.2f);
            Pass(80, 2.4f, .4f, 700, 1); Pass(86, 2, .4f, 900, -1); for (int i = 0; i < 8; i++) Pass(92 + i * .42f, .5f, .32f, 1300, (i & 1) == 0 ? 1 : -1); Pass(99, 3, .4f, 600, 1); Slow(104.4f, 107.6f); Boom(106, 1.0f, 34, .8f); Pass(106, 1.8f, .8f, 1500, 1); Pass(106.05f, 1.8f, .6f, 1100, -1);
            Boom(110, .8f, 36); Pass(110.2f, 3, .6f, 900, 1, .2f); H(Inst.Riser, 128, 4, 65, .3f, 4, .4f); Boom(140.6f, 1.25f, 28, 1.4f); H(Inst.Crash, 140.6f, 1, 60, 1, .45f); Pass(150, 5, .5f, 500, 1); Pass(157, 3.4f, .35f, 650, -1); Pass(163, 3.4f, .35f, 650, 1); Pass(168, 3.4f, .35f, 700, -1); H(Inst.Swell, 172.4f, 2.6f, 0, .35f, 1.5f); Boom(175, .45f, 30, .3f);
        }
        /// The two slow motion passages sink and rise with the picture.
        void Slow(float a, float b) { H(Inst.Whoosh, a - .15f, 1.4f, 420, .9f, .18f, 0); H(Inst.Boom, a, .3f, 27, .55f, .4f); H(Inst.Riser, b - 1.1f, 1.1f, 55, .45f, 6, .6f); }
    }
}
