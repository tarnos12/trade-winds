using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace TradeWinds.Game
{
    /// <summary>A small labelled line graph of a Good's average price (drawn with Painter2D; quiet grid).</summary>
    public sealed class PriceGraph : VisualElement
    {
        const float Left = 44, Right = 8, Top = 8, Bottom = 20;
        readonly List<double> _series = new List<double>();
        readonly Label _max, _min, _start, _end;
        double _lo, _hi;

        public PriceGraph()
        {
            style.height = 130;
            style.marginTop = 6;
            style.backgroundColor = new Color(0, 0, 0, 0.28f);
            Ui.Radius(this, 4);
            generateVisualContent += Draw;
            RegisterCallback<GeometryChangedEvent>(_ => MarkDirtyRepaint());
            _max = Axis(); _min = Axis(); _start = Axis(); _end = Axis();
            _max.style.left = 3; _max.style.top = Top - 5;
            _min.style.left = 3; _min.style.bottom = Bottom - 5;
            _start.style.left = Left; _start.style.bottom = 3;
            _end.style.right = Right; _end.style.bottom = 3;
            foreach (var l in new[] { _max, _min, _start, _end }) Add(l);
        }

        static Label Axis()
        {
            var l = Ui.Text("", 10, false, Palette.Muted);
            l.pickingMode = PickingMode.Ignore;
            l.style.position = Position.Absolute;
            l.style.marginTop = l.style.marginBottom = 0;
            return l;
        }

        /// <summary>Show a price series (oldest first); <paramref name="startLabel"/> names the left edge ("5 min ago").</summary>
        public void Set(List<double> series, string startLabel)
        {
            _series.Clear();
            int stride = Mathf.Max(1, series.Count / 240);
            for (int i = 0; i < series.Count; i += stride) _series.Add(series[i]);
            if (series.Count > 0 && stride > 1) _series[_series.Count - 1] = series[series.Count - 1];
            _lo = double.MaxValue; _hi = double.MinValue;
            foreach (var v in _series) { if (v < _lo) _lo = v; if (v > _hi) _hi = v; }
            if (_series.Count == 0) { _lo = 0; _hi = 1; }
            double pad = System.Math.Max((_hi - _lo) * 0.08, _hi * 0.03 + 0.01);
            _lo -= pad; _hi += pad;
            _max.text = $"{_hi:0.0}g";
            _min.text = $"{_lo:0.0}g";
            _start.text = startLabel;
            _end.text = "now";
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext mgc)
        {
            float w = contentRect.width, h = contentRect.height;
            if (w < 60 || h < 40) return;
            var p = mgc.painter2D;
            var r = new Rect(Left, Top, w - Left - Right, h - Top - Bottom);
            p.lineWidth = 1;
            p.strokeColor = new Color(1f, 1f, 1f, 0.07f);
            for (int i = 0; i <= 3; i++)
            {
                float y = r.yMin + r.height * i / 3f;
                p.BeginPath(); p.MoveTo(new Vector2(r.xMin, y)); p.LineTo(new Vector2(r.xMax, y)); p.Stroke();
            }
            for (int i = 0; i <= 4; i++)
            {
                float x = r.xMin + r.width * i / 4f;
                p.BeginPath(); p.MoveTo(new Vector2(x, r.yMin)); p.LineTo(new Vector2(x, r.yMax)); p.Stroke();
            }
            if (_series.Count < 2) return;
            bool up = _series[_series.Count - 1] >= _series[0];
            p.lineWidth = 2;
            p.lineJoin = LineJoin.Round;
            p.strokeColor = up ? Palette.Good : Palette.Bad;
            p.BeginPath();
            for (int i = 0; i < _series.Count; i++)
            {
                float x = r.xMin + r.width * i / (_series.Count - 1);
                float y = r.yMax - (float)((_series[i] - _lo) / (_hi - _lo)) * r.height;
                if (i == 0) p.MoveTo(new Vector2(x, y)); else p.LineTo(new Vector2(x, y));
            }
            p.Stroke();
        }
    }
}
