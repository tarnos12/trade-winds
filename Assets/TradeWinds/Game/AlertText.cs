using TradeWinds.Core;
using UnityEngine;

namespace TradeWinds.Game
{
    /// <summary>Player-facing wording and colours for map alerts (hover hints, Kingdom Overview).</summary>
    public static class AlertText
    {
        public static string For(World w, Alert a)
        {
            string good = a.Good >= 0 ? w.Content.Goods[a.Good].Name : "";
            string town = a.Town != null ? a.Town.Name : "";
            switch (a.Kind)
            {
                case AlertKind.MissingBasicNeed:
                    return $"No {good}: build a {MakerOf(w, a.Good)} or let Traders buy it.";
                case AlertKind.IdleWorkplace:
                    return a.Good >= 0
                        ? $"{a.Building.Def.Name} is idle: it has no {good}. Build a {MakerOf(w, a.Good)} or let Traders buy it."
                        : $"{a.Building.Def.Name} is idle: no workers. Build more {a.Building.Def.Tier} homes in {town}.";
                case AlertKind.Unhappy:
                    return $"{town} has unhappy residents: check the Basic Needs they are missing.";
                case AlertKind.BlockedBuild:
                    return $"{a.Building.Def.Name} can't finish: no one has {good} to deliver. Build a {MakerOf(w, a.Good)}.";
                case AlertKind.EmptyPurse:
                    return $"{town}'s Purse is empty: its Traders can't pay until it earns Tax or sells Goods.";
                default: return "";
            }
        }

        /// <summary>One character drawn on the map icon.</summary>
        public static string Glyph(AlertKind k)
        {
            switch (k)
            {
                case AlertKind.MissingBasicNeed: return "!";
                case AlertKind.IdleWorkplace: return "z";
                case AlertKind.Unhappy: return "-";
                case AlertKind.BlockedBuild: return "x";
                default: return "g";
            }
        }

        public static Color ColorOf(AlertKind k)
        {
            switch (k)
            {
                case AlertKind.MissingBasicNeed: return Palette.Bad;
                case AlertKind.IdleWorkplace: return Palette.Warn;
                case AlertKind.Unhappy: return Palette.Hex("#e08a4a");
                case AlertKind.BlockedBuild: return Palette.Hex("#c070d0");
                default: return Palette.Hex("#e0d070");
            }
        }

        static string MakerOf(World w, int good)
        {
            if (good < 0) return "producer";
            foreach (var def in w.Content.Buildings)
                if (def.OutputGood == good) return def.Name;
            return "producer";
        }
    }
}
