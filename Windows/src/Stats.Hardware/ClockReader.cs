using System.Globalization;
using Stats.Core.Models;
using Stats.Core.Settings;

namespace Stats.Hardware;

public sealed class ClockReader
{
    public ClockSnapshot Read(IReadOnlyList<WorldClockConfig> configs)
    {
        var utcNow = DateTime.UtcNow;
        var localNow = DateTime.Now;
        var result = new List<WorldClockSnapshot>();

        foreach (var cfg in configs)
        {
            TimeZoneInfo tz;
            try
            {
                tz = TimeZoneInfo.FindSystemTimeZoneById(cfg.TimeZoneId);
            }
            catch
            {
                tz = TimeZoneInfo.Local;
            }

            var targetTime = TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz);
            var offset = tz.GetUtcOffset(utcNow);
            var sign = offset >= TimeSpan.Zero ? "+" : "-";
            var offsetStr = offset.Minutes == 0
                ? $"GMT{sign}{Math.Abs(offset.Hours)}"
                : $"GMT{sign}{Math.Abs(offset.Hours)}:{Math.Abs(offset.Minutes):D2}";

            var dayDiff = (targetTime.Date - localNow.Date).Days;
            var dayLabel = dayDiff switch
            {
                0 => targetTime.ToString("ddd, MMM d", CultureInfo.CurrentCulture),
                > 0 => $"{targetTime:ddd} · +{dayDiff}d",
                _ => $"{targetTime:ddd} · {dayDiff}d"
            };

            string formatted;
            try
            {
                formatted = targetTime.ToString(string.IsNullOrWhiteSpace(cfg.Format) ? "HH:mm:ss" : cfg.Format, CultureInfo.CurrentCulture);
            }
            catch
            {
                formatted = targetTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            }

            result.Add(new WorldClockSnapshot
            {
                Id = cfg.Id,
                Name = cfg.Name,
                TimeZoneId = tz.Id,
                Format = cfg.Format,
                ShowInBar = cfg.ShowInBar,
                ShowInPopup = cfg.ShowInPopup,
                FormattedTime = formatted,
                FormattedDate = dayLabel,
                OffsetLabel = offsetStr
            });
        }

        return new ClockSnapshot
        {
            Timestamp = localNow,
            Clocks = result
        };
    }
}
