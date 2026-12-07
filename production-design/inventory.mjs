const groups = [
  ['Shop', 'web', `
home|Marketplace home|Discover buyable, true-size furniture and navigate to browse, shops or selling.|browse,product,sell
browse|Browse furniture|Search by name, category, Lagos delivery area, price and maximum width, depth or height.|results-empty,product
results-empty|No matching furniture|Keep the active size and location filters visible and let the shopper change one or reset them.|browse
product|Product details|Compare seller photos, actual dimensions, availability and delivery before adding a piece to the bag.|product-3d,ar-launch,shop,bag
product-unavailable|Product unavailable|Show when a saved listing sold out or was removed, and offer other pieces from the shop.|shop,browse,saved
product-3d|Product 3D viewer|Inspect the model in a full viewer with orbit, zoom and reset. Disclose when the model came from photos.|product,ar-launch
ar-launch|Open a preview in AR|Explain true-size placement and route a compatible phone to its system viewer. Offer a phone handoff on desktop.|ar-system,photo-room,product-3d
ar-system|Browser-to-AR preview|Show the experience after the web viewer hands a product or saved room to the operating system. System control details vary by platform.|photo-room,product
photo-room|Room-photo preview|Upload a room image and align furniture visually. Explain that this preview does not measure the real room.|product,photo-upload-error
photo-upload-error|Room photo could not load|Keep the chosen piece and recover by uploading a supported image or returning to 3D.|photo-room,product-3d
shop|Seller storefront|Show who sells the furniture, where they deliver and their published catalogue.|product,browse
bag|Shopping bag|Group by seller, confirm quantities, flag unavailable items and estimate the total.|checkout,request,bag-empty,product-unavailable
bag-empty|Empty shopping bag|Return to browsing and keep recently saved products accessible.|browse,saved
checkout|Checkout and delivery|Collect contact and delivery details, disclose the cost by seller and review the full amount before payment.|payment,bag,delivery-unavailable
delivery-unavailable|Delivery area unavailable|Show which seller cannot fulfil the address and keep the other pieces available.|checkout,bag,request
payment|Payment handoff|Keep the order total visible while the payment provider collects payment in its own hosted flow.|order-success,payment-failed
payment-failed|Payment could not be confirmed|Retain delivery and bag details and avoid implying an order is paid before confirmation.|payment,checkout
order-success|Order confirmed|Provide the reference and separate seller shipments, with a link to the order.|order-detail,browse
request|Request a quote|Let customers ask vendors about availability, a made-to-order piece or delivery for a saved room.|request-sent,shared-room
request-sent|Quote request sent|Confirm which shops received the request and how the customer can follow it.|support-inbox,shared-room
`],
  ['Account & support', 'web', `
sign-in|Sign in|Offer email and Google. Preserve the intended web destination after authentication.|sign-up,reset-password,device-approve,profile
sign-up|Create an account|Create the shared identity used by the marketplace and designer companion.|verify-email
verify-email|Verify your email|Keep the destination and offer resend with a cooldown or change email.|profile,sign-in
reset-password|Reset password|Request a recovery email with a privacy-preserving confirmation.|set-password,sign-in
set-password|Choose a new password|Validate reset link and password, then return to sign-in.|sign-in
profile|Account settings|Manage name, contact information, security and account deletion requests.|addresses,notifications,delete-account
delete-account|Request account deletion|Explain the impact on access, orders and shared links before confirmation.|profile,support
addresses|Saved addresses|Manage saved delivery addresses and select the default.|address-edit,checkout
address-edit|Add or edit an address|Capture a Nigerian delivery address, city and landmark with errors at field level.|addresses,checkout
orders|Your orders|Find recent purchases and separate payment status from fulfilment status.|order-detail
order-detail|Order details and tracking|Show seller shipments, payment reference, delivery updates and support options.|return-request,support-inbox
return-request|Request return or report an issue|Choose affected pieces, describe the issue and attach supporting photos.|support-inbox,order-detail
saved|Saved furniture|Organize a shortlist and continue to product or shopping bag.|product,bag
notifications|Notifications|See changes to orders, listings, and rooms and follow them to their source.|order-detail,seller-status,project
support|Help centre|Find help and access the contact form or existing support conversations.|support-inbox
support-inbox|Messages and support|Keep purchase requests, vendor replies and support cases in one accountable thread.|order-detail,request
policy|Policies and terms|Provide organized access to privacy, terms, delivery and returns policies.|support
not-found|Page unavailable|Offer navigation back to the marketplace or help when a route is unavailable.|home,support
`],
  ['Design & client sharing', 'web', `
projects|Designer projects|See rooms, saved versions and sharing state before opening the companion.|project-new,project,device-approve
project-new|Create a project|Name the project and room to make it available on the designer’s phone.|project,device-approve
project|Project and product list|Inspect the saved version and its products before opening AR or creating a share link.|share-settings,device-approve,shared-room
device-approve|Connect the Unity companion|Approve a short-lived pairing code after signing in to the same marketplace account.|sign-in,project
share-settings|Room sharing settings|Publish or revoke access to a saved version and control which pieces clients can buy.|project,shared-room,share-unavailable
shared-room|Client room preview|Open a saved design without an app, inspect it in 3D or AR and buy the exact pieces.|ar-launch,bag,request
share-unavailable|Shared room unavailable|Handle revoked or expired access and guide the client back to the designer or browse.|home,browse
`],
  ['Seller workspace', 'web', `
sell|Sell on TryFurniture|Explain shop setup, guided capture, generation review and fulfilment responsibilities.|sign-up,shop-setup
shop-setup|Set up a shop|Capture shop identity, contact details and service area before publishing.|seller-dashboard,shop-settings
seller-dashboard|Seller overview|Surface urgent review feedback, quote requests, and orders ready for fulfilment.|seller-listings,seller-inbox,seller-orders
seller-listings|Manage listings|Find drafts, processing, review, live and paused listings and resume the correct step.|seller-details,seller-status,seller-edit
seller-details|New listing · details|Enter actual measurements, category, materials, price and availability.|seller-photos,seller-listings
seller-photos|New listing · product photos|Assign four required views and validate size, blur, brightness and completeness.|capture,seller-photo-retry,seller-review
capture|Guided product camera|Frame the correct view, label the next angle and offer upload when camera access is unavailable.|capture-check,seller-photos,seller-photo-retry
capture-check|Confirm captured view|Show the accepted frame and give the seller a chance to retake it before continuing.|capture,seller-photos
seller-photo-retry|Retake a product photo|Show the failed photo, state what failed validation and allow replacement.|capture,seller-photos
seller-review|New listing · review|Check all photos, measured dimensions and costs before submitting.|seller-fee,seller-photos
seller-fee|Confirm listing fee|Explain the charge and start generation only when the fee is confirmed.|seller-generating,payment-failed
seller-generating|Model generation progress|Show stages and allow exit while a durable job finishes in the background.|seller-status,seller-generation-failed
seller-generation-failed|Model generation failed|Provide a recovery path and keep seller photos and details available.|seller-photos,seller-billing,support-inbox
seller-status|Listing status and feedback|Track generation and moderation. Show scale and any reviewer feedback.|seller-approved,seller-edit,seller-photo-retry
seller-approved|Approved and ready to publish|Preview the approved model and confirm when the listing should go live.|seller-live,seller-edit
seller-live|Listing is live|Confirm the published listing URL and open its listing or inventory controls.|product,seller-edit,seller-listings
seller-edit|Edit a published listing|Update stock, price and delivery. Require a new model review when physical dimensions or geometry change.|seller-listings,seller-photos,seller-status
seller-inbox|Quote requests|Read, reply and record availability or delivery confirmation per buyer request.|seller-orders,support-inbox
seller-orders|Seller orders|Filter paid orders and surface shipments awaiting action.|seller-fulfilment
seller-fulfilment|Fulfil an order|Review order lines, add tracking and update the delivery estimate.|seller-orders,order-detail
seller-billing|Seller billing and payouts|Separate listing fees, refunds and seller payouts and provide receipts.|seller-fee,support-inbox
shop-settings|Shop and delivery settings|Manage storefront, location, delivery zones, lead time and payout setup state.|shop,seller-dashboard
`],
  ['Operations', 'web', `
admin-overview|Operations overview|Find urgent review, fulfilment, provider and support work.|admin-queue,admin-orders,admin-costs
admin-queue|Model review queue|Prioritize submitted items and see what needs manual review.|admin-review,admin-catalogue
admin-review|Review a 3D listing|Compare source photos, true measurements and the generated model. Approve, regenerate or request changes.|admin-decision,admin-queue
admin-decision|Record review decision|Require a reason for changes or rejection and record the corresponding audit event.|admin-queue,admin-audit
admin-catalogue|Manage catalogue|Search and moderate listings, review publication history or pause a listing.|admin-review,admin-audit
admin-sellers|Manage sellers|Review onboarding, seller profile and fulfilment history with role-based controls.|admin-seller,admin-audit
admin-seller|Seller operations record|Review an individual vendor’s verification status and issues before taking actions.|admin-catalogue,admin-sellers
admin-orders|Orders and cases|Monitor fulfilment, return and payment exception queues without editing payment truth.|admin-case,admin-overview
admin-case|Investigate a case|Read evidence, respond, escalate or record a refund decision with an audit trail.|admin-orders,admin-audit
admin-costs|3D jobs and costs|Track jobs, provider credit use, retries and per-model spend.|admin-review,admin-overview
admin-audit|Audit and permissions|Inspect access changes and sensitive actions across reviews, orders and sharing.|admin-overview,admin-sellers
`],
  ['Unity companion', 'phone', `
app-welcome|Welcome|Introduce the designer companion and direct the designer to shared marketplace authentication.|app-sign-in
app-sign-in|Designer sign-in|Offer native Sign in with Apple on iOS and marketplace account pairing. Return to the current project after approval.|app-pair,app-projects
app-sign-in-android|Designer sign-in on Android|Open browser pairing from Android and return to the designer’s projects.|app-pair,app-projects
app-pair|Approve device pairing|Display the expiring pairing code and browser handoff.|app-projects,device-approve
app-pair-expired|Pairing expired|Offer a new code without clearing the local room state.|app-pair
app-projects|My projects|Find synced draft rooms and open or create a project.|app-new,app-project,app-settings
app-no-projects|No projects yet|Start the first synchronized room or reopen an existing project after refresh.|app-new
app-new|New room|Create a named room and associate it with a project.|app-project,app-permission
app-project|Project details|See latest saved version, pieces, and share status. Start or resume the room.|app-scan,app-restore,app-share
app-permission|Camera access|Explain the need for live camera tracking before an OS permission prompt.|app-scan,app-camera-denied
app-camera-denied|Camera access blocked|Open device settings or go back to the account’s saved projects.|app-permission,app-project
app-ar-service|Android AR service setup|Guide supported Android devices to install or update device AR services.|app-scan,app-unsupported
app-unsupported|AR unavailable|Give supported alternatives for incompatible devices or unavailable AR services.|app-project,shared-room
app-scan|Scan the floor|Guide the designer toward a well-lit floor and show when the placement reticle is locked.|app-editor,app-tracking
app-catalogue|Catalogue drawer|Browse published, AR-ready listings and filter by category, price or maximum size.|app-filters,app-product,app-no-results
app-filters|Catalogue filters|Filter locally purchasable pieces by category, price, city and measured size.|app-catalogue,app-no-results
app-no-results|Catalogue has no matches|Keep filters visible and recover by removing or clearing them.|app-filters,app-catalogue
app-product|Furniture detail sheet|Check seller, model, dimensions and price before placing the piece.|app-loading-model,app-catalogue
app-loading-model|Loading furniture model|Show download progress and allow cancellation without changing the current room.|app-placement,app-load-error,app-catalogue
app-placement|Place a piece|Show the placement preview and floor reticle, then tap once to anchor at true size.|app-editor,app-tracking
app-editor|Live room editor|Keep the camera usable and show access to catalogue, placed items, saving and project navigation.|app-selected,app-catalogue,app-pieces,app-save
app-selected|Move and rotate a piece|Select with a tap, drag along the floor and twist with two fingers. Keep remove and replace available.|app-replace,app-remove,app-editor
app-replace|Replace a piece|Compare alternatives and keep the old position and rotation when swapping.|app-selected,app-catalogue
app-remove|Remove a placed piece|Make the undo path visible after removing an item.|app-editor,app-pieces
app-pieces|Placed pieces|Show quantities, model names and total, with tap-to-select.|app-selected,app-save
app-tracking|Tracking paused|Keep the existing layout while tracking recovers. Ask for a slow scan of the floor.|app-editor,app-scan
app-save|Save room|Commit products and transforms to the account and show the current save status.|app-saved,app-conflict,app-offline
app-saved|Room saved|Confirm the saved version and offer sharing or continued editing.|app-share,app-editor,app-project
app-conflict|Room changed elsewhere|Offer loading the newer version or saving a copy to prevent overwriting work.|app-restore,app-save
app-restore|Restore saved layout|Explain that restoring requires placing the saved layout relative to a new floor anchor.|app-scan,app-editor
app-share|Share with a client|Generate a share link for the saved version, copy or share through the OS, and show the link scope.|shared-room,app-project
app-share-sheet|System share handoff|Show the link going to the phone's platform share sheet. Destinations depend on the installed apps.|app-share
app-offline|Offline or sync interrupted|Keep the current layout and retry when internet access returns.|app-save,app-editor
app-load-error|Furniture failed to load|Keep the current room intact and let the designer retry the failed model or choose a different one.|app-catalogue,app-editor
app-leave|Leave with unsaved changes|Let the designer save, keep editing or discard local changes.|app-save,app-editor,app-project
app-settings|App settings and account|Show signed-in identity, preferences, help and sign-out controls.|app-sign-in,app-unsupported,app-projects
`],
];

export const sections = groups.map(([name, platform, rows]) => ({
  name, platform, screens: rows.trim().split('\n').map(line => {
    const [id, title, purpose, next] = line.split('|');
    return { id, title, purpose, next: next.split(','), group: name, platform };
  }),
}));
export const screens = sections.flatMap(section => section.screens);
export const byId = Object.fromEntries(screens.map(screen => [screen.id, screen]));
