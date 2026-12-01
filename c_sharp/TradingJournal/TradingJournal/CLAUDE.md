# Trading Journal

A personal Avalonia desktop app for logging and analyzing 0DTE (occasionally 1DTE) index options trades on SPX and XSP.

## Tech Stack

- **UI Framework**: Avalonia 12.0.1 with FluentTheme
- **Runtime**: .NET 9 (net9.0-windows, x64)
- **Language**: C#
- **MVVM**: CommunityToolkit.Mvvm — all logic lives in ViewModels; no logic in code-behind
- **Charts**: LiveChartsCore.SkiaSharpView.Avalonia
- **Data Grid**: Avalonia.Controls.DataGrid
- **Database**: Microsoft.Data.Sqlite (local storage)
- **UI files**: `.axaml` (Avalonia XAML); compiled bindings enabled globally via `AvaloniaUseCompiledBindingsByDefault=true`

## Architecture

MVVM strict mode — code-behind files contain only UI wiring (`InitializeComponent`, `DataContext` assignment). All state, commands, and business logic belong in ViewModels.

```
TradingJournal/
├── Models/           # Plain data classes (Trade, OptionLeg, Strategy, etc.)
├── ViewModels/       # CommunityToolkit.Mvvm ObservableObject subclasses
├── Views/            # AXAML pages and controls (minimal code-behind)
├── Services/         # Concrete implementations (SqliteTradeRepository, etc.)
├── Contracts/        # Service interfaces (ITradeRepository, ISettingsService, IDatabaseInitializer)
└── Assets/           # Icons, images
```

### Contracts

- `ITradeRepository` — `GetAllAsync`, `AddAsync`, `UpdateAsync`, `DeleteAsync`
- `ISettingsService` — `GetAsync(key)` / `SetAsync(key, value)` for the SQLite Settings table
- `IDatabaseInitializer` — `InitializeAsync()` called at app startup

ViewModels depend only on these interfaces; concrete implementations live in `Services/`.

### ViewLocator

`ViewLocator.cs` is already scaffolded. It resolves a ViewModel type to its corresponding View by replacing `ViewModel` with `View` in the fully-qualified type name. Follow this convention: every `FooViewModel` must have a matching `FooView` (UserControl or Window) in the `Views/` folder.

## Avalonia-Specific Patterns

### Compiled Bindings

`AvaloniaUseCompiledBindingsByDefault=true` is set in the project file. This means every `{Binding}` in AXAML is compiled by default. **`x:DataType` is mandatory on every View, UserControl, and DataTemplate** — omitting it causes silent binding failures at runtime.

```xml
<!-- Required on every root element and every DataTemplate -->
<UserControl x:DataType="vm:MyViewModel" ...>
<DataTemplate x:DataType="vm:CalendarDayViewModel">
```

Use `{ReflectionBinding}` only when a compiled binding is genuinely not possible.

### Theme

- Set via `Application.RequestedThemeVariant` at runtime (`"Light"`, `"Dark"`, `"Default"`)
- Persisted to the SQLite `Settings` table under key `"AppTheme"` using `ISettingsService`
- No `Windows.Storage` or any `Windows.*` namespace — keep ViewModels platform-agnostic

### DevTools

Avalonia DevTools are enabled in Debug builds (`WithDeveloperTools()` in `Program.cs`). Press F12 at runtime to inspect the visual/logical tree and live styles.

---

## Domain

### Scope

- **Options only** — no stock trades.
- **Underlyings**: currently SPX and XSP (cash-settled, multiplier 100), but other instruments may be traded in the future — never hardcode the ticker list.
- **Holding period**: mostly 0DTE (expiration = open date); occasionally 1DTE.

### Strategies (`StrategyType` enum)

- Short Put
- Short Call
- Put Credit Spread
- Call Credit Spread
- Iron Condor
- Short Strangle
- Long Call
- Long Put
- Custom / other

### Key Fields per Trade Entry

- Ticker symbol (free text)
- Strategy type (enum)
- Open date / close date
- Entry time / exit time — intraday time of day, US Eastern market time, 24h `HH:mm`
- Expiration date — defaults to the open date when a trade is added (0DTE); editable for 1DTE
- Strike(s): stored as free-text to support both single-leg ("5800") and multi-leg strategies ("5780/5770" for spreads, "5750/5760/5840/5850" for iron condors). No parsing or validation on this field — entered exactly as the user types it.
- Entry price / closing price (premium per contract)
- Number of contracts
- Fees — total commissions + exchange/regulatory fees for the whole trade (open + close), in dollars
- Realized P/L and G/L (computed)
- Notes — market context (see Notes Bubble)

---

## Main Window Layout

Three tabs in the main window (designed for easy future expansion):

1. **Trade Log**
2. **Analytics**
3. **Calendar**

### Theme Toggle

- Dark/light mode toggle button visible at all times (top-right of the nav header)
- Calls `Application.Current.RequestedThemeVariant = ThemeVariant.Light / Dark`
- Selected theme read from and written to the SQLite `Settings` table on startup and change

---

## Trade Log Tab

A full-width `DataGrid` (`Avalonia.Controls.DataGrid`) showing all trades, **one row per trade**.

### Inline Editing

- Every cell is editable directly — clicking a cell activates edit mode for that field
- No separate "edit form"; changes are committed on focus loss or Enter key
- New rows added via an "Add Trade" button (appends a blank row to the grid)

### DataGrid Columns

| Column | Type | Notes |
|---|---|---|
| Ticker | Text | Auto-uppercase on input |
| Strike Price| Text | Nullable; single strike or slash-separated for multi-leg e.g. "5780/5770", "5750/5760/5840/5850" |
| Strategy | Dropdown | Bound to `StrategyType` enum |
| Open Date | Date picker | New trades default to today |
| Entry Time | Text (`HH:mm`) | 24h Eastern time, e.g. "10:32"; nullable while being entered |
| Close Date | Date picker | Nullable — empty when position is still open |
| Exit Time | Text (`HH:mm`) | Nullable — empty when position is still open |
| Expiration Date | Date picker | Defaults to Open Date; change only for 1DTE |
| Entry Price | Decimal | Per-contract premium |
| Closing Price | Decimal | Nullable — filled when position is closed; settlement value if held to expiration (0 if expired worthless) |
| Contracts | Integer | |
| Fees ($) | Decimal | Total fees for the trade; defaults to 0 |
| P/L ($) | Decimal | Realized profit/loss per contract (gross, before fees) |
| G/L ($) | Decimal | Total dollar gain/loss, net of fees |
| Status | Dropdown | `Open` / `Closed` |
| Notes | Text | Free-form; edited in a Notes Bubble (see below), not inline |

### Notes Bubble

Notes hold market context (e.g. "SPX gapped up, VIX 14, faded at open, entered after 10:30 reversal") and are often several lines long, so they are not edited inline.

- **Cell display**: shows a single-line preview of the note (first line, trimmed with ellipsis via `TextTrimming="CharacterEllipsis"`). An empty note shows a muted placeholder ("Add note…"). Hovering the cell shows the full note in a `ToolTip`.
- **Opening**: clicking the cell opens a `Flyout` (the "bubble") anchored to the cell, placed below/right of it.
- **Bubble content**:
  - A multi-line `TextBox` bound two-way to `Trade.Notes` with `AcceptsReturn="True"`, `TextWrapping="Wrap"`, ~360 px wide, ~180 px min height, max height ~400 px with vertical scrolling
  - The TextBox receives focus automatically when the bubble opens, with the caret at the end of the text
  - Header label showing the trade's ticker and open date so it's clear which trade is being annotated
- **Closing / saving**: the bubble closes on click outside or `Esc`. On close, the trade is saved through the same `SaveTradeAsync` path used by other cell edits (validation rules apply as normal). `Enter` inserts a new line; it does not close the bubble.
- **Implementation**: use a `DataGridTemplateColumn` whose `CellTemplate` contains the preview + `FlyoutBase.AttachedFlyout`. Opening the flyout and forwarding its `Closed` event to the ViewModel's save command is an acceptable use of code-behind (same exception as the Calendar Flyouts).

### Status Rules

- **Open**: position not yet closed
- **Closed**: position closed for a gain or loss — either bought/sold back, or held to expiration (Closing Price = settlement value, 0 if expired worthless)

Time values are entered as text and parsed with `TimeOnly.TryParseExact(..., "H:mm", CultureInfo.InvariantCulture, ...)`; unparseable input is rejected by validation.

### Row Context Menu

Right-clicking a row opens a context menu with:

**Duplicate Trade** — for repeating the same setup on a new day:
- Creates a new trade copying the source's Ticker, Strategy, Strike(s), and Contracts
- Open Date and Expiration Date are set to today; Status = Open
- All other fields are reset: Entry/Exit Time, Close Date, Entry/Closing Price, P/L, G/L, Notes empty; Fees = 0
- The new trade is saved to the database immediately and added to the grid, then selected and scrolled into view so it can be filled in
- Triggers a `TradesChangedMessage` like Add Trade does

**Delete Trade**:
- A confirmation dialog is shown before deletion to prevent accidents
- Deletion removes the row from both the `ObservableCollection` and the database

### Toolbar / Filters

A toolbar sits above the DataGrid with the following filters (all combinable, applied simultaneously):

- **Ticker** — free-text search (case-insensitive contains)
- **Strategy** — multi-select dropdown (all `StrategyType` values)
- **Status** — multi-select dropdown (`Open`, `Closed`)

Filtering is live (no submit button) and implemented in the ViewModel via a filtered `ObservableCollection` or `CollectionView`.

---

## Analytics Tab

### P/L and G/L Definitions

- **Short strategies** (Short Put, Short Call, credit spreads, Iron Condor, Short Strangle, and Custom by default) — **P/L** = Entry Price − Closing Price (premium collected minus buyback)
- **Long strategies** (Long Call, Long Put) — **P/L** = Closing Price − Entry Price
- **G/L** = P/L × Contracts × 100 − Fees (net dollar result)

### Data scope

Only **Closed** trades (non-null `CloseDate`, `Status` = Closed) are included in stats and charts. Open trades are excluded because they have no realized P/L.

### Filters

Displayed at the top of the Analytics tab. All filters apply simultaneously. Default state: All Time + empty ticker (shows all closed trades).

**Date range** (segmented toggle buttons):
- All Time
- This Month
- This Year
- Custom (reveals a start-date and end-date `CalendarDatePicker` row)

Applied against `CloseDate`.

**Ticker** — free-text box (case-insensitive contains). Empty = all tickers. If the filters match no trades, stats show zero and charts show empty series.

### Live sync with Trade Log

`AnalyticsViewModel` subscribes to a `TradesChangedMessage` via CommunityToolkit.Mvvm's `WeakReferenceMessenger`. `TradeLogViewModel` broadcasts this message after every save, add, or delete. On receipt, `AnalyticsViewModel` reloads from the repository and refreshes stats and charts. This keeps the Analytics tab current without polling or shared mutable state.

### Summary Stats Row

| Stat | Description |
|---|---|
| Net G/L | Sum of `GL` (net of fees) across filtered closed trades |
| Total Fees | Sum of `Fees` across filtered closed trades |
| Trades | Count of filtered closed trades |
| Win Rate | Winning trades ÷ Trades, as a percentage (a win is `GL` > 0) |
| Average Win | Mean `GL` of winning trades (`GL` > 0); "—" if none |
| Average Loss | Mean `GL` of losing trades (`GL` < 0); "—" if none |

Net G/L, Average Win and Average Loss are colored green if positive, red if negative (`SignBrushConverter`). Win Rate is shown as `0.0%` and is "—" when there are no trades.

### Charts (LiveChartsCore.SkiaSharpView.Avalonia)

Charts are arranged in a responsive grid that reflows based on available window width (2-column wide, 1-column narrow). Implemented using a `WrapPanel` where each chart container has a minimum width of ~450 px.

| Chart | Type | Notes |
|---|---|---|
| Equity Curve | Line chart | Cumulative net G/L over time; one point per closed trade, ordered by CloseDate then ExitTime |
| G/L by Day of Week | Bar chart | Five bars, Mon–Fri (English labels regardless of system locale); sum of net G/L; single uniform color |
| G/L by Strategy | Bar chart | One bar per strategy type used; sum of net G/L; single uniform color |
| G/L by Ticker | Bar chart | One bar per ticker; sum of net G/L; single uniform color |
| Strategies Used | Pie chart | One slice per strategy, sized by trade count |

All charts respect the date-range and ticker filters above.

---

## Calendar Tab

### Monthly Calendar View

- Standard month grid built with `ItemsControl` + `UniformGrid` (Columns=7) as the items panel
- Always 42 items (6 weeks × 7 days) — padding days from the previous/next month are shown greyed out
- Each day cell displays the **total G/L for that day** (sum across all trades with `CloseDate` on that day)

**ViewModel structure:**

```
CalendarViewModel
├── CurrentYear, CurrentMonth  (int)
├── CurrentMonthLabel          ("April 2026")
├── MonthTotalGL               (decimal — net G/L of trades closed in the current month)
├── PreviousMonthCommand / NextMonthCommand
└── Days : ObservableCollection<CalendarDayViewModel>  (always 42 items)

CalendarDayViewModel
├── Date            (DateOnly)
├── DayNumber       (int)
├── IsCurrentMonth  (bool — false for padding days)
├── TotalGL         (decimal? — null means no trades that day)
├── Trades          (List<TradeSummary> — for the day popover, ordered by entry)
└── CellColor       (computed IBrush: green / red / grey)
```

When the month changes, `Days` is rebuilt: find the weekday of the 1st, backfill with days from the prior month, fill the current month, pad to 42 with next-month days.

**Day cell color coding (fixed, theme-independent):**
- Green — net profitable day (G/L > 0)
- Red — net losing day (G/L < 0)
- Grey — no trades closed that day, or padding day

### Navigation

- Previous / Next month `Button`s
- Current month label between them

### Monthly Summary

Below the grid, a single line shows the month's total net G/L (`MonthTotalGL`), colored green/red via `SignBrushConverter`. No other monthly stats.

### Locale

All calendar text must be in English regardless of the system locale (Windows may be set to a non-English language). Use `CultureInfo.InvariantCulture` (or `new CultureInfo("en-US")`) for all date formatting in `CalendarViewModel`:
- Month label: `date.ToString("MMMM yyyy", CultureInfo.InvariantCulture)`
- Day-of-week headers: hardcoded string array `["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"]`

### Day Popover

Clicking a day cell opens a Flyout anchored to that cell.
The Flyout contains a scrollable list of all trades closed that day.

- **Order**: chronological by entry — `OpenDate`, then `EntryTime` (trades with no entry time go last). Times are used for sorting only and are not displayed.
- **Collapsed entry** shows: Ticker, Strategy, G/L, and a one-line notes preview (trimmed with ellipsis; omitted if the note is empty).
- **Expanded entry**: clicking a trade expands it in place to show the full notes — read-only, wrapped, selectable text (so it can be copied). Clicking again collapses it. Several trades may be expanded at once. Implemented with Avalonia's `Expander` control (header = collapsed entry, content = full notes) so no extra ViewModel state is needed.
- Notes are edited only in the Trade Log (Notes Bubble), not here.
- The Flyout has a max height (~450 px) with vertical scrolling, and closes when clicking outside it.
- No hover behavior needed.

`TradeSummary` carries: Ticker, Strategy, GL (+ formatted), Notes, and the sort key (OpenDate + EntryTime).

### Flyouts
Use `FlyoutBase.AttachedFlyout` on day cells in the Calendar tab.
Open programmatically via `FlyoutBase.ShowAttachedFlyout(control)` 
in the code-behind on PointerPressed — this is one of the rare 
acceptable uses of code-behind in this project.
---

## SQLite Schema

```sql
CREATE TABLE IF NOT EXISTS Trades (
    Id              INTEGER PRIMARY KEY AUTOINCREMENT,
    Ticker          TEXT    NOT NULL,   -- uppercase symbol, e.g. "SPX"
    StrategyType    INTEGER NOT NULL,   -- maps to StrategyType enum
    Strike          TEXT,               -- nullable; single value "5800" or multi-leg "5780/5770"
    OpenDate        TEXT    NOT NULL,   -- ISO 8601: YYYY-MM-DD
    EntryTime       TEXT,               -- nullable; HH:mm (24h, US Eastern)
    CloseDate       TEXT,               -- nullable; YYYY-MM-DD
    ExitTime        TEXT,               -- nullable; HH:mm (24h, US Eastern)
    ExpirationDate  TEXT    NOT NULL,   -- YYYY-MM-DD; defaults to OpenDate
    EntryPrice      TEXT    NOT NULL,   -- stored as TEXT to preserve decimal precision
    ClosingPrice    TEXT,               -- nullable
    Quantity        INTEGER NOT NULL,   -- number of contracts
    Fees            TEXT    NOT NULL DEFAULT '0',  -- total fees in dollars
    PL              TEXT,               -- per-contract gross P/L; TEXT for decimal precision
    GL              TEXT,               -- total dollar G/L net of fees; TEXT for decimal precision
    Status          INTEGER NOT NULL DEFAULT 0,  -- 0=Open, 1=Closed
    Notes           TEXT
);

CREATE TABLE IF NOT EXISTS Settings (
    Key     TEXT PRIMARY KEY,
    Value   TEXT NOT NULL
    -- Used keys: "AppTheme" ("Dark"/"Light"), "SchemaVersion"
);
```

### Schema Notes

- Money columns stored as `TEXT` to avoid floating-point drift; parsed as `decimal` in C#.
- `StrategyType` and `Status` stored as their `int` enum values.
- Dates stored as ISO 8601 strings (`YYYY-MM-DD`) for easy sorting and range queries.
- `DatabaseInitializer` runs `CREATE TABLE IF NOT EXISTS` on startup — no separate migration files for the initial schema.
- Add a `SchemaVersion` row to `Settings` when schema migrations become necessary.

---

## Development Guidelines

- Every public type (class, interface, enum, record), member (property, method, constructor), and enum value **must** have an XML `<summary>` doc comment. Use `<param>`, `<returns>`, and `<remarks>` where they add genuine clarity.
- Use `[ObservableProperty]` and `[RelayCommand]` source generators from CommunityToolkit.Mvvm
- Inject services via constructor (no service locator)
- ViewModels must have zero dependencies on Avalonia types — keeps them testable and platform-agnostic
- `x:DataType` is required on every View, UserControl, and DataTemplate (compiled bindings)
- Use `async`/`await` throughout; never block the UI thread
- All money values stored and computed as `decimal` (never `double` or `float`)
- No `Windows.*` namespace usage in ViewModels or Services
- Follow the ViewLocator convention: `FooViewModel` → `FooView` (UserControl in `Views/`)

## Data Storage

The SQLite database file is stored at `%APPDATA%\TradingJournal\trades.db`.
The directory is created on first launch if it does not exist.
This location is writable without admin rights, survives app updates, and is safe from accidental git commits.

---

## Distribution

**Current target:** Single-file `.exe` (`PublishSingleFile` in .NET 9) — simplest for personal use.

## Database File — Debug vs Release

To protect real trade data during development, the database filename differs by build configuration:

- **Debug** → `%APPDATA%\TradingJournal\trades-dev.db`
- **Release** → `%APPDATA%\TradingJournal\trades.db`

Implemented in `DatabaseInitializer` using a compile-time `#if DEBUG` / `#else` block.
Running in Visual Studio (Debug) will never touch the production database.

**Future (final polish step): MSIX installer**
- Add a Windows Application Packaging Project (`.wapproj`) to the solution in Visual Studio
- Configure `Package.appxmanifest` (name, publisher, version, icons, capabilities)
- Sign with a self-signed certificate (personal use) or a commercial certificate (wider distribution)
- Output is a single `.msix` file — double-click installs, registers a Start Menu entry, supports clean uninstall
- No application code changes required — MSIX is purely a packaging layer
- `%APPDATA%` is fully accessible from MSIX packaged apps, so the database path needs no adjustment

---

## Build Order (for Claude Code sessions)

The original options/stock journal (v1) is complete. This is the upgrade to the 0DTE journal (v2), applied to the existing codebase. There is no existing user data, so the schema is changed directly — no migrations; delete the old dev database (`trades-dev.db`) if present.

1. Models — `StrategyType` (remove Covered Call / Cash-Secured Put, rename
   credit spreads, add Short Strangle), `TradeStatus` (Open / Closed only),
   `Trade` new fields: EntryTime, ExitTime, Fees; ExpirationDate non-null;
   remove stock-specific logic; P/L by short vs long strategy, G/L net of fees
2. Data layer — updated `CREATE TABLE`, repository mapping for the new
   columns (`TimeOnly` ↔ `HH:mm`, Fees as TEXT decimal)
3. Trade Log — columns: Entry Time, Exit Time, Fees, Expiration Date
   defaulting to Open Date, Contracts label, Status Open/Closed;
   updated validation rules
4. Trade Log — Notes Bubble (preview cell + Flyout editor, save on close)
5. Trade Log — Duplicate Trade in the row context menu
6. Analytics — stats row: Net G/L, Total Fees, Trades, Win Rate,
   Average Win, Average Loss
7. Analytics — charts: Equity Curve, G/L by Day of Week, G/L by Strategy,
   G/L by Ticker, Strategies Used (pie)
8. Calendar — Day popover: chronological order, notes preview,
   expandable full notes; Monthly Summary unchanged
9. Polish — re-check the Polish Checklist below against the new fields,
   empty states, and error handling

---

## Polish Checklist (Step 9)

### Error Handling (Critical)
- Wrap all `SqliteTradeRepository` methods (`GetAllAsync`, `AddAsync`, `UpdateAsync`, `DeleteAsync`) in try/catch; surface errors to the ViewModel
- Wrap `SqliteSettingsService` methods in try/catch
- Wrap `DatabaseInitializer.InitializeAsync()` in try/catch; on failure show an error dialog and close the app gracefully — never silently crash
- Wrap `App.axaml.cs` init calls in try/catch with a user-visible error dialog
- Guard `SqliteTradeRepository.MapRow()` date and decimal parsing in try/catch; log or skip corrupt rows rather than throwing

### Input Validation (UX)
- Trades are auto-saved on every committed cell edit (row edit end, date picker change, combo change) via `SaveTradeAsync` in `TradeLogViewModel`
- **Open trades** are saved permissively — incomplete fields (no ClosingPrice, no CloseDate) are expected while a position is live
- **Closed trades** are validated before writing to the database; if any rule fails, an error dialog is shown and the DB write is aborted (the invalid value remains visible in the grid so the user can correct it)
- Validation rules for Closed trades (enforced in `TradeLogViewModel.Validate`):
  - Ticker must not be empty
  - EntryPrice must be ≥ 0
  - Quantity must be > 0
  - Fees must be ≥ 0
  - ClosingPrice must not be null
  - CloseDate must not be null
  - CloseDate must be ≥ OpenDate
  - EntryTime and ExitTime must not be null and must parse as `HH:mm`
  - If CloseDate == OpenDate, ExitTime must be ≥ EntryTime
  - ExpirationDate must be ≥ OpenDate
  - CloseDate must be ≤ ExpirationDate (an option can't be closed after it expires)
- On all saves (any status), a non-empty Entry/Exit Time that fails to parse is rejected

### Empty States (UX)
- Remove the dummy-data seed (`SeedDummyDataAsync`); replace with a "No trades yet — click Add Trade to get started" placeholder in the Trade Log when the collection is empty
- In Analytics, show a "No closed trades match the current filters" message instead of empty/zero charts