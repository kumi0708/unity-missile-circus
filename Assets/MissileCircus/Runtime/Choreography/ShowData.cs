using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace MissileCircus
{
    /// Visual character of a path. Purely an animation category, see MASTER_SPEC 7.2.
    public enum TrackStyle { Direct = 0, Arc = 1, Spiral = 2, Ribbon = 3, Vapour = 4, Craft = 5, Debris = 6 }

    [StructLayout(LayoutKind.Sequential)]
    public struct TrackGPU { public float t0, t1, rate, life; public int first, count, style; public uint seed; public float width, density, glow, step; public Vector3 color; public float spread; }
    [StructLayout(LayoutKind.Sequential)]
    public struct BurstGPU { public Vector3 pos; public float t0; public Vector3 vel; public float size; public float life, heat; public int style; public uint seed; public Vector3 color; public float count; }

    /// One authored path: a compact run of samples that exists only for the seconds in which it flies.
    public sealed class Track
    {
        public int id, group, chapter; public TrackGPU gpu; public Bounds bounds;
        public bool missile, smoke, ribbon; public Color light; public float ribbonWidth, ribbonLife; public int mesh; public float scale = 1; public float rank; public string label;
        public float End => gpu.t1; public float SmokeEnd => gpu.t1 + gpu.life;
    }

    public struct LightEvent { public float time, duration, radius; public Vector3 position, color; public float attack; }
    /// Art-directed intervention in the generated cloudscape: 0 clears towers along a capsule, 1 raises a tower, 2 opens the cloud deck.
    [StructLayout(LayoutKind.Sequential)] public struct CloudStamp { public Vector2 a, b; public float radius, height, type, pad; }
    public struct Marker { public float time; public string ja, en; public float strength; }

    /// The immutable score of the show. Built once from a seed; every system reads it at any time.
    public sealed class ShowData
    {
        public readonly List<Track> tracks = new(); public readonly List<Vector4> samples = new(1 << 19); public readonly List<BurstGPU> bursts = new(); public readonly List<LightEvent> lights = new(); public readonly List<Marker> markers = new(); public readonly List<CloudStamp> stamps = new();
        public long smokeEvents; public int missileTracks; public uint seed;
    }

    /// Small deterministic generator. Every consumer derives its own stream from ids, so order of use never matters.
    public struct Rng
    {
        uint s; public Rng(uint seed) { s = Hash(seed + 0x9E3779B9u) | 1u; }
        public static uint Hash(uint x) { x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; x ^= x >> 16; return x; }
        public uint Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s; }
        public float F() => (Next() & 0xffffff) / 16777216f; public float R(float a, float b) => a + (b - a) * F(); public float S() => F() * 2 - 1;
        public Vector3 Dir() { float z = S(), a = F() * 6.2831853f, r = Mathf.Sqrt(Mathf.Max(0, 1 - z * z)); return new Vector3(r * Mathf.Cos(a), z, r * Mathf.Sin(a)); }
    }
}
