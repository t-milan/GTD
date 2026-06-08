using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using GTD.ViewModels;

namespace GTD.Views;

public partial class ProjectsColumn : UserControl
{
    public ProjectsColumn()
    {
        InitializeComponent();
    }

    private static ProjectViewModel? ViewModelOf(object sender)
        => (sender as FrameworkElement)?.DataContext as ProjectViewModel;

    private void OnProjectRowClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ViewModelOf(sender)?.BeginEditCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnProjectEditorVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true && sender is TextBox box)
        {
            box.Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                box.Focus();
                box.SelectAll();
            });
        }
    }

    private void OnProjectEditorLostFocus(object sender, RoutedEventArgs e)
        => ViewModelOf(sender)?.CommitEditCommand.Execute(null);

    private void OnProjectEditorKeyDown(object sender, KeyEventArgs e)
    {
        var vm = ViewModelOf(sender);
        if (vm is null)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            vm.CommitEditCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            vm.CancelEditCommand.Execute(null);
            e.Handled = true;
        }
    }
}
