using System;
using System.Collections.Generic;

namespace TradeWinds.Core
{
    /// <summary>Time windows the price graph and % change are shown for.</summary>
    public enum PricePeriod { OneMinute, FiveMinutes, ThirtyMinutes, AllTime }

    /// <summary>One sale between two places, kept for a few minutes so Resource Flow can draw it.
    /// A null seller or buyer is the Castle.</summary>
    public struct TradeRecord
    {
        public long Tick;
        public Town Seller;
        public Town Buyer;
        public int Good;
        public double Amount;
    }

    /// <summary>A line on the Resource Flow map: Goods going from one place to another, now or recently.</summary>
    public struct TradeFlow
    {
        public Town Seller;
        public Town Buyer;
        /// <summary>Units sold on this connection in the last few minutes, plus what the buyer still wants.</summary>
        public double Amount;
        /// <summary>True when the buyer only wants it so far (nothing sold on this connection yet).</summary>
        public bool WantedOnly;
    }

    /// <summary>The Kingdom's average asking price per Good over time (the Goods list graph).
    /// Fine samples every <see cref="Balance.PriceSampleSec"/> for the last 30 minutes, then one sample a minute.</summary>
    public sealed class PriceHistory
    {
        public readonly List<double>[] Fine;
        public readonly List<double>[] Coarse;
        public long FineStartTick, CoarseStartTick;

        public PriceHistory(int goods)
        {
            Fine = new List<double>[goods];
            Coarse = new List<double>[goods];
            for (int g = 0; g < goods; g++)
            {
                Fine[g] = new List<double>();
                Coarse[g] = new List<double>();
            }
        }
    }

    /// <summary>Kingdom-wide figures for the Goods list, its detail panel and Resource Flow (GDD §12).
    /// Read-only queries plus the per-tick bookkeeping called from <see cref="World.Step"/>.</summary>
    public static class Market
    {
        // ------------------------------------------------------------------ queries

        /// <summary>Does the Kingdom have any of this Good, or a building that makes it?</summary>
        public static bool Present(World w, int good)
        {
            if (w.Castle != null && w.Castle.Stock[good] >= 1) return true;
            foreach (var t in w.Towns)
            {
                if (t.Stock[good] >= 1) return true;
                foreach (var b in t.Buildings)
                    if (b.Built && b.Def.OutputGood == good) return true;
            }
            return false;
        }

        /// <summary>All of a Good sitting in Towns' Stock right now (the Castle Stock not included).</summary>
        public static double KingdomStock(World w, int good)
        {
            double sum = 0;
            foreach (var t in w.Towns) sum += t.Stock[good];
            return sum;
        }

        public static double MadePerMin(World w, int good)
        {
            double sum = 0;
            foreach (var t in w.Towns) sum += t.ProductionPerMin[good];
            return sum;
        }

        public static double UsedPerMin(World w, int good)
        {
            double sum = 0;
            foreach (var t in w.Towns) sum += t.ConsumptionPerMin[good];
            return sum;
        }

        /// <summary>Towns with a working building that makes the Good.</summary>
        public static List<Town> Makers(World w, int good)
        {
            var list = new List<Town>();
            foreach (var t in w.Towns)
                foreach (var b in t.Buildings)
                    if (b.Built && b.Def.OutputGood == good) { list.Add(t); break; }
            return list;
        }

        /// <summary>Towns whose residents or workshops use the Good.</summary>
        public static List<Town> Users(World w, int good)
        {
            var list = new List<Town>();
            foreach (var t in w.Towns)
                if (t.Built && TradeSim.Consumes(w, t, good)) list.Add(t);
            return list;
        }

        /// <summary>Average asking price of the Towns that have the Good to sell; the base price when none do.</summary>
        public static double AveragePrice(World w, int good)
        {
            double sum = 0;
            int n = 0;
            foreach (var t in w.Towns)
            {
                if (!t.Built || t.Stock[good] < 1) continue;
                sum += t.Price[good];
                n++;
            }
            return n > 0 ? sum / n : w.Content.Goods[good].BasePrice;
        }

        /// <summary>Price samples covering the period, oldest first (spacing: fine samples, or one a minute for all time).</summary>
        public static List<double> PriceSeries(World w, int good, PricePeriod period)
        {
            var h = w.Prices;
            if (period == PricePeriod.AllTime)
            {
                var all = new List<double>(h.Coarse[good]);
                all.Add(AveragePrice(w, good));
                return all;
            }
            var b = w.Content.Balance;
            int count = (int)Math.Ceiling(Minutes(period) * 60 / b.PriceSampleSec);
            var fine = h.Fine[good];
            int start = Math.Max(0, fine.Count - count);
            var list = fine.GetRange(start, fine.Count - start);
            list.Add(AveragePrice(w, good));
            return list;
        }

        /// <summary>Change of the average price over the period, as a fraction (0.15 = +15%).</summary>
        public static double PriceChange(World w, int good, PricePeriod period)
        {
            var s = PriceSeries(w, good, period);
            if (s.Count < 2 || s[0] <= 0) return 0;
            return s[s.Count - 1] / s[0] - 1;
        }

        static double Minutes(PricePeriod p) => p == PricePeriod.OneMinute ? 1 : p == PricePeriod.FiveMinutes ? 5 : 30;

        /// <summary>Resource Flow for a Good: every seller → buyer connection that sold it in the last few minutes,
        /// plus Towns that want it now, linked to the seller they would buy from. Thicker = bigger Amount.</summary>
        public static List<TradeFlow> Flows(World w, int good)
        {
            var map = new Dictionary<(Town, Town), TradeFlow>();
            foreach (var r in w.TradeLog)
            {
                if (r.Good != good) continue;
                var key = (r.Seller, r.Buyer);
                map.TryGetValue(key, out var f);
                f.Seller = r.Seller;
                f.Buyer = r.Buyer;
                f.Amount += r.Amount;
                map[key] = f;
            }
            foreach (var buyer in w.Towns)
            {
                if (!buyer.Built) continue;
                double gap = TradeSim.Shortfall(w, buyer, good);
                if (gap < w.Content.Balance.MinShortfall) continue;
                var seller = TradeSim.BestSeller(w, buyer, good, out bool castle);
                if (seller == null && !castle) continue;
                var key = (seller, buyer);
                bool known = map.TryGetValue(key, out var f);
                f.Seller = seller;
                f.Buyer = buyer;
                f.Amount += gap;
                if (!known) f.WantedOnly = true;
                map[key] = f;
            }
            return new List<TradeFlow>(map.Values);
        }

        // ------------------------------------------------------------------ bookkeeping (World.Step)

        internal static void Record(World w, Town seller, Town buyer, int good, double amount)
        {
            w.TradeLog.Add(new TradeRecord { Tick = w.Tick, Seller = seller, Buyer = buyer, Good = good, Amount = amount });
        }

        internal static void Tick(World w)
        {
            var b = w.Content.Balance;
            long keep = b.Ticks(b.FlowMemorySec);
            w.TradeLog.RemoveAll(r => w.Tick - r.Tick > keep);

            var h = w.Prices;
            int fineEvery = Math.Max(1, b.Ticks(b.PriceSampleSec));
            if (w.Tick % fineEvery == 0)
            {
                int max = (int)Math.Ceiling(30 * 60 / b.PriceSampleSec);
                for (int g = 0; g < h.Fine.Length; g++)
                {
                    var list = h.Fine[g];
                    list.Add(AveragePrice(w, g));
                    if (list.Count > max) list.RemoveAt(0);
                }
            }
            if (w.Tick % b.Ticks(60) == 0)
                for (int g = 0; g < h.Coarse.Length; g++) h.Coarse[g].Add(AveragePrice(w, g));
        }
    }

    public enum AlertKind { MissingBasicNeed, IdleWorkplace, Unhappy, BlockedBuild, EmptyPurse }

    /// <summary>A warning icon on the map. Shown over <see cref="Building"/> when set, otherwise over the Town.</summary>
    public struct Alert
    {
        public AlertKind Kind;
        public Town Town;
        public Building Building;
        /// <summary>The Good involved (missing need, blocked material), or -1.</summary>
        public int Good;
    }

    /// <summary>What needs the player's attention (GDD §12 alert icons): over the building that causes it,
    /// or over the Town for unhappy residents and an empty Purse.</summary>
    public static class Alerts
    {
        public static List<Alert> For(World w)
        {
            var list = new List<Alert>();
            var content = w.Content;
            var b = content.Balance;
            foreach (var t in w.Towns)
            {
                if (!t.Built) continue;
                foreach (var bld in t.Buildings)
                {
                    if (bld.IsHouse && bld.Built)
                    {
                        var needs = content.Tiers[(int)bld.Def.Tier];
                        foreach (var n in needs.Basic)
                            if (t.Satisfaction[(int)bld.Def.Tier][n.Good] < b.AlertSatisfaction && bld.Buffer[n.Good] < 0.01 && t.Stock[n.Good] < 1)
                            {
                                list.Add(new Alert { Kind = AlertKind.MissingBasicNeed, Town = t, Building = bld, Good = n.Good });
                                break;
                            }
                    }
                    else if (bld.IsWorkplace && bld.Built && !bld.IsUpgrading)
                    {
                        int missing = -1;
                        foreach (var i in bld.Def.InputsPerOutput)
                            if (bld.Buffer[i.Good] < 0.01 && t.Stock[i.Good] < 1) { missing = i.Good; break; }
                        if (bld.Workers < 0.01 || missing >= 0)
                            list.Add(new Alert { Kind = AlertKind.IdleWorkplace, Town = t, Building = bld, Good = missing });
                    }
                    if (bld.NeedsMaterials)
                        foreach (var m in bld.ActiveBill)
                            if (bld.MaterialOutstanding(m.Good) > 0.01 && t.Stock[m.Good] < 1 && !Obtainable(w, t, m.Good))
                            {
                                list.Add(new Alert { Kind = AlertKind.BlockedBuild, Town = t, Building = bld, Good = m.Good });
                                break;
                            }
                }
                for (int tier = 0; tier < 4; tier++)
                    if (t.Population[tier] >= 1 && t.EffectiveHappiness(tier, w.Tick) < b.AlertUnhappy)
                    {
                        list.Add(new Alert { Kind = AlertKind.Unhappy, Town = t, Good = -1 });
                        break;
                    }
                if (t.Gold < 1) list.Add(new Alert { Kind = AlertKind.EmptyPurse, Town = t, Good = -1 });
            }
            return list;
        }

        /// <summary>Can the Town get this Good at all: another Town makes or stocks it, or the Castle sells it?</summary>
        static bool Obtainable(World w, Town buyer, int good)
        {
            foreach (var t in w.Towns)
            {
                if (t == buyer) continue;
                if (t.Stock[good] >= 1) return true;
                foreach (var bld in t.Buildings)
                    if (bld.Built && bld.Def.OutputGood == good) return true;
            }
            foreach (var bld in buyer.Buildings)
                if (bld.Built && bld.Def.OutputGood == good) return true;
            return w.Castle != null && w.Castle.Orders[good].Sell && w.Castle.Stock[good] >= 1;
        }
    }
}
