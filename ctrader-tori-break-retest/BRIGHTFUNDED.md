# BrightFunded + this cBot (EURUSD, GBPUSD, gold, WTI)

Your repo’s `TRADING_RULES.md` is built around a **BTC** bot on a **$50k 2-Step Classic** path. This **Tori trendline cBot** is separate — but the **risk ideas** still apply on a prop account.

## One bot file vs four charts

| Approach | What it is | Recommended? |
|----------|------------|----------------|
| **A. Four instances (current)** | One **built** cBot, started **four times** — each instance tied to **one symbol** (four charts locally, or **four cTrader Cloud** bots without keeping four charts open). | **Yes** — simplest, clean backtests, lines drawn per chart, easy to pause one market. |
| **B. Single “universal” instance** | One cBot process loops EURUSD + GBPUSD + gold + WTI inside `OnTick`. | Possible in cTrader, but **not** in this repo yet; harder to debug and only **one** chart shows drawings. |

You do **not** need four different source codes. You need **four instances of the same cBot** (or fewer symbols if you only want two markets).

### Practical BrightFunded setup (recommended)

1. Build **ToriBreakRetestBot** once in Algo.
2. In **cTrader Cloud** (or on the funded cTrader account), start **4 instances**:
   - EURUSD · H1 · Label `ToriBRT_EUR`
   - GBPUSD · H1 · Label `ToriBRT_GBP`
   - XAUUSD (or GOLD) · H1 · Label `ToriBRT_XAU`
   - WTI / USOIL · H1 · Label `ToriBRT_WTI`
3. Same parameters on all: **Market preset = Auto**, entry steps 1–3 **ON**, **Exit style** as you chose.
4. **Position group prefix** = `ToriBRT` on every instance, **Max open positions (account-wide group)** = `2` or `4` (see risk below).

Cloud lets the account run 24/7 without four local charts.

## BrightFunded checks (you must confirm on your plan)

BrightFunded rules change by program — verify in your dashboard / PDF:

- **Platform**: Many traders use **cTrader** or **MT5** depending on the product. This cBot is **cTrader only**. If your BrightFunded login is MT5-only, this algo cannot run there without a port.
- **Allowed symbols**: Confirm **EURUSD**, **GBPUSD**, **gold**, and **oil/WTI** are permitted on **your** step/challenge.
- **Daily / max drawdown**: Typical 2-step rules (e.g. daily ~5%, max ~10% on $50k) — **four** concurrent 1% risk trades can mean **~4%** if all stop out together. Consider:
  - **Risk %** = `0.5`–`0.8` per trade (aligns with your `TRADING_RULES.md` challenge idea), **or**
  - **Max open positions (group)** = `2` so you are not in four full-risk trades at once.
- **News / weekend / holding rules**: This cBot does **not** block NFP/FOMC; your rules file mentions news pauses for the BTC bot — add manual off around red news, or ask for a news filter later.
- **Consistency / min days**: Prop metadata only — the cBot does not enforce trading days.

## Risk settings suggestion ($50k-style account)

| Setting | Conservative | Balanced |
|---------|--------------|----------|
| Risk % per trade | `0.5` | `0.8`–`1.0` |
| Max group positions | `2` | `4` |
| Exit style | Either first | Either first |

Worst-case same-day stop-outs ≈ `Risk % × Max group positions` (e.g. 0.8% × 2 ≈ **1.6%**).

## Symbol names on funded servers

Names may differ from a retail broker (`GOLD` vs `XAUUSD`, `USOIL` vs `WTIUSD`). Use **Market preset = Auto**; if wrong, pick **XauUsd** / **WtiUsd** manually. See [SYMBOL-PRESETS.md](./SYMBOL-PRESETS.md).

## Want a true single-instance universal bot?

That would be one cBot attached to a single chart, trading all four symbols inside one process. It is doable in cTrader but requires a multi-symbol refactor; until then, **four Cloud instances = one logical system** with the least friction for BrightFunded.