# Version 3 (v3) Implementation Plan: Storefront UX, Rich Order Details, Address CRUD & Profile

## Overview
Version 3 upgrades the storefront UI/UX and operational visibility across all three roles (**Shopper**, **FranchiseManager**, **SuperAdmin**) while preserving all existing v1/v2 concurrency, idempotency, security, and Cosmos DB guarantees.

---

## 1. Flipkart-Inspired Storefront Design (With Distinct IPL Merch Identity)
- **Visual Identity (Distinct from Flipkart)**:
  - **Color Palette**: Deep IPL Stadium Navy (`#0F2557`) header & primary accents + Cricket Gold/Saffron (`#F59E0B` / `#EA580C`) primary CTA buttons + clean `#F1F3F6` page canvas with crisp `#FFFFFF` product cards.
  - **Layout**:
    - Sticky top header with brand logo, **centralized search bar**, **Login / Profile** menu, **Cart** badge, and role-based portal links (**Franchise Portal**, **Super Admin**).
    - **Franchise & Category Quick-Strip** below the header for 1-click filtering (`MI`, `CSK`, `RCB`, `KKR`, `GT`, `RR`, `Jerseys`, `Caps`, `Flags`, `Signed Photos`).
    - **Two-Column Catalogue Layout**: Left filter sidebar (`Type`, `Franchise`, `Page Size`, `In Stock Only`) + right responsive product card grid (sorted ascending by price, showing limited-edition badges, stock status pills, `₹` pricing, and quick **View / Add** actions).

---

## 2. "Go To Kart" Button on Product Detail Page
- In `frontend/src/pages/ProductDetailPage.tsx`:
  - Check on load (or after **Add to cart** succeeds) whether the current product is in the user's cart (`client.getCart()`).
  - Once added (or already in cart), render a prominent **"Go To Kart"** button (`btn-accent`) right next to **Add to cart**, navigating straight to the **Cart** page (`CartPage`).

---

## 3. Rich Order Confirmation & Order History + Clickable Product Links
- **Order Confirmation (`CheckoutPage.tsx`) & Order History (`OrderHistoryPage.tsx`)**:
  - Display full breakdown per order:
    - Order ID, IST timestamp, Status badge (`Confirmed`), Payment Intent ID & status (`Verified`).
    - Delivery Address snapshot (`RecipientName`, `Phone`, `Line1`, `City`, `State`, `PostalCode`).
    - Itemized table/list: **clickable Product Name link** (navigates to `ProductDetailPage` for that `productId`), Quantity, Unit Price (`₹`), and Line Total (`₹`).
    - Subtotal, Shipping (`Free` or `₹99.00`), and Grand Total (`₹`).
  - If a product was later soft-deleted by a franchisee, `ProductDetailPage` handles `404` gracefully with a clear notice and a **Back to catalogue** button.

---

## 4. SuperAdmin Rich Order & Item Details
- **Backend (`SuperAdminService.cs` / `V2CheckoutService.cs`)**:
  - Ensure `GET /api/v2/admin/orders` returns full `V2OrderDto` including all `Lines` (`ProductId`, `TenantId`, `ProductName`, `UnitPriceInr`, `Quantity`, `LineTotalInr`), `ShippingAddress`, `Payment`, and `UserId` (plus shopper `FullName`/`Email` summary if available).
- **Frontend (`SuperAdminPage.tsx` → All Orders)**:
  - Render each order with full line-item details (clickable product link, franchise tag, quantity × unit price = line total), shopper details, delivery address snapshot, payment verification badge, and totals.

---

## 5. FranchiseManager (`FranchiseAdmin`) Rich Order & Item Details
- **Backend (`FranchiseService.cs`)**:
  - `GET /api/v2/franchise/orders` returns tenant-scoped `V2OrderDto` where `Lines` are filtered to only that franchise's items, along with `ShippingAddress`, `Payment`, `CreatedAtUtc`, and `FranchiseSubtotal` (sum of that franchise's lines).
- **Frontend (`FranchisePortalPage.tsx` → Franchise Orders)**:
  - Display full ordered item details (clickable product link, SKU/ID, quantity, unit price, line total, franchise subtotal), customer recipient & delivery address, payment verification status, and IST order timestamp.

---

## 6. Full Customer Address Book (Add, Save, Select, Edit, Delete)
- **Backend (`AddressService.cs` & `V2AddressesController`)**:
  - Keep `GET /api/v2/me/addresses`, `POST /api/v2/me/addresses`, `DELETE /api/v2/me/addresses/{addressId}`.
  - **Add `PUT /api/v2/me/addresses/{addressId}`** (`UpdateAddressAsync`) supporting editing `Label`, `RecipientName`, `Phone`, `Line1`, `City`, `State`, `PostalCode` (6-digit Indian PIN validation), `IsLiveLocation`, and `IsDefault`.
- **Frontend (`AddressBook.tsx` reusable component used in `ProfilePage` & `CheckoutPage`)**:
  - List all saved addresses with **Default** badge.
  - **Select** an address at checkout via radio cards.
  - **Add** new custom or **Use Live Location (GPS)** address.
  - **Edit** any saved address inline/in-place and save to backend.
  - **Delete** any saved address with immediate UI refresh.

---

## 7. Logged-In User Profile Page (`ProfilePage.tsx`)
- **Backend**:
  - Uses `GET /api/v2/auth/me` (`UserDto`: `id`, `email`, `fullName`, `role`, `tenantId`, `isActive`) and `/api/v2/me/addresses`.
- **Frontend**:
  - Clicking the logged-in user's name/badge or **Profile** nav item opens `ProfilePage`:
    - Displays **Account Details** (Full Name, Email, Role, Franchise if `FranchiseAdmin`, Account Status).
    - Embeds the full **Saved Delivery Addresses** manager (Add, Edit, Delete, Set Default).

---

## 8. Verification Plan
- **Backend (`IplStore.IntegrationTests`)**:
  - Test `PUT /api/v2/me/addresses/{addressId}` (update + PIN validation + `404` on unknown ID).
  - Verify `GET /api/v2/franchise/orders` and `GET /api/v2/admin/orders` return full line-item, address, and payment details.
- **Frontend (`Vitest` + `React Testing Library`)**:
  - Test **"Go To Kart"** button appears on `ProductDetailPage` after adding an item and triggers cart navigation.
  - Test `ProfilePage` renders user details and supports Address Add / Edit / Delete.
  - Test `OrderHistoryPage` renders clickable product links and full order breakdown.
  - Re-run `dotnet test` (Docker) and `npm test` + `npm run build`, then push to `main` (auto-deploying to Vercel & Render).
