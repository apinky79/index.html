# Four-symbol setup (EURUSD, GBPUSD, XAUUSD, WTIUSD)

## One algo, four markets — do you need four charts?

**You need four *instances*, not four different bots.** The same `ToriBreakRetestBot` can run:

- **Four local charts** (each H1, one symbol), or  
- **Four cTrader Cloud** starts (no need to keep four charts open on your PC).

Each instance = **one symbol**. The bot is **not** universal (single process, all symbols) in this repo yet — see [BRIGHTFUNDED.md](./BRIGHTFUNDED.md).

Use a unique **Label** per instance (`ToriBRT_EUR`, etc.) and the same **Position group prefix** (`ToriBRT`) so **Max open positions (account-wide group)** caps total exposure across all four.

Set **Market preset** to **Auto** (default) — the bot picks tolerances from the symbol name. Or choose **EurUsd / GbpUsd / XauUsd / WtiUsd** manually if your broker renames symbols (e.g. `GOLD` → **XauUsd**).

## Quick checklist (all four)

| Setting | Value |
|---------|--------|
| Chart timeframe | **1 Hour** (entry) |
| Analysis TF | **Daily** |
| Structure TF | **4 Hours** |
| Market preset | **Auto** (or explicit preset below) |
| Entry steps 1–3 | All **ON** (defaults) |
| Exit style | **Either first** (or your preference) |
| Risk % | **1%** per trade (adjust to account) |

## Per-symbol

### EURUSD

| Field | Suggested |
|-------|-----------|
| Market preset | **EurUsd** or Auto |
| Label | `ToriBRT_EUR` |
| Max spread | 2.5 pips (preset) |
| Notes | Tightest tolerances; good for testing the 3-step logic. |

Broker names: `EURUSD`, `EURUSDx`, etc. → Auto works.

### GBPUSD

| Field | Suggested |
|-------|-----------|
| Market preset | **GbpUsd** or Auto |
| Label | `ToriBRT_GBP` |
| Max spread | 3.5 pips (preset) |
| Notes | Slightly wider retest than EUR; same timeframes. |

### Gold (XAUUSD / GOLD)

| Field | Suggested |
|-------|-----------|
| Market preset | **XauUsd** or Auto |
| Label | `ToriBRT_XAU` |
| Max spread | ~55 pips (preset — **gold “pip” varies by broker**) |
| Notes | After attach, check **Algo log**: it prints broker `PipSize`. If lines look too tight/loose, set preset to **Custom** and scale pierce/retest. |

Broker names: `XAUUSD`, `GOLD`, `XAUUSD.s` → Auto maps to gold.

### WTI / crude (WTIUSD)

| Field | Suggested |
|-------|-----------|
| Market preset | **WtiUsd** or Auto |
| Label | `ToriBRT_WTI` |
| Max spread | 40 pips (preset) |
| Notes | Volatile; if your symbol is `USOIL` or `XTIUSD`, Auto still matches **WtiUsd**. |

If your broker lists **WTIUSD** literally, Auto matches via `WTI`.

## Backtest order

1. **EURUSD** — most bars, stable spread (sanity-check entries/exits).  
2. **GBPUSD** — confirm preset scaling.  
3. **XAUUSD** — check stop distance vs 1% risk.  
4. **WTIUSD** — check gap/news days; widen max spread in Custom if needed.

## cTrader Cloud (optional)

You can run four Cloud instances (one per symbol) with the same built cBot and different **Label** + chart. Entry/exit rules are identical; only tolerances and spread filter change by preset.

## If a symbol is not detected

Set **Market preset** to the closest manual preset, or **Custom** and use:

| | Pierce | Retest | Stop buffer | TP offset | Max spread |
|---|--------|--------|-------------|-----------|------------|
| EUR | 1 | 3 | 2 | 2 | 2.5 |
| GBP | 1.5 | 4 | 2.5 | 3 | 3.5 |
| Gold | 10 | 40 | 20 | 15 | 55 |
| WTI | 6 | 25 | 12 | 10 | 40 |

All values are in **cTrader pips** for that symbol (`Symbol.PipSize`).