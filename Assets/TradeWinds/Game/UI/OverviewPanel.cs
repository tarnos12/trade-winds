using System;
using System.Collections.Generic;
using System.Linq;
using TradeWinds.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace TradeWinds.Game
{
    /// <summary>Kingdom Overview: one row per Town, sortable by any column (click its header);
    /// click a row to centre the camera on the Town and open its panel.</summary>
    public sealed class OverviewPanel
    {
        sealed class Column
        {
            public string Title;
            public float Width;
            public Func<Town, double> Number;
            public Func<Town, string> Text;
            public Func<Town, Color> Color;
        }

        readonly Hud _hud;
        public readonly VisualElement Root;
        readonly List<Column> _columns = new List<Column>();
        int _sort;
        bool _ascending = true;
        Dictionary<Town, int> _alertCount = new Dictionary<Town, int>();
        World _world;

        public OverviewPanel(Hud hud)
        {
            _hud = hud;
            Root = Ui.Card();
            Root.style.position = Position.Absolute;
            Root.style.left = 40;
            Root.style.right = 40;
            Root.style.top = 60;
            Root.style.bottom = 110;
            Root.style.backgroundColor = new Color(0.1f, 0.08f, 0.055f, 0.98f);
        }

        void DefineColumns(World w)
        {
            _columns.Clear();
            _columns.Add(new Column { Title = "Town", Width = 110, Text = t => t.Name, Color = t => Palette.ForTown(t.Id) });
            _columns.Add(new Column { Title = "Level", Width = 44, Number = t => t.Level });
            _columns.Add(new Column
            {
                Title = "People (P/W/B/A)", Width = 120, Number = t => t.TotalPopulation,
                Text = t => string.Join(" / ", t.Population.Select(p => p.ToString("0"))),
            });
            _columns.Add(new Column { Title = "Happiness", Width = 76, Number = t => Happiness(w, t), Text = t => $"{Happiness(w, t):0}%", Color = t => Ui.HappinessColor(Happiness(w, t)) });
            _columns.Add(new Column { Title = "Purse", Width = 76, Number = t => t.Gold, Text = t => $"{t.Gold:N0}g" });
            _columns.Add(new Column { Title = "Tax/min", Width = 64, Number = t => t.TaxPerMin, Text = t => $"{t.TaxPerMin:0.0}" });
            _columns.Add(new Column { Title = "Tariff/min", Width = 72, Number = t => t.TariffPerMin, Text = t => $"{t.TariffPerMin:0.0}" });
            _columns.Add(new Column
            {
                Title = "Makes most", Width = 150, Number = t => TopMade(w, t, out _),
                Text = t => { double v = TopMade(w, t, out int g); return g < 0 ? "-" : $"{w.Content.Goods[g].Name} {v:0.0}/min"; },
            });
            _columns.Add(new Column
            {
                Title = "Lacks", Width = 190, Number = t => Lacking(w, t).Count,
                Text = t => { var l = Lacking(w, t); return l.Count == 0 ? "-" : string.Join(", ", l); },
                Color = t => Lacking(w, t).Count > 0 ? Palette.Bad : Palette.Muted,
            });
            _columns.Add(new Column
            {
                Title = "Alerts", Width = 56, Number = t => AlertsOf(t),
                Text = t => AlertsOf(t) == 0 ? "-" : AlertsOf(t).ToString(),
                Color = t => AlertsOf(t) > 0 ? Palette.Warn : Palette.Muted,
            });
        }

        int AlertsOf(Town t) => _alertCount.TryGetValue(t, out var n) ? n : 0;

        static double Happiness(World w, Town t)
        {
            double pop = 0, sum = 0;
            for (int i = 0; i < 4; i++)
            {
                pop += t.Population[i];
                sum += t.Population[i] * t.EffectiveHappiness(i, w.Tick);
            }
            return pop > 0.01 ? sum / pop : 0;
        }

        static double TopMade(World w, Town t, out int good)
        {
            good = -1;
            double best = 0.05;
            for (int g = 0; g < w.Content.GoodCount; g++)
                if (t.ProductionPerMin[g] > best) { best = t.ProductionPerMin[g]; good = g; }
            return good < 0 ? 0 : best;
        }

        static List<string> Lacking(World w, Town t)
        {
            var names = new List<string>();
            for (int tier = 0; tier < 4; tier++)
            {
                if (t.Population[tier] < 1) continue;
                foreach (var n in w.Content.Tiers[tier].Basic)
                {
                    string name = w.Content.Goods[n.Good].Name;
                    if (t.Satisfaction[tier][n.Good] < 0.8 && !names.Contains(name)) names.Add(name);
                }
            }
            return names;
        }

        public void Rebuild(GameController game)
        {
            var w = game.World;
            _world = w;
            if (_columns.Count == 0 || !ReferenceEquals(w, _lastWorld)) { DefineColumns(w); _lastWorld = w; }
            _alertCount = Alerts.For(w).Where(a => a.Town != null).GroupBy(a => a.Town).ToDictionary(g => g.Key, g => g.Count());

            Root.Clear();
            Root.Add(Ui.Row(Ui.Heading("Kingdom Overview"), Ui.Button("Close", _hud.ToggleOverview)));
            Root.Add(Ui.Text("Click a column to sort. Click a Town to go to it.", 12, false, Palette.Muted));

            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.marginTop = 6;
            for (int i = 0; i < _columns.Count; i++)
            {
                int idx = i;
                var c = _columns[i];
                string arrow = _sort == i ? (_ascending ? " ^" : " v") : "";
                var h = Ui.Text(c.Title + arrow, 12, true, Palette.Castle);
                h.style.width = c.Width;
                h.style.marginRight = 8;
                h.RegisterCallback<ClickEvent>(_ =>
                {
                    if (_sort == idx) _ascending = !_ascending;
                    else { _sort = idx; _ascending = true; }
                    _hud.MarkDirty();
                });
                header.Add(h);
            }
            Root.Add(header);

            var towns = w.Towns.Where(t => t.Built).ToList();
            var col = _columns[_sort];
            Func<Town, IComparable> key = col.Number != null ? (Func<Town, IComparable>)(t => col.Number(t)) : (t => col.Text(t));
            towns = (_ascending ? towns.OrderBy(key) : towns.OrderByDescending(key)).ToList();

            var list = new ScrollView(ScrollViewMode.Vertical);
            list.style.flexGrow = 1;
            foreach (var t in towns)
            {
                var town = t;
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.paddingTop = row.style.paddingBottom = 3;
                Ui.Radius(row, 3);
                row.RegisterCallback<PointerEnterEvent>(_ => row.style.backgroundColor = new Color(1, 1, 1, 0.08f));
                row.RegisterCallback<PointerLeaveEvent>(_ => row.style.backgroundColor = Color.clear);
                row.RegisterCallback<ClickEvent>(_ =>
                {
                    game.FocusOn(town.Center);
                    game.SelectTown(town);
                    _hud.CloseOverview();
                });
                foreach (var c in _columns)
                {
                    string text = c.Text != null ? c.Text(t) : c.Number(t).ToString("0");
                    var cell = Ui.Text(text, 12, false, c.Color != null ? c.Color(t) : Palette.Paper);
                    cell.style.width = c.Width;
                    cell.style.marginRight = 8;
                    row.Add(cell);
                }
                list.Add(row);
            }
            Root.Add(list);
            if (towns.Count == 0) Root.Add(Ui.Text("No Towns yet.", 13, false, Palette.Muted));
        }

        World _lastWorld;
    }
}
