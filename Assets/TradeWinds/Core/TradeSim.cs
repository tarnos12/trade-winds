using System;
using System.Collections.Generic;

namespace TradeWinds.Core
{
    /// <summary>Traders between Towns (and the Castle): choosing a seller, travel, paying on arrival, the
    /// Crown's Tariff and each Town's asking prices (GDD §8–§10; owner picks 2026-10-14c/e/f).</summary>
    /// <remarks>
    /// A trip: the buyer hands its Trader the gold and the seller sets the Goods aside at once, so they are
    /// there on arrival. On arrival the Trader pays: the seller keeps 70% and the Crown takes 30% (Tariff).
    /// Royal Traders and the Castle's own sales pay no Tariff. A Trader also carries its home's surplus out
    /// (Back-haul) and sells it on arrival if the visited Town can pay.
    /// </remarks>
    public static class TradeSim
    {
        public static void Tick(World world)
        {
            foreach (var town in world.Towns) town.CacheTick = -1;
            UpdatePrices(world);
            foreach (var town in world.Towns)
                foreach (var trader in town.Traders)
                    Advance(world, trader);
            if (world.Castle != null)
                foreach (var trader in world.Castle.Traders)
                    Advance(world, trader);

            foreach (var town in world.Towns)
                if (town.Built) TryDispatch(world, town);
            if (world.Castle != null) TryRoyalDispatch(world);
        }

        static int LoadTicks(Balance b, double amount) =>
            Math.Max(1, (int)Math.Ceiling(amount / (b.LoadItemsPerSec / b.TicksPerSecond)));

        static void Advance(World world, Trader t)
        {
            if (t.State == TraderState.Idle || world.Tick < t.PhaseEndTick) return;
            var b = world.Content.Balance;
            switch (t.State)
            {
                case TraderState.Outbound:
                    Arrive(world, t);
                    t.State = TraderState.Loading;
                    t.PhaseEndTick = world.Tick + LoadTicks(b, t.Amount);
                    break;
                case TraderState.Loading:
                    t.State = TraderState.Inbound;
                    t.PhaseEndTick = world.Tick + t.LegTicks;
                    break;
                case TraderState.Inbound:
                    t.State = TraderState.Unloading;
                    t.PhaseEndTick = world.Tick + LoadTicks(b, t.Amount);
                    break;
                case TraderState.Unloading:
                    Unload(world, t);
                    break;
            }
        }

        /// <summary>At the seller: pay for the Goods set aside, then sell any Back-haul cargo.</summary>
        static void Arrive(World world, Trader t)
        {
            var b = world.Content.Balance;
            bool sellerGone = !t.FromCastle && (t.Seller == null || !world.Towns.Contains(t.Seller));
            if (sellerGone)
            {
                // The seller was abandoned on the way: nothing to load, the gold rides home.
                if (!t.IsRoyal) t.Home.Inbound[t.Good] -= t.Amount;
                else world.Castle.Inbound[t.Good] -= t.Amount;
                t.Amount = 0;
            }
            else if (t.Gold > 0)
            {
                double paid = t.Gold;
                t.Gold = 0;
                if (t.FromCastle) world.Treasury += paid; // the King's own Goods: no Tariff
                else if (t.IsRoyal) Pay(world, t.Seller, paid, 0, t.Good, t.Amount, null);
                else Pay(world, t.Seller, paid, world.EffectiveTariff, t.Good, t.Amount, t.Home);
            }

            if (t.CarryGood >= 0 && !sellerGone && !t.FromCastle && !t.IsRoyal)
            {
                var dest = t.Seller;
                int g = t.CarryGood;
                double price = t.CarryPrice;
                double sold = Math.Min(t.CarryAmount, price > 0 ? Math.Floor(dest.Gold / price) : t.CarryAmount);
                dest.Inbound[g] -= t.CarryAmount;
                if (sold >= 1)
                {
                    double cost = sold * price;
                    dest.Gold -= cost;
                    dest.PurchaseSpend += cost;
                    dest.GoodsBought += sold;
                    dest.Stock[g] = Math.Min(b.StockCap, dest.Stock[g] + sold);
                    // The home Town's 70% rides back with the Trader; the Crown takes its 30% now.
                    double tariff = world.EffectiveTariff * cost;
                    world.Treasury += tariff;
                    world.LifetimeTariff += tariff;
                    t.Home.TariffGenerated += tariff;
                    t.Home.TariffPerMinNow += tariff;
                    t.Home.GoodsSold += sold;
                    world.Stats.GoodsTraded[g] += sold;
                    world.Stats.BackHauls++;
                    t.Gold += cost - tariff;
                    RecordSale(world, t.Home, g);
                    Market.Record(world, t.Home, dest, g, sold);
                    t.CarryAmount -= sold;
                }
                if (t.CarryAmount < 1e-9) { t.CarryGood = -1; t.CarryAmount = 0; }
            }
        }

        /// <summary>Settle a sale: the seller gets the price minus the Tariff, the Crown the Tariff.</summary>
        static void Pay(World world, Town seller, double paid, double tariffRate, int good, double qty, Town buyer)
        {
            double tariff = tariffRate * paid;
            seller.Gold += paid - tariff;
            seller.SalesIncome += paid - tariff;
            seller.GoodsSold += qty;
            if (tariff > 0)
            {
                seller.TariffGenerated += tariff;
                seller.TariffPerMinNow += tariff;
                world.Treasury += tariff;
                world.LifetimeTariff += tariff;
                world.Stats.GoodsTraded[good] += qty;
            }
            RecordSale(world, seller, good);
            Market.Record(world, seller, buyer, good, qty);
        }

        /// <summary>Back home: Goods into Stock, carried gold (refund or Back-haul takings) into the Purse.</summary>
        static void Unload(World world, Trader t)
        {
            var b = world.Content.Balance;
            if (t.IsRoyal)
            {
                world.Castle.Stock[t.Good] += t.Amount;
                world.Castle.Inbound[t.Good] -= t.Amount;
                world.Treasury += t.Gold;
            }
            else
            {
                var home = t.Home;
                home.Stock[t.Good] = Math.Min(b.StockCap, home.Stock[t.Good] + t.Amount);
                home.Inbound[t.Good] -= t.Amount;
                home.Gold += t.Gold;
                if (t.Gold > 0) home.SalesIncome += t.Gold;
                if (t.CarryGood >= 0)
                    home.Stock[t.CarryGood] = Math.Min(b.StockCap, home.Stock[t.CarryGood] + t.CarryAmount);
            }
            t.State = TraderState.Idle;
            t.Seller = null;
            t.FromCastle = false;
            t.Amount = 0;
            t.Gold = 0;
            t.CarryGood = -1;
            t.CarryAmount = 0;
        }

        // ------------------------------------------------------------------ prices

        /// <summary>A Town's asking price for a Good: the global (base) price times its Sales pressure.</summary>
        public static double SellPrice(Town town, int good) => town.Price[good];

        static void RecordSale(World world, Town seller, int good) => seller.LastSoldTick[good] = world.Tick;

        /// <summary>Sales pressure (owner, 2026-10-14): a Good that keeps selling climbs to ~2× in 5 minutes,
        /// ~3× in 30, ~4× in 2 hours and never reaches 5×; one offered but unsold falls to 0.5× in 5 minutes
        /// and 0.25× in about an hour. Goods a Town isn't offering keep their price.</summary>
        static void UpdatePrices(World world)
        {
            var content = world.Content;
            var b = content.Balance;
            long active = b.Ticks(b.SalesActiveSec);
            foreach (var town in world.Towns)
                for (int g = 0; g < content.GoodCount; g++)
                {
                    double m = town.SalesAdj[g];
                    if (world.Tick - town.LastSoldTick[g] < active) m *= Math.Exp(RisePerTick(b, m));
                    else if (Surplus(world, town, g) >= 1) m *= Math.Exp(-FallPerTick(b, m));
                    town.SalesAdj[g] = Math.Max(b.PriceMinMult, Math.Min(b.PriceMaxMult, m));
                    town.Price[g] = content.Goods[g].BasePrice * town.SalesAdj[g];
                }
        }

        /// <summary>Growth per tick in log space: each step (1→2→3→4) takes its minutes from
        /// <see cref="Balance.PriceRiseMinutes"/>; above the last step it slows toward the ceiling.</summary>
        public static double RisePerTick(Balance b, double m)
        {
            double perMin;
            var mins = b.PriceRiseMinutes;
            int step = (int)Math.Floor(m);
            if (m < 1) perMin = Math.Log(2) / mins[0];
            else if (step - 1 < mins.Length) perMin = Math.Log((step + 1.0) / step) / mins[step - 1];
            else
            {
                int last = mins.Length;
                double slow = Math.Log((last + 1.0) / last) / mins[last - 1];
                perMin = slow * Math.Max(0, b.PriceMaxMult - m) / (b.PriceMaxMult - (last + 1));
            }
            return perMin / (60 * b.TicksPerSecond);
        }

        /// <summary>Fall per tick in log space: down to 0.5× at the first rate, then on to the floor slowly.</summary>
        public static double FallPerTick(Balance b, double m)
        {
            var mins = b.PriceFallMinutes;
            double perMin = m > 0.5 ? Math.Log(2) / mins[0] : Math.Log(0.5 / b.PriceMinMult) / mins[1];
            return perMin / (60 * b.TicksPerSecond);
        }

        // ------------------------------------------------------------------ demand

        /// <summary>Recompute the Town's per-Good demand flags once per tick (trade queries hit them a lot).</summary>
        static void EnsureCache(World world, Town town)
        {
            if (town.CacheTick == world.Tick && town.ConsumesCache != null) return;
            int n = world.Content.GoodCount;
            if (town.ConsumesCache == null)
            {
                town.ConsumesCache = new bool[n];
                town.BasicCache = new bool[n];
                town.ResidentCache = new bool[n];
                town.ConstructionCache = new double[n];
            }
            Array.Clear(town.ConsumesCache, 0, n);
            Array.Clear(town.BasicCache, 0, n);
            Array.Clear(town.ResidentCache, 0, n);
            Array.Clear(town.ConstructionCache, 0, n);
            var content = world.Content;
            foreach (var bld in town.Buildings)
            {
                if (bld.IsHouse)
                {
                    var needs = content.Tiers[(int)bld.Def.Tier];
                    foreach (var x in needs.Basic) { town.ConsumesCache[x.Good] = true; town.BasicCache[x.Good] = true; town.ResidentCache[x.Good] = true; }
                    foreach (var x in needs.Luxury) { town.ConsumesCache[x.Good] = true; town.ResidentCache[x.Good] = true; }
                }
                else
                {
                    foreach (var i in bld.Def.InputsPerOutput) town.ConsumesCache[i.Good] = true;
                }
                if (bld.NeedsMaterials)
                    foreach (var m in bld.ActiveBill) town.ConstructionCache[m.Good] += bld.MaterialOutstanding(m.Good);
            }
            town.CacheTick = world.Tick;
        }

        /// <summary>Does this Town use the Good itself (residents of a placed house tier, or processor input)?</summary>
        public static bool Consumes(World world, Town town, int good)
        {
            EnsureCache(world, town);
            return town.ConsumesCache[good];
        }

        static double ConstructionOutstanding(World world, Town town, int good)
        {
            EnsureCache(world, town);
            return town.ConstructionCache[good];
        }

        /// <summary>How much of a Good the Town wants on hand (floor for what it uses + construction lumps).</summary>
        public static double BuyTarget(World world, Town town, int good)
        {
            var b = world.Content.Balance;
            double target = ConstructionOutstanding(world, town, good);
            if (Consumes(world, town, good))
                target += Math.Max(b.BuyFloor, town.ConsumptionPerMin[good] * b.BuyCoverMin);
            return target;
        }

        public static double Shortfall(World world, Town town, int good) =>
            BuyTarget(world, town, good) - town.Stock[good] - town.Inbound[good];

        /// <summary>A Town sells only once it is finished and its sell grace period has passed.</summary>
        static bool CanSell(World world, Town town)
        {
            var b = world.Content.Balance;
            return town.Built && world.Tick - town.BuiltTick >= b.Ticks(b.TownSellGraceSec);
        }

        /// <summary>What a Town is willing to sell: Stock above its own buy target.</summary>
        public static double Surplus(World world, Town town, int good)
        {
            if (!CanSell(world, town)) return 0;
            return town.Stock[good] - BuyTarget(world, town, good);
        }

        /// <summary>What a Town will sell to the Crown: like <see cref="Surplus"/>, but the King outranks
        /// Luxuries — only Basic Needs and construction materials are held back.</summary>
        public static double CrownSurplus(World world, Town town, int good)
        {
            if (!CanSell(world, town)) return 0;
            var b = world.Content.Balance;
            double hold = ConstructionOutstanding(world, town, good);
            if (TownUsesAsBasic(world, town, good)) hold += Math.Max(b.BuyFloor, town.ConsumptionPerMin[good] * b.BuyCoverMin);
            return town.Stock[good] - hold;
        }

        /// <summary>What the Castle keeps of a Good: its buy limit plus what the active research still needs.</summary>
        public static double CastleKeep(World world, int good)
        {
            var o = world.Castle.Orders[good];
            return (o.Buy ? o.Limit : 0) + ResearchSim.RemainingNeed(world, good);
        }

        public static double CastleSurplus(World world, int good)
        {
            if (world.Castle == null || !world.Castle.Orders[good].Sell) return 0;
            return world.Castle.Stock[good] - CastleKeep(world, good);
        }

        public static double CastleWant(World world, int good)
        {
            if (world.Castle == null) return 0;
            return Math.Ceiling(CastleKeep(world, good) - 1e-6) - world.Castle.Stock[good] - world.Castle.Inbound[good];
        }

        public static double CastleSellPrice(World world, int good) =>
            world.Content.Goods[good].BasePrice * world.Content.Balance.CastleSellPriceMultiplier;

        static double Capacity(World world, Balance b) => b.TraderCapacity * world.ModifierProduct(Modifier.TraderCapacity);

        static int LegTicks(World world, Route route)
        {
            var b = world.Content.Balance;
            double speed = b.TraderHexesPerTick * world.ModifierProduct(Modifier.TraderSpeed);
            return Math.Max(b.MinLegTicks, (int)Math.Ceiling(route.Cost / speed));
        }

        // ------------------------------------------------------------------ town dispatch

        /// <summary>Reused every call (the sim is single-threaded) so dispatch allocates nothing.</summary>
        static readonly List<(int good, double gap)> _candidates = new List<(int good, double gap)>();

        static void TryDispatch(World world, Town buyer)
        {
            var content = world.Content;
            var b = content.Balance;

            // Priority layers: Basic Needs → construction materials → production inputs / Luxuries.
            // Each layer may send one Trader per tick, so lower layers are never starved; a big need is
            // split across sellers on later ticks while Traders are free (Inbound counts what's coming).
            for (int layer = 0; layer < 3; layer++)
            {
                Trader free = null;
                foreach (var t in buyer.Traders)
                    if (t.State == TraderState.Idle) { free = t; break; }
                if (free == null) return;

                var candidates = _candidates;
                candidates.Clear();
                for (int g = 0; g < content.GoodCount; g++)
                {
                    if (LayerOf(world, buyer, g) != layer) continue;
                    double gap = Shortfall(world, buyer, g);
                    // Construction must finish: chase even the last fraction of a material bill.
                    double minGap = ConstructionOutstanding(world, buyer, g) > 0 ? 0.01 : b.MinShortfall;
                    if (gap <= minGap) continue;
                    if (!HasSeller(world, buyer, g)) continue;
                    candidates.Add((g, gap));
                }
                if (candidates.Count == 0) continue;

                candidates.Sort((x, y) => y.gap.CompareTo(x.gap) != 0 ? y.gap.CompareTo(x.gap) : x.good.CompareTo(y.good));
                var pick = candidates[world.Rng.Range(Math.Min(b.ChoiceSpread, candidates.Count))];
                Buy(world, buyer, free, pick.good, pick.gap);
            }
        }

        /// <summary>0 = a Basic Need, 1 = construction-only material, 2 = inputs / Luxuries / other, -1 = not wanted.</summary>
        static int LayerOf(World world, Town town, int good)
        {
            var content = world.Content;
            bool consumes = Consumes(world, town, good);
            double construction = ConstructionOutstanding(world, town, good);
            if (consumes && content.IsBasicNeed(good) && TownUsesAsBasic(world, town, good)) return 0;
            if (!consumes && construction > 0) return 1;
            if (consumes || construction > 0) return 2;
            return -1;
        }

        static bool TownUsesAsBasic(World world, Town town, int good)
        {
            EnsureCache(world, town);
            return town.BasicCache[good];
        }

        static bool HasSeller(World world, Town buyer, int good)
        {
            double cap = MaxPrice(world, buyer, good);
            foreach (var s in world.Towns)
                if (s != buyer && Surplus(world, s, good) >= 1 && SellPrice(s, good) <= cap + 1e-9) return true;
            return CastleSurplus(world, good) >= 1 && CastleSellPrice(world, good) <= cap + 1e-9;
        }

        /// <summary>How many gold one tick of trip time is worth to this buyer, per unit (owner pick 2026-10-14f):
        /// more when it is running out of the Good, when it is rich, and when few of its Traders are free.</summary>
        /// <summary>The most a Town pays per unit (owner, 2026-11-30): for a Good its residents use, no more than their
        /// Tax pays back (TaxBreakEvenPriceMult × base) unless it is starving for it; anything else has no cap
        /// (production inputs and building materials earn their keep through what the Town makes).</summary>
        public static double MaxPrice(World world, Town buyer, int good)
        {
            var b = world.Content.Balance;
            EnsureCache(world, buyer);
            if (!buyer.ResidentCache[good]) return double.MaxValue;
            double target = BuyTarget(world, buyer, good);
            if (target > 0 && (buyer.Stock[good] + buyer.Inbound[good]) / target < b.StarvingFill) return double.MaxValue;
            return b.TaxBreakEvenPriceMult * world.Content.Goods[good].BasePrice;
        }

        public static double TimeValue(World world, Town buyer, int good)
        {
            var b = world.Content.Balance;
            double target = BuyTarget(world, buyer, good);
            double fill = target > 0 ? Math.Min(1, (buyer.Stock[good] + buyer.Inbound[good]) / target) : 1;
            double urgency = 1 + b.UrgencyWeight * (1 - fill) * (1 - fill);
            double wealth = 1 + b.WealthWeight * Math.Min(1, Math.Max(0, buyer.Gold) / b.RichPurse);
            int busy = 0;
            foreach (var t in buyer.Traders) if (t.State != TraderState.Idle) busy++;
            double busyShare = buyer.Traders.Count > 0 ? busy / (double)buyer.Traders.Count : 0;
            double traders = 1 + b.BusyWeight * busyShare;
            return b.TimeValuePerTick * world.Content.Goods[good].BasePrice * urgency * wealth * traders;
        }

        /// <summary>The seller a Town would buy from now: lowest price + trip time × <see cref="TimeValue"/>.
        /// Null with <paramref name="castle"/> true when only the Castle sells it; null and false when nobody does.</summary>
        public static Town BestSeller(World world, Town buyer, int good, out bool castle)
        {
            return BestOffer(world, buyer, good, out _, out castle);
        }

        static Town BestOffer(World world, Town buyer, int good, out Route route, out bool castle)
        {
            castle = false;
            route = default;
            double tv = TimeValue(world, buyer, good);
            double cap = MaxPrice(world, buyer, good);
            Town best = null;
            double bestCost = double.MaxValue;
            foreach (var s in world.Towns)
            {
                if (s == buyer || Surplus(world, s, good) < 1 || SellPrice(s, good) > cap + 1e-9) continue;
                var r = world.Pathing.Find(buyer.Center, s.Center);
                if (!r.Found) continue;
                double cost = SellPrice(s, good) + 2 * LegTicks(world, r) * tv;
                if (cost < bestCost - 1e-9 || (Math.Abs(cost - bestCost) <= 1e-9 && best != null && s.Id < best.Id))
                {
                    best = s;
                    bestCost = cost;
                    route = r;
                }
            }
            if (best != null) return best;
            // The Castle is the seller of last resort.
            if (world.Castle != null && CastleSurplus(world, good) >= 1 && CastleSellPrice(world, good) <= cap + 1e-9)
            {
                var r = world.Pathing.Find(buyer.Center, world.Castle.Center);
                if (r.Found) { route = r; castle = true; }
            }
            return null;
        }

        static bool Buy(World world, Town buyer, Trader trader, int good, double gap)
        {
            var b = world.Content.Balance;
            var seller = BestOffer(world, buyer, good, out var route, out bool fromCastle);
            if (seller == null && !fromCastle) return false;

            double surplus = fromCastle ? CastleSurplus(world, good) : Surplus(world, seller, good);
            double price = fromCastle ? CastleSellPrice(world, good) : SellPrice(seller, good);
            double qty = Math.Min(Capacity(world, b), Math.Min(Math.Max(1, Math.Ceiling(gap)), Math.Floor(surplus)));
            if (price > 0) qty = Math.Min(qty, Math.Floor(buyer.Gold / price));
            if (qty < 1) return false;

            // The buyer hands over the gold; the seller sets the Goods aside until the Trader arrives.
            double cost = qty * price;
            buyer.Gold -= cost;
            buyer.PurchaseSpend += cost;
            buyer.GoodsBought += qty;
            buyer.Inbound[good] += qty;
            if (fromCastle) world.Castle.Stock[good] -= qty;
            else seller.Stock[good] -= qty;

            trader.Seller = seller;
            trader.FromCastle = fromCastle;
            trader.Good = good;
            trader.Amount = qty;
            trader.Gold = cost;
            trader.CarryGood = -1;
            trader.CarryAmount = 0;
            if (!fromCastle && b.BackHaul) LoadBackHaul(world, buyer, seller, trader, good);
            Launch(world, trader, route);
            return true;
        }

        static void Launch(World world, Trader trader, Route route)
        {
            trader.State = TraderState.Outbound;
            trader.OnRoad = route.AllRoad;
            trader.Path = route.Path;
            trader.LegTicks = LegTicks(world, route);
            trader.PhaseEndTick = world.Tick + trader.LegTicks;
        }

        /// <summary>Fill the outbound leg with the home Town's surplus of a Good the visited Town uses (up to one
        /// extra round of its cover). It is sold on arrival at the home Town's asking price, if the Town can pay.</summary>
        static void LoadBackHaul(World world, Town home, Town dest, Trader trader, int bought)
        {
            var content = world.Content;
            var b = content.Balance;
            int best = -1;
            double bestGap = b.MinShortfall;
            for (int g = 0; g < content.GoodCount; g++)
            {
                if (g == bought) continue;
                // A Town takes a back-haul up to one extra round of cover of what it uses (it pays for it).
                double gap = Shortfall(world, dest, g);
                if (Consumes(world, dest, g)) gap += Math.Max(b.BuyFloor, dest.ConsumptionPerMin[g] * b.BuyCoverMin);
                gap = Math.Min(gap, b.StockCap - dest.Stock[g] - dest.Inbound[g]);
                if (gap <= bestGap || Surplus(world, home, g) < 1 || SellPrice(home, g) > MaxPrice(world, dest, g) + 1e-9) continue;
                best = g;
                bestGap = gap;
            }
            if (best < 0) return;

            double price = SellPrice(home, best);
            double qty = Math.Min(Capacity(world, b), Math.Min(Math.Ceiling(bestGap), Math.Floor(Surplus(world, home, best))));
            if (price > 0) qty = Math.Min(qty, Math.Floor(dest.Gold / price));
            if (qty < 1) return;

            home.Stock[best] -= qty;
            dest.Inbound[best] += qty;
            trader.CarryGood = best;
            trader.CarryAmount = qty;
            trader.CarryPrice = price;
        }

        // ------------------------------------------------------------------ royal dispatch

        static void TryRoyalDispatch(World world)
        {
            var castle = world.Castle;
            Trader free = null;
            foreach (var t in castle.Traders)
                if (t.State == TraderState.Idle) { free = t; break; }
            if (free == null) return;

            var content = world.Content;
            var b = content.Balance;
            int best = -1;
            double bestWant = 0;
            for (int g = 0; g < content.GoodCount; g++)
            {
                double want = CastleWant(world, g);
                if (want <= 0.01 || want <= bestWant) continue;
                bool anySeller = false;
                foreach (var s in world.Towns)
                    if (CrownSurplus(world, s, g) >= 1) { anySeller = true; break; }
                if (!anySeller) continue;
                best = g;
                bestWant = want;
            }
            if (best < 0) return;

            // Price against trip time, as for Towns (no urgency: the Crown plans ahead).
            double tv = b.TimeValuePerTick * content.Goods[best].BasePrice;
            Town seller = null;
            Route route = default;
            double bestCost = double.MaxValue;
            foreach (var s in world.Towns)
            {
                if (CrownSurplus(world, s, best) < 1) continue;
                var r = world.Pathing.Find(castle.Center, s.Center);
                if (!r.Found) continue;
                double cost = SellPrice(s, best) + 2 * LegTicks(world, r) * tv;
                if (cost < bestCost - 1e-9) { seller = s; bestCost = cost; route = r; }
            }
            if (seller == null) return;

            double price = SellPrice(seller, best);
            double qty = Math.Min(b.RoyalTraderCapacity, Math.Min(Math.Max(1, Math.Ceiling(bestWant)), Math.Floor(CrownSurplus(world, seller, best))));
            if (price > 0) qty = Math.Min(qty, Math.Floor(world.Treasury / price));
            if (qty < 1) return;

            double cost2 = qty * price;
            world.Treasury -= cost2;
            seller.Stock[best] -= qty;
            castle.Inbound[best] += qty;

            free.Seller = seller;
            free.FromCastle = false;
            free.Good = best;
            free.Amount = qty;
            free.Gold = cost2;
            Launch(world, free, route);
        }
    }
}
