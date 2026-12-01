using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using TradingJournal.Models;
using TradingJournal.ViewModels;

namespace TradingJournal.Views;

/// <summary>
/// Code-behind for the Trade Log tab.
/// All business logic lives in <see cref="TradeLogViewModel"/>.
/// </summary>
public partial class TradeLogView : UserControl
{
    /// <summary>Initialises the TradeLogView and compiles the AXAML bindings.</summary>
    public TradeLogView() => InitializeComponent();

    private void OnLoadingRow(object? sender, DataGridRowEventArgs e) { }


    private async void OnRowEditEnded(object? sender, DataGridRowEditEndedEventArgs e)
    {
        if (e.EditAction == DataGridEditAction.Commit
            && e.Row.DataContext is Trade trade
            && DataContext is TradeLogViewModel vm)
        {
            await vm.SaveTradeAsync(trade);
        }
    }

    // Selects the row under the pointer on right-click so the ContextMenu command
    // always targets the intended row rather than the previously selected one.
    private void OnDataGridPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsRightButtonPressed) return;

        var row = (e.Source as Avalonia.Visual)
            ?.GetSelfAndVisualAncestors()
            .OfType<DataGridRow>()
            .FirstOrDefault();

        if (row?.DataContext is Trade trade && DataContext is TradeLogViewModel vm)
            vm.SelectedTrade = trade;
    }
}
