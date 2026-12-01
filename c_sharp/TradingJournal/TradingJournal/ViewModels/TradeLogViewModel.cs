using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using TradingJournal.Contracts;
using TradingJournal.Models;

namespace TradingJournal.ViewModels;

/// <summary>
/// ViewModel for the Trade Log tab.
/// Owns the trade collection, handles inline editing, add/delete, and live filtering.
/// </summary>
public partial class TradeLogViewModel : ViewModelBase
{
    private readonly ITradeRepository _repository;
    private readonly IDialogService _dialogs;

    /// <summary>Master collection — every trade regardless of active filters.</summary>
    public ObservableCollection<Trade> Trades { get; } = new();

    /// <summary>Filtered view of <see cref="Trades"/> — what the DataGrid is bound to.</summary>
    public ObservableCollection<Trade> FilteredTrades { get; } = new();

    /// <summary>The currently selected DataGrid row. Kept in sync by the View.</summary>
    [ObservableProperty]
    private Trade? _selectedTrade;

    /// <summary>Case-insensitive ticker substring filter. Empty string means no filter.</summary>
    [ObservableProperty]
    private string _filterTicker = string.Empty;

    /// <summary>One entry per <see cref="StrategyType"/> value; all selected by default.</summary>
    public IReadOnlyList<FilterItem<StrategyType>> StrategyFilters { get; }

    /// <summary>One entry per <see cref="TradeStatus"/> value; all selected by default.</summary>
    public IReadOnlyList<FilterItem<TradeStatus>> StatusFilters { get; }

    /// <summary>Button label for the Strategy filter dropdown.</summary>
    public string StrategyFilterLabel =>
        StrategyFilters.All(f => f.IsSelected)
            ? "Strategy: All"
            : $"Strategy: {StrategyFilters.Count(f => f.IsSelected)} selected";

    /// <summary>Button label for the Status filter dropdown.</summary>
    public string StatusFilterLabel =>
        StatusFilters.All(f => f.IsSelected)
            ? "Status: All"
            : $"Status: {StatusFilters.Count(f => f.IsSelected)} selected";

    /// <summary>
    /// Initialises the ViewModel and builds the filter item lists.
    /// </summary>
    /// <param name="repository">Read/write access to the Trades database table.</param>
    /// <param name="dialogs">Used to prompt the user before destructive operations.</param>
    public TradeLogViewModel(ITradeRepository repository, IDialogService dialogs)
    {
        _repository = repository;
        _dialogs = dialogs;

        StrategyFilters = Enum.GetValues<StrategyType>()
            .Select(s => new FilterItem<StrategyType>(s, s.ToDisplayName(), ApplyFilters))
            .ToList();

        StatusFilters = Enum.GetValues<TradeStatus>()
            .Select(s => new FilterItem<TradeStatus>(s, s.ToString(), ApplyFilters))
            .ToList();
    }

    /// <summary>True when the trade collection contains no rows — drives the empty state placeholder.</summary>
    public bool HasNoTrades => Trades.Count == 0;

    /// <summary>
    /// Loads all persisted trades from the database into <see cref="Trades"/> then applies filters.
    /// </summary>
    public async Task InitializeAsync()
    {
        try
        {
            var trades = await _repository.GetAllAsync();
            foreach (var t in trades)
            {
                Trades.Add(t);
                t.PropertyChanged += OnTradePropertyChanged;
            }

            ApplyFilters();
        }
        catch (Exception ex)
        {
            await _dialogs.ShowErrorAsync("Database Error",
                $"Could not load trades from the database.\n\n{ex.Message}");
        }
    }

    /// <summary>
    /// Persists an edited trade row. Normalises <see cref="Trade.Ticker"/> to upper-case.
    /// Validates the trade before writing when its status is Closed;
    /// open trades are saved permissively.
    /// Called from the View when a text cell edit is committed, and from
    /// <see cref="OnTradePropertyChanged"/> when a date picker or dropdown value changes.
    /// </summary>
    /// <param name="trade">The trade row that was just edited.</param>
    public async Task SaveTradeAsync(Trade trade)
    {
        trade.Ticker = trade.Ticker?.ToUpperInvariant() ?? string.Empty;

        var error = Validate(trade);
        if (error is not null)
        {
            await _dialogs.ShowErrorAsync("Validation Error", error);
            return;
        }

        try
        {
            await _repository.UpdateAsync(trade);
            WeakReferenceMessenger.Default.Send(new TradesChangedMessage());
        }
        catch (Exception ex)
        {
            await _dialogs.ShowErrorAsync("Database Error",
                $"Could not save the trade.\n\n{ex.Message}");
        }
    }

    /// <summary>
    /// Trade properties edited through date pickers and dropdowns. These controls have no
    /// DataGrid row-commit event, so a change to any of them is saved immediately.
    /// Text columns are saved on row commit instead (see the View's <c>RowEditEnded</c> handler).
    /// </summary>
    private static readonly HashSet<string> AutoSaveProperties =
    [
        nameof(Trade.OpenDate),
        nameof(Trade.CloseDate),
        nameof(Trade.ExpirationDate),
        nameof(Trade.StrategyType),
        nameof(Trade.Status),
    ];

    /// <summary>
    /// Saves a trade when one of its <see cref="AutoSaveProperties"/> changes.
    /// PropertyChanged only fires when the user's edit writes to the trade — not when a row
    /// is loaded or recycled by the grid — so this never triggers spurious saves.
    /// </summary>
    /// <remarks>
    /// One edit can change several properties at once (e.g. changing the open date of a 0DTE trade
    /// also moves its expiration date). <see cref="Task.Yield"/> defers the save until the current
    /// edit has finished, and <see cref="_pendingSaves"/> collapses those changes into a single save.
    /// </remarks>
    private async void OnTradePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not Trade trade || e.PropertyName is null || !AutoSaveProperties.Contains(e.PropertyName))
            return;

        if (!_pendingSaves.Add(trade))
            return;

        await Task.Yield();
        _pendingSaves.Remove(trade);
        await SaveTradeAsync(trade);
    }

    /// <summary>Trades with an auto-save already queued for the current edit.</summary>
    private readonly HashSet<Trade> _pendingSaves = [];

    /// <summary>
    /// Validates a trade before it is persisted.
    /// On every save, a typed entry/exit time that is not a valid <c>HH:mm</c> time is rejected.
    /// Beyond that, open trades are saved permissively — incomplete fields are expected while a
    /// position is live. Closed trades must have all fields required to compute P/L and appear
    /// correctly in Analytics and the Calendar.
    /// </summary>
    /// <param name="trade">The trade to validate.</param>
    /// <returns>
    /// A user-facing error message if validation fails; <see langword="null"/> if the trade is valid.
    /// </returns>
    private static string? Validate(Trade trade)
    {
        if (trade.HasInvalidEntryTimeText)
            return $"Entry time \"{trade.EntryTimeText}\" is not valid. Use 24h HH:mm, e.g. 10:32.";
        if (trade.HasInvalidExitTimeText)
            return $"Exit time \"{trade.ExitTimeText}\" is not valid. Use 24h HH:mm, e.g. 15:45.";

        if (trade.Status == TradeStatus.Open)
            return null;

        if (string.IsNullOrWhiteSpace(trade.Ticker))
            return "Ticker must not be empty.";
        if (trade.EntryPrice < 0)
            return "Entry price must be zero or greater.";
        if (trade.Quantity <= 0)
            return "Contracts must be greater than zero.";
        if (trade.Fees < 0)
            return "Fees must be zero or greater.";
        if (trade.ClosingPrice is null)
            return "Closing price is required for closed trades.";
        if (trade.CloseDate is null)
            return "Close date is required for closed trades.";
        if (trade.CloseDate < trade.OpenDate)
            return "Close date must be on or after the open date.";
        if (trade.EntryTime is null)
            return "Entry time is required for closed trades.";
        if (trade.ExitTime is null)
            return "Exit time is required for closed trades.";
        if (trade.CloseDate == trade.OpenDate && trade.ExitTime < trade.EntryTime)
            return "Exit time must be at or after the entry time for a same-day trade.";
        if (trade.ExpirationDate < trade.OpenDate)
            return "Expiration date must be on or after the open date.";
        if (trade.CloseDate > trade.ExpirationDate)
            return "Close date must be on or before the expiration date.";

        return null;
    }

    /// <summary>Appends a new blank trade row and selects it for immediate editing.</summary>
    [RelayCommand]
    private async Task AddTradeAsync()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        await InsertAndSelectAsync(new Trade
        {
            Ticker = "NEW",
            StrategyType = StrategyType.ShortPut,
            OpenDate = today,
            ExpirationDate = today,
            Status = TradeStatus.Open,
            Quantity = 1,
            EntryPrice = 0m,
        });
    }

    /// <summary>
    /// Creates a new open trade for today that repeats the source trade's setup
    /// (Ticker, Strategy, Strike(s) and Contracts). Every other field starts empty, Fees = 0.
    /// The copy is saved immediately, then selected so it can be filled in.
    /// </summary>
    /// <param name="source">Trade to copy. Does nothing when <see langword="null"/>.</param>
    [RelayCommand]
    private async Task DuplicateTradeAsync(Trade? source)
    {
        if (source is null) return;

        var today = DateOnly.FromDateTime(DateTime.Today);
        await InsertAndSelectAsync(new Trade
        {
            Ticker = source.Ticker,
            StrategyType = source.StrategyType,
            Strike = source.Strike,
            Quantity = source.Quantity,
            OpenDate = today,
            ExpirationDate = today,
            Status = TradeStatus.Open,
            EntryPrice = 0m,
            Fees = 0m,
        });
    }

    /// <summary>
    /// Saves a new trade to the database, adds it to the grid, broadcasts
    /// <see cref="TradesChangedMessage"/>, and selects it (the View scrolls the selection into view).
    /// </summary>
    /// <param name="trade">The unsaved trade to insert.</param>
    private async Task InsertAndSelectAsync(Trade trade)
    {
        try
        {
            trade.Id = await _repository.AddAsync(trade);
            WeakReferenceMessenger.Default.Send(new TradesChangedMessage());
            Trades.Add(trade);
            trade.PropertyChanged += OnTradePropertyChanged;
            ApplyFilters();
            SelectedTrade = trade;
        }
        catch (Exception ex)
        {
            await _dialogs.ShowErrorAsync("Database Error",
                $"Could not add the trade.\n\n{ex.Message}");
        }
    }

    /// <summary>
    /// Deletes the given trade after a confirmation prompt.
    /// Removes the row from both <see cref="Trades"/> and the database.
    /// </summary>
    /// <param name="trade">Trade to delete. Does nothing when <see langword="null"/>.</param>
    [RelayCommand]
    private async Task DeleteTradeAsync(Trade? trade)
    {
        if (trade is null) return;

        if (!await _dialogs.ConfirmAsync($"Delete the {trade.Ticker} trade? This cannot be undone."))
            return;

        try
        {
            await _repository.DeleteAsync(trade.Id);
            WeakReferenceMessenger.Default.Send(new TradesChangedMessage());
            trade.PropertyChanged -= OnTradePropertyChanged;
            Trades.Remove(trade);
            ApplyFilters();
        }
        catch (Exception ex)
        {
            await _dialogs.ShowErrorAsync("Database Error",
                $"Could not delete the trade.\n\n{ex.Message}");
        }
    }

    /// <summary>
    /// Rebuilds <see cref="FilteredTrades"/> from <see cref="Trades"/> using all active filters.
    /// All three filters are combined with AND logic; an unset filter matches every trade.
    /// </summary>
    private void ApplyFilters()
    {
        var ticker = FilterTicker?.Trim() ?? string.Empty;
        var strategies = StrategyFilters.Where(f => f.IsSelected).Select(f => f.Value).ToHashSet();
        var statuses = StatusFilters.Where(f => f.IsSelected).Select(f => f.Value).ToHashSet();

        FilteredTrades.Clear();
        foreach (var t in Trades)
        {
            if (!string.IsNullOrEmpty(ticker) &&
                !(t.Ticker?.Contains(ticker, StringComparison.OrdinalIgnoreCase) ?? false))
                continue;
            if (!strategies.Contains(t.StrategyType))
                continue;
            if (!statuses.Contains(t.Status))
                continue;
            FilteredTrades.Add(t);
        }

        OnPropertyChanged(nameof(StrategyFilterLabel));
        OnPropertyChanged(nameof(StatusFilterLabel));
        OnPropertyChanged(nameof(HasNoTrades));
    }

    /// <summary>Selects all strategy filter options.</summary>
    [RelayCommand]
    private void SelectAllStrategyFilters()
    {
        foreach (var f in StrategyFilters)
            f.IsSelected = true;
    }

    /// <summary>Deselects all strategy filter options.</summary>
    [RelayCommand]
    private void ClearStrategyFilters()
    {
        foreach (var f in StrategyFilters)
            f.IsSelected = false;
    }

    /// <summary>Selects all status filter options.</summary>
    [RelayCommand]
    private void SelectAllStatusFilters()
    {
        foreach (var f in StatusFilters)
            f.IsSelected = true;
    }

    /// <summary>Deselects all status filter options.</summary>
    [RelayCommand]
    private void ClearStatusFilters()
    {
        foreach (var f in StatusFilters)
            f.IsSelected = false;
    }

    partial void OnFilterTickerChanged(string value) => ApplyFilters();
}
