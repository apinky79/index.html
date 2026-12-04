# Offline backtest (sanity check only)

cTrader is **not** available in CI/cloud agents. This script mirrors **break → retest → confirm** on Yahoo **1H** bars (~2 years max) as a smoke test.

```bash
pip install pandas yfinance numpy
python run_backtest.py
```

## Limits

- Not identical to `ToriBreakRetestBot.cs` (fills, spread, pip size, H4/D1 top-down).
- Yahoo symbols are **proxies** (`EURUSD=X`, `GC=F`, `CL=F`).
- Trade count can be **very low** — strict line + 3-step entry filters most bars.

## Real test (required before BrightFunded)

In **cTrader → Strategy Tester** on your **BrightFunded** symbol names:

1. Build the cBot.
2. EURUSD H1, Market preset Auto, last 12 months.
3. Repeat per symbol; check max DD vs BrightFunded rules.