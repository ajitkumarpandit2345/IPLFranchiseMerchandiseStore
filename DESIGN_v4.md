# Version 4 (v4) Implementation Plan: Role-Scoped Navigation, Profile Hover Menu & Business Alignment

## Business Perspective Validation
Your findings are **100% valid** from a multi-tenant e-commerce & RBAC perspective:
- **Operators (`SuperAdmin`, `FranchiseAdmin`) vs. Customers (`Guest`, `Shopper`)**:
  - `SuperAdmin` and `FranchiseAdmin` are **platform/store operators**, not retail buyers. Exposing **Cart**, shopper **Orders**, **Add to cart**, or **Saved Delivery Addresses** to admin roles clutters their workspace and blurs role boundaries.
  - Separating **Shopper** features from **Operator** features enforces clean **Least-Privilege UX** (and we can enforce `[Authorize(Roles = "Shopper")]` on `/api/v2/checkout`, `/api/v2/payment-intent`, and `/api/v2/me/addresses` on the backend as well, if desired).

---

## 1. Role-Scoped Feature Visibility

| Feature | Guest | Shopper | FranchiseAdmin | SuperAdmin |
| :--- | :---: | :---: | :---: | :---: |
| Browse & Search Catalogue | ✅ | ✅ | ✅ *(read-only view)* | ✅ *(read-only view)* |
| **Cart / Add to Cart / Go To Kart / Checkout** | ✅ | ✅ | ❌ Hidden | ❌ Hidden |
| **Shopper Orders (`Orders`)** | ❌ | ✅ | ❌ Hidden | ❌ Hidden |
| **Saved Delivery Addresses** | ❌ | ✅ | ❌ Hidden | ❌ Hidden |
| **Franchise Portal** | ❌ | ❌ | ✅ *(own franchise)* | ✅ *(any franchise)* |
| **Super Admin Console** | ❌ | ❌ | ❌ | ✅ |

### Concrete UI Changes
- **`App.tsx` (Header Navigation)**:
  - Hide `Cart (count)` and `Orders` for `FranchiseAdmin` and `SuperAdmin`.
  - Show `Cart (count)` for `Guest` and `Shopper`; show `Orders` for `Shopper`.
- **`ProductDetailPage.tsx`**:
  - When logged in as `FranchiseAdmin` or `SuperAdmin`, hide the `Quantity` + `Add to cart` + `Go To Kart` controls and show a clean role note (e.g., *"Viewing in admin/operator mode — switch to a Shopper account to purchase"*).
- **`ProfilePage.tsx`**:
  - Render **Account Details** (`FullName`, `Email`, `Role`, `Assigned Franchise`, `Account Status`) for all logged-in users.
  - Render **Saved Delivery Addresses** (`AddressBook`) **only** when `user.role === 'Shopper'`.

---

## 2. Logout Emoji Button with Hover Tooltip
- Replace the text `"Logout"` button with an emoji/icon button:
  - Display: **`🚪`** (or **`⏻`**)
  - Attributes: `title="Logout"` and `aria-label="Logout"` so hovering shows the `"Logout"` tooltip and screen readers announce `"Logout"`.

---

## 3. Role-Specific Profile Hover / Dropdown Menu
- In `App.tsx` (styled in `index.css`), hovering over (or focusing/clicking for keyboard & touch accessibility) the **Profile** trigger (`👤 <FullName> ▾`) opens a clean dropdown menu containing role-specific actions:
  - **For `SuperAdmin`**:
    - `My Details` → opens `ProfilePage` (Account Details)
    - `Franchise Portal` → opens `FranchisePortalPage`
    - `Super Admin` → opens `SuperAdminPage`
    - `Platform Super User` → opens `SuperAdminPage` (or Platform Overview / Franchises & Users)
    - `🚪` *(hover title: `Logout`)* → logs out
  - **For `FranchiseAdmin` (`Franchise Manager`)**:
    - `My Details` → opens `ProfilePage` (Account Details)
    - `Franchise Portal` → opens `FranchisePortalPage`
    - `🚪` *(hover title: `Logout`)* → logs out
  - **For `Shopper`**:
    - `My Details` → opens `ProfilePage` (Account Details + Saved Delivery Addresses)
    - `My Orders` → opens `OrderHistoryPage`
    - `My Cart` → opens `CartPage`
    - `🚪` *(hover title: `Logout`)* → logs out

---

## 4. Rename Seeded Shopper Users
- Replace `"Asha"` (`asha`, `Asha Sharma`, `asha@iplstore.in`) with **`"Ajit Pandit"`** (`ajit`, `Ajit Pandit`, `ajit.pandit@iplstore.in`) across:
  - Backend seed data (`SeedCatalogue.cs`)
  - Frontend demo login button (`AuthPage.tsx`)
  - Documentation (`README.md`) and tests (`V2PlatformTests.cs`, `AppFlows.test.tsx`)
- Replace `"Ravi"` (`ravi`, `Ravi Verma`, `ravi@iplstore.in`) with **`"Keshav Pandit"`** (`keshav`, `Keshav Pandit`, `keshav.pandit@iplstore.in`) across `SeedCatalogue.cs` and `README.md`.

---

## 5. Complete 10 IPL Franchises & 5+ Products per Franchise
- **Add Missing IPL Teams** (keeping existing 6 intact and adding the 4 missing teams):
  - `CSK` — Chennai Super Kings *(existing)*
  - `DC` — Delhi Capitals *(new)*
  - `GT` — Gujarat Titans *(existing)*
  - `KKR` — Kolkata Knight Riders *(existing)*
  - `LSG` — Lucknow Super Giants *(new)*
  - `MI` — Mumbai Indians *(existing)*
  - `PBKS` — Punjab Kings *(new)*
  - `RR` — Rajasthan Royals *(existing)*
  - `RCB` — Royal Challengers Bengaluru *(existing)*
  - `SRH` — Sunrisers Hyderabad *(new)*
- **Seed at least 5 products per franchise (50 products total)** across types (`Jersey`, `Cap`, `Flag`, `SignedPhotograph`, `Other`), preserving existing seeded product IDs/prices/stock (`mi-jersey`, `csk-cap`, `rcb-flag`, `kkr-signed-photo`, `gt-jersey`, `rr-cap`) so all v1/v2 tests remain intact.
- Update frontend franchise filter lists & SuperAdmin/Franchise selectors to include all 10 teams.

## 6. Duplicate Franchise & Duplicate Product Prevention
- **SuperAdmin (`SuperAdminService.CreateFranchiseAsync`)**: Enforce case-insensitive uniqueness on **both** Franchise `Code` (`id`) and `Name`; reject duplicates with a clear validation error (`400`).
- **Franchise Manager (`FranchiseService.CreateProductAsync`)**: Enforce case-insensitive uniqueness on active (`!IsDeleted`) product `Name` within the same `tenantId`; reject duplicates with a clear validation error (`400`).

## 7. Brand Rename: "IPL Frenz Store"
- Replace all UI and documentation occurrences of `"IPL Franchise Merchandise Store"` with **`"IPL Frenz Store"`** (`frontend/index.html`, `App.tsx`, `README.md`, etc.).

## 8. Order Shipping Tracking & Franchise Shipping Updates
- **Domain & DTOs (`OrderAndAudit.cs`, `V2Dtos.cs`)**:
  - Add `ShippingStatus` enum: `OrderPlaced`, `Packed`, `Shipped`, `OutForDelivery`, `Delivered`.
  - Add `ShippingStatus`, `ShippingUpdatedAtUtc`, and `TrackingHistory[]` (`Status`, `UpdatedBy`, `Note`, `TimestampUtc`) to `Order` and `V2OrderDto`.
- **Backend (`FranchiseService.cs`, `V2Controllers.cs`)**:
  - Add `PATCH /api/v2/franchise/orders/{orderId}/shipping` (`[Authorize(Roles = "FranchiseAdmin,SuperAdmin")]`) allowing a franchise manager (whose items are in that order) to advance/update `ShippingStatus` and record an audit/tracking entry.
- **Frontend**:
  - **Shopper (`OrderHistoryPage.tsx`, `CheckoutPage.tsx`)**: Display current `ShippingStatus` badge, step-by-step progress bar (`OrderPlaced` → `Packed` → `Shipped` → `OutForDelivery` → `Delivered`), and tracking history timestamps (IST).
  - **Franchise Manager (`FranchisePortalPage.tsx` → Franchise Orders)**: Add a shipping status dropdown + **Update Status** button per order so the franchise can update the shopper's shipping status live.

## 9. SuperAdmin Shopper Status Management (Active / Inactive)
- **Backend (`SuperAdminService.cs`, `V2SuperAdminController`)**:
  - Add `PATCH /api/v2/admin/users/{userId}/status` (`[Authorize(Roles = "SuperAdmin")]`) accepting `{ isActive: bool }` to activate or deactivate any registered `Shopper` (preventing inactive shoppers from logging in and recording an audit entry).
- **Frontend (`SuperAdminPage.tsx` & `ProfilePage.tsx`)**:
  - Under the **SuperAdmin** / **Users & Shoppers** section (linked from the SuperAdmin Profile dropdown's `Super Admin` / `Platform Super User` menu), display all registered **Shoppers** with their current status (`Active` / `Inactive`) and an **Activate / Deactivate** button.

## 10. Universal Audit Logging (All User Roles)
- Record an immutable `AuditLogEntry` (`Actor`, `EntityType`, `EntityId`, `Field`, `OldValue`, `NewValue`, `Reason`, `CorrelationId`, `TimestampUtc`) for **every state-changing action regardless of user role**:
  - **Shopper**: Account sign-up, login, address add/edit/delete, cart item add/update/remove/price-accept, and order checkout.
  - **FranchiseAdmin**: Product create/edit/soft-delete and order shipping status update.
  - **SuperAdmin**: Franchise create/activate/suspend, `FranchiseAdmin` creation, `Shopper` activate/deactivate, and any product/order update.
- All entries are viewable in the SuperAdmin **Audit Trail** tab.

## 11. Catalogue Default Page Size (8 & Multiples of 8)
- **Frontend (`ProductListPage.tsx`)**:
  - Default `pageSize` is **`8`** products per page.
  - Page size selector offers **multiples of 8** (`8`, `16`, `24`, `32`, `40`, `48`) with a quick **Reset to 8** action.
  - Display calculated page count (`Page X of Y`, where `Y = Math.max(1, Math.ceil(totalCount / pageSize))`).
- **Backend (`V2ProductsController`)**:
  - Default `pageSize = 8` (capped at `MaxPageSize = 50`, supporting `8..48`).

---

## 12. Verification Plan
- **Backend (`IplStore.IntegrationTests`)**:
  - Test duplicate franchise rejection (both duplicate `Code` and duplicate `Name`).
  - Test duplicate product rejection within the same franchise (`tenantId`).
  - Test `PATCH /api/v2/franchise/orders/{orderId}/shipping` updates `ShippingStatus` & `TrackingHistory` (and rejects unauthorized cross-tenant updates with `403`).
  - Verify all 10 franchises and >= 5 products per franchise are seeded cleanly.
- **Frontend (`Vitest` + `React Testing Library`)**:
  - Verify `SuperAdmin` and `FranchiseAdmin` do **not** see `Cart`, shopper `Orders`, `Add to cart`, or `Saved Delivery Addresses`.
  - Verify `SuperAdmin` Profile dropdown shows `My Details`, `Franchise Portal`, `Super Admin`, `Platform Super User`, and the `🚪` button with `title="Logout"`.
  - Verify `FranchiseAdmin` Profile dropdown shows `My Details`, `Franchise Portal`, and `🚪` (`title="Logout"`).
  - Verify `Shopper` Profile dropdown shows `My Details`, `My Orders`, `My Cart`, and `🚪` (`title="Logout"`).
  - Verify Shopper Order History displays the shipping tracker (`OrderPlaced` → `Delivered`).
- **Build & Deploy**:
  - Run `dotnet test` (Docker) and `npm test` + `npm run build` locally, commit & push to `main` (auto-deploying to Vercel & Render), and rebuild local Docker Compose if requested.
