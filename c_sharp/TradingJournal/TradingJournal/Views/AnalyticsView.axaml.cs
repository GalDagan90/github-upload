using System;
using Avalonia.Controls;
using TradingJournal.ViewModels;

namespace TradingJournal.Views;

/// <summary>
/// Code-behind for the Analytics tab.
/// All business logic lives in <see cref="AnalyticsViewModel"/>.
/// The only code here propagates custom date-picker selections back to the ViewModel
/// and reflows the chart grid between one and two columns.
/// </summary>
public partial class AnalyticsView : UserControl
{
    /// <summary>Initialises the AnalyticsView and compiles the AXAML bindings.</summary>
    public AnalyticsView() => InitializeComponent();

    private const double MinChartWidth = 450;

    /// <summary>
    /// Reflows the charts: two per row when there is room for two 450 px charts, otherwise one.
    /// </summary>
    private void OnChartsPanelSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (sender is not WrapPanel panel || e.NewSize.Width <= 0) return;
        var columns = e.NewSize.Width >= MinChartWidth * 2 ? 2 : 1;
        var itemWidth = Math.Floor(e.NewSize.Width / columns);
        if (!panel.ItemWidth.Equals(itemWidth))
            panel.ItemWidth = itemWidth;
    }

    private void OnCustomStartChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.RemovedItems.Count == 0) return;
        if (sender is CalendarDatePicker picker && DataContext is AnalyticsViewModel vm)
            vm.CustomStart = picker.SelectedDate is { } dt ? DateOnly.FromDateTime(dt) : null;
    }

    private void OnCustomEndChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.RemovedItems.Count == 0) return;
        if (sender is CalendarDatePicker picker && DataContext is AnalyticsViewModel vm)
            vm.CustomEnd = picker.SelectedDate is { } dt ? DateOnly.FromDateTime(dt) : null;
    }
}
