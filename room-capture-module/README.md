# Room Capture module (from TryFurniture, for ReRrum)

This module captures a real home with a phone camera and turns it into a 3D model that people can view, restyle and use on the web. It was built inside the TryFurniture Unity companion app. It is packaged here so it can move into ReRrum.

**What it does, end to end**

1. **Trace:** walk through a home and trace each room's walls with the phone camera (AR). Curved walls, corners hidden behind furniture, ceiling height, doors, windows and archways are all handled.
2. **Save:** the whole home is stored as one plan. The rooms share one coordinate frame, so they line up.
3. **View:** see the home as a finished-looking 3D "dollhouse" on the phone.
4. **Customise:** change wall finishes and colours (per wall, per room or for the whole home) and floor finishes.
5. **Export:** the home is saved as a GLB file (standard web 3D) with the same materials, ready for a website viewer or editor.

Everything runs on the device: no account, server or LiDAR is needed. It uses AR Foundation, so the same code targets iPhone (ARKit) and Android (ARCore).

---

## Contents of this folder

| Item | What it is |
|---|---|
| `README.md` | This document. |
| `RoomCapture.unitypackage` | Unity package (20 assets) with every script, shader, style sheet and editor script listed under [Unity side](#unity-side), plus the `RoomDesigner` scene, the UI panel settings and the theme. Import it into a Unity 6 URP project with AR Foundation, ARKit/ARCore and glTFast installed. |
| `server/room-shell.mjs` | Server-side validator and geometry for a room (same format as the app). |
| `server/scans-route.js` | Next.js API route that saves and loads rooms for a signed-in user (Firestore). |

The source of truth is still the TryFurniture repository:
- Unity code is in `unity/TryFurnitureAR/Assets`.
- Server code is in `marketplace/lib/room-shell.mjs` and `marketplace/app/api/scans/route.js`.

The files here are copies made at hand-off time.

---

## Status

| Area | Status |
|---|---|
| Single-room tracing on iPhone 14 Pro | **Tested on device.** A real living room (8 walls, 11.5 m², door and window) was traced and saved. |
| Whole-home tracing (several rooms) | Tested in Unity's XR Simulation: two rooms, saved as one plan and viewed in 3D. Not yet tried on a real apartment. |
| 3D viewer, finishes, per-wall customising | Tested in the Unity Editor, at phone resolution. Installed on the iPhone, but not checked there. |
| GLB export | Loads in `@gltf-transform/core` and in Google `<model-viewer>`, with textures, per-wall materials and `KHR_texture_transform`. |
| Android (ARCore) | Same code, **never built or run**. |
| Server endpoint `/api/scans` | Validator unit-checked with real app output. The endpoint loads, but has not been called end to end against Firestore. |
| Accuracy vs tape measure | **Not measured yet.** This is the key test before deciding whether this can replace Apple RoomPlan. |

---

## User flows

### 1. Trace a home

The start screen is **Room trace**. **Trace a new home** starts a new plan.

For each room:

1. **Outline.** A ring sits in the centre of the screen.
   - Aim it at a floor corner and tap **Add corner**, then walk round the room. Each wall's length is shown live on the camera view.
   - Corners within 5° of square snap to exactly 90°.
   - Aiming within 20 cm of the first corner turns the button into **Close room**.
   - **Undo** removes the last step.
   - **Corner blocked:** when furniture hides a corner, mark one visible point on each of the two walls that meet there. The app intersects the two wall lines to find the hidden corner. It refuses when the walls are within about 12° of parallel.
   - **Curved wall:** after the wall's start corner, aim at the middle of the curve and tap **Mark curve**, then add the end corner. A circular arc goes through the three points. S-shaped walls must be traced as several arcs.
2. **Ceiling height.** Aim at the line where a wall meets the ceiling.
   - The height box follows the live reading, but only for readings between 1.8 and 6 m. Aiming low, for example still at the floor corner, keeps the previous value.
   - **Lock height** freezes the reading. You can also type a measured height.
   - The next room starts with this room's height.
3. **Doors, windows and archways.** Choose **Add door**, **Add window** or **Add archway**. Aim at one bottom corner of the opening, then the opposite top corner, and the size shows live.
   - Aiming uses the traced wall line, not detected surfaces, so it also works across an open archway where there is no real wall.
4. **Check.** The traced walls show as translucent overlays on the camera view.
   - **Move corner** fixes a misplaced corner.
   - You can also redo the room, cancel it, or change the height or openings.
5. **Name the room.** Use the suggestions (Living room, Bedroom, Kitchen, Bathroom, Hallway, Dining room) or type a name. Duplicate names get a number.
6. **Between rooms.** Choose **Trace next room** after walking through a doorway, **Finish home**, **View in 3D** or **Remove last room**.
   - Finished rooms stay outlined and labelled on the camera view.
   - The home is saved after every room, so nothing is lost if the app closes.

### 2. View in 3D

Tap a saved home on the start screen.

- One finger orbits, a pinch zooms and two fingers pan. **Top view** shows a floor plan; **3D view** goes back to the angled view.
- Walls between the camera and the room are hidden automatically (a dollhouse cutaway).
- Wall lengths are labelled when zoomed in, and room names are labelled in multi-room homes.

### 3. Customise walls and floors

Tap **Customise walls & floors**.

- **Select:** tap a wall, which glows briefly so colours can still be judged, or tap the floor.
- **Scope:** for walls, **Wall N**, **All walls in [room]** or **Every room**. For floors, the room or **Every room**.
- **Wall finishes:** Paint, Limewash, Brick, Wood slats or Wallpaper, plus 14 curated colours. The colour tints the finish.
- **Floors:** Oak, Light ash, Walnut, Marble, Grey tile, Concrete or Carpet. Rooms whose names contain kitchen, bath, toilet, wc, shower, laundry or utility default to marble until changed.
- **Done** saves the plan and regenerates the GLB.

When scopes overlap, a wider scope replaces only the property being changed on the walls inside it. For example, a brick feature wall stays brick when all walls in its room get a new colour.

---

## Architecture

```
            AR session (AR Foundation: ARKit / ARCore)
                         │  floor plane, raycasts, anchors
                         ▼
 RoomDesigner.Trace.cs ── trace one room in the shared anchor frame
                         │  RoomShell (corners, curved walls, openings, height)
                         ▼
 RoomDesigner.Home.cs ─── home plan: rooms in order, save JSON + GLB after each room
                         │  HomePlan
                         ▼
 RoomModel.cs ─────────── shell → solid 3D parts (floor, walls, skirting, frames, glass)
     │      └──────────── GLB writer (binary glTF 2.0, textures, KHR_texture_transform)
     ▼
 RoomTextures.cs ──────── procedural floor/wall textures, floor shading, finish choices
     ▼
 RoomDesigner.Viewer.cs ─ 3D viewer (orbit/zoom/pan, dollhouse cut, labels)
 RoomDesigner.Customise.cs  tap to select, change finishes live
```

### Unity side

| File | Lines | Purpose |
|---|---:|---|
| `Scripts/RoomShell.cs` | 357 | **Data types** (`HomePlan`, `RoomShell`, `RoomCorner`, `RoomWall`, `RoomOpening`, `RoomFinish`, `RoomCapture`, `WallHole`) and **geometry** (`RoomGeometry`: arc sampling, bulge through a point, line intersection, signed area, segment crossing, ear-clipping triangulation). Also `RoomShellMesh`, the thin translucent mesh and outline lines used on the AR camera view. |
| `Scripts/RoomDesigner.Trace.cs` | 980 | **Tracing state machine** (Outline → Height → Openings → Review). Aiming, snapping, hidden corners, arcs, openings, move corner, undo, AR overlay drawing, live labels, `BuildShell()`. |
| `Scripts/RoomDesigner.Home.cs` | 340 | **Home flow**: start screen, between-room screen, room and home naming, finished-rooms overlay, saving and loading `Documents/Rooms`, building model parts for a plan, GLB file writing. |
| `Scripts/RoomModel.cs` | 531 | **3D model generation** and the **GLB writer**. |
| `Scripts/RoomTextures.cs` | 399 | **Finishes and textures**: floor and wall options, the paint palette, tile sizes, gloss and roughness, procedural textures, floor shading map, ground shadow. |
| `Scripts/RoomDesigner.Viewer.cs` | 315 | **3D viewer**: viewer camera on its own layer (31), per-surface materials, ground shadow, orbit, zoom and pan input, dollhouse cut, labels. |
| `Scripts/RoomDesigner.Customise.cs` | 256 | **Customise mode**: tap-to-select (raycast against mesh colliders), scopes, finish and colour pickers, live material updates, selection pulse. |
| `Scripts/RoomDesigner.cs` | 623 | Host `MonoBehaviour`: UI Toolkit setup, safe area, `Run()` async helper, `Anchor()`, `Update()` routing (tracing → viewer → furniture). **Also contains TryFurniture furniture-placement and marketplace code that the room capture flow does not use.** |
| `Resources/RoomTrace/TraceSurface.shader` | 53 | Translucent unlit surface and line shader for the AR overlay. |
| `Resources/RoomTrace/RoomModel.shader` | 102 | Lighting for the 3D model: ambient plus a key light that follows the camera, wall shading near floor and corners, floor shading map (UV2), gloss, selection highlight, texture tiling (`_MainTex_ST`). |
| `Resources/RoomTrace/RoomGlass.shader` | 68 | Transparent glass with a fresnel edge, also used for the ground shadow. |
| `Resources/RoomDesigner.uss` | 119 | UI Toolkit styles: panels, buttons, AR labels, viewer labels, chips, finish tiles, colour swatches. |
| `Editor/LocalMarketplaceBuild.cs` | 30 | iOS post-build step: `UIFileSharingEnabled` and `LSSupportsOpeningDocumentsInPlace` (saved rooms show in the Files app), plus the local-network usage text for development builds. |
| `Editor/RoomDesignerSetup.cs` | 133 | Builds the scene and settings: XR origin, AR managers, URP, XR loaders. |
| `Scripts/MarketplaceCatalogue.cs`, `Scripts/FurnitureContactShadows.cs` | — | TryFurniture furniture and marketplace code. They are only needed because `RoomDesigner.cs` references them. |

**Coupling to untangle in ReRrum:** `RoomDesigner` is one `partial class` split across five files. The room capture parts are `Trace`, `Home`, `Viewer` and `Customise`. They use a few members of the main `RoomDesigner.cs`:

- `roomCamera`, `anchors`, `ui`, `panel` and `instruction`
- `BuildChrome`, `Row`, `Button` and `Label`
- `Run`, `Anchor` and `ApplySafeArea`
- the `Update` hook

The cleanest port is a new host class (for example `RoomCaptureController`) that provides those members, without the furniture and marketplace code.

### Server side (optional)

| File | Purpose |
|---|---|
| `marketplace/lib/room-shell.mjs` | `validateShell(input)` returns `{shell}` or `{error}`. It also provides `arcLength`, `sampleWall` and shared limits. The checks: 3–64 corners within ±50 m; height 1.8–6 m; walls in order with chords ≥ 0.1 m, \|bulge\| ≤ chord and thickness 0.03–0.6 m; no self-crossing; up to 64 openings, each fitting its wall. Area is computed from the sampled outline. Limits allow 1e-4 of slack, because the app sends 32-bit floats (1.8 can arrive as 1.7999999523). |
| `marketplace/app/api/scans/route.js` | `GET /api/scans` (list) and `GET ?id=` (one room) and `POST` (validate and save) under `designers/{uid}/scans` in Firestore. Bearer device tokens work because requests without an Origin header pass the same-origin check. |
| `marketplace/app/api/rooms/route.js` | Furniture layouts can reference a room through `scanId`. |

> The server stores **single rooms** and its clean copy **drops `finish` fields**. For ReRrum, add a home-plan endpoint that validates each room with `validateShell`, and preserve the `finish` fields on rooms and walls.

---

## Data format

All lengths are **metres**. Coordinates are in the **frame of the first room's AR anchor**: x and z on the floor, y up. This is Unity's left-handed frame; the GLB exporter mirrors x for glTF. Every room in a home shares this frame.

```jsonc
// Documents/Rooms/{home id}.json
{
  "version": 1,
  "id": "6dce5073-db7a-4474-a7bf-13b01d530650",
  "name": "Test apartment",
  "area": 9.37,                       // sum of room floor areas, m²
  "floor": "",                        // legacy home-wide main floor; per-room finish wins
  "capture": { "method": "trace", "platform": "ios", "device": "iPhone15,2" },
  "rooms": [
    {
      "version": 1,
      "id": "…uuid…",
      "name": "Living room",
      "height": 2.6,                   // ceiling height
      "area": 4.795,
      "corners": [ { "id": "c0", "x": -1.1, "z": -1.1 }, { "id": "c1", "x": 1.1, "z": -1.1 }, … ],
      "walls": [
        // wall i joins corners[i] → corners[(i+1) % n]; the loop is closed
        { "id": "w0", "from": "c0", "to": "c1", "height": 2.6, "thickness": 0.12, "bulge": 0,
          "finish": { "walls": "Brick", "wallColour": "#C2734F", "floor": "" } },   // optional per-wall override
        …
      ],
      "openings": [
        { "id": "o0", "wall": "w2", "type": "door",   "offset": 0.58, "width": 0.9, "height": 2.0, "sill": 0 },
        { "id": "o1", "wall": "w2", "type": "window", "offset": 2.19, "width": 1.06, "height": 1.0, "sill": 1.06 }
        // type: door | window | opening (archway)
      ],
      "finish": { "walls": "Paint", "wallColour": "#B7C2A8", "floor": "Walnut" },
      "capture": { "method": "trace", "platform": "ios", "device": "iPhone15,2" }
    }
  ]
}
```

| Field | Meaning |
|---|---|
| `bulge` | **Signed sagitta** of a curved wall: 0 is straight. A positive value bows towards `Left(from, to) = (-dz, dx)`. The absolute value is the distance from the chord midpoint to the arc. |
| `offset` | Distance **along the wall's arc** from its `from` corner to the opening's **centre**. |
| `sill` | Height of the opening's bottom above the floor. It is 0 for doors and archways. |
| Inside face | The traced line is the **inside face** of the wall. Thickness is added outwards. |
| Values | Rounded to the millimetre when saved. |
| `finish` | Every field is optional; empty means the default. Wall finish values: `Paint`, `Plaster` (shown as Limewash), `Brick`, `Slats`, `Wallpaper`. Floor values: `Oak`, `Ash`, `Walnut`, `Marble`, `GreyTile`, `Concrete`, `Carpet`. Colours are `#RRGGBB`. |
| Old files | Single-room files from earlier builds (a bare `RoomShell`) still load, as one-room homes. |

**Files on the device:** these go in `Application.persistentDataPath/Rooms`, which on iPhone is `Documents/Rooms` and is visible in the Files app as On My iPhone › TryFurniture › Rooms.
- `{home id}.json`: the plan.
- `{home name} {first 6 chars of id}.glb`: the 3D model, rewritten on every save, when a home is opened, and after customising.

---

## How it works

### Tracing accuracy

- **One AR anchor per tapped point.**
  - The first corner of the first room creates the **room anchor**. Every other point gets its own `ARAnchor`, and positions are read relative to the room anchor each frame.
  - When ARKit or ARCore corrects tracking as you walk, each corner follows its own correction instead of drifting with one origin.
  - Later rooms are traced relative to the same room anchor, which is how a whole home lines up.
- **An unbounded floor.** The aim ray hits an infinite plane at the detected floor height, not just the detected plane polygons. This means you can aim at corners near walls or under furniture, where phones haven't mapped the floor yet.
  - If the screen centre doesn't hit a plane, the largest horizontal plane at least 0.55 m below the camera is used.
- **Snapping:**
  - Square corners within 5°.
  - Closing within 20 cm of the first corner.
  - Openings snap to the wall line, with 0.6 m tolerance past the wall ends while marking the second corner.
- **Hidden corners:** the intersection of the two neighbouring walls' lines, computed from guide points. Lines within about 12° of parallel are rejected.
- **Curves:** a circle through three points (`RoomGeometry.BulgeThrough`), stored as `bulge`.
- **Validation:** before saving, the outline must be closed with at least 3 walls and no self-crossings. Walls must be at least 10 cm and openings must fit their wall. The server applies the same rules.

### 3D model (`RoomModel.Build`)

For each room:

1. **Outline.** Every wall is sampled into points (arcs every 10 cm) to make a closed inside outline. The outward direction comes from the outline's orientation (signed area).
2. **Outside face.** Each outline point is pushed out by the wall thickness, mitred at corners. Miters are capped at 4 × thickness for sharp angles.
3. **Wall cells.** Each wall is split into a grid of cells at its sample points and at the opening edges (along the wall and up it).
   - Solid runs of cells become an inside face, an outside face and a top cap. The cap is dark at full height; under a window or door it is plaster.
   - A sill or door head gets a plaster underside.
4. **Details:**
   - **Reveals** (the opening's sides through the wall thickness).
   - **Skirting:** 8 cm high and 1.2 cm proud.
   - **Casing:** 7 cm frames, 1.8 cm proud, around doors and windows. Archways are plain.
   - **Sill board** under windows.
   - **Glass:** a double-sided pane in the middle of the wall's thickness, following curved walls.
5. **Floor.** The inside outline is triangulated by ear clipping.
   - UV0 is in metres. Materials scale it to each texture's repeat.
   - UV1 maps a per-room **floor shading** texture (160²): the distance to the nearest wall gives soft darkening at the edges.
6. **Surfaces.** Each wall and floor is one `Part` with sub-meshes for each surface (`WallInside`, `WallOutside`, `WallTop`, `Skirting`, `Frame`, `Glass`, `Floor`).

### Look

- **Textures:** procedural, tileable and generated once on the device. Oak, ash and walnut planks have seams, grain and tone variation. Marble and grey tiles have grout. There are also concrete and carpet floors. The wall finishes (limewash, brick, slats, wallpaper) are light and neutral, so the chosen colour tints them.
- **Shader** (`RoomModel.shader`):
  - Warm ambient light, slightly brighter on top faces.
  - A soft key light from above and behind the camera, so the walls you look at are lit.
  - Inside walls are a little darker near the floor and in corners.
  - Optional gloss, and a selection highlight that fades in about 1 s.
- **Viewer:** a light warm background and a soft ground shadow under the home. Each part also gets a mesh collider so it can be tapped.

### GLB export (`RoomModel.ToGlb`)

- **Format:** binary glTF 2.0 with one node per wall or floor (named `Room · Wall N` in multi-room homes).
- **Accessors:** positions, normals and two UV sets.
- **Handedness:** x is mirrored and the triangle order flipped, because glTF is right-handed. V is flipped (`1 - v`).
- **Materials:**
  - one per surface type;
  - one per distinct wall look (finish plus colour);
  - one per room floor, with a JPEG base colour and a PNG occlusion map on `texCoord: 1`.
- **Tiling:** textures repeat via `KHR_texture_transform` (listed in `extensionsUsed`).
- **Embedded plan:** the full home plan JSON is in `scenes[0].extras.tryfurnitureHome`, so a web editor gets exact measurements and finishes.
- **Size:** a typical room is about 190 KB.

---

## Build and run (iPhone)

| Requirement | Detail |
|---|---|
| Unity | 6000.5.5f1, URP 17.5. |
| Packages | AR Foundation, ARKit and ARCore 6.5.1, glTFast 6.14.1. glTFast is only used for TryFurniture furniture. |
| Input | The legacy Input Manager. Touch is read with `Input.touchCount` and `GetTouch`. |
| Xcode | **Use Xcode 26.6** (`/Applications/Xcode-26.6.app`). **Xcode 27 has a bug with AR Foundation.** |
| Signing | Automatic, team `UQJP5WS676`. Bundle ID `com.DefaultCompany.TryFurnitureAR` (change it for ReRrum). |

1. **Export the Xcode project from Unity** with BuildTarget iOS. Use a Development build if you need local-network access to a dev server.
2. **Build and install with Xcode 26.6 from the command line.** Run this from the exported folder:

   ```bash
   DEVELOPER_DIR=/Applications/Xcode-26.6.app/Contents/Developer xcodebuild -project Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Debug -destination "id=<device UDID>" -derivedDataPath DerivedData -allowProvisioningUpdates DEVELOPMENT_TEAM=UQJP5WS676 CODE_SIGN_STYLE=Automatic build
   ```
   ```bash
   xcrun devicectl device install app --device <device UDID> DerivedData/Build/Products/Debug-iphoneos/TryFurniture.app
   ```
   ```bash
   xcrun devicectl device process launch --terminate-existing --device <device UDID> com.DefaultCompany.TryFurnitureAR
   ```

   Don't override `PRODUCT_BUNDLE_IDENTIFIER` on the command line. It would also apply to `UnityFramework`, and the install fails with "DuplicateIdentifier".

3. **Copy saved homes off the phone** for inspection:

   ```bash
   xcrun devicectl device copy from --device <UDID> --domain-type appDataContainer --domain-identifier com.DefaultCompany.TryFurnitureAR --source Documents/Rooms --destination ./phone-rooms
   ```

**Android:** switch the build target to Android. ARCore is already configured as an XR loader. Not yet built.

**Testing without a phone:** Unity XR Simulation works in the Editor. For scripted tests, the TryFurniture session drove it through the Unity CLI (`~/.unity/bin/unity cmd script eval`):
- move the `SimulationCamera`;
- turn off `CameraFPSModeHandler.useMovementBounds` (via reflection) so the camera can go above 1.1 m;
- press UI Toolkit buttons with `NavigationSubmitEvent`;
- call methods such as `OutlineAction` by reflection.

---

## Known limitations

- **Accuracy is unmeasured.** Compare traced wall lengths with a tape measure in several rooms. Within about 3–5 cm would justify skipping RoomPlan; otherwise keep RoomPlan on LiDAR iPhones and trace mode on Android. Background research is in `ROOM-SCAN-RESEARCH.md`.
- **Whole-home alignment depends on one continuous AR session.** If tracking is lost, for example by covering the camera or backgrounding the app, later rooms may not line up. There is no relocalisation or manual re-alignment yet.
- **Finished rooms are frozen** when saved. Their anchors are released, so they don't follow later tracking corrections, and they can't be edited after saving (only removed and traced again).
- **Shared walls are two walls.** Each room's wall gets 12 cm of thickness outwards, so a real wall's thickness depends on how both sides were traced. Wall thickness isn't measured.
- **Missing model details:** no door leaves (doorways are framed openings), ceilings, lights or outside-wall finishes. Skirting and frames are always white. Colours are limited to the 14-colour palette.
- **The server endpoint is for single rooms** and drops finishes. There is no web viewer or editor for homes yet.
- **Android is untested.**

## Suggested next steps for ReRrum

1. **Measure accuracy** in 3–4 real rooms, then decide whether to use RoomPlan or trace mode on iPhone.
2. **Extract a clean `RoomCaptureController`** from `RoomDesigner` (see [Coupling](#unity-side)), with ReRrum's UI.
3. **Add a home-plan API** that keeps finishes, and uploads the JSON and GLB.
4. **Build a web home viewer and editor** (three.js) that reads the GLB plus the embedded plan, with a dollhouse cut, the same finish pickers, and furniture placement in the shared metre frame.
5. **Add room editing after save, relocalisation, door leaves, custom colours and ceilings.**
