using System;
using NUnit.Framework;

namespace TradeWinds.Core.Tests
{
    public class KingdomTests
    {
        const int Minute = Scenarios.TicksPerMinute;

        /// <summary>40×16 open board, Castle in the middle, fertile land west of it and forest east.</summary>
        static World NewKingdom(out Hex castle, uint seed = 9, bool fog = false)
        {
            var board = new Board(40, 16);
            castle = Scenarios.At(20, 8);
            for (int c = 8; c <= 13; c++)
                for (int r = 5; r <= 11; r++) board[Scenarios.At(c, r)] = Terrain.Fertile;
            for (int c = 27; c <= 31; c++)
                for (int r = 5; r <= 11; r++) board[Scenarios.At(c, r)] = Terrain.Forest;
            var w = new World(GameContent.Create(), board, seed, castle);
            if (!fog) w.RevealAround(castle, 40);
            return w;
        }

        static int G(World w, string id) => w.Content.GoodIndex(id);

        static void PlaceOn(World w, Town town, string id, Terrain terrain, int count)
        {
            int placed = 0;
            for (int d = 0; d < 6 && placed < count; d++)
            {
                var h = town.Center.Neighbor(d);
                if (w.Board.Contains(h) && w.Board[h] == terrain && w.PlaceBuilding(id, h).Ok) placed++;
            }
            Assert.That(placed, Is.EqualTo(count), $"placed {id}");
        }

        [Test]
        public void Castle_StartsWithStock_AndFogHidesTheFarBoard()
        {
            var w = NewKingdom(out var castle, fog: true);
            Assert.That(w.Castle.Stock[G(w, "wood")], Is.EqualTo(80));
            Assert.That(w.Castle.Stock[G(w, "stone")], Is.EqualTo(40));
            Assert.That(w.IsRevealed(castle));
            Assert.That(w.IsRevealed(Scenarios.At(1, 1)), Is.False);
            Assert.That(w.FoundTown(Scenarios.At(2, 2), out _).Reason, Does.Contain("Unexplored"));
        }

        [Test]
        public void Towns_KeepAGapFromTheCastle()
        {
            var w = NewKingdom(out var castle);
            Assert.That(w.FoundTown(castle.Neighbor(0), out _).Ok, Is.False);
            Assert.That(w.FoundTown(castle.Neighbor(0).Neighbor(0), out _).Ok);
        }

        [Test]
        public void Research_IsPausedWithoutAResearchCenter_ThenDrainsCastleStock()
        {
            var w = NewKingdom(out var castle);
            // Fishery costs 45 wood + 30 potato; the Castle starts with 80 wood and 10 potato, so top up the potato.
            w.Castle.Stock[G(w, "potato")] = 30;
            Assert.That(ResearchSim.Start(w, "r_fishery").Ok);
            w.Run(Minute);
            Assert.That(w.ResearchDone.Contains("r_fishery"), Is.False, "no Research Center yet");

            Assert.That(w.PlaceBuilding(w.Content.Building("research_center"), castle.Neighbor(3), out _).Ok);
            Assert.That(w.Castle.Stock[G(w, "stone")], Is.EqualTo(20), "center built from Castle Stock");
            w.Run(Minute);

            Assert.That(w.ResearchDone.Contains("r_fishery"));
            Assert.That(w.IsUnlocked(w.Content.Building("fishery")));
            Assert.That(w.Castle.Stock[G(w, "wood")], Is.EqualTo(80 - 10 - 45).Within(1e-6));
            Assert.That(w.Castle.Stock[G(w, "potato")], Is.EqualTo(0).Within(1e-6));
        }

        [Test]
        public void PlanningResearch_QueuesItsMissingPrerequisitesFirst()
        {
            var w = NewKingdom(out var castle);
            Assert.That(w.PlaceBuilding(w.Content.Building("research_center"), castle.Neighbor(3), out _).Ok);
            var first = new System.Collections.Generic.List<string>();
            Assert.That(ResearchSim.Plan(w, "r_charcoal", first).Ok);
            Assert.That(first, Is.EqualTo(new[] { "Quarry" }));
            Assert.That(w.ActiveResearch, Is.EqualTo("r_quarry"));
            Assert.That(w.ResearchQueue, Does.Contain("r_charcoal"));
        }

        [Test]
        public void CastleBuildings_MustTouchTheCastle()
        {
            var w = NewKingdom(out var castle);
            var rc = w.Content.Building("research_center");
            Assert.That(w.PlaceBuilding(rc, castle.Neighbor(3).Neighbor(3).Neighbor(3), out _).Ok, Is.False);
            Assert.That(w.PlaceBuilding(rc, castle.Neighbor(3), out _).Ok);
            Assert.That(w.PlaceBuilding(rc, castle.Neighbor(0), out _).Ok, Is.False, "unique");
            Assert.That(w.PlaceBuilding(w.Content.Building("provisioner"), castle.Neighbor(3).Neighbor(3), out _).Ok, "chains through the compound");
        }

        [Test]
        public void RoyalTraders_BuyResearchMaterialsFromTowns()
        {
            var w = NewKingdom(out var castle);
            Assert.That(w.FoundTown(Scenarios.At(12, 8), out var farm).Ok);
            var c = farm.Center;
            foreach (var d in new[] { 0, 1, 2 }) Scenarios.Place(w, "potato_farm", c.Neighbor(d));
            foreach (var d in new[] { 3, 4 }) Scenarios.Place(w, "hut", c.Neighbor(d));
            Assert.That(w.PlaceBuilding(w.Content.Building("research_center"), castle.Neighbor(3), out _).Ok);

            Assert.That(ResearchSim.Start(w, "r_sheep").Ok, "needs 15 potato; the Castle has 10");
            w.Run(10 * Minute);

            Assert.That(w.ResearchDone.Contains("r_sheep"));
            Assert.That(farm.GoodsSold, Is.GreaterThan(0), "royal Traders bought from the Town");
        }

        [Test]
        public void TheCastle_SellsAsLastResort()
        {
            var w = NewKingdom(out var castle);
            int wood = G(w, "wood");
            w.SetCastleOrder(wood, buy: false, sell: true, limit: 0);
            Assert.That(w.FoundTown(Scenarios.At(14, 8), out var town).Ok);
            foreach (var d in new[] { 0, 1, 2 }) Scenarios.Place(w, "hut", town.Center.Neighbor(d));
            town.Stock[wood] = 0;
            double before = w.Treasury;
            w.Run(3 * Minute);
            Assert.That(town.GoodsBought, Is.GreaterThan(0));
            Assert.That(w.Castle.Stock[wood], Is.LessThan(40));
            Assert.That(w.Treasury, Is.GreaterThan(before));
            Assert.That(w.LifetimeTariff, Is.EqualTo(0), "no Tariff on the King's own Goods");
        }

        [Test]
        public void TownLevels_AddSlotsAndTraders()
        {
            var w = NewKingdom(out _);
            Assert.That(w.FoundTown(Scenarios.At(14, 8), out var town).Ok);
            Assert.That(w.SlotCap(town), Is.EqualTo(8));
            Assert.That(w.LevelUp(town).Ok);
            Assert.That(town.Level, Is.EqualTo(2));
            Assert.That(town.Gold, Is.EqualTo(1000 - 150));
            Assert.That(w.SlotCap(town), Is.EqualTo(12));
            Assert.That(town.Traders.Count, Is.EqualTo(4));
        }

        [Test]
        public void GiveAndTake_MoveGoldAndMood_ButNotHousing()
        {
            var w = NewKingdom(out _);
            Assert.That(w.FoundTown(Scenarios.At(12, 8), out var town).Ok);
            var c = town.Center;
            Scenarios.Place(w, "potato_farm", c.Neighbor(0));
            Scenarios.Place(w, "hut", c.Neighbor(3));
            Scenarios.Place(w, "hut", c.Neighbor(4));
            Assert.That(w.Take(town).Ok, Is.False, "too young");

            w.Run(6 * Minute);
            town.Gold = Math.Max(town.Gold, 1500);
            double popBefore = town.Population[0];
            double treasury = w.Treasury;
            Assert.That(w.Take(town).Ok);
            Assert.That(w.Treasury, Is.EqualTo(treasury + 1000));
            Assert.That(town.EffectiveHappiness(0, w.Tick), Is.LessThan(town.Happiness[0]));
            w.Run(Minute / 2);
            Assert.That(town.Population[0], Is.GreaterThanOrEqualTo(popBefore - 0.01), "Take hurts mood and Tax, not housing");
            Assert.That(w.Take(town).Ok, Is.False, "cooldown");
        }

        [Test]
        public void Upgrades_NeedResearch_ThenAddCapacity()
        {
            var w = NewKingdom(out _);
            Assert.That(w.FoundTown(Scenarios.At(14, 8), out var town).Ok);
            Assert.That(w.PlaceBuilding(w.Content.Building("hut"), town.Center.Neighbor(0), out var hut).Ok);
            w.Run(Minute);
            Assert.That(hut.Built);
            Assert.That(w.CanUpgrade(hut).Reason, Does.Contain("Research"));

            w.ResearchDone.Add("r_hut2");
            town.Gold += w.Content.Building("hut").UpgradeTo(2).GoldCost; // a Hut upgrade costs more than a new Town holds
            town.Stock[G(w, "planks")] = 20;
            Assert.That(w.StartUpgrade(hut).Ok);
            w.Run(Minute);
            Assert.That(hut.Level, Is.EqualTo(2));
            Assert.That(TownSim.HouseCapacity(w, hut), Is.EqualTo(3));
            Assert.That(w.Stats.Upgrades, Is.EqualTo(1));
        }

        [Test]
        public void Missions_PayGoldAndAdvance()
        {
            var w = NewKingdom(out _);
            Assert.That(w.FoundTown(Scenarios.At(26, 9), out var town).Ok);
            var c = town.Center;
            PlaceOn(w, town, "lumberjack", Terrain.Forest, 2);
            Scenarios.Place(w, "hut", c.Neighbor(2));
            Scenarios.Place(w, "hut", c.Neighbor(3));
            double before = w.Treasury;
            w.Run(Minute);
            Assert.That(w.MissionIndex, Is.EqualTo(1));
            Assert.That(w.Treasury, Is.GreaterThanOrEqualTo(before + 300));
        }

        [Test]
        public void Scouts_RevealFog_AndSpendProvisions()
        {
            var w = NewKingdom(out var castle, fog: true);
            var scout = w.Scouts[0];
            Assert.That(ScoutSim.Explore(w, scout, Scenarios.At(14, 8)).Ok);
            int fogBefore = 0;
            foreach (var x in w.RevealedMask) if (x) fogBefore++;
            w.Run(Minute);
            int revealed = 0;
            foreach (var x in w.RevealedMask) if (x) revealed++;
            Assert.That(revealed, Is.GreaterThan(fogBefore), "the Scout lifted fog");
            Assert.That(scout.Carry + w.Castle.Provisions, Is.LessThan(10 + 15), "provisions spent");
        }

        [Test]
        public void DestroyingABuilding_RefundsGold_AndCascadesOrphans()
        {
            var w = NewKingdom(out _);
            Assert.That(w.FoundTown(Scenarios.At(14, 8), out var town).Ok);
            var a = town.Center.Neighbor(0);
            var b = a.Neighbor(0);
            Assert.That(w.PlaceBuilding(w.Content.Building("hut"), a, out var inner).Ok);
            Assert.That(w.PlaceBuilding(w.Content.Building("hut"), b, out _).Ok);
            double before = w.Treasury;
            Assert.That(w.DestroyBuilding(inner, out int cascaded).Ok);
            Assert.That(cascaded, Is.EqualTo(1));
            Assert.That(town.Buildings, Is.Empty);
            Assert.That(w.Treasury, Is.EqualTo(before + 600));
        }

        [Test]
        public void SaveAndLoad_ContinueIdentically()
        {
            var w = NewKingdom(out var castle, 21);
            Assert.That(w.FoundTown(Scenarios.At(12, 8), out var farm).Ok);
            foreach (var d in new[] { 0, 1 }) Scenarios.Place(w, "potato_farm", farm.Center.Neighbor(d));
            foreach (var d in new[] { 3, 4, 5 }) Scenarios.Place(w, "hut", farm.Center.Neighbor(d));
            Assert.That(w.FoundTown(Scenarios.At(26, 9), out var timber).Ok);
            PlaceOn(w, timber, "lumberjack", Terrain.Forest, 2);
            foreach (var d in new[] { 3, 4, 5 })
                if (!w.PlaceBuilding("hut", timber.Center.Neighbor(d)).Ok) { }
            Assert.That(w.PlaceBuilding(w.Content.Building("research_center"), castle.Neighbor(3), out _).Ok);
            ResearchSim.Start(w, "r_sheep");
            ScoutSim.Explore(w, w.Scouts[0], Scenarios.At(14, 4));
            w.Run(4 * Minute);

            var copy = SaveGame.Restore(SaveGame.Capture(w), GameContent.Create());
            Assert.That(Fingerprint(copy), Is.EqualTo(Fingerprint(w)), "restored state matches");
            w.Run(4 * Minute);
            copy.Run(4 * Minute);
            Assert.That(Fingerprint(copy), Is.EqualTo(Fingerprint(w)), "and continues identically");
        }

        [Test]
        public void TownPurses_HaveNoLimit()
        {
            var w = NewKingdom(out _);
            Assert.That(w.FoundTown(Scenarios.At(14, 8), out var town).Ok);
            w.Run(Minute);
            town.Gold = 50000;
            w.Run(1);
            Assert.That(town.Gold, Is.GreaterThanOrEqualTo(50000 - 1e-6), "owner, 2026-10-14: no purse limit");
        }

        [Test]
        public void Bridges_CrossUpToThreeWaterHexes()
        {
            var board = new Board(20, 8);
            for (int c = 6; c <= 10; c++) for (int r = 0; r < 8; r++) board[Scenarios.At(c, r)] = Terrain.Water;
            var w = new World(GameContent.Create(), board, 4, Scenarios.At(2, 4));
            w.RevealAround(Scenarios.At(2, 4), 30);
            var from = Scenarios.At(4, 4);
            var to = Scenarios.At(12, 4);
            Assert.That(w.Pathing.Find(from, to).Found, Is.False, "a sea of 5 hexes blocks the way");

            Assert.That(w.CanBuildBridge(Scenarios.At(8, 4)).Ok, Is.False, "must start from land");
            Assert.That(w.BuildBridge(Scenarios.At(6, 4)).Ok);
            Assert.That(w.BuildBridge(Scenarios.At(7, 4)).Ok);
            Assert.That(w.BuildBridge(Scenarios.At(8, 4)).Ok);
            Assert.That(w.CanBuildBridge(Scenarios.At(9, 4)).Reason, Does.Contain("at most 3"));
            Assert.That(w.BuildRoad(Scenarios.At(7, 3)).Ok, Is.False, "roads don't go on water");

            // A narrow strait of 3 is crossable.
            var board2 = new Board(20, 8);
            for (int c = 7; c <= 9; c++) for (int r = 0; r < 8; r++) board2[Scenarios.At(c, r)] = Terrain.Water;
            var w2 = new World(GameContent.Create(), board2, 4, Scenarios.At(2, 4));
            w2.RevealAround(Scenarios.At(2, 4), 30);
            Assert.That(w2.Pathing.Find(from, to).Found, Is.False);
            foreach (var c in new[] { 7, 8, 9 }) Assert.That(w2.BuildBridge(Scenarios.At(c, 4)).Ok, $"bridge at {c}");
            Assert.That(w2.Pathing.Find(from, to).Found, "the bridge connects the shores");
        }

        [Test]
        public void ResourceFlow_ShowsRecentSalesAndWantingTowns()
        {
            var world = Scenarios.TwoSpecialisedTowns(11, out var potatoTown, out var timberTown);
            int potato = world.Content.GoodIndex("potato");
            world.Run(20 * Minute);
            var flows = Market.Flows(world, potato);
            Assert.That(flows.Exists(f => f.Seller == potatoTown && f.Buyer == timberTown && f.Amount > 0), "potatoes flow to the timber Town");
            Assert.That(Market.Present(world, potato));
            Assert.That(Market.KingdomStock(world, potato), Is.GreaterThan(0));
            double made = 0;
            for (int i = 0; i < 60; i++) { world.Step(); made = Math.Max(made, Market.MadePerMin(world, potato)); }
            Assert.That(made, Is.GreaterThan(0), "potato farms produce (production pauses while a store is full)");
            Assert.That(Market.PriceSeries(world, potato, PricePeriod.FiveMinutes).Count, Is.GreaterThan(100));
        }

        [Test]
        public void Alerts_PointAtTheBuildingThatNeedsHelp()
        {
            var w = NewKingdom(out _);
            Assert.That(w.FoundTown(Scenarios.At(12, 8), out var town).Ok);
            w.Run(Minute);
            Assert.That(w.PlaceBuilding(w.Content.Building("potato_farm"), town.Center.Neighbor(0), out var farm).Ok);
            w.Run(Minute);
            var alerts = Alerts.For(w);
            Assert.That(alerts.Exists(a => a.Kind == AlertKind.IdleWorkplace && a.Building == farm), "a farm without Peasants is idle");
            town.Gold = 0;
            Assert.That(Alerts.For(w).Exists(a => a.Kind == AlertKind.EmptyPurse && a.Town == town && a.Building == null));
        }

        [Test]
        public void SaveAndLoad_AfterANewTownMidGame_ContinueIdentically()
        {
            var w = NewKingdom(out var castle, 21);
            Assert.That(w.FoundTown(Scenarios.At(12, 8), out var farm).Ok);
            foreach (var d in new[] { 0, 1 }) Scenarios.Place(w, "potato_farm", farm.Center.Neighbor(d));
            foreach (var d in new[] { 3, 4, 5 }) Scenarios.Place(w, "hut", farm.Center.Neighbor(d));
            Assert.That(w.FoundTown(Scenarios.At(26, 9), out var timber).Ok);
            PlaceOn(w, timber, "lumberjack", Terrain.Forest, 2);
            w.Run(4 * Minute);
            // A new Town centre is a road-like hex: routes found before it must not be reused.
            Assert.That(w.FoundTown(Scenarios.At(19, 11), out _).Ok);
            w.Run(2 * Minute);

            var copy = SaveGame.Restore(SaveGame.Capture(w), GameContent.Create());
            Assert.That(Fingerprint(copy), Is.EqualTo(Fingerprint(w)), "restored state matches");
            w.Run(6 * Minute);
            copy.Run(6 * Minute);
            Assert.That(Fingerprint(copy), Is.EqualTo(Fingerprint(w)), "and continues identically");
        }

        [Test]
        public void ANewTown_IsUsedByRoutesFoundBeforeIt()
        {
            var w = NewKingdom(out _);
            Scenarios.BuildStraightRoad(w, 9, 11, 3);
            Scenarios.BuildStraightRoad(w, 13, 15, 3);
            var from = Scenarios.At(9, 3);
            var to = Scenarios.At(15, 3);
            double before = w.Pathing.Find(from, to).Cost;
            // A Town centre is road-like: a Town in the gap joins the two roads.
            Assert.That(w.FoundTown(Scenarios.At(12, 3), out var town).Ok);
            Assert.That(w.Pathing.Find(from, to).Cost, Is.LessThan(before), "cached route refreshed after founding");
            Assert.That(w.DestroyTown(town, out _).Ok);
            Assert.That(w.Pathing.Find(from, to).Cost, Is.EqualTo(before).Within(1e-9), "and after abandoning");
        }

        [Test]
        public void Restore_DropsResearchTheContentNoLongerHas()
        {
            var w = NewKingdom(out _);
            var data = SaveGame.Capture(w);
            data.activeResearch = "r_removed";
            data.researchQueue.Add("r_gone");
            var copy = SaveGame.Restore(data, GameContent.Create());
            Assert.That(copy.ActiveResearch, Is.Null);
            Assert.That(copy.ResearchQueue, Does.Not.Contain("r_gone"));
        }

        [Test]
        public void CancelledUpgrade_ReturnsGoodsStillOnTheWay()
        {
            var w = NewKingdom(out _);
            Assert.That(w.FoundTown(Scenarios.At(14, 8), out var town).Ok);
            Assert.That(w.PlaceBuilding(w.Content.Building("hut"), town.Center.Neighbor(0), out var hut).Ok);
            w.Run(Minute);
            w.ResearchDone.Add("r_hut2");
            town.Gold += w.Content.Building("hut").UpgradeTo(2).GoldCost; // a Hut upgrade costs more than a new Town holds
            int planks = G(w, "planks");
            town.Stock[planks] = 20;
            Assert.That(w.StartUpgrade(hut).Ok);
            for (int i = 0; i < Minute && hut.DeliveringNow[planks] <= 0; i++) w.Step();
            Assert.That(hut.DeliveringNow[planks], Is.GreaterThan(0), "a Porter is carrying planks");
            Assert.That(w.CancelUpgrade(hut).Ok);
            w.Run(Minute);
            Assert.That(town.Stock[planks], Is.EqualTo(20).Within(1e-6), "no planks lost");
            Assert.That(hut.Delivered[planks], Is.EqualTo(0));
        }

        internal static string Fingerprint(World w)
        {
            var s = new System.Text.StringBuilder();
            s.Append(w.Tick).Append('|').Append(w.Treasury.ToString("R")).Append('|').Append(w.Rng.State).Append('|');
            s.Append(w.MissionIndex).Append('|').Append(w.ActiveResearch).Append('|').Append(w.ResearchDone.Count).Append('|');
            if (w.Castle != null)
            {
                foreach (var x in w.Castle.Stock) s.Append(x.ToString("R")).Append(',');
                s.Append(w.Castle.Provisions.ToString("R"));
            }
            foreach (var sc in w.Scouts) s.Append('|').Append(sc.Position).Append(sc.State);
            foreach (var t in w.Towns)
            {
                s.Append(';').Append(t.Gold.ToString("R"));
                foreach (var x in t.Stock) s.Append(',').Append(x.ToString("R"));
                foreach (var x in t.Population) s.Append(',').Append(x.ToString("R"));
                foreach (var x in t.Price) s.Append(',').Append(x.ToString("R"));
                foreach (var x in t.Inbound) s.Append(',').Append(x.ToString("R"));
                foreach (var x in t.SalesAdj) s.Append(',').Append(x.ToString("R"));
                s.Append(',').Append(t.UpkeepPaid.ToString("R")).Append(',').Append(t.TaxPerMin.ToString("R"));
                foreach (var tr in t.Traders) s.Append(',').Append(tr.State).Append(tr.Good).Append(tr.CarryGood).Append(tr.PhaseEndTick);
                foreach (var b in t.Buildings) s.Append(',').Append(b.Built).Append(b.OutputStore.ToString("R"));
            }
            return s.ToString();
        }
    }
}
