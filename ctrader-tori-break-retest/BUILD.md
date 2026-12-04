# cTrader build checklist

## Class name must match the robot

In cTrader Algo, the **public class name** must match your **.cs file / robot name**.

If your file is `grok bot.cs`, either:

1. Rename the robot in cTrader to **`ToriBreakRetestBot`** and paste this file as **`ToriBreakRetestBot.cs`**, **or**
2. Change the first line of the class to match your file, e.g. if cTrader named the class `grokbot`:

```csharp
public class grokbot : Robot
```

(Use the exact name cTrader shows in the project tree.)

## Common fixes (7-error builds)

| Issue | Fix in latest `ToriBreakRetestBot.cs` |
|--------|--------------------------------------|
| `TrendLine` conflicts with cTrader API | Renamed to **`ToriTrendLine`** |
| Nested enums in robot class | Moved to **`ToriMarketPreset`**, **`ToriExitStyle`** |
| `ModifyPosition` obsolete | Added **`ProtectionType.Absolute`** |
| `ExecuteMarketOrder` SL/TP | Pass **pips**, not prices |
| `Chart.Objects` / `LineStyle.Lines` | Removed; use tracked object names |
| `ChartIconType.Circle` | Uses **`Star`** for retest marker |

## Build steps

1. Replace entire `.cs` with latest from repo.
2. **Build** in Algo.
3. If errors remain, copy the **full error list** (code + line) from the Build tab.

## cTrader version

**ProtectionType** needs **cTrader 5.1+**. Update cTrader if that type is “not found”.