using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MissileCircus
{
    public enum CameraMode { Director, Free, Follow, Orbit, Trail, Overview }
    public enum OverviewPreset { Diagonal, Top, Side }

    /// What the hands do this frame, already scaled by the user's settings. Real seconds, never demo time.
    public struct CameraInput { public Vector2 look; public Vector3 move; public float zoom, roll, fov; public bool fast, slow; public bool Any => look != default || move != default || zoom != 0 || roll != 0 || fov != 0; }

    [Serializable]
    public sealed class Bookmark { public string name = ""; public double time; public int mode; public Vector3 position, pivot; public Quaternion rotation = Quaternion.identity; public float fov = 50, speed = 1; public int craft = -1, track = -1; public float yaw, pitch, distance; }

    /// All viewpoints of the explorer. The rig lives on unscaled time, so the camera moves freely while the show is frozen.
    public sealed class CameraRig
    {
        readonly DemoWorld world; readonly AppSettings settings; public CameraMode mode { get; private set; } = CameraMode.Director; public int craft { get; private set; } public Track track { get; private set; } public OverviewPreset preset { get; private set; }
        public Vector3 position; public Quaternion rotation = Quaternion.identity; public float fov = 50; public float SpeedScale = 1; public float CurrentSpeed { get; private set; } public bool Photo;
        float yaw, pitch, roll, distance = 30, wantDistance = 30, freeFov = 50; Vector3 velocity, pivot; Vector2 lookVel; Vector3 fromPos; Quaternion fromRot; float fromFov, blend = 1, blendTime = .9f; bool pivotReady;
        /// Raised when the rig had to change something by itself; the text key is shown to the user.
        public event Action<string> Notice;
        public CameraRig(DemoWorld w, AppSettings s) { world = w; settings = s; }
        public bool Blending => blend < 1; public Track Trail => track; public float Distance => distance;

        void StartBlend(float seconds) { fromPos = position; fromRot = rotation; fromFov = fov; blend = seconds > 0 ? 0 : 1; blendTime = Mathf.Max(.01f, seconds); }
        void AdoptAngles(Quaternion q) { var f = q * Vector3.forward; pitch = Mathf.Asin(Mathf.Clamp(f.y, -1, 1)) * Mathf.Rad2Deg; if (Mathf.Abs(f.y) < .9995f) yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; var level = Quaternion.Euler(-pitch, yaw, 0); roll = Vector3.SignedAngle(level * Vector3.up, q * Vector3.up, f); }

        /// Changing to Free never moves the picture: it continues from exactly the pose that is on screen.
        public bool SetMode(CameraMode m, bool instant = false)
        {
            float t = instant ? 0 : .9f; if (m == mode && m != CameraMode.Overview) return true;
            switch (m)
            {
                case CameraMode.Director: StartBlend(instant ? 0 : .7f); break;
                case CameraMode.Free: AdoptAngles(rotation); freeFov = fov; velocity = default; lookVel = default; blend = 1; break;
                case CameraMode.Follow: case CameraMode.Orbit: if (!Visible(craft) && !PickNearestCraft()) { Notice?.Invoke("no_target"); return false; } StartBlend(t); SetupCraftView(m); break;
                case CameraMode.Trail: if (!Alive(track) && !PickNearestTrack(true)) { Notice?.Invoke("no_trail"); return false; } StartBlend(t); yaw = 0; pitch = 10; distance = wantDistance = 16; freeFov = 62; break;
                case CameraMode.Overview: StartBlend(t); if (mode == CameraMode.Overview) preset = (OverviewPreset)(((int)preset + 1) % 3); pivotReady = false; SetPresetAngles(); break;
            }
            mode = m; return true;
        }
        void SetupCraftView(CameraMode m) { float s = Size(craft); distance = wantDistance = s * (m == CameraMode.Follow ? 2.6f : 3.4f); if (m == CameraMode.Follow) { yaw = 0; pitch = 12; freeFov = 55; } else { var p = world.score.crafts[craft].Pose(world.world); var d = position - p.position; if (d.sqrMagnitude > 1 && d.magnitude < s * 60) { yaw = Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg; pitch = Mathf.Clamp(Mathf.Asin(d.normalized.y) * Mathf.Rad2Deg, -80, 80); wantDistance = distance = Mathf.Clamp(d.magnitude, s * 1.4f, s * 9); } else { yaw = Mathf.Atan2(p.Forward.x, p.Forward.z) * Mathf.Rad2Deg + 145; pitch = 14; } freeFov = 45; } }
        public void SetPreset(OverviewPreset p) { StartBlend(.9f); preset = p; mode = CameraMode.Overview; pivotReady = false; SetPresetAngles(); }
        void SetPresetAngles() { (yaw, pitch) = preset switch { OverviewPreset.Top => (yaw, 86f), OverviewPreset.Side => (90f, 3f), _ => (35f, 32f) }; freeFov = 48; }

        public bool Visible(int c) => c >= 0 && c < world.score.crafts.Count && world.score.crafts[c].Pose(world.world).visible;
        bool Alive(Track t) => t != null && world.world >= t.gpu.t0 && world.world < t.gpu.t1;
        static readonly float[] Sizes = { 10, 7, 7, 115, 7 }; public float Size(int c) => Sizes[(int)world.score.crafts[c].kind];
        bool PickNearestCraft() { int best = -1; float bd = 1e12f; for (int i = 0; i < world.score.crafts.Count; i++) { var p = world.score.crafts[i].Pose(world.world); if (!p.visible) continue; float d = (p.position - position).sqrMagnitude * (i == 0 ? .05f : 1); if (d < bd) { bd = d; best = i; } } if (best < 0) return false; craft = best; return true; }
        public bool PickNearestTrack(bool preferNew) { Track best = null; float bd = 1e12f, w = world.world; foreach (var t in world.score.data.tracks) { if (t.gpu.t0 > w) break; if (w >= t.gpu.t1 || !t.missile) continue; CraftRenderer.Sample(world.score.data, t, w, out var p, out _, out _); float d = (p - position).magnitude + (preferNew ? Mathf.Max(0, 3 - (t.gpu.t1 - w)) * 900 : 0); if (d < bd) { bd = d; best = t; } } if (best == null) return false; track = best; return true; }

        /// Selecting a target never starts or stops the clock.
        public bool Select(int c, CameraMode m) { if (!Visible(c)) { Notice?.Invoke("target_hidden"); return false; } craft = c; if (mode == m) { StartBlend(.8f); SetupCraftView(m); return true; } if (m != CameraMode.Follow && m != CameraMode.Orbit) m = CameraMode.Orbit; return SetMode(m); }
        public bool Select(Track t) { if (!Alive(t)) { Notice?.Invoke("target_hidden"); return false; } track = t; if (mode == CameraMode.Trail) StartBlend(.8f); return mode == CameraMode.Trail || SetMode(CameraMode.Trail); }

        public void SetPose(Vector3 p, Quaternion r, float f) { mode = CameraMode.Free; position = p; rotation = r; fov = freeFov = f; AdoptAngles(r); velocity = default; blend = 1; }
        public void SetFov(float f) { freeFov = Mathf.Clamp(f, 8, 110); } public float Fov => freeFov; public void SetRoll(float r) => roll = r; public float Roll => roll;

        Quaternion CraftFrame(in CraftPose p) { var f = p.Forward; float k = Stage.S01((Mathf.Abs(f.y) - .72f) / .25f); var up = settings.horizonLock ? Vector3.Lerp(Vector3.up, p.Up, k) : p.Up; return Quaternion.LookRotation(f, up); }

        /// Fallback for vanished targets: stay exactly where we are and hand over to free flight.
        void Release(string why) { AdoptAngles(rotation); freeFov = fov; velocity = default; blend = 1; mode = CameraMode.Free; Notice?.Invoke(why); }

        public void Update(CameraInput input, float dt, bool discontinuity)
        {
            dt = Mathf.Min(dt, .1f); if (blend < 1) blend = Mathf.Min(1, blend + dt / blendTime); if (discontinuity && mode is CameraMode.Director) blend = 1;
            float smooth = settings.smoothing <= .01f ? 1 : 1 - Mathf.Exp(-dt * 22 / settings.smoothing); lookVel = Vector2.Lerp(lookVel, input.look, smooth); var look = lookVel; if (look.sqrMagnitude < 1e-6f) look = default; Vector3 p; Quaternion r; float f;
            switch (mode)
            {
                case CameraMode.Director: { var c = world.shots.Evaluate((float)world.time, world.shake, out int shot); world.Shot(shot, blend >= 1); p = c.pos; r = c.rot; f = c.fov; break; }
                case CameraMode.Free:
                {
                    yaw += look.x; pitch = Mathf.Clamp(pitch - look.y, -89.5f, 89.5f); roll += input.roll * dt * 45; if (settings.horizonLock && !Photo && input.look != default) roll = Mathf.Lerp(roll, 0, 1 - Mathf.Exp(-dt * 2.4f)); freeFov = Mathf.Clamp(freeFov + input.fov, 8, 110);
                    float near = 1500; foreach (var c in world.score.crafts) { var q = c.Pose(world.world); if (q.visible) near = Mathf.Min(near, Mathf.Max(0, (q.position - position).magnitude - Sizes[(int)c.kind])); }
                    float speed = Mathf.Clamp(near * .55f, 10, 330) * (1 + Mathf.Clamp01((position.y - 9000) / 20000) * 2.5f) * settings.flySpeed * SpeedScale * (input.fast ? 5 : 1) * (input.slow ? .18f : 1); r = Quaternion.Euler(-pitch * 1, yaw, 0) * Quaternion.Euler(0, 0, roll);
                    var want = r * new Vector3(input.move.x, 0, input.move.z) * speed + Vector3.up * (input.move.y * speed); velocity = Vector3.Lerp(velocity, want, 1 - Mathf.Exp(-dt * (settings.smoothing <= .01f ? 60 : 7 / settings.smoothing))); if (velocity.sqrMagnitude < 1e-4f) velocity = default; CurrentSpeed = velocity.magnitude; p = position + velocity * dt + r * Vector3.forward * (input.zoom * Mathf.Clamp(near * .22f, 4, 260)); p = KeepInside(p); p = KeepOutside(p); f = freeFov; break;
                }
                case CameraMode.Follow: case CameraMode.Orbit:
                {
                    if (!Visible(craft)) { Release("target_lost"); return; } var c = world.score.crafts[craft].Pose(world.world); float s = Size(craft); wantDistance = Mathf.Clamp(wantDistance * Mathf.Pow(.86f, input.zoom) * Mathf.Exp(-input.move.z * dt * 1.4f), s * 1.05f, s * 160); distance = Mathf.Lerp(distance, wantDistance, 1 - Mathf.Exp(-dt * 9)); yaw += look.x + input.move.x * dt * 50; pitch = Mathf.Clamp(pitch - look.y * (mode == CameraMode.Orbit ? -1 : -1) + input.move.y * dt * 40, -88, 88); freeFov = Mathf.Clamp(freeFov + input.fov, 8, 110);
                    var frame = mode == CameraMode.Follow ? CraftFrame(c) : Quaternion.identity; var q = frame * Quaternion.Euler(pitch, yaw, 0); var aim = c.position + (mode == CameraMode.Follow ? frame * new Vector3(0, s * .16f, s * .35f) : default); p = aim - q * Vector3.forward * distance; r = q; f = freeFov; p.y = Mathf.Max(p.y, 20); break;
                }
                case CameraMode.Trail:
                {
                    if (!Alive(track) && !PickNearestTrack(true)) { Release("trail_ended"); return; } if (trailShown != track) { if (trailShown != null && blend >= 1) StartBlend(.8f); trailShown = track; }
                    CraftRenderer.Sample(world.score.data, track, world.world, out var tp, out var tr, out _); wantDistance = Mathf.Clamp(wantDistance * Mathf.Pow(.86f, input.zoom), 3.5f, 900); distance = Mathf.Lerp(distance, wantDistance, 1 - Mathf.Exp(-dt * 9)); yaw += look.x; pitch = Mathf.Clamp(pitch + look.y, -85, 85); freeFov = Mathf.Clamp(freeFov + input.fov, 8, 110); var fw = tr * Vector3.forward; var up = Vector3.Lerp(Vector3.up, tr * Vector3.up, Stage.S01((Mathf.Abs(fw.y) - .8f) / .18f)); var q = Quaternion.LookRotation(fw, up) * Quaternion.Euler(pitch, yaw, 0); p = tp - q * Vector3.forward * distance; r = q; f = freeFov; break;
                }
                default:
                {
                    var (c, e) = Extent(); if (!pivotReady) { pivot = c; wantDistance = distance = Mathf.Clamp(e * 1.9f, 700, 9000); pivotReady = true; } else pivot = Vector3.Lerp(pivot, c, 1 - Mathf.Exp(-dt * 1.5f)); wantDistance = Mathf.Clamp(wantDistance * Mathf.Pow(.88f, input.zoom), 200, 16000); distance = Mathf.Lerp(distance, wantDistance, 1 - Mathf.Exp(-dt * 6)); yaw += look.x; pitch = Mathf.Clamp(pitch + look.y, -40, 89); freeFov = Mathf.Clamp(freeFov + input.fov, 8, 110); var q = Quaternion.Euler(pitch, yaw, 0); p = pivot - q * Vector3.forward * distance; p.y = Mathf.Max(p.y, 60); r = Quaternion.LookRotation(pivot - p, Mathf.Abs(pitch) > 88 ? q * Vector3.up : Vector3.up); f = freeFov; break;
                }
            }
            if (blend < 1) { float k = Stage.S5(blend); p = Vector3.Lerp(fromPos, p, k); r = Quaternion.Slerp(fromRot, r, k); f = Mathf.Lerp(fromFov, f, k); }
            position = p; rotation = r; fov = f; world.camera.transform.SetPositionAndRotation(p, r); world.camera.fieldOfView = f;
        }
        Track trailShown;

        /// Centre and size of what is currently flying.
        (Vector3, float) Extent()
        {
            if (world.time > 149) return (Score.Heart, 1100); Vector3 sum = default; float n = 0; float w = world.world; var b = new Bounds(); bool any = false; int skip = 0; foreach (var t in world.score.data.tracks) { if (t.gpu.t0 > w) break; if (w >= t.SmokeEnd || !t.missile || (skip++ & 3) != 0) continue; CraftRenderer.Sample(world.score.data, t, Mathf.Min(w, t.gpu.t1 - .01f), out var p, out _, out _); sum += p; n++; if (any) b.Encapsulate(p); else { b = new Bounds(p, Vector3.zero); any = true; } }
            var h = world.score.hero.Pose(w); if (h.visible) { sum += h.position * Mathf.Max(3, n * .25f); n += Mathf.Max(3, n * .25f); } if (n < 1) return (h.position, 500); return (sum / n, any ? Mathf.Clamp(b.extents.magnitude, 260, 3600) : 420);
        }

        /// The playable space: a wide cylinder around the current action, above the water and below the stars.
        Vector3 KeepInside(Vector3 p) { var c = world.score.hero.Pose(world.world).position; if (world.time > 149) c = Score.Heart; var d = new Vector2(p.x - c.x, p.z - c.z); const float R = 26000; if (d.magnitude > R) { d = d.normalized * R; p.x = c.x + d.x; p.z = c.z + d.y; velocity *= .5f; } p.y = Mathf.Clamp(p.y, 8, 42000); return p; }
        Vector3 KeepOutside(Vector3 p) { foreach (var c in world.score.crafts) { var q = c.Pose(world.world); if (!q.visible) continue; bool big = c.kind == CraftKind.Heavy; var l = Quaternion.Inverse(q.rotation) * (p - q.position); var r = big ? new Vector3(30, 12, 128) : new Vector3(1.6f, 1.4f, 9); var e = new Vector3(l.x / r.x, l.y / r.y, l.z / r.z); float m = e.magnitude; if (m < 1 && m > 1e-3f) { l /= m; p = q.position + q.rotation * l; } } return p; }

        public Bookmark Capture(double time, string name) => new() { name = name, time = time, mode = (int)mode, position = position, rotation = rotation, fov = fov, craft = craft, track = track?.id ?? -1, yaw = yaw, pitch = pitch, distance = distance, pivot = pivot, speed = SpeedScale };
        public void Apply(Bookmark b)
        {
            SpeedScale = Mathf.Clamp(b.speed, .05f, 20); var m = (CameraMode)Mathf.Clamp(b.mode, 0, 5); if (m == CameraMode.Director) { mode = m; blend = 1; return; } SetPose(b.position, b.rotation.normalized, b.fov); if (m is CameraMode.Follow or CameraMode.Orbit && Visible(b.craft)) { craft = b.craft; mode = m; yaw = b.yaw; pitch = b.pitch; distance = wantDistance = b.distance; }
            else if (m == CameraMode.Overview) { mode = m; pivot = b.pivot; pivotReady = true; yaw = b.yaw; pitch = b.pitch; distance = wantDistance = b.distance; } else if (m == CameraMode.Trail) { track = world.score.data.tracks.Find(t => t.id == b.track); if (Alive(track)) { trailShown = track; mode = m; yaw = b.yaw; pitch = b.pitch; distance = wantDistance = b.distance; } }
        }
    }

    public sealed class Bookmarks
    {
        [Serializable] sealed class File_ { public List<Bookmark> items = new(); } readonly File_ f = new(); public IReadOnlyList<Bookmark> Items => f.items; static string PathOf => Path.Combine(Application.persistentDataPath, "bookmarks.json");
        public Bookmarks() { try { if (File.Exists(PathOf)) JsonUtility.FromJsonOverwrite(File.ReadAllText(PathOf), f); } catch { f.items.Clear(); } f.items.RemoveAll(b => b == null || double.IsNaN(b.time)); }
        public void Add(Bookmark b) { f.items.Add(b); if (f.items.Count > 100) f.items.RemoveAt(0); Save(); } public void Remove(Bookmark b) { f.items.Remove(b); Save(); }
        void Save() { try { Directory.CreateDirectory(Application.persistentDataPath); File.WriteAllText(PathOf, JsonUtility.ToJson(f, true)); } catch (Exception e) { Debug.LogWarning("[Bookmarks] " + e.GetType().Name); } }
    }
}
