using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace MissileCircus
{
    public sealed partial class ExplorerUI
    {
        /// Name of the open dialog, or null.
        public string Overlay { get; private set; } public bool Modal => Overlay != null || WelcomeOpen || EndOpen; readonly Dictionary<string, VisualElement> dialogs = new(); VisualElement objects, list, studio, photoBar, grid; TextField search; Segments objTabs, qualitySeg, inspectSeg, aboutTabs; Label countLabel, stats, selectedInfo; bool objectsDirty = true; float objectsAt; VisualElement aboutBody, settingsBody, helpBody; FrameGraph graph; VisualElement noise; Bar photoFov, photoEv, photoRoll; int photoSize;

        void BuildPanels()
        {
            // ---- what can be looked at
            search = new TextField { maxLength = 40 }.Cls("search"); search.RegisterValueChangedCallback(_ => objectsDirty = true); search.textEdition.placeholder = L.T("search"); objTabs = new Segments("tabs", new[] { "crafts", "trails", "bookmarks" }, 0, _ => objectsDirty = true); countLabel = Ui.Raw("", "count"); var sc = new ScrollView(ScrollViewMode.Vertical).Cls("list"); list = sc; objects = Ui.Panel("side objects", objTabs, search, countLabel, sc, Ui.Btn("add_bookmark", Ico.Star, "wide", app.AddBookmark, null, Sound.Confirm)); chrome.Add(objects);

            // ---- studio
            var w = app.world; var body = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden }.Cls("list"); Label Head(string k) => Ui.Txt(k, "head"); graph = new FrameGraph(app.meter); stats = Ui.Raw("", "stats"); selectedInfo = Ui.Raw("", "stats"); noise = Ui.Box("noise hidden"); qualitySeg = new Segments("quality", new[] { "=Low", "=Medium", "=High", "=Ultra" }, (int)app.quality.level, i => app.SetQuality((QualityLevel)i));
            var ab = Ui.Btn("compare", Ico.Style, "wide", () => { }); ab.RegisterCallback<PointerDownEvent>(_ => app.CompareStyle(true), TrickleDown.TrickleDown); ab.RegisterCallback<PointerUpEvent>(_ => app.CompareStyle(false), TrickleDown.TrickleDown); ab.RegisterCallback<PointerCaptureOutEvent>(_ => app.CompareStyle(false)); ab.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode is KeyCode.Return or KeyCode.Space) app.CompareStyle(true); }); ab.RegisterCallback<KeyUpEvent>(_ => app.CompareStyle(false)); Ui.Tip(ab, "compare_hint");
            inspectSeg = new Segments("inspect", new[] { "view_off", "view_normals", "view_uv", "view_parts", "view_panels", "view_wire", "view_section", "view_lod" }, 0, i => w.crafts.debug = i); body.With(Head("performance"), graph, stats, Head("quality"), qualitySeg, new Switch("auto_res", app.settings.autoResolution, v => { app.settings.autoResolution = v; app.Dirty(); }), ab, Head("rendering"), Layer("layer_clouds", () => w.showClouds, v => w.showClouds = v), Layer("layer_smoke", () => w.showSmoke, v => w.showSmoke = v), Layer("layer_glow", () => w.showGlow, v => w.showGlow = v), Layer("layer_crafts", () => w.crafts.showCrafts, v => w.crafts.showCrafts = v), Layer("layer_missiles", () => w.crafts.showMissiles, v => w.crafts.showMissiles = v), Layer("layer_forms", () => w.showForms, v => w.showForms = v), Layer("layer_outline", () => w.showOutline, v => w.showOutline = v), Layer("layer_paths", () => w.showPaths, v => { w.showPaths = v; legend.Show(v); }),
                legend = Legend(), Head("inspect"), inspectSeg, Layer("smoke_age", () => w.smokeAge, v => w.smokeAge = v), new Switch("noise_slice", false, v => { w.noiseSlice = v; noise.Show(v); noise.style.backgroundImage = v ? new StyleBackground(Background.FromRenderTexture(w.NoiseSlice)) : new StyleBackground(StyleKeyword.None); }), noise, Head("selected"), selectedInfo); studio = Ui.Panel("side studio-panel", body); chrome.Add(studio);

            // ---- photo
            grid = Ui.Box("fill grid hidden", Ui.Box("g v1"), Ui.Box("g v2"), Ui.Box("g h1"), Ui.Box("g h2")); root.Add(grid); photoFov = new Bar("fov", 8, 110, 50, v => $"{v:F0}°", v => app.rig.SetFov(v), 50); photoEv = new Bar("exposure", -3, 3, 0, v => v.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture), v => w.evBias = v, 0); photoRoll = new Bar("roll", -90, 90, 0, v => $"{v:F0}°", v => app.rig.SetRoll(v), 0);
            photoBar = Ui.Panel("photo-bar", Ui.Txt("photo_hint", "photo-hint"), Ui.Box("row", photoFov, photoEv, photoRoll), Ui.Box("row", new Segments("size", new[] { "=Screen", "=4K", "=8K" }, 0, i => photoSize = i), new Switch("grid", false, v => grid.Show(v)), Ui.Btn("shoot", Ico.Photo, "big primary", app.Shoot, null, Sound.Shutter), Ui.Btn(null, Ico.Close, "round", () => SetPhoto(false), "close"))); root.Add(photoBar);

            Dialog("settings", settingsBody = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden }.Cls("dialog-body")); Dialog("help", helpBody = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden }.Cls("dialog-body")); aboutBody = new ScrollView(ScrollViewMode.Vertical).Cls("dialog-body"); aboutTabs = new Segments("tabs", new[] { "about_build", "about_runtime", "about_arch", "about_content" }, 0, _ => FillAbout());
            Dialog("info", aboutBody, aboutTabs, Ui.Box("row dialog-foot", Ui.Btn("copy", Ico.Copy, "pill", () => { GUIUtility.systemCopyBuffer = app.report.ToJson(); Toast(L.T("copied")); }), Ui.Btn("export", Ico.Export, "pill", () => { var p = app.report.Export(); LastExport = p; if (p != null) Toast(L.T("exported"), 4, "open_folder", () => Application.OpenURL("file:///" + SafePath.Diagnostics.Replace("\\", "/"))); else Toast(L.T("export_failed"), 4, null, null, true); })), "about");
        }
        readonly List<(Switch sw, Func<bool> state)> layers = new(); Switch Layer(string key, Func<bool> state, Action<bool> changed) { var x = new Switch(key, state(), changed); layers.Add((x, state)); return x; }
        /// The switches of STUDIO follow the world when something else than a click has changed it.
        public void SyncStudio() { foreach (var (sw, state) in layers) sw.Value = state(); legend.Show(app.world.showPaths); inspectSeg.Selected = app.world.crafts.debug; }
        VisualElement legend; public string LastExport { get; private set; }
        public static readonly (string key, Color color, int dash)[] Styles = { ("st_direct", new(1, 1, 1), 0), ("st_arc", new(1, .72f, .35f), 1), ("st_spiral", new(.45f, .75f, 1), 2), ("st_ribbon", new(.75f, 1, .55f), 3), ("st_vapour", new(.75f, .8f, .85f), 4), ("st_craft", new(1, .45f, .75f), 5), ("st_debris", new(1, .38f, .28f), 6) };
        sealed class Dash : VisualElement { readonly int i; public Dash(int k) { i = k; this.Cls("dash"); generateVisualContent += g => { var p = g.painter2D; var r = contentRect; p.strokeColor = Styles[i].color; p.lineWidth = 2.5f; float on = new float[] { 99, 14, 7, 3, 10, 20, 2 }[i], off = new float[] { 0, 5, 4, 4, 9, 3, 7 }[i]; for (float x = 0; x < r.width; x += on + off) { p.BeginPath(); p.MoveTo(new Vector2(x, r.center.y)); p.LineTo(new Vector2(Mathf.Min(r.width, x + on), r.center.y)); p.Stroke(); } }; } }
        VisualElement Legend() { var b = Ui.Box("legend hidden", Ui.Txt("legend", "sub")); for (int i = 0; i < Styles.Length; i++) b.Add(Ui.Box("row legend-row", new Dash(i), Ui.Txt(Styles[i].key, "row-label"))); return b; }

        void Dialog(string title, VisualElement body, VisualElement tabs = null, VisualElement foot = null, string id = null)
        { id ??= title; var shade = new VisualElement().Cls("fill shade hidden"); var d = Ui.Panel("dialog dialog-" + id, Ui.Box("row dialog-head", Ui.Txt(title, "dialog-title"), Ui.Btn(null, Ico.Close, "round", Close, "close")), tabs, body, foot); shade.Add(d); shade.RegisterCallback<PointerDownEvent>(e => { if (e.target == shade) Close(); }); root.Add(shade); dialogs[id] = shade; }
        public void Open(string id) { if (Overlay == id) { Close(); return; } if (Overlay != null) Close(); if (Photo) SetPhoto(false); Overlay = id; Wake(); if (id == "about") FillAbout(); else if (id == "settings") FillSettings(); else if (id == "help") FillHelp(); dialogs[id].Show(true); dialogs[id].BringToFront(); toasts.BringToFront(); tip.BringToFront(); tipFor = null; tip.RemoveFromClassList("shown"); }
        public void Close() { if (Overlay == null) return; dialogs[Overlay].Show(false); Overlay = null; root.focusController?.focusedElement?.Blur(); app.SaveSettings(); }
        public void SelectAboutTab(int i) { aboutTabs.Selected = i; FillAbout(); }

        void FillAbout()
        {
            aboutBody.Clear(); int t = aboutTabs.Selected; if (t == 2)
            {
                aboutBody.Add(Ui.Box("flow")); var f = aboutBody[0]; for (int i = 0; i < AppReport.Flow.Length; i++) { f.Add(Ui.Box("flow-step flow-" + (i is 0 or 1 ? "cpu" : i == 6 ? "ui" : "gpu"), Ui.Raw(L.Ja ? AppReport.Flow[i].Item1 : AppReport.Flow[i].Item2, "flow-text"))); if (i < AppReport.Flow.Length - 1) f.Add(new Icon(Ico.Play).Cls("flow-arrow")); }
                foreach (var m in app.report.Architecture()) aboutBody.Add(Ui.Box("row fact", new VisualElement { pickingMode = PickingMode.Ignore }.Cls("dot " + (m.status > 0 ? "dot-on" : m.status == 0 ? "dot-off" : "dot-na")), Ui.Raw(m.name, "fact-key mod"), Ui.Raw(L.Ja ? m.ja : m.en, "fact-value"), Ui.Raw(m.status > 0 ? (L.Ja ? "動作中" : "running") : m.status == 0 ? (L.Ja ? "オフ" : "off") : "N/A", "fact-state"))); return;
            }
            foreach (var (k, v) in t == 0 ? app.report.Build() : t == 1 ? app.report.Runtime() : app.report.Content()) aboutBody.Add(Ui.Box("row fact", Ui.Raw(k, "fact-key"), Ui.Raw(v, "fact-value")));
        }

        void FillSettings()
        {
            var s = app.settings; var b = settingsBody; b.Clear(); Label H(string k) => Ui.Txt(k, "head"); void Vol(string k, Func<float> g, Action<float> set, float d) => b.Add(new Bar(k, 0, 1, g(), Bar.Pct, v => { set(v); app.Dirty(); }, d)); void Sw(string k, bool v, Action<bool> set) => b.Add(new Switch(k, v, x => { set(x); app.ApplySettings(); }));
            b.Add(H("general")); b.Add(Ui.Box("row", Ui.Txt("language", "row-label"), new Segments("compact", new[] { "=日本語", "=English" }, L.Ja ? 0 : 1, i => app.SetLanguage(i == 0)))); Sw("keep_playing", s.keepPlaying, v => s.keepPlaying = v); b.Add(new Bar("ui_scale", .75f, 1.5f, s.uiScale, Bar.Pct, v => { s.uiScale = v; app.Dirty(); }, 1)); Sw("build_line", s.buildLine, v => s.buildLine = v);
            b.Add(H("sound")); Vol("master", () => s.master, v => { s.master = v; s.mute = false; }, .8f); Vol("music", () => s.music, v => s.music = v, .85f); Vol("effects", () => s.effects, v => s.effects = v, .8f); Vol("ambience", () => s.ambience, v => s.ambience = v, .7f); Sw("spatial", s.spatialFirst, v => s.spatialFirst = v);
            b.Add(H("comfort")); Sw("calm", s.calm, v => { s.calm = v; if (v) { s.shake = 0; s.flash = .35f; s.motionBlur = false; s.chroma = false; s.horizonLock = true; } else { s.shake = 1; s.flash = 1; s.motionBlur = true; s.chroma = true; } app.ApplySettings(); FillSettings(); }); Vol("shake", () => s.shake, v => s.shake = v, 1); Vol("flash", () => s.flash, v => s.flash = v, 1); Sw("motion_blur", s.motionBlur, v => s.motionBlur = v); Sw("grain", s.grain, v => s.grain = v); Sw("chroma", s.chroma, v => s.chroma = v); Sw("vignette", s.vignette, v => s.vignette = v); Sw("flare", s.flare, v => s.flare = v);
            b.Add(H("camera")); b.Add(new Bar("mouse", .2f, 3, s.mouse, v => v.ToString("0.0", CultureInfo.InvariantCulture), v => { s.mouse = v; app.Dirty(); }, 1)); b.Add(new Bar("fly_speed", .2f, 5, s.flySpeed, v => v.ToString("0.0", CultureInfo.InvariantCulture), v => { s.flySpeed = v; app.Dirty(); }, 1)); b.Add(new Bar("smoothing", 0, 2, s.smoothing, v => v.ToString("0.0", CultureInfo.InvariantCulture), v => { s.smoothing = v; app.Dirty(); }, 1)); Sw("horizon", s.horizonLock, v => s.horizonLock = v); Sw("invert_y", s.invertY, v => s.invertY = v);
            b.Add(H("display")); b.Add(Ui.Box("row", Ui.Txt("quality", "row-label"), new Segments("compact", new[] { "=Low", "=Medium", "=High", "=Ultra" }, (int)app.quality.level, i => app.SetQuality((QualityLevel)i)))); b.Add(Ui.Box("row", Ui.Txt("display", "row-label"), new Segments("compact", new[] { "fullscreen", "windowed" }, Screen.fullScreen ? 0 : 1, i => app.SetFullscreen(i == 0)))); Sw("vsync", s.vsync, v => s.vsync = v); var lim = new[] { 0, 30, 60, 120 }; b.Add(Ui.Box("row", Ui.Txt("fps_limit", "row-label"), new Segments("compact", new[] { "unlimited", "=30", "=60", "=120" }, Array.IndexOf(lim, s.fpsLimit), i => { s.fpsLimit = lim[i]; app.ApplySettings(); })));
            b.Add(Ui.Box("row dialog-foot", Ui.Btn("reset", Ico.Loop, "pill", () => { app.ResetSettings(); FillSettings(); Toast(L.T("reset_done")); }), Ui.Btn("quit", Ico.Close, "pill", () => app.Quit(0))));
        }

        void FillHelp()
        {
            helpBody.Clear(); VisualElement Row(string k, params string[] keys) { var r = Ui.Box("row fact", Ui.Txt(k, "fact-key wide")); var h = Ui.Box("row keys"); foreach (var x in keys) h.Add(L.Table.ContainsKey(x) ? Ui.Txt(x, "key") : Ui.Raw(x, "key")); r.Add(h); return r; }
            helpBody.With(Ui.Box("cols", Ui.Box("col", Ui.Txt("keyboard", "head"), Row("hint_space", "Space"), Row("k_frame", "←", "→"), Row("k_sec", "Shift", "←", "→"), Row("k_five", "Ctrl", "←", "→"), Row("k_chapter", "[", "]"), Row("k_speed", "-", "+"), Row("reverse", "Backspace"), Row("k_modes", "1", "–", "6"), Row("k_director", "R"), Row("k_move", "W", "A", "S", "D"), Row("k_updown", "Q", "E"), Row("k_fast", "Shift", "Ctrl"), Row("k_look", "drag"), Row("k_zoom", "wheel")),
                Ui.Box("col", Ui.Raw(" ", "head spacer"), Row("k_photo", "P"), Row("k_bookmark", "B"), Row("k_style", "C"), Row("k_ui", "H"), Row("k_mute", "M"), Row("k_full", "F11"), Row("k_help", "F1"), Row("k_back", "Esc"), Ui.Txt("gamepad", "head"), Row("k_move", "lstick"), Row("k_look", "rstick"), Row("k_updown", "LT", "RT"), Row("k_chapter", "LB", "RB"), Row("hint_space", "A"), Row("k_director", "Y"), Row("k_modes", "X"), Row("k_photo", "View"), Row("k_help", "Menu"))));
        }

        void SyncPhoto() { photoFov.Value = app.rig.Fov; photoEv.Value = app.world.evBias; photoRoll.Value = app.rig.Roll; }
        public Vector2Int PhotoSize { get { if (photoSize == 0) return new(Screen.width, Screen.height); float a = Mathf.Clamp(Screen.width / (float)Screen.height, 1, 3); int w = photoSize == 1 ? 3840 : 7680; return new(w, Mathf.RoundToInt(w / a)); } }
        public void SetPhotoSize(int i) => photoSize = i;

        static string KindName(CraftKind k) => L.T(k switch { CraftKind.Hero => "hero", CraftKind.Rival => "rival", CraftKind.Escort => "escort", CraftKind.Heavy => "heavy", _ => "drone" });
        struct Item { public string a, b; public bool on, sel; public float d; public Action act, del; public Ico icon; }
        void FillObjects()
        {
            search.textEdition.placeholder = L.T("search"); var w = app.world; string q = search.value?.Trim() ?? ""; var items = new List<Item>(); var cam = app.rig.position; bool Match(string s) => q.Length == 0 || s.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0; string Dist(float d) => d < 1000 ? $"{d:F0} m" : (d / 1000).ToString("0.0", CultureInfo.InvariantCulture) + " km"; string empty = "no_match";
            if (objTabs.Selected == 0) for (int i = 0; i < w.score.crafts.Count; i++) { int k = i; var c = w.score.crafts[i]; var p = c.Pose(w.world); if (!Match(c.name + " " + KindName(c.kind))) continue; float d = (p.position - cam).magnitude; items.Add(new Item { a = c.name, b = p.visible ? KindName(c.kind) + "  " + Dist(d) : L.T("not_in_scene"), on = p.visible, d = p.visible ? d : 1e9f, sel = app.rig.craft == i && app.rig.mode is CameraMode.Follow or CameraMode.Orbit && app.rig.craft == i, icon = Ico.Follow, act = () => app.SelectCraft(k) }); }
            else if (objTabs.Selected == 1) { var groups = new Dictionary<string, (int n, Track best, float d)>(); foreach (var t in w.score.data.tracks) { if (t.gpu.t0 > w.world) break; if (w.world >= t.gpu.t1 || !t.missile || t.rank >= app.quality.rank) continue; CraftRenderer.Sample(w.score.data, t, w.world, out var p, out _, out _); float d = (p - cam).magnitude; string key = string.IsNullOrEmpty(t.label) ? "光跡|Trail" : t.label; groups.TryGetValue(key, out var g); if (g.best == null || d < g.d) { g.best = t; g.d = d; } g.n++; groups[key] = g; } foreach (var g in groups) { var nm = g.Key.Split('|')[L.Ja ? 0 : 1]; if (!Match(nm)) continue; var tr = g.Value.best; items.Add(new Item { a = nm, b = $"{g.Value.n}{L.T("count_unit")}  {Dist(g.Value.d)}", on = true, d = g.Value.d, sel = app.rig.mode == CameraMode.Trail && app.rig.track != null && app.rig.track.label == tr.label, icon = Ico.Trail, act = () => app.SelectTrack(tr) }); } if (groups.Count == 0) empty = "none_flying"; }
            else { foreach (var b in app.bookmarks.Items) { var bm = b; if (Match(b.name)) items.Add(new Item { a = b.name, b = Timeline.Format(b.time) + "  " + L.T("cam_" + ((CameraMode)b.mode).ToString().ToLowerInvariant()), on = true, d = (float)b.time, icon = Ico.Star, act = () => app.GoBookmark(bm), del = () => { app.bookmarks.Remove(bm); objectsDirty = true; } }); } if (app.bookmarks.Items.Count == 0) empty = "no_bookmarks"; }
            if (objTabs.Selected != 2) items.Sort((x, y) => x.d.CompareTo(y.d)); countLabel.text = objTabs.Selected == 1 ? $"{w.crafts.MissilesActive} {L.T("flying")}" : objTabs.Selected == 0 ? L.T("nearest") : ""; countLabel.Show(countLabel.text.Length > 0);
            var scroll = ((ScrollView)list).scrollOffset; list.Clear(); if (items.Count == 0) list.Add(Ui.Raw(L.T(empty), "empty")); foreach (var it in items) { var b = Ui.Btn(null, it.icon, "item" + (it.on ? "" : " off") + (it.sel ? " on" : ""), it.act); b.Add(Ui.Box("item-text", Ui.Raw(it.a, "item-a"), Ui.Raw(it.b, "item-b"))); if (it.del != null) b.Add(Ui.Btn(null, Ico.Trash, "round tiny", it.del)); list.Add(b); } ((ScrollView)list).scrollOffset = scroll;
        }

        void StudioStats()
        {
            var m = app.meter; m.UpdatePercentiles(); var w = app.world; var c = w.sky.Size; var s = w.smoke.Size; string F(double v) => double.IsNaN(v) ? "N/A" : v.ToString("0.0", CultureInfo.InvariantCulture); string N(long v) => v < 0 ? "N/A" : v.ToString("N0", CultureInfo.InvariantCulture); long vram = UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver(); bool j = L.Ja;
            stats.text = $"<b>{F(m.Fps)}</b> FPS   {F(m.Ms)} ms\nCPU {F(m.CpuMs)} ms   GPU {F(m.GpuMs)} ms\n1% low {F(m.Low1)}   p95 {F(m.P95)} ms\n{(j ? "煙" : "Smoke")} {N(w.smoke.DrawnPuffs)} / {N(w.smoke.LiveEstimate)}   {(j ? "軌跡" : "Trails")} {w.crafts.MissilesDrawn} / {w.crafts.MissilesActive}\n{(j ? "描画" : "Draws")} {N(m.DrawCalls)}   VRAM {(vram > 0 ? (vram / 1048576f).ToString("N0", CultureInfo.InvariantCulture) + " MB" : "N/A")}\n{(j ? "雲" : "Clouds")} {c.x}×{c.y}   {(j ? "煙" : "Smoke")} {s.x}×{s.y}\n{(j ? "イベント総数" : "Events")} {N(w.score.data.smokeEvents)}";
            var t = app.rig.track; selectedInfo.text = app.rig.mode == CameraMode.Trail && t != null ? $"ID {t.id}   {(string.IsNullOrEmpty(t.label) ? "—" : t.label.Split('|')[j ? 0 : 1])}\n{Timeline.Format(TimeWarp.ToFilm(t.gpu.t0))} – {Timeline.Format(TimeWarp.ToFilm(t.gpu.t1))}   {L.T(Styles[t.gpu.style].key)}\n{(j ? "いま" : "now")} {Timeline.Format(app.clock.Time)}" : app.rig.mode is CameraMode.Follow or CameraMode.Orbit ? $"{w.score.crafts[app.rig.craft].name}   {KindName(w.score.crafts[app.rig.craft].kind)}\n{(w.score.crafts[app.rig.craft].Pose(w.world).velocity.magnitude):F0} m/s" : L.T("none");
        }
        void TickPanels(float dt)
        {
            objectsAt -= dt; if (page == Page.Explore && !Hidden && (objectsDirty || objectsAt <= 0) && !(objectsAt <= 0 && !objectsDirty && ControlFocused)) { objectsDirty = false; objectsAt = 1; FillObjects(); } if (page == Page.Studio) graph.MarkDirtyRepaint(); if (qualitySeg.Selected != (int)app.quality.level) qualitySeg.Selected = (int)app.quality.level; if (page != Page.Studio && app.world.crafts.debug != 0) { app.world.crafts.debug = 0; inspectSeg.Selected = 0; }
        }
        public void Invalidate() => objectsDirty = true;
    }
}
