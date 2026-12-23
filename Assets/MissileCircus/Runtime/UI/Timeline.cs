using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace MissileCircus
{
    /// Three minutes at a glance: chapters, how much is in the air, the events, and a picture of every moment under the pointer.
    public sealed class Timeline : VisualElement
    {
        readonly CircusApp app; readonly float[] density = new float[361]; readonly VisualElement head, hoverLine, card, thumb; readonly Label cardTime, cardName, cardEvent; bool drag, wasPlaying; public bool Dragging => drag; double shown = -1;
        const float D = (float)DemoClock.Duration; static readonly Color Amber = new(1, .70f, .36f), Blue = new(.49f, .71f, .91f);
        public Timeline(CircusApp a)
        {
            app = a; this.Cls("timeline"); focusable = true; generateVisualContent += Draw; float mx = 1; foreach (var t in a.world.score.data.tracks) { if (!t.missile || t.rank > 1) continue; int i0 = Mathf.FloorToInt(TimeWarp.ToFilm(t.gpu.t0) * 2), i1 = Mathf.CeilToInt(TimeWarp.ToFilm(t.gpu.t1) * 2); for (int i = Mathf.Max(0, i0); i <= Mathf.Min(360, i1); i++) density[i]++; } foreach (var x in density) mx = Mathf.Max(mx, x); for (int i = 0; i < density.Length; i++) density[i] = Mathf.Sqrt(density[i] / mx);
            hoverLine = new VisualElement { pickingMode = PickingMode.Ignore }.Cls("tl-hover hidden"); head = new VisualElement { pickingMode = PickingMode.Ignore }.Cls("tl-head"); head.Add(new VisualElement { pickingMode = PickingMode.Ignore }.Cls("tl-knob")); Add(hoverLine); Add(head);
            foreach (var c in Score.Chapters) { var l = new Label(L.Ja ? c.ja : c.en) { pickingMode = PickingMode.Ignore, userData = c }.Cls("tl-chapter"); l.style.left = Length.Percent(c.start / D * 100); if (c.end - c.start < 8) l.Cls("tl-short"); Add(l); }
            card = new VisualElement { pickingMode = PickingMode.Ignore }.Cls("tl-card hidden"); thumb = new VisualElement { pickingMode = PickingMode.Ignore }.Cls("tl-thumb"); cardTime = Ui.Raw("", "tl-time"); cardName = Ui.Raw("", "tl-name"); cardEvent = Ui.Raw("", "tl-event"); card.With(thumb, Ui.Box("tl-row", cardTime, cardName), cardEvent); Add(card);
            RegisterCallback<PointerDownEvent>(e => { if (e.button != 0) return; drag = true; wasPlaying = app.clock.Playing; app.clock.Pause(); this.CapturePointer(e.pointerId); app.SeekTo(At(e.localPosition)); Hover(e.localPosition); e.StopPropagation(); }); RegisterCallback<PointerMoveEvent>(e => { if (drag) app.SeekTo(At(e.localPosition)); Hover(e.localPosition); }); RegisterCallback<PointerUpEvent>(e => { if (!drag) return; End(); this.ReleasePointer(e.pointerId); if (!contentRect.Contains(e.localPosition)) Leave(); }); RegisterCallback<PointerCaptureOutEvent>(_ => End()); RegisterCallback<PointerLeaveEvent>(_ => { if (!drag) Leave(); }); RegisterCallback<GeometryChangedEvent>(_ => { shown = -1; MarkDirtyRepaint(); });
            RegisterCallback<FocusInEvent>(_ => { if (!drag) { Hover(new Vector2((float)(app.clock.Time / D) * resolvedStyle.width, 0)); } }); RegisterCallback<FocusOutEvent>(_ => Leave()); RegisterCallback<KeyDownEvent>(e => { double d = e.keyCode == KeyCode.LeftArrow ? -1 : e.keyCode == KeyCode.RightArrow ? 1 : 0; if (d == 0) return; app.SeekTo(app.clock.Time + d); Hover(new Vector2((float)(app.clock.Time / D) * resolvedStyle.width, 0)); e.StopPropagation(); });
        }
        void End() { if (!drag) return; drag = false; if (wasPlaying && app.clock.Time < DemoClock.Duration) app.clock.Play(); Blur(); }
        double At(Vector2 p) => Mathf.Clamp01(p.x / Mathf.Max(1, resolvedStyle.width)) * D; void Leave() { card.Show(false); hoverLine.Show(false); }
        void Hover(Vector2 p)
        {
            float w = resolvedStyle.width, t = (float)At(p), x = t / D * w; card.Show(true); hoverLine.Show(true); hoverLine.style.left = x; card.style.left = Mathf.Clamp(x - 124, 0, Mathf.Max(0, w - 248)); var c = Score.Chapters[Score.ChapterAt(t)]; cardTime.text = Format(t); cardName.text = L.Ja ? c.ja : c.en; string ev = ""; foreach (var m in app.world.score.data.markers) if (Mathf.Abs(m.time - t) < 1.6f) ev = L.Ja ? m.ja : m.en; cardEvent.text = ev; cardEvent.Show(ev.Length > 0);
            var tx = app.ThumbAt(t); thumb.style.backgroundImage = tx ? new StyleBackground(tx) : new StyleBackground(StyleKeyword.None); thumb.Show(tx);
        }
        public static string Format(double t) { int m = (int)(t / 60); return $"{m:00}:{(t - m * 60).ToString("00.0", System.Globalization.CultureInfo.InvariantCulture)}"; }
        public void Refresh() { if (Math.Abs(app.clock.Time - shown) < 1e-6) return; shown = app.clock.Time; head.style.left = (float)(shown / D) * resolvedStyle.width; MarkDirtyRepaint(); }
        public void Relocalise() { this.Query<Label>(className: "tl-chapter").ForEach(l => { var c = (Chapter)l.userData; l.text = L.Ja ? c.ja : c.en; }); }
        void Draw(MeshGenerationContext g)
        {
            var p = g.painter2D; var r = contentRect; float w = r.width, h = r.height, b = h - 9, gh = h - 30; if (w < 10) return; float now = (float)app.clock.Time / D * w; void Graph(float x0, float x1, Color c) { if (x1 <= x0) return; p.fillColor = c; p.BeginPath(); p.MoveTo(new Vector2(x0, b)); int i0 = Mathf.CeilToInt(x0 / w * 360), i1 = Mathf.FloorToInt(x1 / w * 360); float Y(float x) { float q = x / w * 360; int i = Mathf.Clamp((int)q, 0, 359); return b - Mathf.Lerp(density[i], density[i + 1], q - i) * gh; } p.LineTo(new Vector2(x0, Y(x0))); for (int i = i0; i <= i1; i++) p.LineTo(new Vector2(i / 360f * w, b - density[i] * gh)); p.LineTo(new Vector2(x1, Y(x1))); p.LineTo(new Vector2(x1, b)); p.ClosePath(); p.Fill(); }
            Graph(0, now, new Color(Amber.r, Amber.g, Amber.b, .42f)); Graph(now, w, new Color(1, 1, 1, .16f)); p.lineWidth = 3; p.lineCap = LineCap.Butt; for (int i = 0; i < Score.Chapters.Length; i++) { var c = Score.Chapters[i]; float a = c.start / D * w + (i > 0 ? 1.5f : 0), e = c.end / D * w - 1.5f; p.strokeColor = new Color(1, 1, 1, .26f); p.BeginPath(); p.MoveTo(new Vector2(a, b + 1.5f)); p.LineTo(new Vector2(e, b + 1.5f)); p.Stroke(); if (now > a) { p.strokeColor = Amber; p.BeginPath(); p.MoveTo(new Vector2(a, b + 1.5f)); p.LineTo(new Vector2(Mathf.Min(e, now), b + 1.5f)); p.Stroke(); } }
            foreach (var m in app.world.score.data.markers) { float x = m.time / D * w; p.fillColor = m.time <= app.clock.Time ? Amber : Blue; float s = 2.2f + m.strength * 1.1f; p.BeginPath(); p.MoveTo(new Vector2(x, b + 1.5f - s)); p.LineTo(new Vector2(x + s, b + 1.5f)); p.LineTo(new Vector2(x, b + 1.5f + s)); p.LineTo(new Vector2(x - s, b + 1.5f)); p.ClosePath(); p.Fill(); }
        }
    }

    /// Frame time history for the studio page, with the 16.7 and 33.3 ms lines.
    public sealed class FrameGraph : VisualElement
    {
        readonly FrameMeter m; readonly float[] v = new float[240]; public FrameGraph(FrameMeter m) { this.m = m; this.Cls("graph"); generateVisualContent += Draw; pickingMode = PickingMode.Ignore; }
        void Draw(MeshGenerationContext g) { var p = g.painter2D; var r = contentRect; int n = m.Copy(v); float Y(float ms) => r.height - Mathf.Clamp01(ms / 50) * r.height; p.lineWidth = 1; foreach (float l in new[] { 16.67f, 33.33f }) { p.strokeColor = new Color(1, 1, 1, .16f); p.BeginPath(); p.MoveTo(new Vector2(0, Y(l))); p.LineTo(new Vector2(r.width, Y(l))); p.Stroke(); } if (n < 2) return; p.strokeColor = new Color(1, .70f, .36f); p.lineWidth = 1.5f; p.BeginPath(); for (int i = 0; i < n; i++) { var q = new Vector2(i / (float)(v.Length - 1) * r.width, Y(v[i])); if (i == 0) p.MoveTo(q); else p.LineTo(q); } p.Stroke(); }
    }
}
