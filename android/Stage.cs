using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;

namespace Luma;

public partial class Player
{
    /// <summary>The lyrics on their scene. Every frame is worked out from the time in the song, so a pause or a jump needs nothing special.</summary>
    internal sealed class Stage : View
    {
        readonly Player host; readonly Pen pen = new(), small = new(); readonly float dp; readonly Paint picture = new(PaintFlags.FilterBitmap);
        /// <summary>Room taken by the name of the song above and the buttons below.</summary>
        public float Above, Below;
        /// <summary>With the buttons away the lyrics may use their room.</summary>
        public bool Open { set { if (open == value) return; open = value; openFrom = Wall; Mind(); } }
        bool open; double openFrom = -9; float roof, floor;
        public Action? Tapped; public Func<Row, bool>? Chose; public bool Running;
        Dress dress; float w, h, pad; readonly GestureDetector gestures; readonly OverScroller fling;

        public Stage(Context context, Player host) : base(context)
        {
            this.host = host; dp = context.Resources!.DisplayMetrics!.Density; dress = DressOf(host.worn, host.prefs.Style); gestures = new(context, new Fingers(this)); fling = new(context); Clickable = true;
        }

        // ---- scene ---------------------------------------------------------------------------------------------
        Bitmap? scene, before; double sceneFrom; (Theme, string, Bitmap?, int, int) sceneOf, wanted;
        void Dressed()
        {
            string look = host.prefs.Style; var now = (host.worn, look, host.worn.Classic ? host.art : null, Width, Height); if (now == wanted || Width == 0 || Height == 0) return;
            if (now.worn != wanted.Item1 || look != wanted.Item2) { dress = DressOf(host.worn, look); Forget(); } wanted = now; var d = dress; var cover = now.Item3; int wide = Width, high = Height;
            _ = Make(); async Task Make()
            {
                Bitmap? made = null; try { made = await Task.Run(() => Scenery.Draw(d, look, cover, wide, high)); } catch (Exception) { /* A cover that has gone in the meantime. */ }
                if (made == null) return; if (now != wanted) { made.Recycle(); return; } before?.Recycle(); before = scene; scene = made; sceneOf = now; sceneFrom = Wall; Invalidate();
            }
        }
        void Forget() { flows.Clear(); tall = null; foreach (var x in cards.Values) x.Picture.Recycle(); cards.Clear(); Mind(); }

        protected override void OnSizeChanged(int wide, int high, int oldw, int oldh) { base.OnSizeChanged(wide, high, oldw, oldh); w = wide; h = high; pad = Math.Max(22 * dp, w * .06f); Forget(); }

        protected override void OnDraw(Canvas c)
        {
            base.OnDraw(c); if (w == 0) return; Dressed(); double wall = Wall, shown = Ease.InOut((wall - sceneFrom) / .45);
            if (scene == null) c.DrawColor(dress.Low); else { picture.Alpha = 255; if (before != null && shown < 1) { c.DrawBitmap(before, 0, 0, picture); picture.Alpha = (int)(255 * shown); } else if (before != null) { before.Recycle(); before = null; } c.DrawBitmap(scene, 0, 0, picture); }
            pen.Take(dress); small.Take(dress, "Strong"); var rows = host.Rows(); double now = host.LyricTime();
            if (rows.Length == 0) Quiet(c); else { int i = Array.FindLastIndex(rows, x => x.Time <= now); switch (host.prefs.Style) { case "Poster": Poster(c, rows, i, now); break; case "Fisheye": Fisheye(c, rows, i, now); break; default: Lines(c, rows, i, now); break; } }
            if (Running && host.playing && rows.Length > 0 || before != null || dragging || !fling.IsFinished || loose != 0 || wall - soon < 1) PostInvalidateOnAnimation();
        }
        double soon;
        /// <summary>Draws for a moment longer, also when the music stands still.</summary>
        public void Mind() { soon = Wall; Invalidate(); }

        void Quiet(Canvas c)
        {
            var (message, detail) = host.Status; if (host.title == "" && !host.demo) detail = ""; pen.Size = 27 * dp * Faces.Fit(dress.Face); var lines = Wrap(pen, message, w - pad * 2); float y = h * .44f - lines.Length * pen.Size * .55f;
            foreach (var line in lines) { pen.Write(c, line, (w - pen.Width(line)) / 2, y, dress.Ink, 1, true); y += pen.Size * 1.2f; } small.Size = 13 * dp; y += 2 * dp;
            foreach (var part in detail.Split('\n')) foreach (var line in Wrap(small, part, w - pad * 2)) { small.Write(c, line, (w - small.Width(line)) / 2, y, dress.Rest, .9, false); y += 20 * dp; }
        }
        static string[] Wrap(Pen pen, string text, float wide)
        {
            var lines = new List<string>(); string line = ""; foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries)) { string next = line == "" ? word : line + " " + word; if (line != "" && pen.Width(next) > wide) { lines.Add(line); line = word; } else line = next; } if (line != "") lines.Add(line); return lines.ToArray();
        }

        // ---- laying out words ------------------------------------------------------------------------------------
        /// <summary>Words in lines: where each begins, how wide it is and which line it is on.</summary>
        sealed record Flow(float[] X, float[] Wide, int[] Line, float[] Lines, float Size, bool Back);
        readonly Dictionary<(Row, float, float), Flow> flows = new();
        static bool Whole(string text) => text.Length > 0 && (char.IsWhiteSpace(text[^1]) || text[^1] is >= '\u2E80' and <= '\u9FFF' or '-');
        Flow Lay(Row r, float size, float wide)
        {
            if (flows.TryGetValue((r, size, wide), out var held)) return held; if (flows.Count > 900) flows.Clear(); int n = r.Words.Length; pen.Size = size; var full = r.Words.Select(x => pen.Width(x.Text)).ToArray(); var bare = r.Words.Select(x => pen.Width(x.Text.TrimEnd())).ToArray();
            // Syllables of one word stay together. The longest word decides whether the line has to be set smaller.
            var last = new int[n]; for (int i = n - 1, e = n - 1; i >= 0; i--) { if (Whole(r.Words[i].Text)) e = i; last[i] = e; } float Span(int i) { float s = bare[last[i]]; for (int k = i; k < last[i]; k++) s += full[k]; return s; } float most = 0; for (int i = 0; i < n; i++) if (i == 0 || last[i - 1] == i - 1) most = Math.Max(most, Span(i));
            if (most > wide) { var less = Lay(r, size * wide / most * .985f, wide); return flows[(r, size, wide)] = less; }
            var x = new float[n]; var line = new int[n]; var ends = new List<float> { 0 }; float at = 0; for (int i = 0; i < n; i++) { bool first = i == 0 || last[i - 1] == i - 1; if (first && at > 0 && at + Span(i) > wide) { ends.Add(0); at = 0; } x[i] = at; line[i] = ends.Count - 1; ends[^1] = at + bare[i]; at += full[i]; }
            bool back = r.Words.Any(q => q.Text.Any(ch => ch is >= '\u0590' and <= '\u08FF')); if (back) for (int i = 0; i < n; i++) x[i] = ends[line[i]] - x[i] - bare[i]; return flows[(r, size, wide)] = new(x, bare, line, ends.ToArray(), size, back);
        }
        static double Length(Row r, int j) => Math.Clamp((j + 1 < r.Words.Length ? r.Words[j + 1].Start : r.End) - r.Words[j].Start, .1, 1.3);
        /// <summary>The second singer has a colour of their own.</summary>
        Color Hue(Row r) { if (r.Voice != 1) return dress.Lit; float[] hsv = new float[3]; Color.ColorToHSV(dress.Lit, hsv); float mine = hsv[1] < .2 ? 215 : hsv[0]; float hue = new[] { 190f, 38, 328, 262 }.MaxBy(x => { float off = Math.Abs(x - mine); return Math.Min(off, 360 - off); }); var c = Color.HSVToColor([hue, .6f, 1]); return dress.Light ? Sink(c, .4) : c; }

        /// <summary>One word, filling as it is sung. Lit is how much of its brightness is left once the line has passed.</summary>
        void Word(Canvas c, Row r, int j, float x, float y, float wide, bool back, double now, double lit, double alpha, Color hi)
        {
            string text = r.Words[j].Text.TrimEnd(); double a = now - r.Words[j].Start, long_ = Length(r, j), u = Ease.Clamp(a / long_); if (lit < 1 || u < 1) pen.Write(c, text, x, y, dress.Light ? dress.Ink : Ease.Mix(dress.Ink, dress.Rest, .35), alpha * .42 * (u > 0 ? 1 - u * lit * .6 : 1), false); if (a <= 0 || lit <= 0) return;
            var ink = Ease.Mix(hi, dress.Ink, Ease.InOut((a - long_) / .6)); float over = pen.Size * .4f; bool part = u < 1; if (part) { c.Save(); float edge = back ? x + wide * (float)(1 - u) : x + wide * (float)u; if (back) c.ClipRect(edge, y - pen.Size * 1.5f, x + wide + over, y + pen.Size); else c.ClipRect(x - over, y - pen.Size * 1.5f, edge, y + pen.Size); }
            pen.Write(c, text, x, y, ink, alpha * lit, true); if (part) c.Restore();
        }

        // ---- lines -------------------------------------------------------------------------------------------------
        float[]? tall; Row[]? tallOf; float[] top = []; float loose; double looseFrom; bool dragging; readonly List<(float From, float To, Row Row)> spots = new();
        float Big => Math.Min(w * .098f, h * .105f) * Faces.Fit(dress.Face); float Second => Math.Min(w * .042f, h * .05f);
        void Measure(Row[] rows)
        {
            if (tall != null && ReferenceEquals(tallOf, rows)) return; tallOf = rows; tall = new float[rows.Length]; top = new float[rows.Length + 1]; loose = 0; small.Size = Second;
            for (int i = 0; i < rows.Length; i++) { var f = Lay(rows[i], Big, w - pad * 2); tall[i] = f.Lines.Length * f.Size * 1.14f + rows[i].Under.Sum(u => Wrap(small, u, w - pad * 2).Length) * Second * 1.32f; top[i + 1] = top[i] + tall[i] + Big * .62f; }
        }
        float Middle(int i) => top[i] + tall![i] / 2;
        void Lines(Canvas c, Row[] rows, int i, double now)
        {
            Measure(rows); int at = Math.Max(0, i); double scroll = Middle(at); for (int k = at; k > Math.Max(0, at - 5); k--) scroll += (Middle(k - 1) - Middle(k)) * Ease.Settle(now - rows[k].Time + .12, 9);
            double free = Ease.InOut((Wall - openFrom) / .4); if (!open) free = 1 - free; roof = Above * (float)(1 - .6 * free); floor = h - Below * (float)(1 - .65 * free); Loosen(); float eye = Above + (h - Above - Below) * .42f, move = eye - (float)scroll + loose; spots.Clear();
            for (int n = 0; n < rows.Length; n++)
            {
                float y0 = top[n] + move; if (y0 > h || y0 + tall![n] < 0) continue; var r = rows[n]; var f = Lay(r, Big, w - pad * 2); spots.Add((y0 - Big * .3f, y0 + tall[n] + Big * .3f, r));
                double on = n > i ? 0 : n == i ? Ease.Out((now - r.Time + .1) / .4) : 1 - Ease.InOut((now - rows[n + 1].Time) / .45), far = Math.Abs(n - at), near = n == i ? 1 : loose != 0 ? .9 : Math.Max(.32, 1 - far * .22) * (n < at ? .72 : 1); near = Ease.Lerp(near, 1, on);
                // Lines leave under the name of the song and arrive over the buttons.
                float mid = y0 + tall[n] / 2; if (near <= .01) continue;
                float scale = (float)(.94 + .06 * on), align = r.Voice == 1 ? 1 : r.Voice == 2 ? .5f : f.Back ? 1 : 0, room = w - pad * 2; c.Save(); c.Scale(scale, scale, pad + room * align, mid); pen.Size = f.Size; var hi = Hue(r);
                for (int j = 0; j < r.Words.Length; j++)
                {
                    double a = now - r.Words[j].Start; float x = pad + (room - f.Lines[f.Line[j]]) * align + f.X[j], y = y0 + (f.Line[j] + .86f) * f.Size * 1.14f; if (n == i) y -= (float)(Math.Sin(Math.PI * Ease.Clamp(a / (Length(r, j) + .25))) * f.Size * .07);
                    double seen = near * Edge(y - f.Size * .35f); if (seen > .01) Word(c, r, j, x, y, f.Wide[j], f.Back, now, n > i ? 0 : on, seen, hi);
                }
                small.Size = Second; float below = y0 + f.Lines.Length * f.Size * 1.14f + Second * 1.02f; foreach (var line in r.Under) foreach (var part in Wrap(small, line, room)) { small.Write(c, part, pad + (room - small.Width(part)) * align, below, dress.Light ? dress.Ink : Ease.Mix(dress.Rest, dress.Ink, .55), near * (.55 + .3 * on) * Edge(below - Second * .4f), false); below += Second * 1.32f; } c.Restore();
            }
            Dots(c, rows, i, now, Middle(at) + move);
        }
        double Edge(float y) => Ease.Clamp((y - roof) / (46 * dp)) * Ease.Clamp((floor - y) / (46 * dp));
        /// <summary>Three dots fill while nobody sings, so a long pause is seen to end.</summary>
        void Dots(Canvas c, Row[] rows, int i, double now, float y)
        {
            double from = i < 0 ? 0 : rows[i].Words[^1].Start + 1.5, to = i + 1 < rows.Length ? rows[i + 1].Time : 0; if (to - from < 5 || now < from || loose != 0) return; double u = Ease.Clamp((now - from) / (to - from)), shown = Ease.Clamp((now - from) / .5) * Ease.Clamp((to - now) / .4); float r = 4.5f * dp, x = w / 2 - 20 * dp, at = i < 0 ? y - tall![0] / 2 - 26 * dp : y + tall![i] / 2 + Big * .31f; using var p = new Paint(PaintFlags.AntiAlias);
            for (int n = 0; n < 3; n++) { double fill = Ease.Clamp(u * 3 - n); p.Color = Clear(dress.Lit, shown * (.25 + .75 * fill)); c.DrawCircle(x + n * 20 * dp, at, r * (float)(1 + .25 * fill), p); }
        }
        /// <summary>After reading ahead with a finger the lyrics come back by themselves.</summary>
        void Loosen()
        {
            if (fling.ComputeScrollOffset()) { loose = fling.CurrY; looseFrom = Wall; } if (dragging || loose == 0) return; double wait = Wall - looseFrom - 3; if (wait > 0) { loose *= (float)Math.Exp(-.09 - wait * .05); if (Math.Abs(loose) < 1) loose = 0; }
        }
        sealed class Fingers(Stage s) : GestureDetector.SimpleOnGestureListener
        {
            public override bool OnDown(MotionEvent e) { s.fling.ForceFinished(true); return true; }
            public override bool OnScroll(MotionEvent? e1, MotionEvent e2, float dx, float dy) { if (s.host.prefs.Style != "Lines" || s.tall is not { Length: > 0 }) return false; s.dragging = true; s.loose -= dy; s.looseFrom = Wall; s.Invalidate(); return true; }
            public override bool OnFling(MotionEvent? e1, MotionEvent e2, float vx, float vy) { if (s.host.prefs.Style != "Lines") return false; int far = (int)(s.top.Length > 0 ? s.top[^1] : 0); s.fling.Fling(0, (int)s.loose, 0, (int)vy, 0, 0, -far, far); s.Invalidate(); return true; }
            public override bool OnSingleTapUp(MotionEvent e) { if (s.host.prefs.Style == "Lines") foreach (var (from, to, row) in s.spots) if (e.GetY() >= from && e.GetY() < to && s.Chose?.Invoke(row) == true) { s.loose = 0; s.Mind(); return true; } s.PerformClick(); return true; }
        }
        public override bool OnTouchEvent(MotionEvent? e) { if (e == null) return false; if (e.Action is MotionEventActions.Up or MotionEventActions.Cancel) { dragging = false; looseFrom = Wall; } return gestures.OnTouchEvent(e) || base.OnTouchEvent(e); }
        public override bool PerformClick() { base.PerformClick(); Tapped?.Invoke(); return true; }

        // ---- poster ------------------------------------------------------------------------------------------------
        /// <summary>The word being sung as large as the screen allows, with the line under it.</summary>
        void Poster(Canvas c, Row[] rows, int i, double now)
        {
            float cy = Above + (h - Above - Below) * .44f; if (i < 0) { tall ??= [0]; Dots0(c, rows, now, cy); return; } var r = rows[i]; int j = Array.FindLastIndex(r.Words, x => x.Start <= now); if (j < 0) j = 0; double leave = 1 - Ease.Clamp((now - r.Words[^1].Start - Length(r, r.Words.Length - 1) - 2.2) / .6);
            Dots0(c, rows, now, cy, i); if (leave <= 0) return; var hi = Hue(r);
            void One(int n, double a, double gone)
            {
                string text = r.Words[n].Text.Trim(); if (dress.Face is not ("Pixel" or "Terminal")) text = text.ToUpper(); pen.Size = 100; float size = Math.Min((w - pad * 2.1f) / Math.Max(1, pen.Width(text)) * 100, Math.Min(h * .36f, w * .62f)), wide; pen.Size = size; wide = pen.Width(text); double seed = Math.Abs(Math.Sin((r.Index * 7 + n) * 12.9898) * 43758.5453) % 1 - .5;
                double pop = Ease.Spring(a + .04, 15, .5), grow = (.62 + .38 * pop + Math.Min(a, 2) * .012) * (1 - .3 * gone); c.Save(); c.Translate(w / 2, cy - (float)(gone * h * .19)); c.Rotate((float)(seed * 9 * (1 - gone))); c.Scale((float)grow, (float)grow);
                pen.Write(c, text, -wide / 2, size * .35f, gone > 0 ? dress.Ink : Ease.Mix(dress.Ink, hi, 1 - Ease.InOut((a - Length(r, n)) / .5)), Ease.Clamp((a + .06) / .08) * (1 - gone) * leave, true); c.Restore();
            }
            double age = now - r.Words[j].Start; if (j > 0) { double gone = Ease.Out((age + .04) / .3); if (gone < 1) One(j - 1, now - r.Words[j - 1].Start, gone); } One(j, age, 0);
            var f = Lay(r, Big * .5f, w - pad * 2); pen.Size = f.Size; float y0 = cy + Math.Min(h * .2f, w * .42f); for (int n = 0; n < r.Words.Length; n++) Word(c, r, n, pad + (w - pad * 2 - f.Lines[f.Line[n]]) / 2 + f.X[n], y0 + f.Line[n] * f.Size * 1.2f, f.Wide[n], f.Back, now, 1, leave, hi); Beneath(c, r, y0 + f.Lines.Length * f.Size * 1.2f + Second * .4f, leave);
        }
        void Beneath(Canvas c, Row r, float y, double alpha) { small.Size = Second; foreach (var line in r.Under) foreach (var part in Wrap(small, line, w - pad * 2)) { small.Write(c, part, (w - small.Width(part)) / 2, y, dress.Light ? dress.Ink : Ease.Mix(dress.Rest, dress.Ink, .55), alpha * .85, false); y += Second * 1.32f; } }
        void Dots0(Canvas c, Row[] rows, double now, float y, int i = -1)
        {
            double from = i < 0 ? 0 : rows[i].Words[^1].Start + 3.5, to = i + 1 < rows.Length ? rows[i + 1].Time : 0; if (to - from < 3 || now < from) return; double u = (now - from) / (to - from), shown = Ease.Clamp((now - from) / .5) * Ease.Clamp((to - now) / .4); using var p = new Paint(PaintFlags.AntiAlias); for (int n = 0; n < 3; n++) { double fill = Ease.Clamp(u * 3 - n); p.Color = Clear(dress.Lit, shown * (.25 + .75 * fill)); c.DrawCircle(w / 2 + (n - 1) * 34 * dp, y, 8 * dp * (float)(1 + .25 * fill), p); }
        }

        // ---- fisheye -----------------------------------------------------------------------------------------------
        const int Across = 18, Down = 8; readonly float[] mesh = new float[(Across + 1) * (Down + 1) * 2]; readonly Dictionary<(string, int), (Bitmap Picture, float Wide, double Used)> cards = new(); readonly Paint glass = new(PaintFlags.FilterBitmap | PaintFlags.AntiAlias);
        static readonly ColorFilter red = new PorterDuffColorFilter(Color.Rgb(255, 30, 70), PorterDuff.Mode.SrcIn!), cyan = new PorterDuffColorFilter(Color.Rgb(40, 230, 255), PorterDuff.Mode.SrcIn!);
        /// <summary>A word drawn once, to be bent anew in every frame.</summary>
        (Bitmap Picture, float Wide, double Used) Card(string text, Color ink)
        {
            var key = (text, ink.ToArgb()); if (cards.TryGetValue(key, out var held)) { cards[key] = held with { Used = Wall }; return held; }
            if (cards.Count > 24) foreach (var old in cards.OrderBy(x => x.Value.Used).Take(8).ToArray()) { cards.Remove(old.Key); old.Value.Picture.Recycle(); }
            pen.Size = 100; float wide = pen.Width(text), size = Math.Min(Math.Min(w, 1100) * .22f, 1500 / Math.Max(1, wide) * 100); pen.Size = size; wide = pen.Width(text); var made = Bitmap.CreateBitmap((int)Math.Ceiling(wide + size * .5f), (int)Math.Ceiling(size * 1.7f), Bitmap.Config.Argb8888!)!; using var c = new Canvas(made); pen.Write(c, text, size * .25f, size * 1.2f, ink, 1, true); return cards[key] = (made, wide / size, Wall);
        }
        void Fisheye(Canvas c, Row[] rows, int i, double now)
        {
            var (cx, cy, rx, ry) = Scenery.Eye(w, h); if (i < 0) { Dots0(c, rows, now, (float)cy); return; } Dots0(c, rows, now, (float)cy, i);
            int j = Math.Max(0, Array.FindLastIndex(rows[i].Words, x => x.Start <= now)); (Row Row, int Word)? Near(int d) { int row = i, word = j + d; while (word < 0) { if (--row < 0) return null; word += rows[row].Words.Length; } while (word >= rows[row].Words.Length) { word -= rows[row].Words.Length; if (++row >= rows.Length) return null; } return (rows[row], word); }
            double Age(int d) => Near(d) is { } x ? now - x.Row.Words[x.Word].Start : -1; double slide = 0; for (int d = 0; d > -5; d--) if (Near(d) != null) slide += 1 - Ease.Spring(Age(d) + .03, 15, .72); double most = ry * .62, idle = 1 - Ease.Clamp((Age(0) - 4) / .8); if (idle <= 0) return;
            for (int far = 4; far >= 0; far--) foreach (int side in far == 0 ? new[] { 0 } : [-1, 1])
            {
                int d = far * side; if (Near(d) is not { } x) continue; string text = x.Row.Words[x.Word].Text.Trim(); if (text == "") continue; double rel = d + slide, off = Math.Abs(rel), alpha = Ease.Clamp((3.6 - off) / .8) * Ease.Lerp(1, .5, Ease.Clamp(off)) * idle; if (alpha <= .01) continue;
                double a = Age(d), lit = a < 0 ? 0 : Ease.Clamp(a / .12) * (1 - Ease.Clamp(off)); var plain = Card(text, dress.Ink); double size = Math.Min(most, rx * 1.32 / Math.Max(.2, plain.Wide)) * Ease.Lerp(1, .74, Ease.Clamp(off)), y = cy + rel * ry * .62; Bend(plain.Picture, plain.Wide, size, y, cx, cy, rx, ry);
                if (lit > .3) { float split = (float)(w * (.004 + .022 * Math.Exp(-7 * a)) * lit); foreach (var (filter, way) in new[] { (red, -1), (cyan, 1) }) { glass.SetColorFilter(filter); glass.Alpha = (int)(170 * alpha); c.Save(); c.Translate(split * way, split * .3f * way); c.DrawBitmapMesh(plain.Picture, Across, Down, mesh, 0, null, 0, glass); c.Restore(); } glass.SetColorFilter(null); }
                if (lit < 1) { glass.Alpha = (int)(255 * alpha); c.DrawBitmapMesh(plain.Picture, Across, Down, mesh, 0, null, 0, glass); } if (lit > 0) { var hot = Card(text, Hue(x.Row)); glass.Alpha = (int)(255 * alpha * lit); c.DrawBitmapMesh(hot.Picture, Across, Down, mesh, 0, null, 0, glass); }
            }
            Beneath(c, rows[i], (float)Math.Min(cy + ry + Second * 2, h - Below - Second * 3), idle);
        }
        void Bend(Bitmap b, float wide, double size, double y, double cx, double cy, double rx, double ry)
        {
            double left = cx - (wide + .5) * size / 2, top = y - size * .85, across = (wide + .5) * size, down = size * 1.7; int n = 0; for (int v = 0; v <= Down; v++) for (int u = 0; u <= Across; u++) { var (x, z) = Scenery.Glass(left + across * u / Across, top + down * v / Down, cx, cy, rx, ry); mesh[n++] = (float)x; mesh[n++] = (float)z; }
        }
    }
}
