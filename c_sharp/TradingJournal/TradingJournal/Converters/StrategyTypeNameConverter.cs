using System;
using System.Globalization;
using Avalonia.Data.Converters;
using TradingJournal.Models;

namespace TradingJournal.Converters;

/// <summary>
/// Converts a <see cref="StrategyType"/> to its display name (e.g. "Put Credit Spread")
/// for item templates such as the Trade Log's Strategy dropdown.
/// </summary>
public sealed class StrategyTypeNameConverter : IValueConverter
{
    /// <summary>Shared singleton instance for use as a static resource in AXAML.</summary>
    public static readonly StrategyTypeNameConverter Instance = new();

    /// <inheritdoc/>
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is StrategyType s ? s.ToDisplayName() : value?.ToString();

    /// <inheritdoc/>
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
