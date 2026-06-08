using System.Windows;
using GTD.ViewModels;

namespace GTD.Views;

public partial class EditItemDialog : Window
{
    public EditItemDialog()
    {
        InitializeComponent();
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditItemViewModel vm && vm.TrySave())
        {
            DialogResult = true;
        }
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
