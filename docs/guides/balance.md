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
