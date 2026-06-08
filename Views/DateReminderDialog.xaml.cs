using System.Windows;
using GTD.ViewModels;

namespace GTD.Views;

public partial class DateReminderDialog : Window
{
    public DateReminderDialog()
    {
        InitializeComponent();
    }

    private void OnConfirm(object sender, RoutedEventArgs e)
    {
        if (DataContext is DateReminderViewModel vm && vm.TryConfirm())
        {
            DialogResult = true;
        }
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
