using System.ComponentModel;
using System.Windows;
using GTD.ViewModels;

namespace GTD;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    /// <summary>Closing the window hides it to the tray instead of exiting (unless really exiting).</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        if (Application.Current is App { IsExiting: true })
        {
            base.OnClosing(e);
            return;
        }

        e.Cancel = true;
        Hide();
    }

    public void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    private void OnTrayDoubleClick(object sender, RoutedEventArgs e) => ShowFromTray();

    private void OnNewItemMenuClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            vm.NewItemCommand.Execute(null);
        }
    }

    private void OnExitMenuClick(object sender, RoutedEventArgs e)
        => (Application.Current as App)?.ExitApplication();
}
