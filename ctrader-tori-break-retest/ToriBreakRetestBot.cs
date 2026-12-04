// Tori Trades–style break & retest trendline cBot (cTrader)
// Video: https://youtu.be/zai2jojP1hY — top-down trendlines, 3-step entry, safety-line risk, two exit styles.
// Attach to your trading timeframe (e.g. Hour). Higher TFs are loaded via parameters.

using System;
using System.Collections.Generic;
using System.Linq;
using cAlgo.API;
using cAlgo.API.Internals;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None, AddIndicators = false)]
    public class ToriBreakRetestBot : Robot
    {
        // —— Timeframes (top-down: set Structure ≥ Analysis ≥ chart TF) ——
        [Parameter("Analysis Time Frame", DefaultValue = "Daily")]
        public TimeFrame AnalysisTimeFrame { get; set; }

        [Parameter("Structure Time Frame", DefaultValue = "Hour4")]
        public TimeFrame StructureTimeFrame { get; set; }

        [Parameter("Swing strength (bars each side)", DefaultValue = 3, MinValue = 2, MaxValue = 10)]
        public int SwingStrength { get; set; }

        [Parameter("Max swing lookback (bars on structure TF)", DefaultValue = 120, MinValue = 40)]
        public int SwingLookback { get; set; }

        [Parameter("Line pierce tolerance (pips)", DefaultValue = 2, MinValue = 0)]
        public double PierceTolerancePips { get; set; }

        [Parameter("Retest tolerance (pips)", DefaultValue = 5, MinValue = 1)]
        public double RetestTolerancePips { get; set; }

        // —— Entry (3 criteria from video) ——
        [Parameter("Require candle close for break", DefaultValue = true)]
        public bool BreakOnClose { get; set; }

        [Parameter("Require candle close before entry", DefaultValue = true)]
        public bool EntryAfterRetestClose { get; set; }

        // —— Risk (1–2% from video) ——
        [Parameter("Risk % of equity per trade", DefaultValue = 1.0, MinValue = 0.1, MaxValue = 5)]
        public double RiskPercent { get; set; }

        [Parameter("Use tighter safety line (recent swing)", DefaultValue = true)]
        public bool UseTighterSafetyLine { get; set; }

        [Parameter("Stop buffer beyond safety line (pips)", DefaultValue = 3, MinValue = 0)]
        public double StopBufferPips { get; set; }

        // —— Exit ——
        public enum ExitStyle
        {
            OpposingTrendLineOnly,
            TakeProfitAtSupportResistance,
            EitherFirst
        }

        [Parameter("Exit style", DefaultValue = ExitStyle.EitherFirst)]
        public ExitStyle ExitMode { get; set; }

        [Parameter("SR lookback (structure bars)", DefaultValue = 80, MinValue = 20)]
        public int SrLookback { get; set; }

        [Parameter("TP offset below resistance / above support (pips)", DefaultValue = 4, MinValue = 0)]
        public double TakeProfitOffsetPips { get; set; }

        [Parameter("Trail stop on new swings", DefaultValue = true)]
        public bool TrailStopWithSwings { get; set; }

        // —— Trade control ——
        [Parameter("Label", DefaultValue = "ToriBRT")]
        public string BotLabel { get; set; }

        [Parameter("Max spread (pips)", DefaultValue = 30, MinValue = 0)]
        public double MaxSpreadPips { get; set; }

        [Parameter("Allow long", DefaultValue = true)]
        public bool AllowLong { get; set; }

        [Parameter("Allow short", DefaultValue = true)]
        public bool AllowShort { get; set; }

        // —— Chart drawing (same objects you would draw by hand in TradingView) ——
        [Parameter("Draw trendlines on chart", DefaultValue = true)]
        public bool DrawLinesOnChart { get; set; }

        [Parameter("Draw swing points", DefaultValue = true)]
        public bool DrawSwingPoints { get; set; }

        [Parameter("Mark break / retest / entry bars", DefaultValue = true)]
        public bool MarkSetupSteps { get; set; }

        [Parameter("Extend lines (bars ahead)", DefaultValue = 40, MinValue = 5, MaxValue = 200)]
        public int LineExtensionBars { get; set; }

        private Bars _analysisBars;
        private Bars _structureBars;
        private double _pierceTol;
        private double _retestTol;
        private double _stopBuffer;

        private TrendLine _actionLine;
        private TrendLine _safetyLine;
        private TrendLine _supportLine;
        private TrendLine _resistLine;
        private TrendLine _activeSafetyLine;
        private List<SwingPoint> _chartSwingHighs = new List<SwingPoint>();
        private List<SwingPoint> _chartSwingLows = new List<SwingPoint>();
        private SetupState _state = SetupState.Idle;
        private TradeType? _pendingDirection;
        private DateTime _breakBarTime;
        private DateTime _retestBarTime;

        private enum SetupState
        {
            Idle,
            Broken,
            Retested,
            Entered
        }

        protected override void OnStart()
        {
            _analysisBars = MarketData.GetBars(AnalysisTimeFrame);
            _structureBars = MarketData.GetBars(StructureTimeFrame);
            _pierceTol = PierceTolerancePips * Symbol.PipSize;
            _retestTol = RetestTolerancePips * Symbol.PipSize;
            _stopBuffer = StopBufferPips * Symbol.PipSize;
        }

        protected override void OnStop()
        {
            if (!DrawLinesOnChart)
                return;
            RemoveDrawingObjects();
        }

        /// <summary>OnBar runs once per chart timeframe when the previous candle has fully closed.</summary>
        protected override void OnBar()
        {
            // Index Bars.Count - 2 is always the last *closed* candle (Count - 1 is still forming).
            if (MaxSpreadPips > 0 && Symbol.Spread / Symbol.PipSize > MaxSpreadPips)
                return;

            RefreshTrendLines();
            _activeSafetyLine = ResolveSafetyLine();
            DrawChartOverlays();

            if (HasOpenPosition())
            {
                ManageOpenPosition();
                return;
            }

            _state = _state == SetupState.Entered ? SetupState.Idle : _state;
            EvaluateSetup();
        }

        private void RefreshTrendLines()
        {
            // Top-down: macro swings on Analysis TF, structure detail on Structure TF (video: Monthly → … → 1H).
            var macroSwings = FindSwings(_analysisBars, SwingStrength, SwingLookback);
            var microSwings = FindSwings(_structureBars, SwingStrength, SwingLookback);

            var macroSupports = macroSwings.Where(s => !s.IsHigh).OrderByDescending(s => s.Index).Take(6).ToList();
            var macroResists = macroSwings.Where(s => s.IsHigh).OrderByDescending(s => s.Index).Take(6).ToList();
            var microSupports = microSwings.Where(s => !s.IsHigh).OrderByDescending(s => s.Index).Take(6).ToList();
            var microResists = microSwings.Where(s => s.IsHigh).OrderByDescending(s => s.Index).Take(6).ToList();

            var supportLine = BestValidLine(macroSupports, true, _analysisBars)
                ?? BestValidLine(microSupports, true, _structureBars);
            var resistLine = BestValidLine(macroResists, false, _analysisBars)
                ?? BestValidLine(microResists, false, _structureBars);

            _supportLine = supportLine;
            _resistLine = resistLine;
            _actionLine = supportLine ?? resistLine;
            _safetyLine = resistLine != null && supportLine != null
                ? (resistLine == _actionLine ? supportLine : resistLine)
                : (_actionLine == supportLine ? resistLine : supportLine);

            var chartSwings = FindSwings(Bars, SwingStrength, SwingLookback);
            _chartSwingHighs = chartSwings.Where(s => s.IsHigh).OrderByDescending(s => s.Index).Take(12).ToList();
            _chartSwingLows = chartSwings.Where(s => !s.IsHigh).OrderByDescending(s => s.Index).Take(12).ToList();
        }

        private void EvaluateSetup()
        {
            if (_actionLine == null)
                return;

            int i = Bars.Count - 2;
            if (i < 2)
                return;

            double lineAtBar = _actionLine.PriceAt( Bars.OpenTimes[i]);
            double close = Bars.ClosePrices[i];
            double high = Bars.HighPrices[i];
            double low = Bars.LowPrices[i];

            if (_state == SetupState.Idle)
            {
                bool bearishBreak = _actionLine.Kind == LineKind.UprisingSupport &&
                    (BreakOnClose ? close < lineAtBar - _pierceTol : low < lineAtBar - _pierceTol);
                bool bullishBreak = _actionLine.Kind == LineKind.DownResistance &&
                    (BreakOnClose ? close > lineAtBar + _pierceTol : high > lineAtBar + _pierceTol);

                if (bearishBreak && AllowShort)
                {
                    _state = SetupState.Broken;
                    _pendingDirection = TradeType.Sell;
                    _breakBarTime = Bars.OpenTimes[i];
                    MarkStep("break", i, ChartIconType.DownArrow, Color.OrangeRed);
                }
                else if (bullishBreak && AllowLong)
                {
                    _state = SetupState.Broken;
                    _pendingDirection = TradeType.Buy;
                    _breakBarTime = Bars.OpenTimes[i];
                    MarkStep("break", i, ChartIconType.UpArrow, Color.LimeGreen);
                }

                return;
            }

            if (_state == SetupState.Broken && _pendingDirection.HasValue)
            {
                lineAtBar = _actionLine.PriceAt(Bars.OpenTimes[i]);
                bool retest = false;
                if (_pendingDirection == TradeType.Sell)
                    retest = high >= lineAtBar - _retestTol && close < lineAtBar + _retestTol;
                else
                    retest = low <= lineAtBar + _retestTol && close > lineAtBar - _retestTol;

                if (retest && Bars.OpenTimes[i] > _breakBarTime)
                {
                    _retestBarTime = Bars.OpenTimes[i];
                    _state = SetupState.Retested;
                    MarkStep("retest", i, ChartIconType.Circle, Color.Gold);
                    if (!EntryAfterRetestClose)
                        TryEnter(_pendingDirection.Value, i);
                }

                return;
            }

            if (_state == SetupState.Retested && _pendingDirection.HasValue && EntryAfterRetestClose)
            {
                // Entry on the bar after retest confirmation (criteria 3: candle closed respecting retest)
                if (Bars.OpenTimes[i] > _retestBarTime)
                    TryEnter(_pendingDirection.Value, i);
            }
        }

        private void TryEnter(TradeType direction, int signalBarIndex)
        {
            double entry = direction == TradeType.Buy ? Symbol.Ask : Symbol.Bid;
            double stop = ComputeStopLoss(direction, Bars.OpenTimes[signalBarIndex]);
            if (double.IsNaN(stop) || Math.Abs(entry - stop) < Symbol.PipSize)
            {
                ResetSetup();
                return;
            }

            double? tp = null;
            if (ExitMode == ExitStyle.TakeProfitAtSupportResistance || ExitMode == ExitStyle.EitherFirst)
            {
                var tpLevel = ComputeTakeProfit(direction, entry);
                if (tpLevel.HasValue)
                    tp = tpLevel;
            }

            double volume = VolumeForRisk(entry, stop);
            if (volume <= 0)
            {
                ResetSetup();
                return;
            }

            var result = ExecuteMarketOrder(direction, SymbolName, volume, BotLabel, stop, tp);
            if (result.IsSuccessful)
            {
                _state = SetupState.Entered;
                _pendingDirection = null;
                MarkStep("entry", signalBarIndex,
                    direction == TradeType.Buy ? ChartIconType.UpTriangle : ChartIconType.DownTriangle,
                    Color.Cyan);
            }
            else
                ResetSetup();
        }

        private double ComputeStopLoss(TradeType direction, DateTime atTime)
        {
            var safety = ResolveSafetyLine();
            if (safety == null)
                return double.NaN;

            double line = safety.PriceAt(atTime);
            if (direction == TradeType.Buy)
                return line - _stopBuffer;
            return line + _stopBuffer;
        }

        private TrendLine ResolveSafetyLine()
        {
            if (!UseTighterSafetyLine || _safetyLine == null)
                return _safetyLine ?? _actionLine;

            var swings = FindSwings(_structureBars, SwingStrength, 40);
            TradeType? dir = _pendingDirection;
            if (HasOpenPosition())
                dir = Positions.First(p => p.Label == BotLabel && p.SymbolName == SymbolName).TradeType;

            if (dir == TradeType.Buy)
            {
                var lows = swings.Where(s => !s.IsHigh).OrderByDescending(s => s.Index).Take(2).ToList();
                if (lows.Count == 2)
                {
                    var tight = TrendLine.FromSwings(lows[1], lows[0], LineKind.UprisingSupport, _structureBars, _pierceTol);
                    if (tight != null)
                        return tight;
                }
            }
            else
            {
                var highs = swings.Where(s => s.IsHigh).OrderByDescending(s => s.Index).Take(2).ToList();
                if (highs.Count == 2)
                {
                    var tight = TrendLine.FromSwings(highs[1], highs[0], LineKind.DownResistance, _structureBars, _pierceTol);
                    if (tight != null)
                        return tight;
                }
            }

            return _safetyLine ?? _actionLine;
        }

        private double? ComputeTakeProfit(TradeType direction, double entry)
        {
            var levels = FindSupportResistanceLevels(_structureBars, SrLookback, SwingStrength, Symbol.PipSize);
            double offset = TakeProfitOffsetPips * Symbol.PipSize;

            if (direction == TradeType.Buy)
            {
                var above = levels.Where(l => l > entry + offset).OrderBy(l => l).FirstOrDefault();
                return above > 0 ? above - offset : (double?)null;
            }

            var below = levels.Where(l => l < entry - offset).OrderByDescending(l => l).FirstOrDefault();
            return below > 0 ? below + offset : (double?)null;
        }

        private void ManageOpenPosition()
        {
            var pos = Positions.First(p => p.Label == BotLabel && p.SymbolName == SymbolName);
            var safety = ResolveSafetyLine();
            if (safety == null)
                return;

            int i = Bars.Count - 2;
            double line = safety.PriceAt(Bars.OpenTimes[i]);
            double close = Bars.ClosePrices[i];

            if (ExitMode == ExitStyle.OpposingTrendLineOnly || ExitMode == ExitStyle.EitherFirst)
            {
                bool lineBroken = pos.TradeType == TradeType.Buy
                    ? close < line - _pierceTol
                    : close > line + _pierceTol;
                if (lineBroken)
                {
                    ClosePosition(pos);
                    ResetSetup();
                    return;
                }
            }

            if (TrailStopWithSwings)
            {
                double newStop = pos.TradeType == TradeType.Buy ? line - _stopBuffer : line + _stopBuffer;
                bool improves = pos.TradeType == TradeType.Buy
                    ? (!pos.StopLoss.HasValue || newStop > pos.StopLoss.Value)
                    : (!pos.StopLoss.HasValue || newStop < pos.StopLoss.Value);
                if (improves)
                    ModifyPosition(pos, newStop, pos.TakeProfit);
            }
        }

        private double VolumeForRisk(double entry, double stop)
        {
            double riskMoney = Account.Equity * (RiskPercent / 100.0);
            double stopPips = Math.Abs(entry - stop) / Symbol.PipSize;
            if (stopPips <= 0 || Symbol.PipValue <= 0)
                return 0;

            double units = riskMoney / (stopPips * Symbol.PipValue);
            units = Symbol.NormalizeVolumeInUnits(units, RoundingMode.Down);
            if (units < Symbol.VolumeInUnitsMin)
                return 0;
            return Math.Min(units, Symbol.VolumeInUnitsMax);
        }

        private bool HasOpenPosition() =>
            Positions.Any(p => p.Label == BotLabel && p.SymbolName == SymbolName);

        private void ResetSetup()
        {
            _state = SetupState.Idle;
            _pendingDirection = null;
        }

        private string DrawPrefix => BotLabel + "_";

        private void DrawChartOverlays()
        {
            if (!DrawLinesOnChart)
                return;

            PaintTrendLine(DrawPrefix + "sup", _supportLine, Color.LimeGreen, 2, LineStyle.Solid);
            PaintTrendLine(DrawPrefix + "res", _resistLine, Color.OrangeRed, 2, LineStyle.Solid);
            PaintTrendLine(DrawPrefix + "safety", _activeSafetyLine, Color.Gold, 2, LineStyle.Lines);

            if (DrawSwingPoints)
            {
                int n = 0;
                foreach (var s in _chartSwingHighs)
                {
                    var id = DrawPrefix + "sh" + n;
                    Chart.DrawIcon(id, ChartIconType.Diamond, s.Time, s.Price, Color.Gray);
                    n++;
                }

                n = 0;
                foreach (var s in _chartSwingLows)
                {
                    var id = DrawPrefix + "sl" + n;
                    Chart.DrawIcon(id, ChartIconType.Diamond, s.Time, s.Price, Color.DimGray);
                    n++;
                }
            }

            if (HasOpenPosition())
            {
                var pos = Positions.First(p => p.Label == BotLabel && p.SymbolName == SymbolName);
                if (pos.TakeProfit.HasValue)
                {
                    Chart.DrawHorizontalLine(DrawPrefix + "tp", pos.TakeProfit.Value, Color.Cyan, 1, LineStyle.DotsRare);
                }

                if (pos.StopLoss.HasValue)
                    Chart.DrawHorizontalLine(DrawPrefix + "sl", pos.StopLoss.Value, Color.Red, 1, LineStyle.Dots);
            }
            else
            {
                Chart.RemoveObject(DrawPrefix + "tp");
                Chart.RemoveObject(DrawPrefix + "sl");
            }
        }

        private void PaintTrendLine(string id, TrendLine line, Color color, int thickness, LineStyle style)
        {
            if (line == null)
            {
                Chart.RemoveObject(id);
                return;
            }

            int anchor = Math.Max(0, Bars.Count - 2);
            var tFar = Bars.OpenTimes[anchor].Add(GetBarPeriod().Multiply(LineExtensionBars));
            double pFar = line.PriceAt(tFar);
            Chart.DrawTrendLine(id, line.T0, line.P0, tFar, pFar, color, thickness, style);
        }

        private TimeSpan GetBarPeriod()
        {
            if (Bars.Count < 3)
                return TimeSpan.FromHours(1);
            return Bars.OpenTimes[Bars.Count - 2] - Bars.OpenTimes[Bars.Count - 3];
        }

        private void MarkStep(string step, int barIndex, ChartIconType icon, Color color)
        {
            if (!MarkSetupSteps)
                return;
            double y = step == "break"
                ? (_pendingDirection == TradeType.Sell ? Bars.HighPrices[barIndex] : Bars.LowPrices[barIndex])
                : Bars.ClosePrices[barIndex];
            if (step == "retest")
                y = Bars.ClosePrices[barIndex];
            if (step == "entry")
                y = Bars.ClosePrices[barIndex];
            var id = DrawPrefix + step + "_" + Bars.OpenTimes[barIndex].Ticks;
            Chart.DrawIcon(id, icon, Bars.OpenTimes[barIndex], y, color);
        }

        private void RemoveDrawingObjects()
        {
            Chart.RemoveAllObjects();
        }

        private static List<SwingPoint> FindSwings(Bars bars, int strength, int lookback)
        {
            var list = new List<SwingPoint>();
            int start = Math.Max(strength, bars.Count - lookback);
            int end = bars.Count - strength - 1;
            for (int i = start; i < end; i++)
            {
                bool swingHigh = true;
                bool swingLow = true;
                for (int k = 1; k <= strength; k++)
                {
                    if (bars.HighPrices[i] <= bars.HighPrices[i - k] || bars.HighPrices[i] <= bars.HighPrices[i + k])
                        swingHigh = false;
                    if (bars.LowPrices[i] >= bars.LowPrices[i - k] || bars.LowPrices[i] >= bars.LowPrices[i + k])
                        swingLow = false;
                }

                if (swingHigh)
                    list.Add(new SwingPoint(i, bars.HighPrices[i], bars.OpenTimes[i], true));
                if (swingLow)
                    list.Add(new SwingPoint(i, bars.LowPrices[i], bars.OpenTimes[i], false));
            }

            return list;
        }

        private TrendLine BestValidLine(List<SwingPoint> points, bool fromLows, Bars bars)
        {
            if (points.Count < 2)
                return null;

            for (int a = 0; a < points.Count - 1; a++)
            {
                for (int b = a + 1; b < points.Count; b++)
                {
                    var p1 = points[b];
                    var p2 = points[a];
                    var kind = fromLows ? LineKind.UprisingSupport : LineKind.DownResistance;
                    var line = TrendLine.FromSwings(p1, p2, kind, bars, _pierceTol);
                    if (line != null && line.TouchCount(bars, _pierceTol, SwingLookback) >= 2)
                        return line;
                }
            }

            return null;
        }

        private static List<double> FindSupportResistanceLevels(Bars bars, int lookback, int strength, double pipSize)
        {
            var swings = FindSwings(bars, strength, lookback);
            var clusters = new List<double>();
            double band = pipSize * 8;
            foreach (var s in swings)
            {
                double price = s.Price;
                if (!clusters.Any(c => Math.Abs(c - price) <= band))
                    clusters.Add(price);
            }

            return clusters;
        }

        private struct SwingPoint
        {
            public int Index;
            public double Price;
            public DateTime Time;
            public bool IsHigh;

            public SwingPoint(int index, double price, DateTime time, bool isHigh)
            {
                Index = index;
                Price = price;
                Time = time;
                IsHigh = isHigh;
            }
        }

        private enum LineKind
        {
            UprisingSupport,
            DownResistance
        }

        private class TrendLine
        {
            public DateTime T0 { get; private set; }
            public double P0 { get; private set; }
            public DateTime T1 { get; private set; }
            public double P1 { get; private set; }
            public LineKind Kind { get; private set; }
            public double Slope { get; private set; }

            public static TrendLine FromSwings(SwingPoint older, SwingPoint newer, LineKind kind, Bars bars, double pierceTol)
            {
                if (older.Time >= newer.Time)
                    return null;

                var line = new TrendLine
                {
                    T0 = older.Time,
                    P0 = older.Price,
                    T1 = newer.Time,
                    P1 = newer.Price,
                    Kind = kind
                };
                line.Slope = (newer.Price - older.Price) / (newer.Time - older.Time).TotalSeconds;
                return line.IsPierceFree(bars, pierceTol) ? line : null;
            }

            public double PriceAt(DateTime t)
            {
                double dt = (t - T0).TotalSeconds;
                double dtLine = (T1 - T0).TotalSeconds;
                if (Math.Abs(dtLine) < 1)
                    return P0;
                return P0 + (P1 - P0) * (dt / dtLine);
            }

            private bool IsPierceFree(Bars bars, double pierceTol)
            {
                int i0 = IndexOfTime(bars, T0);
                int i1 = IndexOfTime(bars, T1);
                if (i0 < 0 || i1 < 0)
                    return false;
                int lo = Math.Min(i0, i1);
                int hi = Math.Max(i0, i1);
                for (int i = lo; i <= hi; i++)
                {
                    double lp = PriceAt(bars.OpenTimes[i]);
                    if (Kind == LineKind.UprisingSupport)
                    {
                        if (bars.LowPrices[i] < lp - pierceTol)
                            return false;
                    }
                    else if (bars.HighPrices[i] > lp + pierceTol)
                        return false;
                }

                return true;
            }

            public int TouchCount(Bars bars, double tol, int lookback)
            {
                int touches = 0;
                int start = Math.Max(0, bars.Count - lookback);
                for (int i = start; i < bars.Count - 1; i++)
                {
                    double lp = PriceAt(bars.OpenTimes[i]);
                    if (Kind == LineKind.UprisingSupport && Math.Abs(bars.LowPrices[i] - lp) <= tol)
                        touches++;
                    if (Kind == LineKind.DownResistance && Math.Abs(bars.HighPrices[i] - lp) <= tol)
                        touches++;
                }

                return touches;
            }

            private static int IndexOfTime(Bars bars, DateTime time)
            {
                for (int i = bars.Count - 1; i >= 0; i--)
                {
                    if (bars.OpenTimes[i] <= time)
                        return i;
                }

                return -1;
            }
        }
    }
}