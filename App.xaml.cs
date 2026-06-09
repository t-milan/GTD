using System.Threading;
using System.Windows;
using GTD.Data;
using GTD.Services;
using GTD.ViewModels;
using GTD.Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace GTD;

public partial class App : Application
{
    private const string SingleInstanceMutexName = "GTD.SingleInstance.Mutex";
    private const string ShowWindowEventName = "GTD.ShowWindow.Event";

    private IHost? host;
    private Mutex? singleInstanceMutex;
    private EventWaitHandle? showWindowEvent;
    private RegisteredWaitHandle? showWindowRegistration;
    private NotificationScheduler? notificationScheduler;

    /// <summary>True while the application is genuinely shutting down (vs. hiding to tray).</summary>
    public bool IsExiting { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (!ClaimSingleInstance())
        {
            // Another instance is running: ask it to surface, then quit.
            SignalExistingInstance();
            Shutdown();
            return;
        }

        host = BuildHost();
        host.Start();

        var mainViewModel = host.Services.GetRequiredService<MainViewModel>();
        mainViewModel.Load();

        var window = host.Services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();

        // Daily overdue reminder toast.
        var settings = host.Services.GetRequiredService<AppSettings>();
        notificationScheduler = new NotificationScheduler(
            settings,
            mainViewModel.BuildOverdueMessage,
            window.ShowToast);
        notificationScheduler.Start();
    }

    private static IHost BuildHost()
    {
        var builder = Host.CreateApplicationBuilder();

        builder.Services.AddSingleton(AppSettings.LoadOrCreate());

        builder.Services.AddDbContext<GtdDbContext>(
            options => options.UseSqlite(AppPaths.ConnectionString),
            contextLifetime: ServiceLifetime.Singleton,
            optionsLifetime: ServiceLifetime.Singleton);

        builder.Services.AddSingleton<IGtdDataService, GtdDataService>();
        builder.Services.AddSingleton<IDialogService, DialogService>();
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainWindow>();

        return builder.Build();
    }

    private bool ClaimSingleInstance()
    {
        singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            return false;
        }

        // Listen for a later instance asking us to show the window.
        showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowWindowEventName);
        showWindowRegistration = ThreadPool.RegisterWaitForSingleObject(
            showWindowEvent,
            (_, _) => Dispatcher.Invoke(SurfaceMainWindow),
            state: null,
            millisecondsTimeOutInterval: Timeout.Infinite,
            executeOnlyOnce: false);
        return true;
    }

    private static void SignalExistingInstance()
    {
        try
        {
            using var handle = EventWaitHandle.OpenExisting(ShowWindowEventName);
            handle.Set();
        }
        catch (WaitHandleCannotBeOpenedException)
        {
            // The other instance hasn't registered the event yet; nothing to do.
        }
    }

    private void SurfaceMainWindow()
    {
        if (MainWindow is MainWindow window)
        {
            window.ShowFromTray();
        }
    }

    /// <summary>Performs a genuine exit (from the tray menu).</summary>
    public void ExitApplication()
    {
        IsExiting = true;
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        notificationScheduler?.Stop();
        showWindowRegistration?.Unregister(showWindowEvent);
        showWindowEvent?.Dispose();

        if (host is not null)
        {
            host.StopAsync().GetAwaiter().GetResult();
            host.Dispose();
        }

        singleInstanceMutex?.ReleaseMutex();
        singleInstanceMutex?.Dispose();

        base.OnExit(e);
    }
}
