#!/usr/bin/env python3
"""
Offline sanity backtest for Tori break-and-retest logic (not cTrader).
Uses Yahoo Finance hourly bars as a proxy; validates entry/exit pipeline per symbol.
"""
from __future__ import annotations

import dataclasses
import sys
from enum import Enum, auto
from typing import List, Optional, Tuple

import numpy as np
import pandas as pd

try:
    import yfinance as yf
except ImportError:
    print("Installing yfinance…", file=sys.stderr)
    import subprocess

    subprocess.check_call([sys.executable, "-m", "pip", "install", "yfinance", "-q"])
    import yfinance as yf


# Yahoo tickers ≈ cTrader symbols
SYMBOLS = {
    "EURUSD": "EURUSD=X",
    "GBPUSD": "GBPUSD=X",
    "XAUUSD": "GC=F",
    "WTIUSD": "CL=F",
}

PRESETS = {
    "EURUSD": {"pierce_pips": 1.0, "retest_pips": 3.0, "pip": 0.0001},
    "GBPUSD": {"pierce_pips": 1.5, "retest_pips": 4.0, "pip": 0.0001},
    "XAUUSD": {"pierce_pips": 10.0, "retest_pips": 40.0, "pip": 0.1},
    "WTIUSD": {"pierce_pips": 6.0, "retest_pips": 25.0, "pip": 0.01},
}

SWING_STRENGTH = 3
SWING_LOOKBACK = 120
SETUP_TIMEOUT = 120
RISK_PCT = 0.01
START_EQUITY = 50_000.0


class State(Enum):
    IDLE = auto()
    BROKEN = auto()
    RETESTED = auto()


@dataclasses.dataclass
class TrendLine:
    t0: pd.Timestamp
    p0: float
    t1: pd.Timestamp
    p1: float
    kind: str  # support | resist

    def price_at(self, t: pd.Timestamp) -> float:
        dt = (t - self.t0).total_seconds()
        line = (self.t1 - self.t0).total_seconds()
        if abs(line) < 1:
            return self.p0
        return self.p0 + (self.p1 - self.p0) * (dt / line)


@dataclasses.dataclass
class Trade:
    symbol: str
    side: str
    entry_time: pd.Timestamp
    entry: float
    stop: float
    tp: Optional[float]
    exit_time: Optional[pd.Timestamp] = None
    exit_price: Optional[float] = None
    pnl: float = 0.0


def find_swings(df: pd.DataFrame, strength: int, lookback: int) -> List[Tuple[int, float, bool]]:
    out: List[Tuple[int, float, bool]] = []
    start = max(strength, len(df) - lookback)
    end = len(df) - strength - 1
    for i in range(start, end):
        window_h = df["high"].iloc[i - strength : i + strength + 1]
        window_l = df["low"].iloc[i - strength : i + strength + 1]
        if df["high"].iloc[i] >= window_h.max():
            out.append((i, float(df["high"].iloc[i]), True))
        if df["low"].iloc[i] <= window_l.min():
            out.append((i, float(df["low"].iloc[i]), False))
    return out


def pierce_free(line: TrendLine, df: pd.DataFrame, i0: int, i1: int, pierce: float) -> bool:
    lo, hi = sorted((i0, i1))
    for i in range(lo, hi + 1):
        t = df.index[i]
        lp = line.price_at(t)
        if line.kind == "support" and df["low"].iloc[i] < lp - pierce:
            return False
        if line.kind == "resist" and df["high"].iloc[i] > lp + pierce:
            return False
    return True


def best_line_on(
    bars: pd.DataFrame, swings: List[Tuple[int, float, bool]], kind: str, pierce: float
) -> Optional[TrendLine]:
    pts = [(i, p) for i, p, is_h in swings if (kind == "support") != is_h]
    pts = sorted(pts, key=lambda x: x[0], reverse=True)[:10]
    for a in range(len(pts)):
        for b in range(a + 1, len(pts)):
            i_old, p_old = pts[b]
            i_new, p_new = pts[a]
            if i_old >= i_new:
                continue
            line = TrendLine(bars.index[i_old], p_old, bars.index[i_new], p_new, kind)
            if pierce_free(line, bars, i_old, i_new, pierce):
                return line
    return None


def resample_htf(df: pd.DataFrame, rule: str) -> pd.DataFrame:
    o = df["open"].resample(rule).first()
    h = df["high"].resample(rule).max()
    l = df["low"].resample(rule).min()
    c = df["close"].resample(rule).last()
    out = pd.DataFrame({"open": o, "high": h, "low": l, "close": c}).dropna()
    return out


def run_symbol(name: str, ticker: str) -> dict:
    preset = PRESETS[name]
    pip = preset["pip"]
    pierce = preset["pierce_pips"] * pip
    retest_tol = preset["retest_pips"] * pip

    raw = yf.download(ticker, period="729d", interval="1h", progress=False, auto_adjust=True)
    if raw is None or len(raw) < 500:
        return {"symbol": name, "error": "insufficient data", "trades": 0}

    if isinstance(raw.columns, pd.MultiIndex):
        raw.columns = [c[0].lower() for c in raw.columns]
    else:
        raw.columns = [str(c).lower() for c in raw.columns]

    df = raw.rename(columns=str.lower)[["open", "high", "low", "close"]].dropna()
    h4 = resample_htf(df, "4h")

    equity = START_EQUITY
    trades: List[Trade] = []
    open_trade: Optional[Trade] = None

    state = State.IDLE
    pending_side: Optional[str] = None
    broken: Optional[TrendLine] = None
    break_idx = 0
    retest_idx = 0
    bars_in_setup = 0

    hs0 = find_swings(h4, SWING_STRENGTH, min(SWING_LOOKBACK, len(h4) - 10))
    support = best_line_on(h4, hs0, "support", pierce)
    resist = best_line_on(h4, hs0, "resist", pierce)

    for i in range(SWING_LOOKBACK, len(df) - 1):
        t = df.index[i]
        if open_trade:
            tr = open_trade
            close = float(df["close"].iloc[i])
            high = float(df["high"].iloc[i])
            low = float(df["low"].iloc[i])
            # exit: TP or stop (safety approximated as fixed stop at entry)
            hit_tp = tr.tp is not None and (
                (tr.side == "long" and high >= tr.tp) or (tr.side == "short" and low <= tr.tp)
            )
            hit_sl = (tr.side == "long" and low <= tr.stop) or (tr.side == "short" and high >= tr.stop)
            if hit_tp or hit_sl:
                exit_p = tr.tp if hit_tp and tr.tp else tr.stop
                tr.exit_time = t
                tr.exit_price = exit_p
                risk_dist = abs(tr.entry - tr.stop)
                if risk_dist > 0:
                    r_mult = (exit_p - tr.entry) / risk_dist if tr.side == "long" else (tr.entry - exit_p) / risk_dist
                    tr.pnl = equity * RISK_PCT * r_mult
                    equity += tr.pnl
                trades.append(tr)
                open_trade = None
            continue

        if i % 12 == 0:
            hs = find_swings(h4, SWING_STRENGTH, min(SWING_LOOKBACK, len(h4) - 10))
            support = best_line_on(h4, hs, "support", pierce)
            resist = best_line_on(h4, hs, "resist", pierce)

        close = float(df["close"].iloc[i])
        high = float(df["high"].iloc[i])
        low = float(df["low"].iloc[i])

        if state == State.IDLE:
            if support:
                line_p = support.price_at(t)
                if close < line_p - pierce:
                    state = State.BROKEN
                    pending_side = "short"
                    broken = support
                    break_idx = i
                    bars_in_setup = 0
                    continue
            if resist:
                line_p = resist.price_at(t)
                if close > line_p + pierce:
                    state = State.BROKEN
                    pending_side = "long"
                    broken = resist
                    break_idx = i
                    bars_in_setup = 0
            continue

        bars_in_setup += 1
        if bars_in_setup > SETUP_TIMEOUT or broken is None:
            state = State.IDLE
            broken = None
            continue

        line_p = broken.price_at(t)

        if state == State.BROKEN and pending_side == "short":
            if close > line_p + retest_tol * 2:
                state = State.IDLE
                continue
            touched = high >= line_p - retest_tol
            respects = close < line_p + retest_tol
            if touched and respects and i > break_idx:
                state = State.RETESTED
                retest_idx = i
            continue

        if state == State.BROKEN and pending_side == "long":
            if close < line_p - retest_tol * 2:
                state = State.IDLE
                continue
            touched = low <= line_p + retest_tol
            respects = close > line_p - retest_tol
            if touched and respects and i > break_idx:
                state = State.RETESTED
                retest_idx = i
            continue

        if state == State.RETESTED and i > retest_idx:
            ok = pending_side == "short" and close < line_p + pierce
            ok = ok or (pending_side == "long" and close > line_p - pierce)
            if not ok:
                continue
            entry = close
            safety = resist if pending_side == "short" else support
            if safety is None:
                state = State.IDLE
                continue
            stop = safety.price_at(t) + (pip * 3 if pending_side == "short" else -pip * 3)
            if pending_side == "short" and stop <= entry:
                stop = entry + abs(entry - line_p) * 1.5
            if pending_side == "long" and stop >= entry:
                stop = entry - abs(entry - line_p) * 1.5
            tp = None
            if pending_side == "long":
                swings = find_swings(h4, SWING_STRENGTH, 60)
                highs = sorted([p for _, p, is_h in swings if is_h and p > entry], reverse=True)
                if highs:
                    tp = highs[0] - preset["retest_pips"] * pip * 0.25
            else:
                swings = find_swings(h4, SWING_STRENGTH, 60)
                lows = sorted([p for _, p, is_h in swings if not is_h and p < entry])
                if lows:
                    tp = lows[0] + preset["retest_pips"] * pip * 0.25
            open_trade = Trade(name, pending_side, t, entry, stop, tp)
            state = State.IDLE
            broken = None

    wins = sum(1 for tr in trades if tr.pnl > 0)
    total_pnl = sum(tr.pnl for tr in trades)
    return {
        "symbol": name,
        "bars": len(df),
        "trades": len(trades),
        "wins": wins,
        "win_rate": round(100 * wins / len(trades), 1) if trades else 0,
        "pnl_usd": round(total_pnl, 2),
        "end_equity": round(equity, 2),
        "error": None,
    }


def main() -> None:
    print("Tori BRT offline backtest (Yahoo 1H ~2y max, proxy ticks)\n")
    print(f"{'Symbol':<8} {'Bars':>6} {'Trades':>7} {'Win%':>6} {'PnL $':>10} {'Equity':>12}")
    print("-" * 54)
    for name, ticker in SYMBOLS.items():
        r = run_symbol(name, ticker)
        if r.get("error"):
            print(f"{name:<8} ERROR: {r['error']}")
        else:
            print(
                f"{r['symbol']:<8} {r['bars']:>6} {r['trades']:>7} {r['win_rate']:>5}% "
                f"{r['pnl_usd']:>10} {r['end_equity']:>12}"
            )
    print("\nNote: Run cTrader Strategy Tester on BrightFunded symbols for funded-quality results.")


if __name__ == "__main__":
    main()