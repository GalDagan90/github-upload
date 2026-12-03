using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using TradingJournal.Contracts;
using TradingJournal.Models;

namespace TradingJournal.Services;

/// <summary>
/// SQLite-backed implementation of <see cref="ITradeRepository"/>.
/// Each method opens its own connection — SQLite connections are lightweight
/// and this avoids shared-state bugs across async calls.
/// </summary>
public class SqliteTradeRepository : ITradeRepository
{
    private const string DateFormat = "yyyy-MM-dd";
    private const string TimeFormat = "HH:mm";

    private readonly string _connectionString =
        $"Data Source={DatabaseInitializer.DatabasePath}";

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Trade>> GetAllAsync()
    {
        var trades = new List<Trade>();

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, Ticker, StrategyType, Strike, OpenDate, EntryTime, CloseDate, ExitTime,
                   ExpirationDate, EntryPrice, ClosingPrice, Quantity, Fees, Status, Notes
            FROM Trades
            ORDER BY OpenDate DESC, EntryTime DESC
            """;

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            try
            {
                trades.Add(MapRow(reader));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TradingJournal] Skipped corrupt trade row: {ex.Message}");
            }
        }

        return trades;
    }

    /// <inheritdoc/>
    public async Task<int> AddAsync(Trade trade)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Trades (Ticker, StrategyType, Strike, OpenDate, EntryTime, CloseDate, ExitTime,
                                ExpirationDate, EntryPrice, ClosingPrice, Quantity, Fees,
                                PL, GL, Status, Notes)
            VALUES (@Ticker, @StrategyType, @Strike, @OpenDate, @EntryTime, @CloseDate, @ExitTime,
                    @ExpirationDate, @EntryPrice, @ClosingPrice, @Quantity, @Fees,
                    @PL, @GL, @Status, @Notes);
            SELECT last_insert_rowid();
            """;

        BindAll(command, trade);
        var rowId = (long)(await command.ExecuteScalarAsync())!;
        return (int)rowId;
    }

    /// <inheritdoc/>
    public async Task UpdateAsync(Trade trade)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Trades
            SET Ticker = @Ticker, StrategyType = @StrategyType, Strike = @Strike,
                OpenDate = @OpenDate, EntryTime = @EntryTime,
                CloseDate = @CloseDate, ExitTime = @ExitTime,
                ExpirationDate = @ExpirationDate,
                EntryPrice = @EntryPrice, ClosingPrice = @ClosingPrice,
                Quantity = @Quantity, Fees = @Fees,
                PL = @PL, GL = @GL, Status = @Status, Notes = @Notes
            WHERE Id = @Id
            """;

        BindAll(command, trade);
        command.Parameters.AddWithValue("@Id", trade.Id);
        await command.ExecuteNonQueryAsync();
    }

    /// <inheritdoc/>
    public async Task DeleteAsync(int id)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Trades WHERE Id = @Id";
        command.Parameters.AddWithValue("@Id", id);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Binds all Trade fields to the command parameters shared by INSERT and UPDATE.
    /// </summary>
    private static void BindAll(SqliteCommand cmd, Trade t)
    {
        cmd.Parameters.AddWithValue("@Ticker", t.Ticker);
        cmd.Parameters.AddWithValue("@StrategyType", (int)t.StrategyType);
        cmd.Parameters.AddWithValue("@Strike", (object?)t.Strike ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@OpenDate", FormatDate(t.OpenDate));
        cmd.Parameters.AddWithValue("@EntryTime", t.EntryTime is TimeOnly et ? FormatTime(et) : DBNull.Value);
        cmd.Parameters.AddWithValue("@CloseDate", t.CloseDate is DateOnly cd ? FormatDate(cd) : DBNull.Value);
        cmd.Parameters.AddWithValue("@ExitTime", t.ExitTime is TimeOnly xt ? FormatTime(xt) : DBNull.Value);
        cmd.Parameters.AddWithValue("@ExpirationDate", FormatDate(t.ExpirationDate));
        cmd.Parameters.AddWithValue("@EntryPrice", FormatDecimal(t.EntryPrice));
        cmd.Parameters.AddWithValue("@ClosingPrice", t.ClosingPrice is decimal cp ? FormatDecimal(cp) : DBNull.Value);
        cmd.Parameters.AddWithValue("@Quantity", t.Quantity);
        cmd.Parameters.AddWithValue("@Fees", FormatDecimal(t.Fees));
        cmd.Parameters.AddWithValue("@PL", t.PL is decimal pl ? FormatDecimal(pl) : DBNull.Value);
        cmd.Parameters.AddWithValue("@GL", t.GL is decimal gl ? FormatDecimal(gl) : DBNull.Value);
        cmd.Parameters.AddWithValue("@Status", (int)t.Status);
        cmd.Parameters.AddWithValue("@Notes", (object?)t.Notes ?? DBNull.Value);
    }

    /// <summary>
    /// Maps a single reader row to a <see cref="Trade"/> instance.
    /// Column order must match the SELECT in <see cref="GetAllAsync"/>.
    /// </summary>
    private static Trade MapRow(SqliteDataReader r) => new()
    {
        Id             = r.GetInt32(0),
        Ticker         = r.GetString(1),
        StrategyType   = ParseEnum<StrategyType>(r.GetInt32(2)),
        Strike         = r.IsDBNull(3) ? null : r.GetString(3),
        OpenDate       = ParseDate(r.GetString(4)),
        EntryTime      = r.IsDBNull(5) ? null : ParseTime(r.GetString(5)),
        CloseDate      = r.IsDBNull(6) ? null : ParseDate(r.GetString(6)),
        ExitTime       = r.IsDBNull(7) ? null : ParseTime(r.GetString(7)),
        ExpirationDate = ParseDate(r.GetString(8)),
        EntryPrice     = ParseDecimal(r.GetString(9)),
        ClosingPrice   = r.IsDBNull(10) ? null : ParseDecimal(r.GetString(10)),
        Quantity       = r.GetInt32(11),
        Fees           = ParseDecimal(r.GetString(12)),
        Status         = ParseEnum<TradeStatus>(r.GetInt32(13)),
        Notes          = r.IsDBNull(14) ? null : r.GetString(14),
    };

    private static string FormatDate(DateOnly d) => d.ToString(DateFormat, CultureInfo.InvariantCulture);

    private static string FormatTime(TimeOnly t) => t.ToString(TimeFormat, CultureInfo.InvariantCulture);

    private static string FormatDecimal(decimal d) => d.ToString(CultureInfo.InvariantCulture);

    private static DateOnly ParseDate(string s) =>
        DateOnly.ParseExact(s, DateFormat, CultureInfo.InvariantCulture);

    private static TimeOnly ParseTime(string s) =>
        TimeOnly.ParseExact(s, TimeFormat, CultureInfo.InvariantCulture);

    /// <summary>
    /// Converts a stored integer to an enum value, rejecting numbers the enum does not define
    /// (e.g. a strategy removed in the 0DTE redesign) so the row is skipped as corrupt.
    /// </summary>
    private static T ParseEnum<T>(int value) where T : struct, Enum =>
        Enum.IsDefined(typeof(T), value)
            ? (T)Enum.ToObject(typeof(T), value)
            : throw new FormatException($"Unknown {typeof(T).Name} value {value}.");

    private static decimal ParseDecimal(string s) =>
        decimal.Parse(s, CultureInfo.InvariantCulture);
}
