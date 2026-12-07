using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using UnityEngine.UIElements;

namespace TryFurniture
{
    // 3D viewer for a saved room: orbit, zoom and pan around the model on the phone screen.
    // Walls between the camera and the room are hidden (a dollhouse cutaway) so the inside stays visible.
    public sealed partial class RoomDesigner
    {
        private const int ViewerLayer = 31;

        private readonly List<(RoomModel.Part part, Renderer renderer, Collider collider)> viewerWalls = new();
        private readonly List<Label> viewerLabels = new();
        private readonly List<(Vector2 centre, string name)> viewerRooms = new();
        private bool viewing, viewerDragging;
        private Camera viewerCamera;
        private Transform viewerRoot;
        private VisualElement viewerOverlay;
        private Vector3 viewerTarget;
        private float viewerYaw, viewerPitch, viewerDistance, viewerFit, viewerPinch;
        private Vector2 viewerMid, viewerMouse;
        private readonly Dictionary<Surface, Material> viewerMaterials = new();
        private readonly List<Object> viewerOwned = new();
        private Shader viewerShader, viewerGlassShader;
        private HomePlan viewerPlan;

        private Material SurfaceMaterial(Surface surface)
        {
            if (viewerMaterials.TryGetValue(surface, out var material) && material) return material;
            var colour = RoomModel.Colour(surface);
            material = new Material(surface == Surface.Glass ? viewerGlassShader : viewerShader) { name = surface.ToString(), color = colour };
            if (surface == Surface.WallInside) material.SetFloat("_WallShade", 1);
            if (surface is Surface.Skirting or Surface.Frame) material.SetFloat("_Gloss", 0.4f);
            return viewerMaterials[surface] = material;
        }

        private void OpenViewer(HomePlan plan, bool keepCamera = false)
        {
            CloseViewerObjects();
            viewerShader ??= Resources.Load<Shader>("RoomTrace/RoomModel");
            viewerGlassShader ??= Resources.Load<Shader>("RoomTrace/RoomGlass");
            if (!viewerShader || !viewerGlassShader) { ShowHome("TryFurniture could not load its 3D room shaders."); return; }
            viewerPlan = plan;
            var parts = BuildPlanParts(plan);
            SaveRoomModel(plan, parts);
            viewerRooms.Clear();
            if (plan.rooms.Length > 1)
                foreach (var shell in plan.rooms) viewerRooms.Add((Centre(shell), shell.name));
            viewerRoot = new GameObject("Room model").transform;
            var bounds = new Bounds();
            var first = true;
            foreach (var part in parts)
            {
                var item = new GameObject(part.name) { layer = ViewerLayer };
                item.transform.SetParent(viewerRoot, false);
                var mesh = part.ToMesh(out var order);
                viewerOwned.Add(mesh);
                item.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = item.AddComponent<MeshRenderer>();
                var materials = new Material[order.Length];
                Material look = null;
                for (var i = 0; i < order.Length; i++)
                {
                    if (order[i] is not (Surface.Floor or Surface.WallInside)) { materials[i] = SurfaceMaterial(order[i]); continue; }
                    // Each wall's inside face and each floor gets its own material, so finishes can change one at a time.
                    look = new Material(viewerShader) { name = part.name, color = Color.white };
                    if (order[i] == Surface.Floor)
                    {
                        look.SetTexture("_ShadeTex", part.shading);
                        viewerOwned.Add(part.shading);
                    }
                    else look.SetFloat("_WallShade", 1);
                    viewerOwned.Add(look);
                    materials[i] = look;
                }
                renderer.sharedMaterials = materials;
                var collider = item.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                viewerLooks.Add((part, look, collider));
                if (!part.floor) viewerWalls.Add((part, renderer, collider));
                if (first) { bounds = mesh.bounds; first = false; }
                else bounds.Encapsulate(mesh.bounds);
            }
            AddGroundShadow(bounds);
            ApplyLooks();

            if (!viewerCamera)
            {
                viewerCamera = new GameObject("Room viewer camera").AddComponent<Camera>();
                viewerCamera.clearFlags = CameraClearFlags.SolidColor;
                viewerCamera.backgroundColor = new Color(0.93f, 0.92f, 0.9f);
                viewerCamera.cullingMask = 1 << ViewerLayer;
                viewerCamera.nearClipPlane = 0.05f;
                viewerCamera.farClipPlane = 300;
                viewerCamera.fieldOfView = 40;
                viewerCamera.allowMSAA = true;
            }
            if (roomCamera) roomCamera.cullingMask &= ~(1 << ViewerLayer);
            viewerCamera.depth = (roomCamera ? roomCamera.depth : 0) + 10;
            viewerCamera.gameObject.SetActive(true);

            var radius = Mathf.Max(bounds.extents.x, bounds.extents.z, 1);
            var vertical = viewerCamera.fieldOfView * Mathf.Deg2Rad / 2;
            var horizontal = Mathf.Atan(Mathf.Tan(vertical) * Mathf.Max(0.3f, (float)Screen.width / Screen.height));
            viewerFit = radius * 0.95f / Mathf.Sin(Mathf.Min(vertical, horizontal));
            if (!keepCamera)
            {
                viewerTarget = new Vector3(bounds.center.x, 0, bounds.center.z);
                viewerDistance = viewerFit;
                viewerYaw = 35;
                viewerPitch = 52;
            }
            viewing = true;
            ShowViewer(plan);
        }

        // A soft shadow under the home so it sits on the ground instead of floating.
        private void AddGroundShadow(Bounds bounds)
        {
            var size = Mathf.Max(bounds.size.x, bounds.size.z) * 1.6f + 1;
            var c = bounds.center;
            var mesh = new Mesh { name = "Ground shadow" };
            mesh.SetVertices(new List<Vector3>
            {
                new(c.x - size / 2, -0.004f, c.z - size / 2), new(c.x + size / 2, -0.004f, c.z - size / 2),
                new(c.x + size / 2, -0.004f, c.z + size / 2), new(c.x - size / 2, -0.004f, c.z + size / 2)
            });
            mesh.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            mesh.SetUVs(0, new List<Vector2> { new(0, 0), new(1, 0), new(1, 1), new(0, 1) });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            mesh.RecalculateBounds();
            var material = new Material(viewerGlassShader) { name = "Ground shadow", color = new Color(0.25f, 0.22f, 0.2f, 1) };
            material.SetTexture("_MainTex", RoomTextures.Ground());
            material.SetFloat("_Fresnel", 0);
            material.renderQueue = 2900;
            viewerOwned.Add(mesh);
            viewerOwned.Add(material);
            var item = new GameObject("Ground shadow") { layer = ViewerLayer };
            item.transform.SetParent(viewerRoot, false);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            item.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private void ShowViewer(HomePlan plan)
        {
            string summary;
            if (plan.rooms.Length == 1)
            {
                var shell = plan.rooms[0];
                var doors = 0;
                foreach (var opening in shell.openings) if (opening.type != "window") doors++;
                summary = $"{shell.walls.Length} walls · {shell.area:0.0} m² · {shell.height:0.00} m high · " +
                    $"{doors} door{(doors == 1 ? "" : "s")}/archway{(doors == 1 ? "" : "s")} · {shell.openings.Length - doors} window{(shell.openings.Length - doors == 1 ? "" : "s")}";
            }
            else summary = $"{plan.rooms.Length} rooms · {plan.area:0.0} m²";
            BuildChrome(plan.name, summary + "\nDrag to turn · Pinch to zoom · Two fingers to move");
            viewerOverlay = new VisualElement { pickingMode = PickingMode.Ignore };
            viewerOverlay.AddToClassList("trace-layer");
            viewerLabels.Clear();
            ui.Insert(0, viewerOverlay);
            var row = Row();
            row.Add(Button("Top view", () => { viewerPitch = 89; viewerYaw = 0; viewerDistance = viewerFit; }));
            row.Add(Button("3D view", () => { viewerPitch = 52; viewerYaw = 35; viewerDistance = viewerFit; }));
            row.Add(Button("Back", CloseViewer, true));
            var finish = Row();
            finish.Add(Button("Customise walls & floors", StartCustomise));
            if (planRooms.Count > 0 && plan.id == planId) back = () => ShowPlan();
            panel.Add(Label("3D model saved to Files › On My iPhone › TryFurniture › Rooms (GLB).", "hint"));
        }

        private System.Action back;

        private void CloseViewer()
        {
            CloseViewerObjects();
            var then = back;
            back = null;
            if (then != null) then();
            else ShowHome();
        }

        private void CloseViewerObjects()
        {
            viewing = false;
            viewerDragging = false;
            customising = false;
            viewerWalls.Clear();
            viewerLooks.Clear();
            if (viewerRoot) Destroy(viewerRoot.gameObject);
            viewerRoot = null;
            foreach (var owned in viewerOwned) if (owned) Destroy(owned);
            viewerOwned.Clear();
            if (viewerCamera) viewerCamera.gameObject.SetActive(false);
        }

        private void ViewerUpdate()
        {
            if (!viewerCamera || ui?.panel == null) return;
            ViewerInput();
            UpdatePulse();
            var rotation = Quaternion.Euler(viewerPitch, viewerYaw, 0);
            viewerCamera.transform.SetPositionAndRotation(viewerTarget - rotation * Vector3.forward * viewerDistance, rotation);

            var eye = viewerCamera.transform.position;
            var count = 0;
            var showLengths = viewerRooms.Count == 0 || viewerDistance < 5;
            foreach (var (centre, name) in viewerRooms) PlaceLabel(new Vector3(centre.x, 0.05f, centre.y), name, true);
            foreach (var (part, renderer, collider) in viewerWalls)
            {
                var facing = Vector2.Dot(part.outward, new Vector2(eye.x, eye.z) - part.middle) > 0;
                var cut = facing && viewerPitch < 80;
                renderer.enabled = !cut;
                collider.enabled = !cut;
                if (part.length < 0.4f || !showLengths) continue;
                PlaceLabel(new Vector3(part.middle.x, cut ? 0.02f : part.height + 0.05f, part.middle.y),
                    $"{part.length:0.00} m{(part.curved ? " curved" : "")}", false);
            }
            for (var i = count; i < viewerLabels.Count; i++) viewerLabels[i].style.display = DisplayStyle.None;

            void PlaceLabel(Vector3 world, string text, bool roomName)
            {
                var screen = viewerCamera.WorldToScreenPoint(world);
                if (screen.z <= 0.05f || viewerOverlay == null) return;
                if (count >= viewerLabels.Count)
                {
                    var created = new Label { pickingMode = PickingMode.Ignore };
                    created.AddToClassList("viewer-label");
                    viewerOverlay.Add(created);
                    viewerLabels.Add(created);
                }
                var label = viewerLabels[count++];
                var position = ToLayer(screen);
                label.text = text;
                label.EnableInClassList("room-label", roomName);
                label.style.display = DisplayStyle.Flex;
                label.style.left = position.x;
                label.style.top = position.y;
            }
        }

        private void ViewerInput()
        {
            var scale = 1f / Mathf.Max(1, Screen.height);
            if (Input.touchCount == 1)
            {
                var touch = Input.GetTouch(0);
                if (touch.phase == TouchPhase.Began)
                {
                    viewerDragging = !OverInterface(touch.position);
                    tapStart = touch.position;
                    tapTime = Time.unscaledTime;
                    tapMoved = false;
                }
                else if (viewerDragging && touch.phase == TouchPhase.Moved)
                {
                    Orbit(touch.deltaPosition * scale);
                    if (Vector2.Distance(touch.position, tapStart) > Screen.height * 0.015f) tapMoved = true;
                }
                else if (touch.phase == TouchPhase.Ended && viewerDragging && !tapMoved && Time.unscaledTime - tapTime < 0.45f)
                    OnViewerTap(touch.position);
            }
            else if (Input.touchCount >= 2)
            {
                tapMoved = true;
                Touch a = Input.GetTouch(0), b = Input.GetTouch(1);
                var spread = Vector2.Distance(a.position, b.position);
                var middle = (a.position + b.position) / 2;
                if (a.phase == TouchPhase.Began || b.phase == TouchPhase.Began)
                    viewerDragging = !OverInterface(a.position) && !OverInterface(b.position);
                else if (viewerDragging && viewerPinch > 1)
                {
                    Zoom(viewerPinch / Mathf.Max(spread, 1));
                    Pan((middle - viewerMid) * scale);
                }
                viewerPinch = spread;
                viewerMid = middle;
            }
            else viewerDragging = false;

            if (!Application.isEditor) return;
            var mouse = (Vector2)Input.mousePosition;
            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) { viewerDragging = !OverInterface(mouse); tapStart = mouse; }
            if (Input.GetMouseButtonUp(0) && viewerDragging && Vector2.Distance(mouse, tapStart) < 6) OnViewerTap(mouse);
            if (viewerDragging && Input.GetMouseButton(0)) Orbit((mouse - viewerMouse) * scale);
            if (viewerDragging && Input.GetMouseButton(1)) Pan((mouse - viewerMouse) * scale);
            if (Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f) Zoom(Mathf.Pow(0.9f, Input.mouseScrollDelta.y));
            viewerMouse = mouse;
        }

        private void Orbit(Vector2 delta)
        {
            viewerYaw += delta.x * 220;
            viewerPitch = Mathf.Clamp(viewerPitch - delta.y * 160, 10, 89);
        }

        private void Zoom(float factor) => viewerDistance = Mathf.Clamp(viewerDistance * factor, 0.8f, viewerFit * 3);

        private void Pan(Vector2 delta)
        {
            var right = viewerCamera.transform.right;
            var forward = Vector3.ProjectOnPlane(viewerCamera.transform.up, Vector3.up).normalized;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(viewerCamera.transform.forward, Vector3.up).normalized;
            viewerTarget -= (right * delta.x + forward * delta.y) * viewerDistance;
        }

        private bool OverInterface(Vector2 screen)
        {
            if (ui?.panel == null) return false;
            var point = RuntimePanelUtils.ScreenToPanel(ui.panel, new Vector2(screen.x, Screen.height - screen.y));
            return ui.panel.Pick(point) != null;
        }
    }
}
