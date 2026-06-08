using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GTD.ViewModels;

namespace GTD.Views;

/// <summary>
/// A single todo card. Resolves the overlapping click gestures the spec calls for:
/// single-click selects, single-click on the title of an already-selected card edits the
/// title inline, and double-click opens the metadata dialog. Dragging is handled by gong on
/// the parent items control.
/// </summary>
public partial class CardView : UserControl
{
    private readonly DispatcherTimer singleClickTimer;
    private bool clickWasOnTitle;

    public CardView()
    {
        InitializeComponent();
        singleClickTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(GetDoubleClickTime())
        };
        singleClickTimer.Tick += OnSingleClickElapsed;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDoubleClickTime();

    private TodoItemViewModel? ViewModel => DataContext as TodoItemViewModel;

    private void OnCardMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (ViewModel is null || ViewModel.IsEditingTitle)
        {
            return;
        }

        // Remember whether the gesture landed on the title so the delayed handler can decide
        // between "select" and "edit title".
        clickWasOnTitle = IsWithin(e.OriginalSource as DependencyObject, TitleText);

        // Defer the single-click action so a following double-click can cancel it.
        singleClickTimer.Stop();
        singleClickTimer.Start();
    }

    private void OnSingleClickElapsed(object? sender, EventArgs e)
    {
        singleClickTimer.Stop();
        if (ViewModel is null)
        {
            return;
        }

        if (!ViewModel.IsSelected)
        {
            ViewModel.SelectCommand.Execute(null);
        }
        else if (clickWasOnTitle)
        {
            ViewModel.BeginTitleEditCommand.Execute(null);
        }
    }

    private void OnCardDoubleClick(object sender, MouseButtonEventArgs e)
    {
        singleClickTimer.Stop();
        ViewModel?.OpenEditorCommand.Execute(null);
        e.Handled = true;
    }

    private void OnTitleEditorVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true && sender is TextBox box)
        {
            // Focus and select once the editor becomes visible.
            box.Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                box.Focus();
                box.SelectAll();
            });
        }
    }

    private void OnTitleEditorLostFocus(object sender, RoutedEventArgs e)
        => ViewModel?.CommitTitleEditCommand.Execute(null);

    private void OnTitleEditorKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Escape)
        {
            ViewModel?.CommitTitleEditCommand.Execute(null);
            e.Handled = true;
        }
    }

    private static bool IsWithin(DependencyObject? source, DependencyObject ancestor)
    {
        while (source is not null)
        {
            if (ReferenceEquals(source, ancestor))
            {
                return true;
            }
            source = VisualTreeHelper.GetParent(source) ?? LogicalTreeHelper.GetParent(source);
        }
        return false;
    }
}
