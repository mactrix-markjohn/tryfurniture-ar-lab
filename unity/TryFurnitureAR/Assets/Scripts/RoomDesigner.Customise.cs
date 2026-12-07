using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace TryFurniture
{
    // Customise mode in the 3D viewer: tap a wall or the floor, then choose a finish and colour.
    // Changes apply to one wall, all walls of a room, or every room, and show immediately.
    public sealed partial class RoomDesigner
    {
        private enum Scope { Wall, Room, Home }

        private readonly List<(RoomModel.Part part, Material look, Collider collider)> viewerLooks = new();
        private bool customising, customFloor, tapMoved;
        private RoomShell customRoom;
        private RoomWall customWall;
        private Scope customScope = Scope.Room;
        private readonly HashSet<Material> selectedLooks = new();
        private Vector2 tapStart;
        private float tapTime, pulseStart = -10;

        // The selection glows briefly, then fades so colours are judged without the tint.
        private void Pulse() => pulseStart = Time.unscaledTime;

        private void UpdatePulse()
        {
            var glow = customising ? Mathf.Clamp01(1 - (Time.unscaledTime - pulseStart) / 1.1f) : 0;
            glow = Mathf.Sin(glow * Mathf.PI * 0.5f);
            foreach (var (_, look, _) in viewerLooks)
                if (look) look.SetFloat("_Highlight", selectedLooks.Contains(look) ? glow : 0);
        }

        private void StartCustomise()
        {
            customising = true;
            customRoom ??= viewerPlan.rooms[0];
            if (!viewerPlan.rooms.Contains(customRoom)) customRoom = viewerPlan.rooms[0];
            customWall = null;
            customFloor = false;
            customScope = Scope.Room;
            ApplyLooks();
            Pulse();
            ShowCustomise();
        }

        private void FinishCustomise()
        {
            customising = false;
            SaveHomeFile(viewerPlan);
            SaveRoomModel(viewerPlan);
            ApplyLooks();
            ShowViewer(viewerPlan);
        }

        private void OnViewerTap(Vector2 screen)
        {
            if (!customising || !viewerCamera) return;
            Physics.SyncTransforms();
            if (!Physics.Raycast(viewerCamera.ScreenPointToRay(screen), out var hit, 500, 1 << ViewerLayer)) return;
            foreach (var (part, _, collider) in viewerLooks)
            {
                if (collider != hit.collider) continue;
                customRoom = part.shell;
                customFloor = part.floor;
                customWall = part.floor ? null : part.wall;
                customScope = part.floor ? Scope.Room : Scope.Wall;
                ApplyLooks();
                Pulse();
                ShowCustomise();
                return;
            }
        }

        // ---------- Screen ----------

        private void ShowCustomise()
        {
            var many = viewerPlan.rooms.Length > 1;
            var wallIndex = customWall != null ? Array.IndexOf(customRoom.walls, customWall) : -1;
            var target = customFloor
                ? (customScope == Scope.Home ? "Floors in every room" : $"{customRoom.name} · floor")
                : customScope switch
                {
                    Scope.Wall when wallIndex >= 0 => $"{customRoom.name} · wall {wallIndex + 1} ({WallLength(customRoom, wallIndex):0.00} m)",
                    Scope.Home => "Walls in every room",
                    _ => $"{customRoom.name} · all walls"
                };
            ViewerChrome("Customise", $"{target}\nTap a wall or the floor to choose it. Drag to turn.");

            var tabs = Row();
            tabs.Add(Chip("Walls", !customFloor, () => { customFloor = false; customScope = customWall != null ? Scope.Wall : Scope.Room; Refresh(); }));
            tabs.Add(Chip("Floor", customFloor, () => { customFloor = true; customScope = Scope.Room; Refresh(); }));
            tabs.Add(Button("Done", FinishCustomise, true));

            var scopes = Row();
            if (!customFloor && customWall != null)
                scopes.Add(Chip($"Wall {wallIndex + 1}", customScope == Scope.Wall, () => { customScope = Scope.Wall; Refresh(); }));
            scopes.Add(Chip(customFloor ? $"{customRoom.name} floor" : $"All walls in {customRoom.name}", customScope == Scope.Room, () => { customScope = Scope.Room; Refresh(); }));
            if (many) scopes.Add(Chip("Every room", customScope == Scope.Home, () => { customScope = Scope.Home; Refresh(); }));

            if (customFloor)
            {
                var current = RoomTextures.ResolveFloor(customRoom, MainFloor(viewerPlan));
                var floors = Row();
                foreach (var style in RoomTextures.Floors)
                {
                    var chosen = style;
                    floors.Add(Tile(RoomTextures.Label(style), RoomTextures.Floor(style), Color.white, style == current, () => SetFloor(chosen)));
                }
                return;
            }

            var finish = RoomTextures.ResolveWalls(customRoom, customScope == Scope.Wall ? customWall : null);
            var colour = RoomTextures.ResolveWallColour(customRoom, customScope == Scope.Wall ? customWall : null);
            var finishes = Row();
            foreach (var option in RoomTextures.WallFinishes)
            {
                var chosen = option;
                finishes.Add(Tile(RoomTextures.Label(option), RoomTextures.Wall(option), colour, option == finish, () => SetWalls(chosen.ToString(), null)));
            }
            var swatches = Row();
            foreach (var (name, hex) in RoomTextures.Paints)
            {
                var chosen = hex;
                var swatch = new Button(() => SetWalls(null, chosen)) { tooltip = name, text = "" };
                swatch.AddToClassList("swatch");
                swatch.style.backgroundColor = RoomTextures.Hex(hex);
                swatch.EnableInClassList("selected", ColorUtility.ToHtmlStringRGB(colour) == hex.TrimStart('#').ToUpperInvariant());
                swatches.Add(swatch);
            }

            void Refresh() { ApplyLooks(); Pulse(); ShowCustomise(); }
        }

        private void ViewerChrome(string title, string text)
        {
            BuildChrome(title, text);
            viewerOverlay = new VisualElement { pickingMode = PickingMode.Ignore };
            viewerOverlay.AddToClassList("trace-layer");
            viewerLabels.Clear();
            ui.Insert(0, viewerOverlay);
        }

        private static Button Chip(string text, bool selected, Action action)
        {
            var chip = Button(text, action);
            chip.AddToClassList("chip");
            chip.EnableInClassList("selected", selected);
            return chip;
        }

        // A finish preview: its texture (tinted with the current colour) behind a small caption.
        private static Button Tile(string text, Texture2D texture, Color tint, bool selected, Action action)
        {
            var tile = new Button(action) { text = "" };
            tile.AddToClassList("finish-tile");
            tile.EnableInClassList("selected", selected);
            tile.style.backgroundColor = tint;
            if (texture)
            {
                tile.style.backgroundImage = Background.FromTexture2D(texture);
                tile.style.unityBackgroundImageTintColor = tint;
            }
            var caption = new Label(text) { pickingMode = PickingMode.Ignore };
            caption.AddToClassList("tile-caption");
            tile.Add(caption);
            return tile;
        }

        // ---------- Changes ----------

        // Sets a wall finish and/or colour at the current scope. Wider scopes clear the narrower choices they replace.
        private void SetWalls(string finish, string colour)
        {
            IEnumerable<RoomShell> rooms = customScope == Scope.Home ? viewerPlan.rooms : new[] { customRoom };
            if (customScope == Scope.Wall && customWall != null)
            {
                customWall.finish ??= new RoomFinish();
                if (finish != null) customWall.finish.walls = finish;
                if (colour != null) customWall.finish.wallColour = colour;
            }
            else
            {
                foreach (var shell in rooms)
                {
                    shell.finish ??= new RoomFinish();
                    if (finish != null) shell.finish.walls = finish;
                    if (colour != null) shell.finish.wallColour = colour;
                    foreach (var wall in shell.walls)
                    {
                        if (wall.finish == null) continue;
                        if (finish != null) wall.finish.walls = null;
                        if (colour != null) wall.finish.wallColour = null;
                    }
                }
            }
            ApplyLooks();
            ShowCustomise();
        }

        private void SetFloor(FloorStyle style)
        {
            IEnumerable<RoomShell> rooms = customScope == Scope.Home ? viewerPlan.rooms : new[] { customRoom };
            foreach (var shell in rooms)
            {
                shell.finish ??= new RoomFinish();
                shell.finish.floor = style.ToString();
            }
            ApplyLooks();
            ShowCustomise();
        }

        // Pushes every wall's and floor's current finish into its material, and highlights the selection.
        private void ApplyLooks()
        {
            var main = viewerPlan != null ? MainFloor(viewerPlan) : FloorStyle.Oak;
            selectedLooks.Clear();
            foreach (var (part, look, _) in viewerLooks)
            {
                if (!look) continue;
                bool selected;
                if (part.floor)
                {
                    var style = RoomTextures.ResolveFloor(part.shell, main);
                    part.floorStyle = style;
                    var tile = 1 / RoomTextures.TileSize(style);
                    look.SetTexture("_MainTex", RoomTextures.Floor(style));
                    look.SetTextureScale("_MainTex", new Vector2(tile, tile));
                    look.SetFloat("_Gloss", RoomTextures.Gloss(style));
                    selected = customising && customFloor && (customScope == Scope.Home || part.shell == customRoom);
                }
                else
                {
                    var finish = RoomTextures.ResolveWalls(part.shell, part.wall);
                    look.color = RoomTextures.ResolveWallColour(part.shell, part.wall);
                    look.SetTexture("_MainTex", RoomTextures.Wall(finish) ? RoomTextures.Wall(finish) : Texture2D.whiteTexture);
                    var tile = 1 / RoomTextures.TileSize(finish);
                    look.SetTextureScale("_MainTex", new Vector2(tile, tile));
                    selected = customising && !customFloor && (customScope == Scope.Home
                        || customScope == Scope.Room && part.shell == customRoom
                        || customScope == Scope.Wall && part.wall == customWall);
                }
                if (selected) selectedLooks.Add(look);
            }
        }

        private static float WallLength(RoomShell shell, int index)
        {
            var wall = shell.walls[index];
            RoomCorner a = shell.corners.First(c => c.id == wall.from), b = shell.corners.First(c => c.id == wall.to);
            return RoomGeometry.WallLength(new Vector2(a.x, a.z), new Vector2(b.x, b.z), wall.bulge);
        }
    }
}
