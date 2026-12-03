using System;

namespace TradingJournal.ViewModels;

/// <summary>
/// Lightweight summary of a single trade shown in the Calendar day popover.
/// </summary>
/// <param name="Ticker">The traded ticker symbol.</param>
/// <param name="Strategy">Display name of the strategy type.</param>
/// <param name="GL">Total dollar gain/loss for this trade, net of fees.</param>
/// <param name="Notes">Free-form market-context notes; null or empty when there are none.</param>
/// <param name="OpenDate">Date the trade was opened; first part of the sort key.</param>
/// <param name="EntryTime">Intraday entry time; second part of the sort key. Null sorts last.</param>
public record TradeSummary(
    string Ticker,
    string Strategy,
    decimal? GL,
    string? Notes,
    DateOnly OpenDate,
    TimeOnly? EntryTime)
{
    /// <summary>G/L formatted as currency (e.g. "$1,234.56"), or "—" when not yet realized.</summary>
    public string GLFormatted => GL.HasValue ? $"${GL.Value:N2}" : "—";

    /// <summary>G/L as a non-null value for sign-based coloring (0 when not realized).</summary>
    public decimal GLValue => GL ?? 0m;

    /// <summary>True when <see cref="Notes"/> contains any non-whitespace text.</summary>
    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);

    /// <summary>
    /// First non-blank line of <see cref="Notes"/> for the collapsed one-line preview.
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

    /// <summary>Full notes for the expanded entry, or a placeholder when there are none.</summary>
    public string FullNotes => HasNotes ? Notes!.Trim() : "No notes.";
}
