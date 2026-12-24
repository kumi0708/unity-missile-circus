using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace MissileCircus
{
    /// Owns the parts and moves them once per frame: clock, show, camera, interface, sound, picture. Every user action is a method here,
    /// so pointer, keyboard, gamepad and the self test all take the same route.
    public sealed class CircusApp : MonoBehaviour
    {
        public CircusAssets assets { get; private set; } public AppArgs args { get; private set; } public AppSettings settings { get; private set; } public DemoClock clock { get; private set; } public DemoWorld world { get; private set; } public CameraRig rig { get; private set; } public ExplorerUI ui { get; private set; } public AudioDirector audioDirector { get; private set; } public FrameMeter meter { get; private set; } public AppReport report { get; private set; } public CaptureService capture { get; private set; } public BenchmarkRunner benchmark { get; private set; } public Bookmarks bookmarks { get; private set; } public Quality quality { get; private set; }
        public double StartupSeconds { get; private set; } = double.NaN; public double WorldSeconds { get; private set; } InputRouter input; readonly AutoResolution auto = new(); int epoch; bool dirty, comparing, ready, wasPlayingBeforePhoto; float dirtyAt; CameraMode beforePhoto; int errorCount; string firstError; public int ErrorCount => errorCount;

        public void Init(CircusAssets a, AppArgs ar)
        {
            assets = a; args = ar; Application.logMessageReceived += OnLog; if (args.errors.Count > 0) { foreach (var e in args.errors) Debug.LogError("[Args] " + e); Quit(2); return; } settings = AppSettings.Load(out var warn); if (args.Automated) { settings = new AppSettings(); settings.Sanitize(); } if (args.language != null) settings.language = args.language; if (args.mute) settings.mute = true; L.Ja = settings.language == "ja";
            Quality.TryParse(args.quality ?? settings.quality, out var q); quality = Quality.Presets[(int)q]; var sw = Stopwatch.StartNew(); world = new DemoWorld(assets); WorldSeconds = sw.Elapsed.TotalSeconds; if ((args.style ?? settings.style) == "Cel") world.style = VisualStyle.Cel; clock = new DemoClock { Loop = settings.loop }; clock.Ended += OnEnded; meter = new FrameMeter(); rig = new CameraRig(world, settings); bookmarks = new Bookmarks(); report = new AppReport(this); capture = new CaptureService(this); benchmark = new BenchmarkRunner(this);
            var ag = new GameObject("Audio"); ag.AddComponent<AudioListener>(); audioDirector = ag.AddComponent<AudioDirector>(); audioDirector.Begin(world.score); input = new InputRouter(this); ApplyQuality(); ui = new ExplorerUI(this); ApplySettings(); if (warn != null) ui.Toast(L.T("settings_reset_warning"), 5);
            clock.Jump(args.time ?? (args.chapter != null ? Array.Find(Score.Chapters, c => c.id == args.chapter).start : 0)); epoch = clock.Epoch; world.Evaluate(clock.Time); ready = true; StartCoroutine(Begin());
        }

        IEnumerator Begin()
        {
            bool direct = args.Automated || args.time.HasValue || args.chapter != null || args.camera != null || args.ui != null; if (!direct) { clock.Jump(1.2); clock.Loop = false; clock.Play(); audioDirector.Muted = true; ui.ShowWelcome(true); } else { ui.ShowWelcome(false); ApplyArgs(); }
            yield return CaptureService.EndOfFrame(); StartupSeconds = Time.realtimeSinceStartupAsDouble; meter.ClearHistory(); // loading is reported on its own, not as a slow frame
            Debug.Log($"[App] first frame after {StartupSeconds:F2} s, world {WorldSeconds:F2} s, {report.ShortLine1}, {report.ShortLine2}, commit {report.build.commit}");
            if (args.selfTest) { yield return new SelfTest(this).Run(); yield break; }
            if (args.soak) { string bad = null; if (!SafePath.TryResolve(args.benchmark ?? "soak.json", out string sp)) { Quit(3); yield break; } yield return new SoakRunner(this).Run(sp, args.duration, args.soakEvery, Array.IndexOf(SoakRunner.Moves, args.soakOnly), e => bad = e); Debug.Log("[Soak] " + (bad ?? "saved")); Quit(bad == null && errorCount == 0 ? 0 : 4); yield break; }
            if (args.sequence != null) { string bad = null; if (!SafePath.TryResolve(args.sequence, out string sq)) { Quit(3); yield break; } yield return capture.Sequence(sq, args.width > 0 ? args.width : 1920, args.height > 0 ? args.height : 1080, args.fps, args.time ?? 0, args.duration, args.settle, e => bad = e); Debug.Log("[Sequence] " + (bad ?? "saved")); Quit(bad == null && errorCount == 0 ? 0 : 4); yield break; }
            if (args.capture != null || args.capturePlan != null) { yield return Automation.Captures(this); yield break; } if (args.benchmark != null) { if (!SafePath.TryResolve(args.benchmark, out string p)) { Debug.LogError("[Benchmark] path not allowed"); Quit(3); yield break; } string err = null; yield return benchmark.Run(p, args.warmup, args.duration, args.runs, args.time ?? 0, args.paused, new Vector2Int(args.width, args.height), e => err = e); Debug.Log("[Benchmark] " + (err ?? "saved")); if (args.autoExit) Quit(err == null && errorCount == 0 ? 0 : 4); yield break; }
            if (args.autoExit) { double t0 = Time.realtimeSinceStartupAsDouble; while (Time.realtimeSinceStartupAsDouble - t0 < args.duration) yield return null; Quit(errorCount == 0 ? 0 : 4); }
        }
        void ApplyArgs()
        {
            if (args.ui == "explore") ui.SetPage(Page.Explore); else if (args.ui == "studio") ui.SetPage(Page.Studio); else ui.SetPage(Page.Film); if (args.ui == "hidden") ui.SetHidden(true); world.Hide(args.hide); world.Evaluate(clock.Time); SetCameraNamed(args.camera); if (args.pose != null) SetPose(args.pose); if (!args.paused && args.capture == null && args.capturePlan == null) clock.Play();
        }
        public void SetPose(float[] p) => rig.SetPose(new Vector3(p[0], p[1], p[2]), Quaternion.Euler(-p[4], p[3], 0), p.Length > 5 ? p[5] : 50);
        public void SetCameraNamed(string n) { rig.Update(default, 0, true); if (n == null) return; if (n == "photo") { ui.SetPhoto(true); return; } if (n == "trail") rig.SetMode(CameraMode.Trail, true); else rig.SetMode((CameraMode)Enum.Parse(typeof(CameraMode), n, true), true); }

        void OnLog(string msg, string stack, LogType t) { if (t is LogType.Exception or LogType.Error or LogType.Assert) { errorCount++; firstError ??= msg; if (t == LogType.Exception && args.Automated && args.autoExit) Quit(6); } }
        void OnApplicationFocus(bool f) { meter?.ResetWindow(); } void OnApplicationPause(bool p) { meter?.ResetWindow(); }

        void Update()
        {
            if (!ready) return; meter.Sample(Time.realtimeSinceStartupAsDouble); float dt = capture.Recording ? capture.FilmStep : Mathf.Min(Time.unscaledDeltaTime, .25f); var ci = Application.isFocused || args.selfTest ? input.Poll(dt) : default; if (!ready) return;
            if (capture.Recording) clock.Seek(capture.FilmTime); else if (!capture.Freeze) clock.Tick(Time.unscaledDeltaTime); if (ui.WelcomeOpen && clock.Time > 17.5) clock.Jump(1.2); if (StartPending && audioDirector.Ready) StartFilm();
            bool jumped = clock.Epoch != epoch; epoch = clock.Epoch; world.post.enableBlur = settings.motionBlur && clock.Playing && !capture.Busy && Math.Abs(clock.Rate) >= .2; world.Evaluate(clock.Time); if (jumped) world.Cut(); if (!capture.Busy) { rig.Update(ci, dt, jumped); }
            if (settings.autoResolution && !capture.Busy && !benchmark.Running && auto.Update(dt, settings.fpsLimit > 0 ? settings.fpsLimit : 60)) ApplyQuality(); ui.Tick(dt); audioDirector.Tick(clock, world, settings, rig.mode == CameraMode.Director); if (dirty && Time.unscaledTime > dirtyAt) SaveSettings();
        }
        void LateUpdate() { if (!ready) return; var o = capture.Override; int w = o.x > 0 ? o.x : Screen.width, h = o.y > 0 ? o.y : Screen.height; if (w > 0 && h > 0) world.BeforeRender(w, h); if (Application.isBatchMode && world.camera.targetTexture) world.camera.Render(); }

        // ---------------------------------------------------------------- transport
        public void TogglePlay() { if (ui.EndOpen) ui.ShowEnd(false); clock.Toggle(); audioDirector.Muted = false; }
        public void SeekTo(double t) { ui.ShowEnd(false); clock.Seek(t); } public void SeekBy(double d) => SeekTo(clock.Time + d); public void StepFrames(int n) { ui.ShowEnd(false); clock.Step(n); }
        public void SetSpeed(int i) { int old = clock.SpeedIndex; clock.SetSpeed(i); if (old != clock.SpeedIndex && clock.SpeedIndex == 0 && !settings.mute) ui.Toast(L.T("slow_audio")); } public void ToggleReverse() { clock.Reverse = !clock.Reverse; if (clock.Reverse && !settings.mute) ui.Toast(L.T("reverse_audio")); } public void ToggleLoop() { clock.Loop = !clock.Loop; settings.loop = clock.Loop; Dirty(); }
        void OnEnded() { if (rig.mode == CameraMode.Director && ui.page == Page.Film && !args.Automated && !clock.Reverse) ui.ShowEnd(true); }
        /// The film page goes to the first frame of a chapter, the others to its most telling moment and view.
        public void GoChapter(int i)
        {
            i = Mathf.Clamp(i, 0, Score.Chapters.Length - 1); var c = Score.Chapters[i]; bool play = clock.Playing; ui.ShowEnd(false); if (ui.page == Page.Film) clock.Jump(c.start); else { clock.Jump(c.hero); world.Evaluate(clock.Time); if (rig.mode != CameraMode.Director) { var s = world.shots.Evaluate((float)clock.Time, 0, out _); if (rig.mode is CameraMode.Free) rig.SetPose(s.pos, s.rot, s.fov); else { rig.SetPose(s.pos, s.rot, s.fov); } } } if (settings.keepPlaying) { if (play) clock.Play(); } else clock.Play(); ui.Invalidate();
        }
        public void StepChapter(int d) { int c = Score.ChapterAt((float)clock.Time); if (d < 0 && ui.page == Page.Film && clock.Time - Score.Chapters[c].start > 2) d = 0; GoChapter(c + d); }
        /// Pressing "watch" while the music is still being computed is remembered: the film starts by itself with its first note.
        public bool StartPending { get; private set; }
        public void StartFilm()
        {
            if (ui.WelcomeOpen && !audioDirector.Ready && !settings.mute) { StartPending = true; return; }
            StartPending = false; audioDirector.Muted = false; ui.ShowWelcome(false); ui.ShowEnd(false); clock.Loop = settings.loop; settings.welcomeSeen = true; Dirty(); rig.SetMode(CameraMode.Director, true); ui.SetPage(Page.Film); clock.SetSpeed(1.0); clock.Reverse = false; clock.Jump(0); clock.Play();
        }
        public void StartExplore() { StartPending = false; audioDirector.Muted = false; ui.ShowWelcome(false); clock.Loop = settings.loop; settings.welcomeSeen = true; Dirty(); clock.Jump(Score.Chapters[1].hero); clock.Play(); world.Evaluate(clock.Time); rig.SetMode(CameraMode.Director, true); rig.Update(default, 0, true); ui.SetPage(Page.Explore); rig.SetMode(CameraMode.Free); }

        // ---------------------------------------------------------------- viewpoints
        public void SetCamera(CameraMode m) { if (rig.SetMode(m) && m != CameraMode.Director && ui.page == Page.Film) ui.SetPage(Page.Explore); ui.Invalidate(); }
        /// The first pixels of a drag: from the film straight into free flight, without a jump of the picture.
        public void BeginLook() { if (rig.mode != CameraMode.Director) return; rig.SetMode(CameraMode.Free); if (ui.page == Page.Film) ui.SetPage(Page.Explore); }
        public void PageChanged(Page p) { if (rig == null || ui == null) return; if (p == Page.Film && rig.mode != CameraMode.Director) rig.SetMode(CameraMode.Director); }
        public void SelectCraft(int i) { rig.Select(i, rig.mode == CameraMode.Follow ? CameraMode.Follow : CameraMode.Orbit); ui.Invalidate(); } public void SelectTrack(Track t) { rig.Select(t); ui.Invalidate(); }
        public void AddBookmark() { var c = Score.Chapters[Score.ChapterAt((float)clock.Time)]; bookmarks.Add(rig.Capture(clock.Time, $"{(L.Ja ? c.ja : c.en)} {bookmarks.Items.Count + 1}")); ui.Toast(L.T("bookmark_added")); ui.Invalidate(); }
        public void GoBookmark(Bookmark b) { clock.Jump(b.time); world.Evaluate(clock.Time); rig.Apply(b); ui.Invalidate(); }

        // ---------------------------------------------------------------- photo
        public void PhotoKey() { if (ui.Photo) Shoot(); else ui.SetPhoto(true); }
        public void PhotoChanged(bool on) { if (on) { wasPlayingBeforePhoto = clock.Playing; beforePhoto = rig.mode; clock.Pause(); rig.SetMode(CameraMode.Free); rig.Photo = true; } else { rig.Photo = false; world.evBias = 0; if (beforePhoto == CameraMode.Director && ui.page == Page.Film) rig.SetMode(CameraMode.Director); if (wasPlayingBeforePhoto) clock.Play(); } }
        public void Shoot() { if (capture.Busy) return; var s = ui.PhotoSize; ui.Toast(L.T("photo_working"), 1); StartCoroutine(capture.Take(CaptureService.PhotoName(clock.Time), s.x, s.y, false, 40, (e, p) => { LastPhoto = e == null ? p : null; LastPhotoError = e; if (e == null) ui.Toast(L.T("photo_saved") + "  " + Path.GetFileName(p), 5, L.T("open_folder"), () => Application.OpenURL("file:///" + SafePath.Photos.Replace("\\", "/"))); else ui.Toast(L.T("photo_failed") + "  (" + e + ")", 6, null, null, true); })); }
        public string LastPhoto { get; private set; } public string LastPhotoError { get; private set; }

        // ---------------------------------------------------------------- look and settings
        public void SetStyle(VisualStyle s) { if (world.style == s) return; world.style = s; settings.style = s.ToString(); world.Cut(); Dirty(); }
        public void CompareStyle(bool on) { if (on == comparing) return; comparing = on; world.style = world.style == VisualStyle.Cel ? VisualStyle.Cinematic : VisualStyle.Cel; world.Cut(); }
        public void SetQuality(QualityLevel q) { quality = Quality.Presets[(int)q]; settings.quality = q.ToString(); auto.Reset(); ApplyQuality(); Dirty(); } void ApplyQuality() => world.ApplyQuality(quality, settings.autoResolution ? auto.Scale : 1);
        public void SetLanguage(bool ja) { L.Ja = ja; settings.language = ja ? "ja" : "en"; ui.Relocalise(); if (ui.Overlay == "settings") { ui.Close(); ui.Open("settings"); } Dirty(); }
        public void ToggleMute() { settings.mute = !settings.mute; Dirty(); } public void ToggleFullscreen() => SetFullscreen(!Screen.fullScreen);
        public void SetFullscreen(bool on) { if (on) Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow); else Screen.SetResolution(Mathf.Min(1600, Display.main.systemWidth * 3 / 4), Mathf.Min(900, Display.main.systemHeight * 3 / 4), FullScreenMode.Windowed); settings.display = on ? 0 : 1; Dirty(); }
        public void Dirty() { dirty = true; dirtyAt = Time.unscaledTime + 1; ui?.Rescale(); } public void SaveSettings() { dirty = false; if (!args.Automated) settings.Save(); }
        public void ApplySettings()
        {
            QualitySettings.vSyncCount = settings.vsync && !args.Automated ? 1 : 0; Application.targetFrameRate = settings.fpsLimit > 0 ? settings.fpsLimit : -1; world.shake = settings.shake; world.flash = settings.flash; var p = world.post; p.enableGrain = settings.grain; p.enableChroma = settings.chroma; p.enableVignette = settings.vignette; p.enableFlare = settings.flare; Dirty();
        }
        public void ResetSettings() { var lang = settings.language; JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new AppSettings { language = lang, welcomeSeen = true }), settings); quality = Quality.Presets[(int)QualityLevel.High]; auto.Reset(); ApplyQuality(); clock.Loop = settings.loop; SetStyle(VisualStyle.Cinematic); ApplySettings(); }
        public void Back() { if (ui.Overlay != null) ui.Close(); else if (ui.Photo) ui.SetPhoto(false); else if (ui.Hidden) ui.SetHidden(false); else if (!ui.WelcomeOpen) ui.Open("settings"); }
        public Texture2D ThumbAt(float t) { Texture2D best = null; float bd = 1e9f; foreach (var x in assets.thumbnails) { if (!x || !float.TryParse(x.name.AsSpan(x.name.LastIndexOf('_') + 1), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out float v)) continue; float d = Mathf.Abs(v / 10 - t); if (d < bd) { bd = d; best = x; } } return best; }

        public void Quit(int code) { if (settings != null && dirty) SaveSettings(); if (code != 0) Debug.Log("[App] exit code " + code + (firstError != null ? ", first error: " + firstError : "")); ready = ready && code == 0; Application.Quit(code); }
        void OnDestroy() { Application.logMessageReceived -= OnLog; ui?.Dispose(); meter?.Dispose(); world?.Dispose(); }
    }
}
