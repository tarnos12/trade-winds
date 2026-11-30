using System;
using System.Linq;
using NUnit.Framework;
namespace TradeWinds.Core.Tests
{
    /// <summary>Not a check: prints the scripted run's money every 20 game-minutes (purses, Tax, Tariff, asking prices).</summary>
    public class BalanceReport
    {
        [Test]
        public void ScriptedRun_MoneyReport()
        {
            var bot = BenchmarkKingdom.Create();
            var w = bot.World;
            int victoryMin = -1, first100k = -1;
            // Runs to a minute past Victory (Estate happiness then is one of the balance targets), at most 5 game-hours.
            for (int m = 1; m <= 300 && (victoryMin < 0 || m <= victoryMin + 1); m++)
            {
                bot.Run(Scenarios.TicksPerMinute);
                if (first100k < 0 && w.Towns.Any(t => t.Gold > 100000)) first100k = m;
                if (victoryMin < 0 && w.Victory) victoryMin = m;
                if (m % 20 != 0 && m != victoryMin + 1) continue;
                var golds = w.Towns.Select(t => t.Gold).ToArray();
                double avgMult = 0; int n = 0;
                foreach (var t in w.Towns) for (int g = 0; g < w.Content.GoodCount; g++) if (t.Stock[g] >= 1) { avgMult += t.SalesAdj[g]; n++; }
                double tax = w.Towns.Sum(t => t.TaxPerMin), tariff = w.Towns.Sum(t => t.TariffPerMin);
                TestContext.WriteLine($"t={m} towns={w.Towns.Count} purses min={golds.Min():0} avg={golds.Average():0} max={golds.Max():0} | tax/min={tax:0} tariff/min={tariff:0} treasury={w.Treasury:0} | avg ask={avgMult / Math.Max(1, n):0.00}x max ask={w.Towns.Max(t => t.SalesAdj.Max()):0.00}x | estate={MissionSim.EstateHappiness(w):0.0} mission={w.MissionIndex} gives={bot.Gives}");
            }
            TestContext.WriteLine(bot.Report());
            TestContext.WriteLine($"victory={victoryMin}min gives={bot.Gives} takes={bot.Takes} lifetime tariff={w.LifetimeTariff:0} first purse over 100k={first100k}min");
        }
    }
}
