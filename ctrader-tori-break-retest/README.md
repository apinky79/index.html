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

You do **not** draw anything — the cBot **finds** support/resistance trendlines from swings, **draws** them on the chart, and trades only when the rules below pass.

## Entry criteria (locked logic)

All steps use the **last closed candle** on your chart timeframe.

| Step | Rule | Parameter |
|------|------|-----------|
| **Lines** | Bot builds support + resistance from top-down swings (no pierce, ≥2 touches). | Analysis / Structure TF, swing strength |
| **1 · Break** | **Close** through support (short) or resistance (long). | `1 · Break: require candle CLOSE` |
| **2 · Retest** | After break, price returns, **touches** the **same** line (frozen at break — line does not move during setup), closes **respecting** the new side. | `2 · Retest: touch + close respects` |
| **3 · Confirm** | **Next** closed candle also closes on the breakout side (no entry on the retest candle itself). | `3 · Entry: only after NEXT candle` |
| **Cancel** | Line **reclaimed** (false break), or no retest within N bars. | `Cancel setup if line reclaimed` / timeout |

**Short:** support broken down → retest from above → confirm → stop at **opposing** (resistance) safety line.  
**Long:** resistance broken up → retest from below → confirm → stop at opposing **support** safety line.

## Exit criteria

| Style | Behaviour |
|-------|-----------|
| **Opposing trend line only** | Stay in while price respects the **safety** line; exit when a **closed** candle breaks that line (or broker stop hits). Trail stop along the line if enabled. |
| **Take profit at S/R** | TP at nearest swing S/R cluster (with tick offset); no opposing-line exit unless you pick **Either first**. |
| **Either first** | Whichever hits first: **TP** or **opposing-line close** (default). |

Parameters: **Exit style**, **Exit: opposing line break uses candle CLOSE**, **Trail stop on new swings**, **Use tighter safety line** (steeper opposing line like her mini/micro YM demo).

Multi-symbol (EURUSD, GBPUSD, gold, WTI): see **[SYMBOL-PRESETS.md](./SYMBOL-PRESETS.md)**. Use **Market preset = Auto** and a unique **Label** per chart.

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