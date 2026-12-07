using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace TryFurniture
{
    public sealed partial class RoomDesigner : MonoBehaviour
    {
        public Camera roomCamera;
        public ARRaycastManager raycaster;
        public ARAnchorManager anchors;
        [SerializeField] private string marketplaceUrl = "https://tryfurniture.mactrixxr.space";

        private readonly List<ARRaycastHit> hits = new();
        private readonly List<Piece> pieces = new();
        private readonly Dictionary<string, GltfImport> models = new();
        private readonly FurnitureContactShadows contactShadows = new();
        private CancellationTokenSource lifetime;
        private Transform room;
        private Piece selected;
        private MarketplaceCatalogue marketplace;
        private MarketplaceProduct[] products = Array.Empty<MarketplaceProduct>();
        private MarketplaceRoom restoring;
        private MarketplaceProduct placing;
        private string roomId, roomName, shareUrl;
        private string address, pairingUrl, connectionCode;
        private bool busy, pairing, saved, catalogueLoaded, editing;
        private VisualElement ui, panel, top;
        private Label instruction;
        private Vector2 gestureStart, dragOffset;
        private float twistAngle;
        private bool dragging, twisting;
        private Piece gesturePiece;

        private sealed class Piece
        {
            public string listingId;
            public string name;
            public Transform root;
            public BoxCollider collider;
        }

        private CancellationToken Token => lifetime.Token;

        private void Awake()
        {
            lifetime = new CancellationTokenSource();
            address = Application.isEditor ? "http://127.0.0.1:3000" : marketplaceUrl;
            var panelSettings = Resources.Load<PanelSettings>("RoomPanelSettings");
            if (!panelSettings)
            {
                Debug.LogError("TryFurniture could not load its room interface settings.");
                enabled = false;
                return;
            }
            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = panelSettings;
            ui = document.rootVisualElement;
            ui.pickingMode = PickingMode.Ignore;
            var stylesheet = Resources.Load<StyleSheet>("RoomDesigner");
            if (stylesheet) ui.styleSheets.Add(stylesheet);
            ShowHome();
#if DEVELOPMENT_BUILD
            ui.RegisterCallback<GeometryChangedEvent>(ReportStartupLayout);
#endif
        }

#if DEVELOPMENT_BUILD
        private void ReportStartupLayout(GeometryChangedEvent change)
        {
            var connect = ui.Q<Button>();
            if (connect == null || connect.panel == null || change.newRect.width <= 0 || change.newRect.height <= 0) return;
            Debug.Log($"TryFurniture ready: {connect.text} ({change.newRect.width:0} × {change.newRect.height:0})");
            ui.UnregisterCallback<GeometryChangedEvent>(ReportStartupLayout);
        }
#endif

        private void Start() => ApplySafeArea();

        private void ApplySafeArea()
        {
            if (ui == null) return;
            var safe = Screen.safeArea;
            ui.style.left = new Length(safe.xMin / Screen.width * 100, LengthUnit.Percent);
            ui.style.right = new Length((Screen.width - safe.xMax) / Screen.width * 100, LengthUnit.Percent);
            ui.style.top = new Length((Screen.height - safe.yMax) / Screen.height * 100, LengthUnit.Percent);
            ui.style.bottom = new Length(safe.yMin / Screen.height * 100, LengthUnit.Percent);
        }

        private void BuildChrome(string title, string text)
        {
            editing = false;
            ui.Clear();
            top = new VisualElement();
            top.AddToClassList("top");
            top.Add(Label(title, "title"));
            instruction = Label(text, "hint");
            top.Add(instruction);
            ui.Add(top);
            panel = new VisualElement();
            panel.AddToClassList("tray");
            ui.Add(panel);
        }

        private static Label Label(string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            return label;
        }

        private static Button Button(string text, Action action, bool primary = false)
        {
            var button = new Button(action) { text = text };
            if (primary) button.AddToClassList("primary");
            return button;
        }

        private VisualElement Row()
        {
            var row = new VisualElement();
            row.AddToClassList("row");
            panel.Add(row);
            return row;
        }

        private bool PermitLocal => Application.isEditor || Debug.isDebugBuild;

        private void ShowConnect(string message = "Use your marketplace account to open the catalogue and save rooms.")
        {
            BuildChrome("TryFurniture", message);
            if (PermitLocal && !pairing)
            {
                var field = new TextField("Marketplace address") { value = address };
                field.RegisterValueChangedCallback(change => address = change.newValue.Trim());
                panel.Add(field);
            }
            if (pairing)
            {
                panel.Add(Label(connectionCode, "code"));
                panel.Add(Button("Open sign-in again", () => Application.OpenURL(pairingUrl), true));
            }
            else panel.Add(Button("Connect marketplace account", () => Run(Connect), true));
        }

        private async Task Connect()
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out var origin) ||
                (origin.Scheme != "https" && !(PermitLocal && origin.Scheme == "http")))
                throw new InvalidOperationException("Enter a valid marketplace address.");
            marketplace = new MarketplaceCatalogue(origin);
            var secret = new byte[32];
            using (var random = System.Security.Cryptography.RandomNumberGenerator.Create()) random.GetBytes(secret);
            var token = "tf_" + BitConverter.ToString(secret).Replace("-", "").ToLowerInvariant();
            var connection = await marketplace.StartConnection(token, Token);
            pairingUrl = marketplace.Resolve("/?connect=" + connection.id).AbsoluteUri;
            connectionCode = connection.code;
            pairing = true;
            try
            {
                ShowConnect("Match this code in the browser, approve the connection, and return here.");
                Application.OpenURL(pairingUrl);
                while (!await marketplace.Poll(connection.id, token, Token))
                    await Task.Delay(2000, Token);
            }
            finally { pairing = false; }
            ShowRoom();
        }

        private void ShowRoom(string message = null)
        {
            BuildChrome(roomName ?? "Room designer", message ?? (restoring != null ? "Tap the floor to place the saved arrangement."
                : placing != null ? $"Tap the floor to place {placing.name}."
                : selected != null ? "Drag to move · Twist with two fingers to rotate"
                : "Scan the floor, then choose furniture from the catalogue."));
            editing = true;
            var row = Row();
            row.Add(Button("Browse furniture", Browse, true));
            row.Add(Button("My rooms", () => Run(OpenRooms)));
            if (placing == null && restoring == null)
            {
                var shape = Row();
                if (traceWalls.Count == 0) shape.Add(Button("Trace room walls", StartTrace));
                else
                {
                    shape.Add(Button("Edit room shape", StartTrace));
                    shape.Add(Button(wallsHidden ? "Show walls" : "Hide walls", () => { wallsHidden = !wallsHidden; ShowRoom(); }));
                }
            }
            if (placing != null || restoring != null)
                row.Add(Button("Cancel", () => { placing = null; restoring = null; ShowRoom(); }));
            if (selected != null && placing == null && restoring == null)
            {
                var selection = Row();
                selection.Add(Label(selected.name, "selection"));
                selection.Add(Button("Remove piece", RemoveSelected));
            }
            if (traceVisual) traceVisual.gameObject.SetActive(!wallsHidden);
            if (pieces.Count == 0) return;

            var actions = Row();
            if (saved) actions.Add(Label("Saved to account", "selection"));
            else actions.Add(Button("Save room", () => Run(Save)));
            if (saved)
                actions.Add(Button("Share room", () => Run(Share)));
        }

        private void Browse() => Run(async () =>
        {
            products = (await marketplace.LoadAsync(Token)).Where(product => product.arReady).ToArray();
            catalogueLoaded = true;
            BuildChrome("Furniture catalogue", products.Length == 0
                ? "Publish an AR-ready listing on the marketplace first." : "Choose a piece, then tap the floor to place it.");
            panel.Add(Button("Back to room", () => ShowRoom()));
            var list = new ScrollView();
            list.AddToClassList("list");
            panel.Add(list);
            foreach (var product in products)
                list.Add(Button($"{product.name}  ·  ₦{product.priceKobo / 100m:N0}\n{product.seller}", () =>
                {
                    placing = product;
                    restoring = null;
                    ShowRoom();
                }));
        });

        private async Task OpenRooms()
        {
            var rooms = await marketplace.LoadRooms(Token);
            BuildChrome("My rooms", rooms.Length == 0 ? "Save a layout to find it here." : "Choose a room to open its saved arrangement.");
            var actions = Row();
            actions.Add(Button("Back", () => ShowRoom()));
            actions.Add(Button("New room", () => ConfirmRoomChange(() => { ClearRoom(); ShowRoom(); })));
            actions.Add(Button("Disconnect", () => ConfirmRoomChange(() => Run(async () =>
            {
                await marketplace.Disconnect(Token);
                ClearRoom();
                ShowConnect();
            }))));
            var list = new ScrollView();
            list.AddToClassList("list");
            panel.Add(list);
            foreach (var savedRoom in rooms)
                list.Add(Button(savedRoom.name, () => ConfirmRoomChange(() =>
                {
                    placing = null;
                    restoring = savedRoom;
                    ShowRoom();
                })));
        }

        private void ConfirmRoomChange(Action change)
        {
            if (pieces.Count == 0 || saved) { change(); return; }
            BuildChrome("Unsaved changes", "Discard changes to the current room?");
            var row = Row();
            row.Add(Button("Keep editing", () => ShowRoom(), true));
            row.Add(Button("Continue", change));
        }

        private async Task Save()
        {
            if (saved || pieces.Count == 0) return;
            if (string.IsNullOrWhiteSpace(roomName))
            {
                BuildChrome("Save room", "Give this layout a name.");
                var title = new TextField("Room name") { maxLength = 100 };
                panel.Add(title);
                var actions = Row();
                actions.Add(Button("Cancel", () => ShowRoom()));
                actions.Add(Button("Save", () => Run(async () =>
                {
                    var name = title.value.Trim();
                    if (name.Length == 0) throw new InvalidOperationException("Enter a name for this room.");
                    await SaveAs(name);
                }), true));
                return;
            }
            await SaveAs(roomName);
        }

        private async Task SaveAs(string name)
        {
            roomId ??= Guid.NewGuid().ToString();
            var layout = new MarketplaceRoom { id = roomId, name = name, scanId = scanId, items = pieces.Select(piece =>
            {
                var p = piece.root.localPosition;
                return new RoomItem { listingId = piece.listingId, x = p.x, y = p.y, z = p.z, yaw = piece.root.localEulerAngles.y };
            }).ToArray() };
            await marketplace.Save(layout, Token);
            roomName = name;
            saved = true;
            ShowRoom("Room saved to your account.");
        }

        private async Task Share()
        {
            instruction.text = "Preparing the 3D room preview…";
            shareUrl ??= await marketplace.Share(roomId, Token);
            BuildChrome("Share room", "Anyone with the link can preview this saved layout and request its furniture.");
            panel.Add(new TextField("Room link") { value = shareUrl, isReadOnly = true });
            var actions = Row();
            actions.Add(Button("Copy link", () => { GUIUtility.systemCopyBuffer = shareUrl; instruction.text = "Link copied."; }, true));
            actions.Add(Button("Open preview", () => Application.OpenURL(shareUrl)));
            actions.Add(Button("Back", () => ShowRoom()));
        }

        private async void Run(Func<Task> operation)
        {
            if (busy) return;
            busy = true;
            // Keep async controls stable, while allowing the browser sign-in link to reopen.
            var currentPanel = panel;
            currentPanel.SetEnabled(false);
            try { await operation(); }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
            catch (Exception error)
            {
                if (!this) return;
                instruction.text = error.Message;
                traceMessageUntil = Time.unscaledTime + 4;
                Debug.LogWarning(error);
            }
            finally
            {
                busy = false;
                currentPanel.SetEnabled(true);
            }
        }

        private void Update()
        {
            ApplySafeArea();
            if (tracing) { TraceUpdate(); return; }
            if (viewing) { ViewerUpdate(); return; }
            if (busy || !editing || marketplace?.Connected != true || ui?.panel == null) return;
            if (Input.touchCount >= 2)
            {
                Twist(Input.GetTouch(0), Input.GetTouch(1));
                return;
            }
            if (twisting)
            {
                if (Input.touchCount == 0) EndGesture();
                return;
            }
            if (Input.touchCount == 1)
            {
                var touch = Input.GetTouch(0);
                switch (touch.phase)
                {
                    case TouchPhase.Began: BeginGesture(touch.position); break;
                    case TouchPhase.Moved: Drag(touch.position); break;
                    case TouchPhase.Ended: FinishGesture(touch.position); break;
                    case TouchPhase.Canceled: EndGesture(); break;
                }
            }
            else if (Application.isEditor)
            {
                Vector2 pointer = Input.mousePosition;
                if (Input.GetMouseButtonDown(0)) BeginGesture(pointer);
                else if (Input.GetMouseButtonUp(0)) FinishGesture(pointer);
                else if (Input.GetMouseButton(0)) Drag(pointer);
                if (selected != null && !OverUi(pointer) && Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f)
                {
                    RotateSelected(Input.mouseScrollDelta.y * 8);
                    if (!saved && shareUrl == null) ShowRoom();
                }
            }
        }

        private bool OverUi(Vector2 screen)
        {
            var coordinates = new Vector2(screen.x, Screen.height - screen.y);
            return ui.panel.Pick(RuntimePanelUtils.ScreenToPanel(ui.panel, coordinates)) != null;
        }

        private Piece HitPiece(Vector2 screen)
        {
            var ray = new Ray(roomCamera.transform.position, roomCamera.ScreenPointToRay(screen).direction);
            Piece nearest = null;
            var distance = 25f;
            foreach (var piece in pieces)
            {
                if (!piece.collider.Raycast(ray, out var hit, distance)) continue;
                nearest = piece;
                distance = hit.distance;
            }
            return nearest;
        }

        private void BeginGesture(Vector2 screen)
        {
            EndGesture();
            if (OverUi(screen)) return;
            gestureStart = screen;
            gesturePiece = HitPiece(screen);
            dragStartedInScene = true;
            if (gesturePiece != null && DragPoint(screen, out var local))
                dragOffset = new Vector2(gesturePiece.root.localPosition.x - local.x, gesturePiece.root.localPosition.z - local.z);
            else gesturePiece = null;
        }

        private bool DragPoint(Vector2 screen, out Vector3 local)
        {
            local = default;
            if (!room || ARSession.state != ARSessionState.SessionTracking) return false;
            var ray = roomCamera.ScreenPointToRay(screen);
            if (!new Plane(room.up, room.position).Raycast(ray, out var distance) || distance > 12) return false;
            local = room.InverseTransformPoint(ray.GetPoint(distance));
            return true;
        }

        private bool dragStartedInScene;

        private void Drag(Vector2 screen)
        {
            if (!dragStartedInScene || placing != null || restoring != null || gesturePiece == null ||
                (screen - gestureStart).magnitude < Screen.width * 0.016f || !DragPoint(screen, out var local)) return;
            if (!dragging)
            {
                dragging = true;
                selected = gesturePiece;
                ShowRoom();
            }
            selected.root.localPosition = new Vector3(local.x + dragOffset.x, 0, local.z + dragOffset.y);
            MarkChanged();
        }

        private void FinishGesture(Vector2 screen)
        {
            if (dragStartedInScene && !dragging && (screen - gestureStart).magnitude < Screen.width * 0.025f && !OverUi(screen))
            {
                if (placing != null || restoring != null) Run(() => Place(screen));
                else { selected = HitPiece(screen); ShowRoom(); }
            }
            else if (dragging) ShowRoom();
            EndGesture();
        }

        private void Twist(Touch first, Touch second)
        {
            if (placing != null || restoring != null || (!twisting && (OverUi(first.position) || OverUi(second.position)))) return;
            var line = second.position - first.position;
            if (line.sqrMagnitude < 100) return;
            var angle = Mathf.Atan2(line.y, line.x) * Mathf.Rad2Deg;
            if (first.phase is TouchPhase.Ended or TouchPhase.Canceled || second.phase is TouchPhase.Ended or TouchPhase.Canceled) return;
            if (!twisting)
            {
                selected = gesturePiece ?? HitPiece((first.position + second.position) * 0.5f) ?? selected;
                if (selected == null) return;
                twisting = true;
                dragging = false;
                ShowRoom();
            }
            else RotateSelected(Mathf.DeltaAngle(angle, twistAngle));
            twistAngle = angle;
        }

        private void RotateSelected(float degrees)
        {
            if (Mathf.Abs(degrees) < 0.03f) return;
            selected.root.Rotate(0, degrees, 0, Space.Self);
            MarkChanged();
        }

        private void EndGesture()
        {
            if (twisting && selected != null) ShowRoom();
            twisting = dragging = dragStartedInScene = false;
            gesturePiece = null;
        }

        private bool TryFloor(Vector2 screen, out Pose pose)
        {
            pose = default;
            if (ARSession.state != ARSessionState.SessionTracking ||
                !raycaster.Raycast(screen, hits, TrackableType.PlaneWithinPolygon)) return false;
            foreach (var hit in hits)
            {
                if (hit.trackable is not ARPlane plane || plane.alignment != PlaneAlignment.HorizontalUp ||
                    hit.pose.position.y > roomCamera.transform.position.y - 0.55f ||
                    (room && restoring == null && Mathf.Abs(hit.pose.position.y - room.position.y) > 0.14f)) continue;
                pose = hit.pose;
                return true;
            }
            return false;
        }

        private async Task<Transform> Anchor(Pose pose)
        {
            var facing = Vector3.ProjectOnPlane(roomCamera.transform.forward, Vector3.up);
            var yaw = facing.sqrMagnitude > 0.01f ? Quaternion.LookRotation(facing) : Quaternion.identity;
            var result = await anchors.TryAddAnchorAsync(new Pose(pose.position, yaw));
            if (!result.status.IsSuccess() || !result.value)
                throw new InvalidOperationException("Could not anchor here. Try another part of the floor.");
            var anchor = result.value.transform;
            anchor.name = "Room Anchor";
            return anchor;
        }

        private async Task Place(Vector2 screen)
        {
            if (!TryFloor(screen, out var pose))
                throw new InvalidOperationException("Move your phone slowly to scan an open area of the floor, then tap again.");
            if (restoring != null) { await Restore(pose); return; }
            if (pieces.Count >= 50) throw new InvalidOperationException("This room has reached 50 pieces.");
            instruction.text = $"Loading {placing.name}…";
            if (!room) room = await Anchor(pose);
            var position = room.InverseTransformPoint(pose.position);
            position.y = 0;
            selected = await Add(room, placing, position, 0);
            pieces.Add(selected);
            placing = null;
            MarkChanged();
            ShowRoom();
        }

        private async Task Restore(Pose pose)
        {
            var layout = restoring;
            if (!catalogueLoaded)
            {
                products = await marketplace.LoadAsync(Token);
                catalogueLoaded = true;
            }
            var catalogue = products.Where(product => product.arReady).ToDictionary(product => product.id);
            if (layout.items.Any(item => !catalogue.ContainsKey(item.listingId)))
                throw new InvalidOperationException("A piece in this room is unavailable. Refresh the catalogue and try again.");
            var replacement = await Anchor(pose);
            var newPieces = new List<Piece>();
            try
            {
                foreach (var item in layout.items)
                    newPieces.Add(await Add(replacement, catalogue[item.listingId], new Vector3(item.x, item.y, item.z), item.yaw));
            }
            catch { Destroy(replacement.gameObject); throw; }
            ClearRoom();
            room = replacement;
            pieces.AddRange(newPieces);
            roomId = layout.id;
            roomName = layout.name;
            scanId = string.IsNullOrEmpty(layout.scanId) ? null : layout.scanId;
            saved = true;
            ShowRoom("Saved layout placed. Select a piece to continue editing.");
        }

        private async Task<Piece> Add(Transform parent, MarketplaceProduct product, Vector3 position, float yaw)
        {
            if (!models.TryGetValue(product.id, out var model))
            {
                model = new GltfImport();
                try
                {
                    if (!await model.Load(marketplace.Resolve(product.modelUrl), cancellationToken: Token))
                        throw new InvalidOperationException("Could not load this furniture model.");
                    Token.ThrowIfCancellationRequested();
                    models.Add(product.id, model);
                }
                catch { model.Dispose(); throw; }
            }
            var root = new GameObject(product.name).transform;
            root.SetParent(parent, false);
            root.SetLocalPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            try
            {
                if (!await model.InstantiateMainSceneAsync(root, Token))
                    throw new InvalidOperationException("Could not display this furniture model.");
                var dimensions = new Vector3(product.widthCm, product.heightCm, product.depthCm) / 100;
                var box = root.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0, dimensions.y * 0.5f, 0);
                box.size = dimensions;
                contactShadows.Add(root, dimensions, Vector3.zero, 3);
                return new Piece { listingId = product.id, name = product.name, root = root, collider = box };
            }
            catch { Destroy(root.gameObject); throw; }
        }

        private void RemoveSelected()
        {
            if (selected == null) return;
            Destroy(selected.root.gameObject);
            pieces.Remove(selected);
            selected = null;
            MarkChanged();
            ShowRoom();
        }

        private void MarkChanged()
        {
            if (saved) instruction.text = "Unsaved changes · Drag to move · Twist to rotate";
            saved = false;
            shareUrl = null;
        }

        private void ClearRoom()
        {
            ClearTrace();
            if (room) Destroy(room.gameObject);
            room = null;
            pieces.Clear();
            roomId = roomName = shareUrl = null;
            placing = null;
            restoring = null;
            selected = null;
            saved = false;
        }

        private void OnDestroy()
        {
            lifetime?.Cancel();
            foreach (var model in models.Values) model.Dispose();
            contactShadows.Dispose();
        }
    }
}
