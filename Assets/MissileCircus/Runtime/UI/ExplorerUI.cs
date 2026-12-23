using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace MissileCircus
{
    public enum Page { Film, Explore, Studio }

    /// The whole interface, built from code. It never touches the show directly; every action goes through CircusApp.
    public sealed partial class ExplorerUI : IDisposable
    {
        readonly CircusApp app; readonly GameObject go; readonly PanelSettings main, hud; readonly UIDocument doc, hudDoc; readonly List<UnityEngine.Object> owned = new(); readonly VisualElement root, hudRoot, view, chrome, top, bottom, welcome, end, toasts, cams, strip, curtain; readonly Label tip; readonly Timeline timeline; readonly Label fps, line1, line2, time, chapterName, chapterTag; readonly VisualElement hudBox, loadBar; readonly Icon playIcon, muteIcon; readonly Segments pages, camSeg, speedSeg, styleSeg; readonly Button loopBtn, reverseBtn, chaptersBtn; readonly Bar volume;
        public Page page { get; private set; } = Page.Film; public bool Hidden { get; private set; } public bool Photo { get; private set; } public bool WelcomeOpen { get; private set; } float idle; Vector2 lastPointer; string tipKey; VisualElement tipFor; float tipAt; int meterVersion = -1; bool target; int shownTenth = -1, shownChapter = -1;
        /// Accumulated drag and wheel since the last frame, in logical pixels.
        public Vector2 LookDelta; public float WheelDelta; bool dragging; Vector2 dragStart; float dragDistance; public bool Dragging => dragging;
        public VisualElement Root => root; public VisualElement HudRoot => hudRoot; public string FpsText => fps.text; public bool FpsVisible => hudBox.resolvedStyle.display != DisplayStyle.None && hudBox.resolvedStyle.opacity > .5f; public string BuildText => line1.text + "\n" + line2.text;

        public ExplorerUI(CircusApp a)
        {
            app = a; go = new GameObject("UI"); Font(); PanelSettings P(string n, int order) { var p = ScriptableObject.CreateInstance<PanelSettings>(); p.name = n; p.themeStyleSheet = a.assets.theme; p.sortingOrder = order; p.scaleMode = PanelScaleMode.ConstantPixelSize; p.clearColor = false; p.clearDepthStencil = true; owned.Add(p); return p; }
            main = P("Main", 10); hud = P("Hud", 20); UIDocument D(string n, PanelSettings p) { var o = new GameObject(n); o.transform.SetParent(go.transform, false); o.SetActive(false); var d = o.AddComponent<UIDocument>(); d.panelSettings = p; o.SetActive(true); return d; } doc = D("Main", main); hudDoc = D("Hud", hud); root = Prepare(doc); hudRoot = Prepare(hudDoc); hudRoot.pickingMode = PickingMode.Ignore; Ui.Sound = s => app.audioDirector?.Ui(s);

            // ---- the viewport: everything that is not a control moves the camera
            view = new VisualElement().Cls("fill"); root.Add(view); View();
            curtain = Ui.Box("fill curtain"); root.Add(curtain); chrome = Ui.Box("fill"); root.Add(chrome);

            // ---- top
            var styleTip = new[] { "k_style", "k_style" }; pages = new Segments("pages", new[] { "film", "explore", "studio" }, 0, i => SetPage((Page)i), null, new[] { "tip_film", "tip_explore", "tip_studio" }); styleSeg = new Segments("style", new[] { "cinematic", "cel" }, app.world.style == VisualStyle.Cel ? 1 : 0, i => app.SetStyle((VisualStyle)i), null, styleTip);
            top = Ui.Box("top", new Scrim(false, .62f).Cls("fill"), Ui.Box("brand", Ui.Raw("MISSILE CIRCUS", "wordmark"), pages), Ui.Box("top-right row", styleSeg, Ui.Btn(null, Ico.Photo, "round", () => SetPhoto(true), "photo"), Ui.Btn(null, Ico.Info, "round", () => Open("about"), "info"), Ui.Btn(null, Ico.Gear, "round", () => Open("settings"), "settings"), Ui.Btn(null, Ico.Help, "round", () => Open("help"), "help"))); chrome.Add(top);

            // ---- transport
            timeline = new Timeline(app); time = Ui.Raw("", "time"); chapterName = Ui.Raw("", "ch-name"); chapterTag = Ui.Raw("", "ch-tag"); var play = Ui.Btn(null, Ico.Play, "play", app.TogglePlay, "k_play"); Ui.Tip(play, "hint_space"); playIcon = play.Q<Icon>(); var mute = Ui.Btn(null, Ico.Sound, "round small", app.ToggleMute, "mute"); muteIcon = mute.Q<Icon>(); volume = new Bar(null, 0, 1, app.settings.master, null, v => { app.settings.master = v; if (v > 0) app.settings.mute = false; app.Dirty(); }).Cls("volume");
            speedSeg = new Segments("speed", new[] { "=.03", "=.1", "=.25", "=.5", "=1", "=2" }, app.clock.SpeedIndex, app.SetSpeed, null, new[] { "speed", "speed", "speed", "speed", "speed", "speed" }); reverseBtn = Ui.Btn(null, Ico.Reverse, "round small", app.ToggleReverse, "reverse"); loopBtn = Ui.Btn(null, Ico.Loop, "round small", app.ToggleLoop, "loop"); chaptersBtn = Ui.Btn("chapters", Ico.Chapters, "pill", () => ShowStrip(!strip.ClassListContains("open")), null);
            strip = Ui.Box("strip"); Chapters(); bottom = Ui.Box("bottom", new Scrim(true, .80f).Cls("fill"), strip, timeline, Ui.Box("transport row", Ui.Box("row grow", play, Ui.Btn(null, Ico.Back, "round small", () => app.SeekBy(-1), "back1"), Ui.Btn(null, Ico.FrameBack, "round small", () => app.StepFrames(-1), "frame_back"), Ui.Btn(null, Ico.FrameFwd, "round small", () => app.StepFrames(1), "frame_fwd"), Ui.Btn(null, Ico.Fwd, "round small", () => app.SeekBy(1), "fwd1"), time, Ui.Box("ch-box", chapterName, chapterTag)), Ui.Box("row", chaptersBtn, speedSeg, reverseBtn, loopBtn, mute, volume, Ui.Btn(null, Ico.Full, "round small", app.ToggleFullscreen, "fullscreen")))); chrome.Add(bottom);

            // ---- camera modes
            camSeg = new Segments("cams", new[] { "cam_director", "cam_free", "cam_follow", "cam_orbit", "cam_trail", "cam_overview" }, 0, i => app.SetCamera((CameraMode)i), new[] { Ico.Director, Ico.Free, Ico.Follow, Ico.Orbit, Ico.Trail, Ico.Overview }, new[] { "tip_director", "tip_free", "tip_follow", "tip_orbit", "tip_trail", "tip_overview" }); for (int i = 0; i < 6; i++) camSeg[i].Add(Ui.Raw((i + 1).ToString(), "keycap")); cams = Ui.Panel("cam-panel", camSeg); chrome.Add(cams);
            BuildPanels(); toasts = Ui.Box("toasts"); root.Add(toasts); tip = Ui.Raw("", "tooltip"); root.Add(tip); welcome = Welcome(); root.Add(welcome); end = End(); root.Add(end);

            // ---- the always visible corner, on its own panel
            fps = Ui.Raw("-- FPS | -- ms", "fps"); line1 = Ui.Raw(app.report.ShortLine1, "build"); line2 = Ui.Raw(app.report.ShortLine2, "build"); hudBox = new VisualElement().Cls("hud").With(fps, line1, line2); hudBox.RegisterCallback<ClickEvent>(_ => Open("about")); hudRoot.Add(hudBox);
            loadBar = Ui.Box("load"); root.RegisterCallback<PointerMoveEvent>(e => { if (((Vector2)e.position - lastPointer).sqrMagnitude > 2) { lastPointer = e.position; Wake(); } FindTip(e.target as VisualElement); }, TrickleDown.TrickleDown); root.RegisterCallback<PointerDownEvent>(_ => { Wake(); tipFor = null; }, TrickleDown.TrickleDown);
            // With nothing focused these events start above our root, so they have to be caught at the top of each panel.
            foreach (var r in new[] { root, hudRoot }) { var peak = r.panel != null ? r.panel.visualTree : r; peak.RegisterCallback<NavigationMoveEvent>(e => { if (r == root && (e.direction is NavigationMoveEvent.Direction.Next or NavigationMoveEvent.Direction.Previous || Modal)) { Wake(); return; } if (e.target is VisualElement v && v.ClassListContains("bar")) return; e.StopImmediatePropagation(); r.focusController?.IgnoreEvent(e); }, TrickleDown.TrickleDown); }
            app.rig.Notice += k => Toast(L.T(k)); SetPage(Page.Film); Rescale(); Relocalise();
        }

        VisualElement Prepare(UIDocument d) { var r = d.rootVisualElement; r.Clear(); if (app.assets.style) r.styleSheets.Add(app.assets.style); r.Cls("root"); r.style.unityFontDefinition = FontDefinition.FromSDFFont(textFont); r.pickingMode = PickingMode.Ignore; return r; }

        FontAsset textFont, titleFont; void Font()
        {   // fonts come from Windows; nothing is shipped
            FontAsset F(params (string, string)[] names) { foreach (var (f, s) in names) { var x = FontAsset.CreateFontAsset(f, s, 72); if (x) { x.hideFlags = HideFlags.HideAndDontSave; owned.Add(x); return x; } } return null; }
            var ja = F(("Yu Gothic UI", "Semibold"), ("Yu Gothic UI", "Regular"), ("Meiryo UI", "Regular"), ("MS Gothic", "Regular")); textFont = F(("Segoe UI", "Semibold"), ("Segoe UI", "Regular"), ("Arial", "Regular")) ?? ja; titleFont = F(("Bahnschrift", "SemiLight"), ("Bahnschrift", "Light"), ("Bahnschrift", "Regular"), ("Segoe UI", "Light")) ?? textFont; if (ja) foreach (var f in new[] { textFont, titleFont }) if (f && f != ja) f.fallbackFontAssetTable = new List<FontAsset> { ja };
        }

        void View()
        {
            view.RegisterCallback<PointerDownEvent>(e => { if (e.button > 1) return; dragging = true; dragStart = e.position; dragDistance = 0; view.CapturePointer(e.pointerId); root.focusController?.focusedElement?.Blur(); });
            view.RegisterCallback<PointerMoveEvent>(e => { if (!dragging) return; Vector2 d = e.deltaPosition; float before = dragDistance; dragDistance += d.magnitude; if (dragDistance < 4) return; if (before < 4) app.BeginLook(); LookDelta += d; });
            view.RegisterCallback<PointerUpEvent>(e => { if (!dragging) return; dragging = false; view.ReleasePointer(e.pointerId); if (dragDistance < 4 && e.button == 0) { if (Overlay != null) Close(); else if (page == Page.Film && !Photo && !WelcomeOpen) app.TogglePlay(); } }); view.RegisterCallback<PointerCaptureOutEvent>(_ => dragging = false); view.RegisterCallback<WheelEvent>(e => { WheelDelta -= e.delta.y; Wake(); });
        }

        void Chapters()
        {
            strip.Clear(); for (int i = 0; i < Score.Chapters.Length; i++) { int k = i; var c = Score.Chapters[i]; var b = Ui.Btn(null, null, "card", () => { app.GoChapter(k); }); var th = Ui.Box("card-img"); var tx = app.ThumbAt(c.hero); if (tx) th.style.backgroundImage = new StyleBackground(tx); b.With(th, Ui.Box("card-line", Ui.Raw((i + 1).ToString(), "card-no"), new Label(L.Ja ? c.ja : c.en) { pickingMode = PickingMode.Ignore }.Cls("card-name")), Ui.Raw($"{Timeline.Format(c.start).Substring(0, 5)} – {Timeline.Format(c.end).Substring(0, 5)}", "card-time")); strip.Add(b); }
        }
        void ShowStrip(bool on) { strip.Set("open", on); chaptersBtn.Set("on", on); }

        VisualElement Welcome()
        {
            var w = new VisualElement().Cls("fill welcome hidden"); var title = Ui.Raw("MISSILE\nCIRCUS", "title"); title.style.unityFontDefinition = FontDefinition.FromSDFFont(titleFont); var sub = Ui.Raw("BEYOND THE SKY", "title-sub"); sub.style.unityFontDefinition = FontDefinition.FromSDFFont(titleFont);
            VisualElement Hint(string key, string text, bool loc = false) => Ui.Box("hint", loc ? Ui.Txt(key, "key") : Ui.Raw(key, "key"), Ui.Txt(text, "hint-text")); lang = new Segments("lang", new[] { "=日本語", "=English" }, L.Ja ? 0 : 1, i => app.SetLanguage(i == 0)); prep = Ui.Txt("preparing", "prep");
            w.With(new Scrim(true, .75f).Cls("fill"), Ui.Box("welcome-col", title, sub, Ui.Txt("subtitle", "lead"), Ui.Txt("intro", "intro"), Ui.Box("row welcome-actions", watch = Ui.Btn("watch", Ico.Play, "big primary", () => app.StartFilm(), null, Sound.Confirm), Ui.Btn("enter_explore", Ico.Free, "big", () => app.StartExplore(), null, Sound.Confirm)), Ui.Box("row hints", Hint("Space", "hint_space"), Hint("drag", "hint_drag", true), Hint("R", "hint_return"), Hint("F1", "hint_help"))), Ui.Box("welcome-corner row", prep, lang)); return w;
        }
        Segments lang; Label prep; Button watch; bool watchWaits;
        VisualElement End() { var e = new VisualElement().Cls("fill end hidden"); var t = Ui.Raw("MISSILE CIRCUS", "end-title"); t.style.unityFontDefinition = FontDefinition.FromSDFFont(titleFont); e.With(Ui.Box("end-col", t, Ui.Box("row", Ui.Btn("again", Ico.Loop, "big primary", () => { app.clock.Jump(0); app.StartFilm(); }, null, Sound.Confirm), Ui.Btn("enter_explore", Ico.Free, "big", () => { end.Show(false); app.GoChapter(5); SetPage(Page.Explore); }, null, Sound.Confirm)))); return e; }
        public void ShowWelcome(bool on) { WelcomeOpen = on; welcome.Show(on); chrome.Show(!on); if (on) end.Show(false); }
        public void ShowEnd(bool on) => end.Show(on); public bool EndOpen => !end.ClassListContains("hidden");

        public void SetPage(Page p) { page = p; if (pages != null) pages.Selected = (int)p; root.Set("film", p == Page.Film); root.Set("explore", p == Page.Explore); root.Set("studio", p == Page.Studio); if (p == Page.Film && Overlay != null) Close(); Wake(); app.PageChanged(p); objectsDirty = true; }
        public void SetHidden(bool on) { Hidden = on; root.Set("ui-hidden", on); if (on) { tipFor = null; Toast(L.T("ui_hidden"), 1.8f); } Wake(); }
        public void SetPhoto(bool on) { if (Photo == on) return; Photo = on; Close(); root.Set("photo", on); hudRoot.Set("photo", on); app.PhotoChanged(on); if (on) SyncPhoto(); }
        public void SetCapturing(bool on) { hudBox.Set("invisible", on); root.Set("capturing", on); }
        /// Sends both panels into a texture for captures at any size, or back to the screen.
        public void SetTarget(RenderTexture rt) { line2.text = app.report.ShortLine2; target = rt; main.targetTexture = rt; hud.targetTexture = rt; Rescale(rt ? rt.width : 0, rt ? rt.height : 0); }
        public void Wake() { idle = 0; root.RemoveFromClassList("idle"); if (!UnityEngine.Cursor.visible) UnityEngine.Cursor.visible = true; }

        int lastW, lastH; public void Rescale(int w = 0, int h = 0) { if (w == 0) { w = Screen.width; h = Screen.height; } lastW = Screen.width; lastH = Screen.height; float s = Mathf.Min(w / 1920f, h / 1080f); if (s < 1) s = Mathf.Max(s, Mathf.Min(1, s * 1.18f)); s *= app.settings.uiScale; s = Mathf.Clamp(s, .5f, Mathf.Max(.5f, Mathf.Min(w / 1240f, h / 700f))); main.scale = s; hud.scale = s; }
        public float Scale => main.scale;

        public void Toast(string text, float seconds = 2.8f, string action = null, Action act = null, bool bad = false)
        { if (toasts.childCount > 2) toasts.RemoveAt(0); var t = new VisualElement { pickingMode = act != null ? PickingMode.Position : PickingMode.Ignore }.Cls("toast" + (bad ? " bad" : "")).With(Ui.Raw(text, "toast-text")); if (act != null) t.Add(Ui.Btn(action, null, "pill", act)); toasts.Add(t); LastToast = text; t.schedule.Execute(() => t.Cls("shown")).StartingIn(16); t.schedule.Execute(() => t.RemoveFromClassList("shown")).StartingIn((long)(seconds * 1000)); t.schedule.Execute(() => t.RemoveFromHierarchy()).StartingIn((long)(seconds * 1000) + 350); }
        public string LastToast { get; private set; }

        void FindTip(VisualElement e) { while (e != null && !(e.userData is LocKey { tip: not null })) e = e.parent; if (e == tipFor) return; tipFor = e; tipKey = e != null ? ((LocKey)e.userData).tip : null; tipAt = Time.unscaledTime + .45f; tip.RemoveFromClassList("shown"); }
        void TickTip() { if (tipFor == null || Time.unscaledTime < tipAt || tip.ClassListContains("shown") || Hidden) return; tip.text = L.T(tipKey); var b = tipFor.worldBound; var r = root.worldBound; bool above = b.center.y > r.height * .5f; tip.style.left = Mathf.Clamp(b.center.x - 130, 8, r.width - 268); tip.style.top = above ? b.yMin - 42 : b.yMax + 10; tip.Cls("shown"); }

        /// Keyboard focus belongs to a control, so transport keys must not fire as well.
        public bool Typing => root.focusController?.focusedElement is VisualElement f && (f is TextField || f.GetFirstAncestorOfType<TextField>() != null || f.ClassListContains("unity-text-element--inner-input-field-component")); public bool ControlFocused => root.focusController?.focusedElement is VisualElement f && f != root && f.focusable && !f.ClassListContains("root");
        public void Relocalise() { Ui.Relocalise(root); timeline.Relocalise(); Chapters(); objectsDirty = true; shownChapter = -1; if (lang != null) lang.Selected = L.Ja ? 0 : 1; line1.text = app.report.ShortLine1; if (Overlay == "about") FillAbout(); }

        public void Tick(float dt)
        {
            if (!target && (Screen.width != lastW || Screen.height != lastH)) { Rescale(); app.meter.ResetWindow(); }
            bool quiet = page == Page.Film && app.clock.Playing && Overlay == null && !dragging && !timeline.Dragging && !strip.ClassListContains("open") && !WelcomeOpen && !Photo; idle += dt; if (quiet && idle > 2.8f && !ControlFocused) { root.AddToClassList("idle"); if (UnityEngine.Cursor.visible && Application.isFocused && !app.args.Automated) UnityEngine.Cursor.visible = false; }
            var m = app.meter; if (m.Version != meterVersion) { meterVersion = m.Version; fps.text = FrameMeter.Text(m.Fps, m.Ms) + (m.Fps is > 0 and < 30 ? "  " + L.T("low_fps") : ""); fps.Set("low", m.Fps is > 0 and < 30); line2.text = app.report.ShortLine2; if (page == Page.Studio) StudioStats(); }
            hudBox.Show(app.settings.fpsOverlay || app.args.Automated); line1.Show(app.settings.buildLine); line2.Show(app.settings.buildLine);
            int tenth = (int)(app.clock.Time * 10); if (tenth != shownTenth) { shownTenth = tenth; time.text = Timeline.Format(app.clock.Time) + "<color=#ffffff70> / 03:00</color>"; } int ch = Score.ChapterAt((float)app.clock.Time); if (ch != shownChapter) { shownChapter = ch; var c = Score.Chapters[ch]; chapterName.text = L.Ja ? c.ja : c.en; chapterTag.text = L.Ja ? c.taglineJa : c.taglineEn; for (int i = 0; i < strip.childCount; i++) strip[i].Set("on", i == ch); }
            playIcon.Kind = app.clock.Playing ? Ico.Pause : Ico.Play; muteIcon.Kind = app.settings.mute || app.settings.master <= .001f ? Ico.Mute : Ico.Sound; reverseBtn.Set("on", app.clock.Reverse); loopBtn.Set("on", app.clock.Loop); if (speedSeg.Selected != app.clock.SpeedIndex) speedSeg.Selected = app.clock.SpeedIndex; if (camSeg.Selected != (int)app.rig.mode) camSeg.Selected = (int)app.rig.mode; if (styleSeg.Selected != (int)app.world.style) styleSeg.Selected = (int)app.world.style; if (Mathf.Abs(volume.Value - app.settings.master) > 1e-4f) volume.Value = app.settings.master; root.Set("paused", !app.clock.Playing);
            timeline.Refresh(); TickTip(); TickPanels(dt); if (WelcomeOpen) { bool ready = !app.audioDirector || app.audioDirector.Ready; prep.text = ready ? L.T(app.settings.mute ? "sound_off" : "sound_on") : L.T("preparing") + "…"; if (watchWaits != app.StartPending) { watchWaits = app.StartPending; var l = watch.Q<Label>(null, "btn-text"); if (l != null) { l.userData = new LocKey { text = watchWaits ? "starting" : "watch" }; l.text = L.T(watchWaits ? "starting" : "watch"); } } }
        }
        public void Dispose() { UnityEngine.Cursor.visible = true; Ui.Sound = null; if (go) UnityEngine.Object.Destroy(go); foreach (var o in owned) UnityEngine.Object.Destroy(o); }
    }
}
