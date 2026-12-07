# TryFurniture room scan research

Verified against provider documentation on December 2, 2026, with a follow-up review of both Polycam APIs. Measurement accuracy, output topology, processing time, and regional access still need a real scan and vendor confirmation where noted.

## Decision

**Start with Apple RoomPlan on LiDAR-equipped iPhones. Evaluate CubiCasa first for Android and non-LiDAR coverage.** TryFurniture needs a measured architectural shell with separately editable walls and floors, linked doors and windows, and correctly scaled marketplace furniture. The web editor and client walkthrough should consume the same room data regardless of how the room was captured.

| Provider | Capture and documented output | Fit for TryFurniture |
| --- | --- | --- |
| Apple RoomPlan | Native Swift and ARKit capture on supported LiDAR-equipped iPhones and iPads. Built-in guided scanning, structured `CapturedRoom` data, and USDZ export. | Best first implementation for separately editable surfaces and immediate feedback on supported devices. |
| CubiCasa | Embeddable iOS and Android capture SDKs with cloud conversion of a scan ZIP. CAD downloads are documented as an ordered add-on. | Best managed cross-platform candidate here. Validate whether the delivery contains enough surface and opening data for our browser editor. |
| Wizart Vision | Single room photo produces camera-relative surface and object estimates in JSON. | Best photo-only candidate for assisted layout and finish previews. Verify scale and have the user confirm inferred geometry. |
| Polycam | The iOS LiDAR app produces editable 3D floor plans. Enterprise Content Management API exposes RoomPlan-derived JSON and IFC exports. A separate Reconstruction API creates photogrammetry or splat captures. | Strong benchmark and import candidate for clean 3D rooms. The documented cloud reconstruction modes do not produce editable floor plans from an Android walkthrough or browser upload. |
| Matterport | Mobile or supported camera capture produces a digital twin. GraphQL Model API retrieves model data and ordered assets. | Useful for importing an existing digital twin or BIM deliverable. A larger dependency for everyday room scanning. |
| SpAItial Echo-3 Mesh | Calibrated phone frames produce a metric textured GLB and an aligned floor-plan PNG with coordinate mapping. | Useful mesh reconstruction benchmark. Separate architectural surfaces still need to be derived. |
| Meshy and Tripo | Image and multiview APIs generate 3D assets. | Fit the seller’s furniture-listing workflow. Use real dimensions to validate product scale before placement. |

## Apple RoomPlan

`CapturedRoom` exposes walls, openings, doors, windows, floors, and recognized room objects. Surfaces carry dimensions and transforms. Polygon corners describe nonuniform walls and floors where available. RoomPlan can combine multiple room captures through `CapturedStructure`. USDZ is useful for preview and exchange. For editing, export structured data from the native capture and preserve stable surface IDs, polygons, transforms, and opening relationships. The framework processes the scan on supported devices without a metered reconstruction API. Apple documents measured geometry, so test errors against tape or laser measurements before setting a fit guarantee. [RoomPlan](https://developer.apple.com/augmented-reality/roomplan/) · [CapturedRoom](https://developer.apple.com/documentation/roomplan/capturedroom) · [Polygon corners](https://developer.apple.com/documentation/roomplan/capturedroom/surface/polygoncorners) · [Multi-room capture](https://developer.apple.com/documentation/roomplan/scanning-the-rooms-of-a-single-structure)

## CubiCasa

**Verified integration path.** Embed CubiCapture using the native SDK for iOS or Android. Send the resulting scan ZIP to a backend and submit its provider-readable URL to the Conversion API. The conversion request is asynchronous and the documentation describes a delivery webhook and the Exporter API for rendered plans. CubiCasa supports scanning on compatible phones without LiDAR. A standard video upload lacks the extra capture data the service requires. The quoted five minutes is capture time for a property. [Developer overview](https://www.cubi.casa/developers/) · [iOS example](https://github.com/CubiCasa/cubicasa-ios-sdk-example-project) · [Android example](https://github.com/CubiCasa/cubicasa-android-sdk-example-project) · [Conversion API](https://conversion.docs.cubi.casa/) · [Capture requirements](https://help.cubi.casa/en/articles/3352314-frequently-asked-questions-scanning-and-floor-plans)

**Files and access.** The Integrate API exposes a CAD add-on ZIP through `delivery_assets.cad_files`. CubiCasa lists DWG, OBJ, FBX and DAE among its CAD formats. The Conversion API’s delivered model and those ordered CAD assets are distinct documented workflows. CubiCasa also lists a `property_data` JSON asset for specific accounts. Obtain a representative sample and its schema before assuming access to parametric walls, opening-to-wall IDs, units, or per-surface materials. The CAD example URL in their Integrate docs returned HTTP 403 during this review, so file contents and topology remain unverified. [Order delivery schema](https://integrate.docs.cubi.casa/get-order-by-id-20093446e0) · [CAD formats](https://www.cubi.casa/products/cad-floor-plan/) · [Property Data](https://www.cubi.casa/introduction-property-data-automation/)

**Commercial questions.** Confirm SDK and API access, CAD or Property Data entitlements, API pricing per delivered room or property, delivery timing in Nigeria, minimum property size, storage and deletion terms, and how failed captures are handled. Retail support lists standard floor plans under 24 hours and 3D products up to 48 hours for orders under 465 m². Those figures are a retail reference, and integration timing needs a quote. CubiCasa reports stronger accuracy on LiDAR devices. Use the same room and reference measurements to test both supported device types. [Turnaround](https://help.cubi.casa/en/articles/6662672-what-is-the-turnaround-time) · [Accuracy](https://help.cubi.casa/en/articles/6662584-how-accurate-are-your-floor-plans) · [Geographic limitations](https://help.cubi.casa/en/articles/9970400-geographic-limitations-to-cubicasa-services)

## Polycam

### Which capture actually produces a clean 3D room?

| Polycam flow | Input and availability | Output |
| --- | --- | --- |
| Floorplan Mode | Walk the room with a supported LiDAR iPhone or iPad. | Measured 2D plan and clean, structured 3D floor-plan model. The API identifies `floorplan` captures as Apple RoomPlan-based. |
| Space Mode with floor-plan generation | Capture in the iOS app on a LiDAR device. | Detailed LiDAR mesh, clean 3D floor plan, and 2D plan from one capture. Polycam describes the iOS non-LiDAR Space Mode result as a mesh only. |
| Object Mode / Reconstruction API `photo` | Photos in the supported app/web workflow or image keyframes submitted through the gated API. | Photogrammetry mesh. The documented photo job does not produce `floorplan` data with editable walls and openings. |
| Floorplan Digitizer | Upload a drawing, blueprint, or photo of an existing floor plan on iOS or web. Set the scale. | Editable 2D plan and a generated 3D model. Useful if a client already has a plan. |

[Capture mode comparison](https://learn.poly.cam/hc/en-us/articles/48565771018772-Which-Capture-Mode-Should-I-Use) · [LiDAR Space Mode](https://learn.poly.cam/hc/en-us/articles/36655587097620-How-to-Use-Space-Mode-with-LiDAR-enabled-devices) · [Floorplan Digitizer](https://learn.poly.cam/hc/en-us/articles/51663193537812-How-to-Digitize-a-Floorplan-in-Polycam)

Polycam’s **Floorplan Editor** is the closest product reference here for TryFurniture’s web experience. The documented Business and Enterprise editor works in the browser and on iOS. It edits walls, windows, doors, and furniture, and saved changes flow into the 3D floor plan and Spatial Report. The help article includes an interactive demo. [Floorplan Editor](https://learn.poly.cam/hc/en-us/articles/44278971384852-How-to-Use-the-Polycam-Floorplan-Editor)

### The two APIs and what we can import

**Content Management API.** Use an Enterprise workspace with `content_management` access. List captures or listen to workspace webhooks, identify the capture with floor-plan data, and request signed artifact URLs. The docs name `original_floorplan.json` as the Apple RoomPlan output, `optimized_floorplan.json` as the optimized version, and `edited_floorplan.json` as the user-edited version. Artifact availability varies by capture. The API also supports asynchronous JSON, IFC, and DXF exports for `floorplan` captures. Read `availableArtifacts` before download. The signed artifact URLs last one hour. [Content Management API](https://poly.cam/docs/api)

**Reconstruction API.** Polycam separately enables the `reconstruct` scope for approved Enterprise workspaces and bills reconstruction jobs in prepaid API credits. The documented flow creates a capture, uploads `session.zip` to a signed URL, confirms upload, and tracks completion. The archive requires at least 20 image keyframes. `frames.json` with per-frame camera poses and intrinsics is required for `splat`; `photo` can run without it. The public endpoint accepts only `photo` and `splat`, so it does not supply the RoomPlan-based output we need. I found no publicly documented embeddable floor-plan capture SDK or endpoint for creating a `floorplan` capture from TryFurniture. Ask Polycam about partner access only if embedded capture becomes a requirement for a Polycam integration. [Reconstruction API](https://poly.cam/docs/api/reconstruction) · [Enterprise access](https://poly.cam/pricing/enterprise-plan)

### What to validate before choosing Polycam

1. **Test import manually first.** Scan and edit one measured room in Polycam. Obtain the original, optimized, and edited JSON from an entitled workspace or request a sanitized sample bundle. Also obtain JSON and IFC exports if available. Check units, coordinate frame, wall IDs and corners, door and window dimensions, how each opening links to its wall, floor boundaries, and whether edits survive re-export. The public docs confirm the artifact names and origin of the original data. I did not find a public artifact body that let me verify the full JSON schema or the IFC entity mapping.
2. **Compare accuracy and effort with direct RoomPlan.** Use the same iPhone and reference measurements. Polycam’s accuracy guide reports typical wall-to-wall deviations of roughly ½ to 2 inches (about 13–51 mm) under varying conditions. Measure the specific doorway and furniture clearances ourselves, and record whether Polycam’s optimized or manually edited plan saves enough cleanup to justify an import integration. [Polycam accuracy guide](https://learn.poly.cam/hc/en-us/articles/50434745985556-How-Accurate-Are-Polycam-Scans)
3. **Automate once the import proves useful.** Give each imported room a stable source capture ID, normalize its surfaces into TryFurniture’s editable model, and preserve the original inputs for re-import. Validate that each wall can be selected and recolored and that furniture sits at the correct scale. Confirm Enterprise/API pricing, customer-facing usage, and ownership of customer captures before designing the account and workspace flow. [Pricing](https://poly.cam/pricing) · [Content Management API access](https://learn.poly.cam/hc/en-us/articles/49623303995284-Content-Management-API)

**Decision.** Use Polycam as the benchmark for scan-to-web editing and test it as an import route for designers who already scan with Polycam. Use direct RoomPlan for the first TryFurniture-owned LiDAR capture. CubiCasa remains the stronger documented option for embedded structured capture across iOS and Android.

## Alternatives

### Wizart Vision

The photo reconstruction API provides camera-relative surface and object geometry in JSON. Its examples cover walls, floors, ceilings, windows and doors and show how to use the estimates for finish visualization. Build the room shell in Three.js from the data. Ask for a reference dimension and allow manual correction of occluded boundaries and openings. Test whether available photos cover the full room and whether the provider can reconcile multiple views. Confirm which calls and allowances are included in the developer plan. [Reconstruction](https://wizart.ai/reconstruction) · [Developer pricing](https://wizart.ai/vision-api-for-developers) · [Door visualizer example](https://wizart.ai/blog/how-to-build-door-visualizer-using-vision-api)

### Matterport

The GraphQL Model API can access unlocked OBJ and point-cloud assets and order/download paid add-ons such as MatterPak, E57 or BIM where eligible. The Showcase SDK controls the viewer. Matterport separately documents a beta Enterprise Import API for creating a Matterport model from a supported E57 file. Confirm customer-facing integration terms and asset fees. An OBJ or E57 needs downstream processing for editable walls, and a BIM deliverable is the more relevant format if we need architectural entities. [Model API](https://developers.matterport.com/api/model/overview/) · [Add-on orders](https://developers.matterport.com/api/model/ordering-addons/) · [Import API](https://developers.matterport.com/api/import/guide/) · [Developer pricing and availability](https://support.matterport.com/s/article/Developer-Tools-Pricing-and-Availability?language=en_US)

### SpAItial Echo-3 Mesh

`echo-3-mesh` returns a metric-scale textured GLB plus a top-down floor-plan image and pixel-to-world mapping. It accepts a ZIP of calibrated, timestamped phone frames, with optional ARKit or ARCore trajectories. The API publishes $20 plus $0.01 per frame and typical processing of 45 minutes to three hours. Treat the textured mesh as measured reference geometry and test whether clean walls and openings can be recovered reliably enough for our editor. [Capture API](https://docs.spaitial.ai/api/capture-worlds) · [Exports](https://docs.spaitial.ai/api/exports)

### Meshy and Tripo

Both vendors document generating individual 3D assets from multiview inputs. Keep this workflow for marketplace furniture and validate generated dimensions against measurements provided by the seller. Handle furniture and room surfaces as independent objects in the editor. [Meshy multiview API](https://docs.meshy.ai/en/api/multi-image-to-3d) · [Tripo multiview API](https://developers.tripo3d.ai/en/docs/generation-multiview-to-model/p)

## Integration and acceptance test

1. Capture with RoomPlan in the iPhone companion. For a CubiCasa pilot, embed the appropriate native SDK and track submitted, processing, delivered, and failed states in the backend. The browser opens the finished room under the same account. Offer Wizart as an independent photo-based flow only if the trial supports the intended layout quality.
2. Save a versioned room model in meters with floor polygons, wall surfaces, opening geometry linked to walls, orientation, source, and any manual corrections. Treat detected furniture as optional. Store marketplace items as listing and variant IDs plus position and rotation. Use GLB for delivered mesh assets and USDZ for device workflows that need it. Keep editable room data available independently of either file format.
3. Scan and measure the same furnished room, including two perpendicular walls, a diagonal, ceiling height, a doorway, and a window. Compare RoomPlan on LiDAR with CubiCasa on iOS and a supported Android phone. Record capture and delivery time, dimensional error per feature, missing or incorrectly positioned openings, and cleanup time. Run Wizart separately on a normal room photo and record which surfaces require manual correction.
4. Verify in the browser that the designer can select and recolor a single wall, replace the floor finish, place a known-width sofa, and reopen the client link without changing alignment or scale. Set accuracy thresholds with designers based on what they need to verify furniture fit and door clearance.

The supplied [comparison article](https://roomagen.com/blog/floor-plan-apis-compared-2026) was a discovery lead. Implementation decisions above rely on provider documentation and clearly identified open questions.
