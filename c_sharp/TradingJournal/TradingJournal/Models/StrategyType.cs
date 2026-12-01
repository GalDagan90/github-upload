namespace TradingJournal.Models;

/// <summary>
/// Identifies the options strategy used for a given trade entry.
/// Integer values are persisted to the database — do not renumber existing members.
/// </summary>
public enum StrategyType
{
    /// <summary>Short Put — sell a put option, collecting premium.</summary>
    ShortPut = 0,

    /// <summary>Short Call — sell a call option, collecting premium.</summary>
    ShortCall = 1,

    /// <summary>Put Credit Spread — sell a higher-strike put and buy a lower-strike put.</summary>
    PutCreditSpread = 2,

    /// <summary>Call Credit Spread — sell a lower-strike call and buy a higher-strike call.</summary>
    CallCreditSpread = 3,

    /// <summary>Iron Condor — a put credit spread and a call credit spread on the same underlying.</summary>
    IronCondor = 4,

    /// <summary>Short Strangle — sell an out-of-the-money put and an out-of-the-money call.</summary>
    ShortStrangle = 5,

    /// <summary>Long Call — buy a call option.</summary>
    LongCall = 6,

    /// <summary>Long Put — buy a put option.</summary>
    LongPut = 7,

    /// <summary>Any strategy not covered by the predefined values. Treated as a short (credit) strategy for P/L.</summary>
    Custom = 8,
}
