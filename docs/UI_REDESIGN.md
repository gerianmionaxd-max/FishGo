# FishGo UI redesign — implementation notes

This branch reworks the visual layer of the FishGo mobile app. **No API routes,
request shapes or business rules were changed.** Everything below talks to the
endpoints that already existed.

---

## 1. Why your SVG icons never appeared

Two separate faults, both fixed:

**a) The icons were never compiled into the app.**
`MobileApp.csproj` declared:

```xml
<MauiImage Include="Resources\Images\*" />
```

That glob is **not recursive**, and your icons live in the sub-folder
`Resources/Images/FishGoIcons/`. So none of them were ever turned into Android
drawables. They were in the repository but not in the APK.

**b) The files used `stroke="currentColor"`.**
Lucide-style exports paint with `currentColor`, which is a CSS keyword. MAUI's
SVG rasteriser cannot resolve it, so even after being included the icons would
have compiled to fully transparent PNGs.

Fixes:

- `MobileApp.csproj` now includes `Resources\Images\FishGoIcons\*.svg`
  explicitly, with `BaseSize="24,24"`.
- `tools/generate-icons.py` regenerates the whole set with **explicit hex
  stroke colours** and emits the tone variants the UI needs (a MAUI `Image`
  cannot be tinted at runtime without CommunityToolkit).

Regenerate at any time with:

```bash
python3 tools/generate-icons.py
```

Names follow `ic_<icon>[_<tone>].png` — e.g. `ic_home_teal.png`,
`ic_search_muted.png`, `ic_cart_white.png`. Reference them from XAML directly,
or through `Controls/AppIcons.Source(AppIcons.Home, AppIcons.Teal)` from C#.
`scripts`-free and safe to re-run: it clears stale files first.

**The logo had the same class of bug:** XAML asked for `fishgo-logo.webp` while
the file is `fishgologo.webp`, and `.webp` is not a format the resizetizer
handles reliably. It is now `fishgologo.png`, plus a transparent, wordmark-free
`brand_mark.png` derived from it for in-app headers, and `brand_icon.png` for
the launcher icon.

---

## 2. Design system

`Resources/Styles/Colors.xaml` and `Resources/Styles/Styles.xaml` are rewritten
as a small design system, so screens stop inventing their own spacing.

**Palette** — warm paper canvas `#F5F7F5`, white surfaces defined by hairline
`#E4E9E7` borders, deep-sea ink `#0B3B54` / `#0C2E3C` for structure, one teal
accent `#0E7C86`, and a muted brass `#B07B3D` used only for money and ratings.

**Type** — `Display`, `PageTitle`, `SectionTitle`, `MicroLabel` (small-caps
eyebrow), `CardTitle`, `StatValue`, `Price`, `Description`, `Caption`,
`BodyStrong`, `FieldLabel`.

**Components** — `Card`, `CardTight`, `HeroCard` (the only shadowed surface),
`Inset`, `IconTile`, `IconTileAccent`, `Hairline`, `PrimaryButton`,
`AccentButton`, `GhostButton`, `QuietButton`, `SmallButton`, `IconButton`,
`InputShell` + `InputField`/`InputEditor`/`InputPicker`.

Editorial rules applied throughout: one idea per card, generous white space,
hairlines instead of drop shadows, and numbers set large so the eye lands on
them first. Emoji used as iconography (🐟 📦 📊 ⌂ ▤ ●) is gone — it rendered
differently on every device and was the main reason the seller side read as
generic.

---

## 3. Login: one screen, four flows

The old app opened on a "Choose Role" screen that only pushed you into a second
screen before you could type anything. That is gone, along with the separate
buyer and seller login pages.

`Pages/Auth/AuthPage.xaml` is now the app's root screen (`Route="auth"`):

- Deep-sea hero with the brand mark and one line of promise.
- A white sheet lifting over the hero holds the form.
- Segmented `Sign in / Create account`, segmented `Buyer / Seller`.
- Fields adapt: registration adds name, mobile and confirm-password; the seller
  variant adds store name.
- Client-side validation is shown **inline** in a banner instead of as popups.
- Password reveal, busy state (`Signing in…`), and automatic sign-in right after
  registration.
- Errors from the API (`message` in the JSON body) surface in the same banner.

Endpoints used, unchanged: `api/buyers/login`, `api/buyers/register`,
`api/sellers/login`, `api/sellers/register`.

---

## 4. Buyer side — lean discovery

`Pages/Buyer/` is split into three readable files instead of one 62-line file of
dense one-liners:

- `BuyerSession.cs` — session, cart and models.
- `BuyerChrome.cs` — shared primitives (chips, pills, photo frames, tab bar).
- `BuyerPages.cs` — Home, Cart, Orders, Saved, Profile.

The home screen follows the pattern you asked for (Shopee-style discovery, kept
calm rather than busy):

- Navy header with brand mark, delivery pin, and a white search pill.
- Horizontal category chips on the canvas edge (categories match the seller's
  picker exactly).
- A single-column "Today's catch" feed: large photo, category eyebrow, name,
  price per kilo, stock pill (amber when under 5 kg), save-to-favourites heart
  and a one-tap add button.
- Tapping a card opens a slide-up product sheet with a 0.5 kg stepper and a live
  total before adding to the cart.
- Bottom tab bar with real icons and an active-tab rule.
- Polished empty, loading and error states.

Cart keeps the original checkout rules: one order per seller, delivery fee 0,
cash on delivery only, and GCash still explains that merchant credentials are
required before it can go live.

---

## 5. Seller side — refined ocean

- **Dashboard** — greeting, a single navy store hero, four hairline statistic
  cards with tinted icon tiles, and one ruled "Store management" card containing
  the three destinations. The overview now also refreshes on `OnAppearing`, so
  numbers are not stale after adding a product.
- **Tab bar** — real SVG icons with a teal active rule (was `⌂ 🐟 ▤ ●`).
- **Products** — count chip, compact "Add product" button, photo-forward rows
  with category eyebrow, price, stock, a small Edit button and availability.
- **Orders** — pill filters, order cards with status chips (existing status
  colour bindings kept), total emphasis and an "Open order" action.
- **Analytics** — revenue hero, pending/completed pills, secondary figures,
  restyled chart rows and a quieter best-seller ranking.
- **Profile** — identity card with avatar/initials and status pill, camera and
  gallery actions, grouped personal/business fields, edit → save/cancel flow
  preserved.
- **Add/Edit product** and **order details** — headers, field labels, photo
  placeholders and buttons brought onto the same system.

---

## 6. Build & verify (this sandbox has no .NET SDK)

The redesign was written against MAUI idioms and verified statically:

- every XAML file parses as valid XML;
- every `{StaticResource ...}` key exists in the dictionaries;
- every `Clicked`/`Tapped`/... handler name exists in its code-behind;
- every `ic_*.png` reference exists in `Resources/Images/FishGoIcons`;
- no control referenced from code-behind is missing from its XAML;
- braces/parens balanced in every C# file.

It has **not** been compiled or run. On your machine:

```bash
# API
dotnet run --urls "http://0.0.0.0:5120"

# app (from CSharp-Mobile-Development/MobileApp)
adb reverse tcp:5120 tcp:5120
dotnet build -t:Run -f net11.0-android
```

If the build complains, the likely candidates are API-shape drift between the
installed MAUI version and the styles used here (`Label.TextTransform`,
`Border.StrokeShape`, `Shadow`). Nothing structural was changed.

---

## 7. Second UI pass (buyer + auth fixes)

Five issues from the emulator screenshots, and what changed:

1. **Buyer / Seller toggle was dead.** MAUI hands a `Tapped` handler the *view*
   that owns the recogniser, so `(sender as TapGestureRecognizer)?.CommandParameter`
   was always `null` and the role fell back to buyer. Both switchers (role and
   Login/Register) now read `TappedEventArgs.Parameter`.
2. **"New to FishGo? Create an account" removed** from the bottom of the auth
   card — the *Create account* segment above already does the same job.
3. **Profile card overlap fixed.** The avatar and the text block had both been
   added to cell `(0,0)` of the identity grid, which painted the initial and the
   hatch pattern over the name. Each child now gets its own column, and the whole
   card is a button that opens **Profile details**.
4. **Stray headings removed** from the top of the Saved, Orders and Profile tabs
   (the top bar already names each page).
5. **Shops carousel + newest-first feed** on the buyer home.

### New endpoints

| Method | Route | Purpose |
| --- | --- | --- |
| `GET` | `/api/buyers/{buyerId}/profile` | name, email, phone, picture |
| `PUT` | `/api/buyers/{buyerId}/profile` | update name + mobile number |
| `POST` | `/api/buyers/{buyerId}/profile/image` | profile picture upload (≤ 5 MB, jpg/png/webp) |
| `GET` | `/api/shops` | public shop directory (no email, phone or status) |

Uploads land in `wwwroot/buyer-images`; the previous file is deleted so the
folder does not grow. Buyer login now also returns `profileImageUrl`, and
`GET /api/products` is already sorted `CreatedAt` descending, so the feed is
newest-first both server- and client-side (the app sorts again defensively and
flags anything listed in the last 48 h with a `NEW` pill).

Buyer-side pages added: `Pages/Buyer/BuyerProfileDetailsPage.cs`, registered as a
Shell route next to the other buyer pages.

---

## 8. Seller dashboard polish + order lifecycle

### Dashboard

- The greeting reads **"Welcome, {first name}"** and the hero shows the real store
  name. Both come from `GET /api/sellers/{id}/profile`, not only from the query
  dictionary that login passes in — so they survive a refresh, a deep link, or a
  profile edit on another page (the query values are still used as an immediate
  fallback so the header never flashes a placeholder).
- The four overview tiles put the **number first and the icon on the right**
  (`Grid ColumnDefinitions="*,Auto"`, icon spans both rows), instead of the icon
  floating in the middle above the figure.
- Removed the decorative **"Store active"** pill, its hint line and the **LIVE**
  chip next to "Store overview". A green dot that never changes state was noise.

### Orders: a seller can finally accept or reject one

`Pending` used to hide the entire actions card, so a new order offered no button
at all — it could only sit there. The card now shows for `Pending` with:

- **Confirm order** → `PUT /api/orders/{id}/status { status: "Confirmed" }`
- **Decline** → `… { status: "Rejected" }` (confirmed first, since it is final)

Each transition then continues the existing chain: Confirmed → *Start preparing*
→ Preparing → completion photo/message → *Ready for delivery* → *Mark as
completed*. The status pill on the same screen re-renders from the server value
after every update.

`SellerOrderPage` now reloads in `OnAppearing`, so returning from the details
screen shows the new status in the list without tapping a filter.

### The buyer sees it

`BuyerOrdersPage` reloads on appearing, gains **pull-to-refresh**, and polls the
order list every 10 seconds while the tab is visible (stopped in
`OnDisappearing`). Polling compares an id+status snapshot and only rebuilds the
list when something actually changed, and a failed background poll never
replaces a good list with an error card.

---

## 9. Payments: manual GCash settlement + cash on delivery

Shopee-style automatic payment needs an escrow gateway (PayMongo merchant approval,
API keys, a public webhook). Without it, the app does the same job by hand, with
the seller as the verifier — the only party who can actually see the money.

### Where the money goes

Each seller saves a **GCash number + account name** in their profile. The buyer
pays that number directly, so the seller can check their own GCash history rather
than trusting a screenshot. The payee details are **snapshotted onto the order**
at creation (`PayeeGCashNumber`, `PayeeGCashName`), so the account shown to a
buyer cannot change under an open order.

### Flow

```
checkout (GCash)  ->  order placed, PaymentStatus = Unpaid
                  ->  Pay with GCash screen (payee, amount, steps)
                  ->  buyer pastes reference + optional screenshot
                  ->  PaymentStatus = AwaitingVerification
seller opens order -> Payment card: reference + screenshot
                  ->  Approve  => Paid      (order can now be accepted)
                  ->  Reject   => Rejected  (buyer may send a new reference)
```

`Cash on Delivery` is never held back: the seller taps **Mark cash received**,
which sets `Paid` the same way.

### Rules

| Rule | Where |
| --- | --- |
| GCash order cannot leave `Pending` until `PaymentStatus == Paid` | `PUT /api/orders/{id}/status` (server) + Confirm button disabled (app) |
| Declining an unpaid order is always allowed | same endpoint |
| A reference of at least 4 characters is required | `POST /api/orders/{id}/payment-proof` |
| Screenshot is optional, ≤ 5 MB, jpg/png/webp | same |
| Stores without a GCash number cannot take GCash proofs | same, 400 with a readable message |
| Buyer can resubmit after a rejection | proof upload overwrites the previous file |

Payment states: `Unpaid` → `AwaitingVerification` → `Paid` / `Rejected`.
Orders created before this feature carry `Pending`, which every screen treats as
`Unpaid`.

### Files

- API: `Endpoints/PaymentEndpoints.cs`, `Models/Order.cs` (payment record),
  `Models/Seller.cs` (`GCashNumber`, `GCashName`), status gate in `Program.cs`.
- App: `Pages/Buyer/BuyerPaymentPage.cs` (new, route `BuyerPaymentPage`),
  payment block on the buyer's order card, GCash fields on the seller profile,
  payment card + review buttons on the seller's order details.

---

## 10. Stock is reserved when an order is placed

Before this, `StockKg` was only ever **read**: a shop listing 10 kg of tilapia let
ten buyers order all of it, and the "Only 3 kg left" figure on the marketplace
never moved. The kilos are now taken from the shelf inside `POST /api/orders`:

```
for each line: conditional $inc (IsAvailable && StockKg >= quantity)
    success -> keep the kilos, hide the product when it reaches 0
    failure -> release everything already reserved, return 409 "Insufficient stock"
order insert fails -> release everything back
seller declines     -> release everything back
```

The `$inc` runs as one atomic server-side update with the stock check in its
filter, so two buyers checking out at the same moment cannot take the same kilo.
Buyers therefore see live availability, and `IsAvailable` follows stock: empty
products drop out of `/api/products` and reappear if a decline gives the kilos back.

An unpaid GCash order holds its kilos until the seller declines it — the same
behaviour as a real shop holding a reservation.
