using UnityEngine;

namespace TradeWinds.Game
{
    /// <summary>Tiny code-made sprites for map overlays (Resource Flow rings and lines) until art arrives.</summary>
    public static class OverlayArt
    {
        static Sprite _pixel, _ring;

        /// <summary>A 1×1 unit white square: scale it to draw a line segment.</summary>
        public static Sprite Pixel
        {
            get
            {
                if (_pixel) return _pixel;
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var white = new Color32(255, 255, 255, 255);
                tex.SetPixels32(new[] { white, white, white, white });
                tex.Apply();
                return _pixel = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2);
            }
        }

        /// <summary>A thin hollow circle, 1 unit across.</summary>
        public static Sprite Ring
        {
            get
            {
                if (_ring) return _ring;
                const int size = 96;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f, ny = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    byte a = (byte)(255 * Mathf.Clamp01(Mathf.Min((d - 0.84f) * 24f, (1f - d) * 24f)));
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
                tex.SetPixels32(px);
                tex.Apply();
                return _ring = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            }
        }
    }
}
