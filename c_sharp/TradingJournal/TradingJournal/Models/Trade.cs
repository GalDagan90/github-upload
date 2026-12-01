using System;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TradingJournal.Models;

/// <summary>
/// Represents a single options trade entry in the journal (mostly 0DTE, occasionally 1DTE).
/// Properties map 1-to-1 to the Trades SQLite table columns.
/// <see cref="PL"/> and <see cref="GL"/> are computed from other fields and are never set directly.
/// </summary>
public class Trade : ObservableObject
{
    /// <summary>Standard index option contract multiplier (SPX, XSP).</summary>
    private const decimal ContractMultiplier = 100m;

    /// <summary>Database primary key. Zero until the row has been persisted.</summary>
    public int Id { get; set; }

    /// <summary>Ticker symbol (e.g. "SPX"). Always stored upper-case.</summary>
    public string Ticker { get; set; } = string.Empty;

    private StrategyType _strategyType;
    /// <summary>The options strategy applied to this position.</summary>
    public StrategyType StrategyType
    {
        get => _strategyType;
        set
        {
            if (SetProperty(ref _strategyType, value))
            {
                OnPropertyChanged(nameof(PL));
                OnPropertyChanged(nameof(GL));
            }
        }
    }

    /// <summary>
    /// Strike price(s) as free-text.
    /// Single-leg: "5800". Spread: "5780/5770". Iron condor: "5750/5760/5840/5850".
    /// No parsing or validation is performed — stored exactly as entered.
    /// </summary>
    public string? Strike { get; set; }

    private DateOnly _openDate;
    /// <summary>
    /// Date the position was opened. When the expiration date currently equals the open date
    /// (a 0DTE trade), changing the open date moves the expiration date with it.
    /// </summary>
    public DateOnly OpenDate
    {
        get => _openDate;
        set
        {
            if (_openDate == value) return;
            var expirationFollows = _expirationDate == _openDate;
            _openDate = value;
            if (expirationFollows)
                _expirationDate = value;

            OnPropertyChanged(nameof(OpenDate));
            if (expirationFollows)
                OnPropertyChanged(nameof(ExpirationDate));
        }
    }

    private TimeOnly? _entryTime;
    /// <summary>Intraday entry time (US Eastern, 24h). Null while not yet entered.</summary>
    public TimeOnly? EntryTime
    {
        get => _entryTime;
        set
        {
            if (SetProperty(ref _entryTime, value))
                OnPropertyChanged(nameof(EntryTimeText));
        }
    }

    private string? _invalidEntryTimeText;
    /// <summary>
    /// Text form of <see cref="EntryTime"/> for the grid's text cell (<c>HH:mm</c>).
    /// Valid input (<c>H:mm</c>) or empty text updates <see cref="EntryTime"/>; invalid input is kept
    /// as typed so it stays visible, and <see cref="EntryTime"/> is left unchanged.
    /// </summary>
    public string? EntryTimeText
    {
        get => _invalidEntryTimeText ?? FormatTime(EntryTime);
        set
        {
            if (TryParseTime(value, out var time))
            {
                _invalidEntryTimeText = null;
                EntryTime = time;
            }
            else
            {
                _invalidEntryTimeText = value;
            }
            OnPropertyChanged(nameof(EntryTimeText));
        }
    }

    /// <summary>True when the last text typed for the entry time could not be parsed.</summary>
    public bool HasInvalidEntryTimeText => _invalidEntryTimeText is not null;

    private DateOnly? _closeDate;
    /// <summary>Date the position was closed. Null when the position is still open.</summary>
    public DateOnly? CloseDate
    {
        get => _closeDate;
        set => SetProperty(ref _closeDate, value);
    }

    private TimeOnly? _exitTime;
    /// <summary>Intraday exit time (US Eastern, 24h). Null when the position is still open.</summary>
    public TimeOnly? ExitTime
    {
        get => _exitTime;
        set
        {
            if (SetProperty(ref _exitTime, value))
                OnPropertyChanged(nameof(ExitTimeText));
        }
    }

    private string? _invalidExitTimeText;
    /// <summary>
    /// Text form of <see cref="ExitTime"/> for the grid's text cell (<c>HH:mm</c>).
    /// Behaves like <see cref="EntryTimeText"/>.
    /// </summary>
    public string? ExitTimeText
    {
        get => _invalidExitTimeText ?? FormatTime(ExitTime);
        set
        {
            if (TryParseTime(value, out var time))
            {
                _invalidExitTimeText = null;
                ExitTime = time;
            }
            else
            {
                _invalidExitTimeText = value;
            }
            OnPropertyChanged(nameof(ExitTimeText));
        }
    }

    /// <summary>True when the last text typed for the exit time could not be parsed.</summary>
    public bool HasInvalidExitTimeText => _invalidExitTimeText is not null;

    private DateOnly _expirationDate;
    /// <summary>
    /// Options expiration date. Set to <see cref="OpenDate"/> when a trade is added (0DTE);
    /// changed by the user only for 1DTE trades.
    /// </summary>
    public DateOnly ExpirationDate
    {
        get => _expirationDate;
        set => SetProperty(ref _expirationDate, value);
    }

    private decimal _entryPrice;
    /// <summary>
    /// Premium per contract at entry (collected for short strategies, paid for long strategies).
    /// Stored as <see langword="decimal"/> to avoid floating-point drift.
    /// </summary>
    public decimal EntryPrice
    {
        get => _entryPrice;
        set
        {
            if (SetProperty(ref _entryPrice, value))
            {
                OnPropertyChanged(nameof(PL));
                OnPropertyChanged(nameof(GL));
            }
        }
    }

    private decimal? _closingPrice;
    /// <summary>
    /// Premium per contract at close; settlement value if held to expiration (0 if expired worthless).
    /// Null when the position is still open.
    /// </summary>
    public decimal? ClosingPrice
    {
        get => _closingPrice;
        set
        {
            if (SetProperty(ref _closingPrice, value))
            {
                OnPropertyChanged(nameof(PL));
                OnPropertyChanged(nameof(GL));
            }
        }
    }

    private int _quantity;
    /// <summary>Number of contracts.</summary>
    public int Quantity
    {
        get => _quantity;
        set
        {
            if (SetProperty(ref _quantity, value))
                OnPropertyChanged(nameof(GL));
        }
    }

    private decimal _fees;
    /// <summary>
    /// Total commissions plus exchange/regulatory fees for the whole trade (open + close), in dollars.
    /// </summary>
    public decimal Fees
    {
        get => _fees;
        set
        {
            if (SetProperty(ref _fees, value))
                OnPropertyChanged(nameof(GL));
        }
    }

    /// <summary>
    /// Realized gross profit or loss per contract, before fees.
    /// Short strategies: <c>EntryPrice − ClosingPrice</c>.
    /// Long strategies (Long Call, Long Put): <c>ClosingPrice − EntryPrice</c>.
    /// Null when <see cref="ClosingPrice"/> is not yet set.
    /// </summary>
    public decimal? PL
    {
        get
        {
            if (ClosingPrice is null) return null;
            return IsLongStrategy(StrategyType)
                ? ClosingPrice.Value - EntryPrice
                : EntryPrice - ClosingPrice.Value;
        }
    }

    /// <summary>
    /// Total dollar gain or loss, net of fees: <c>PL × Quantity × 100 − Fees</c>.
    /// Null when <see cref="PL"/> is null.
    /// </summary>
    public decimal? GL
    {
        get
        {
            if (PL is null) return null;
            return PL.Value * Quantity * ContractMultiplier - Fees;
        }
    }

    private TradeStatus _status;
    /// <summary>Current lifecycle state of the position.</summary>
    public TradeStatus Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    private string? _notes;
    /// <summary>Free-form, possibly multi-line market-context notes for this trade.</summary>
    public string? Notes
    {
        get => _notes;
        set
        {
            if (SetProperty(ref _notes, value))
            {
                OnPropertyChanged(nameof(NotesPreview));
                OnPropertyChanged(nameof(HasNotes));
            }
        }
    }

    /// <summary>True when <see cref="Notes"/> contains any non-whitespace text.</summary>
    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);

    /// <summary>
    /// First line of <see cref="Notes"/> (leading blank lines skipped) for one-line previews.
    /// Empty when there are no notes. Truncation with an ellipsis is left to the view.
    /// </summary>
    public string NotesPreview
    {
        get
        {
            if (!HasNotes) return string.Empty;
            var text = Notes!.TrimStart();
            var end = text.IndexOfAny(['\r', '\n']);
            return (end < 0 ? text : text[..end]).TrimEnd();
        }
    }

    /// <summary>
    /// Returns whether the strategy is a long (debit) strategy, i.e. one that profits when the
    /// option price rises. All other strategies, including Custom, are treated as short.
    /// </summary>
    /// <param name="strategy">The strategy to classify.</param>
    /// <returns><see langword="true"/> for Long Call and Long Put; otherwise <see langword="false"/>.</returns>
    public static bool IsLongStrategy(StrategyType strategy) =>
        strategy is StrategyType.LongCall or StrategyType.LongPut;

    /// <summary>
    /// Parses a time of day typed as 24h <c>H:mm</c> (e.g. "9:45" or "10:32").
    /// Empty or whitespace text is valid and means "no time".
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <param name="time">The parsed time, or <see langword="null"/> for empty text or a parse failure.</param>
    /// <returns><see langword="true"/> when the text is empty or a valid time; otherwise <see langword="false"/>.</returns>
    public static bool TryParseTime(string? text, out TimeOnly? time)
    {
        time = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;

        if (!TimeOnly.TryParseExact(text.Trim(), "H:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var parsed))
            return false;

        time = parsed;
        return true;
    }

    private static string? FormatTime(TimeOnly? time) =>
        time?.ToString("HH:mm", CultureInfo.InvariantCulture);
}
