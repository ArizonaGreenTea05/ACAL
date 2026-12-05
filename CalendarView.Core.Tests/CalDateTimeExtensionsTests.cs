using Ical.Net;
using Ical.Net.DataTypes;

namespace CalendarView.Core.Tests;

[TestClass]
public sealed class CalDateTimeExtensionsTests
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    // Parse a real DTSTART line so the tests cover what Ical.Net produces for Z / TZID / floating / DATE values.
    private static CalDateTime Parse(string dtstartLine) =>
        Calendar.Load($"BEGIN:VCALENDAR\r\nVERSION:2.0\r\nBEGIN:VEVENT\r\nUID:1\r\nDTSTAMP:20240101T000000Z\r\n{dtstartLine}\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n")!
            .Events.Single().Start;

    [TestMethod]
    public void Utc_Winter_IsConvertedToLocal()
    {
        Assert.AreEqual(new DateTime(2026, 12, 5, 19, 0, 0), Parse("DTSTART:20261205T180000Z").ToLocalDateTime(Berlin));
    }

    [TestMethod]
    public void Utc_Summer_IsConvertedToLocal()
    {
        Assert.AreEqual(new DateTime(2026, 7, 5, 20, 0, 0), Parse("DTSTART:20260705T180000Z").ToLocalDateTime(Berlin));
    }

    [TestMethod]
    public void Utc_AroundMidnight_MovesToNextLocalDay()
    {
        Assert.AreEqual(new DateTime(2026, 12, 6, 0, 30, 0), Parse("DTSTART:20261205T233000Z").ToLocalDateTime(Berlin));
        Assert.AreEqual(new DateTime(2026, 12, 5, 23, 30, 0), Parse("DTSTART:20261205T223000Z").ToLocalDateTime(Berlin));
    }

    [TestMethod]
    public void Utc_AroundSpringForward_SkipsNonexistentHour()
    {
        // 2026-03-29: clocks go from 02:00 CET to 03:00 CEST at 01:00 UTC.
        Assert.AreEqual(new DateTime(2026, 3, 29, 1, 30, 0), Parse("DTSTART:20260329T003000Z").ToLocalDateTime(Berlin));
        Assert.AreEqual(new DateTime(2026, 3, 29, 3, 0, 0), Parse("DTSTART:20260329T010000Z").ToLocalDateTime(Berlin));
    }

    [TestMethod]
    public void Utc_AroundFallBack_UsesCorrectOffset()
    {
        // 2026-10-25: clocks go from 03:00 CEST back to 02:00 CET at 01:00 UTC.
        Assert.AreEqual(new DateTime(2026, 10, 25, 2, 30, 0), Parse("DTSTART:20261025T003000Z").ToLocalDateTime(Berlin));
        Assert.AreEqual(new DateTime(2026, 10, 25, 2, 30, 0), Parse("DTSTART:20261025T013000Z").ToLocalDateTime(Berlin));
    }

    [TestMethod]
    public void Floating_IsUnchanged()
    {
        Assert.AreEqual(new DateTime(2026, 12, 5, 18, 0, 0), Parse("DTSTART:20261205T180000").ToLocalDateTime(Berlin));
    }

    [TestMethod]
    [DataRow(14)]
    [DataRow(0)]
    [DataRow(-12)]
    public void AllDay_StaysOnSameDayInEveryTimeZone(int utcOffsetHours)
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(utcOffsetHours), "test", "test");

        Assert.AreEqual(new DateTime(2026, 12, 5), Parse("DTSTART;VALUE=DATE:20261205").ToLocalDateTime(zone));
    }

    [TestMethod]
    public void TzId_IsConvertedToLocal()
    {
        // 12:00 in New York (EST, UTC-5) is 18:00 in Berlin (CET).
        Assert.AreEqual(new DateTime(2026, 12, 5, 18, 0, 0), Parse("DTSTART;TZID=America/New_York:20261205T120000").ToLocalDateTime(Berlin));
    }

    [TestMethod]
    public void TzId_EqualToLocalZone_IsUnchanged()
    {
        Assert.AreEqual(new DateTime(2026, 7, 5, 18, 0, 0), Parse("DTSTART;TZID=Europe/Berlin:20260705T180000").ToLocalDateTime(Berlin));
    }

    [TestMethod]
    public void UnknownTzId_FallsBackToWallClock()
    {
        Assert.AreEqual(new DateTime(2026, 12, 5, 18, 0, 0), new CalDateTime(new DateTime(2026, 12, 5, 18, 0, 0), "Customized Time Zone", true).ToLocalDateTime(Berlin));
    }
}
