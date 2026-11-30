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
            for (int m = 1; m <= 200 && !w.Victory; m++)
            {
                bot.Run(Scenarios.TicksPerMinute);
                if (m % 20 != 0) continue;
                var golds = w.Towns.Select(t => t.Gold).ToArray();
                double avgMult = 0; int n = 0;
                foreach (var t in w.Towns) for (int g = 0; g < w.Content.GoodCount; g++) if (t.Stock[g] >= 1) { avgMult += t.SalesAdj[g]; n++; }
                double tax = w.Towns.Sum(t => t.TaxPerMin), tariff = w.Towns.Sum(t => t.TariffPerMin);
                TestContext.WriteLine($"t={m} towns={w.Towns.Count} purses min={golds.Min():0} avg={golds.Average():0} max={golds.Max():0} | tax/min={tax:0} tariff/min={tariff:0} treasury={w.Treasury:0} | avg ask={avgMult / Math.Max(1, n):0.00}x max ask={w.Towns.Max(t => t.SalesAdj.Max()):0.00}x | estate={MissionSim.EstateHappiness(w):0.0} mission={w.MissionIndex} gives={bot.Gives}");
            }
            TestContext.WriteLine(bot.Report());
        }
    }
}
