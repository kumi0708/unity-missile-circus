using UnityEngine;

namespace MissileCircus
{
    /// Film time (music, cuts) to world time (everything that flies). Slow motion is a property of the film, not of the transport,
    /// so 0.25x playback of a slow-motion shot still behaves.
    public static class TimeWarp
    {
        const int Rate = 240, N = 181 * Rate; static readonly float[] table = Build();
        static readonly Vector4[] slow = { new(74.0f, 77.2f, .22f, .35f), new(104.4f, 107.6f, .20f, .35f) }; // start, end, speed, ramp

        public static float Speed(float t)
        {
            float s = 1; foreach (var k in new[] { new Vector4(74.0f, 77.2f, .22f, .35f), new Vector4(104.4f, 107.6f, .20f, .35f) }) { float w = Mathf.Clamp01((t - k.x) / k.w) * Mathf.Clamp01((k.y - t) / k.w); w = w * w * (3 - 2 * w); s = Mathf.Lerp(s, k.z, w); } return s;
        }
        static float[] Build() { var a = new float[N + 1]; double x = 0; for (int i = 0; i <= N; i++) { a[i] = (float)x; x += Speed((i + .5f) / Rate) / Rate; } return a; }
        public static float ToWorld(float film) { float x = Mathf.Clamp(film, 0, 180.99f) * Rate; int i = (int)x; return Mathf.Lerp(table[i], table[Mathf.Min(i + 1, N)], x - i); }
        public static float ToFilm(float world) { int lo = 0, hi = N; while (hi - lo > 1) { int m = (lo + hi) >> 1; if (table[m] <= world) lo = m; else hi = m; } float d = table[hi] - table[lo]; return (lo + (d > 1e-9f ? Mathf.Clamp01((world - table[lo]) / d) : 0)) / Rate; }
    }
}
