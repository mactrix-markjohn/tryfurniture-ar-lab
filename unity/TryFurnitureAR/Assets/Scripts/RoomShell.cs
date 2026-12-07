using System;
using System.Collections.Generic;
using UnityEngine;

namespace TryFurniture
{
    // The saved architecture of one room, matching marketplace/lib/room-shell.mjs.
    // Coordinates are metres in the room frame (the room anchor): floor at y = 0, x and z across the floor.
    // Wall i joins corners[i] to corners[(i + 1) % n]. Bulge is the signed sagitta of a curved wall;
    // positive bows towards Left(from, to). Opening offsets run along the wall to the opening's centre.
    [Serializable] public sealed class RoomCorner { public string id; public float x, z; }
    [Serializable] public sealed class RoomWall { public string id, from, to; public float height, thickness, bulge; public RoomFinish finish; }
    [Serializable] public sealed class RoomOpening { public string id, wall, type; public float offset, width, height, sill; }
    [Serializable] public sealed class RoomCapture { public string method, platform, device; }

    // How a room (or one wall, overriding its room) is finished in the 3D model. Empty values fall back to defaults.
    [Serializable]
    public sealed class RoomFinish
    {
        public string walls;      // Paint, Plaster, Brick, Slats or Wallpaper
        public string wallColour; // #RRGGBB
        public string floor;      // Oak, Ash, Walnut, Marble, GreyTile, Concrete or Carpet
    }

    [Serializable]
    public sealed class RoomShell
    {
        public int version = 1;
        public string id, name;
        public float height, area;
        public RoomCorner[] corners;
        public RoomWall[] walls;
        public RoomOpening[] openings;
        public RoomCapture capture;
        public RoomFinish finish;
    }

    // A whole home: several rooms traced in one session, so they share one coordinate frame and line up.
    [Serializable]
    public sealed class HomePlan
    {
        public int version = 1;
        public string id, name;
        public float area;
        public string floor; // main floor finish: Oak, Walnut or Marble (wet rooms use tiles)
        public RoomShell[] rooms;
        public RoomCapture capture;
    }

    // A rectangular hole in a wall, in wall coordinates: u along the wall, v up from the floor.
    public struct WallHole
    {
        public int wall;
        public float u0, u1, v0, v1;
    }

    public static class RoomGeometry
    {
        public const float StraightTolerance = 0.025f;

        public static Vector2 Left(Vector2 from, Vector2 to)
        {
            var direction = (to - from).normalized;
            return new Vector2(-direction.y, direction.x);
        }

        private static void Arc(float chord, float bulge, out float radius, out float angle)
        {
            var s = Mathf.Abs(bulge);
            radius = (chord * chord / 4 + s * s) / (2 * s);
            var half = Mathf.Asin(Mathf.Min(1, chord / (2 * radius)));
            angle = s > radius ? 2 * Mathf.PI - 2 * half : 2 * half;
        }

        public static float WallLength(Vector2 from, Vector2 to, float bulge)
        {
            var chord = Vector2.Distance(from, to);
            if (Mathf.Abs(bulge) < 1e-4f || chord < 1e-5f) return chord;
            Arc(chord, bulge, out var radius, out var angle);
            return radius * angle;
        }

        // Appends the points along a wall, from its start to its end inclusive.
        public static void SampleWall(Vector2 from, Vector2 to, float bulge, List<Vector2> points, float step = 0.1f)
        {
            var chord = Vector2.Distance(from, to);
            if (Mathf.Abs(bulge) < 1e-4f || chord < 1e-5f)
            {
                points.Add(from);
                points.Add(to);
                return;
            }
            Arc(chord, bulge, out var radius, out var angle);
            var count = Mathf.Max(8, Mathf.CeilToInt(radius * angle / step));
            var mid = (from + to) * 0.5f;
            var left = Left(from, to);
            var sign = Mathf.Sign(bulge);
            var centre = mid + left * (sign * (Mathf.Abs(bulge) - radius));
            var start = Mathf.Atan2(from.y - centre.y, from.x - centre.x);
            var end = Mathf.Atan2(to.y - centre.y, to.x - centre.x);
            var apex = mid + left * bulge;
            var apexAngle = Mathf.Atan2(apex.y - centre.y, apex.x - centre.x);
            var sweep = Mathf.Repeat(end - start, 2 * Mathf.PI);
            if (Mathf.Repeat(apexAngle - start, 2 * Mathf.PI) > sweep) sweep -= 2 * Mathf.PI;
            points.Add(from);
            for (var i = 1; i < count; i++)
            {
                var a = start + sweep * i / count;
                points.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
            points.Add(to);
        }

        // The bulge of the arc that starts at from, ends at to and passes through point.
        public static float BulgeThrough(Vector2 from, Vector2 to, Vector2 point)
        {
            var chord = Vector2.Distance(from, to);
            if (chord < 0.1f) return 0;
            var left = Left(from, to);
            var mid = (from + to) * 0.5f;
            var side = Vector2.Dot(point - mid, left);
            if (Mathf.Abs(side) < StraightTolerance) return 0;
            float ax = from.x, ay = from.y, bx = to.x, by = to.y, cx = point.x, cy = point.y;
            var d = 2 * (ax * (by - cy) + bx * (cy - ay) + cx * (ay - by));
            if (Mathf.Abs(d) < 1e-6f) return 0;
            float a2 = ax * ax + ay * ay, b2 = bx * bx + by * by, c2 = cx * cx + cy * cy;
            var centre = new Vector2((a2 * (by - cy) + b2 * (cy - ay) + c2 * (ay - by)) / d,
                (a2 * (cx - bx) + b2 * (ax - cx) + c2 * (bx - ax)) / d);
            var radius = Vector2.Distance(from, centre);
            var sign = Mathf.Sign(side);
            var sagitta = radius + Vector2.Dot(centre - mid, left) * sign;
            return Mathf.Clamp(sign * sagitta, -chord, chord);
        }

        public static bool IntersectLines(Vector2 p, Vector2 pDirection, Vector2 q, Vector2 qDirection, out Vector2 point)
        {
            point = default;
            var cross = pDirection.x * qDirection.y - pDirection.y * qDirection.x;
            // Walls closer than about 12° to parallel give an unreliable corner.
            if (Mathf.Abs(cross) < 0.2f * pDirection.magnitude * qDirection.magnitude) return false;
            var t = ((q.x - p.x) * qDirection.y - (q.y - p.y) * qDirection.x) / cross;
            point = p + pDirection * t;
            return true;
        }

        public static void Cumulative(List<Vector2> path, List<float> distances)
        {
            distances.Clear();
            var total = 0f;
            for (var i = 0; i < path.Count; i++)
            {
                if (i > 0) total += Vector2.Distance(path[i - 1], path[i]);
                distances.Add(total);
            }
        }

        public static Vector2 PointAlong(List<Vector2> path, List<float> distances, float distance)
        {
            if (distance <= 0) return path[0];
            for (var i = 1; i < path.Count; i++)
            {
                if (distance > distances[i] && i < path.Count - 1) continue;
                var span = distances[i] - distances[i - 1];
                return Vector2.Lerp(path[i - 1], path[i], span > 1e-6f ? (distance - distances[i - 1]) / span : 0);
            }
            return path[^1];
        }

        public static float SignedArea(List<Vector2> polygon)
        {
            var area = 0f;
            for (var i = 0; i < polygon.Count; i++)
            {
                var a = polygon[i];
                var b = polygon[(i + 1) % polygon.Count];
                area += a.x * b.y - b.x * a.y;
            }
            return area / 2;
        }

        public static bool SegmentsCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            static float Orient(Vector2 p, Vector2 q, Vector2 r) => Mathf.Sign((q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x));
            return Orient(a, b, c) * Orient(a, b, d) < 0 && Orient(c, d, a) * Orient(c, d, b) < 0;
        }

        // Ear clipping for a simple polygon of either winding.
        public static void Triangulate(List<Vector2> polygon, List<int> triangles)
        {
            triangles.Clear();
            var order = new List<int>(polygon.Count);
            for (var i = 0; i < polygon.Count; i++) order.Add(i);
            var flip = SignedArea(polygon) < 0;
            var guard = polygon.Count * polygon.Count;
            while (order.Count > 3 && guard-- > 0)
            {
                var clipped = false;
                for (var i = 0; i < order.Count; i++)
                {
                    int ia = order[(i + order.Count - 1) % order.Count], ib = order[i], ic = order[(i + 1) % order.Count];
                    Vector2 a = polygon[ia], b = polygon[ib], c = polygon[ic];
                    var turn = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                    if (flip ? turn >= 0 : turn <= 0) continue;
                    var contains = false;
                    foreach (var other in order)
                    {
                        if (other == ia || other == ib || other == ic) continue;
                        if (InTriangle(polygon[other], a, b, c)) { contains = true; break; }
                    }
                    if (contains) continue;
                    triangles.Add(ia); triangles.Add(ib); triangles.Add(ic);
                    order.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            if (order.Count == 3) { triangles.Add(order[0]); triangles.Add(order[1]); triangles.Add(order[2]); }
        }

        private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            var negative = d1 < 0 || d2 < 0 || d3 < 0;
            var positive = d1 > 0 || d2 > 0 || d3 > 0;
            return !(negative && positive);
        }
    }

    // Builds the visible room: translucent walls with their openings cut out, the floor, and edge lines.
    public sealed class RoomShellMesh
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<int> indices = new();
        private readonly List<Vector2> path = new();
        private readonly List<float> distances = new();
        private readonly List<float> uBreaks = new();
        private readonly List<float> vBreaks = new();

        public readonly List<List<Vector3>> Lines = new();

        public void Build(Mesh walls, Mesh floor, IReadOnlyList<Vector2> corners, IReadOnlyList<float> bulges,
            bool closed, float height, IReadOnlyList<WallHole> holes)
        {
            Lines.Clear();
            walls.Clear();
            floor.Clear();
            if (corners.Count < 2) return;
            vertices.Clear();
            indices.Clear();
            var outline = new List<Vector2>();
            var wallCount = closed ? corners.Count : corners.Count - 1;
            var floorLine = new List<Vector3>();
            var ceilingLine = new List<Vector3>();
            for (var w = 0; w < wallCount; w++)
            {
                path.Clear();
                RoomGeometry.SampleWall(corners[w], corners[(w + 1) % corners.Count], bulges[w], path);
                RoomGeometry.Cumulative(path, distances);
                var length = distances[^1];
                for (var i = w == 0 ? 0 : 1; i < path.Count; i++)
                {
                    floorLine.Add(new Vector3(path[i].x, 0, path[i].y));
                    ceilingLine.Add(new Vector3(path[i].x, height, path[i].y));
                }
                for (var i = 0; i < path.Count - 1; i++) outline.Add(path[i]);

                uBreaks.Clear();
                uBreaks.AddRange(distances);
                vBreaks.Clear();
                vBreaks.Add(0);
                vBreaks.Add(height);
                foreach (var hole in holes)
                {
                    if (hole.wall != w) continue;
                    uBreaks.Add(Mathf.Clamp(hole.u0, 0, length));
                    uBreaks.Add(Mathf.Clamp(hole.u1, 0, length));
                    vBreaks.Add(Mathf.Clamp(hole.v0, 0, height));
                    vBreaks.Add(Mathf.Clamp(hole.v1, 0, height));
                    AddHoleLines(hole, height);
                }
                uBreaks.Sort();
                vBreaks.Sort();
                for (var i = 0; i < uBreaks.Count - 1; i++)
                {
                    float u0 = uBreaks[i], u1 = uBreaks[i + 1];
                    if (u1 - u0 < 1e-4f) continue;
                    var a = RoomGeometry.PointAlong(path, distances, u0);
                    var b = RoomGeometry.PointAlong(path, distances, u1);
                    var runStart = -1f;
                    for (var j = 0; j < vBreaks.Count - 1; j++)
                    {
                        float v0 = vBreaks[j], v1 = vBreaks[j + 1];
                        if (v1 - v0 < 1e-4f) continue;
                        var open = InHole(holes, w, (u0 + u1) * 0.5f, (v0 + v1) * 0.5f);
                        if (!open && runStart < 0) runStart = v0;
                        if (open && runStart >= 0) { Quad(a, b, runStart, v0); runStart = -1; }
                    }
                    if (runStart >= 0) Quad(a, b, runStart, height);
                }
            }
            if (closed) { floorLine.Add(floorLine[0]); ceilingLine.Add(ceilingLine[0]); }
            Lines.Add(floorLine);
            Lines.Add(ceilingLine);
            for (var i = 0; i < corners.Count; i++)
                Lines.Add(new List<Vector3> { new(corners[i].x, 0, corners[i].y), new(corners[i].x, height, corners[i].y) });
            walls.SetVertices(vertices);
            walls.SetTriangles(indices, 0);
            walls.RecalculateBounds();

            if (!closed || outline.Count < 3) return;
            var triangles = new List<int>();
            RoomGeometry.Triangulate(outline, triangles);
            var floorVertices = new List<Vector3>(outline.Count);
            foreach (var point in outline) floorVertices.Add(new Vector3(point.x, 0.001f, point.y));
            floor.SetVertices(floorVertices);
            floor.SetTriangles(triangles, 0);
            floor.RecalculateBounds();
        }

        private void AddHoleLines(WallHole hole, float height)
        {
            var bottom = new List<Vector3>();
            var top = new List<Vector3>();
            float v0 = Mathf.Clamp(hole.v0, 0, height), v1 = Mathf.Clamp(hole.v1, 0, height);
            var steps = Mathf.Max(1, Mathf.CeilToInt((hole.u1 - hole.u0) / 0.1f));
            for (var i = 0; i <= steps; i++)
            {
                var p = RoomGeometry.PointAlong(path, distances, Mathf.Lerp(hole.u0, hole.u1, (float)i / steps));
                bottom.Add(new Vector3(p.x, v0, p.y));
                top.Insert(0, new Vector3(p.x, v1, p.y));
            }
            bottom.AddRange(top);
            bottom.Add(bottom[0]);
            Lines.Add(bottom);
        }

        private static bool InHole(IReadOnlyList<WallHole> holes, int wall, float u, float v)
        {
            foreach (var hole in holes)
                if (hole.wall == wall && u > hole.u0 && u < hole.u1 && v > hole.v0 && v < hole.v1) return true;
            return false;
        }

        private void Quad(Vector2 a, Vector2 b, float v0, float v1)
        {
            var start = vertices.Count;
            vertices.Add(new Vector3(a.x, v0, a.y));
            vertices.Add(new Vector3(b.x, v0, b.y));
            vertices.Add(new Vector3(b.x, v1, b.y));
            vertices.Add(new Vector3(a.x, v1, a.y));
            indices.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }
    }
}
