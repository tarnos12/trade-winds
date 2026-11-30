using System;
using System.Collections.Generic;

namespace TradeWinds.Core
{
    public enum Tier
    {
        Peasant = 0,
        Worker = 1,
        Burgher = 2,
        Aristocrat = 3,
    }

    public enum BuildingKind
    {
        Extractor,
        Processor,
        House,
        /// <summary>Part of the Castle Compound (Research Center, Provisioner): unique, no workers.</summary>
        Castle,
    }

    public readonly struct GoodAmount
    {
        public readonly int Good;
        public readonly double Amount;

        public GoodAmount(int good, double amount)
        {
            Good = good;
            Amount = amount;
        }
    }

    public sealed class GoodDef
    {
        public int Index;
        public string Id;
        public string Name;
        public double BasePrice;
    }

    public enum UpgradeEffect
    {
        HouseCapacity,
        BasicUse,
        LuxuryUse,
        Output,
    }

    /// <summary>One level of a building's upgrade ladder (level 2 is the first upgrade).</summary>
    public sealed class UpgradeLevel
    {
        public int Level;
        /// <summary>Research node that unlocks this level.</summary>
        public string UnlockedBy;
        /// <summary>Paid from Town gold.</summary>
        public double GoldCost;
        public GoodAmount[] MaterialCost = Array.Empty<GoodAmount>();
        public UpgradeEffect Effect;
        /// <summary>+capacity for HouseCapacity; multiplier for the others.</summary>
        public double Value;
        public int ExtraWorkerSlots;
    }

    public sealed class BuildingDef
    {
        public int Index;
        public string Id;
        public string Name;
        public BuildingKind Kind;
        /// <summary>Staffing tier for workplaces; resident tier for houses.</summary>
        public Tier Tier;
        /// <summary>Terrains this building may stand on.</summary>
        public Terrain[] Terrains = Array.Empty<Terrain>();
        /// <summary>Research node that unlocks it; null = available from the start.</summary>
        public string UnlockedBy;

        public int OutputGood = -1;
        public double OutputPerWorkerPerMin;
        /// <summary>Processor inputs consumed per unit of output.</summary>
        public GoodAmount[] InputsPerOutput = Array.Empty<GoodAmount>();
        public int WorkerSlots = 2;

        public int HouseCapacity;

        /// <summary>Treasury gold, paid on placement.</summary>
        public double GoldCost;
        /// <summary>Delivered by Porters from the Town's Stock (Castle buildings: taken from Castle Stock).</summary>
        public GoodAmount[] MaterialCost = Array.Empty<GoodAmount>();
        public double BuildSec;

        public UpgradeLevel[] Upgrades = Array.Empty<UpgradeLevel>();

        public bool AllowsTerrain(Terrain t) => Array.IndexOf(Terrains, t) >= 0;
        public int MaxLevel => 1 + Upgrades.Length;

        public UpgradeLevel UpgradeTo(int level)
        {
            foreach (var u in Upgrades)
                if (u.Level == level) return u;
            return null;
        }
    }

    public sealed class TierNeeds
    {
        public Tier Tier;
        /// <summary>Per person per game-minute.</summary>
        public GoodAmount[] Basic = Array.Empty<GoodAmount>();
        public GoodAmount[] Luxury = Array.Empty<GoodAmount>();
        public double TaxPerPersonPerMin;
        /// <summary>Extra Tax per person per game-minute for each Luxury supplied (same order as <see cref="Luxury"/>).</summary>
        public double[] LuxuryBonusPerMin = Array.Empty<double>();
    }

    public enum ResearchBand
    {
        Peasant,
        Worker,
        Burgher,
        Aristocrat,
        Kingdom,
    }

    /// <summary>Kingdom-wide effects a research node can grant.</summary>
    public enum Modifier
    {
        None,
        ExtractorOutput,
        ProcessorOutput,
        TraderSpeed,
        TraderCapacity,
        ExtraTraders,
        TownSlots,
        TownCap,
        HousingBonus,
        ExtraScouts,
    }

    public sealed class ResearchNode
    {
        public string Id;
        public string Name;
        public ResearchBand Band;
        public string[] Requires = Array.Empty<string>();
        /// <summary>Drained from Castle Stock at the Research Center's speed.</summary>
        public GoodAmount[] Materials = Array.Empty<GoodAmount>();
        public Modifier Modifier;
        public double Value;
        public string Description;
    }

    public enum ObjectiveKind
    {
        FoundTowns,
        Construct,
        Upgrades,
        TradeGood,
        TariffEarned,
        ResearchDone,
        Residents,
        EstateHappiness,
    }

    public sealed class Objective
    {
        public ObjectiveKind Kind;
        /// <summary>Building id (Construct; null = any), Good id (TradeGood).</summary>
        public string Target;
        public Tier Tier;
        public double Count;
        public string Label;
    }

    public sealed class MissionDef
    {
        public string Id;
        public string Name;
        public Objective[] Objectives = Array.Empty<Objective>();
        public double RewardGold;
        public string Tip;
    }

    /// <summary>A Good id and an amount (start Stock).</summary>
    [Serializable]
    public sealed class StartGood
    {
        public string Id;
        public double Amount;
    }

    /// <summary>Tuning numbers. Defaults are the web version's tuned values (see GDD.md).</summary>
    [Serializable]
    public sealed class Balance
    {
        public int TicksPerSecond = 2;

        // Crown
        public double StartTreasury = 10000;
        public double RoadCostPerHex = 5;
        /// <summary>The Crown's share of each sale between Towns, paid by the selling Town out of the price.</summary>
        public double TariffRate = 0.30;
        /// <summary>Scales every tier's Tax (1 = the content's numbers).</summary>
        public double TaxScale = 1;
        /// <summary>Gold per game-minute each working building costs its Town, by staffing tier. Paid only from what the
        /// purse holds: a poor Town pays what it can and nothing else happens.</summary>
        public double[] UpkeepPerMinByTier = { 0, 0, 0, 0 };
        public double CrownTransfer = 1000;
        public double CrownCooldownSec = 120;
        public double GiveHappiness = 10;
        public double TakeHappiness = -30;
        public double CrownEffectSec = 60;
        public double TakeMinTownAgeSec = 300;
        public double TakeMinResidents = 2;

        // Castle
        public double CastleStartWood = 40;
        public double CastleStartStone = 40;
        public double CastleStartPotato = 10;
        public int RoyalTraders = 10;
        public double RoyalTraderCapacity = 10;
        public double CastleSellPriceMultiplier = 1.0;
        public double ProvisionsStart = 15;
        /// <summary>The Castle's order Limit for every Good when a realm starts.</summary>
        public double CastleOrderLimit = 20;
        /// <summary>How much the Castle panel's -/+ buttons change an order Limit.</summary>
        public double CastleOrderLimitStep = 10;
        /// <summary>Provisioner: potato spent and provisions made per batch.</summary>
        public double ProvisionerPotato = 2;
        public double ProvisionerYield = 1;
        /// <summary>Advanced Provisioner: potato and fish spent and provisions made per batch.</summary>
        public double AdvancedProvisionerPotato = 1;
        public double AdvancedProvisionerFish = 1;
        public double AdvancedProvisionerYield = 2;
        /// <summary>Provisions a Scout takes from the Castle per refill step.</summary>
        public double ScoutRefillStep = 0.5;
        public double ProvisionsCap = 30;
        public double ProvisionerSec = 3;
        public double ProvisionerBuyLimit = 40;
        public double[] ResearchSpeedByLevel = { 2, 3, 4, 6 };

        // Fog & scouts
        public int RevealRadiusSmall = 6;
        public int RevealRadiusNormal = 8;
        public int RevealRadiusLarge = 10;
        public int ScoutRevealRadius = 2;
        public int ScoutSearchRadius = 8;
        public double ScoutCarry = 10;
        public int ScoutPauseTicks = 4;

        // Towns
        public double TownFoundCost = 1000;
        public double TownStartGold = 1000;
        /// <summary>Goods a newly founded Town starts with in Stock.</summary>
        public StartGood[] TownStartStock = { new StartGood { Id = "wood", Amount = 60 }, new StartGood { Id = "potato", Amount = 40 } };
        public int TownCap = 4;
        public double TownBuildSec = 10;
        public double TownSellGraceSec = 30;
        public double StockCap = 80;
        public int[] SlotsByLevel = { 8, 12, 17, 24 };
        public int[] TradersByLevel = { 2, 4, 6, 8 };
        public int[] PortersByLevel = { 4, 5, 6, 7 };
        public double[] TownLevelCost = { 150, 400, 900 };

        // Production
        public double BatchSec = 16;
        public double ProducerStoreCap = 30;
        /// <summary>An upgrade takes the building's build time plus this many seconds per level above the first (target level - 1), at most <see cref="UpgradeSecMax"/>.</summary>
        public double UpgradeSecPerLevel = 2;
        public double UpgradeSecMax = 20;

        // People
        public double BasicHappy = 70;
        public double LuxuryHappy = 30;
        public double FullHousingAt = 70;
        public double StartHappiness = 50;
        public double SatisfactionSmoothing = 0.05;
        public double HappinessEase = 0.10;
        public double GrowthPerTick = 0.0095;
        public double DeclinePerTick = 0.05;
        public int DeclineDelayTicks = 3;
        /// <summary>A house pays Tax only while each Basic Need is at least this supplied over the last minute;
        /// each Luxury supplied this well adds its bonus (owner, 2026-11-30).</summary>
        public double TaxSuppliedShare = 0.8;
        /// <summary>How fast a house's supply record follows what it gets (per tick; ~1 game-minute memory).</summary>
        public double SupplySmoothing = 1.0 / 120;
        /// <summary>A Town counts as starving for a Good below this share of its buy target (it then pays any price).</summary>
        public double StarvingFill = 0.25;
        /// <summary>Each tier's Tax is set so supplying its Basic Needs breaks even when they are bought at this × base price.</summary>
        public double TaxBreakEvenPriceMult = 1.25;
        public double WorkSpeedBase = 0.5;
        public double WorkSpeedPerHappy = 0.7;
        /// <summary>Game-seconds of a house's own use that Porters try to keep in its buffer.</summary>
        public double HouseBufferSec = 60;
        public double HouseBufferMin = 4;
        public double InputBufferSec = 60;
        /// <summary>Construction leaves this many game-seconds of residents' Basic Needs in Stock.</summary>
        public double BasicReserveSec = 60;
        /// <summary>A Town is short of a Basic Need it produces when Stock holds under this many game-minutes of its residents' use: that producer is staffed first.</summary>
        public double ShortCoverMin = 2;

        // Porters
        public double PorterCapacity = 10;
        public double PorterSecPerHex = 1;
        /// <summary>Porter job weights when delivering to buildings: house Basic Needs, house Luxuries, Processor inputs.</summary>
        public double PorterWeightBasic = 2;
        public double PorterWeightLuxury = 1;
        public double PorterWeightInput = 1.5;
        /// <summary>A building is topped up only when its gap is at least min(<see cref="PorterMinGap"/>, <see cref="PorterMinGapShare"/> x its buffer target).</summary>
        public double PorterMinGap = 1;
        public double PorterMinGapShare = 0.5;

        // Prices
        // Prices (owner, 2026-10-14): asking price = base price × Sales pressure, between these multipliers.
        public double PriceMinMult = 0.25;
        public double PriceMaxMult = 5;
        /// <summary>Minutes of steady selling to climb 1→2×, 2→3×, 3→4×; above that it slows toward the ceiling.</summary>
        public double[] PriceRiseMinutes = { 5, 25, 90 };
        /// <summary>Minutes unsold (while offered) to fall to 0.5×, then from 0.5× to the floor.</summary>
        public double[] PriceFallMinutes = { 5, 55 };
        /// <summary>A Good counts as "selling" for this long after a sale.</summary>
        public double SalesActiveSec = 30;
        /// <summary>Price history: one Kingdom-average sample every this many seconds (last 30 minutes kept).</summary>
        public double PriceSampleSec = 2;
        /// <summary>Resource Flow remembers sales this long.</summary>
        public double FlowMemorySec = 300;

        // Traders
        public double TraderCapacity = 10;
        public double BuyFloor = 6;
        /// <summary>A Town keeps this many game-minutes of its own use on hand (buy target), at least <see cref="BuyFloor"/>.</summary>
        public double BuyCoverMin = 1.5;
        public double MinShortfall = 1;
        public int ChoiceSpread = 3;
        /// <summary>Hexes per tick on a road; off-road travel costs twice as much per hex.</summary>
        public double TraderHexesPerTick = 2;
        public int MinLegTicks = 4;
        public double OffRoadCostMultiplier = 2;
        /// <summary>Back-haul: a Trader carries its home's surplus to the seller on the way out (otherwise it rides empty).</summary>
        public bool BackHaul = true;


        // Choosing a seller: cost per unit = price + round-trip ticks × time value (owner pick 2026-10-14f).
        /// <summary>Gold one tick of trip time is worth per unit, as a share of the Good's base price.</summary>
        public double TimeValuePerTick = 0.025;
        /// <summary>Time value × (1 + this) when the Town has none of the Good left (scales with how empty it is).</summary>
        public double UrgencyWeight = 3;
        /// <summary>Time value × (1 + this) for a Town holding <see cref="RichPurse"/> gold or more.</summary>
        public double WealthWeight = 0.5;
        public double RichPurse = 5000;
        /// <summary>Time value × (1 + this) when all the Town's Traders are busy.</summary>
        public double BusyWeight = 2;

        // Bridges (owner pick 2026-10-14f)
        public double BridgeCostPerHex = 25;
        public int MaxBridgeLength = 3;

        // Alerts
        public double AlertSatisfaction = 0.5;
        public double AlertUnhappy = 30;
        public double LoadItemsPerSec = 2.5;

        public int Ticks(double seconds) => (int)Math.Round(seconds * TicksPerSecond);
        public double PerTick(double perMinute) => perMinute / (60.0 * TicksPerSecond);
    }

    /// <summary>All static game data: Goods, buildings, tier needs, research, Missions and balance.</summary>
    public sealed class Content
    {
        public readonly GoodDef[] Goods;
        public readonly BuildingDef[] Buildings;
        public readonly TierNeeds[] Tiers;
        public readonly Balance Balance;
        public readonly ResearchNode[] Research;
        public readonly MissionDef[] Missions;

        readonly Dictionary<string, GoodDef> _goodsById = new Dictionary<string, GoodDef>();
        readonly Dictionary<string, BuildingDef> _buildingsById = new Dictionary<string, BuildingDef>();
        readonly Dictionary<string, ResearchNode> _researchById = new Dictionary<string, ResearchNode>();
        readonly bool[] _isBasic;

        public Content(IList<GoodDef> goods, IList<BuildingDef> buildings, IList<TierNeeds> tiers, Balance balance,
            IList<ResearchNode> research = null, IList<MissionDef> missions = null)
        {
            Goods = new GoodDef[goods.Count];
            for (int i = 0; i < goods.Count; i++)
            {
                goods[i].Index = i;
                Goods[i] = goods[i];
                _goodsById.Add(goods[i].Id, goods[i]);
            }

            Buildings = new BuildingDef[buildings.Count];
            for (int i = 0; i < buildings.Count; i++)
            {
                buildings[i].Index = i;
                Buildings[i] = buildings[i];
                _buildingsById.Add(buildings[i].Id, buildings[i]);
            }

            Tiers = new TierNeeds[4];
            foreach (var t in tiers) Tiers[(int)t.Tier] = t;
            for (int i = 0; i < Tiers.Length; i++)
                if (Tiers[i] == null) Tiers[i] = new TierNeeds { Tier = (Tier)i };

            Research = research != null ? new List<ResearchNode>(research).ToArray() : Array.Empty<ResearchNode>();
            foreach (var r in Research) _researchById.Add(r.Id, r);
            Missions = missions != null ? new List<MissionDef>(missions).ToArray() : Array.Empty<MissionDef>();

            _isBasic = new bool[Goods.Length];
            foreach (var t in Tiers)
                foreach (var n in t.Basic)
                    _isBasic[n.Good] = true;

            Balance = balance ?? new Balance();
        }

        public int GoodCount => Goods.Length;
        public GoodDef Good(string id) => _goodsById[id];
        public int GoodIndex(string id) => _goodsById[id].Index;
        public bool HasGood(string id) => _goodsById.ContainsKey(id);
        public BuildingDef Building(string id) => _buildingsById[id];
        public bool HasBuilding(string id) => _buildingsById.ContainsKey(id);
        public ResearchNode ResearchNode(string id) => _researchById.TryGetValue(id, out var n) ? n : null;
        public bool IsBasicNeed(int good) => _isBasic[good];
    }
}
