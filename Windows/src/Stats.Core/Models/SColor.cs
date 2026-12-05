namespace Stats.Core.Models;

public readonly record struct RgbColor(byte R, byte G, byte B, byte A = 255)
{
    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";

    public static bool TryParseHex(string? hex, out RgbColor color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(hex)) return false;
        var s = hex.Trim();
        if (s.StartsWith('#')) s = s[1..];
        if (s.Length == 6 &&
            byte.TryParse(s[0..2], System.Globalization.NumberStyles.HexNumber, null, out var r) &&
            byte.TryParse(s[2..4], System.Globalization.NumberStyles.HexNumber, null, out var g) &&
            byte.TryParse(s[4..6], System.Globalization.NumberStyles.HexNumber, null, out var b))
        {
            color = new RgbColor(r, g, b);
            return true;
        }
        return false;
    }
}

public static class SColorPalette
{
    public const string Utilization = "utilization";
    public const string Pressure = "pressure";
    public const string Cluster = "cluster";
    public const string SystemAccent = "system";
    public const string Monochrome = "monochrome";

    public static readonly IReadOnlyList<(string Key, string Label, RgbColor Color)> NamedColors =
    [
        ("system", "System accent", new RgbColor(0, 122, 255)),
        ("monochrome", "Monochrome", new RgbColor(180, 180, 180)),
        ("utilization", "Based on utilization", new RgbColor(52, 199, 89)),
        ("pressure", "Based on pressure", new RgbColor(52, 199, 89)),
        ("secondBlue", "Blue", new RgbColor(10, 132, 255)),
        ("secondRed", "Red", new RgbColor(255, 69, 58)),
        ("secondGreen", "Green", new RgbColor(48, 209, 88)),
        ("secondOrange", "Orange", new RgbColor(255, 159, 10)),
        ("secondYellow", "Yellow", new RgbColor(255, 214, 10)),
        ("secondPurple", "Purple", new RgbColor(191, 90, 242)),
        ("teal", "Teal", new RgbColor(100, 210, 255)),
        ("indigo", "Indigo", new RgbColor(94, 92, 230)),
        ("pink", "Pink", new RgbColor(255, 55, 95)),
        ("cyan", "Cyan", new RgbColor(50, 173, 230)),
        ("gray", "Gray", new RgbColor(142, 142, 147)),
        ("lightGray", "Light gray", new RgbColor(174, 174, 178)),
        ("white", "White", new RgbColor(255, 255, 255)),
    ];

    public static RgbColor Resolve(
        string? key,
        RgbColor systemAccent,
        RgbColor foreground,
        double? utilization = null,
        RamPressureLevel? pressure = null,
        bool reverseUtilization = false)
    {
        if (string.IsNullOrWhiteSpace(key) || key == SystemAccent)
            return systemAccent;

        if (key == Monochrome)
            return foreground;

        if (key == Utilization)
        {
            var u = utilization ?? 0;
            if (reverseUtilization)
            {
                if (u <= 0.15) return new RgbColor(255, 69, 58);
                if (u <= 0.30) return new RgbColor(255, 159, 10);
                return new RgbColor(48, 209, 88);
            }
            if (u >= 0.80) return new RgbColor(255, 69, 58);
            if (u >= 0.50) return new RgbColor(255, 159, 10);
            return new RgbColor(48, 209, 88);
        }

        if (key == Pressure)
        {
            return (pressure ?? RamPressureLevel.Normal) switch
            {
                RamPressureLevel.Critical => new RgbColor(255, 69, 58),
                RamPressureLevel.Warning => new RgbColor(255, 159, 10),
                _ => new RgbColor(48, 209, 88)
            };
        }

        if (key.StartsWith("custom:", StringComparison.OrdinalIgnoreCase) &&
            RgbColor.TryParseHex(key["custom:".Length..], out var custom))
        {
            return custom;
        }

        if (RgbColor.TryParseHex(key, out var raw))
            return raw;

        foreach (var item in NamedColors)
        {
            if (item.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
                return item.Color;
        }

        return systemAccent;
    }
}
