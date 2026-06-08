using System.Windows;
using GTD.Services;
using GTD.ViewModels;

namespace GTD.Views;

/// <summary>WPF implementation of <see cref="IDialogService"/>.</summary>
public sealed class DialogService : IDialogService
{
    public bool ShowEditItem(EditItemViewModel viewModel)
        => ShowModal(new EditItemDialog(), viewModel, () => viewModel.Confirmed);

    public bool ShowDateReminder(DateReminderViewModel viewModel)
        => ShowModal(new DateReminderDialog(), viewModel, () => viewModel.Confirmed);

    public void ShowMessage(string title, string message)
        => MessageBox.Show(OwnerWindow(), message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public bool Confirm(string title, string message)
        => MessageBox.Show(OwnerWindow(), message, title, MessageBoxButton.OKCancel, MessageBoxImage.Question)
           == MessageBoxResult.OK;

    private static bool ShowModal(Window dialog, object dataContext, Func<bool> result)
    {
        dialog.DataContext = dataContext;
        var owner = OwnerWindow();
        if (owner is not null)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        dialog.ShowDialog();
        return result();
    }

    private static Window? OwnerWindow() =>
        Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible)
        ?? (Application.Current.MainWindow is { IsVisible: true } main ? main : null);
}
