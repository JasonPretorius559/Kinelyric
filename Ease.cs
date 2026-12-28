using System;

namespace Luma;

/// <summary>Curves shared by the lyrics and the window. Ages are in seconds, so every frame is a pure function of song time.</summary>
static partial class Ease
{
    public static double Clamp(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
    public static double Lerp(double a, double b, double t) => a + (b - a) * t;
    public static double Out(double t) => 1 - Math.Pow(1 - Clamp(t), 4);
    public static double InOut(double t) { t = Clamp(t); return t * t * (3 - 2 * t); }
    /// <summary>0 to 1 with a small overshoot, settling in roughly 0.4 s.</summary>
    public static double Spring(double age, double speed = 17, double damping = .58)
    {
        if (age <= 0) return 0;
        if (age * speed * damping > 12) return 1;
        double w = speed * Math.Sqrt(1 - damping * damping);
        return 1 - Math.Exp(-damping * speed * age) * (Math.Cos(w * age) + damping * speed / w * Math.Sin(w * age));
    }
    /// <summary>Remaining distance after a step, 1 to 0. Summing it over recent steps stays continuous when they overlap.</summary>
    public static double Settle(double age, double speed = 10) => age <= 0 ? 1 : (1 + speed * age) * Math.Exp(-speed * age);
}
