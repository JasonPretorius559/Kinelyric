using System;
using System.Collections.Generic;
using System.Linq;
using Android.App;
using Android.Graphics;

namespace Luma;

static partial class Ease
{
    public static Color Mix(Color a, Color b, double t) { t = Clamp(t); return Color.Rgb((int)Lerp(a.R, b.R, t), (int)Lerp(a.G, b.G, t), (int)Lerp(a.B, b.B, t)); }
}

public partial class Player
{
    internal static Color Shade(string hex) { int v = Convert.ToInt32(hex.TrimStart('#'), 16); return Color.Rgb(v >> 16 & 255, v >> 8 & 255, v & 255); }
    internal static double Glow(Color c) => (.3 * c.R + .59 * c.G + .11 * c.B) / 255;
    internal static Color Lift(Color c, double least) { for (int n = 0; n < 30 && Glow(c) < least; n++) c = Ease.Mix(c, Color.White, .1); return c; }
    internal static Color Sink(Color c, double most) { for (int n = 0; n < 30 && Glow(c) > most; n++) c = Ease.Mix(c, Color.Black, .1); return c; }
    internal static Color Clear(Color c, double alpha) => Color.Argb((int)(Ease.Clamp(alpha) * 255), c.R, c.G, c.B);

    /// <summary>What a theme makes of one look.</summary>
    internal sealed record Dress(Color Low, Color Mid, Color Deep, Color Ink, Color Lit, Color Rest, string Face, string Finish, string Pattern, bool Light, bool Classic);
    internal static Dress DressOf(Theme t, string look)
    {
        // Cybersigil gives every look lettering and a colour of its own, as on Windows.
        if (t.Name == "Cybersigil") { var (face, metal, card, lit) = look switch { "Poster" => ("Brush", false, "0E0506", "FF2A3D"), "Fisheye" => ("Blade", true, "07080B", "B8FF2E"), _ => ("Blade", true, "0A0B0E", "B8FF2E") }; return new(Shade(card), Ease.Mix(Color.Black, Shade(lit), .36), Shade("030304"), Shade(t.Ink), Shade(lit), Shade(t.Rest), face, metal ? "Chrome" : "", t.Pattern, false, false); }
        bool light = t.Light; Color ink = Shade(t.Ink), hi = Shade(t.Lit), rest = Shade(t.Rest); if (!light) (ink, hi, rest) = (Lift(ink, .72), Lift(hi, .42), Lift(rest, .5));
        return new(Shade(t.Tones[0]), Shade(t.Tones[1]), Shade(t.Tones[2]), ink, hi, rest, t.Face, t.Finish, t.Pattern, light, t.Classic);
    }
}

/// <summary>The lettering that travels inside the app. Android fills in the scripts a face lacks.</summary>
static class Faces
{
    static readonly Dictionary<string, string> files = new()
    {
        ["Inter"] = "Inter-700", ["Text"] = "Inter-500", ["Strong"] = "Inter-600", ["Blade"] = "NewRocker-Regular", ["Spray"] = "SedgwickAveDisplay-Regular", ["Brush"] = "ProtestRevolution-Regular", ["Drip"] = "RubikWetPaint-Regular", ["Abril"] = "AbrilFatface-Regular", ["Audio"] = "Audiowide-Regular", ["Comic"] = "Bangers-Regular",
        ["Stencil"] = "BlackOpsOne-Regular", ["Bungee"] = "Bungee-Regular", ["Creepster"] = "Creepster-Regular", ["Typewriter"] = "CutiveMono-Regular", ["Jacquard"] = "Jacquard24-Regular", ["Knewave"] = "Knewave-Regular", ["Chunky"] = "LilitaOne-Regular", ["Limelight"] = "Limelight-Regular",
        ["Metal"] = "MetalMania-Regular", ["Script"] = "Pacifico-Regular", ["Pirata"] = "PirataOne-Regular", ["Pixel"] = "PressStart2P-Regular", ["Righteous"] = "Righteous-Regular", ["Glitch"] = "RubikGlitch-Regular", ["Western"] = "Rye-Regular", ["Shrikhand"] = "Shrikhand-Regular", ["Terminal"] = "VT323-Regular"
    };
    static readonly Dictionary<string, Typeface> made = new(); static readonly Dictionary<string, float> fits = new();
    public static bool Known(string name) => files.ContainsKey(name);
    public static Typeface Of(string name) => made.TryGetValue(name, out var t) ? t : made[name] = Typeface.CreateFromAsset(Application.Context.Assets, "fonts/" + files.GetValueOrDefault(name, "Inter-700") + ".ttf")!;
    /// <summary>How much larger or smaller a face should be set to take the room Inter takes.</summary>
    public static float Fit(string name)
    {
        if (fits.TryGetValue(name, out float f)) return f; using var p = new Paint { TextSize = 100 }; const string text = "Keep the music close"; p.SetTypeface(Of("Inter")); float plain = p.MeasureText(text); p.SetTypeface(Of(name)); return fits[name] = Math.Clamp(plain / p.MeasureText(text), .56f, 1.24f);
    }
}

/// <summary>Letters in the colour and finish of the theme.</summary>
sealed class Pen
{
    readonly Paint paint = new(PaintFlags.AntiAlias | PaintFlags.SubpixelText) { }; readonly Dictionary<(int, int, bool), LinearGradient> metals = new(); readonly Matrix place = new(); Player.Dress dress = null!; float size;
    public void Take(Player.Dress d, string? face = null) { if (!ReferenceEquals(dress, d)) { metals.Clear(); dress = d; } paint.SetTypeface(Faces.Of(face ?? d.Face)); }
    public float Size { set { if (size != value) paint.TextSize = size = value; } get => size; }
    public float Width(string text) => paint.MeasureText(text);
    public Color Second => Player.Lift(dress.Mid, dress.Light ? 0 : .3);
    void Plain(Canvas c, string text, float x, float y, Color ink, double alpha) { paint.Color = Player.Clear(ink, alpha); c.DrawText(text, x, y, paint); }
    /// <summary>Bright letters wear the finish, resting ones are plain.</summary>
    public void Write(Canvas c, string text, float x, float y, Color ink, double alpha, bool finish)
    {
        if (alpha <= .004) return; if (!finish) { Plain(c, text, x, y, ink, alpha); return; }
        switch (dress.Finish)
        {
            case "Chrome": case "Fade":
                paint.SetShader(Metal(ink, dress.Finish == "Chrome", y)); paint.Color = Player.Clear(Color.White, alpha); c.DrawText(text, x, y, paint); paint.SetShader(null); return;
            case "Neon": paint.SetShadowLayer(size * .32f, 0, 0, Player.Clear(ink, .85 * alpha)); Plain(c, text, x, y, Ease.Mix(ink, Color.White, .45), alpha); paint.ClearShadowLayer(); return;
            case "Pop": var night = Player.Glow(ink) < .35 ? Color.White : Ease.Mix(dress.Deep, Color.Black, .6); for (int n = 3; n > 0; n--) Plain(c, text, x + size * .022f * n, y + size * .022f * n, night, alpha); break;
            case "Echo": for (int n = 3; n > 0; n--) Plain(c, text, x, y + size * .06f * n, Ease.Mix(ink, Second, .3 * n), alpha * (.5 - n * .1)); break;
            case "Glitch": Plain(c, text, x - size * .03f, y, Color.Rgb(255, 30, 90), alpha * .75); Plain(c, text, x + size * .03f, y + size * .012f, Color.Rgb(30, 230, 255), alpha * .75); break;
            case "Riso": Plain(c, text, x + size * .035f, y + size * .03f, dress.Lit, alpha * .55); break;
        }
        Plain(c, text, x, y, ink, alpha);
    }
    /// <summary>Polished steel in any colour: a bright top, a dark horizon and a second light under it. Fade runs down into the glow of the theme.</summary>
    LinearGradient Metal(Color ink, bool chrome, float y)
    {
        // Colours glide while a word is sung. A few steps look the same and are made once.
        ink = Color.Rgb(ink.R & 0xF0, ink.G & 0xF0, ink.B & 0xF0); var key = (ink.ToArgb(), 0, chrome);
        if (!metals.TryGetValue(key, out var made))
        {
            if (metals.Count > 60) metals.Clear(); Color S(Color to, double k) => Ease.Mix(ink, to, k);
            made = metals[key] = chrome ? new(0, 0, .1f, 1, [S(Color.White, .85), S(Color.White, .1), S(Color.Black, .34), S(Color.White, .9), S(Color.Black, .1), S(Color.Black, .38)], [0, .34f, .53f, .58f, .8f, 1], Shader.TileMode.Clamp!) : new(0, 0, 0, 1, [ink, ink, Ease.Mix(ink, Second, .75)], [0, .25f, 1], Shader.TileMode.Clamp!);
        }
        place.SetScale(size, size * .95f); place.PostTranslate(0, y - size * .75f); made.SetLocalMatrix(place); return made;
    }
}

/// <summary>The still scene behind the lyrics: the colours and pattern of the theme, or the cover out of focus. Drawn once and then only shown.</summary>
static class Scenery
{
    readonly record struct P(double X, double Y) { public static P operator +(P a, P b) => new(a.X + b.X, a.Y + b.Y); public static P operator -(P a, P b) => new(a.X - b.X, a.Y - b.Y); public static P operator *(P a, double k) => new(a.X * k, a.Y * k); public double Length => Math.Sqrt(X * X + Y * Y); }

    public static Bitmap Draw(Player.Dress d, string look, Bitmap? cover, int w, int h)
    {
        var made = Bitmap.CreateBitmap(w, h, Bitmap.Config.Argb8888!)!; using var c = new Canvas(made); using var p = new Paint(PaintFlags.AntiAlias | PaintFlags.FilterBitmap | PaintFlags.Dither); c.DrawColor(d.Low);
        if (cover != null && d.Classic)
        {
            using var soft = cover.GetConfig() == Bitmap.Config.Hardware ? cover.Copy(Bitmap.Config.Argb8888!, false)! : null; using var tiny = Bitmap.CreateScaledBitmap(soft ?? cover, 6, 8, true)!; using var small = Bitmap.CreateScaledBitmap(tiny, 48, 64, true)!;
            c.DrawBitmap(small, null, new RectF(-w * .1f, -h * .1f, w * 1.1f, h * 1.1f), p); c.DrawColor(Color.Argb(96, 0, 0, 0)); return made;
        }
        float far = Math.Max(w, h);
        p.SetShader(new RadialGradient(w * .88f, h * .08f, far * .62f, [Ease.Mix(d.Low, d.Mid, .82), Ease.Mix(d.Low, d.Mid, .35), Player.Clear(d.Low, 0)], [0, .5f, 1], Shader.TileMode.Clamp!)); c.DrawRect(0, 0, w, h, p);
        p.SetShader(new LinearGradient(0, h * .55f, 0, h, Player.Clear(d.Deep, 0), Player.Clear(d.Deep, .85), Shader.TileMode.Clamp!)); c.DrawRect(0, 0, w, h, p); p.SetShader(null);
        if (look == "Fisheye") { Wires(c, p, d, w, h); return made; }
        if (d.Pattern == "") return made;
        if (d.Pattern == "Sigil")
        {
            // Tall on a phone held upright.
            using var figure = Sigil(look == "Poster" ? 41 : 40, h > w); using var m = new Matrix(); float k = h > w ? Math.Min(h * .8f / 200, w * 1.5f / 100) : Math.Min(w * .92f / 200, h * 1.2f / 100); m.SetScale(k, k); m.PostTranslate(w / 2f, h * .46f); figure.Transform(m);
            p.SetShader(new LinearGradient(0, 0, 0, h, [Steel(1), Steel(.35), Steel(.9), Steel(.25)], [0, .42f, .55f, 1], Shader.TileMode.Clamp!)); c.DrawPath(figure, p); return made; Color Steel(double a) => Color.Argb((int)(255 * .17 * a), 214, 224, 236);
        }
        string kind = d.Pattern; double strength = (kind is "Stars" or "Snow" ? .55 : kind is "Splat" or "Petals" or "Leaves" ? .2 : kind is "Rule" or "Plan" ? .24 : kind == "Scan" ? .09 : .13) * (d.Light ? .8 : 1); p.Color = Player.Clear(d.Lit, strength);
        // The patterns are drawn on a field 320 by 180, which fills the screen from its lower middle.
        float s = Math.Max(w / 320f, h / 180f), focus = kind is "Sun" ? 214 : kind == "Rays" ? 235 : 160; if (h > w && kind is not ("Rays" or "Stripes" or "Check")) { s = kind == "Sun" ? w / 130f : Math.Max(w / 190f, h / 360f); }
        c.Save(); if (h > w && kind == "Sun") { c.Translate(w / 2f - focus * s, h * .62f - 118 * s); c.Scale(s, s); } else if (h > w && s * 180 < h) { c.Scale(s, s); using var again = Pattern(kind); for (float y = 0; y < h / s; y += 180) { c.DrawPath(again, p); c.Translate(0, 180); } c.Restore(); return made; } else { c.Translate(w / 2f - focus * s, h - 180 * s); c.Scale(s, s); }
        using var path = Pattern(kind); c.DrawPath(path, p); c.Restore(); return made;
    }

    /// <summary>The lens of the fisheye: the middle swells and everything near the edge is squeezed around it.</summary>
    public static (double X, double Y) Glass(double px, double py, double cx, double cy, double rx, double ry)
    {
        const double power = 2.4; double x = (px - cx) / rx, y = (py - cy) / ry, d = Math.Sqrt(x * x + y * y); if (d < 1e-4) return (px, py); double g = Math.Atan(power * d) / Math.Atan(power) / d; return (cx + x * g * rx, cy + y * g * ry);
    }
    public static (double Cx, double Cy, double Rx, double Ry) Eye(double w, double h) => (w / 2, h * .46, Math.Min(w * .5, h * .62), Math.Min(h * .5, w * .86));
    static void Wires(Canvas c, Paint p, Player.Dress d, int w, int h)
    {
        var (cx, cy, rx, ry) = Eye(w, h); p.SetStyle(Paint.Style.Stroke); p.StrokeWidth = Math.Max(1.5f, w * .0022f); p.Color = Player.Clear(d.Ink, .15);
        using var wires = new Path(); void Strip(bool down, double at) { for (int i = 0; i <= 60; i++) { double u = -2.6 + 5.2 * i / 60, x = down ? at : u, y = down ? u : at; var (gx, gy) = Glass(cx + x * rx, cy + y * ry, cx, cy, rx, ry); if (i == 0) wires.MoveTo((float)gx, (float)gy); else wires.LineTo((float)gx, (float)gy); } }
        for (int i = -10; i <= 10; i++) { Strip(true, i * .24); Strip(false, i * .24); } c.DrawPath(wires, p); p.SetStyle(Paint.Style.Fill);
        if (d.Pattern != "Sigil") return; using var mark = Sigil(44, h > w); using var m = new Matrix(); float k = (float)(ry * 1.8 / 200); m.SetScale(k, k); m.PostTranslate((float)cx, (float)cy); mark.Transform(m); p.Color = Player.Clear(d.Lit, .12); c.DrawPath(mark, p);
    }

    /// <summary>Mirrored, thorned linework about 200 units long around zero.</summary>
    static Path Sigil(int seed, bool tall)
    {
        var random = new Random(seed * 7919 + (tall ? 5 : 1)); double R(double a, double b) => a + (b - a) * random.NextDouble(); var o = new Path();
        void Blade(P a, P b, double bend, double thick)
        {
            foreach (int side in new[] { 1, -1 }) { P T(P p) => tall ? new(p.Y * side, p.X - 50) : new(p.X * side, p.Y); void Q(P m, P e) { m = T(m); e = T(e); o.QuadTo((float)m.X, (float)m.Y, (float)e.X, (float)e.Y); } P v = b - a, n = new P(-v.Y, v.X) * (1 / Math.Max(1, v.Length)), mid = a + v * .42, from = T(a); o.MoveTo((float)from.X, (float)from.Y); Q(mid + n * (bend + thick), b); Q(mid + n * (bend - thick), a); o.Close(); }
        }
        double lean = R(-7, 7); Blade(new(-3, 0), new(100, lean), R(-9, 9), R(2.2, 3.4)); Blade(new(14, 0), new(R(70, 88), -lean * 1.6), R(-12, 12), 1.5);
        for (int i = 0; i < 5; i++) { double x = R(6, 60); foreach (int up in new[] { -1, 1 }) Blade(new(x, 0), new(x + R(16, 42), up * R(5, 22)), up * R(-3, 0), R(.7, 1.3)); }
        int hooks = random.Next(4, 7);
        for (int i = 0; i < hooks; i++)
        {
            double x = 4 + i * 74.0 / hooks + R(-3, 3), reach = R(18, 40) * (1 - i * .09), sweep = R(8, 30);
            foreach (int up in new[] { -1, 1 })
            {
                P from = new(x, 0), tip = new(x + sweep, up * reach); double bend = up * R(4, 11); Blade(from, tip, bend, R(1.3, 2.4));
                Blade(tip - new P(2, up * 2), new(tip.X + R(12, 34), tip.Y + up * R(5, 16)), up * R(-5, -1.5), R(.8, 1.4)); Blade(tip, new(tip.X - R(4, 9), tip.Y + up * R(6, 14)), up * R(-1.5, 1.5), R(.6, 1)); var on = from + (tip - from) * .55 + new P(-up * bend * .2, 0);
                Blade(on, new(on.X + R(7, 15), on.Y + up * R(-8, 5)), R(-2, 2), R(.7, 1.3)); if (R(0, 1) > .4) Blade(on, new(on.X - R(5, 10), on.Y + up * R(3, 9)), R(-2, 2), R(.6, 1.1));
            }
        }
        Blade(new(0, -R(34, 46)), new(0, R(34, 46)), 0, R(2.4, 3.6)); foreach (int up in new[] { -1, 1 }) { Blade(new(1, up * 6), new(R(9, 20), up * R(34, 47)), up * R(-3, 2), 1.3); Blade(new(1, up * 20), new(R(8, 14), up * R(23, 30)), 0, .9); }
        return o;
    }

    /// <summary>The same patterns as on Windows.</summary>
    static Path Pattern(string kind)
    {
        var random = new Random(kind.Sum(x => x * 31)); double R(double a, double b) => a + (b - a) * random.NextDouble(); var o = new Path();
        void Shape(params P[] p) { o.MoveTo((float)p[0].X, (float)p[0].Y); foreach (var q in p.Skip(1)) o.LineTo((float)q.X, (float)q.Y); o.Close(); }
        void Bar(double x, double y, double w, double h) => o.AddRect((float)x, (float)y, (float)(x + w), (float)(y + h), Path.Direction.Cw!);
        void Disc(double x, double y, double r) => o.AddCircle((float)x, (float)y, (float)r, Path.Direction.Cw!);
        void Stroke(Func<double, P> at, double thick, int steps = 48) { var a = new List<P>(); var b = new List<P>(); for (int i = 0; i <= steps; i++) { double u = i / (double)steps; P p = at(u), v = at(u + .001) - at(u - .001), n = new P(-v.Y, v.X) * (thick / 2 / Math.Max(1e-9, v.Length)); a.Add(p + n); b.Add(p - n); } b.Reverse(); Shape([.. a, .. b]); }
        void Leaf(double x, double y, double size, double turn, double fat) { P d = new(Math.Cos(turn) * size, Math.Sin(turn) * size), n = new(-d.Y * fat, d.X * fat), p = new(x, y), m = p + d * .45 + n, e = p + d, m2 = p + d * .45 - n; o.MoveTo((float)x, (float)y); o.QuadTo((float)m.X, (float)m.Y, (float)e.X, (float)e.Y); o.QuadTo((float)m2.X, (float)m2.Y, (float)x, (float)y); o.Close(); }
        switch (kind)
        {
            case "Sun":
                for (int i = 0; i < 9; i++) { double top = 30 + i * 9.6, tall = 9.6 - i * .85; var l = new List<P>(); var r = new List<P>(); for (int n = 0; n <= 5; n++) { double yy = top + tall * n / 5, dx = Math.Sqrt(Math.Max(0, 48 * 48 - (yy - 78) * (yy - 78))); l.Add(new(214 - dx, yy)); r.Add(new(214 + dx, yy)); } r.Reverse(); Shape([.. l, .. r]); }
                for (int i = 0; i < 12; i++) { double y = 118 + 62 * Math.Pow(i / 9.0, 1.9); Bar(0, y, 428, .35 + i * .09); } for (int i = -16; i <= 16; i++) { double x = 214 + i * 11, far = 214 + i * 70; Shape(new(x - .2, 118), new(x + .2, 118), new(far + 1.2, 230), new(far - 1.2, 230)); }
                break;
            case "Dots": for (int y = 0; y < 23; y++) for (int x = 0; x < 41; x++) { double px = x * 8 + y % 2 * 4, py = y * 8, r = 3.4 * Math.Clamp((px / 320 + py / 180) / 2 * 1.5 - .5, 0, 1); if (r > .25) Disc(px, py, r); } break;
            case "Stars": for (int i = 0; i < 130; i++) Disc(R(0, 320), R(0, 180), .22 + .55 * Math.Pow(R(0, 1), 4)); for (int i = 0; i < 7; i++) { double x = R(20, 300), y = R(15, 165), s = R(2, 5); Shape(new(x, y - s), new(x + s * .1, y - s * .1), new(x + s, y), new(x + s * .1, y + s * .1), new(x, y + s), new(x - s * .1, y + s * .1), new(x - s, y), new(x - s * .1, y - s * .1)); } break;
            case "Snow": for (int i = 0; i < 120; i++) Disc(R(0, 320), R(0, 180), .3 + 1.5 * Math.Pow(R(0, 1), 5)); break;
            case "Scan": for (int y = 0; y < 180; y += 2) Bar(0, y, 320, .9); break;
            case "Rays": for (int i = 0; i < 24; i += 2) { double a = i * Math.Tau / 24, b = (i + 1) * Math.Tau / 24; Shape(new(235, 60), new(235 + 700 * Math.Cos(a), 60 + 700 * Math.Sin(a)), new(235 + 700 * Math.Cos(b), 60 + 700 * Math.Sin(b))); } break;
            case "Waves": for (int i = 0; i < 11; i++) { double y = 96 + i * 8.4, tall = 3 + i * .7, phase = i * 1.1; Stroke(u => new(u * 340 - 10, y + Math.Sin(u * (9 + i * .4) + phase) * tall), .5 + i * .13); } break;
            case "Petals": for (int i = 0; i < 34; i++) { double x = R(0, 320), y = R(0, 180), s = R(5, 14), t = R(0, 6.28); Leaf(x, y, s, t, .5); if (i % 5 == 0) for (int n = 1; n < 5; n++) Leaf(x, y, s, t + n * Math.Tau / 5, .5); } break;
            case "Leaves": for (int i = 0; i < 9; i++) { double x = R(0, 320), y = R(110, 190), lean = R(-.5, .5), tall = R(50, 110); P At(double u) => new(x + lean * tall * u * u, y - tall * u); Stroke(At, .9, 20); for (int n = 1; n < 9; n++) foreach (int side in new[] { -1, 1 }) { var p = At(n / 9.0); Leaf(p.X, p.Y, 13 * (1.1 - n / 11.0), -Math.PI / 2 + lean + side * .9, .3); } } break;
            case "Splat":
                for (int i = 0; i < 8; i++)
                {
                    double x = R(0, 320), y = R(0, 180), r = R(6, 22), k; var bumps = Enumerable.Range(0, 11).Select(_ => (At: R(0, 6.28), Out: R(.15, .95), Wide: R(.07, .2))).ToArray(); k = R(0, 9);
                    Shape(Enumerable.Range(0, 90).Select(q => { double a = q * Math.Tau / 90, d = .62 + .06 * Math.Sin(a * 3 + k); foreach (var b in bumps) { double off = Math.Abs(Math.IEEERemainder(a - b.At, Math.Tau)) / b.Wide; d += b.Out * .6 * Math.Exp(-off * off); } return new P(x + r * d * Math.Cos(a), y + r * d * Math.Sin(a)); }).ToArray());
                    foreach (var b in bumps) { double d = r * (1 + b.Out * R(.7, 1.6)); Disc(x + d * Math.Cos(b.At), y + d * Math.Sin(b.At), r * R(.03, .12)); } for (int q = 0; q < 14; q++) { double a = R(0, 6.28), d = r * R(1.2, 3); Disc(x + d * Math.Cos(a), y + d * Math.Sin(a), R(.2, 1)); }
                }
                break;
            case "Rule": for (int y = 24; y < 180; y += 12) Bar(0, y, 320, .45); Bar(30, 0, .6, 180); Bar(32, 0, .3, 180); break;
            case "Plan": for (int x = 0; x <= 320; x += 8) Bar(x, 0, x % 40 == 0 ? .5 : .16, 180); for (int y = 0; y <= 180; y += 8) Bar(0, y, 320, y % 40 == 0 ? .5 : .16); break;
            case "Check": for (int y = 0; y < 4; y++) for (int x = 0; x < 27; x++) if ((x + y) % 2 == 0) Bar(x * 12, 132 + y * 12, 12, 12); break;
            case "Bubbles": for (int i = 0; i < 20; i++) { double x = R(0, 320), y = R(0, 180), r = R(3, 22); Stroke(u => new(x + r * Math.Cos(u * Math.Tau), y + r * Math.Sin(u * Math.Tau)), Math.Max(.7, r * .09)); Stroke(u => new(x + r * .7 * Math.Cos(3.5 + u), y + r * .7 * Math.Sin(3.5 + u)), Math.Max(.6, r * .1), 12); } break;
            case "Fans": for (int y = 0; y < 6; y++) for (int x = -1; x < 9; x++) { double px = x * 40 + y % 2 * 20 + 20, py = 30 + y * 30; for (int n = 1; n <= 4; n++) { double r = n * 5; Stroke(u => new(px - r * Math.Cos(u * Math.PI), py - r * Math.Sin(u * Math.PI)), .5, 20); } } break;
            case "Stripes": for (int i = 0; i < 5; i++) { double lift = i * 11; Stroke(u => new(u * 340 - 10, 176 - lift - 74 / (1 + Math.Exp(-(u - .55) * 16))), 6.5); } break;
            case "Rain": for (int i = 0; i < 150; i++) { double x = R(0, 330), y = R(-10, 180), l = R(4, 18), t = R(.12, .5); Shape(new(x, y), new(x + t, y), new(x + t - l * .12, y + l), new(x - l * .12, y + l)); } break;
            case "Bars": for (int i = 0; i < 46; i++) Bar(R(-20, 300), R(0, 180), R(8, 90), Math.Pow(R(0, 1), 3) * 7 + .4); break;
            case "Bricks": for (int y = 0; y < 13; y++) { Bar(0, y * 14, 320, .7); for (int x = 0; x < 11; x++) Bar(x * 32 + y % 2 * 16, y * 14, .7, 14); } break;
        }
        return o;
    }
}
