namespace TradingJournal.Models;

/// <summary>
/// Represents the current lifecycle state of a trade position.
/// Integer values are persisted to the database — do not renumber existing members.
/// </summary>
public enum TradeStatus
{
    /// <summary>Position is still open.</summary>
    Open = 0,

    /// <summary>
    /// Position has been closed for a realized gain or loss — either bought/sold back,
    /// or held to expiration (closing price = settlement value, 0 if expired worthless).
    /// </summary>
    Closed = 1,
}
