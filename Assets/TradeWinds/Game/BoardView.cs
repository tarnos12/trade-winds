using System.Collections.Generic;
using TradeWinds.Core;
using Terrain = TradeWinds.Core.Terrain;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace TradeWinds.Game
{
    /// <summary>Draws the sim: hex Tilemap terrain, roads and fog; Castle, Town and building tokens; moving
    /// Traders, Porters and Scouts. Reads the core only; never owns sim state (ADR 0002).</summary>
    public sealed class BoardView : MonoBehaviour
    {
        public Grid Grid;
        public Tilemap TerrainMap;
        public Tilemap RoadMap;
        public Tilemap FogMap;

        const int OrderBuilding = 10, OrderLabel = 11, OrderPorter = 12, OrderTrader = 13, OrderScout = 14, OrderHover = 30;

        World _world;
        readonly Dictionary<Terrain, Tile> _terrainTiles = new Dictionary<Terrain, Tile>();
        readonly Dictionary<Sprite, Tile> _spriteTiles = new Dictionary<Sprite, Tile>();
        readonly Dictionary<int, AnimatedHexTile> _waterTiles = new Dictionary<int, AnimatedHexTile>();
        Tilemap _depositMap;
        Tile _roadTile, _fogTile;
        int _drawnRoadVersion = -1, _drawnFogVersion = -1;
        Font _font;

        readonly Dictionary<Town, Token> _towns = new Dictionary<Town, Token>();
        readonly Dictionary<Building, Token> _buildings = new Dictionary<Building, Token>();
        readonly Dictionary<CastleBuilding, Token> _compound = new Dictionary<CastleBuilding, Token>();
        Token _castle;
        readonly List<SpriteRenderer> _traderPool = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> _porterPool = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> _scoutPool = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> _markerPool = new List<SpriteRenderer>();
        SpriteRenderer _hover;
        SpriteRenderer _selection;
        Transform _dynamicRoot;

        // Overlays: Resource Flow, alert icons, Trader cargo labels.
        sealed class AlertIcon
        {
            public SpriteRenderer Body;
            public TextMesh Glyph;
        }

        sealed class CargoLabel
        {
            public GameObject Root;
            public TextMesh Text;
            public MeshRenderer Mesh;
            public SpriteRenderer Back;
        }

        int _flowGood = -1;
        float _nextOverlay;
        int _cargoUsed;
        Camera _cam;
        readonly List<SpriteRenderer> _flowLines = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> _flowRings = new List<SpriteRenderer>();
        readonly List<AlertIcon> _alertIcons = new List<AlertIcon>();
        readonly List<CargoLabel> _cargoLabels = new List<CargoLabel>();
        readonly Dictionary<Hex, List<string>> _alertHints = new Dictionary<Hex, List<string>>();
        const int OrderFlowLine = 5, OrderFlowRing = 9, OrderAlert = 20;

        sealed class Token
        {
            public GameObject Root;
            public SpriteRenderer Body;
            public TextMesh Label;
            public SpriteRenderer Bar;
        }

        public void Bind(World world)
        {
            _world = world;
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_dynamicRoot != null) Destroy(_dynamicRoot.gameObject);
            _dynamicRoot = new GameObject("Dynamic").transform;
            _dynamicRoot.SetParent(transform, false);
            _towns.Clear();
            _buildings.Clear();
            _compound.Clear();
            _castle = null;
            _traderPool.Clear();
            _porterPool.Clear();
            _scoutPool.Clear();
            _markerPool.Clear();
            _flowLines.Clear();
            _flowRings.Clear();
            _alertIcons.Clear();
            _cargoLabels.Clear();
            _alertHints.Clear();
            _flowGood = -1;
            _nextOverlay = 0;
            _cam = Camera.main;

            TerrainMap.ClearAllTiles();
            RoadMap.ClearAllTiles();
            if (FogMap != null) FogMap.ClearAllTiles();
            if (_depositMap == null) _depositMap = NewLayer("Deposits", TerrainOrder() + 1);
            _depositMap.ClearAllTiles();
            var board = world.Board;
            var depth = TerrainArt.Available ? WaterDepth(board) : null;
            for (int row = 0; row < board.Height; row++)
            for (int col = 0; col < board.Width; col++)
            {
                var cell = new Vector3Int(col, row, 0);
                var t = board[Core.Board.FromOffset(col, row)];
                TerrainMap.SetTile(cell, TileFor(t, col, row, depth));
                var deposit = TerrainArt.Available ? TerrainArt.Deposit(t) : null;
                if (deposit != null) _depositMap.SetTile(cell, SpriteTile(deposit[Pick(col, row, deposit.Length)]));
            }
            _drawnRoadVersion = -1;
            _drawnFogVersion = -1;

            _hover = NewSprite("Hover", SpriteFactory.HexOutline, Color.white, OrderHover);
            _hover.transform.localScale = Vector3.one * 0.98f;
            _selection = NewSprite("Selection", SpriteFactory.HexOutline, Palette.Accent, OrderHover - 1);
            _selection.gameObject.SetActive(false);
        }

        /// <summary>Art tile for a hex: a variant picked by position, animated water by distance from land.
        /// Falls back to a tinted hex where there is no art (Mountains) or no sheet at all.</summary>
        TileBase TileFor(Terrain t, int col, int row, int[] depth)
        {
            if (!TerrainArt.Available) return TileFor(t);
            if (t == Terrain.Water || t == Terrain.Fish)
            {
                int d = Mathf.Clamp(depth[row * _world.Board.Width + col] - 1, 0, 2);
                int phase = Pick(col, row, 3);
                int key = d * 8 + (t == Terrain.Fish ? 4 : 0) + phase;
                if (!_waterTiles.TryGetValue(key, out var water))
                {
                    water = ScriptableObject.CreateInstance<AnimatedHexTile>();
                    water.Frames = TerrainArt.Water(d, t == Terrain.Fish);
                    water.FramesPerSecond = 2f;
                    water.StartTime = phase;
                    _waterTiles[key] = water;
                }
                return water;
            }
            var ground = TerrainArt.Ground(t);
            return ground != null ? SpriteTile(ground[Pick(col, row, ground.Length)]) : TileFor(t);
        }

        Tile SpriteTile(Sprite s)
        {
            if (_spriteTiles.TryGetValue(s, out var tile)) return tile;
            tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = s;
            tile.flags = TileFlags.LockColor;
            _spriteTiles[s] = tile;
            return tile;
        }

        /// <summary>Stable pseudo-random variant for a hex (the same map always looks the same).</summary>
        static int Pick(int col, int row, int count)
        {
            if (count <= 1) return 0;
            uint h = (uint)(col * 73856093) ^ (uint)(row * 19349663);
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            return (int)(h % (uint)count);
        }

        /// <summary>Steps from each hex to the nearest land (1 = coast); land is 0.</summary>
        static int[] WaterDepth(Core.Board board)
        {
            var dist = new int[board.Width * board.Height];
            var queue = new Queue<Hex>();
            for (int row = 0; row < board.Height; row++)
            for (int col = 0; col < board.Width; col++)
            {
                var h = Core.Board.FromOffset(col, row);
                bool water = board[h] == Terrain.Water || board[h] == Terrain.Fish;
                dist[row * board.Width + col] = water ? int.MaxValue : 0;
                if (!water) queue.Enqueue(h);
            }
            while (queue.Count > 0)
            {
                var h = queue.Dequeue();
                Core.Board.ToOffset(h, out int c0, out int r0);
                int d = dist[r0 * board.Width + c0];
                for (int dir = 0; dir < 6; dir++)
                {
                    var n = h.Neighbor(dir);
                    if (!board.Contains(n)) continue;
                    Core.Board.ToOffset(n, out int c, out int r);
                    int i = r * board.Width + c;
                    if (dist[i] <= d + 1) continue;
                    dist[i] = d + 1;
                    queue.Enqueue(n);
                }
            }
            // A board with no land at all: treat every hex as open water.
            for (int i = 0; i < dist.Length; i++) if (dist[i] == int.MaxValue) dist[i] = 2;
            return dist;
        }

        int TerrainOrder()
        {
            var r = TerrainMap.GetComponent<TilemapRenderer>();
            return r != null ? r.sortingOrder : 0;
        }

        Tilemap NewLayer(string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Grid.transform, false);
            var map = go.AddComponent<Tilemap>();
            go.AddComponent<TilemapRenderer>().sortingOrder = order;
            return map;
        }

        Tile TileFor(Terrain t)
        {
            if (_terrainTiles.TryGetValue(t, out var tile)) return tile;
            tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = SpriteFactory.Hex;
            tile.color = Palette.For(t);
            tile.flags = TileFlags.LockColor;
            _terrainTiles[t] = tile;
            return tile;
        }

        // ------------------------------------------------------------------ coordinates

        public Vector3 HexToWorld(Hex h)
        {
            Core.Board.ToOffset(h, out int col, out int row);
            return Grid.GetCellCenterWorld(new Vector3Int(col, row, 0));
        }

        public Hex WorldToHex(Vector3 world)
        {
            var cell = Grid.WorldToCell(world);
            return Core.Board.FromOffset(cell.x, cell.y);
        }

        // ------------------------------------------------------------------ per-frame

        /// <param name="alpha">Fraction of the way to the next tick, for smooth movement.</param>
        public void Render(float alpha)
        {
            if (_world == null) return;
            SyncRoads();
            SyncFog();
            SyncCastle();
            SyncTowns();
            SyncBuildings();
            DrawTraders(alpha);
            DrawPorters(alpha);
            DrawScouts();
            UpdateOverlays();
        }

        /// <summary>Turn Resource Flow on for a Good (green ring: makes it, orange ring: uses it, lines: who sells to whom); -1 = off.</summary>
        public void SetFlowGood(int good)
        {
            _flowGood = good;
            _nextOverlay = 0;
        }

        /// <summary>Hover text for the alerts on a hex ("" when none).</summary>
        public string AlertHint(Hex hex) =>
            _alertHints.TryGetValue(hex, out var list) ? string.Join("\n", list) : "";

        void UpdateOverlays()
        {
            if (Time.unscaledTime < _nextOverlay) return;
            _nextOverlay = Time.unscaledTime + 0.25f;
            DrawAlerts();
            DrawFlow();
        }

        void DrawAlerts()
        {
            _alertHints.Clear();
            var counts = new Dictionary<Hex, int>();
            int used = 0;
            foreach (var a in Alerts.For(_world))
            {
                var hex = a.Building != null ? a.Building.Hex : a.Town.Center;
                counts.TryGetValue(hex, out int n);
                counts[hex] = n + 1;
                while (_alertIcons.Count <= used) _alertIcons.Add(NewAlertIcon());
                var icon = _alertIcons[used++];
                icon.Body.gameObject.SetActive(true);
                icon.Body.color = AlertText.ColorOf(a.Kind);
                icon.Glyph.text = AlertText.Glyph(a.Kind);
                icon.Body.transform.position = HexToWorld(hex) + new Vector3(0.3f - n * 0.22f, 0.34f, 0);
                if (!_alertHints.TryGetValue(hex, out var hints)) _alertHints[hex] = hints = new List<string>();
                hints.Add(AlertText.For(_world, a));
            }
            for (int i = used; i < _alertIcons.Count; i++) _alertIcons[i].Body.gameObject.SetActive(false);
        }

        AlertIcon NewAlertIcon()
        {
            const float size = 0.24f;
            var body = NewSprite("Alert", SpriteFactory.Circle, Color.white, OrderAlert);
            body.transform.localScale = Vector3.one * size;
            var glyph = NewText(body.transform, "Glyph", 0.03f / size, OrderAlert + 1);
            glyph.color = Palette.Ink;
            glyph.fontStyle = FontStyle.Bold;
            return new AlertIcon { Body = body, Glyph = glyph };
        }

        void DrawFlow()
        {
            int rings = 0, lines = 0;
            if (_flowGood >= 0)
            {
                var makers = Market.Makers(_world, _flowGood);
                var users = Market.Users(_world, _flowGood);
                foreach (var t in makers) FlowRing(rings++, t.Center, 1.2f, Palette.Good);
                foreach (var t in users) FlowRing(rings++, t.Center, 0.98f, new Color(1f, 0.6f, 0.15f));
                var flows = Market.Flows(_world, _flowGood);
                double max = 0.0001;
                foreach (var f in flows) if (f.Amount > max) max = f.Amount;
                foreach (var f in flows)
                {
                    Hex? from = f.Seller != null ? f.Seller.Center : _world.Castle?.Center;
                    Hex? to = f.Buyer != null ? f.Buyer.Center : _world.Castle?.Center;
                    if (from == null || to == null) continue;
                    var a = HexToWorld(from.Value);
                    var b = HexToWorld(to.Value);
                    var d = b - a;
                    float len = d.magnitude;
                    if (len < 0.01f) continue;
                    var sr = Pooled(_flowLines, lines++, "FlowLine", OverlayArt.Pixel, Color.white, OrderFlowLine, 1f);
                    sr.transform.position = (a + b) * 0.5f;
                    sr.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                    sr.transform.localScale = new Vector3(len, Mathf.Lerp(0.05f, 0.2f, (float)(f.Amount / max)), 1f);
                    sr.color = f.WantedOnly ? new Color(1f, 0.6f, 0.15f, 0.3f) : new Color(Palette.Trader.r, Palette.Trader.g, Palette.Trader.b, 0.85f);
                }
            }
            for (int i = rings; i < _flowRings.Count; i++) _flowRings[i].gameObject.SetActive(false);
            for (int i = lines; i < _flowLines.Count; i++) _flowLines[i].gameObject.SetActive(false);
        }

        void FlowRing(int index, Hex center, float scale, Color color)
        {
            var sr = Pooled(_flowRings, index, "FlowRing", OverlayArt.Ring, color, OrderFlowRing, 1f);
            sr.transform.position = HexToWorld(center);
            sr.transform.localScale = Vector3.one * scale;
            sr.color = color;
        }

        public void SetHover(Hex? hex, bool valid)
        {
            if (hex == null || !_world.Board.Contains(hex.Value))
            {
                _hover.gameObject.SetActive(false);
                return;
            }
            _hover.gameObject.SetActive(true);
            _hover.transform.position = HexToWorld(hex.Value);
            _hover.color = valid ? Palette.Good : Palette.Bad;
        }

        public void SetSelection(Hex? hex)
        {
            if (_selection == null) return;
            _selection.gameObject.SetActive(hex.HasValue);
            if (hex.HasValue) _selection.transform.position = HexToWorld(hex.Value);
        }

        void SyncRoads()
        {
            if (_drawnRoadVersion == _world.RoadVersion) return;
            _drawnRoadVersion = _world.RoadVersion;
            if (_roadTile == null)
            {
                _roadTile = ScriptableObject.CreateInstance<Tile>();
                _roadTile.sprite = SpriteFactory.Hex;
                _roadTile.color = new Color(Palette.Road.r, Palette.Road.g, Palette.Road.b, 0.85f);
                _roadTile.flags = TileFlags.LockColor;
                _roadTile.transform = Matrix4x4.Scale(new Vector3(0.45f, 0.45f, 1f));
            }
            RoadMap.ClearAllTiles();
            foreach (var h in _world.Roads)
            {
                Core.Board.ToOffset(h, out int col, out int row);
                RoadMap.SetTile(new Vector3Int(col, row, 0), _roadTile);
            }
        }

        void SyncFog()
        {
            if (FogMap == null || _drawnFogVersion == _world.FogVersion) return;
            _drawnFogVersion = _world.FogVersion;
            if (_fogTile == null)
            {
                _fogTile = ScriptableObject.CreateInstance<Tile>();
                _fogTile.sprite = SpriteFactory.Hex;
                _fogTile.color = Palette.Fog;
                _fogTile.flags = TileFlags.LockColor;
            }
            var board = _world.Board;
            for (int row = 0; row < board.Height; row++)
            for (int col = 0; col < board.Width; col++)
            {
                var cell = new Vector3Int(col, row, 0);
                bool fog = !_world.IsRevealed(Core.Board.FromOffset(col, row));
                if (fog != FogMap.HasTile(cell)) FogMap.SetTile(cell, fog ? _fogTile : null);
            }
        }

        void SyncCastle()
        {
            var castle = _world.Castle;
            if (castle == null) return;
            if (_castle == null)
            {
                _castle = TerrainArt.Castle != null
                    ? NewToken("Castle", TerrainArt.Castle, Color.white, 1.1f, "")
                    : NewToken("Castle", SpriteFactory.Diamond, Palette.Castle, 0.85f, "K");
                _castle.Root.transform.position = HexToWorld(castle.Center);
                _castle.Label.color = Palette.Ink;
                SetBar(_castle, 1);
            }
            foreach (var cb in castle.Compound)
            {
                if (_compound.ContainsKey(cb)) continue;
                var tok = NewToken(cb.Def.Name, SpriteFactory.Square, Palette.Castle, 0.5f, Palette.Letter(cb.Def));
                tok.Root.transform.position = HexToWorld(cb.Hex);
                SetBar(tok, 1);
                _compound[cb] = tok;
            }
            foreach (var kv in _compound)
                kv.Value.Label.text = Palette.Letter(kv.Key.Def) + (kv.Key.Level > 1 ? kv.Key.Level.ToString() : "");
        }

        void SyncTowns()
        {
            foreach (var town in _world.Towns)
            {
                if (!_towns.TryGetValue(town, out var tok))
                {
                    tok = NewToken("Town " + town.Id, SpriteFactory.Diamond, Palette.ForTown(town.Id), 0.62f, town.Id.ToString());
                    tok.Label.color = Palette.Paper;
                    tok.Label.fontStyle = FontStyle.Bold;
                    tok.Root.transform.position = HexToWorld(town.Center);
                    _towns[town] = tok;
                }
                var c = Palette.ForTown(town.Id);
                tok.Body.color = town.Built ? c : new Color(c.r, c.g, c.b, 0.45f);
                double progress = town.Built ? 1 : (_world.Tick - town.FoundedTick) / (double)_world.Content.Balance.Ticks(_world.Content.Balance.TownBuildSec);
                SetBar(tok, progress);
            }
            Sweep(_towns, t => _world.Towns.Contains(t));
        }

        void SyncBuildings()
        {
            int markers = 0;
            foreach (var town in _world.Towns)
            foreach (var b in town.Buildings)
            {
                if (!_buildings.TryGetValue(b, out var tok))
                {
                    var art = ArtFor(b.Def);
                    tok = art != null
                        ? NewToken(b.Def.Name, art, Color.white, 1.4f, "")
                        : NewToken(b.Def.Name, b.IsHouse ? SpriteFactory.Square : SpriteFactory.Circle,
                            Palette.ForBuilding(b.Def), 0.5f, Palette.Letter(b.Def));
                    tok.Root.transform.position = HexToWorld(b.Hex);
                    _buildings[b] = tok;
                }
                bool hasArt = ArtFor(b.Def) != null;
                var c = hasArt ? Color.white : Palette.ForBuilding(b.Def);
                bool idle = b.Built && b.IsWorkplace && b.Workers <= 0.01 && !b.IsUpgrading;
                tok.Body.color = !b.Built ? new Color(c.r, c.g, c.b, 0.4f) : idle ? Color.Lerp(c, Color.gray, 0.6f) : c;
                tok.Label.text = (hasArt ? "" : Palette.Letter(b.Def)) + (b.Level > 1 ? b.Level.ToString() : "");
                SetBar(tok, TownSim.ConstructionProgress(_world, b));
                if (b.Priority)
                {
                    var star = Pooled(_markerPool, markers++, "Priority", SpriteFactory.Diamond, Palette.Accent, OrderLabel + 1, 0.14f);
                    star.transform.position = HexToWorld(b.Hex) + new Vector3(0.22f, 0.22f, 0);
                }
            }
            for (int i = markers; i < _markerPool.Count; i++) _markerPool[i].gameObject.SetActive(false);
            Sweep(_buildings, b => b.Town != null && _world.Towns.Contains(b.Town) && b.Town.Buildings.Contains(b));
        }

        /// <summary>Owner art for a building, where it exists so far (the Hut).</summary>
        static Sprite ArtFor(BuildingDef def) => def.Id == "hut" ? TerrainArt.Hut : null;

        static void Sweep<T>(Dictionary<T, Token> map, System.Func<T, bool> alive)
        {
            List<T> dead = null;
            foreach (var kv in map)
                if (!alive(kv.Key)) (dead ?? (dead = new List<T>())).Add(kv.Key);
            if (dead == null) return;
            foreach (var k in dead)
            {
                Destroy(map[k].Root);
                map.Remove(k);
            }
        }

        void DrawTraders(float alpha)
        {
            int used = 0;
            _cargoUsed = 0;
            double now = _world.Tick + alpha;
            foreach (var town in _world.Towns)
                foreach (var t in town.Traders)
                    DrawTrader(t, now, ref used, Palette.Trader);
            if (_world.Castle != null)
                foreach (var t in _world.Castle.Traders)
                    DrawTrader(t, now, ref used, Palette.Castle);
            for (int i = used; i < _traderPool.Count; i++) _traderPool[i].gameObject.SetActive(false);
            for (int i = _cargoUsed; i < _cargoLabels.Count; i++) _cargoLabels[i].Root.SetActive(false);
        }

        void DrawTrader(Trader t, double now, ref int used, Color color)
        {
            if (t.State == TraderState.Idle || t.Path.Length == 0) return;
            Vector3 pos;
            switch (t.State)
            {
                case TraderState.Outbound:
                    pos = AlongPath(t.Path, 1 - Clamp01((t.PhaseEndTick - now) / t.LegTicks), false);
                    break;
                case TraderState.Loading:
                    pos = HexToWorld(t.Path[t.Path.Length - 1]);
                    break;
                case TraderState.Inbound:
                    pos = AlongPath(t.Path, 1 - Clamp01((t.PhaseEndTick - now) / t.LegTicks), true);
                    break;
                default:
                    pos = HexToWorld(t.Path[0]);
                    break;
            }
            var sr = Pooled(_traderPool, used++, "Trader", SpriteFactory.Square, color, OrderTrader, 0.26f);
            sr.transform.position = pos + new Vector3(0, 0.12f, 0);
            bool loaded = t.State == TraderState.Inbound || t.State == TraderState.Unloading || t.CarryGood >= 0;
            sr.color = loaded ? color : Color.Lerp(color, Color.white, 0.5f);

            // Cargo label: heading out = gold carried and, greyed, what it wants; heading home = what it bought.
            if (_cam != null && _cam.orthographicSize > 10f) return;
            string text = CargoText(t);
            if (text.Length == 0) return;
            while (_cargoLabels.Count <= _cargoUsed) _cargoLabels.Add(NewCargoLabel());
            var label = _cargoLabels[_cargoUsed++];
            label.Root.SetActive(true);
            label.Root.transform.position = pos + new Vector3(0, 0.42f, 0);
            if (label.Text.text != text) label.Text.text = text;
            var size = label.Mesh.bounds.size;
            label.Back.transform.localScale = new Vector3(size.x + 0.08f, size.y + 0.04f, 1f);
        }

        string CargoText(Trader t)
        {
            if (t.Good < 0 && t.CarryGood < 0) return "";
            var goods = _world.Content.Goods;
            if (t.State == TraderState.Outbound)
            {
                string s = $"{t.Gold:0}g";
                if (t.Good >= 0) s += $" · <color=#9a9a9a>{t.Amount:0} {goods[t.Good].Name}</color>";
                if (t.CarryGood >= 0) s += $"  +{t.CarryAmount:0} {goods[t.CarryGood].Name}";
                return s;
            }
            string bought = t.Good >= 0 ? $"{t.Amount:0} {goods[t.Good].Name}" : "";
            if (t.Gold >= 1) bought += (bought.Length > 0 ? " · " : "") + $"{t.Gold:0}g";
            return bought;
        }

        CargoLabel NewCargoLabel()
        {
            var root = new GameObject("Cargo");
            root.transform.SetParent(_dynamicRoot, false);
            var back = new GameObject("Back").AddComponent<SpriteRenderer>();
            back.transform.SetParent(root.transform, false);
            back.sprite = OverlayArt.Pixel;
            back.color = new Color(0.07f, 0.055f, 0.04f, 0.72f);
            back.sortingOrder = OrderTrader + 1;
            var text = NewText(root.transform, "Text", 0.035f, OrderTrader + 2);
            text.color = Palette.Paper;
            return new CargoLabel { Root = root, Text = text, Mesh = text.GetComponent<MeshRenderer>(), Back = back };
        }

        TextMesh NewText(Transform parent, string name, float characterSize, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tm = go.AddComponent<TextMesh>();
            tm.font = _font;
            tm.fontSize = 64;
            tm.characterSize = characterSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.richText = true;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _font.material;
            mr.sortingOrder = order;
            return tm;
        }

        void DrawPorters(float alpha)
        {
            int used = 0;
            double now = _world.Tick + alpha;
            foreach (var town in _world.Towns)
            foreach (var p in town.Porters)
            {
                if (p.Job == PorterJob.Idle || p.Target == null) continue;
                double total = System.Math.Max(1, p.FreeTick - p.StartTick);
                double f = Clamp01((now - p.StartTick) / total);
                double outward = f < 0.5 ? f * 2 : (1 - f) * 2;
                var pos = Vector3.Lerp(HexToWorld(town.Center), HexToWorld(p.Target.Hex), (float)outward);
                var sr = Pooled(_porterPool, used++, "Porter", SpriteFactory.Circle, Palette.Porter, OrderPorter, 0.14f);
                sr.transform.position = pos + new Vector3(0.12f, -0.1f, 0);
            }
            for (int i = used; i < _porterPool.Count; i++) _porterPool[i].gameObject.SetActive(false);
        }

        void DrawScouts()
        {
            int used = 0;
            foreach (var s in _world.Scouts)
            {
                if (s.State == ScoutState.Idle || s.State == ScoutState.Refilling) continue;
                var sr = Pooled(_scoutPool, used++, "Scout", SpriteFactory.Circle, Palette.Scout, OrderScout, 0.24f);
                sr.transform.position = HexToWorld(s.Position) + new Vector3(-0.1f, 0.1f, 0);
            }
            for (int i = used; i < _scoutPool.Count; i++) _scoutPool[i].gameObject.SetActive(false);
        }

        Vector3 AlongPath(Hex[] path, double f, bool reverse)
        {
            if (path.Length == 1) return HexToWorld(path[0]);
            if (reverse) f = 1 - f;
            double x = f * (path.Length - 1);
            int i = Mathf.Clamp((int)x, 0, path.Length - 2);
            return Vector3.Lerp(HexToWorld(path[i]), HexToWorld(path[i + 1]), (float)(x - i));
        }

        static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        // ------------------------------------------------------------------ helpers

        SpriteRenderer Pooled(List<SpriteRenderer> pool, int index, string name, Sprite sprite, Color color, int order, float scale)
        {
            while (pool.Count <= index)
            {
                var sr = NewSprite(name, sprite, color, order);
                sr.transform.localScale = Vector3.one * scale;
                pool.Add(sr);
            }
            var s = pool[index];
            s.gameObject.SetActive(true);
            return s;
        }

        SpriteRenderer NewSprite(string name, Sprite sprite, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_dynamicRoot, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        Token NewToken(string name, Sprite sprite, Color color, float size, string letter)
        {
            var tok = new Token();
            tok.Root = new GameObject(name);
            tok.Root.transform.SetParent(_dynamicRoot, false);

            tok.Body = tok.Root.AddComponent<SpriteRenderer>();
            tok.Body.sprite = sprite;
            tok.Body.color = color;
            tok.Body.sortingOrder = OrderBuilding;
            tok.Root.transform.localScale = Vector3.one * size;

            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(tok.Root.transform, false);
            tok.Label = labelGo.AddComponent<TextMesh>();
            tok.Label.text = letter;
            tok.Label.font = _font;
            tok.Label.fontSize = 64;
            tok.Label.characterSize = 0.06f / size * 0.5f;
            tok.Label.anchor = TextAnchor.MiddleCenter;
            tok.Label.alignment = TextAlignment.Center;
            tok.Label.color = Palette.Ink;
            var mr = labelGo.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _font.material;
            mr.sortingOrder = OrderLabel;

            var barGo = new GameObject("Progress");
            barGo.transform.SetParent(tok.Root.transform, false);
            tok.Bar = barGo.AddComponent<SpriteRenderer>();
            tok.Bar.sprite = SpriteFactory.Square;
            tok.Bar.color = Palette.Accent;
            tok.Bar.sortingOrder = OrderLabel;
            return tok;
        }

        static void SetBar(Token tok, double progress)
        {
            bool show = progress < 0.999;
            tok.Bar.gameObject.SetActive(show);
            if (!show) return;
            float p = Mathf.Clamp01((float)progress);
            tok.Bar.transform.localScale = new Vector3(0.9f * p, 0.12f, 1f);
            tok.Bar.transform.localPosition = new Vector3(-0.45f * (1 - p), -0.62f, 0);
        }
    }
}
