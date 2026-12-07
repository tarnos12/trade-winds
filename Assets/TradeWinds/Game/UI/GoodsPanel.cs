using System.Collections.Generic;
using System.Linq;
using TradeWinds.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace TradeWinds.Game
{
    /// <summary>The Goods list (top-left, one chip per Good the Kingdom has or makes) and, opened by a chip, the left detail panel:
    /// total Stock, Stock per Town, made/used, who makes and uses it, and the price graph. Opening it turns Resource Flow on.</summary>
    public sealed class GoodsPanel
    {
        sealed class Chip
        {
            public VisualElement Root;
            public Label Stock, Price, Change;
        }

        static readonly PricePeriod[] Periods = { PricePeriod.OneMinute, PricePeriod.FiveMinutes, PricePeriod.ThirtyMinutes, PricePeriod.AllTime };
        static readonly string[] PeriodNames = { "1 min", "5 min", "30 min", "All time" };
        static readonly string[] PeriodAgo = { "1 min ago", "5 min ago", "30 min ago", "start" };

        readonly Hud _hud;
        GameController _game;
        public readonly VisualElement ChipsRoot;
        public readonly VisualElement DetailRoot;
        readonly ScrollView _chipList;
        readonly Dictionary<int, Chip> _chips = new Dictionary<int, Chip>();
        readonly Label _title, _chipsHeader;
        readonly VisualElement _info;
        readonly Button[] _periodButtons = new Button[4];
        readonly PriceGraph _graph;
        PricePeriod _period = PricePeriod.FiveMinutes;

        /// <summary>The Good whose detail panel is open, or -1.</summary>
        public int Selected { get; private set; } = -1;
        public bool IsOpen => Selected >= 0;

        public GoodsPanel(Hud hud)
        {
            _hud = hud;
            ChipsRoot = Ui.Card();
            ChipsRoot.style.position = Position.Absolute;
            ChipsRoot.style.left = 12;
            ChipsRoot.style.top = 64;
            ChipsRoot.style.width = 290;
            _chipsHeader = Ui.Text("", 12, true, Palette.Castle);
            ChipsRoot.Add(_chipsHeader);
            _chipList = Ui.Scroll(360); // leaves room for the Mission card below on small windows
            ChipsRoot.Add(_chipList);

            DetailRoot = Ui.Card();
            DetailRoot.style.position = Position.Absolute;
            DetailRoot.style.left = 310;
            DetailRoot.style.top = 64;
            DetailRoot.style.width = 360;
            DetailRoot.style.maxHeight = new Length(78, LengthUnit.Percent);
            DetailRoot.style.display = DisplayStyle.None;
            _title = Ui.Heading("");
            DetailRoot.Add(Ui.Row(_title, Ui.Button("X", Close)));
            _info = new VisualElement();
            DetailRoot.Add(_info);
            var periodRow = Ui.Row();
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                _periodButtons[i] = Ui.Button(PeriodNames[i], () => { _period = Periods[idx]; Refresh(_game); });
                periodRow.Add(_periodButtons[i]);
            }
            DetailRoot.Add(periodRow);
            _graph = new PriceGraph();
            DetailRoot.Add(_graph);
        }

        int _periodIndex => System.Array.IndexOf(Periods, _period);

        public void Bind(GameController game)
        {
            _game = game;
            Close();
            _chips.Clear();
            _chipList.Clear();
        }

        public void Open(int good)
        {
            Selected = good;
            DetailRoot.style.display = DisplayStyle.Flex;
            DetailRoot.BringToFront(); // above the Mission and Event Log cards
            _hud.KeepMessagesOnTop();
            _game.Board.SetFlowGood(good);
            Refresh(_game);
        }

        public void Close()
        {
            Selected = -1;
            DetailRoot.style.display = DisplayStyle.None;
            _game?.Board?.SetFlowGood(-1);
        }

        public void Refresh(GameController game)
        {
            _game = game;
            var w = game.World;
            if (w == null) return;
            _chipsHeader.text = $"Goods  ·  Stock  ·  price  ·  change over {PeriodNames[_periodIndex]}";
            var present = new List<int>();
            for (int g = 0; g < w.Content.GoodCount; g++)
                if (Market.Present(w, g) || g == Selected) present.Add(g);

            if (!present.SequenceEqual(_chips.Keys.OrderBy(k => k))) RebuildChips(w, present);
            foreach (var g in present) UpdateChip(w, g, _chips[g]);
            if (IsOpen) RefreshDetail(w);
        }

        void RebuildChips(World w, List<int> present)
        {
            _chips.Clear();
            _chipList.Clear();
            foreach (var g in present)
            {
                int good = g;
                var root = new VisualElement();
                root.style.flexDirection = FlexDirection.Row;
                root.style.alignItems = Align.Center;
                root.style.paddingTop = root.style.paddingBottom = 2;
                root.style.paddingLeft = root.style.paddingRight = 4;
                root.style.marginBottom = 1;
                Ui.Radius(root, 3);
                root.RegisterCallback<ClickEvent>(_ => { if (Selected == good) Close(); else Open(good); });
                root.RegisterCallback<PointerEnterEvent>(_ => { if (Selected != good) root.style.backgroundColor = new Color(1, 1, 1, 0.08f); });
                root.RegisterCallback<PointerLeaveEvent>(_ => { if (Selected != good) root.style.backgroundColor = Color.clear; });
                var icon = Ui.Text(w.Content.Goods[g].Name.Substring(0, 1), 12, true, Palette.Ink);
                icon.style.backgroundColor = Palette.Accent;
                icon.style.width = 18;
                icon.style.height = 18;
                icon.style.unityTextAlign = TextAnchor.MiddleCenter;
                icon.style.marginRight = 5;
                Ui.Radius(icon, 3);
                var name = Ui.Text(w.Content.Goods[g].Name, 12);
                name.style.flexGrow = 1;
                name.style.flexBasis = 0;
                name.style.whiteSpace = WhiteSpace.NoWrap;
                name.style.overflow = Overflow.Hidden;
                name.style.textOverflow = TextOverflow.Ellipsis;
                name.style.minWidth = 0;
                var chip = new Chip { Root = root, Stock = Ui.Text("", 12), Price = Ui.Text("", 11, false, Palette.Muted), Change = Ui.Text("", 11, true) };
                chip.Stock.style.width = 38;
                chip.Stock.style.unityTextAlign = TextAnchor.MiddleRight;
                chip.Price.style.width = 44;
                chip.Price.style.unityTextAlign = TextAnchor.MiddleRight;
                chip.Change.style.width = 44;
                chip.Change.style.unityTextAlign = TextAnchor.MiddleRight;
                root.Add(icon);
                root.Add(name);
                root.Add(chip.Stock);
                root.Add(chip.Price);
                root.Add(chip.Change);
                _chipList.Add(root);
                _chips[g] = chip;
            }
        }

        void UpdateChip(World w, int g, Chip chip)
        {
            chip.Stock.text = Compact(Market.KingdomStock(w, g));
            chip.Price.text = $"{Market.AveragePrice(w, g):0.0}g";
            double change = Market.PriceChange(w, g, _period);
            bool up = change > 0.005, down = change < -0.005;
            chip.Change.text = (up ? "^ " : down ? "v " : "= ") + $"{System.Math.Abs(change) * 100:0}%";
            chip.Change.style.color = up ? Palette.Good : down ? Palette.Bad : Palette.Muted;
            chip.Root.style.backgroundColor = g == Selected ? new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0.35f) : Color.clear;
        }

        static string Compact(double v) => v >= 10000 ? $"{v / 1000:0}k" : $"{v:0}";

        void RefreshDetail(World w)
        {
            int g = Selected;
            var content = w.Content;
            _title.text = content.Goods[g].Name;
            _info.Clear();
            double total = Market.KingdomStock(w, g);
            _info.Add(Ui.Text($"In all Towns: {total:N0}", 16, true));
            if (w.Castle != null && w.Castle.Stock[g] >= 1) _info.Add(Ui.Text($"Castle Stock: {w.Castle.Stock[g]:N0}", 12, false, Palette.Muted));
            _info.Add(Ui.Text($"Average price {Market.AveragePrice(w, g):0.0}g", 13));

            _info.Add(Ui.Text("Stock per Town", 12, true, Palette.Castle));
            var stock = w.Towns.Where(t => t.Built && t.Stock[g] >= 0.5).OrderByDescending(t => t.Stock[g]).ToList();
            if (stock.Count == 0) _info.Add(Ui.Text("None in any Town.", 12, false, Palette.Muted));
            foreach (var t in stock.Take(12)) _info.Add(Ui.Text($"{t.Name}: {t.Stock[g]:N0}   (asks {t.Price[g]:0.0}g)", 12));

            double made = Market.MadePerMin(w, g), used = Market.UsedPerMin(w, g), net = made - used;
            _info.Add(Ui.Text($"Made {made:0.0}/min  ·  used {used:0.0}/min  ·  net {net:+0.0;-0.0;0.0}/min", 13, true,
                net > 0.05 ? Palette.Good : net < -0.05 ? Palette.Bad : Palette.Paper));
            var makers = Market.Makers(w, g);
            _info.Add(Ui.Text("Made by: " + (makers.Count == 0 ? "no Town" : string.Join(", ", makers.Select(t => $"{t.Name} ({t.ProductionPerMin[g]:0.0}/min)"))), 12));
            var users = Market.Users(w, g);
            _info.Add(Ui.Text("Used by: " + (users.Count == 0 ? "no Town" : string.Join(", ", users.Select(t => $"{t.Name} ({t.ConsumptionPerMin[g]:0.0}/min)"))), 12));
            _info.Add(Ui.Text("Green ring on the map: makes it. Orange ring: uses it.", 11, false, Palette.Muted));

            for (int i = 0; i < 4; i++)
            {
                double change = Market.PriceChange(w, g, Periods[i]) * 100;
                _periodButtons[i].text = $"{PeriodNames[i]}  {change:+0;-0;0}%";
                Ui.Highlight(_periodButtons[i], Periods[i] == _period);
            }
            _graph.Set(Market.PriceSeries(w, g, _period), PeriodAgo[_periodIndex]);
        }
    }
}
