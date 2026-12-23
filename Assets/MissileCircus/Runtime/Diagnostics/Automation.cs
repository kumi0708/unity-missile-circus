using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MissileCircus
{
    /// Command line captures: a single still or a plan. Any failure ends the process with a non-zero code.
    public static class Automation
    {
        [Serializable] public sealed class PlanShot { public string file = "", camera = "", style = "", quality = "", ui = "", panel = "", language = "", chapter = ""; public float time = -1, fov = 0, ev = 0; public float[] pose = Array.Empty<float>(), ride = Array.Empty<float>(); public int width, height, warm, debug, tab, craft = -1; /* seconds played at normal speed before the shot */ public float play; /* return to the moment the last played shot stopped at, coming from `time` */ public bool back; public bool smokeAge, paths, noise, welcome, noClouds, noSmoke, noGlow; }
        [Serializable] public sealed class Plan { public string dir = "."; public int width = 1920, height = 1080, warm = 48; public string style = "Cinematic", quality = "High", language = ""; public bool json = true; public List<PlanShot> shots = new(); }

        public static IEnumerator Captures(CircusApp app)
        {
            var a = app.args; Plan plan; if (a.capture != null) { plan = new Plan { style = a.style ?? "Cinematic", quality = a.quality ?? "High", warm = a.warmFrames, width = a.width > 0 ? a.width : Screen.width, height = a.height > 0 ? a.height : Screen.height }; plan.shots.Add(new PlanShot { file = a.capture, time = (float)app.clock.Time, camera = a.camera ?? "", ui = a.ui ?? "hidden", pose = a.pose ?? Array.Empty<float>() }); }
            else { try { plan = JsonUtility.FromJson<Plan>(File.ReadAllText(a.capturePlan)); if (plan == null || plan.shots.Count == 0) throw new InvalidDataException("empty plan"); } catch (Exception e) { Debug.LogError("[Capture] plan: " + e.Message); app.Quit(2); yield break; } }
            int failed = 0; double stopped = 0; app.clock.Pause(); foreach (var s in plan.shots)
            {
                string error = null, path = Path.Combine(plan.dir ?? ".", s.file); if (string.IsNullOrEmpty(s.file) || s.time is < 0 or > 180) { Debug.LogError("[Capture] bad shot " + s.file); failed++; continue; }
                if (!Quality.TryParse(string.IsNullOrEmpty(s.quality) ? plan.quality : s.quality, out var q)) { Debug.LogError("[Capture] quality " + s.quality); failed++; continue; } if (app.quality.level != q) app.SetQuality(q); app.SetStyle((string.IsNullOrEmpty(s.style) ? plan.style : s.style).Equals("cel", StringComparison.OrdinalIgnoreCase) ? VisualStyle.Cel : VisualStyle.Cinematic); string lang = string.IsNullOrEmpty(s.language) ? plan.language : s.language; if (!string.IsNullOrEmpty(lang) && L.Ja != (lang == "ja")) app.SetLanguage(lang == "ja");
                app.ui.Close(); app.ui.SetPhoto(false); if (app.ui.Hidden) app.ui.SetHidden(false); app.rig.SetMode(CameraMode.Director, true); app.clock.Jump(s.time); app.clock.Pause(); app.world.Evaluate(s.time); app.rig.Update(default, 0, true); bool ui = s.ui is "film" or "explore" or "studio" || s.welcome; app.ui.SetPage(s.ui == "explore" ? Page.Explore : s.ui == "studio" || s.debug > 0 ? Page.Studio : Page.Film); app.ui.ShowWelcome(s.welcome); app.SetCameraNamed(string.IsNullOrEmpty(s.camera) || s.camera == "director" ? null : s.camera); if (s.craft >= 0) app.SelectCraft(s.craft);
                if (s.pose.Length >= 5) app.SetPose(s.pose); if (s.ride.Length >= 7) { var c = app.world.score.crafts[(int)s.ride[0]].Pose(app.world.world); var p = c.position + c.rotation * new Vector3(s.ride[1], s.ride[2], s.ride[3]); var at = c.position + c.rotation * new Vector3(s.ride[4], s.ride[5], s.ride[6]); app.rig.SetPose(p, Quaternion.LookRotation(at - p, Mathf.Abs(s.ride[2]) > 30 * (Mathf.Abs(s.ride[1]) + Mathf.Abs(s.ride[3])) ? c.Forward : Vector3.up), s.fov > 0 ? s.fov : 40); } else if (s.fov > 0) { app.rig.SetPose(app.rig.position, app.rig.rotation, s.fov); }
                if (s.play > 0) { app.clock.Jump(s.time - s.play); app.clock.Play(); while (app.clock.Time < s.time) yield return null; app.clock.Pause(); stopped = app.clock.Time; } else if (s.back) { for (int i = 0; i < 30; i++) yield return null; app.clock.Jump(stopped); app.clock.Pause(); app.world.Evaluate(stopped); app.rig.Update(default, 0, true); }
                app.world.evBias = s.ev; app.world.crafts.debug = s.debug; app.world.smokeAge = s.smokeAge; app.world.showPaths = s.paths; app.world.showClouds = !s.noClouds; app.world.showSmoke = !s.noSmoke; app.world.showGlow = !s.noGlow; app.ui.SyncStudio(); app.rig.Update(default, 1.5f, true); app.rig.Update(default, 1.5f, true); app.rig.Update(default, 1.5f, true);
                if (!string.IsNullOrEmpty(s.panel)) { if (s.panel == "photo") app.ui.SetPhoto(true); else app.ui.Open(s.panel); if (s.panel == "about") app.ui.SelectAboutTab(s.tab); } if (ui) { double t0 = Time.realtimeSinceStartupAsDouble; while (Time.realtimeSinceStartupAsDouble - t0 < .9) yield return null; }
                yield return app.capture.Take(path, s.width > 0 ? s.width : plan.width, s.height > 0 ? s.height : plan.height, ui, s.warm > 0 ? s.warm : plan.warm, (e, p) => error = e, plan.json); if (error != null) { Debug.LogError($"[Capture] {s.file}: {error}"); failed++; } else Debug.Log("[Capture] saved " + s.file); app.world.evBias = 0; app.world.crafts.debug = 0;
            }
            Debug.Log($"[Capture] {plan.shots.Count - failed}/{plan.shots.Count} saved"); if (a.autoExit) app.Quit(failed == 0 && app.ErrorCount == 0 ? 0 : 4);
        }
    }
}
