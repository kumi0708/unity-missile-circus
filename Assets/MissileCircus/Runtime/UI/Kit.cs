using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace MissileCircus
{
    public enum Ico { Play, Pause, Back, Fwd, FrameBack, FrameFwd, Loop, Reverse, Sound, Mute, Full, Photo, Info, Gear, Help, Close, Star, Chapters, Director, Free, Follow, Orbit, Trail, Overview, Trash, Check, Copy, Export, Style }

    /// Vector icons drawn with Painter2D on a 24 unit grid, so nothing is imported and every size is sharp.
    public sealed class Icon : VisualElement
    {
        Ico kind; public Ico Kind { get => kind; set { if (kind == value) return; kind = value; MarkDirtyRepaint(); } }
        public Icon(Ico k) { kind = k; AddToClassList("icon"); pickingMode = PickingMode.Ignore; generateVisualContent += Draw; RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint()); }
        void Draw(MeshGenerationContext c)
        {
            var p = c.painter2D; var r = contentRect; float s = Mathf.Min(r.width, r.height) / 24; if (s <= 0) return; var o = r.center - Vector2.one * (12 * s); Vector2 V(float x, float y) => o + new Vector2(x, y) * s; p.strokeColor = p.fillColor = resolvedStyle.color; p.lineWidth = 1.7f * s; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            void Path(bool close, bool fill, params float[] a) { p.BeginPath(); p.MoveTo(V(a[0], a[1])); for (int i = 2; i < a.Length; i += 2) p.LineTo(V(a[i], a[i + 1])); if (close) p.ClosePath(); if (fill) p.Fill(); else p.Stroke(); } void Line(params float[] a) => Path(false, false, a); void Arc(float x, float y, float rad, float a0, float a1, bool fill = false) { p.BeginPath(); p.Arc(V(x, y), rad * s, a0, a1); if (fill) p.Fill(); else p.Stroke(); }
            switch (kind)
            {
                case Ico.Play: Path(true, true, 7, 4.5f, 19.5f, 12, 7, 19.5f); break;
                case Ico.Pause: Path(true, true, 6.5f, 5, 10, 5, 10, 19, 6.5f, 19); Path(true, true, 14, 5, 17.5f, 5, 17.5f, 19, 14, 19); break;
                case Ico.Back: Path(true, true, 11.5f, 6, 4, 12, 11.5f, 18); Path(true, true, 20, 6, 12.5f, 12, 20, 18); break; case Ico.Fwd: Path(true, true, 12.5f, 6, 20, 12, 12.5f, 18); Path(true, true, 4, 6, 11.5f, 12, 4, 18); break;
                case Ico.FrameBack: Line(18, 5.5f, 18, 18.5f); Path(true, true, 14.5f, 6, 6, 12, 14.5f, 18); break; case Ico.FrameFwd: Line(6, 5.5f, 6, 18.5f); Path(true, true, 9.5f, 6, 18, 12, 9.5f, 18); break;
                case Ico.Loop: Arc(12, 12, 7, 35, 325); Path(true, true, 21, 8, 15.2f, 8.6f, 18.8f, 12.6f); break; case Ico.Reverse: Path(true, true, 17, 4.5f, 4.5f, 12, 17, 19.5f); break;
                case Ico.Sound: case Ico.Mute: Path(true, true, 3.5f, 9.5f, 7, 9.5f, 11.5f, 5.5f, 11.5f, 18.5f, 7, 14.5f, 3.5f, 14.5f); if (kind == Ico.Sound) { Arc(12, 12, 4, -42, 42); Arc(12, 12, 7.6f, -42, 42); } else { Line(15.5f, 9.5f, 20.5f, 14.5f); Line(20.5f, 9.5f, 15.5f, 14.5f); } break;
                case Ico.Full: Line(4.5f, 9, 4.5f, 4.5f, 9, 4.5f); Line(15, 4.5f, 19.5f, 4.5f, 19.5f, 9); Line(19.5f, 15, 19.5f, 19.5f, 15, 19.5f); Line(9, 19.5f, 4.5f, 19.5f, 4.5f, 15); break;
                case Ico.Photo: Path(true, false, 3.5f, 8, 7.5f, 8, 9, 5.5f, 15, 5.5f, 16.5f, 8, 20.5f, 8, 20.5f, 18.5f, 3.5f, 18.5f); Arc(12, 13, 3.4f, 0, 360); break; case Ico.Info: Arc(12, 12, 8.3f, 0, 360); Line(12, 11.3f, 12, 16.2f); Arc(12, 8, 1.1f, 0, 360, true); break; case Ico.Help: Arc(12, 12, 8.3f, 0, 360); p.BeginPath(); p.Arc(V(12, 9.6f), 2.5f * s, 180, 60); p.LineTo(V(12, 13.4f)); p.Stroke(); Arc(12, 16.4f, 1.05f, 0, 360, true); break;
                case Ico.Gear: Arc(12, 12, 3, 0, 360); Arc(12, 12, 6.3f, 0, 360); for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4 + .39f; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); p.BeginPath(); p.MoveTo(V(12 + d.x * 6.3f, 12 + d.y * 6.3f)); p.LineTo(V(12 + d.x * 9.2f, 12 + d.y * 9.2f)); p.Stroke(); } break;
                case Ico.Close: Line(6, 6, 18, 18); Line(18, 6, 6, 18); break; case Ico.Check: Line(5, 12.5f, 10, 17.5f, 19.5f, 7); break; case Ico.Star: Path(true, false, 7, 4.5f, 17, 4.5f, 17, 19.5f, 12, 15.8f, 7, 19.5f); break; case Ico.Trash: Line(5, 7, 19, 7); Path(true, false, 7, 7, 8, 19.5f, 16, 19.5f, 17, 7); Line(9.5f, 7, 10, 4.5f, 14, 4.5f, 14.5f, 7); break;
                case Ico.Chapters: Path(true, false, 3.5f, 6, 10.5f, 6, 10.5f, 11, 3.5f, 11); Path(true, false, 13.5f, 6, 20.5f, 6, 20.5f, 11, 13.5f, 11); Path(true, false, 3.5f, 14, 10.5f, 14, 10.5f, 19, 3.5f, 19); Path(true, false, 13.5f, 14, 20.5f, 14, 20.5f, 19, 13.5f, 19); break;
                case Ico.Director: Path(true, false, 3.5f, 9.5f, 20.5f, 9.5f, 20.5f, 19, 3.5f, 19); Path(true, false, 3.5f, 9.5f, 19.4f, 4.6f, 20.2f, 7.2f, 6, 11.4f); break; case Ico.Free: Line(12, 3.5f, 12, 20.5f); Line(3.5f, 12, 20.5f, 12); Line(9.6f, 5.9f, 12, 3.5f, 14.4f, 5.9f); Line(9.6f, 18.1f, 12, 20.5f, 14.4f, 18.1f); Line(5.9f, 9.6f, 3.5f, 12, 5.9f, 14.4f); Line(18.1f, 9.6f, 20.5f, 12, 18.1f, 14.4f); break;
                case Ico.Follow: Path(true, true, 12, 3.5f, 15.5f, 11, 12, 9.6f, 8.5f, 11); Line(12, 13, 12, 14.5f); Line(12, 17, 12, 18.5f); Line(8.5f, 20.5f, 12, 20.5f, 15.5f, 20.5f); break; case Ico.Orbit: Arc(12, 12, 2.4f, 0, 360, true); p.BeginPath(); for (int i = 0; i <= 40; i++) { float a = i / 40f * 6.2832f; var q = V(12 + 9 * Mathf.Cos(a), 12 + 4.4f * Mathf.Sin(a) - 1.8f * Mathf.Cos(a)); if (i == 0) p.MoveTo(q); else p.LineTo(q); } p.Stroke(); break;
                case Ico.Trail: p.BeginPath(); p.MoveTo(V(3.5f, 18.5f)); p.BezierCurveTo(V(10, 19), V(8, 8), V(17, 7)); p.Stroke(); Path(true, true, 21, 6.2f, 16, 3.8f, 16.6f, 9.8f); break; case Ico.Overview: Path(true, false, 12, 4, 20.5f, 9, 12, 14, 3.5f, 9); Line(3.5f, 14, 12, 19, 20.5f, 14); break;
                case Ico.Copy: Path(true, false, 8.5f, 8.5f, 19, 8.5f, 19, 19.5f, 8.5f, 19.5f); Line(5.5f, 15.5f, 5, 15.5f, 5, 4.5f, 15.5f, 4.5f, 15.5f, 5.5f); break; case Ico.Export: Line(12, 4, 12, 14.5f); Line(8, 10.5f, 12, 14.5f, 16, 10.5f); Line(4.5f, 15, 4.5f, 19.5f, 19.5f, 19.5f, 19.5f, 15); break; case Ico.Style: Arc(12, 12, 8, 0, 360); Arc(12, 12, 8, -90, 90, true); break;
            }
        }
    }

    public sealed class LocKey { public string text, tip; }

    /// Small building blocks. Every control works with pointer, keyboard focus and gamepad submit.
    public static class Ui
    {
        public static Action<Sound> Sound; public static T Cls<T>(this T e, string c) where T : VisualElement { foreach (var x in c.Split(' ')) if (x.Length > 0) e.AddToClassList(x); return e; }
        public static T With<T>(this T e, params VisualElement[] kids) where T : VisualElement { foreach (var k in kids) if (k != null) e.Add(k); return e; }
        public static VisualElement Box(string cls, params VisualElement[] kids) => new VisualElement { pickingMode = PickingMode.Ignore }.Cls(cls).With(kids);
        public static VisualElement Panel(string cls, params VisualElement[] kids) { var e = new VisualElement().Cls("panel " + cls).With(kids); e.RegisterCallback<WheelEvent>(v => v.StopPropagation()); return e; }
        public static Label Raw(string s, string cls) => new Label(s) { pickingMode = PickingMode.Ignore }.Cls(cls);
        public static Label Txt(string key, string cls) => new Label(L.T(key)) { pickingMode = PickingMode.Ignore, userData = new LocKey { text = key } }.Cls(cls);
        public static void Tip(VisualElement e, string key) { if (e.userData is LocKey k) k.tip = key; else e.userData = new LocKey { tip = key }; }
        /// After a click the focus is given back, so the space bar keeps meaning play and pause.
        public static Button Btn(string key, Ico? icon, string cls, Action act, string tip = null, Sound sound = MissileCircus.Sound.Select)
        {
            var b = new Button { text = "" }; b.ClearClassList(); b.Cls("btn " + cls); if (icon.HasValue) b.Add(new Icon(icon.Value)); if (key != null) { b.Add(Txt(key, "btn-text")); if (icon.HasValue) b.Cls("both"); } if (tip != null) Tip(b, tip); bool pointer = false; b.RegisterCallback<PointerDownEvent>(_ => pointer = true, TrickleDown.TrickleDown); b.clicked += () => { Sound?.Invoke(sound); act(); if (pointer) b.Blur(); pointer = false; }; return b;
        }
        public static void Set(this VisualElement e, string cls, bool on) => e.EnableInClassList(cls, on); public static void Show(this VisualElement e, bool on) => e.EnableInClassList("hidden", !on);
        public static void Relocalise(VisualElement root) { root.Query<VisualElement>().ForEach(e => { if (e is TextElement t && e.userData is LocKey { text: not null } k) t.text = L.T(k.text); }); }
    }

    public sealed class Switch : VisualElement
    {
        readonly Button b; bool v; public event Action<bool> Changed; public bool Value { get => v; set { v = value; b.Set("on", v); } }
        public Switch(string key, bool value, Action<bool> changed) { this.Cls("row switch-row"); b = Ui.Btn(null, null, "switch", () => { Value = !Value; Changed?.Invoke(Value); }, null, Sound.Tick); b.Add(new VisualElement { pickingMode = PickingMode.Ignore }.Cls("knob")); Add(Ui.Txt(key, "row-label")); Add(b); Value = value; Changed += changed; RegisterCallback<ClickEvent>(e => { if (e.target == this) { Value = !Value; Ui.Sound?.Invoke(Sound.Tick); Changed?.Invoke(Value); } }); }
    }

    public sealed class Bar : VisualElement
    {
        readonly VisualElement track, fill, knob; readonly Label num; readonly float min, max; readonly Func<float, string> fmt; float v; bool drag; public event Action<float> Changed; public float Value { get => v; set { v = Mathf.Clamp(value, min, max); Layout(); } }
        public Bar(string key, float min, float max, float value, Func<float, string> fmt, Action<float> changed, float reset = float.NaN)
        {
            this.min = min; this.max = max; this.fmt = fmt; this.Cls("row bar-row"); if (key != null) { Add(Ui.Txt(key, "row-label")); this.Cls("labelled"); } track = new VisualElement { focusable = true }.Cls("bar"); track.Add(new VisualElement { pickingMode = PickingMode.Ignore }.Cls("bar-line")); fill = new VisualElement { pickingMode = PickingMode.Ignore }.Cls("bar-fill"); knob = new VisualElement { pickingMode = PickingMode.Ignore }.Cls("bar-knob"); track.Add(fill); track.Add(knob); Add(track); num = Ui.Raw("", "row-value"); if (fmt != null) Add(num); Changed += changed;
            void At(Vector2 p) { Value = Mathf.Lerp(min, max, Mathf.Clamp01(p.x / Mathf.Max(1, track.resolvedStyle.width))); Changed?.Invoke(v); }
            track.RegisterCallback<PointerDownEvent>(e => { if (e.button != 0) return; if (e.clickCount == 2 && !float.IsNaN(reset)) { Value = reset; Changed?.Invoke(v); return; } drag = true; track.CapturePointer(e.pointerId); At(e.localPosition); e.StopPropagation(); }); track.RegisterCallback<PointerMoveEvent>(e => { if (drag) { At(e.localPosition); e.StopPropagation(); } }); track.RegisterCallback<PointerUpEvent>(e => { if (!drag) return; drag = false; track.ReleasePointer(e.pointerId); track.Blur(); Ui.Sound?.Invoke(Sound.Tick); }); track.RegisterCallback<PointerCaptureOutEvent>(_ => drag = false);
            track.RegisterCallback<KeyDownEvent>(e => { float d = e.keyCode == KeyCode.LeftArrow ? -1 : e.keyCode == KeyCode.RightArrow ? 1 : 0; if (d == 0) return; Value = v + d * (max - min) / 20; Changed?.Invoke(v); e.StopPropagation(); }); track.RegisterCallback<NavigationMoveEvent>(e => { if (e.direction is NavigationMoveEvent.Direction.Left or NavigationMoveEvent.Direction.Right) { Value = v + (e.direction == NavigationMoveEvent.Direction.Left ? -1 : 1) * (max - min) / 20; Changed?.Invoke(v); e.StopPropagation(); track.focusController?.IgnoreEvent(e); } }); Value = value;
        }
        void Layout() { float k = Mathf.InverseLerp(min, max, v) * 100; fill.style.width = Length.Percent(k); knob.style.left = Length.Percent(k); if (fmt != null) num.text = fmt(v); }
        public static string Pct(float x) => Mathf.RoundToInt(x * 100) + "%";
    }

    public sealed class Segments : VisualElement
    {
        readonly List<Button> bs = new(); int sel = -1; public event Action<int> Changed; public int Selected { get => sel; set { sel = value; for (int i = 0; i < bs.Count; i++) bs[i].Set("on", i == sel); } } public Button this[int i] => bs[i]; public int Count => bs.Count;
        public Segments(string cls, string[] keys, int selected, Action<int> changed, Ico[] icons = null, string[] tips = null) { this.Cls("segments " + cls); for (int i = 0; i < keys.Length; i++) { int k = i; var b = Ui.Btn(keys[i].StartsWith("=") ? null : keys[i], icons?[i], "seg", () => { Selected = k; Changed?.Invoke(k); }, tips?[i]); if (keys[i].StartsWith("=")) b.Add(Ui.Raw(keys[i].Substring(1), "btn-text")); bs.Add(b); Add(b); } Selected = selected; Changed += changed; }
    }

    /// A soft vertical scrim, so that text stays readable over bright clouds.
    public sealed class Scrim : VisualElement
    {
        readonly bool up; readonly float alpha; public Scrim(bool up, float a) { this.up = up; alpha = a; pickingMode = PickingMode.Ignore; generateVisualContent += Draw; }
        void Draw(MeshGenerationContext c) { const int N = 10; var r = contentRect; var m = c.Allocate((N + 1) * 2, N * 6); for (int i = 0; i <= N; i++) { float k = (float)i / N, a = up ? k : 1 - k; a = a * a * (3 - 2 * a) * alpha; var col = new Color(.012f, .018f, .032f, a); m.SetNextVertex(new Vertex { position = new Vector3(r.xMin, r.yMin + r.height * k, Vertex.nearZ), tint = col }); m.SetNextVertex(new Vertex { position = new Vector3(r.xMax, r.yMin + r.height * k, Vertex.nearZ), tint = col }); } for (int i = 0; i < N; i++) { ushort a = (ushort)(i * 2); foreach (var d in new[] { 0, 1, 2, 2, 1, 3 }) m.SetNextIndex((ushort)(a + d)); } }
    }
}
