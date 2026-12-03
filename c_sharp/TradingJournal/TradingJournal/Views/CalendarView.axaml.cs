using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using TradingJournal.ViewModels;

namespace TradingJournal.Views;

/// <summary>
/// Code-behind for the Calendar tab view.
/// Handles flyout opening on day cell click — one of the rare acceptable uses of code-behind
/// in this project, as Avalonia requires <see cref="FlyoutBase.ShowAttachedFlyout"/> to be
/// called from a control reference rather than via a command binding.
/// </summary>
public partial class CalendarView : UserControl
{
    /// <summary>Initialises the CalendarView and compiles the AXAML bindings.</summary>
    public CalendarView()
    {
        InitializeComponent();
    }

    private void DayCell_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        // Ignore clicks that originate inside the open popover (e.g. expanding a trade) and
        // bubble up through the logical tree — only clicks on the cell itself open it.
        if (sender is Control control &&
            e.Source is Visual source &&
            (source == control || control.IsVisualAncestorOf(source)) &&
            control.DataContext is CalendarDayViewModel day &&
            day.IsCurrentMonth &&
            day.Trades.Count > 0)
        {
            FlyoutBase.ShowAttachedFlyout(control);
        }
    }
}
