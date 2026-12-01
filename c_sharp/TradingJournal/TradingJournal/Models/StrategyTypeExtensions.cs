namespace TradingJournal.Models;

/// <summary>Display helpers for <see cref="StrategyType"/>.</summary>
public static class StrategyTypeExtensions
{
    /// <summary>
    /// Returns the user-facing name of a strategy (e.g. "Put Credit Spread"),
    /// used everywhere a strategy is shown: Trade Log dropdown and filter, Analytics and Calendar.
    /// </summary>
    /// <param name="strategy">The strategy to name.</param>
    /// <returns>The display name; falls back to the enum member name for unknown values.</returns>
    public static string ToDisplayName(this StrategyType strategy) => strategy switch
    {
        StrategyType.ShortPut         => "Short Put",
        StrategyType.ShortCall        => "Short Call",
        StrategyType.PutCreditSpread  => "Put Credit Spread",
        StrategyType.CallCreditSpread => "Call Credit Spread",
        StrategyType.IronCondor       => "Iron Condor",
        StrategyType.ShortStrangle    => "Short Strangle",
        StrategyType.LongCall         => "Long Call",
        StrategyType.LongPut          => "Long Put",
        StrategyType.Custom           => "Custom",
        _                             => strategy.ToString(),
    };
}
