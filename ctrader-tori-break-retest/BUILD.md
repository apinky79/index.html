# Fix cTrader build errors (7 errors)

## Step 1 — Match your bot name (most common)

In cTrader Algo, click your robot in the tree and read the **class name** (e.g. `grokbot`).

In the `.cs` file, the line must match **exactly**:

```csharp
namespace cAlgo
{
    public partial class grokbot : Robot   // same as your project
```

Use **`grokbot.cs`** from this folder if your project is named **grokbot**, or rename `ToriBreakRetestBot` → `grokbot` in one place.

## Step 2 — Replace the whole file

Do not merge old and new. **Select all** in your `.cs` → paste **`grokbot.cs`** or **`ToriBreakRetestBot.cs`** → Build.

## Step 3 — Duplicate parameters (often exactly 7+ CS0102 errors)

New cTrader projects sometimes define parameters **twice**:

1. In **`[Parameter]` properties** in your `.cs`
2. In a **generated** partial class / `config.json`

**Fix:** In the Algo project, delete the **auto-generated** parameter properties from the thin template file, **or** remove all `[Parameter]` lines from our paste (keep only the logic). You must have parameters defined in **one** place only.

## Step 4 — Paste the 7 errors if it still fails

In Algo → **Build**, copy **every** line (example):

```
CS0102: The type 'grokbot' already contains a definition for 'RiskPercent'
```

Send those lines — they map to one fix.

## Already fixed in latest sources

- `namespace cAlgo` + `partial class` (template default)
- `ToriTrendLine` (not `TrendLine` — clashes with API)
- `ModifyPosition(..., ProtectionType.Absolute)`
- `ExecuteMarketOrder` uses **pips** for SL/TP
- `Chart.DrawIcon` uses **bar index** overload
- Simpler `DrawHorizontalLine(name, price, color)` overload

## Turn off chart drawing

Set **`Draw trendlines on chart`** = **false** in parameters (reduces chart API use). Trading logic still runs.