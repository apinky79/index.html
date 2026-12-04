# Tori Break & Retest cBot (cTrader)

Mechanical implementation of the **break and retest** trendline system from [Tori Trades — “Give Me 33 Minutes…”](https://youtu.be/zai2jojP1hY) for **cTrader**.

This is not a plug-and-play duplicate of hand-drawn charts: trendlines are inferred from **swing points** with the same *rules* she teaches (no pierce through the line, multiple touches, break → retest → **candle close**, safety-line stop, optional S/R take-profit vs riding the opposing line).

## What the video does → what the cBot does

| Video step | cBot behaviour |
|------------|----------------|
| Top-down analysis (Monthly → Weekly → Daily → 4H → 1H) | **Analysis Time Frame** (e.g. Daily) + **Structure Time Frame** (e.g. 4H). Attach the algo to your **entry** chart (e.g. 1H). |
| Trendlines: many touches, no pierce, lines connect | Swings + valid line segments; bars between anchors must not pierce the line (tolerance in pips). |
| Alerts on trendlines | N/A — bot watches every bar. |
| **1.** Price breaks the trendline | Detected on the chart TF (`Break on close` = her “candle closed” emphasis). |
| **2.** Pull back and retest | Price returns to the broken line within **Retest tolerance**. |
| **3.** Candle closed respecting retest | **Entry after retest close** — entry on the next closed bar. |
| Short after support breaks up; long after resistance breaks down | Same direction logic. |
| **Safety line** (opposing trend) = stop / trail | **Use tighter safety line** draws a steeper opposing line through recent swings (YM micro vs mini example). |
| Risk 1–2% of capital | **Risk % of equity** sizes volume from stop distance. |
| Exit A: opposing line violated | **Opposing trend line only** or **Either first**. |
| Exit B: support/resistance take-profit | **Take profit at S/R** clusters swing levels; offset a few ticks like her 52576 vs exact high. |
| Trail stop on new swings along safety line | **Trail stop on new swings** + modify SL toward the safety line. |
| TradingView alerts / replay | Use cTrader **backtest** + **optimization** on your symbol (e.g. US30, US100, BTC). |

## Candle closes + drawing on the chart

**Yes — cTrader cBots can do both.**

| What you see in the video | How the cBot does it |
|---------------------------|----------------------|
| Wait for the **candle to close** before acting | `OnBar()` runs only when a new bar opens, so `Bars.Count - 2` is always the **last fully closed** candle. `Break on close` / `Entry after retest close` use that bar’s **close** (not the live wick). |
| Draw **action** and **safety** trendlines | `Chart.DrawTrendLine` — green support, red resistance, gold dashed **safety** line (updates when you use the tighter line). |
| Swing **touch points** | Optional diamonds on fractal swing highs/lows used for line logic. |
| Break → retest → entry | Optional arrows / circle / triangle markers on the bars where each of the three criteria confirms. |
| S/R take-profit level | Yellow/cyan horizontal line while a trade is open (when TP is set). |

Turn it on with **Draw trendlines on chart** (default: on). In **backtest**, lines and markers appear on the test chart the same as live.

The bot does **not** read lines you drew manually — it **computes** lines from swing points (her rules: no pierce, multiple touches) and **draws** them so you can compare to your own markup.

## Install in cTrader

1. Open **Algo** → **New** → **cBot**.
2. Replace the template with `ToriBreakRetestBot.cs` (or add the file to your algo project).
3. **Build**.
4. Open a chart for your symbol and **entry timeframe** (video example: **1 hour** on YM / US30).
5. Add an instance and set parameters (below).
6. Backtest before live or cloud.

## Suggested settings (YM / US30-style)

| Parameter | Suggested |
|-----------|-----------|
| Analysis Time Frame | `Day` or `Week` |
| Structure Time Frame | `Hour4` |
| Chart / instance TF | `Hour` |
| Risk % | `1` (match account; micro vs mini = position size / symbol choice) |
| Exit style | `EitherFirst` to mimic “TP at S/R **or** opposing line” |
| Require candle close for break / entry | `true` |

For **BTC** or FX, widen **Retest tolerance** and **Max spread** to match the symbol.

## Parameters (short)

- **Swing strength** — bars on each side of a swing high/low (fractal width).
- **Pierce tolerance** — how strictly “price cannot intersect” is enforced.
- **Exit style** — opposing line only, fixed S/R TP, or whichever hits first.
- **Allow long / short** — disable one side if you only trade breaks one way.

## Limits (read this)

- Hand-drawn trendlines will **not** match the bot tick-for-tick; optimization on **your** symbol is required.
- “Wiggle room” (wick through line without exit) is **not** enabled by default — exits use **close** beyond the safety line, similar to her candle-close entry discipline.
- She keeps **old lines on the chart** for future setups; the bot **rebuilds** lines from recent swings each bar (stable but not identical to leaving legacy lines forever).
- **Not** wired to your `TRADING_RULES.md` BTC bot rules — that file is a separate EMA workflow. You can run this cBot on another symbol/account.

## Disclaimer

For education and automation prototyping only. Futures / CFD trading involves substantial risk. Past backtests do not guarantee future results.