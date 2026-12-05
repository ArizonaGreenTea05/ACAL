using System.Collections.ObjectModel;
using System.Drawing;
using CalendarView.Core.Models;
using CalendarView.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using Ical.Net.DataTypes;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using CalendarEvent = CalendarView.Core.Models.CalendarEvent;
using IcalCalenderEvent = Ical.Net.CalendarComponents.CalendarEvent;

namespace CalendarView.Core.ViewModels;

public partial class CalendarViewModel(CalendarService calendarService, Calendars sourceCalendars, ILogger<CalendarViewModel> logger) : ObservableObject
{
    public event EventHandler? RefreshedCalendars;

    private Timer? _refreshTimer;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private ObservableCollection<CalendarEvent> _events = [];
    [ObservableProperty] private ObservableCollection<Calendar> _calendars = [];

    [ObservableProperty] private ObservableCollection<Notification> _notifications = [];

    public void StartRefreshTimer()
    {
        if (_refreshTimer is not null)
        {
            logger.LogInformation("Refresh timer already running");
            return;
        }
        _refreshTimer = new Timer(RefreshTimerCallback, null, TimeSpan.Zero, TimeSpan.FromMinutes(sourceCalendars.RefreshAfterMinutes));
        logger.LogInformation("Refresh timer started");
    }

    private void RefreshTimerCallback(object? state)
    {
        logger.LogInformation("Refresh timer executing");
        Task.Run(async () => await LoadCalendars());
    }

    private async Task LoadCalendars()
    {
        var timeoutInSeconds = Math.Max(1, sourceCalendars.TimeoutInSeconds);
        logger.LogInformation("Started calendar loading");
        if (IsLoading)
        {
            logger.LogInformation("Calendars are already loading");
            return;
        }
        IsLoading = true;

        Events.Clear();
        Calendars.Clear();
        logger.LogDebug("Cleared calendars and events");

        using var cancelTokenSource = new CancellationTokenSource();
        var calendarLoadingTask = Task.WhenAll(sourceCalendars.Definitions.Select(calendar => AddCalendar(calendar, cancelTokenSource.Token)));

        using var timeoutCancelTokenSource = new CancellationTokenSource();
        var timeoutTask = Task.Delay(TimeSpan.FromSeconds(timeoutInSeconds), timeoutCancelTokenSource.Token);

        var finishedTask = await Task.WhenAny(calendarLoadingTask, timeoutTask);
        if (finishedTask == timeoutTask)
        {
            cancelTokenSource.Cancel();
            _ = Task.Run(async () =>
            {
                try
                {
                    await calendarLoadingTask;
                }
                catch (OperationCanceledException)
                {
                    logger.LogInformation("Calendar loading task was cancelled due to timeout");
                }
                catch (Exception ex)
                { 
                    logger.LogError(ex, "An error occurred while loading calendars");
                }
            });
            Notifications.Add(new Notification(Enums.NotificationKind.Error, $"Calendar loading took longer than {timeoutInSeconds} seconds. Task has been aborted."));
        }
        else
        {
            try
            {
                timeoutCancelTokenSource.Cancel();
                await timeoutTask;
            }
            catch (TaskCanceledException)
            {
            }
        }

        IsLoading = false;
        RefreshedCalendars?.Invoke(this, EventArgs.Empty);
        logger.LogInformation("Finished calendar loading");
    }

    private async Task<bool> AddCalendar(KeyValuePair<string, CalendarCustomization> calendar, CancellationToken cancellationToken)
    {
        var currentCalendar = new Calendar
        {
            Color = calendar.Value.Color is null ? Color.Gray : ColorTranslator.FromHtml(calendar.Value.Color),
            Name = calendar.Value.CustomName,
            ShowLocation = calendar.Value.ShowLocation
        };

        var fodCal = Calendars.FirstOrDefault(c => c == currentCalendar);
        if (fodCal is null) Calendars.Add(currentCalendar);
        else currentCalendar = fodCal;
        logger.LogDebug("Added calendar: {json}", JsonConvert.SerializeObject(currentCalendar));

        if (cancellationToken.IsCancellationRequested) return false;

        var events = await calendarService.LoadEventsFromIcsAsync(calendar.Key, cancellationToken, 4);

        if (events is null)
        {
            var message = $"Failed to load events for calendar: {calendar.Value.CustomName ?? calendar.Key}";
            logger.LogError(message);
            Notifications.Add(new Notification(Enums.NotificationKind.Error, message));
            return false;
        }

        foreach (var item in events)
        {
            if (cancellationToken.IsCancellationRequested) return false;
            if (item.Start is null)
            {
                logger.LogWarning("Start of event is null: {name}", item.Summary);
                continue;
            }

            // All comparisons use local time. The search starts one day early so UTC/TZID events near midnight are not
            // missed in any time zone; AddEvent drops what already ended before today.
            var startDate = new CalDateTime(DateOnly.FromDateTime(DateTime.Now.Date.AddDays(-1)));
            var daysAhead = Math.Max(1, sourceCalendars.DaysAhead);
            var endDate = DateTime.Now.Date.AddDays(daysAhead);
            var occurrences = item.GetOccurrences(startDate)
                .TakeWhile(o => o.Period.StartTime?.ToLocalDateTime() <= endDate)
                .Where(o => o.Period.StartTime?.Value is not null)
                .ToList();

            if (cancellationToken.IsCancellationRequested) return false; // no event should be added after cancellation
            if (occurrences.Count > 0)
            {
                foreach (var occurrence in occurrences)
                {
                    AddEvent(item.Summary ?? string.Empty, occurrence.Period.StartTime, occurrence.Period.EffectiveEndTime, item.IsAllDay, item.Location, currentCalendar);
                }
            }
            else
            {
                AddEvent(item.Summary ?? string.Empty, item.Start, item.End, item.IsAllDay, item.Location, currentCalendar);
            }
        }

        return true;
    }

    private void AddEvent(string eventName, CalDateTime icalStart, CalDateTime? icalEnd, bool isAllDay, string? eventLocation, Calendar currentCalendar)
    {
        // The only place where ICS times become display times: UTC/TZID -> local, all-day dates and floating times untouched.
        var start = isAllDay ? icalStart.Value : icalStart.ToLocalDateTime();
        var end = icalEnd is null ? (DateTime?)null : isAllDay ? icalEnd.Value : icalEnd.ToLocalDateTime();
        var fixedEnd = end ?? (isAllDay ? start.Date.AddDays(1) : start.AddHours(1));
        if (start < DateTime.Now.Date && fixedEnd <= DateTime.Now.Date) return; // already over (end is exclusive)

        CalendarEvent item = isAllDay
            ? new AllDayCalendarEvent(currentCalendar, eventName, 
                DateOnly.FromDateTime(start.Date),
                DateOnly.FromDateTime(Max(start.Date, fixedEnd.Date.Subtract(TimeSpan.FromHours(12)))), eventLocation)
            : new DefaultCalendarEvent(currentCalendar, eventName, start, fixedEnd, eventLocation);
        Events.Add(item);
        logger.LogDebug("Added event: {json}", JsonConvert.SerializeObject(item));
    }

    private static DateTime Max(DateTime left, DateTime right)
    {
        return left > right ? left : right;
    }
}
