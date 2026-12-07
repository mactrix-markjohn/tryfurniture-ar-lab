using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.ARFoundation;

namespace TryFurniture
{
    // Trace mode: capture a room's walls, curves, doors and windows by aiming at them in AR.
    // Every tapped point gets its own AR anchor, so corners follow the tracking system's
    // corrections as the user walks around. Points are read in the room frame (the room anchor).
    public sealed partial class RoomDesigner
    {
        private enum TraceStep { Outline, Height, Openings, Review }
        private enum Aim { Corner, Guide, NextWallGuide, Arc, OpeningStart, OpeningEnd, PickCorner, MoveCorner, Height }
        private enum TraceAction { Corner, Guide, Arc, Hidden, Close }

        private sealed class TracePoint
        {
            public ARAnchor anchor;
            public Vector3 local;
        }

        private sealed class TraceWall
        {
            public TracePoint start;
            public readonly List<TracePoint> guides = new();
            public TracePoint arc;
        }

        private sealed class TraceOpening
        {
            public int wall;
            public string type;
            public float u0, u1, v0, v1;
        }

        private const float CloseSnap = 0.2f, AngleSnap = 5f, DefaultHeight = 2.7f, MinOpening = 0.3f;

        private readonly List<TraceWall> traceWalls = new();
        private readonly List<TraceOpening> traceOpenings = new();
        private readonly Stack<(TraceAction action, TraceWall wall, TracePoint point)> traceHistory = new();
        private readonly List<Vector2> resolved = new();
        private readonly List<float> resolvedBulges = new();
        private readonly List<List<Vector2>> wallPaths = new();
        private readonly List<List<float>> wallDistances = new();
        private readonly List<WallHole> holes = new();
        private readonly RoomShellMesh shellMesh = new();
        private readonly List<LineRenderer> traceLines = new();
        private readonly List<Label> traceLabels = new();

        private bool tracing, traceClosed, wallsHidden, aimValid, snappedClose, snappedSquare, heightMeasured, heightLocked;
        private TraceStep traceStep;
        private Aim aim;
        private string scanId, traceProblem, openingType;
        private float traceHeight = DefaultHeight, traceMessageUntil;
        private float? traceFloorY;
        private Vector2 aimLocal;
        private int aimWall = -1, movingCorner = -1;
        private float aimU, aimV;
        private TraceOpening pendingOpening;
        private Transform traceVisual;
        private ARPlaneManager planeManager;
        private Mesh traceWallMesh, traceFloorMesh;
        private MeshRenderer traceWallRenderer, traceFloorRenderer;
        private Material traceWallMaterial, traceFloorMaterial, traceLineMaterial, traceAccentMaterial;
        private LineRenderer reticleRing, highlightRing;
        private VisualElement traceLayer, reticle;
        private Button traceAction;
        private TextField heightField;

        private TraceWall CurrentWall => traceWalls.Count > 0 ? traceWalls[^1] : null;

        // ---------- Entering and leaving trace mode ----------

        private void StartTrace()
        {
            tracing = true;
            traceStep = traceWalls.Count == 0 ? TraceStep.Outline : TraceStep.Review;
            aim = traceStep == TraceStep.Outline ? Aim.Corner : Aim.PickCorner;
            ShowTrace();
        }

        // Clears the whole home being traced.
        private void ClearTrace()
        {
            ResetRoomState();
            tracing = false;
            wallsHidden = false;
            traceHeight = DefaultHeight;
            traceFloorY = null;
            planRooms.Clear();
            planId = planName = planFloor = null;
            if (planVisual) Destroy(planVisual.gameObject);
            planVisual = null;
            if (traceVisual) Destroy(traceVisual.gameObject);
            traceVisual = null;
        }

        // Clears only the room currently being traced; finished rooms and the room anchor stay.
        private void ResetRoomState()
        {
            foreach (var wall in traceWalls)
            {
                DestroyPoint(wall.start);
                foreach (var guide in wall.guides) DestroyPoint(guide);
                DestroyPoint(wall.arc);
            }
            traceWalls.Clear();
            traceOpenings.Clear();
            traceHistory.Clear();
            resolved.Clear();
            resolvedBulges.Clear();
            wallPaths.Clear();
            wallDistances.Clear();
            traceClosed = heightMeasured = heightLocked = false;
            pendingOpening = null;
            openingType = null;
            movingCorner = -1;
            scanId = null;
            aim = Aim.Corner;
            if (traceWallMesh) traceWallMesh.Clear();
            if (traceFloorMesh) traceFloorMesh.Clear();
            if (traceVisual) SetLines(0);
            if (reticleRing) reticleRing.enabled = false;
            if (highlightRing) highlightRing.enabled = false;
        }

        private void DestroyPoint(TracePoint point)
        {
            if (point?.anchor && (!room || point.anchor.transform != room)) Destroy(point.anchor.gameObject);
        }

        // ---------- Screens ----------

        private void TraceChrome(string title, string text)
        {
            BuildChrome(title, text);
            traceAction = null;
            traceLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            traceLayer.AddToClassList("trace-layer");
            reticle = new VisualElement { pickingMode = PickingMode.Ignore };
            reticle.AddToClassList("reticle");
            traceLayer.Add(reticle);
            traceLabels.Clear();
            ui.Insert(0, traceLayer);
        }

        private void ShowTrace(string message = null)
        {
            switch (traceStep)
            {
                case TraceStep.Outline: ShowOutline(message); break;
                case TraceStep.Height: ShowHeight(message); break;
                case TraceStep.Openings: ShowOpenings(message); break;
                default: ShowReview(message); break;
            }
        }

        private void ShowOutline(string message)
        {
            TraceChrome("Trace the walls", message ?? OutlineHint());
            var main = Row();
            traceAction = Button("Add corner", () => Run(OutlineAction), true);
            main.Add(traceAction);
            var tools = Row();
            if (traceHistory.Count > 0 || aim == Aim.Guide || aim == Aim.Arc) tools.Add(Button("Undo", UndoTrace));
            var current = CurrentWall;
            if (aim == Aim.Corner && current != null && current.arc == null)
            {
                tools.Add(Button("Corner blocked", () =>
                {
                    aim = KnownPoints(current) >= 2 ? Aim.NextWallGuide : Aim.Guide;
                    if (aim == Aim.NextWallGuide) Run(HideCorner);
                    else ShowOutline(null);
                }));
                if (current.start != null) tools.Add(Button("Curved wall", () => { aim = Aim.Arc; ShowOutline(null); }));
            }
            tools.Add(Button("Cancel", CancelTrace));
        }

        private string OutlineHint()
        {
            if (!aimValid && room == null) return "Point the camera at the floor and move slowly until the circle appears.";
            return aim switch
            {
                Aim.Guide => "Corner blocked. Aim at the bottom of this wall, as close to the hidden corner as you can see, then tap Mark point.",
                Aim.NextWallGuide => "Now aim at the bottom of the next wall, just past the hidden corner, then tap Mark point.",
                Aim.Arc => "Aim at the bottom of the curved wall, about halfway along the curve, then tap Mark curve.",
                _ when traceWalls.Count == 0 && planRooms.Count > 0 => $"Room {planRooms.Count + 1}. Stand inside it, aim at a floor corner and tap Add corner. Rooms you traced stay outlined.",
                _ when traceWalls.Count == 0 => "Stand inside the room. Aim the circle at a floor corner you can see, then tap Add corner.",
                _ when CurrentWall?.arc != null => "Aim at where the curved wall ends, then tap Add corner.",
                _ when traceWalls.Count >= 3 => "Aim at the next corner, or back at the first corner to close the room.",
                _ => "Walk along the wall. Aim at the next corner where the wall meets the floor."
            };
        }

        private void ShowHeight(string message)
        {
            aim = Aim.Height;
            heightLocked = false;
            TraceChrome("Ceiling height", message ?? "Aim at the line where a wall meets the ceiling. The height fills in as you aim. Tap Lock height to keep it, or type a measured height.");
            heightField = new TextField("Height (m)") { value = traceHeight.ToString("0.00", CultureInfo.InvariantCulture) };
            heightField.keyboardType = TouchScreenKeyboardType.DecimalPad;
            // Typing a value stops the live reading from overwriting it.
            heightField.RegisterValueChangedCallback(_ => heightLocked = true);
            panel.Add(heightField);
            var row = Row();
            traceAction = Button("Lock height", () =>
            {
                if (heightLocked) { heightLocked = false; ShowHeightLock(); return; }
                if (!CeilingAim) { instruction.text = "Aim the circle at the line where a wall meets the ceiling."; return; }
                traceHeight = aimV;
                heightField.SetValueWithoutNotify(traceHeight.ToString("0.00", CultureInfo.InvariantCulture));
                heightLocked = true;
                ShowHeightLock();
            });
            row.Add(traceAction);
            row.Add(Button("Continue", () =>
            {
                if (!float.TryParse(heightField.value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                    || value < 1.8f || value > 6f)
                {
                    instruction.text = "Enter a ceiling height between 1.8 and 6 metres.";
                    return;
                }
                traceHeight = value;
                heightMeasured = true;
                traceStep = traceOpenings.Count == 0 ? TraceStep.Openings : TraceStep.Review;
                ShowTrace();
            }, true));
            row.Add(Button("Back", () => { traceStep = TraceStep.Review; ShowTrace(); }));
        }

        private void ShowHeightLock()
        {
            if (traceAction != null) traceAction.text = heightLocked ? "Measure again" : "Lock height";
        }

        // Called every frame in the height step: the field follows the live reading until locked.
        private float HeightShown()
        {
            if (aim == Aim.Height && heightField != null && float.TryParse(heightField.value.Replace(',', '.'), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var typed) && typed >= 1.8f && typed <= 6f) return typed;
            return traceHeight;
        }

        // Only readings that look like a ceiling count; aiming low (e.g. still at the floor corner) keeps the last height.
        private bool CeilingAim => aim == Aim.Height && aimValid && aimV >= 1.8f && aimV <= 6f;

        private void FollowHeightAim()
        {
            if (aim != Aim.Height || heightLocked || heightField == null || !CeilingAim) return;
            if (heightField.focusController?.focusedElement == heightField) return;
            heightField.SetValueWithoutNotify(Mathf.Clamp(aimV, 1.8f, 6f).ToString("0.00", CultureInfo.InvariantCulture));
        }

        private void ShowOpenings(string message)
        {
            if (openingType == null) aim = Aim.OpeningStart;
            var noun = openingType == "window" ? "window" : openingType == "door" ? "door" : "opening";
            TraceChrome("Doors and windows", message ?? (openingType == null
                ? $"Add each door, window and open archway. {traceOpenings.Count} added."
                : aim == Aim.OpeningStart ? $"Aim at one bottom corner of the {noun}, then tap Mark corner."
                : $"Now aim at the opposite top corner of the {noun}, then tap Mark corner."));
            if (openingType == null)
            {
                var kinds = Row();
                kinds.Add(Button("Add door", () => BeginOpening("door"), true));
                kinds.Add(Button("Add window", () => BeginOpening("window")));
                kinds.Add(Button("Add archway", () => BeginOpening("opening")));
                var row = Row();
                if (traceOpenings.Count > 0) row.Add(Button("Remove last", () => { traceOpenings.RemoveAt(traceOpenings.Count - 1); ShowOpenings(null); }));
                row.Add(Button("Done", () => { traceStep = TraceStep.Review; ShowTrace(); }, true));
                return;
            }
            var actions = Row();
            traceAction = Button("Mark corner", MarkOpening, true);
            actions.Add(traceAction);
            actions.Add(Button("Cancel", () => { openingType = null; pendingOpening = null; ShowOpenings(null); }));
        }

        private void BeginOpening(string type)
        {
            openingType = type;
            pendingOpening = null;
            aim = Aim.OpeningStart;
            ShowOpenings(null);
        }

        private void ShowReview(string message)
        {
            if (aim != Aim.MoveCorner) aim = Aim.PickCorner;
            var area = Mathf.Abs(RoomGeometry.SignedArea(Outline()));
            var doors = traceOpenings.FindAll(o => o.type != "window").Count;
            var windows = traceOpenings.Count - doors;
            var summary = $"{resolved.Count} walls · {area:0.0} m² · {traceHeight:0.00} m high · {doors} {(doors == 1 ? "door" : "doors")} · {windows} {(windows == 1 ? "window" : "windows")}";
            TraceChrome("Check your room", message ?? (aim == Aim.MoveCorner
                ? "Aim at the corner's correct position and tap Place corner."
                : $"{summary}\nWalk around and check the outlines sit on your real walls."));
            if (aim == Aim.MoveCorner)
            {
                var moving = Row();
                traceAction = Button("Place corner", () => Run(PlaceMovedCorner), true);
                moving.Add(traceAction);
                moving.Add(Button("Cancel", () => { movingCorner = -1; aim = Aim.PickCorner; ShowReview(null); }));
                return;
            }
            var main = Row();
            main.Add(Button("Save room", AskTraceName, true));
            var edit = Row();
            traceAction = Button("Move corner", () =>
            {
                if (movingCorner < 0) { instruction.text = "Aim the circle at the corner you want to move."; return; }
                aim = Aim.MoveCorner;
                ShowReview(null);
            });
            edit.Add(traceAction);
            edit.Add(Button("Ceiling height", () => { traceStep = TraceStep.Height; ShowTrace(); }));
            edit.Add(Button("Doors & windows", () => { openingType = null; traceStep = TraceStep.Openings; ShowTrace(); }));
            var leave = Row();
            leave.Add(Button("Redo this room", () => ConfirmTraceDiscard(() => { ResetRoomState(); StartTrace(); })));
            leave.Add(Button("Cancel room", CancelTrace));
        }

        private void CancelTrace()
        {
            ConfirmTraceDiscard(() =>
            {
                ResetRoomState();
                if (planRooms.Count > 0) { ShowPlan("Room discarded."); return; }
                ClearTrace();
                if (room) { Destroy(room.gameObject); room = null; }
                ShowHome();
            });
        }

        private void ConfirmTraceDiscard(Action discard)
        {
            if (traceWalls.Count == 0) { discard(); return; }
            TraceChrome("Discard this room?", planRooms.Count > 0 ? "Only this room's walls are removed. Rooms already saved in this home stay." : "The traced walls will be removed.");
            var row = Row();
            row.Add(Button("Keep tracing", () => ShowTrace(), true));
            row.Add(Button("Discard", discard));
        }

        // ---------- Outline actions ----------

        private async Task OutlineAction()
        {
            if (!aimValid) throw new InvalidOperationException(traceProblem ?? "Point the camera at the floor and move slowly.");
            switch (aim)
            {
                case Aim.Guide:
                {
                    var point = await NewPoint(aimLocal);
                    CurrentWall.guides.Add(point);
                    traceHistory.Push((TraceAction.Guide, CurrentWall, point));
                    await HideCorner();
                    return;
                }
                case Aim.NextWallGuide:
                {
                    var point = await NewPoint(aimLocal);
                    CurrentWall.guides.Add(point);
                    traceHistory.Push((TraceAction.Guide, CurrentWall, point));
                    aim = Aim.Corner;
                    ShowOutline(null);
                    return;
                }
                case Aim.Arc:
                {
                    var point = await NewPoint(aimLocal);
                    CurrentWall.arc = point;
                    traceHistory.Push((TraceAction.Arc, CurrentWall, point));
                    aim = Aim.Corner;
                    ShowOutline(null);
                    return;
                }
            }
            if (snappedClose)
            {
                traceClosed = true;
                if (!ValidateOutline(out var problem))
                {
                    traceClosed = false;
                    throw new InvalidOperationException(problem);
                }
                traceHistory.Push((TraceAction.Close, null, null));
                traceStep = heightMeasured ? TraceStep.Review : TraceStep.Height;
                ShowTrace();
                return;
            }
            if (traceWalls.Count >= 63) throw new InvalidOperationException("A room can have up to 64 corners.");
            TracePoint corner;
            if (!room)
            {
                room = await Anchor(new Pose(AimWorld(), Quaternion.identity));
                corner = new TracePoint { anchor = room.GetComponent<ARAnchor>(), local = Vector3.zero };
            }
            else corner = await NewPoint(aimLocal);
            var wall = new TraceWall { start = corner };
            traceWalls.Add(wall);
            traceHistory.Push((TraceAction.Corner, wall, corner));
            ShowOutline(null);
        }

        private Task HideCorner()
        {
            if (CurrentWall == null || KnownPoints(CurrentWall) < 2)
                throw new InvalidOperationException("Mark a point on this wall first.");
            var wall = new TraceWall();
            traceWalls.Add(wall);
            traceHistory.Push((TraceAction.Hidden, wall, null));
            aim = Aim.NextWallGuide;
            ShowOutline(null);
            return Task.CompletedTask;
        }

        private void UndoTrace()
        {
            if (aim is Aim.Guide or Aim.Arc)
            {
                aim = Aim.Corner;
                ShowOutline(null);
                return;
            }
            if (traceHistory.Count == 0) return;
            var (action, wall, point) = traceHistory.Pop();
            switch (action)
            {
                case TraceAction.Corner:
                    traceWalls.Remove(wall);
                    if (point.anchor && room && point.anchor.transform == room)
                    {
                        if (traceVisual) { traceVisual.SetParent(null); Destroy(traceVisual.gameObject); traceVisual = null; }
                        Destroy(room.gameObject);
                        room = null;
                    }
                    else DestroyPoint(point);
                    break;
                case TraceAction.Guide: wall.guides.Remove(point); DestroyPoint(point); break;
                case TraceAction.Arc: wall.arc = null; DestroyPoint(point); break;
                case TraceAction.Hidden: traceWalls.Remove(wall); break;
                case TraceAction.Close: traceClosed = false; traceStep = TraceStep.Outline; break;
            }
            aim = CurrentWall != null && CurrentWall.start == null && CurrentWall.guides.Count == 0 ? Aim.NextWallGuide : Aim.Corner;
            ShowOutline(null);
        }

        private async Task PlaceMovedCorner()
        {
            if (!aimValid || movingCorner < 0 || movingCorner >= traceWalls.Count)
                throw new InvalidOperationException("Aim the circle at the floor where the corner belongs.");
            var wall = traceWalls[movingCorner];
            var point = await NewPoint(aimLocal);
            DestroyPoint(wall.start);
            wall.start = point;
            traceHistory.Clear();
            movingCorner = -1;
            aim = Aim.PickCorner;
            ShowReview("Corner moved.");
        }

        private void MarkOpening()
        {
            if (!aimValid || aimWall < 0) { instruction.text = "Aim the circle at the wall around the opening."; return; }
            if (aim == Aim.OpeningStart)
            {
                pendingOpening = new TraceOpening { wall = aimWall, type = openingType, u0 = aimU, v0 = openingType == "window" ? aimV : 0 };
                aim = Aim.OpeningEnd;
                ShowOpenings(null);
                return;
            }
            var opening = OpeningFrom(pendingOpening, aimU, aimV);
            if (opening.u1 - opening.u0 < MinOpening || opening.v1 - opening.v0 < MinOpening)
            {
                instruction.text = "That's smaller than 30 cm. Aim at the opposite top corner and try again.";
                return;
            }
            traceOpenings.Add(opening);
            openingType = null;
            pendingOpening = null;
            ShowOpenings($"{(opening.type == "window" ? "Window" : opening.type == "door" ? "Door" : "Archway")} added: {opening.u1 - opening.u0:0.00} × {opening.v1 - opening.v0:0.00} m.");
        }

        private TraceOpening OpeningFrom(TraceOpening start, float u, float v)
        {
            var length = start.wall < wallDistances.Count ? wallDistances[start.wall][^1] : 0;
            var opening = new TraceOpening
            {
                wall = start.wall, type = start.type,
                u0 = Mathf.Clamp(Mathf.Min(start.u0, u), 0, length), u1 = Mathf.Clamp(Mathf.Max(start.u0, u), 0, length),
                v0 = start.type == "window" ? Mathf.Clamp(Mathf.Min(start.v0, v), 0, traceHeight) : 0,
                v1 = Mathf.Clamp(start.type == "window" ? Mathf.Max(start.v0, v) : v, 0, traceHeight)
            };
            return opening;
        }

        private async Task<TracePoint> NewPoint(Vector2 local)
        {
            var localPoint = new Vector3(local.x, 0, local.y);
            var result = await anchors.TryAddAnchorAsync(new Pose(room.TransformPoint(localPoint), room.rotation));
            if (result.status.IsSuccess() && result.value)
            {
                result.value.name = "Room Trace Point";
                return new TracePoint { anchor = result.value, local = localPoint };
            }
            return new TracePoint { local = localPoint };
        }

        // ---------- Geometry ----------

        private Vector2 Local(TracePoint point)
        {
            var local = point.anchor && room ? room.InverseTransformPoint(point.anchor.transform.position) : point.local;
            return new Vector2(local.x, local.z);
        }

        private static int KnownPoints(TraceWall wall) => (wall.start != null ? 1 : 0) + wall.guides.Count;

        private Vector3 AimWorld() => room ? room.TransformPoint(new Vector3(aimLocal.x, 0, aimLocal.y))
            : new Vector3(aimLocal.x, traceFloorY ?? 0, aimLocal.y);

        // Works out the corner positions and wall curves from the traced points.
        // With preview, the wall in progress ends at the aim point.
        private bool ResolveOutline(bool preview, bool closed)
        {
            resolved.Clear();
            resolvedBulges.Clear();
            traceProblem = null;
            var n = traceWalls.Count;
            if (n == 0) return false;
            Vector2? End(int i)
            {
                if (i < n - 1) return traceWalls[i + 1].start != null ? Local(traceWalls[i + 1].start) : null;
                if (closed) return Local(traceWalls[0].start);
                return preview && aimValid && aim is Aim.Corner ? aimLocal : null;
            }
            bool Line(int i, out Vector2 origin, out Vector2 direction)
            {
                var wall = traceWalls[i];
                var points = new List<Vector2>();
                if (wall.start != null) points.Add(Local(wall.start));
                var end = End(i);
                if (wall.start == null || end == null) foreach (var guide in wall.guides) points.Add(Local(guide));
                if (end != null) points.Add(end.Value);
                origin = points.Count > 0 ? points[0] : default;
                direction = points.Count >= 2 ? points[^1] - points[0] : default;
                return points.Count >= 2 && direction.sqrMagnitude > 0.0025f;
            }
            for (var i = 0; i < n; i++)
            {
                if (traceWalls[i].start != null) { resolved.Add(Local(traceWalls[i].start)); continue; }
                var previous = (i + n - 1) % n;
                if (i == 0 || !Line(previous, out var a, out var da) || !Line(i, out var b, out var db))
                {
                    if (i == n - 1 && !closed) break; // the next wall has no second point yet
                    traceProblem = "A hidden corner needs a point on each wall beside it. Mark points further from the corner.";
                    return false;
                }
                if (!RoomGeometry.IntersectLines(a, da, b, db, out var corner))
                {
                    traceProblem = "The walls beside the hidden corner look almost parallel. Mark points further apart.";
                    return false;
                }
                resolved.Add(corner);
            }
            var last = End(n - 1);
            if (!closed && last != null && resolved.Count == n) resolved.Add(last.Value);
            var walls = closed ? resolved.Count : resolved.Count - 1;
            for (var i = 0; i < walls; i++)
            {
                var wall = traceWalls[i];
                resolvedBulges.Add(wall.arc != null && wall.start != null
                    ? RoomGeometry.BulgeThrough(resolved[i], resolved[(i + 1) % resolved.Count], Local(wall.arc)) : 0);
            }
            wallPaths.Clear();
            wallDistances.Clear();
            for (var i = 0; i < walls; i++)
            {
                var path = new List<Vector2>();
                var distances = new List<float>();
                RoomGeometry.SampleWall(resolved[i], resolved[(i + 1) % resolved.Count], resolvedBulges[i], path);
                RoomGeometry.Cumulative(path, distances);
                wallPaths.Add(path);
                wallDistances.Add(distances);
            }
            return true;
        }

        private List<Vector2> Outline()
        {
            var outline = new List<Vector2>();
            foreach (var path in wallPaths)
                for (var i = 0; i < path.Count - 1; i++) outline.Add(path[i]);
            return outline;
        }

        private bool ValidateOutline(out string problem)
        {
            problem = null;
            if (!traceClosed || !ResolveOutline(false, true)) { problem = traceProblem ?? "Close the room outline first."; return false; }
            var n = resolved.Count;
            for (var i = 0; i < n; i++)
            {
                if (Vector2.Distance(resolved[i], resolved[(i + 1) % n]) < 0.1f) { problem = "Two corners are less than 10 cm apart. Move or undo one."; return false; }
                for (var j = i + 2; j < n; j++)
                {
                    if (i == 0 && j == n - 1) continue;
                    if (RoomGeometry.SegmentsCross(resolved[i], resolved[(i + 1) % n], resolved[j], resolved[(j + 1) % n]))
                    { problem = "The outline crosses itself. Move a corner so the walls don't cross."; return false; }
                }
            }
            return true;
        }

        // ---------- Per-frame aiming and drawing ----------

        private void TraceUpdate()
        {
            if (ui?.panel == null) return;
            UpdateAim();
            FollowHeightAim();
            ResolveOutline(traceStep == TraceStep.Outline, traceClosed);
            DrawTrace();
            UpdateTraceLabels();
            if (traceAction != null)
            {
                if (traceStep == TraceStep.Outline)
                    traceAction.text = aim is Aim.Guide or Aim.NextWallGuide ? "Mark point" : aim == Aim.Arc ? "Mark curve"
                        : snappedClose ? "Close room" : "Add corner";
                traceAction.SetEnabled((aimValid || (aim == Aim.Height && heightLocked)) && !busy && (traceStep != TraceStep.Review || aim == Aim.MoveCorner || movingCorner >= 0));
            }
            if (!busy && traceStep == TraceStep.Outline && instruction != null && Time.unscaledTime > traceMessageUntil)
            {
                var hint = OutlineHint();
                if (traceProblem != null) hint = traceProblem;
                else if (aimValid && snappedSquare) hint += "  ·  Square corner";
                if (instruction.text != hint) instruction.text = hint;
            }
        }

        private void UpdateAim()
        {
            aimValid = snappedClose = snappedSquare = false;
            aimWall = -1;
            if (ARSession.state != ARSessionState.SessionTracking) { traceProblem = "Waiting for AR tracking. Move the phone slowly."; return; }
            var centre = new Vector2(Screen.width, Screen.height) * 0.5f;
            var ray = roomCamera.ScreenPointToRay(centre);
            if (aim is Aim.Height or Aim.OpeningStart or Aim.OpeningEnd) { AimAtWall(ray); return; }

            if (!room)
            {
                DetectFloor(centre);
                if (traceFloorY == null) return;
            }
            var floorY = room ? room.position.y : traceFloorY.Value;
            if (ray.direction.y > -0.1f) return;
            if (!new Plane(Vector3.up, new Vector3(0, floorY, 0)).Raycast(ray, out var distance) || distance > 10) return;
            var world = ray.GetPoint(distance);
            var local = room ? room.InverseTransformPoint(world) : world;
            aimLocal = new Vector2(local.x, local.z);
            aimValid = true;
            if (!room) return;

            if (aim == Aim.PickCorner)
            {
                ResolveOutline(false, traceClosed);
                movingCorner = -1;
                var best = 0.4f;
                for (var i = 0; i < resolved.Count && i < traceWalls.Count; i++)
                {
                    var d = Vector2.Distance(resolved[i], aimLocal);
                    if (d < best) { best = d; movingCorner = i; }
                }
                return;
            }
            if (aim is not (Aim.Corner or Aim.Guide)) return;
            var n = traceWalls.Count;
            if (aim == Aim.Corner && n >= 3 && traceWalls[0].start != null &&
                Vector2.Distance(aimLocal, Local(traceWalls[0].start)) < CloseSnap)
            {
                aimLocal = Local(traceWalls[0].start);
                snappedClose = true;
                return;
            }
            // Square up against the previous wall when the user is within a few degrees of 90°.
            var current = CurrentWall;
            if (current?.start == null || current.arc != null || n < 2 || !ResolveOutline(false, false) || resolved.Count < n) return;
            var start = resolved[n - 1];
            var previous = resolved[n - 1] - resolved[n - 2];
            var offset = aimLocal - start;
            if (previous.sqrMagnitude < 0.01f || offset.sqrMagnitude < 0.04f) return;
            var angle = Vector2.SignedAngle(previous, offset);
            var square = Mathf.Round(angle / 90f) * 90f;
            if (Mathf.Abs(angle - square) > AngleSnap) return;
            var direction = (Vector2)(Quaternion.Euler(0, 0, square) * previous.normalized);
            aimLocal = start + direction * offset.magnitude;
            snappedSquare = true;
        }

        // The floor is the largest upward-facing plane well below the camera. Its height defines an
        // unbounded floor plane, so corners can be aimed at beyond the patch the device has detected.
        private void DetectFloor(Vector2 centre)
        {
            if (TryFloor(centre, out var pose)) { traceFloorY = pose.position.y; return; }
            planeManager ??= FindAnyObjectByType<ARPlaneManager>();
            if (!planeManager) return;
            var best = 0f;
            foreach (var plane in planeManager.trackables)
            {
                if (plane.alignment != UnityEngine.XR.ARSubsystems.PlaneAlignment.HorizontalUp ||
                    plane.transform.position.y > roomCamera.transform.position.y - 0.55f) continue;
                var area = plane.size.x * plane.size.y;
                if (area <= best) continue;
                best = area;
                traceFloorY = plane.transform.position.y;
            }
        }

        private void AimAtWall(Ray ray)
        {
            if (!room || wallPaths.Count == 0) return;
            var origin = room.InverseTransformPoint(ray.origin);
            var direction = room.InverseTransformDirection(ray.direction);
            var o = new Vector2(origin.x, origin.z);
            var d = new Vector2(direction.x, direction.z);
            var nearest = 12f;
            var only = aim == Aim.OpeningEnd && pendingOpening != null ? pendingOpening.wall : -1;
            for (var w = 0; w < wallPaths.Count; w++)
            {
                if (only >= 0 && w != only) continue;
                var path = wallPaths[w];
                for (var i = 0; i < path.Count - 1; i++)
                {
                    var p = path[i];
                    var segment = path[i + 1] - p;
                    var cross = d.x * segment.y - d.y * segment.x;
                    if (Mathf.Abs(cross) < 1e-5f) continue;
                    var t = ((p.x - o.x) * segment.y - (p.y - o.y) * segment.x) / cross;
                    var s = ((p.x - o.x) * d.y - (p.y - o.y) * d.x) / cross;
                    var tolerance = only >= 0 ? 0.6f : 0f;
                    if (t <= 0.05f || t >= nearest || s < -tolerance || s > 1 + tolerance) continue;
                    var v = origin.y + direction.y * t;
                    if (v < -0.3f || v > 6f) continue;
                    nearest = t;
                    aimWall = w;
                    aimU = Mathf.Clamp(wallDistances[w][i] + Mathf.Clamp01(s) * segment.magnitude, 0, wallDistances[w][^1]);
                    aimV = Mathf.Max(0, v);
                }
            }
            aimValid = aimWall >= 0;
            if (aimValid) aimLocal = RoomGeometry.PointAlong(wallPaths[aimWall], wallDistances[aimWall], aimU);
        }

        private void EnsureTraceMaterials()
        {
            if (traceWallMaterial) return;
            var shader = Resources.Load<Shader>("RoomTrace/TraceSurface");
            if (!shader) throw new InvalidOperationException("TryFurniture could not load its room tracing shader.");
            Material Make(Color color, bool overlay = false)
            {
                var material = new Material(shader) { name = "Room trace", renderQueue = overlay ? 3100 : 3000 };
                material.SetColor("_Color", color);
                if (overlay) material.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
                return material;
            }
            traceWallMaterial = Make(new Color(1, 1, 1, 0.16f));
            traceFloorMaterial = Make(new Color(0.42f, 0.86f, 0.71f, 0.14f));
            traceLineMaterial = Make(new Color(1, 1, 1, 0.92f), true);
            traceAccentMaterial = Make(new Color(0.94f, 0.62f, 0.15f, 1), true);
        }

        private void EnsureTraceVisual()
        {
            EnsureTraceMaterials();
            if (traceVisual || !room) return;
            traceVisual = new GameObject("Traced Room").transform;
            traceVisual.SetParent(room, false);
            traceWallMesh = new Mesh { name = "Traced walls" };
            traceFloorMesh = new Mesh { name = "Traced floor" };
            traceWallRenderer = MeshObject("Walls", traceWallMesh, traceWallMaterial);
            traceFloorRenderer = MeshObject("Floor", traceFloorMesh, traceFloorMaterial);
            traceLines.Clear();
        }

        private MeshRenderer MeshObject(string name, Mesh mesh, Material material)
        {
            var item = new GameObject(name);
            item.transform.SetParent(traceVisual, false);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = item.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private LineRenderer NewLine(Transform parent, Material material, float width)
        {
            var line = new GameObject("Trace Line").AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.useWorldSpace = parent == null;
            line.sharedMaterial = material;
            line.widthMultiplier = width;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private void DrawTrace()
        {
            EnsureTraceVisual();
            reticleRing ??= NewLine(null, traceAccentMaterial, 0.006f);
            highlightRing ??= NewLine(null, traceAccentMaterial, 0.01f);
            var floorAim = aim is not (Aim.Height or Aim.OpeningStart or Aim.OpeningEnd);
            reticleRing.enabled = tracing && aimValid && floorAim;
            if (reticleRing.enabled) Ring(reticleRing, AimWorld(), snappedClose ? 0.09f : 0.06f);
            highlightRing.enabled = tracing && room && movingCorner >= 0 && movingCorner < resolved.Count && aim is Aim.PickCorner or Aim.MoveCorner;
            if (highlightRing.enabled) Ring(highlightRing, room.TransformPoint(new Vector3(resolved[movingCorner].x, 0, resolved[movingCorner].y)), 0.12f);
            if (reticle != null)
            {
                reticle.EnableInClassList("valid", aimValid);
                reticle.EnableInClassList("snapped", snappedClose || snappedSquare);
                var centre = ToLayer(new Vector2(Screen.width, Screen.height) * 0.5f);
                reticle.style.left = centre.x;
                reticle.style.top = centre.y;
            }
            if (!traceVisual) return;
            traceVisual.gameObject.SetActive(!wallsHidden || tracing);
            if (resolved.Count < 2) { traceWallMesh.Clear(); traceFloorMesh.Clear(); SetLines(0); return; }

            holes.Clear();
            foreach (var opening in traceOpenings) holes.Add(new WallHole { wall = opening.wall, u0 = opening.u0, u1 = opening.u1, v0 = opening.v0, v1 = opening.v1 });
            if (pendingOpening != null && aim == Aim.OpeningEnd && aimValid)
            {
                var preview = OpeningFrom(pendingOpening, aimU, aimV);
                holes.Add(new WallHole { wall = preview.wall, u0 = preview.u0, u1 = preview.u1, v0 = preview.v0, v1 = preview.v1 });
            }
            var height = CeilingAim && !heightLocked ? aimV : HeightShown();
            var closed = traceClosed && resolved.Count >= 3;
            shellMesh.Build(traceWallMesh, traceFloorMesh, resolved, resolvedBulges, closed, height, holes);
            traceWallRenderer.sharedMaterial.SetColor("_Color", new Color(1, 1, 1, tracing ? 0.16f : 0.08f));
            SetLines(shellMesh.Lines.Count);
            for (var i = 0; i < shellMesh.Lines.Count; i++)
            {
                var points = shellMesh.Lines[i];
                traceLines[i].positionCount = points.Count;
                for (var j = 0; j < points.Count; j++) traceLines[i].SetPosition(j, points[j]);
            }
        }

        private void SetLines(int count)
        {
            while (traceLines.Count < count) traceLines.Add(NewLine(traceVisual, traceLineMaterial, 0.005f));
            for (var i = 0; i < traceLines.Count; i++) traceLines[i].enabled = i < count;
        }

        private static void Ring(LineRenderer line, Vector3 centre, float radius)
        {
            const int segments = 32;
            line.loop = true;
            line.positionCount = segments;
            for (var i = 0; i < segments; i++)
            {
                var a = i * Mathf.PI * 2 / segments;
                line.SetPosition(i, centre + new Vector3(Mathf.Cos(a) * radius, 0.003f, Mathf.Sin(a) * radius));
            }
        }

        private Vector2 ToLayer(Vector2 screen)
        {
            var point = RuntimePanelUtils.ScreenToPanel(ui.panel, new Vector2(screen.x, Screen.height - screen.y));
            return point - ui.worldBound.position;
        }

        private void UpdateTraceLabels()
        {
            if (traceLayer == null) return;
            var count = 0;
            if (room)
                foreach (var shell in planRooms)
                {
                    var centre = Centre(shell);
                    Place(room.TransformPoint(new Vector3(centre.x, 0.05f, centre.y)), shell.name, false);
                }
            if (room && resolved.Count >= 2)
            {
                for (var w = 0; w < wallPaths.Count; w++)
                {
                    var path = wallPaths[w];
                    var length = wallDistances[w][^1];
                    var mid = RoomGeometry.PointAlong(path, wallDistances[w], length / 2);
                    var height = traceStep == TraceStep.Outline ? 0.02f : 0.04f;
                    var curved = Mathf.Abs(resolvedBulges[w]) > 1e-3f;
                    Place(room.TransformPoint(new Vector3(mid.x, height, mid.y)), $"{length:0.00} m{(curved ? " curved" : "")}",
                        traceStep == TraceStep.Outline && !traceClosed && w == wallPaths.Count - 1);
                }
                if (aim == Aim.Height && aimValid && !heightLocked)
                    Place(room.TransformPoint(new Vector3(aimLocal.x, aimV, aimLocal.y)), $"{aimV:0.00} m", true);
                if (aim == Aim.OpeningEnd && aimValid && pendingOpening != null)
                {
                    var preview = OpeningFrom(pendingOpening, aimU, aimV);
                    Place(room.TransformPoint(new Vector3(aimLocal.x, aimV, aimLocal.y)),
                        $"{preview.u1 - preview.u0:0.00} × {preview.v1 - preview.v0:0.00} m", true);
                }
            }
            for (var i = count; i < traceLabels.Count; i++) traceLabels[i].style.display = DisplayStyle.None;

            void Place(Vector3 world, string text, bool active)
            {
                var screen = roomCamera.WorldToScreenPoint(world);
                if (screen.z <= 0.05f) return;
                if (count >= traceLabels.Count)
                {
                    var created = new Label { pickingMode = PickingMode.Ignore };
                    created.AddToClassList("trace-label");
                    traceLayer.Add(created);
                    traceLabels.Add(created);
                }
                var label = traceLabels[count++];
                var position = ToLayer(screen);
                label.text = text;
                label.EnableInClassList("active", active);
                label.style.display = DisplayStyle.Flex;
                label.style.left = position.x;
                label.style.top = position.y;
            }
        }

        // ---------- Saving ----------

        private RoomShell BuildShell(string name)
        {
            if (!ValidateOutline(out var problem)) throw new InvalidOperationException(problem);
            var n = resolved.Count;
            var shell = new RoomShell
            {
                id = scanId ?? Guid.NewGuid().ToString(), name = name, height = traceHeight,
                area = Round(Mathf.Abs(RoomGeometry.SignedArea(Outline()))),
                corners = new RoomCorner[n], walls = new RoomWall[n],
                capture = new RoomCapture
                {
                    method = "trace", device = SystemInfo.deviceModel,
                    platform = Application.isEditor ? "editor" : Application.platform == RuntimePlatform.Android ? "android" : "ios"
                }
            };
            for (var i = 0; i < n; i++)
            {
                shell.corners[i] = new RoomCorner { id = "c" + i, x = Round(resolved[i].x), z = Round(resolved[i].y) };
                shell.walls[i] = new RoomWall { id = "w" + i, from = "c" + i, to = "c" + (i + 1) % n, height = traceHeight, thickness = 0.12f, bulge = Round(resolvedBulges[i]) };
            }
            var openings = new List<RoomOpening>();
            foreach (var opening in traceOpenings)
            {
                if (opening.wall >= n) continue;
                var length = wallDistances[opening.wall][^1];
                var width = Mathf.Min(opening.u1 - opening.u0, length);
                var tall = Mathf.Min(opening.v1 - opening.v0, traceHeight);
                if (width < MinOpening || tall < MinOpening) continue;
                openings.Add(new RoomOpening
                {
                    id = "o" + openings.Count, wall = "w" + opening.wall, type = opening.type,
                    offset = Round(Mathf.Clamp((opening.u0 + opening.u1) / 2, width / 2, length - width / 2)),
                    width = Round(width), height = Round(tall),
                    sill = opening.type == "window" ? Round(Mathf.Min(opening.v0, traceHeight - tall)) : 0
                });
            }
            shell.openings = openings.ToArray();
            return shell;
        }

        private static float Round(float value) => Mathf.Round(value * 1000) / 1000;
    }
}
