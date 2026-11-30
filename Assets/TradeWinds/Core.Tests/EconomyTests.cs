using System;
using NUnit.Framework;

namespace TradeWinds.Core.Tests
{
    public class EconomyTests
    {
        const int Minute = Scenarios.TicksPerMinute;

        [Test]
        public void SelfSufficientTown_FillsItsHouses()
        {
            var board = new Board(20, 10);
            var c = Scenarios.At(8, 5);
            board[c.Neighbor(0)] = Terrain.Fertile;
            board[c.Neighbor(1)] = Terrain.Forest;
            var world = new World(PeasantContent.Create(), board, 3);
            Assert.That(world.FoundTown(c, out var town).Ok);
            Scenarios.Place(world, "potato_farm", c.Neighbor(0));
            Scenarios.Place(world, "lumberjack", c.Neighbor(1));
            Scenarios.Place(world, "hut", c.Neighbor(2));
            Scenarios.Place(world, "hut", c.Neighbor(3));

            world.Run(15 * Minute);

            Assert.That(town.Population[(int)Tier.Peasant], Is.EqualTo(Scenarios.PeasantCapacity(town)).Within(0.05));
            Assert.That(town.Happiness[(int)Tier.Peasant], Is.GreaterThan(60));
            Assert.That(town.TaxEarned, Is.GreaterThan(0));
        }

        [Test]
        public void WithoutPorters_HousesGoHungry()
        {
            // Porters are real logistics: residents only eat what Porters carry to their house.
            var board = new Board(20, 10);
            var c = Scenarios.At(8, 5);
            board[c.Neighbor(0)] = Terrain.Fertile;
            board[c.Neighbor(1)] = Terrain.Forest;
            var world = new World(PeasantContent.Create(), board, 3);
            Assert.That(world.FoundTown(c, out var town).Ok);
            Scenarios.Place(world, "hut", c.Neighbor(2));
            world.Run(Minute);
            var hut = town.Buildings[0];
            Assert.That(hut.Built, "built with Porters");

            world.Content.Balance.PortersByLevel = new[] { 0, 0, 0, 0 };
            town.Porters.Clear();
            Array.Clear(hut.Buffer, 0, hut.Buffer.Length);
            world.Run(10 * Minute);

            Assert.That(town.Stock[world.Content.GoodIndex("potato")], Is.GreaterThan(10), "food sits in Stock");
            Assert.That(town.Happiness[(int)Tier.Peasant], Is.LessThan(20));
        }

        [Test]
        public void ConstructionWaitsForPorters()
        {
            var world = new World(PeasantContent.Create(), new Board(20, 10), 3);
            var c = Scenarios.At(8, 5);
            Assert.That(world.FoundTown(c, out var town).Ok);
            world.Content.Balance.PortersByLevel = new[] { 0, 0, 0, 0 };
            town.Porters.Clear();
            Scenarios.Place(world, "hut", c.Neighbor(0));
            world.Run(2 * Minute);
            Assert.That(town.Buildings[0].Built, Is.False);
        }

        /// <summary>Milestone 1 exit criterion (GDD §15).</summary>
        [Test]
        public void TwoSpecialisedTowns_TradeUnattended_AndTheCrownEarnsTariff()
        {
            var world = Scenarios.TwoSpecialisedTowns(11, out var potatoTown, out var timberTown);
            int potato = world.Content.GoodIndex("potato");
            int wood = world.Content.GoodIndex("wood");
            double treasuryAfterSetup = world.Treasury;

            world.Run(30 * Minute);

            foreach (var t in new[] { potatoTown, timberTown })
            {
                Assert.That(t.Population[(int)Tier.Peasant], Is.GreaterThan(0.8 * Scenarios.PeasantCapacity(t)), t.Name + " population");
                Assert.That(t.Happiness[(int)Tier.Peasant], Is.GreaterThan(55), t.Name + " happiness");
                Assert.That(t.GoodsBought, Is.GreaterThan(0), t.Name + " bought");
                Assert.That(t.GoodsSold, Is.GreaterThan(0), t.Name + " sold");
            }

            Assert.That(potatoTown.Satisfaction[(int)Tier.Peasant][wood], Is.GreaterThan(0.8), "potato town gets its wood by trade");
            Assert.That(timberTown.Satisfaction[(int)Tier.Peasant][potato], Is.GreaterThan(0.8), "timber town gets its potatoes by trade");
            Assert.That(world.LifetimeTariff, Is.GreaterThan(0));
            Assert.That(world.Treasury, Is.GreaterThan(treasuryAfterSetup));
        }

        [Test]
        public void ARoad_MakesTheTripCheaper()
        {
            var noRoad = Scenarios.TwoSpecialisedTowns(11, out var pA, out var tA);
            var withRoad = Scenarios.TwoSpecialisedTowns(11, out var pB, out var tB, road: true);
            int wood = noRoad.Content.GoodIndex("wood");

            var offRoute = noRoad.Pathing.Find(pA.Center, tA.Center);
            var roadRoute = withRoad.Pathing.Find(pB.Center, tB.Center);
            Assert.That(roadRoute.AllRoad);
            Assert.That(roadRoute.Cost, Is.LessThan(offRoute.Cost));

        }

        [Test]
        public void SameSeedAndCommands_GiveTheSameKingdom()
        {
            var a = Scenarios.TwoSpecialisedTowns(5, out _, out _);
            var b = Scenarios.TwoSpecialisedTowns(5, out _, out _);
            a.Run(10 * Minute);
            b.Run(10 * Minute);
            Assert.That(Fingerprint(b), Is.EqualTo(Fingerprint(a)));
        }

        /// <summary>The owner's curve (2026-10-14): steady selling ~2× after 5 min, ~3× after 30, ~4× after 2 h,
        /// never 5×; unsold 0.5× after 5 min and 0.25× after about an hour.</summary>
        [Test]
        public void SalesPressure_FollowsTheOwnersCurve()
        {
            var b = new Balance();
            double Rise(double minutes)
            {
                double m = 1;
                for (int t = 0; t < minutes * Minute; t++) m = Math.Min(b.PriceMaxMult, m * Math.Exp(TradeSim.RisePerTick(b, m)));
                return m;
            }
            double Fall(double minutes)
            {
                double m = 1;
                for (int t = 0; t < minutes * Minute; t++) m = Math.Max(b.PriceMinMult, m * Math.Exp(-TradeSim.FallPerTick(b, m)));
                return m;
            }
            Assert.That(Rise(5), Is.EqualTo(2).Within(0.05));
            Assert.That(Rise(30), Is.EqualTo(3).Within(0.08));
            Assert.That(Rise(120), Is.EqualTo(4).Within(0.1));
            Assert.That(Rise(1200), Is.LessThan(5));
            Assert.That(Fall(5), Is.EqualTo(0.5).Within(0.02));
            Assert.That(Fall(60), Is.EqualTo(0.25).Within(0.02));
        }

        [Test]
        public void ASale_IsPaidOnArrival_AndTheSellerPaysTheTariff()
        {
            var world = Scenarios.TwoSpecialisedTowns(11, out _, out _);
            Trader trader = null;
            for (int i = 0; i < 10 * Minute && trader == null; i++)
            {
                world.Step();
                foreach (var town in world.Towns)
                    foreach (var t in town.Traders)
                        if (t.State == TraderState.Outbound && t.Gold > 0 && t.Seller != null) trader = t;
            }
            Assert.That(trader, Is.Not.Null, "a Trader set off with the payment");
            var seller = trader.Seller;
            double paid = trader.Gold, income = seller.SalesIncome, tariff = world.LifetimeTariff;
            Assert.That(seller.Stock[trader.Good], Is.GreaterThanOrEqualTo(0), "the Goods were set aside at the seller");
            while (trader.State == TraderState.Outbound) world.Step();
            Assert.That(seller.SalesIncome - income, Is.GreaterThanOrEqualTo(0.7 * paid - 1e-6), "the seller keeps 70%");
            Assert.That(world.LifetimeTariff - tariff, Is.GreaterThanOrEqualTo(0.3 * paid - 1e-6), "the Crown takes 30% from the seller");
        }

        /// <summary>Owner, 2026-11-30: a house pays Tax only while each Basic Need is at least 80% supplied.</summary>
        [Test]
        public void Tax_IsPaidOnlyWhileBasicNeedsAreSupplied()
        {
            var world = Scenarios.TwoSpecialisedTowns(11, out var potatoTown, out _);
            world.Run(10 * Minute);
            Assert.That(potatoTown.TaxPerMin, Is.GreaterThan(0), "supplied houses pay");
            int wood = world.Content.GoodIndex("wood");
            foreach (var b in potatoTown.Buildings) if (b.IsHouse) b.Supplied[wood] = 0.5;
            double before = potatoTown.TaxEarned;
            world.Step();
            Assert.That(potatoTown.TaxEarned, Is.EqualTo(before).Within(1e-9), "no Tax while Wood is under 80% supplied");
        }

        /// <summary>Owner, 2026-11-30: a Town won't pay over 1.25× base for its residents' Goods unless starving.</summary>
        [Test]
        public void Buyers_DontOverpayForResidentsGoods_UnlessStarving()
        {
            var board = new Board(30, 8);
            var world = new World(PeasantContent.Create(), board, 3);
            Assert.That(world.FoundTown(Scenarios.At(2, 4), out var buyer).Ok);
            Assert.That(world.FoundTown(Scenarios.At(8, 4), out var seller).Ok);
            Scenarios.Place(world, "hut", buyer.Center.Neighbor(0));
            world.Run(Minute);
            int potato = world.Content.GoodIndex("potato");
            seller.Stock[potato] = 60;
            seller.SalesAdj[potato] = 2; seller.Price[potato] = 8; // 2× base
            buyer.Gold = 500;
            buyer.Stock[potato] = 4;
            Assert.That(TradeSim.BestSeller(world, buyer, potato, out _), Is.Null, "2× is over the 1.25× cap");
            buyer.Stock[potato] = 0;
            Assert.That(TradeSim.BestSeller(world, buyer, potato, out _), Is.SameAs(seller), "starving: pays what it must");
        }

        /// <summary>The owner's rule (2026-10-14f): price against trip time; starving, rich or busy buyers go near.</summary>
        [Test]
        public void SellerChoice_WeighsPriceAgainstTripTime()
        {
            var board = new Board(30, 8);
            var world = new World(PeasantContent.Create(), board, 3);
            Assert.That(world.FoundTown(Scenarios.At(2, 4), out var buyer).Ok);
            Assert.That(world.FoundTown(Scenarios.At(6, 4), out var near).Ok);
            Assert.That(world.FoundTown(Scenarios.At(16, 4), out var far).Ok);
            Scenarios.Place(world, "hut", buyer.Center.Neighbor(0));
            world.Run(Minute);
            int potato = world.Content.GoodIndex("potato");
            foreach (var t in new[] { near, far }) t.Stock[potato] = 60;
            near.SalesAdj[potato] = 1.5; near.Price[potato] = 6;
            far.SalesAdj[potato] = 0.75; far.Price[potato] = 3;
            buyer.Gold = 500;

            buyer.Stock[potato] = 40;
            Assert.That(TradeSim.BestSeller(world, buyer, potato, out _), Is.SameAs(far), "well stocked: the far, cheap seller");
            buyer.Stock[potato] = 0;
            Assert.That(TradeSim.BestSeller(world, buyer, potato, out _), Is.SameAs(near), "starving: the near one");
        }

        static string Fingerprint(World w)
        {
            var s = new System.Text.StringBuilder();
            s.Append(w.Tick).Append('|').Append(w.Treasury.ToString("R")).Append('|');
            foreach (var t in w.Towns)
            {
                s.Append(t.Gold.ToString("R"));
                foreach (var x in t.Stock) s.Append(',').Append(x.ToString("R"));
                foreach (var x in t.Population) s.Append(',').Append(x.ToString("R"));
                s.Append(';');
            }
            return s.ToString();
        }

        [Test]
        public void Traders_CarryHomeSurplusOnTheWayOut()
        {
            var world = Scenarios.TwoSpecialisedTowns(11, out _, out _);
            world.Run(30 * Minute);
            TestContext.WriteLine($"back-hauls: {world.Stats.BackHauls}");
            Assert.That(world.Stats.BackHauls, Is.GreaterThan(0), "outbound legs carry goods");

            var off = Scenarios.TwoSpecialisedTowns(11, out _, out _);
            off.Content.Balance.BackHaul = false;
            off.Run(30 * Minute);
            Assert.That(off.Stats.BackHauls, Is.EqualTo(0));
            TestContext.WriteLine($"tariff: back-haul {world.LifetimeTariff:0}, without {off.LifetimeTariff:0}");
        }

        [Test]
        public void SalesPressure_RaisesTheAskOfAGoodThatSells_WithinBounds()
        {
            var world = Scenarios.TwoSpecialisedTowns(11, out var potatoTown, out _);
            var b = world.Content.Balance;
            int potato = world.Content.GoodIndex("potato");
            double peak = 0;
            for (int i = 0; i < 30 * Minute; i++)
            {
                world.Step();
                foreach (var t in world.Towns)
                    foreach (var x in t.SalesAdj)
                        Assert.That(x, Is.InRange(b.PriceMinMult, b.PriceMaxMult));
                peak = Math.Max(peak, potatoTown.SalesAdj[potato]);
            }
            Assert.That(peak, Is.GreaterThan(1), "potato sales push the potato Town's ask up");
            Assert.That(TradeSim.SellPrice(potatoTown, potato),
                Is.EqualTo(world.Content.Goods[potato].BasePrice * potatoTown.SalesAdj[potato]).Within(1e-9), "asking price = base × Sales pressure");
        }
    }
}
