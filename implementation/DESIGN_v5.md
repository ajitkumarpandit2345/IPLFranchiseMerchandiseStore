# IPL Frenz Store — Modern UI Redesign Plan (`DESIGN_v5.md`)

## Goal
Redesign the **IPL Frenz Store** web application with a modern, high-craft e-commerce UI while preserving every v1–v4 backend contract, role-scoped rule (`Shopper`, `FranchiseAdmin`, `SuperAdmin`), WCAG accessibility (`vitest-axe`), and test suite.

---

## 1. Visual Design System & Tokens (`frontend/index.html`, `frontend/src/index.css`)
- **Typography**:
  - Load `Plus Jakarta Sans` (weights 400, 500, 600, 700, 800) in `frontend/index.html` with clean system-ui fallback.
  - Use `font-variant-numeric: tabular-nums` on all prices, quantities, and totals.
- **Color Palette & Surface Hierarchy**:
  - **Primary Brand**: Deep Stadium Navy (`#0B1633`), Indigo Accent (`#1E3A8A`), Electric Gold (`#F59E0B`), Saffron CTA (`#EA580C`).
  - **Surfaces & Canvas**: Soft Slate Canvas (`#F6F8FC`), Pure Card White (`#FFFFFF`), Subtle Border (`#E2E8F0`), High-Contrast Ink (`#0F172A`), Muted Slate (`#475569`).
  - **Semantic Badges**: Emerald (`#059669`) for `InStock` / `Active` / `Delivered`, Amber (`#D97706`) for `LowStock` / `Packed`, Crimson (`#DC2626`) for `OutOfStock` / `Inactive`.
  - **Franchise Team Color Map (`frontend/src/utils/teamTheme.ts`)**: Official accent colors & short codes for all 10 IPL teams (`CSK`, `DC`, `GT`, `KKR`, `LSG`, `MI`, `PBKS`, `RR`, `RCB`, `SRH`).
- **Elevation & Motion**:
  - Glassmorphic sticky header (`rgba(11, 22, 51, 0.92)` with `backdrop-filter: blur(12px)`).
  - `12px`–`16px` card radius, soft layered shadows (`0 4px 20px rgba(15, 23, 42, 0.06)`), subtle hover lift (`translateY(-2px)`), and accessible `:focus-visible` outlines.
  - Responsive breakpoints for tablet (`<= 960px`) and mobile (`<= 640px`).

---

## 2. Custom Product Visuals (`frontend/src/components/ProductArtwork.tsx`)
Currently, product cards and detail pages are text-only.
- Create a zero-dependency, crisp SVG **`ProductArtwork`** component that renders stylized merchandise illustrations based on `product.type` (`Jersey`, `Cap`, `Flag`, `SignedPhotograph`, `Other`) styled dynamically in the product's IPL franchise colors, with team monogram and `Limited Edition` foil badge when applicable.
- Used in:
  - `ProductListPage` product cards (16:10 showcase header)
  - `ProductDetailPage` left-column hero showcase

---

## 3. Page-by-Page Modern Redesign

### A. Sticky Header, Search & Footer (`frontend/src/App.tsx`)
- **Glassmorphic Top Bar**: Brand mark (`IPL Frenz Store` + gold matchday tag), pill-shaped search bar, clean role-scoped nav (`Catalogue`, `Cart (N)` badge for `Shopper`/Guest only), and right-side `.user-switcher` (`Profile` dropdown + Shutdown/Power `Logout` icon).
- **Profile Dropdown**: Crisp elevated white card with dark `#0F172A` text, subtle icons, role badge header, and smooth hover/click support.
- **Minimal Footer**: Clean 1-row footer with `IPL Frenz Store`, 10-team badge, and secured checkout notice.

### B. Storefront Hero & Catalogue (`frontend/src/pages/ProductListPage.tsx`)
- **Compact Matchday Hero Banner**: Deep navy-to-indigo gradient banner with subtle stadium geometric pattern, headline (`Official 10-Team IPL Matchday Gear`), free-shipping threshold pill (`Free delivery above ₹999`), and quick-filter scroll/reset action.
- **Franchise Filter Bar**: Horizontal scrollable team chips with team color dots (`CSK`, `DC`, `GT`, `KKR`, `LSG`, `MI`, `PBKS`, `RR`, `RCB`, `SRH`) + category pills (`Jersey`, `Cap`, `Flag`, `SignedPhotograph`).
- **Modern Product Grid**: 4-column desktop grid (2-column tablet, 1-column mobile) showing `ProductArtwork`, team pill, title, category, bold INR price, stock status pill, and full-width primary CTA (`View Details`).
- **Pagination Bar**: Preserves default `pageSize = 8`, multiples of 8 (`8, 16, 24, 32, 40, 48`), `Reset` button, and `Page X of Y` indicator.

### C. Product Detail Showcase (`frontend/src/pages/ProductDetailPage.tsx`)
- **2-Column Split Layout**:
  - Left: Large `ProductArtwork` display card with team badge & Limited Edition callout.
  - Right: Breadcrumb (`← Back to catalogue`), title, description, prominent INR price, live stock badge, quantity input (`1–10`, preserving Backspace clearing), `Add to cart`, and `Go To Kart` CTA (hidden for `FranchiseAdmin` / `SuperAdmin` read-only view).

### D. Cart & Secured Checkout (`frontend/src/pages/CartPage.tsx`, `CheckoutPage.tsx`, `AddressBook.tsx`)
- **2-Column Cart Layout**:
  - Left: Clean item cards with inline quantity controls, price-change warning banners, and remove button.
  - Right: Sticky **Order Summary** card featuring a visual **Free Shipping Progress Bar** toward `₹999.00` and `Proceed to Checkout` CTA.
- **2-Step Checkout**:
  - Step 1: Selectable **Delivery Address** cards (`Home`, `Work`, `Live Location` GPS badge) with edit/delete actions.
  - Step 2: **Order Summary & Pay** card with HMAC-verified checkout CTA and instant confirmation view with `<ShippingTracker />`.

### E. Order History & Visual Shipping Tracker (`frontend/src/pages/OrderHistoryPage.tsx`, `frontend/src/components/ShippingTracker.tsx`)
- **Connected Stepper Timeline**: Horizontal 5-step connected progress bar (`Order Placed` → `Packed` → `Shipped` → `Out for Delivery` → `Delivered`) with checkmarks on completed stages, active pulse/highlight on current stage, and clean timestamped tracking log.
- **Order Cards**: Clear header (Order ID, status pill, local IST timestamp, total) + itemized table with clickable product links.

### F. Auth, Profile, Franchise Portal & Super Admin (`AuthPage.tsx`, `ProfilePage.tsx`, `FranchisePortalPage.tsx`, `SuperAdminPage.tsx`)
- **Auth Page**: Centered elevated card with segmented `Login` / `Sign Up` tabs and compact 1-click Demo Account pills (`Ajit Pandit`, `Keshav Pandit`, `MI Admin`, `SuperAdmin`).
- **Profile & Registered Shoppers**: Clean profile summary grid with avatar initials circle, role badge, and dedicated **Registered Shoppers** table for `SuperAdmin` (`Active` / `Inactive` toggle).
- **Franchise Portal & Super Admin Dashboards**:
  - Top **KPI Summary Strip** (e.g., Listed Products, Low/Out-of-Stock items, Total Orders, Active Franchises).
  - Clean pill-style sub-tabs (`My Products` / `Franchise Orders`; `Franchises` / `Users` / `Orders` / `Audit Logs`) and polished responsive tables.

---

## 4. Verification Plan
1. Run `npm --prefix frontend run build` (`tsc -b && vite build`) to confirm zero TypeScript or Vite bundling errors.
2. Run `npm --prefix frontend test` (`vitest run`) to verify all 9+ frontend tests and `vitest-axe` accessibility checks pass with zero violations.
3. Update `frontend/tests/AppFlows.test.tsx` if any new UI components (`ProductArtwork`, hero/KPI cards) warrant additional assertions.
4. Commit and push to `main` to trigger automatic production deployment on Vercel (`https://iplfrenzstore.vercel.app`).
