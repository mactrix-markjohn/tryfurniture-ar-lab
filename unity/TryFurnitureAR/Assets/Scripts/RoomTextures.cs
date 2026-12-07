using System;
using System.Collections.Generic;
using UnityEngine;

namespace TryFurniture
{
    public enum FloorStyle { Oak, Walnut, Marble, Ash, GreyTile, Concrete, Carpet }
    public enum WallFinish { Paint, Plaster, Brick, Slats, Wallpaper }

    // Finishes for the 3D room model and the procedural, tileable textures behind them,
    // generated once on the device. Wall textures are light and neutral so the chosen colour tints them.
    public static class RoomTextures
    {
        public static readonly FloorStyle[] Floors =
            { FloorStyle.Oak, FloorStyle.Ash, FloorStyle.Walnut, FloorStyle.Marble, FloorStyle.GreyTile, FloorStyle.Concrete, FloorStyle.Carpet };

        public static readonly WallFinish[] WallFinishes =
            { WallFinish.Paint, WallFinish.Plaster, WallFinish.Brick, WallFinish.Slats, WallFinish.Wallpaper };

        // Curated paint colours: (name, hex).
        public static readonly (string name, string hex)[] Paints =
        {
            ("Warm white", "#F2EFE8"), ("Linen", "#E8DFD0"), ("Greige", "#CFC6B8"), ("Butter", "#EFDDA0"),
            ("Blush", "#E3C4BC"), ("Terracotta", "#C2734F"), ("Sage", "#B7C2A8"), ("Eucalyptus", "#8FA595"),
            ("Olive", "#7D7F55"), ("Dusty blue", "#A9BCCB"), ("Navy", "#2F3E55"), ("Charcoal", "#45474A"),
            ("Natural oak", "#B98A5E"), ("Walnut", "#6B4A33")
        };

        public const string DefaultWallColour = "#F2EFE8";

        private static readonly Dictionary<FloorStyle, Texture2D> floors = new();
        private static readonly Dictionary<WallFinish, Texture2D> walls = new();
        private static Texture2D ground;

        // ---------- Choosing finishes ----------

        public static FloorStyle ResolveFloor(RoomShell shell, FloorStyle main)
        {
            if (Enum.TryParse<FloorStyle>(shell.finish?.floor, out var chosen)) return chosen;
            var name = (shell.name ?? "").ToLowerInvariant();
            foreach (var wet in new[] { "kitchen", "bath", "toilet", "wc", "shower", "laundry", "utility" })
                if (name.Contains(wet)) return FloorStyle.Marble;
            return main;
        }

        // A wall's own choice wins over its room's.
        public static WallFinish ResolveWalls(RoomShell shell, RoomWall wall = null) =>
            Enum.TryParse<WallFinish>(wall?.finish?.walls, out var own) ? own
            : Enum.TryParse<WallFinish>(shell?.finish?.walls, out var room) ? room : WallFinish.Paint;

        public static Color ResolveWallColour(RoomShell shell, RoomWall wall = null)
        {
            var hex = !string.IsNullOrEmpty(wall?.finish?.wallColour) ? wall.finish.wallColour
                : !string.IsNullOrEmpty(shell?.finish?.wallColour) ? shell.finish.wallColour : DefaultWallColour;
            return Hex(hex);
        }

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var colour) ? colour : Color.white;

        public static string Label(FloorStyle style) => style switch
        {
            FloorStyle.Walnut => "Walnut",
            FloorStyle.Marble => "Marble",
            FloorStyle.Ash => "Light ash",
            FloorStyle.GreyTile => "Grey tile",
            FloorStyle.Concrete => "Concrete",
            FloorStyle.Carpet => "Carpet",
            _ => "Oak"
        };

        public static string Label(WallFinish finish) => finish switch
        {
            WallFinish.Plaster => "Limewash",
            WallFinish.Brick => "Brick",
            WallFinish.Slats => "Wood slats",
            WallFinish.Wallpaper => "Wallpaper",
            _ => "Paint"
        };

        // Metres covered by one repeat of each texture.
        public static float TileSize(FloorStyle style) => style switch
        {
            FloorStyle.Marble or FloorStyle.GreyTile => 1.2f,
            FloorStyle.Carpet => 1f,
            _ => 2f
        };

        public static float TileSize(WallFinish finish) => finish switch
        {
            WallFinish.Brick or WallFinish.Slats => 1f,
            WallFinish.Wallpaper => 0.5f,
            _ => 2f
        };

        public static float Gloss(FloorStyle style) => style switch
        {
            FloorStyle.Marble => 0.6f,
            FloorStyle.GreyTile => 0.45f,
            FloorStyle.Concrete => 0.3f,
            FloorStyle.Carpet => 0f,
            _ => 0.25f
        };

        public static float Roughness(FloorStyle style) => style switch
        {
            FloorStyle.Marble => 0.2f,
            FloorStyle.GreyTile => 0.3f,
            FloorStyle.Concrete => 0.5f,
            FloorStyle.Carpet => 1f,
            _ => 0.55f
        };

        // ---------- Textures ----------

        public static Texture2D Floor(FloorStyle style)
        {
            if (floors.TryGetValue(style, out var cached) && cached) return cached;
            var texture = style switch
            {
                FloorStyle.Walnut => Planks(new Color(0.45f, 0.32f, 0.23f), "Walnut floor"),
                FloorStyle.Ash => Planks(new Color(0.87f, 0.79f, 0.68f), "Ash floor"),
                FloorStyle.Marble => Tiles(new Color(0.94f, 0.93f, 0.91f), new Color(0.76f, 0.75f, 0.73f), veins: true, "Marble floor"),
                FloorStyle.GreyTile => Tiles(new Color(0.6f, 0.6f, 0.58f), new Color(0.48f, 0.48f, 0.46f), veins: false, "Grey tile floor"),
                FloorStyle.Concrete => Concrete(),
                FloorStyle.Carpet => Carpet(),
                _ => Planks(new Color(0.78f, 0.64f, 0.5f), "Oak floor")
            };
            floors[style] = texture;
            return texture;
        }

        // Null for plain paint.
        public static Texture2D Wall(WallFinish finish)
        {
            if (finish == WallFinish.Paint) return null;
            if (walls.TryGetValue(finish, out var cached) && cached) return cached;
            var texture = finish switch
            {
                WallFinish.Plaster => Plaster(),
                WallFinish.Brick => Brick(),
                WallFinish.Slats => Slats(),
                _ => Wallpaper()
            };
            walls[finish] = texture;
            return texture;
        }

        private static Texture2D Planks(Color basis, string name)
        {
            const int size = 1024;
            const float metres = 2f, plankWidth = metres / 11, plankLength = metres / 2;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                var my = (y + 0.5f) / size * metres;
                var row = Mathf.FloorToInt(my / plankWidth);
                var across = my - row * plankWidth;
                var offset = Hash(row, 7) * plankLength;
                for (var x = 0; x < size; x++)
                {
                    var mx = (x + 0.5f) / size * metres;
                    var along = mx - offset;
                    var index = Mathf.FloorToInt(along / plankLength);
                    var plank = ((index % 2) + 2) % 2;
                    var tone = 0.92f + 0.14f * Hash(row, plank + 11);
                    var phase = Hash(row, plank + 23) * 6.283f;
                    var t = mx / metres * 6.2832f;
                    var grain = 0.5f + 0.25f * Mathf.Sin(t * 7 + phase + across * 40) + 0.15f * Mathf.Sin(t * 19 + phase * 2 + across * 90)
                        + 0.1f * Mathf.Sin(t * 41 + across * 160 + phase * 3);
                    var shade = tone * (0.9f + 0.12f * grain) * (0.97f + 0.06f * Hash(x, y));
                    var seamAcross = Mathf.Min(across, plankWidth - across) * size / metres;
                    var seamAlong = Mathf.Abs(Mathf.Repeat(along + plankLength / 2, plankLength) - plankLength / 2) * size / metres;
                    var seam = Mathf.Min(seamAcross, seamAlong);
                    if (seam < 1.4f) shade *= Mathf.Lerp(0.6f, 1, seam / 1.4f);
                    pixels[y * size + x] = Opaque(basis * shade);
                }
            }
            return Make(pixels, size, TextureWrapMode.Repeat, name);
        }

        private static Texture2D Tiles(Color basis, Color grout, bool veins, string name)
        {
            const int size = 512;
            const float metres = 1.2f, tile = 0.6f;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                var my = (y + 0.5f) / size * metres;
                for (var x = 0; x < size; x++)
                {
                    var mx = (x + 0.5f) / size * metres;
                    int tx = Mathf.FloorToInt(mx / tile), ty = Mathf.FloorToInt(my / tile);
                    var u = mx / metres * 6.2832f;
                    var v = my / metres * 6.2832f;
                    var shade = 0.96f + 0.04f * Hash(tx, ty + 5);
                    if (veins)
                    {
                        var warp = 0.6f * Mathf.Sin(u * 2 + v * 3 + tx * 1.7f) + 0.4f * Mathf.Sin(u * 5 - v * 2 + ty * 2.3f);
                        var vein = Mathf.Abs(Mathf.Sin(u * 3 + v * 2 + warp * 2.2f + Hash(tx, ty) * 6));
                        var fine = Mathf.Abs(Mathf.Sin(u * 11 - v * 7 + warp * 3));
                        shade -= 0.16f * Mathf.Pow(1 - vein, 14) + 0.06f * Mathf.Pow(1 - fine, 20);
                    }
                    else shade *= 0.97f + 0.03f * Mathf.Sin(u * 4 + v * 3 + tx) * Mathf.Sin(u * 7 - v * 5 + ty);
                    shade *= 0.985f + 0.03f * Hash(x, y);
                    var gx = Mathf.Min(mx - tx * tile, (tx + 1) * tile - mx) * size / metres;
                    var gy = Mathf.Min(my - ty * tile, (ty + 1) * tile - my) * size / metres;
                    var c = basis * shade;
                    var edge = Mathf.Min(gx, gy);
                    if (edge < 1.3f) c = Color.Lerp(grout, c, edge / 1.3f);
                    pixels[y * size + x] = Opaque(c);
                }
            }
            return Make(pixels, size, TextureWrapMode.Repeat, name);
        }

        private static Texture2D Concrete()
        {
            const int size = 512;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 6.2832f, v = (y + 0.5f) / size * 6.2832f;
                    var cloud = 0.5f * Mathf.Sin(u * 2 + Mathf.Sin(v * 3) * 1.5f) * Mathf.Sin(v * 2 + Mathf.Sin(u * 3)) + 0.25f * Mathf.Sin(u * 7 + v * 5) * Mathf.Sin(v * 6 - u * 4);
                    var speck = Hash(x, y) > 0.985f ? 0.85f : 1f;
                    var shade = (0.9f + 0.06f * cloud) * (0.97f + 0.05f * Hash(x / 3, y / 3)) * speck;
                    pixels[y * size + x] = Opaque(new Color(0.72f, 0.71f, 0.69f) * shade);
                }
            return Make(pixels, size, TextureWrapMode.Repeat, "Concrete floor");
        }

        private static Texture2D Carpet()
        {
            const int size = 256;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 6.2832f, v = (y + 0.5f) / size * 6.2832f;
                    var pile = 0.9f + 0.1f * Hash(x, y) + 0.03f * Mathf.Sin(u * 3 + v * 2) * Mathf.Sin(v * 4 - u);
                    pixels[y * size + x] = Opaque(new Color(0.8f, 0.74f, 0.66f) * pile);
                }
            return Make(pixels, size, TextureWrapMode.Repeat, "Carpet floor");
        }

        private static Texture2D Plaster()
        {
            const int size = 512;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 6.2832f, v = (y + 0.5f) / size * 6.2832f;
                    var mottle = 0.45f * Mathf.Sin(u * 2 + Mathf.Sin(v * 3 + u) * 2) * Mathf.Sin(v * 2 + Mathf.Sin(u * 2) * 2)
                        + 0.3f * Mathf.Sin(u * 5 + v * 3 + Mathf.Sin(v * 7)) * Mathf.Sin(v * 6 - u * 2) + 0.25f * Mathf.Sin(u * 13 - v * 11);
                    var shade = 0.93f + 0.06f * mottle + 0.015f * Hash(x, y);
                    pixels[y * size + x] = Opaque(Color.white * shade);
                }
            return Make(pixels, size, TextureWrapMode.Repeat, "Limewash wall");
        }

        // One metre square: 12 courses, 4 bricks per course, stretcher bond.
        private static Texture2D Brick()
        {
            const int size = 512;
            const float course = 1f / 12, length = 0.25f, joint = 0.01f;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                var my = (y + 0.5f) / size;
                var row = Mathf.FloorToInt(my / course);
                var inCourse = my - row * course;
                var offset = row % 2 == 0 ? 0 : length / 2;
                for (var x = 0; x < size; x++)
                {
                    var mx = (x + 0.5f) / size + offset;
                    var brick = Mathf.FloorToInt(mx / length);
                    var inBrick = mx - brick * length;
                    var mortar = inCourse < joint || inBrick < joint;
                    var tone = 0.84f + 0.16f * Hash(row, ((brick % 4) + 4) % 4 + 31);
                    var shade = mortar ? 0.72f + 0.04f * Hash(x, y) : tone * (0.95f + 0.07f * Hash(x, y));
                    pixels[y * size + x] = Opaque(Color.white * shade);
                }
            }
            return Make(pixels, size, TextureWrapMode.Repeat, "Brick wall");
        }

        // One metre square of vertical slats with shadowed gaps.
        private static Texture2D Slats()
        {
            const int size = 512;
            const float slat = 0.1f, gap = 0.014f;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var mx = (x + 0.5f) / size;
                    var index = Mathf.FloorToInt(mx / slat);
                    var inSlat = mx - index * slat;
                    var v = (y + 0.5f) / size * 6.2832f;
                    var grain = 0.5f + 0.3f * Mathf.Sin(v * 9 + index * 2.1f + inSlat * 80) + 0.2f * Mathf.Sin(v * 23 + index * 4.7f);
                    var shade = (0.88f + 0.08f * Hash(index, 3)) * (0.93f + 0.07f * grain);
                    if (inSlat < gap) shade *= 0.45f;
                    else if (inSlat < gap + 0.004f) shade *= 0.8f;
                    pixels[y * size + x] = Opaque(Color.white * shade);
                }
            return Make(pixels, size, TextureWrapMode.Repeat, "Wood slat wall");
        }

        // Half a metre square of a subtle diamond trellis.
        private static Texture2D Wallpaper()
        {
            const int size = 256;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 4, v = (y + 0.5f) / size * 4;
                    var a = Mathf.Abs(Mathf.Repeat(u + v, 1) - 0.5f);
                    var b = Mathf.Abs(Mathf.Repeat(u - v, 1) - 0.5f);
                    var line = Mathf.Min(a, b);
                    var dotDistance = Mathf.Min(Vector2.Distance(new Vector2(Mathf.Repeat(u, 1), Mathf.Repeat(v, 1)), new Vector2(0.5f, 0.5f)), 1);
                    var shade = 0.95f;
                    if (line < 0.02f) shade = 0.83f;
                    if (dotDistance < 0.06f) shade = 0.86f;
                    pixels[y * size + x] = Opaque(Color.white * (shade + 0.01f * Hash(x, y)));
                }
            return Make(pixels, size, TextureWrapMode.Repeat, "Wallpaper");
        }

        // Soft round shadow under the whole home.
        public static Texture2D Ground()
        {
            if (ground) return ground;
            const int size = 128;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var dx = (x + 0.5f) / size * 2 - 1;
                    var dy = (y + 0.5f) / size * 2 - 1;
                    var r = Mathf.Sqrt(dx * dx + dy * dy);
                    var a = Mathf.Pow(1 - Mathf.SmoothStep(0.15f, 1, r), 2) * 0.45f;
                    pixels[y * size + x] = new Color(0, 0, 0, a);
                }
            ground = Make(pixels, size, TextureWrapMode.Clamp, "Ground shadow");
            return ground;
        }

        // Darkens the floor near walls, like light settling into corners (ambient occlusion).
        // Mapped with the floor's second UV set over the room's bounding square.
        public static Texture2D FloorShading(List<Vector2> outline, Vector2 min, float size)
        {
            const int resolution = 160;
            var pixels = new Color32[resolution * resolution];
            var n = outline.Count;
            for (var y = 0; y < resolution; y++)
                for (var x = 0; x < resolution; x++)
                {
                    var p = min + new Vector2((x + 0.5f) / resolution, (y + 0.5f) / resolution) * size;
                    var nearest = float.MaxValue;
                    for (var i = 0; i < n; i++)
                    {
                        Vector2 a = outline[i], b = outline[(i + 1) % n], ab = b - a;
                        var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f));
                        nearest = Mathf.Min(nearest, (a + ab * t - p).sqrMagnitude);
                    }
                    var d = Mathf.Sqrt(nearest);
                    var shade = Mathf.Lerp(0.58f, 1, Mathf.SmoothStep(0, 1, Mathf.Clamp01(d / 0.55f)));
                    var c = (byte)(shade * 255);
                    pixels[y * resolution + x] = new Color32(c, c, c, 255);
                }
            return Make(pixels, resolution, TextureWrapMode.Clamp, "Floor shading", linear: true);
        }

        private static Color32 Opaque(Color c) => new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1);

        private static Texture2D Make(Color32[] pixels, int size, TextureWrapMode wrap, string name, bool linear = false)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, linear)
            {
                name = name, wrapMode = wrap, filterMode = FilterMode.Trilinear, anisoLevel = 8
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            return texture;
        }

        private static float Hash(int a, int b)
        {
            unchecked
            {
                var h = (uint)(a * 374761393 + b * 668265263);
                h = (h ^ (h >> 13)) * 1274126177;
                return (h ^ (h >> 16)) / (float)uint.MaxValue;
            }
        }
    }
}
