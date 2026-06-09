using System.Windows.Threading;

namespace GTD.Services;

/// <summary>
/// Fires once a day at <see cref="AppSettings.NotificationTime"/>, asking for a fresh overdue
/// message each time and showing it as a tray toast. Because the message is rebuilt on every
/// firing, an item that is still overdue keeps being reported day after day.
/// </summary>
public sealed class NotificationScheduler
{
    private readonly AppSettings settings;
    private readonly Func<string?> buildMessage;
    private readonly Action<string, string> showToast;
    private readonly DispatcherTimer timer = new();

    public NotificationScheduler(
        AppSettings settings,
        Func<string?> buildMessage,
        Action<string, string> showToast)
    {
        this.settings = settings;
        this.buildMessage = buildMessage;
        this.showToast = showToast;
        timer.Tick += OnTick;
    }

    public void Start() => ScheduleNext();

    public void Stop() => timer.Stop();

    private void ScheduleNext()
    {
        var now = DateTime.Now;
        var fireToday = now.Date + settings.NotificationTime.ToTimeSpan();
        var next = now < fireToday ? fireToday : fireToday.AddDays(1);

        timer.Interval = next - now;
        timer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        timer.Stop();

        var message = buildMessage();
        if (!string.IsNullOrEmpty(message))
        {
            showToast("GTD Reminders", message);
        }

        ScheduleNext();
    }
}
