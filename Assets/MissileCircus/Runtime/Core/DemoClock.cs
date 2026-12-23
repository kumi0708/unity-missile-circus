using System;

namespace MissileCircus
{
    /// Everything that depends on the demo time implements this. Evaluate must not depend on what was evaluated before.
    public interface ITimeEvaluable { void Prepare(ChapterContext context); void Evaluate(double demoTime); void Release(); }
    public readonly struct ChapterContext { public readonly int index; public readonly double start, end; public ChapterContext(int i, double a, double b) { index = i; start = a; end = b; } }

    /// The one clock of the show. Double precision seconds, independent of frame rate, camera and rendering.
    public sealed class DemoClock
    {
        public const double Duration = DemoWorld.Duration, Frame = 1 / 60.0;
        public static readonly double[] Speeds = { .03, .1, .25, .5, 1, 2 };
        public double Time { get; private set; }
        public bool Playing { get; private set; }
        public bool Loop; public int SpeedIndex { get; private set; } = 4; public bool Reverse;
        /// Signed rate of film time while playing.
        public double Rate => (Reverse ? -1 : 1) * Speeds[SpeedIndex];
        /// Incremented whenever time stops being continuous. History based effects compare it instead of guessing from the difference.
        public int Epoch { get; private set; }
        public bool AtEnd => Time >= Duration; public event Action Ended;

        public void Play() { if (!Reverse && Time >= Duration) Jump(0); else if (Reverse && Time <= 0) Jump(Duration); Playing = true; }
        public void Pause() => Playing = false;
        public void Toggle() { if (Playing) Pause(); else Play(); }
        public void SetSpeed(int index) => SpeedIndex = Math.Clamp(index, 0, Speeds.Length - 1);
        public bool SetSpeed(double value) { int best = 0; for (int i = 1; i < Speeds.Length; i++) if (Math.Abs(Speeds[i] - value) < Math.Abs(Speeds[best] - value)) best = i; SpeedIndex = best; return Math.Abs(Speeds[best] - value) < 1e-6; }

        /// Discontinuous move.
        public void Jump(double t) { Time = Clamp(t); Epoch++; }
        /// Scrubbing and stepping. Small moves stay continuous for the eye, large ones are treated as a jump.
        public void Seek(double t) { t = Clamp(t); if (Math.Abs(t - Time) > .35) Epoch++; Time = t; }
        /// Frame stepping always lands on the 1/60 s grid, so ten steps forward and ten back return to the same instant.
        public void Step(int frames) { Pause(); Time = Clamp((Math.Round(Time / Frame) + frames) * Frame); }

        public void Tick(double realSeconds)
        {
            if (!Playing || realSeconds <= 0) return;
            double t = Time + Math.Min(realSeconds, .1) * Rate;
            if (t >= Duration || t <= 0 && Reverse)
            {
                if (Loop) { t = Reverse ? t + Duration : t - Duration; Epoch++; }
                else { t = Reverse ? 0 : Duration; Playing = false; }
                Time = Clamp(t); if (!Loop) Ended?.Invoke(); return;
            }
            Time = t;
        }
        static double Clamp(double t) => double.IsNaN(t) ? 0 : Math.Clamp(t, 0, Duration);
    }
}
