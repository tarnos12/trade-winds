# Balance guide

Owner: the **Balance designer**. Keep this current whenever a number that changes how the economy feels moves.
Numbers live in `Balance` (`Assets/TradeWinds/Core/Content.cs`, editable in `Assets/TradeWinds/Data/Balance.asset`)
and in the content catalogue (`GameContent.cs`).

## Targets (owner decisions)

- A full run to Victory takes **about 4 hours** for a normal player (owner, 2026-10-12). The scripted benchmark
  plays efficiently and wins sooner; treat ~190–230 game-minutes for the benchmark as on target.
- The **Tariff is the Crown's main income** and is **always exactly 30%** (no slider, no research bonuses).
- Cozy: no fail state. Importing Towns should rarely run out of gold.

## How to measure

- Headless: `Trade Winds → Run Balance Simulation` in the Editor, or a small `dotnet` probe over
  `BenchmarkKingdom.Create(seed, balance)`. The `AutoPlayer` counts the Crown's Gives and Takes.
- Report for every change: Victory minute, largest Town purse, late-game Tariff per minute, "Take potential"
  (what pressing Take on every Town every 2 minutes could pull per minute), Gives, minutes Towns spent below 100
  gold, average happiness.

## Money flows (as measured 2026-10-12, benchmark seed 3)

- Gold enters Towns as **Tax** (minted, ~2,700/min across 7 Towns late game) and leaves only through level-ups,
  upgrades and the Crown's Take. Sales and purchases between Towns move gold around but cancel out.
- Before the fix, Town purses equalled the Tax ever paid: ~515k in total, the richest Town 128k at Victory.
- Exporting Towns whose residents are fed by their own buildings earn Tax without spending it; importing Towns
  (e.g. the Aristocrat estate) spend their Tax on imports and sometimes need a Give.

## Economy v2 (owner, 2026-10-14; built 2026-11-30)

No purse limit; the seller pays the 30% Tariff out of the price; Traders pay on arrival; prices are base x
Sales pressure (0.25x-5x); each tier's Tax breaks even at 1.25x base (before: Burghers and Aristocrats paid
only ~0.2x of their Basic Needs' cost, so supplying them always lost money).

Scripted run (`BalanceReport` test), every 20 game-minutes:

| min | richest Purse | poorest | Tax/min | Tariff/min | Treasury | avg asking price | Gives so far |
|---|---|---|---|---|---|---|---|
| 40 | 13,698 | 6 | 1,806 | 868 | 4,697 | 1.49x | 5 |
| 80 | 46,066 | 488 | 3,205 | 2,211 | 24,958 | 1.99x | 36 |
| 120 | 72,783 | 311 | 5,545 | 3,094 | 69,934 | 2.00x | 88 |
| 160 | 135,759 | 232 | 5,981 | 3,547 | 165,898 | 2.06x | 119 |
| Victory (199) | | | | | 287,095 | | 135 |

Finding (asked as round 6): buyers pay whatever is asked, so a Good that keeps selling sits near 2x (up to 4.5x).
That is above the 1.25x break-even, so importing Towns lose money on every purchase (the scripted player Gives
135 times) while exporters pass 100k at about 2h20.

## Price cap and Tax per house (owner, 2026-11-30)

Buyers won't pay over 1.25× base for their residents' Goods unless starving; Tax only while a house's Basic Needs
are 80% supplied, plus a Luxury bonus; happiness no longer scales Tax. Scripted run:

| min | richest Purse | poorest | Tax/min | Tariff/min | Treasury | avg asking price | Gives so far |
|---|---|---|---|---|---|---|---|
| 40 | 11,721 | 1 | 1,464 | 294 | 3,567 | 1.27x | 0 |
| 80 | 46,544 | 22 | 4,572 | 1,344 | 5,128 | 1.37x | 22 |
| 120 | 88,042 | 24 | 4,447 | 1,819 | 20,989 | 1.54x | 66 |
| 160 | 128,259 | 6 | 5,114 | 1,714 | 35,994 | 1.26x | 118 |
| Victory (165) | | | | | 39,295 | | |

What changed: prices came down (about 1.3–1.5× instead of 2×) and Victory comes sooner (165 min, was 199), but
the Crown earns far less Tariff (185k by Victory, was 469k), importing Towns still run dry (118 Gives), the
richest Purse still passes 100k (about 2h20), and the Aristocrat Estate dips to 87% right after Victory
(expensive Goods wait for the "starving" exception). Counting a Town as starving earlier (below 50% instead of
25%) made it worse: no Victory by 180 min.

## Balance pass 1 (2026-11-30, branch `balance/pass1`)

Targets for the scripted run (owner): Victory at ~3.5–4 h; at most ~10 Gives; Tariff the Crown's main income;
no Purse over 100k before ~3.5 h; Estate happy a minute after Victory.

**Why the old numbers failed** (per-Town probe, seed 3): nearly every purchase above 1.25× base was a *starving*
purchase. Potato, coal, bread, mead, wool and planks were all short Kingdom-wide (e.g. potato made 128/min,
wanted 132; bread 19 vs 37), so buyers' Stock fell below a quarter of their target, they paid any price, and the
lone seller's Sales pressure never paused (with a 30 s window some Town was always buying). Importers (Ironvale,
Claymoor, Goldcrest) paid 2–3× for coal, bread and planks and were bailed out 125 times; Goldcrest's Burghers
rarely had all four Basic Needs, so it earned little Tax. Peasant exporters fed themselves (their Tax is pure
profit) and sold at 2–3×, so they passed 100k at ~2h15. Research materials, not research speed, gated Victory
(cutting research speed 8× changed nothing).

**What changed** (only numbers; rules untouched):

| Number | Old → new | Why |
|---|---|---|
| Needs per person/min | potato 1.3→0.8, wood 0.9→0.55, Basic 1.08→0.65, Luxury 0.6→0.35 | Output now covers demand, so starving buys are rare and prices sit under the cap. Tax is still derived from the 1.25× break-even, so it falls with them (Peasant 12→7.4, Worker 20→12.2, Burgher 143→86, Aristocrat 284→171 per minute): slower Purses. |
| `SalesActiveSec` | 30→15 s | A lone seller's price eases between deliveries instead of ratcheting toward 3×. Not an owner number (the owner set the 2×/5 min… curve, which is unchanged). |
| Research materials | ×3 (`researchCostScale` in `GameContent`) | Run length: Victory 165→214 min. |
| Hut upgrade gold | 100/250/500/900 → 3,000/4,500/6,000/8,000 | A sink for rich Peasant Towns (the scripted run only reaches level 2). |
| Bakery output | 4→5 per worker | Bread was the scarcest Good. |
| `CastleStartWood` | 40→80 | The first research (Quarry, now 75 wood) still comes from the Castle Stock, as Mission 3's tip says. |
| AutoPlayer | upgrades a house only if 1,200 gold remains after paying | It used to upgrade into an empty Purse and then need a Give. |

Scripted run (`BalanceReport` test, seed 3):

| min | richest Purse | poorest | Tax/min | Tariff/min | Treasury | avg asking price | Gives so far |
|---|---|---|---|---|---|---|---|
| 40 | 3,762 | 1 | 874 | 150 | 3,234 | 0.76x | 0 |
| 80 | 3,872 | 2 | 1,278 | 189 | 1,963 | 0.65x | 0 |
| 120 | 28,904 | 1,621 | 3,184 | 616 | 4,376 | 0.78x | 5 |
| 160 | 54,318 | 3,007 | 4,257 | 977 | 25,515 | 0.82x | 5 |
| 200 | 81,246 | 3,036 | 5,142 | 1,109 | 51,523 | 0.84x | 5 |
| Victory (214) + 1 min | 92,051 | 3,967 | 5,758 | 1,349 | 70,699 | 0.88x | 5 |

| Target | Before | After |
|---|---|---|
| Victory | 165 min | 214 min |
| Gives | 118–125 | 5 |
| Lifetime Tariff by Victory | 185k | 120k (Mission gold 6.4k; Takes 15k) |
| First Purse over 100k | ~2h15 | not before Victory (92k at 215 min) |
| Estate a minute after Victory | 87 | 100 |

Seeds 1, 2, 4–7: Victory 212–219 min, 6–9 Gives, no Purse over 100k, Estate 100. (The old numbers reached no
Victory within 260 min on those seeds.)

**Trade-offs, still open:** the Crown is poorer in the first ~100 minutes (Tariff 150–260/min, Treasury mostly
1–4k while the scripted player builds; under 1,500 for ~48 minutes, was ~18; it presses Take 15 times, was 7)
because prices sit at ~0.7–0.9× and less is traded. A 15,000 start Treasury fixes the early squeeze (Takes 9–13,
~16–33 low minutes) but brings the first 100k Purse to ~3h20. Prices of single-seller inputs still climb (planks
~3× to Ironvale, which makes Stone Tools nobody buys); a faster Sawmill helps but speeds research (planks) so much
that Victory drops to ~2h45.

## Superseded: purse limits (2026-10-12, removed by the owner 2026-10-14)

Each Town's purse holds at most **3,000 / 6,000 / 12,000 / 20,000 gold** at levels 1–4; above that the residents
spend the rest (tracked as `PurseOverflow`). Benchmark result: largest purse 20,057 (was 128,055); Victory minute,
Gives, broke-minutes and happiness unchanged.

Levers tried and rejected (all available in `Balance` at neutral defaults):

| Lever | Effect | Why not (yet) |
|---|---|---|
| Lower Tax (`TaxScale` 0.3–0.6) | Smaller purses | Importing Towns go broke: Gives ×4–5, broke-minutes ×5–10 |
| Tariff from the seller's price (`TariffFromSeller`) | Moves Town gold to the Crown on every trade | Tariff income −20%; purses still grow without a limit |
| Building upkeep (`UpkeepPerMinByTier`) | Sink proportional to Town size | Hits poor importers first; rich Towns still hoard |

## Take (owner, 2026-10-12)

Take stays as is (1,000 gold, 2-minute cooldown per Town). It is a **safety net** so a player who runs out of gold
can keep playing, not an income to rely on. Pressing it on every rich Town every 2 minutes could still out-earn the
Tariff (~2,300 vs ~1,150 gold/min late game), but that is a chore the owner accepts. Balance work keeps the Tariff
as the income a normal player relies on; do not design progression that needs Take.
