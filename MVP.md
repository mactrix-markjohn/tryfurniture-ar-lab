# TryFurniture MVP

## Run the marketplace locally

The live backend is the repurposed Firebase project **TryFurniture** (`mkebliv-4057f`). Its existing default Firestore database is in `nam5` (United States). Firestore rules and catalogue indexes are deployed, database deletion protection is enabled, and email/password and Google sign-in are configured. Web, iOS, and Android apps are registered. The sign-in support email uses the existing project owner's address.

The website offers **Continue with Google** and email/password sign-in. Both create the same server-verified session used for listing and room permissions. Apple is enabled as a Firebase provider for the native Unity iOS app. Its native Unity UI, Sign in with Apple capability, token exchange, and device verification are pending. Apple sign-in is scoped to the mobile app.

On this Mac, `marketplace/.env.local` connects the marketplace to the live backend using the existing Firebase CLI login. The Google credential file is stored in the ignored `marketplace/.data/credentials/` directory with owner-only file permissions. Start the live-backed app from `marketplace/` with Node.js 24.12 or later and `npm run dev`. Source photos and model files are stored in `mkebliv-4057f.appspot.com`. The marketplace server enforces owner access to source photos and unpublished models. Published models are available through the public catalogue API.

The project uses Blaze billing linked to **My Billing Account 3**, as approved on November 18, 2026. Firestore and Storage rules deny direct client access. Server credentials and endpoint ownership checks control access. Hosting remains assigned to the separate `mactrixxr-tryfurniture` site in `mactrix-xr-space`. The custom domain and online application deployment are pending.

### Local emulator mode

From the repository root, start the Firebase emulators with the Firebase CLI and Java installed.

```sh
firebase emulators:start --only auth,firestore --project demo-tryfurniture
```

In another terminal at the repository root, run these commands with Node.js 24.12 or later.

```sh
cd marketplace
npm ci
npm run dev:firebase
```

Open [the marketplace](http://127.0.0.1:3000/#seller) and create an account. Select **New listing → Use a sample model**. Pick the sofa, armchair, or coffee table. Enter a product name, shop name, and price. Continue through the photo and preview stages, inspect the generated preview, then publish. The sample models use their known dimensions and consume no Tripo credits. Emulator accounts, listings and rooms stay in the emulators. Media stays in `marketplace/.data/firebase/`.

### Local staging preview

With the Firebase emulators running, use the separate preview build from `marketplace/`.

```sh
TRYFURNITURE_PREVIEW=1 npm run build
TRYFURNITURE_PREVIEW=1 PORT=3105 npm run start -- --firebase
```

Open the [seller workspace in preview](http://127.0.0.1:3105/sell). Preview uses a separate build directory and supports sample model generation with the emulator. The live-backed local app continues to use its own build on port 3000.

### Connect a development phone

Run `MARKETPLACE_HOST=0.0.0.0 npm run dev` from `marketplace/` to bind the Firebase-backed application and worker to the Mac’s local network. Use a development build, keep both devices on the same trusted Wi-Fi, and enter the Mac’s address (for example, `http://192.168.1.182:3000`) in the Unity app’s **Marketplace address** field. On the phone, allow local network access when asked. Use the default HTTPS URL when a hosted marketplace is deployed.

## Generate the first real piece

Select **Tripo photo generation** in the seller form. The local marketplace uses the signed-in Tripo CLI account on this Mac. If the CLI is signed out later, `tripo login --region ov` opens Tripo’s browser authorization. Use four separate JPEG or PNG photos under 8 MB each, labelled front, left, back and right. Keep the whole piece in frame and measure its width, depth and height in centimetres. A live submission consumes Tripo credits. [Tripo browser sign-in](https://developers.tripo3d.ai/en/docs/cli)

The worker saves the GLB at the seller’s measured width, positions its base at floor level, and compares the resulting height and depth against the seller’s measurements. A deviation over 10% keeps AR disabled for that listing. Review orientation, silhouette and finish against the source photos before publishing.

## Open the Unity project

Open `unity/TryFurnitureAR/` with Unity **6000.5.5f1** and choose **TryFurniture → Open Room Designer**. The scene uses URP, AR Foundation, ARKit, ARCore, XR Simulation and glTFast. For an Editor test, use the Game view with XR Simulation and the default loopback address. For a physical test, use a development build.

1. Choose **Connect marketplace account**. Compare the code with the one in the browser, sign in, approve the connection, and return to the app.
2. Open **Browse furniture**, choose a published AR-ready listing, and tap a scanned floor to place the piece. Each model gets a soft contact shadow.
3. Tap a piece to select it. Drag it to move it, or twist with two fingers to rotate it. In the Editor, the scroll wheel rotates the selected piece.
4. Choose **Save room**, name the layout, and save it to your account. **My rooms** loads earlier layouts. Choose one and tap the floor to anchor it in the current session.
5. Choose **Share room** after saving. The web link opens an immutable copy of that layout with a grouped 3D viewer, the exact listings and quantities, and an order request form. Model Viewer passes the grouped GLB to Android Scene Viewer and can export the model to USDZ for iPhone Quick Look at launch. Links from a local development server require access to the same network.
6. Submit a request from the shared page. Each vendor can see their pieces, the delivery area, and the buyer’s contact details in **Seller workspace → Order requests**.

The local workflow uses browser account pairing. Native Sign in with Apple, public hosting, and live payment and fulfilment are still pending. Unity Pipeline and the Unity CLI MCP are configured for this project. [Unity MCP documentation](https://docs.unity.com/en-us/unity-cli/replace-mcp-server-unity-cli)

## Room Scan research

See [Room Scan provider research](ROOM-SCAN-RESEARCH.md) for the verified SDK and API comparison, output formats, and same-room acceptance test. Start with Apple RoomPlan on supported iPhones and evaluate CubiCasa for Android and non-LiDAR capture.

TryFurniture needs an editable room model with measured walls, floors, doors, and windows. Store those surfaces as separate geometry so the web designer can change finishes and place marketplace furniture at real scale.

Evaluate **SpAItial Echo-3 Mesh** (`echo-3-mesh`) as a reconstruction provider. It takes calibrated phone captures and outputs a metric-scale textured GLB and an aligned floor-plan image. The documented floor-plan export provides pixel-to-world coordinates. TryFurniture would still need to derive or trace editable surfaces from the export. Use Apple RoomPlan as the benchmark for structured surfaces. Compare both on the same measured room before choosing a production path.

The Echo-3 Mesh API lists $20 plus $0.01 per frame and typical processing of 45 minutes to three hours. For the first comparison, import one exported GLB into the web editor and check floor alignment, wall and doorway dimensions, and finish editing before building the capture integration. [Capture API](https://docs.spaitial.ai/api/capture-worlds) · [Exports](https://docs.spaitial.ai/api/exports) · [Apple RoomPlan](https://developer.apple.com/augmented-reality/roomplan/)
