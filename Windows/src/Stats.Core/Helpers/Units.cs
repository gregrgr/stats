using System.Globalization;
using Stats.Core.Models;

namespace Stats.Core.Helpers;

public static class Units
{
    public static string FormatBytes(long bytes, bool useMemoryBase = true, int decimals = 1)
    {
        if (bytes < 0) bytes = 0;
        double step = useMemoryBase ? 1024.0 : 1000.0;
        string[] suffixes = ["B", "KB", "MB", "GB", "TB", "PB"];
        double value = bytes;
        int idx = 0;
        while (value >= step && idx < suffixes.Length - 1)
        {
            value /= step;
            idx++;
        }
        return idx == 0
            ? $"{value:0} {suffixes[idx]}"
            : value.ToString($"F{decimals}", CultureInfo.InvariantCulture) + " " + suffixes[idx];
    }

    public static string FormatCompactMemory(long bytes)
    {
        if (bytes < 0) bytes = 0;
        const double gb = 1024.0 * 1024.0 * 1024.0;
        const double mb = 1024.0 * 1024.0;
        if (bytes >= gb)
            return $"{bytes / gb:0.0}G";
        return $"{bytes / mb:0}M";
    }

    public static string FormatSpeed(long bytesPerSec, DataSizeBase sizeBase = DataSizeBase.Byte, SpeedUnitMode fixedUnit = SpeedUnitMode.Auto, bool includeUnit = true)
    {
        if (bytesPerSec < 0) bytesPerSec = 0;
        double val = sizeBase == DataSizeBase.Bit ? bytesPerSec * 8.0 : bytesPerSec;
        string unitSuffix = sizeBase == DataSizeBase.Bit ? "b/s" : "B/s";
        const double step = 1000.0;

        if (fixedUnit != SpeedUnitMode.Auto)
        {
            var (divisor, prefix) = fixedUnit switch
            {
                SpeedUnitMode.KB => (step, "K"),
                SpeedUnitMode.MB => (step * step, "M"),
                SpeedUnitMode.GB => (step * step * step, "G"),
                SpeedUnitMode.TB => (step * step * step * step, "T"),
                _ => (1.0, "")
            };
            var scaled = val / divisor;
            var numStr = scaled >= 100 ? scaled.ToString("0", CultureInfo.InvariantCulture)
                       : scaled >= 10 ? scaled.ToString("0.0", CultureInfo.InvariantCulture)
                       : scaled.ToString("0.00", CultureInfo.InvariantCulture);
            return includeUnit ? $"{numStr} {prefix}{unitSuffix}" : numStr;
        }

        string[] prefixes = ["", "K", "M", "G", "T"];
        int idx = 0;
        while (val >= step && idx < prefixes.Length - 1)
        {
            val /= step;
            idx++;
        }

        string formatted = idx == 0
            ? $"{val:0}"
            : val >= 100 ? val.ToString("0", CultureInfo.InvariantCulture)
            : val >= 10 ? val.ToString("0.0", CultureInfo.InvariantCulture)
            : val.ToString("0.0", CultureInfo.InvariantCulture);

        return includeUnit ? $"{formatted} {prefixes[idx]}{unitSuffix}" : formatted;
    }

    public static string FormatTemperature(double celsius, TemperatureUnitMode unitMode)
    {
        if (!double.IsFinite(celsius)) return "n/a";
        var useFahrenheit = unitMode == TemperatureUnitMode.Fahrenheit ||
                            (unitMode == TemperatureUnitMode.System && !RegionInfo.CurrentRegion.IsMetric);
        if (useFahrenheit)
        {
            var f = celsius * 9.0 / 5.0 + 32.0;
            return $"{Math.Round(f):0}°F";
        }
        return $"{Math.Round(celsius):0}°C";
    }

    public static string FormatFrequency(double mhz)
    {
        if (!double.IsFinite(mhz) || mhz <= 0) return "n/a";
        return mhz >= 1000
            ? $"{mhz / 1000.0:0.00} GHz"
            : $"{mhz:0} MHz";
    }

    public static string FormatUptime(TimeSpan uptime)
    {
        if (uptime.TotalSeconds < 60)
            return $"{(int)uptime.TotalSeconds}s";
        if (uptime.TotalDays >= 1)
            return $"{(int)uptime.TotalDays}d {uptime.Hours}h {uptime.Minutes}m";
        if (uptime.TotalHours >= 1)
            return $"{uptime.Hours}h {uptime.Minutes}m";
        return $"{uptime.Minutes}m";
    }

    public static string FormatMinutes(int? minutes, bool longFormat = false)
    {
        if (minutes is null || minutes < 0) return "n/a";
        var h = minutes.Value / 60;
        var m = minutes.Value % 60;
        return longFormat ? $"{h}h {m}m" : $"{h}:{m:D2}";
    }

    public static string FormatLinkSpeed(long bitsPerSec)
    {
        if (bitsPerSec <= 0) return "n/a";
        if (bitsPerSec >= 1_000_000_000)
            return $"{bitsPerSec / 1_000_000_000.0:0.##} Gbps";
        if (bitsPerSec >= 1_000_000)
            return $"{bitsPerSec / 1_000_000.0:0.#} Mbps";
        return $"{bitsPerSec / 1000.0:0} Kbps";
    }

    public static string CountryCodeToFlag(string? countryCode)
    {
        if (string.IsNullOrWhiteSpace(countryCode) || countryCode.Length != 2)
            return "";
        var upper = countryCode.ToUpperInvariant();
        if (upper[0] < 'A' || upper[0] > 'Z' || upper[1] < 'A' || upper[1] > 'Z')
            return "";
        return char.ConvertFromUtf32(0x1F1E6 + (upper[0] - 'A')) +
               char.ConvertFromUtf32(0x1F1E6 + (upper[1] - 'A'));
    }
}
