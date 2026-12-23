using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using UnityEngine;

namespace MissileCircus
{
    /// Synthesises the score at start-up and mixes it live on the audio thread. The read position is derived from the demo clock, so seeking,
    /// slow motion and reverse play behave like a tape on the same spindle as the film.
    public sealed unsafe class AudioDirector : MonoBehaviour
    {
        public const int Rate = SynthJob.Rate; const int Frames = (int)(DemoClock.Duration * Rate), MaxVoices = 28;
        struct Cmd { public int id, clip; public float left, right, pitch, cut, start; public bool loop, realtime; }
        struct Voice { public int id, clip; public double pos; public float left, right, lp; public bool loop, realtime, used; }
        sealed class Mix { public readonly Cmd[] voices = new Cmd[MaxVoices]; public int count; public double film, rate, fx, stamp; public int epoch; public float music, hits, effects, ambience, ui; public bool playing; }

        public bool Ready { get; private set; } public float Progress => Ready ? 1 : started == 0 ? 0 : Mathf.Clamp01((float)((Stopwatch.GetTimestamp() - started) / (double)Stopwatch.Frequency / 9)); public double GenerationSeconds { get; private set; } public float MusicPeak { get; private set; } public float MusicRms { get; private set; } public int NoteCount { get; private set; }
        public float SyncErrorMs => syncErr; public float SyncErrorMaxMs => syncMax; public int VoicesActive { get; private set; } public long Underruns; public float OutputPeak { get; private set; } public bool Muted; public bool SuspendOutput;
        public double OutputLatency { get; private set; } public int OutputRate { get; private set; }
        long started; NativeArray<Note> notes; NativeArray<float> kicks, m0, m1; float* bufs; NativeArray<short> music, hits; NativeArray<float> bank; NativeArray<int> off, len; JobHandle handle; bool running; Mix front = new(), back = new(); readonly Voice[] state = new Voice[MaxVoices]; short* pMusic, pHits; float* pBank; int* pOff, pLen;
        double pos; int epoch = -1; float fade = 1, gMusic, gHits, gFx, gAmb, lpL, lpR; double oldPos; float cross; volatile float syncErr, syncMax, peak; double wind; volatile int uiClip = -1; double uiPos; int uiPlaying = -1; double srcRate = Rate; volatile bool live; readonly object gate = new();
        struct Cand { public int id, clip; public Vector3 pos, vel; public float gain, reference, start; public bool loop; } readonly List<Cand> cands = new(256); readonly float[] score = new float[256];

        public void Begin(Score show)
        {
            started = Stopwatch.GetTimestamp(); var cfg = AudioSettings.GetConfiguration(); cfg.sampleRate = Rate; cfg.speakerMode = AudioSpeakerMode.Stereo; cfg.dspBufferSize = 512; AudioSettings.Reset(cfg); OutputRate = AudioSettings.outputSampleRate; AudioSettings.GetDSPBufferSize(out int bl, out int bn); OutputLatency = (double)bl * Math.Max(1, bn - 1) / Math.Max(1, OutputRate); srcRate = (double)Rate / Math.Max(1, OutputRate);
            var c = new Composer().Write(show); NoteCount = c.notes.Count; notes = new NativeArray<Note>(c.notes.ToArray(), Allocator.Persistent); var ks = new List<float>(); foreach (var n in c.notes) if (n.inst == Inst.Taiko && n.freq < 60 && n.vel > .5f) ks.Add(n.t); kicks = new NativeArray<float>(ks.ToArray(), Allocator.Persistent);
            long bytes = (long)Frames * 2 * 4; bufs = (float*)UnsafeUtility.Malloc(bytes * 3, 64, Allocator.Persistent); UnsafeUtility.MemClear(bufs, bytes * 3); music = new NativeArray<short>(Frames * 2, Allocator.Persistent, NativeArrayOptions.UninitializedMemory); hits = new NativeArray<short>(Frames * 2, Allocator.Persistent, NativeArrayOptions.UninitializedMemory); m0 = new NativeArray<float>(2, Allocator.Persistent); m1 = new NativeArray<float>(2, Allocator.Persistent); var none = new NativeArray<float>(0, Allocator.Persistent); emptyKicks = none;
            float* dry = bufs, wet = bufs + Frames * 2L, hit = bufs + Frames * 4L; const int chunk = Rate * 5 / 4; var a = new SynthJob { notes = notes, dry = dry, wet = wet, hits = hit, chunk = chunk, frames = Frames }.Schedule((Frames + chunk - 1) / chunk, 1);
            var b = new MixJob { dry = dry, wet = wet, kicks = kicks, output = music, frames = Frames, reverb = .42f, echo = .20f, drive = .92f, duck = .32f, meters = m0 }.Schedule(a); var z = new ClearJob { p = wet, n = Frames * 2L }.Schedule(b); var d = new MixJob { dry = wet, wet = hit, kicks = none, output = hits, frames = Frames, reverb = .5f, echo = .10f, drive = .95f, duck = 0, meters = m1 }.Schedule(z);
            int N = (int)Sound.Count, total = 0; off = new NativeArray<int>(N, Allocator.Persistent); len = new NativeArray<int>(N, Allocator.Persistent); for (int i = 0; i < N; i++) { off[i] = total; len[i] = (int)(SoundJob.Seconds((Sound)i) * Rate); total += len[i]; } bank = new NativeArray<float>(total, Allocator.Persistent); var e = new SoundJob { data = (float*)bank.GetUnsafePtr(), offset = off, length = len }.Schedule(N, 1);
            handle = JobHandle.CombineDependencies(d, e); JobHandle.ScheduleBatchedJobs(); running = true;
        }
        NativeArray<float> emptyKicks;
        [Unity.Burst.BurstCompile] struct ClearJob : IJob { [NativeDisableUnsafePtrRestriction] public float* p; public long n; public void Execute() => UnsafeUtility.MemClear(p, n * 4); }

        void Finish() { handle.Complete(); running = false; MusicPeak = m0[0]; MusicRms = m0[1]; UnsafeUtility.Free(bufs, Allocator.Persistent); bufs = null; notes.Dispose(); kicks.Dispose(); emptyKicks.Dispose(); m0.Dispose(); m1.Dispose(); pMusic = (short*)music.GetUnsafeReadOnlyPtr(); pHits = (short*)hits.GetUnsafeReadOnlyPtr(); pBank = (float*)bank.GetUnsafeReadOnlyPtr(); pOff = (int*)off.GetUnsafeReadOnlyPtr(); pLen = (int*)len.GetUnsafeReadOnlyPtr(); GenerationSeconds = (Stopwatch.GetTimestamp() - started) / (double)Stopwatch.Frequency; Ready = true; live = true; }
        /// Blocks until the synthesis is finished. Used by tests and offline export.
        public void Complete() { if (running) Finish(); }

        /// Music and hits as they sound in FILM at full volume, for the exported film. Peaks are rounded off instead of clipped.
        public short[] FilmMix(float start, float seconds)
        {
            int a = (int)(start * Rate), n = Math.Min((int)(seconds * Rate), Frames - a); var o = new short[n * 2];
            for (int i = 0; i < o.Length; i++) { int k = a * 2 + i; float x = pMusic[k] / 32768f * .72f + pHits[k] / 32768f * .61f, ax = Math.Abs(x); if (ax > .66f) x = Math.Sign(x) * (.66f + .16f * (float)Math.Tanh((ax - .66f) / .16f)); /* AAC overshoots by up to 1.5 dB */ o[i] = (short)(x * 32767); } return o;
        }

        public void Ui(Sound s) => uiClip = (int)s;

        /// Once per rendered frame, after the clock and the camera have moved.
        public void Tick(DemoClock clock, DemoWorld world, AppSettings s, bool director)
        {
            if (running) { if (!handle.IsCompleted) return; Finish(); } if (!Ready) return;
            var m = back; float speed = TimeWarp.Speed((float)clock.Time); double rate = clock.Rate; double fx = rate * speed; float ar = Mathf.Abs((float)rate); float tape = ar < .06f ? 0 : ar < .2f ? .30f : ar < .4f ? .55f : ar < 1 ? .85f : ar > 1.5f ? .75f : 1; float master = s.mute || Muted ? 0 : s.master * s.master; bool spatial = !director && s.spatialFirst;
            m.film = clock.Time; m.rate = rate; m.fx = fx; m.playing = clock.Playing; m.epoch = clock.Epoch; m.stamp = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; m.music = master * s.music * s.music * tape * (spatial ? .72f : 1); m.hits = master * s.effects * tape * (spatial ? .30f : .85f); m.effects = master * s.effects * (spatial ? 1f : .42f) * Mathf.Clamp01(ar * 3); m.ambience = master * s.ambience * s.ambience * (director ? .16f : .30f) * Mathf.Clamp01(1.15f - world.camera.transform.position.y / 14000); m.ui = master * .5f;
            m.count = 0; if (clock.Playing) Gather(world, m); VoicesActive = m.count; lock (gate) { (front, back) = (back, front); } OutputPeak = peak;
        }

        void Gather(DemoWorld world, Mix m)
        {
            cands.Clear(); float w = world.world; var cam = world.camera.transform; var cp = cam.position; var data = world.score.data;
            foreach (var c in world.score.crafts) { var p = c.Pose(w); if (!p.visible) continue; bool big = c.kind == CraftKind.Heavy; float d = (p.position - cp).magnitude; if (d > (big ? 3500 : 1100)) continue; cands.Add(new Cand { id = 1000 + c.id, clip = (int)(big ? Sound.Heavy : Sound.Jet), pos = p.position, vel = p.velocity, gain = (big ? .95f : .55f) * (.35f + .65f * p.thrust), reference = big ? 170 : 13, loop = true, start = c.id * .37f % 1 }); }
            foreach (var n in world.crafts.near) { if (cands.Count > 200) break; cands.Add(new Cand { id = 10000 + n.id, clip = (int)Sound.Rocket, pos = n.pos, vel = n.vel, gain = .60f, reference = 10, loop = true, start = n.id * .618f % 1 }); if (w - n.t0 < 1.25f) cands.Add(new Cand { id = 200000 + n.id, clip = (int)Sound.Ignite0 + (n.id & 1), pos = n.pos, vel = n.vel, gain = .7f, reference = 22, start = w - n.t0 }); }
            var bl = data.bursts; for (int i = 0; i < bl.Count && cands.Count < 250; i++) { var b = bl[i]; if (b.style != 0 || w < b.t0 || w > b.t0 + 3.9f) continue; cands.Add(new Cand { id = 400000 + i, clip = (int)Sound.Blast0 + (b.size > 90 ? 2 : b.size > 45 ? 1 : 0), pos = b.pos, gain = Mathf.Clamp(b.size / 60, .3f, 1.1f), reference = b.size * 1.6f, start = w - b.t0 }); }
            int cnt = cands.Count; for (int i = 0; i < cnt; i++) { var c = cands[i]; float d = (c.pos - cp).magnitude; float g = c.gain * Mathf.Pow(Mathf.Min(1, c.reference / Mathf.Max(1, d)), 1.15f); score[i] = g; }
            for (int k = 0; k < MaxVoices; k++)
            {
                int best = -1; float bs = .004f; for (int i = 0; i < cnt; i++) if (score[i] > bs) { bs = score[i]; best = i; } if (best < 0) break; score[best] = 0; var c = cands[best]; var d = c.pos - cp; float dist = Mathf.Max(1, d.magnitude); var n = d / dist; float pan = Mathf.Clamp(Vector3.Dot(n, cam.right), -1, 1) * Mathf.Clamp01(dist / 6), behind = Mathf.Clamp01(-Vector3.Dot(n, cam.forward)); float vr = Vector3.Dot(c.vel, n); // artistic speed of sound, so passes bend without howling
                float dop = Mathf.Clamp(620 / Mathf.Max(200, 620 + vr), .55f, 1.9f), cut = Mathf.Lerp(18000, 900, Mathf.Clamp01(dist / 2600)) * (1 - .45f * behind); float a = (pan * .85f + 1) * Mathf.PI * .25f; m.voices[m.count++] = new Cmd { id = c.id, clip = c.clip, left = Mathf.Cos(a) * bs, right = Mathf.Sin(a) * bs, pitch = c.loop ? dop : 1, cut = 1 - Mathf.Exp(-6.2831853f * cut / Rate), start = c.start, loop = c.loop };
            }
        }

        static float Read(short* p, double x, int ch) { if (x < 1 || x >= Frames - 3) return 0; int i = (int)x; float f = (float)(x - i); float a = p[(i - 1) * 2 + ch], b = p[i * 2 + ch], c = p[(i + 1) * 2 + ch], d = p[(i + 2) * 2 + ch]; return (b + .5f * f * (c - a + f * (2 * a - 5 * b + 4 * c - d + f * (3 * (b - c) + d - a)))) * 3.0517578e-5f; }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (!live || channels < 1 || SuspendOutput) return; Mix m; lock (gate) m = front; if (m.stamp <= 0) return; int n = data.Length / channels; double now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; double age = Math.Min(now - m.stamp, .25);
            double target = (m.film + (m.playing ? (age + OutputLatency) * m.rate : 0)) * Rate, step = m.playing ? m.rate * srcRate : 0; double err = target - pos;
            if (m.epoch != epoch || Math.Abs(err) > .045 * Rate * Math.Max(1, Math.Abs(m.rate))) { oldPos = pos; cross = 1; pos = target; epoch = m.epoch; } else if (m.playing) { double e = err / Rate * 1000; syncErr = (float)e; if (Math.Abs(e) > syncMax) syncMax = (float)Math.Abs(e); step += Math.Clamp(err / n * .06, -.004, .004); }
            float gm = m.playing ? m.music : 0, gh = m.playing ? m.hits : 0, k = 1f / n, pk = 0; float dMusic = (gm - gMusic) * k, dHits = (gh - gHits) * k, dFx = (m.effects - gFx) * k, dAmb = (m.ambience - gAmb) * k; float tapeCut = Math.Abs(m.rate) < .3 ? .25f : 1;
            // match running voices to this block's list
            for (int v = 0; v < MaxVoices; v++) { if (!state[v].used) continue; bool found = false; for (int c = 0; c < m.count; c++) if (m.voices[c].id == state[v].id) { found = true; break; } if (!found) state[v].id = -1; }
            for (int c = 0; c < m.count; c++) { int at = -1, free = -1; for (int v = 0; v < MaxVoices; v++) { if (state[v].used && state[v].id == m.voices[c].id) { at = v; break; } if (!state[v].used && free < 0) free = v; } if (at < 0 && free >= 0) { ref var q = ref m.voices[c]; int L = pLen[q.clip]; state[free] = new Voice { id = q.id, clip = q.clip, loop = q.loop, used = true, pos = q.loop ? q.start * L : Math.Min(q.start * Rate, L - 2) }; } }
            for (int i = 0; i < n; i++)
            {
                float l = Read(pMusic, pos, 0) * gMusic + Read(pHits, pos, 0) * gHits, r = Read(pMusic, pos, 1) * gMusic + Read(pHits, pos, 1) * gHits; if (cross > 0) { float ol = Read(pMusic, oldPos, 0) * gMusic, or = Read(pMusic, oldPos, 1) * gMusic; l = l * (1 - cross) + ol * cross; r = r * (1 - cross) + or * cross; oldPos += step; cross -= 1f / 900; }
                pos += step; gMusic += dMusic; gHits += dHits; gFx += dFx; gAmb += dAmb; lpL += (l - lpL) * tapeCut; lpR += (r - lpR) * tapeCut; l = lpL; r = lpR;
                wind += srcRate; int wl = pLen[0]; if (wind >= wl) wind -= wl; int wi = (int)wind; float a = pBank[pOff[0] + wi], b = pBank[pOff[0] + (wi + wl * 3 / 7) % wl]; l += a * gAmb; r += b * gAmb; data[i * channels] += l; if (channels > 1) data[i * channels + 1] += r;
            }
            double fr = m.fx * srcRate;
            for (int v = 0; v < MaxVoices; v++)
            {
                ref var q = ref state[v]; if (!q.used) continue; float tl = 0, tr = 0, pitch = 1, cut = .5f; for (int c = 0; c < m.count; c++) if (m.voices[c].id == q.id) { tl = m.voices[c].left; tr = m.voices[c].right; pitch = m.voices[c].pitch; cut = m.voices[c].cut; break; } tl *= gFx; tr *= gFx; float dl = (tl - q.left) * k, dr = (tr - q.right) * k; int L = pLen[q.clip]; float* p = pBank + pOff[q.clip]; double st = fr * pitch;
                for (int i = 0; i < n; i++) { if (q.loop) { if (q.pos >= L) q.pos -= L; else if (q.pos < 0) q.pos += L; } else if (q.pos < 0 || q.pos >= L - 1) { q.used = false; break; } int j = (int)q.pos; float f = (float)(q.pos - j); float x = p[j] + (p[j + 1 < L ? j + 1 : 0] - p[j]) * f; q.lp += (x - q.lp) * cut; q.left += dl; q.right += dr; data[i * channels] += q.lp * q.left; if (channels > 1) data[i * channels + 1] += q.lp * q.right; q.pos += st; }
                if (q.id == -1) q.used = false;
            }
            if (uiClip >= 0) { uiPlaying = uiClip; uiPos = 0; uiClip = -1; }
            if (uiPlaying >= 0) { int L = pLen[uiPlaying]; float* p = pBank + pOff[uiPlaying]; for (int i = 0; i < n; i++) { if (uiPos >= L - 1) { uiPlaying = -1; break; } float x = p[(int)uiPos] * m.ui; data[i * channels] += x; if (channels > 1) data[i * channels + 1] += x; uiPos += srcRate; } }
            for (int i = 0; i < data.Length; i++) { float x = data[i]; float ax = Math.Abs(x); if (ax > .8f) { x = Math.Sign(x) * (.8f + .18f * (float)Math.Tanh((ax - .8f) / .18f)); data[i] = x; ax = Math.Abs(x); } if (ax > pk) pk = ax; } peak = Math.Max(pk, peak * .9f);
        }
        public void ResetSyncStats() => syncMax = 0;
        /// 16 bit PCM of a stem, for tests and for the export command.
        public NativeArray<short> Stem(int i) => i == 0 ? music : hits;

        void OnDestroy() { live = false; System.Threading.Thread.Sleep(30); if (running) { handle.Complete(); Finish(); live = false; } if (music.IsCreated) music.Dispose(); if (hits.IsCreated) hits.Dispose(); if (bank.IsCreated) bank.Dispose(); if (off.IsCreated) off.Dispose(); if (len.IsCreated) len.Dispose(); Ready = false; }
    }
}
