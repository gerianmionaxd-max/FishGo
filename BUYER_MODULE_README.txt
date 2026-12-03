FISHGO BUYER MODULE - DEVELOPMENT BUILD

Included:
- Startup unified FishGo sign-in / sign-up screen (Buyer or Seller, handled by Pages/Auth/AuthPage)
- Buyer registration and login endpoints (BCrypt password hashing)
- Public available-product browse/search endpoint
- Buyer home, cart, checkout, order list/tracking status, profile and favorites placeholder pages
- Multi-seller cart is split into one order per seller at checkout
- COD checkout creates orders through the existing seller order API
- GCash choice is deliberately blocked with an explanatory message until PayMongo credentials, merchant approval, payment intent/checkout flow, and signed webhook verification are configured.
- FishGo logo and SVG icon set compiled into the app (see docs/UI_REDESIGN.md for the icon pipeline).

Important incomplete items before production:
1. No live PayMongo integration or automatic seller payouts. These require PayMongo marketplace/linked-account approval, merchant credentials and server-side webhook verification.
2. Delivery fees are currently set to zero. Configure an approved barangay fee table before launch.
3. Favorites are a UI placeholder and are not yet persisted to the buyer account.
4. Ratings/reviews UI and API are not implemented in this first buyer build.
5. Authentication currently returns buyer IDs but does not use JWT/session authorization. Protect all buyer/seller endpoints before deployment.
6. Multi-seller checkout creates seller orders sequentially, not as one atomic transaction. Production checkout needs idempotency, stock reservation, payment reconciliation and rollback handling.
7. Buyer registration/login and product browsing require the existing MongoDB configuration and running API.

Note: the seller and buyer UI was redesigned on this branch - see docs/UI_REDESIGN.md.

Local Android emulator:
API terminal: dotnet run --urls "http://0.0.0.0:5120"
Second terminal from MobileApp folder:
adb reverse tcp:5120 tcp:5120
dotnet build -t:Run -f net11.0-android

Build errors (aapt2 APT2098/APT2261, INSTALL_FAILED_*, exit code 9009):
see docs/BUILD_TROUBLESHOOTING.md. APT2098/APT2261 on the MAUI Essentials
fileprovider xml is an environment problem (protected folder / stale obj /
too-deep build path), not a code problem.

The environment used to prepare this archive did not have the .NET SDK, so no MAUI/API compile or emulator test was possible. Build and resolve any compiler diagnostics locally before replacing the original project. Keep a backup of the original project.
