using System.Windows.Media;

namespace FreshYourRAM.Controls;

/// <summary>
/// Smooth thermal memory-load color ramp:
/// 0-40%: Cool Emerald Green -> 55%: Yellow-Lime -> 68%: Warm Yellow -> 80%: Fiery Orange -> 90-100%: Blazing Pure Red.
/// </summary>
public static class ThermalColorHelper
{
    private static readonly (double Stop, byte R, byte G, byte B)[] Ramp =
    [
        (0.0,   34, 197,  94),  // #22C55E Vibrant Green
        (40.0,  34, 197,  94),  // #22C55E Vibrant Green
        (55.0, 148, 216,  45),  // #94D82D Fresh Lime-Yellow
        (68.0, 234, 179,   8),  // #EAB308 Crisp Yellow
        (80.0, 249, 115,  22),  // #F97316 Fiery Orange
        (90.0, 239,  28,  28),  // #EF1C1C Deep Pure Red
        (100.0, 255, 16,  16)   // #FF1010 Blazing Crimson
    ];

    public static Color GetMediaColor(double percent)
    {
        var (r, g, b) = SampleRgb(percent);
        return Color.FromRgb(r, g, b);
    }

    public static System.Drawing.Color GetDrawingColor(double percent)
    {
        var (r, g, b) = SampleRgb(percent);
        return System.Drawing.Color.FromArgb(255, r, g, b);
    }

    public static (byte R, byte G, byte B) SampleRgb(double percent)
    {
        double p = Math.Clamp(percent, 0.0, 100.0);

        for (int i = 0; i < Ramp.Length - 1; i++)
        {
            var a = Ramp[i];
            var b = Ramp[i + 1];
            if (p <= b.Stop)
            {
                double t = (b.Stop - a.Stop) > 0.001
                    ? (p - a.Stop) / (b.Stop - a.Stop)
                    : 0.0;

                byte r = (byte)Math.Round(a.R + (b.R - a.R) * t);
                byte g = (byte)Math.Round(a.G + (b.G - a.G) * t);
                byte bl = (byte)Math.Round(a.B + (b.B - a.B) * t);
                return (r, g, bl);
            }
        }

        var last = Ramp[^1];
        return (last.R, last.G, last.B);
    }
}
