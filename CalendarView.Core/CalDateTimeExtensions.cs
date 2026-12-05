using Ical.Net.DataTypes;

namespace CalendarView.Core;

public static class CalDateTimeExtensions
{
    /// <summary>
    /// Converts an ICS date/time to the viewer's local wall-clock time.
    /// UTC ("...Z") and TZID times are converted; floating times and all-day dates (VALUE=DATE) are returned as they are,
    /// so an all-day event always stays on the same day.
    /// </summary>
    public static DateTime ToLocalDateTime(this CalDateTime value, TimeZoneInfo? localZone = null)
    {
        if (!value.HasTime || (!value.IsUtc && string.IsNullOrEmpty(value.TzId))) return value.Value;

        try
        {
            return TimeZoneInfo.ConvertTimeFromUtc(value.AsUtc, localZone ?? TimeZoneInfo.Local);
        }
        catch (ArgumentException)
        {
            // Unknown TZID (e.g. a custom VTIMEZONE): fall back to the wall-clock time as written in the feed.
            return value.Value;
        }
    }
}
