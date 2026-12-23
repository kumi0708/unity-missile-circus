using UnityEngine;

namespace MissileCircus
{
    public enum QualityLevel { Low, Medium, High, Ultra }

    /// MASTER_SPEC 18. Event times, curve shapes and crafts are identical at every level; only secondary density and resolutions change.
    public sealed class Quality
    {
        public QualityLevel level; public string ja, en; public float rank; public int missiles, drawnPuffs, livePuffs, shadow, cloudSteps, forms; public float smokeScale, cloudScale, puffLod; public int bloom;
        public static readonly Quality[] Presets =
        {
            new() { level = QualityLevel.Low, ja = "低", en = "Low", rank = .25f, missiles = 200, drawnPuffs = 20000, livePuffs = 40000, smokeScale = .40f, cloudScale = .35f, puffLod = .42f, shadow = 1024, cloudSteps = 48, forms = 220, bloom = 0 },
            new() { level = QualityLevel.Medium, ja = "中", en = "Medium", rank = .5f, missiles = 400, drawnPuffs = 60000, livePuffs = 120000, smokeScale = .50f, cloudScale = .45f, puffLod = .62f, shadow = 1024, cloudSteps = 64, forms = 420, bloom = 1 },
            new() { level = QualityLevel.High, ja = "高", en = "High", rank = 1f, missiles = 800, drawnPuffs = 150000, livePuffs = 300000, smokeScale = .65f, cloudScale = .60f, puffLod = 1f, shadow = 2048, cloudSteps = 96, forms = 700, bloom = 1 },
            new() { level = QualityLevel.Ultra, ja = "最高", en = "Ultra", rank = 1.85f, missiles = 1500, drawnPuffs = 300000, livePuffs = 600000, smokeScale = .85f, cloudScale = .80f, puffLod = 1.5f, shadow = 4096, cloudSteps = 128, forms = 1100, bloom = 2 },
        };
        public static bool TryParse(string s, out QualityLevel q) => System.Enum.TryParse(s, true, out q) && System.Enum.IsDefined(typeof(QualityLevel), q);
    }

    /// Optional controller for the internal resolution of clouds and smoke. It never changes the content of the show and is off in benchmarks.
    public sealed class AutoResolution
    {
        public float Scale { get; private set; } = 1; float acc; int frames;
        public void Reset() { Scale = 1; acc = 0; frames = 0; }
        public bool Update(float frameSeconds, float targetFps)
        {
            acc += frameSeconds; if (++frames < 45) return false; float fps = frames / acc; acc = 0; frames = 0; float s = Scale;
            if (fps < targetFps * .94f) s = Mathf.Max(.55f, s - .08f); else if (fps > targetFps * 1.18f) s = Mathf.Min(1, s + .04f);
            if (Mathf.Abs(s - Scale) < .01f) return false; Scale = s; return true;
        }
    }
}
