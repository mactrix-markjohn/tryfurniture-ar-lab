using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace TryFurniture
{
    // Kinds of surface in the room model; each gets its own material.
    public enum Surface { WallInside, WallOutside, WallTop, Skirting, Frame, Glass, Floor }

    // Turns a saved room shell into a finished-looking 3D model: a textured floor, walls with real
    // thickness (following curves) and dark cut tops, skirting boards, door and window frames,
    // window glass, and openings cut through. The traced line is the inside face of each wall.
    public static class RoomModel
    {
        private const float SkirtingHeight = 0.08f, SkirtingDepth = 0.012f, CasingWidth = 0.07f, CasingDepth = 0.018f;

        public sealed class Part
        {
            public string name, room;
            public RoomShell shell;
            public RoomWall wall;
            public bool floor;
            public FloorStyle floorStyle;
            public Texture2D shading; // floor only: darkening near walls, on the second UV set
            public readonly List<Vector3> vertices = new();
            public readonly List<Vector3> normals = new();
            public readonly List<Vector2> uvs = new();  // metres; materials scale them to each texture's repeat
            public readonly List<Vector2> uvs2 = new(); // floor: shading map; inside walls: (distance to corner, height)
            public readonly SortedDictionary<Surface, List<int>> surfaces = new();
            public Vector2 middle, outward; // wall only: inside-face midpoint and outward direction
            public float length, height;
            public bool curved;
            public List<Vector2> outline;   // floor only
            public Vector2 shadingMin;
            public float shadingSize;

            public List<int> Indices(Surface surface)
            {
                if (!surfaces.TryGetValue(surface, out var list)) surfaces[surface] = list = new List<int>();
                return list;
            }

            public Mesh ToMesh(out Surface[] order)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetUVs(1, uvs2);
                order = surfaces.Keys.ToArray();
                mesh.subMeshCount = order.Length;
                for (var i = 0; i < order.Length; i++) mesh.SetTriangles(surfaces[order[i]], i);
                mesh.RecalculateBounds();
                return mesh;
            }

            // A flat quad facing `normal`. uA/uB (distance along the wall) feed corner shading on inside walls.
            public void Quad(Surface surface, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float uA = -1, float uB = -1, float wallLength = 0)
            {
                var start = vertices.Count;
                var flat = Mathf.Abs(normal.y) > 0.5f;
                var right = flat ? Vector3.right : Vector3.Cross(Vector3.up, normal).normalized;
                var cornerA = uA >= 0 ? Mathf.Min(uA, wallLength - uA) : 99;
                var cornerB = uB >= 0 ? Mathf.Min(uB, wallLength - uB) : 99;
                foreach (var (p, corner) in new[] { (a, cornerA), (b, cornerB), (c, cornerB), (d, cornerA) })
                {
                    vertices.Add(p);
                    normals.Add(normal);
                    uvs.Add(flat ? new Vector2(p.x, p.z) : new Vector2(Vector3.Dot(p, right), p.y));
                    uvs2.Add(new Vector2(corner, p.y));
                }
                // Unity treats a triangle as facing the side its cross product points to.
                var indices = Indices(surface);
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) >= 0)
                    indices.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                else
                    indices.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }
        }

        public static List<Part> Build(RoomShell shell, FloorStyle mainFloor = FloorStyle.Oak)
        {
            var corners = new Dictionary<string, Vector2>();
            foreach (var corner in shell.corners) corners[corner.id] = new Vector2(corner.x, corner.z);
            var count = shell.walls.Length;

            // Closed inside outline, made of each wall's sample points.
            var outline = new List<Vector2>();
            var wallStart = new int[count + 1];
            var samples = new List<Vector2>();
            for (var w = 0; w < count; w++)
            {
                var wall = shell.walls[w];
                samples.Clear();
                RoomGeometry.SampleWall(corners[wall.from], corners[wall.to], wall.bulge, samples);
                wallStart[w] = outline.Count;
                for (var i = 0; i < samples.Count - 1; i++) outline.Add(samples[i]);
            }
            wallStart[count] = outline.Count;
            var n = outline.Count;
            var inside = RoomGeometry.SignedArea(outline) > 0 ? 1f : -1f;
            Vector2 Outward(Vector2 a, Vector2 b) => -inside * RoomGeometry.Left(a, b);

            // Outside face points: each inside point pushed out by the wall thickness, mitred at corners.
            var outer = new Vector2[n];
            var owner = new int[n];
            for (var w = 0; w < count; w++)
                for (var i = wallStart[w]; i < wallStart[w + 1]; i++) owner[i] = w;
            for (var i = 0; i < n; i++)
            {
                var previous = outline[(i - 1 + n) % n];
                var point = outline[i];
                var next = outline[(i + 1) % n];
                var n0 = Outward(previous, point);
                var n1 = Outward(point, next);
                var thickness = Mathf.Max(Thickness(shell.walls[owner[(i - 1 + n) % n]]), Thickness(shell.walls[owner[i]]));
                var miter = n0 + n1;
                if (miter.sqrMagnitude < 1e-4f) { outer[i] = point + n1 * thickness; continue; }
                miter.Normalize();
                outer[i] = point + miter * Mathf.Min(thickness / Mathf.Max(Vector2.Dot(miter, n1), 0.25f), thickness * 4);
            }

            var parts = new List<Part> { Floor(shell, outline, RoomTextures.ResolveFloor(shell, mainFloor)) };

            var inner = new List<Vector2>();
            var outerPath = new List<Vector2>();
            var distances = new List<float>();
            var uBreaks = new List<float>();
            var vBreaks = new List<float>();
            var holes = new List<(WallHole hole, string type)>();
            for (var w = 0; w < count; w++)
            {
                var wall = shell.walls[w];
                var height = wall.height > 0 ? wall.height : shell.height;
                inner.Clear();
                outerPath.Clear();
                for (var i = wallStart[w]; i <= wallStart[w + 1]; i++)
                {
                    inner.Add(outline[i % n]);
                    outerPath.Add(outer[i % n]);
                }
                RoomGeometry.Cumulative(inner, distances);
                var length = distances[^1];
                var part = new Part
                {
                    shell = shell, wall = wall, name = "Wall " + (w + 1), length = length, height = height, curved = Mathf.Abs(wall.bulge) > 1e-3f,
                    middle = RoomGeometry.PointAlong(inner, distances, length / 2)
                };
                var middleSegment = SegmentAt(distances, length / 2);
                part.outward = Outward(inner[middleSegment], inner[middleSegment + 1]);

                holes.Clear();
                foreach (var opening in shell.openings ?? Array.Empty<RoomOpening>())
                {
                    if (opening.wall != wall.id) continue;
                    float u0 = Mathf.Clamp(opening.offset - opening.width / 2, 0, length), u1 = Mathf.Clamp(opening.offset + opening.width / 2, 0, length);
                    float v0 = Mathf.Clamp(opening.sill, 0, height), v1 = Mathf.Clamp(opening.sill + opening.height, 0, height);
                    if (u1 - u0 > 0.05f && v1 - v0 > 0.05f) holes.Add((new WallHole { wall = w, u0 = u0, u1 = u1, v0 = v0, v1 = v1 }, opening.type));
                }
                uBreaks.Clear();
                uBreaks.AddRange(distances);
                vBreaks.Clear();
                vBreaks.Add(0);
                vBreaks.Add(height);
                foreach (var (hole, _) in holes) { uBreaks.Add(hole.u0); uBreaks.Add(hole.u1); vBreaks.Add(hole.v0); vBreaks.Add(hole.v1); }
                uBreaks.Sort();
                vBreaks.Sort();

                for (var i = 0; i < uBreaks.Count - 1; i++)
                {
                    float u0 = uBreaks[i], u1 = uBreaks[i + 1];
                    if (u1 - u0 < 1e-4f) continue;
                    var k = SegmentAt(distances, (u0 + u1) / 2);
                    var a = Along(inner, distances, k, u0);
                    var b = Along(inner, distances, k, u1);
                    var aOut = Along(outerPath, distances, k, u0);
                    var bOut = Along(outerPath, distances, k, u1);
                    var outward2 = Outward(inner[k], inner[k + 1]);
                    var outward = new Vector3(outward2.x, 0, outward2.y);
                    var runStart = -1f;
                    for (var j = 0; j < vBreaks.Count - 1; j++)
                    {
                        float v0 = vBreaks[j], v1 = vBreaks[j + 1];
                        if (v1 - v0 < 1e-4f) continue;
                        var open = InHole(holes, (u0 + u1) / 2, (v0 + v1) / 2);
                        if (!open && runStart < 0) runStart = v0;
                        if (open && runStart >= 0) { Run(runStart, v0); runStart = -1; }
                    }
                    if (runStart >= 0) Run(runStart, height);

                    void Run(float bottom, float top)
                    {
                        part.Quad(Surface.WallInside, P(a, bottom), P(b, bottom), P(b, top), P(a, top), -outward, u0, u1, length);
                        part.Quad(Surface.WallOutside, P(aOut, bottom), P(bOut, bottom), P(bOut, top), P(aOut, top), outward);
                        // The cut top of the wall is dark; a window sill top and a door head underside are plaster.
                        var cap = top >= height - 1e-3f ? Surface.WallTop : Surface.WallInside;
                        part.Quad(cap, P(a, top), P(b, top), P(bOut, top), P(aOut, top), Vector3.up);
                        if (bottom > 1e-3f) part.Quad(Surface.WallInside, P(a, bottom), P(b, bottom), P(bOut, bottom), P(aOut, bottom), Vector3.down);
                        if (bottom <= 1e-3f && top >= SkirtingHeight)
                        {
                            var offset = -outward2 * SkirtingDepth;
                            Vector2 sa = a + offset, sb = b + offset;
                            part.Quad(Surface.Skirting, P(sa, 0), P(sb, 0), P(sb, SkirtingHeight), P(sa, SkirtingHeight), -outward);
                            part.Quad(Surface.Skirting, P(a, SkirtingHeight), P(b, SkirtingHeight), P(sb, SkirtingHeight), P(sa, SkirtingHeight), Vector3.up);
                        }
                    }
                }

                foreach (var (hole, type) in holes)
                {
                    // Reveals: the sides of each opening, through the wall's thickness.
                    foreach (var (u, sign) in new[] { (hole.u0, 1f), (hole.u1, -1f) })
                    {
                        if (u <= 1e-3f || u >= length - 1e-3f) continue;
                        var k = SegmentAt(distances, u);
                        var p = Along(inner, distances, k, u);
                        var q = Along(outerPath, distances, k, u);
                        var tangent = (inner[k + 1] - inner[k]).normalized * sign;
                        part.Quad(Surface.WallInside, P(p, hole.v0), P(q, hole.v0), P(q, hole.v1), P(p, hole.v1), new Vector3(tangent.x, 0, tangent.y));
                    }
                    if (type == "opening") continue; // archways are plain plaster
                    // Frame (casing) around doors and windows, on the room side.
                    Casing(hole.u0 - CasingWidth, hole.u0, hole.v0, hole.v1 + CasingWidth, CasingDepth);
                    Casing(hole.u1, hole.u1 + CasingWidth, hole.v0, hole.v1 + CasingWidth, CasingDepth);
                    Casing(hole.u0 - CasingWidth, hole.u1 + CasingWidth, hole.v1, hole.v1 + CasingWidth, CasingDepth);
                    if (type != "window") continue;
                    Casing(hole.u0 - CasingWidth, hole.u1 + CasingWidth, hole.v0 - 0.035f, hole.v0, 0.045f); // sill board
                    // Glass, set in the middle of the wall, following curved walls.
                    var stops = new List<float> { hole.u0 };
                    stops.AddRange(distances.Where(d => d > hole.u0 + 1e-3f && d < hole.u1 - 1e-3f));
                    stops.Add(hole.u1);
                    for (var s = 0; s < stops.Count - 1; s++)
                    {
                        var k = SegmentAt(distances, (stops[s] + stops[s + 1]) / 2);
                        var g0 = Vector2.Lerp(Along(inner, distances, k, stops[s]), Along(outerPath, distances, k, stops[s]), 0.5f);
                        var g1 = Vector2.Lerp(Along(inner, distances, k, stops[s + 1]), Along(outerPath, distances, k, stops[s + 1]), 0.5f);
                        var normal2 = Outward(inner[k], inner[k + 1]);
                        var normal = new Vector3(normal2.x, 0, normal2.y);
                        part.Quad(Surface.Glass, P(g0, hole.v0), P(g1, hole.v0), P(g1, hole.v1), P(g0, hole.v1), -normal);
                        part.Quad(Surface.Glass, P(g0, hole.v0), P(g1, hole.v0), P(g1, hole.v1), P(g0, hole.v1), normal);
                    }
                }
                parts.Add(part);

                // A board standing proud of the inside face, between ua and ub along the wall and va and vb up it.
                void Casing(float ua, float ub, float va, float vb, float depth)
                {
                    ua = Mathf.Clamp(ua, 0, length); ub = Mathf.Clamp(ub, 0, length);
                    va = Mathf.Clamp(va, 0, height); vb = Mathf.Clamp(vb, 0, height);
                    if (ub - ua < 0.01f || vb - va < 0.01f) return;
                    var pa = Along(inner, distances, SegmentAt(distances, ua), ua);
                    var pb = Along(inner, distances, SegmentAt(distances, ub), ub);
                    if ((pb - pa).sqrMagnitude < 1e-6f) return;
                    var inward2 = -Outward(pa, pb);
                    var off = new Vector3(inward2.x, 0, inward2.y) * depth;
                    var along = new Vector3(pb.x - pa.x, 0, pb.y - pa.y).normalized;
                    Vector3 A = P(pa, va), B = P(pb, va), C = P(pb, vb), D = P(pa, vb);
                    part.Quad(Surface.Frame, A + off, B + off, C + off, D + off, off.normalized);
                    part.Quad(Surface.Frame, D, C, C + off, D + off, Vector3.up);
                    part.Quad(Surface.Frame, A, B, B + off, A + off, Vector3.down);
                    part.Quad(Surface.Frame, A, D, D + off, A + off, -along);
                    part.Quad(Surface.Frame, B, C, C + off, B + off, along);
                }
            }
            return parts;
        }

        private static Part Floor(RoomShell shell, List<Vector2> outline, FloorStyle style)
        {
            var floor = new Part { shell = shell, name = "Floor", floor = true, floorStyle = style, outline = new List<Vector2>(outline) };
            Vector2 min = outline[0], max = outline[0];
            foreach (var p in outline) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            floor.shadingSize = Mathf.Max(max.x - min.x, max.y - min.y) + 0.2f;
            floor.shadingMin = (min + max) / 2 - Vector2.one * floor.shadingSize / 2;
            var triangles = new List<int>();
            RoomGeometry.Triangulate(outline, triangles);
            var indices = floor.Indices(Surface.Floor);
            for (var i = 0; i + 2 < triangles.Count; i += 3)
            {
                var start = floor.vertices.Count;
                for (var k = 0; k < 3; k++)
                {
                    var p = outline[triangles[i + k]];
                    floor.vertices.Add(new Vector3(p.x, 0, p.y));
                    floor.normals.Add(Vector3.up);
                    floor.uvs.Add(p);
                    floor.uvs2.Add((p - floor.shadingMin) / floor.shadingSize);
                }
                Vector3 a = floor.vertices[start], b = floor.vertices[start + 1], c = floor.vertices[start + 2];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), Vector3.up) >= 0) indices.AddRange(new[] { start, start + 1, start + 2 });
                else indices.AddRange(new[] { start, start + 2, start + 1 });
            }
            return floor;
        }

        private static float Thickness(RoomWall wall) => Mathf.Clamp(wall.thickness > 0 ? wall.thickness : 0.12f, 0.05f, 0.6f);
        private static Vector3 P(Vector2 point, float y) => new(point.x, y, point.y);

        private static int SegmentAt(List<float> distances, float u)
        {
            for (var k = 0; k < distances.Count - 2; k++)
                if (u < distances[k + 1]) return k;
            return distances.Count - 2;
        }

        private static Vector2 Along(List<Vector2> path, List<float> distances, int k, float u)
        {
            var span = distances[k + 1] - distances[k];
            return Vector2.LerpUnclamped(path[k], path[k + 1], span > 1e-6f ? (u - distances[k]) / span : 0);
        }

        private static bool InHole(List<(WallHole hole, string type)> holes, float u, float v)
        {
            foreach (var (hole, _) in holes)
                if (u > hole.u0 && u < hole.u1 && v > hole.v0 && v < hole.v1) return true;
            return false;
        }

        // ---------- Colours and finishes, shared by the phone viewer and the GLB ----------

        public static Color Colour(Surface surface) => surface switch
        {
            Surface.WallInside => new Color(0.95f, 0.94f, 0.91f),
            Surface.WallOutside => new Color(0.86f, 0.85f, 0.82f),
            Surface.WallTop => new Color(0.27f, 0.26f, 0.25f),
            Surface.Skirting => new Color(0.98f, 0.98f, 0.97f),
            Surface.Frame => new Color(0.97f, 0.97f, 0.96f),
            Surface.Glass => new Color(0.74f, 0.86f, 0.93f, 0.3f),
            _ => Color.white
        };

        public static float Roughness(Surface surface, FloorStyle floor) => surface switch
        {
            Surface.Floor => floor == FloorStyle.Marble ? 0.2f : 0.55f,
            Surface.Skirting or Surface.Frame => 0.45f,
            Surface.Glass => 0.05f,
            _ => 0.9f
        };

        // ---------- GLB (binary glTF 2.0) export, for the web ----------

        // glTF is right-handed; Unity is left-handed. Mirror x and flip the triangle order,
        // matching the marketplace's own exporter. The home plan (exact measurements) goes in the scene's extras.
        public static byte[] ToGlb(string name, string extrasJson, List<Part> parts)
        {
            var binary = new MemoryStream();
            var writer = new BinaryWriter(binary);
            var views = new List<string>();
            var accessors = new List<string>();
            var meshes = new List<string>();
            var nodes = new List<string>();
            var images = new List<string>();
            var textures = new List<string>();
            var materials = new List<string>();
            var surfaceMaterial = new Dictionary<Surface, int>();
            var floorTextures = new Dictionary<FloorStyle, int>();
            var wallTextures = new Dictionary<WallFinish, int>();
            var wallMaterials = new Dictionary<string, int>();
            static string Repeat(float metres) => $",\"extensions\":{{\"KHR_texture_transform\":{{\"scale\":[{F(1 / metres)},{F(1 / metres)}]}}}}";

            void Align() { while (binary.Position % 4 != 0) writer.Write((byte)0); }

            int View(int byteOffset, int byteLength, int target = 0)
            {
                views.Add(target == 0
                    ? $"{{\"buffer\":0,\"byteOffset\":{byteOffset},\"byteLength\":{byteLength}}}"
                    : $"{{\"buffer\":0,\"byteOffset\":{byteOffset},\"byteLength\":{byteLength},\"target\":{target}}}");
                return views.Count - 1;
            }

            int Texture(byte[] bytes, string mime, int sampler)
            {
                Align();
                var offset = (int)binary.Position;
                writer.Write(bytes);
                images.Add($"{{\"bufferView\":{View(offset, bytes.Length)},\"mimeType\":\"{mime}\"}}");
                textures.Add($"{{\"sampler\":{sampler},\"source\":{images.Count - 1}}}");
                return textures.Count - 1;
            }

            int SurfaceMaterial(Surface surface)
            {
                if (surfaceMaterial.TryGetValue(surface, out var index)) return index;
                var colour = Colour(surface);
                var linear = colour.linear;
                var extra = surface == Surface.Glass ? ",\"alphaMode\":\"BLEND\",\"doubleSided\":true" : "";
                materials.Add($"{{\"name\":\"{surface}\",\"pbrMetallicRoughness\":{{\"baseColorFactor\":[{F(linear.r)},{F(linear.g)},{F(linear.b)},{F(colour.a)}]," +
                    $"\"metallicFactor\":0,\"roughnessFactor\":{F(Roughness(surface, FloorStyle.Oak))}}}{extra}}}");
                return surfaceMaterial[surface] = materials.Count - 1;
            }

            int FloorMaterial(Part part)
            {
                if (!floorTextures.TryGetValue(part.floorStyle, out var colourTexture))
                    floorTextures[part.floorStyle] = colourTexture = Texture(RoomTextures.Floor(part.floorStyle).EncodeToJPG(88), "image/jpeg", 0);
                var occlusion = part.shading ? $",\"occlusionTexture\":{{\"index\":{Texture(part.shading.EncodeToPNG(), "image/png", 1)},\"texCoord\":1}}" : "";
                materials.Add($"{{\"name\":{Q((part.room ?? "") + " floor")},\"pbrMetallicRoughness\":{{\"baseColorTexture\":{{\"index\":{colourTexture}{Repeat(RoomTextures.TileSize(part.floorStyle))}}}," +
                    $"\"metallicFactor\":0,\"roughnessFactor\":{F(RoomTextures.Roughness(part.floorStyle))}}}{occlusion}}}");
                return materials.Count - 1;
            }

            // Inside walls take their own or their room's finish and colour; walls with the same look share a material.
            int WallMaterial(Part part)
            {
                var finish = RoomTextures.ResolveWalls(part.shell, part.wall);
                var colour = RoomTextures.ResolveWallColour(part.shell, part.wall);
                var key = finish + ColorUtility.ToHtmlStringRGB(colour);
                if (wallMaterials.TryGetValue(key, out var index)) return index;
                var texture = "";
                if (finish != WallFinish.Paint)
                {
                    if (!wallTextures.TryGetValue(finish, out var wallTexture))
                        wallTextures[finish] = wallTexture = Texture(RoomTextures.Wall(finish).EncodeToJPG(88), "image/jpeg", 0);
                    texture = $"\"baseColorTexture\":{{\"index\":{wallTexture}{Repeat(RoomTextures.TileSize(finish))}}},";
                }
                var linear = colour.linear;
                materials.Add($"{{\"name\":{Q($"Walls {RoomTextures.Label(finish)} #{ColorUtility.ToHtmlStringRGB(colour)}")},\"pbrMetallicRoughness\":{{{texture}" +
                    $"\"baseColorFactor\":[{F(linear.r)},{F(linear.g)},{F(linear.b)},1],\"metallicFactor\":0,\"roughnessFactor\":0.9}}}}");
                return wallMaterials[key] = materials.Count - 1;
            }

            foreach (var part in parts)
            {
                if (part.surfaces.Count == 0) continue;
                var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                var max = -min;
                Align();
                var offset = (int)binary.Position;
                foreach (var v in part.vertices)
                {
                    var p = new Vector3(-v.x, v.y, v.z);
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                    writer.Write(p.x); writer.Write(p.y); writer.Write(p.z);
                }
                var positions = View(offset, part.vertices.Count * 12, 34962);
                offset = (int)binary.Position;
                foreach (var v in part.normals) { writer.Write(-v.x); writer.Write(v.y); writer.Write(v.z); }
                var normals = View(offset, part.normals.Count * 12, 34962);
                offset = (int)binary.Position;
                foreach (var uv in part.uvs) { writer.Write(uv.x); writer.Write(1 - uv.y); }
                var uv0 = View(offset, part.uvs.Count * 8, 34962);
                offset = (int)binary.Position;
                foreach (var uv in part.uvs2) { writer.Write(uv.x); writer.Write(1 - uv.y); }
                var uv1 = View(offset, part.uvs2.Count * 8, 34962);

                var count = part.vertices.Count;
                accessors.Add($"{{\"bufferView\":{positions},\"componentType\":5126,\"count\":{count},\"type\":\"VEC3\",\"min\":[{F(min.x)},{F(min.y)},{F(min.z)}],\"max\":[{F(max.x)},{F(max.y)},{F(max.z)}]}}");
                var positionAccessor = accessors.Count - 1;
                accessors.Add($"{{\"bufferView\":{normals},\"componentType\":5126,\"count\":{count},\"type\":\"VEC3\"}}");
                var normalAccessor = accessors.Count - 1;
                accessors.Add($"{{\"bufferView\":{uv0},\"componentType\":5126,\"count\":{count},\"type\":\"VEC2\"}}");
                var uv0Accessor = accessors.Count - 1;
                accessors.Add($"{{\"bufferView\":{uv1},\"componentType\":5126,\"count\":{count},\"type\":\"VEC2\"}}");
                var uv1Accessor = accessors.Count - 1;

                var primitives = new List<string>();
                foreach (var (surface, indices) in part.surfaces)
                {
                    offset = (int)binary.Position;
                    for (var i = 0; i < indices.Count; i += 3)
                    {
                        writer.Write((uint)indices[i]);
                        writer.Write((uint)indices[i + 2]);
                        writer.Write((uint)indices[i + 1]);
                    }
                    accessors.Add($"{{\"bufferView\":{View(offset, indices.Count * 4, 34963)},\"componentType\":5125,\"count\":{indices.Count},\"type\":\"SCALAR\"}}");
                    var material = surface == Surface.Floor ? FloorMaterial(part) : surface == Surface.WallInside ? WallMaterial(part) : SurfaceMaterial(surface);
                    primitives.Add($"{{\"attributes\":{{\"POSITION\":{positionAccessor},\"NORMAL\":{normalAccessor},\"TEXCOORD_0\":{uv0Accessor},\"TEXCOORD_1\":{uv1Accessor}}}," +
                        $"\"indices\":{accessors.Count - 1},\"material\":{material}}}");
                }
                meshes.Add($"{{\"name\":{Q(part.name)},\"primitives\":[{string.Join(",", primitives)}]}}");
                nodes.Add($"{{\"name\":{Q(part.name)},\"mesh\":{meshes.Count - 1}}}");
            }
            Align();

            var json = new StringBuilder();
            json.Append("{\"asset\":{\"version\":\"2.0\",\"generator\":\"TryFurniture room trace\"},");
            if (textures.Count > 0) json.Append("\"extensionsUsed\":[\"KHR_texture_transform\"],");
            json.Append("\"scene\":0,\"scenes\":[{\"name\":").Append(Q(name)).Append(",\"nodes\":[")
                .Append(string.Join(",", Enumerable.Range(0, nodes.Count))).Append("],\"extras\":").Append(extrasJson).Append("}],");
            json.Append("\"nodes\":[").Append(string.Join(",", nodes)).Append("],");
            json.Append("\"meshes\":[").Append(string.Join(",", meshes)).Append("],");
            json.Append("\"materials\":[").Append(string.Join(",", materials)).Append("],");
            if (textures.Count > 0)
            {
                json.Append("\"samplers\":[{\"magFilter\":9729,\"minFilter\":9987,\"wrapS\":10497,\"wrapT\":10497},{\"magFilter\":9729,\"minFilter\":9729,\"wrapS\":33071,\"wrapT\":33071}],");
                json.Append("\"images\":[").Append(string.Join(",", images)).Append("],");
                json.Append("\"textures\":[").Append(string.Join(",", textures)).Append("],");
            }
            json.Append("\"accessors\":[").Append(string.Join(",", accessors)).Append("],");
            json.Append("\"bufferViews\":[").Append(string.Join(",", views)).Append("],");
            json.Append("\"buffers\":[{\"byteLength\":").Append(binary.Length).Append("}]}");

            var jsonBytes = Encoding.UTF8.GetBytes(json.ToString());
            var jsonLength = (jsonBytes.Length + 3) & ~3;
            var binLength = (int)binary.Length;
            var output = new MemoryStream();
            var glb = new BinaryWriter(output);
            glb.Write(0x46546C67u); // "glTF"
            glb.Write(2u);
            glb.Write((uint)(12 + 8 + jsonLength + 8 + binLength));
            glb.Write((uint)jsonLength);
            glb.Write(0x4E4F534Au); // "JSON"
            glb.Write(jsonBytes);
            for (var i = jsonBytes.Length; i < jsonLength; i++) glb.Write((byte)0x20);
            glb.Write((uint)binLength);
            glb.Write(0x004E4942u); // "BIN\0"
            glb.Write(binary.ToArray());
            return output.ToArray();
        }

        private static string F(float value) => value.ToString("0.#####", CultureInfo.InvariantCulture);

        private static string Q(string text)
        {
            var escaped = new StringBuilder("\"");
            foreach (var c in text ?? "")
            {
                if (c == '"' || c == '\\') escaped.Append('\\').Append(c);
                else if (c < 0x20) escaped.Append("\\u").Append(((int)c).ToString("x4"));
                else escaped.Append(c);
            }
            return escaped.Append('"').ToString();
        }
    }
}
