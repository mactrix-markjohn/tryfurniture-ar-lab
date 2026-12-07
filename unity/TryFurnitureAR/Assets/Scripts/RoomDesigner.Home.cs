using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace TryFurniture
{
    // Whole-home tracing. Rooms are traced one after another in the same AR session, all relative to
    // the first room's anchor, so they line up. The home is saved after every room as JSON plus a GLB
    // model in Documents/Rooms (visible in the Files app). No account or server is needed.
    public sealed partial class RoomDesigner
    {
        private static string RoomsFolder => Path.Combine(Application.persistentDataPath, "Rooms");
        private static readonly string[] RoomNames = { "Living room", "Bedroom", "Kitchen", "Bathroom", "Hallway", "Dining room" };

        private readonly List<RoomShell> planRooms = new();
        private string planId, planName;
        private Transform planVisual;
        private Material planWallMaterial, planLineMaterial;

        private float PlanArea() => planRooms.Sum(r => r.area);

        // ---------- Screens ----------

        private void ShowHome(string message = null)
        {
            BuildChrome("Room trace", message ?? "Trace every room of a home with the camera, one room after another.");
            if (planRooms.Count > 0)
            {
                var current = Row();
                current.Add(Button("Continue this home", () => ShowPlan(), true));
                current.Add(Button(wallsHidden ? "Show walls" : "Hide walls", () => { wallsHidden = !wallsHidden; ShowHome(message); }));
            }
            var start = Row();
            start.Add(Button("Trace a new home", () =>
            {
                if (planRooms.Count == 0 && traceWalls.Count == 0) { BeginHome(); return; }
                BuildChrome("Start a new home?", $"{planName ?? "This home"} is saved on this phone. Its walls will be cleared from the camera view.");
                var row = Row();
                row.Add(Button("Keep this home", () => ShowHome(), true));
                row.Add(Button("Start new home", BeginHome));
            }, planRooms.Count == 0));
            if (planVisual) planVisual.gameObject.SetActive(!wallsHidden);
            if (traceVisual) traceVisual.gameObject.SetActive(!wallsHidden);
            if (reticleRing) reticleRing.enabled = false;
            if (highlightRing) highlightRing.enabled = false;

            var homes = LoadLocalHomes();
            if (homes.Count == 0) return;
            panel.Add(Label("Saved on this phone · tap to view in 3D", "selection"));
            foreach (var home in homes.Take(5))
            {
                var saved = home;
                var rooms = home.rooms.Length == 1 ? $"{home.rooms[0].walls.Length} walls" : $"{home.rooms.Length} rooms";
                var item = Button($"{home.name} · {rooms} · {home.area:0.0} m²", () => OpenViewer(saved));
                item.AddToClassList("room-item");
                panel.Add(item);
            }
        }

        private void BeginHome()
        {
            ClearTrace();
            if (room) { Destroy(room.gameObject); room = null; }
            planId = Guid.NewGuid().ToString();
            StartTrace();
        }

        // Between rooms: what has been traced so far, and what to do next.
        private void ShowPlan(string message = null)
        {
            tracing = false;
            wallsHidden = false;
            if (planVisual) planVisual.gameObject.SetActive(true);
            if (reticleRing) reticleRing.enabled = false;
            if (highlightRing) highlightRing.enabled = false;
            var names = string.Join(", ", planRooms.Select(r => r.name));
            BuildChrome(planName ?? "New home", message ??
                $"{planRooms.Count} {(planRooms.Count == 1 ? "room" : "rooms")} · {PlanArea():0.0} m²: {names}\n" +
                "Walk through a doorway into the next room, then tap Trace next room.");
            var main = Row();
            main.Add(Button("Trace next room", StartTrace, true));
            main.Add(Button("Finish home", AskHomeName));
            var more = Row();
            more.Add(Button("View in 3D", () => OpenViewer(CurrentPlan())));
            more.Add(Button("Remove last room", () =>
            {
                var last = planRooms[^1].name;
                BuildChrome($"Remove {last}?", "Its walls will be removed from this home. You can trace it again.");
                var row = Row();
                row.Add(Button("Keep it", () => ShowPlan(), true));
                row.Add(Button("Remove", () =>
                {
                    planRooms.RemoveAt(planRooms.Count - 1);
                    RebuildPlanVisual();
                    if (planRooms.Count == 0) { DeletePlanFiles(planId); ClearTrace(); ShowHome($"{last} removed."); return; }
                    SavePlan();
                    ShowPlan($"{last} removed.");
                }));
            }));
        }

        private void AskHomeName()
        {
            BuildChrome("Finish home", $"Name this home. {planRooms.Count} {(planRooms.Count == 1 ? "room" : "rooms")} · {PlanArea():0.0} m².");
            var title = new UnityEngine.UIElements.TextField("Home name") { maxLength = 100, value = planName ?? "" };
            panel.Add(title);
            var row = Row();
            row.Add(Button("Back", () => ShowPlan()));
            row.Add(Button("Save home", () =>
            {
                var name = title.value.Trim();
                if (name.Length == 0) { instruction.text = "Enter a name for this home."; return; }
                planName = name;
                var plan = SavePlan();
                ClearTrace();
                if (room) { Destroy(room.gameObject); room = null; }
                ShowHome($"{plan.name} saved: {plan.rooms.Length} {(plan.rooms.Length == 1 ? "room" : "rooms")}, {plan.area:0.0} m². Tap it below to view in 3D.");
            }, true));
        }

        // Room name with one-tap suggestions; names are made unique within the home.
        private void AskTraceName()
        {
            if (!ValidateOutline(out var problem)) { instruction.text = problem; return; }
            TraceChrome("Name this room", "Pick a name or type your own.");
            var title = new UnityEngine.UIElements.TextField("Room name") { maxLength = 100, value = "" };
            panel.Add(title);
            var suggestions = Row();
            foreach (var suggestion in RoomNames)
            {
                var name = suggestion;
                suggestions.Add(Button(name, () => title.value = name));
            }
            var row = Row();
            row.Add(Button("Back", () => ShowReview(null)));
            row.Add(Button("Save room", () => Run(() =>
            {
                var name = title.value.Trim();
                if (name.Length == 0) throw new InvalidOperationException("Pick or enter a name for this room.");
                return FinishRoom(UniqueRoomName(name));
            }), true));
        }

        private string UniqueRoomName(string name)
        {
            if (planRooms.All(r => r.name != name)) return name;
            for (var i = 2; ; i++)
                if (planRooms.All(r => r.name != $"{name} {i}")) return $"{name} {i}";
        }

        private Task FinishRoom(string name)
        {
            var shell = BuildShell(name);
            planRooms.Add(shell);
            planId ??= Guid.NewGuid().ToString();
            SavePlan();
            Debug.Log("TryFurniture traced room: " + JsonUtility.ToJson(shell));
            var height = traceHeight;
            ResetRoomState();
            traceHeight = height; // the next room most likely has the same ceiling
            RebuildPlanVisual();
            ShowPlan($"{name} saved: {shell.area:0.0} m². Home so far: {planRooms.Count} {(planRooms.Count == 1 ? "room" : "rooms")}, {PlanArea():0.0} m².\n" +
                "Walk through a doorway into the next room and tap Trace next room, or Finish home.");
            return Task.CompletedTask;
        }

        // ---------- Finished rooms on the camera view ----------

        private void RebuildPlanVisual()
        {
            if (planVisual) Destroy(planVisual.gameObject);
            planVisual = null;
            if (!room || planRooms.Count == 0) return;
            EnsureTraceMaterials();
            if (!planWallMaterial)
            {
                planWallMaterial = new Material(traceWallMaterial);
                planWallMaterial.SetColor("_Color", new Color(1, 1, 1, 0.07f));
                planLineMaterial = new Material(traceLineMaterial);
                planLineMaterial.SetColor("_Color", new Color(1, 1, 1, 0.55f));
            }
            planVisual = new GameObject("Traced home").transform;
            planVisual.SetParent(room, false);
            var builder = new RoomShellMesh();
            foreach (var shell in planRooms)
            {
                var corners = shell.corners.Select(c => new Vector2(c.x, c.z)).ToList();
                var bulges = shell.walls.Select(w => w.bulge).ToList();
                var holes = new List<WallHole>();
                foreach (var opening in shell.openings)
                {
                    var w = Array.FindIndex(shell.walls, x => x.id == opening.wall);
                    if (w < 0) continue;
                    holes.Add(new WallHole { wall = w, u0 = opening.offset - opening.width / 2, u1 = opening.offset + opening.width / 2, v0 = opening.sill, v1 = opening.sill + opening.height });
                }
                var walls = new Mesh { name = shell.name + " walls" };
                var floor = new Mesh { name = shell.name + " floor" };
                builder.Build(walls, floor, corners, bulges, true, shell.height, holes);
                PlanMesh(shell.name + " walls", walls, planWallMaterial);
                PlanMesh(shell.name + " floor", floor, traceFloorMaterial);
                foreach (var points in builder.Lines)
                {
                    var line = NewLine(planVisual, planLineMaterial, 0.004f);
                    line.positionCount = points.Count;
                    line.SetPositions(points.ToArray());
                }
            }
        }

        private void PlanMesh(string name, Mesh mesh, Material material)
        {
            var item = new GameObject(name);
            item.transform.SetParent(planVisual, false);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = item.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static Vector2 Centre(RoomShell shell)
        {
            var sum = Vector2.zero;
            foreach (var corner in shell.corners) sum += new Vector2(corner.x, corner.z);
            return sum / Mathf.Max(1, shell.corners.Length);
        }

        // ---------- Files ----------

        private string planFloor;

        private HomePlan CurrentPlan() => new()
        {
            id = planId ?? Guid.NewGuid().ToString(),
            floor = planFloor,
            name = planName ?? "Home " + DateTime.Now.ToString("d MMM HH:mm"),
            area = Mathf.Round(PlanArea() * 1000) / 1000,
            rooms = planRooms.ToArray(),
            capture = new RoomCapture
            {
                method = "trace", device = SystemInfo.deviceModel,
                platform = Application.isEditor ? "editor" : Application.platform == RuntimePlatform.Android ? "android" : "ios"
            }
        };

        private HomePlan SavePlan()
        {
            var plan = CurrentPlan();
            SaveHomeFile(plan);
            SaveRoomModel(plan);
            return plan;
        }

        private static void SaveHomeFile(HomePlan plan)
        {
            Directory.CreateDirectory(RoomsFolder);
            File.WriteAllText(Path.Combine(RoomsFolder, plan.id + ".json"), JsonUtility.ToJson(plan, true));
        }

        private static void DeletePlanFiles(string id)
        {
            if (id == null || !Directory.Exists(RoomsFolder)) return;
            File.Delete(Path.Combine(RoomsFolder, id + ".json"));
            foreach (var model in Directory.GetFiles(RoomsFolder, $"* {Suffix(id)}.glb")) File.Delete(model);
        }

        private static string Suffix(string id) => id.Length >= 6 ? id.Substring(0, 6) : id;

        private static FloorStyle MainFloor(HomePlan plan) =>
            Enum.TryParse<FloorStyle>(plan.floor, out var style) ? style : FloorStyle.Oak;

        // All rooms of a home as one model; part names carry the room name when there is more than one room.
        // Floors get their shading maps here; call ReleaseParts when done with them.
        private static List<RoomModel.Part> BuildPlanParts(HomePlan plan)
        {
            var parts = new List<RoomModel.Part>();
            foreach (var shell in plan.rooms)
            {
                foreach (var part in RoomModel.Build(shell, MainFloor(plan)))
                {
                    part.room = shell.name;
                    if (part.floor) part.shading = RoomTextures.FloorShading(part.outline, part.shadingMin, part.shadingSize);
                    if (plan.rooms.Length > 1) part.name = $"{shell.name} · {part.name}";
                    parts.Add(part);
                }
            }
            return parts;
        }

        private static void ReleaseParts(List<RoomModel.Part> parts)
        {
            foreach (var part in parts)
                if (part.shading) Destroy(part.shading);
        }

        // Writes the home's 3D model as GLB next to its JSON, named after the home so it is easy to find in Files.
        private static void SaveRoomModel(HomePlan plan, List<RoomModel.Part> parts = null)
        {
            try
            {
                Directory.CreateDirectory(RoomsFolder);
                foreach (var old in Directory.GetFiles(RoomsFolder, $"* {Suffix(plan.id)}.glb")) File.Delete(old);
                var safe = new string((plan.name ?? "Home").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c).ToArray()).Trim();
                var extras = "{\"tryfurnitureHome\":" + JsonUtility.ToJson(plan) + "}";
                var built = parts ?? BuildPlanParts(plan);
                File.WriteAllBytes(Path.Combine(RoomsFolder, $"{safe} {Suffix(plan.id)}.glb"), RoomModel.ToGlb(plan.name, extras, built));
                if (parts == null) ReleaseParts(built);
            }
            catch (Exception error) { Debug.LogWarning($"TryFurniture could not write the 3D model for {plan.name}: {error.Message}"); }
        }

        // Reads saved homes; single rooms saved by earlier versions are shown as one-room homes.
        private static List<HomePlan> LoadLocalHomes()
        {
            var homes = new List<HomePlan>();
            if (!Directory.Exists(RoomsFolder)) return homes;
            foreach (var file in new DirectoryInfo(RoomsFolder).GetFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc))
            {
                try
                {
                    var text = File.ReadAllText(file.FullName);
                    var plan = JsonUtility.FromJson<HomePlan>(text);
                    if (plan?.rooms != null && plan.rooms.Length > 0 && plan.rooms.All(r => r.walls != null && r.walls.Length >= 3))
                    {
                        homes.Add(plan);
                        continue;
                    }
                    var shell = JsonUtility.FromJson<RoomShell>(text);
                    if (shell?.walls != null && shell.walls.Length >= 3)
                        homes.Add(new HomePlan { id = shell.id, name = shell.name, area = shell.area, rooms = new[] { shell }, capture = shell.capture });
                }
                catch (Exception error) { Debug.LogWarning($"Skipped room file {file.Name}: {error.Message}"); }
            }
            return homes;
        }
    }
}
