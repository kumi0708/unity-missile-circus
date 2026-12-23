using System;
using System.Text;

namespace MissileCircus.Editor
{
    /// Numbers quoted in the documents, counted from the show itself.
    public static class Facts
    {
        /// Trails per quality level, and how many fly in each window of `seconds` (used to pick a stretch that is comparable to the web version).
        public static string Trails(string seconds)
        {
            float len = string.IsNullOrEmpty(seconds) ? 44 : float.Parse(seconds, System.Globalization.CultureInfo.InvariantCulture); var d = new Score().data; var b = new StringBuilder($"all {d.missileTracks}, smoke events {d.smokeEvents}, bursts {d.bursts.Count}\n");
            foreach (var q in Quality.Presets) { int n = 0; foreach (var t in d.tracks) if (t.missile && t.rank < q.rank) n++; b.Append($"{q.level} {n}  "); }
            for (float a = 0; a + len <= 180.01f; a += 4) { b.Append($"\n{a,4:F0}-{a + len:F0}"); foreach (var q in Quality.Presets) { int n = 0; foreach (var t in d.tracks) if (t.missile && t.rank < q.rank && t.gpu.t0 < a + len && t.gpu.t1 > a) n++; b.Append($"  {q.level} {n}"); } }
            return b.ToString();
        }
    }
}
