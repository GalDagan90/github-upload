using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Threading;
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

    // Keeps the selected row visible — e.g. a trade just added or duplicated by the ViewModel,
    // which may land below the visible part of the grid.
    private void OnGridSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is DataGrid { SelectedItem: { } item } grid)
            grid.ScrollIntoView(item, null);
    }

    // ── Notes Bubble ──────────────────────────────────────────────────────────
    // Opening the attached Flyout and forwarding its Closed event to the ViewModel's save
    // are UI wiring only — an accepted use of code-behind (see CLAUDE.md, Notes Bubble).

    private void OnNotesCellTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control cell)
            FlyoutBase.ShowAttachedFlyout(cell);
    }

    // Focus the editor with the caret at the end once the popup is on screen.
    private void OnNotesFlyoutOpened(object? sender, System.EventArgs e)
    {
        if (sender is not Flyout { Content: Panel content }) return;
        var editor = content.Children.OfType<TextBox>().FirstOrDefault();
        if (editor is null) return;

        Dispatcher.UIThread.Post(() =>
        {
            editor.Focus();
            editor.CaretIndex = editor.Text?.Length ?? 0;
        }, DispatcherPriority.Input);
    }

    private async void OnNotesFlyoutClosed(object? sender, System.EventArgs e)
    {
        if (sender is Flyout { Target.DataContext: Trade trade } && DataContext is TradeLogViewModel vm)
            await vm.SaveTradeAsync(trade);
    }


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
