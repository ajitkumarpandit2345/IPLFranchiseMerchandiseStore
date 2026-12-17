# IPL Frenz Store — v4 Testing Fixes Implementation Plan (`design_test_v4.md`)

## Reported Issues During Testing
1. **Profile menu items invisible (`Shopper`)**: Dropdown menu titles (`My Details`, `My Orders`, `My Cart`, etc.) appear blank because the text color is white on a white background.
2. **Logout icon**: The `🚪` emoji is not meaningful like a **shutdown / power** icon.
3. **Redundant `Orders` header button (`Shopper`)**: Since `Profile` already contains `My Orders`, `Orders` does not need to appear before `Profile` in the main header after login.
4. **Redundant `Franchise Portal` header button (`FranchiseAdmin`)**: Since `Profile` already contains `Franchise Portal`, it does not need to appear after `Profile` in the main header.
5. **Franchise Manager Profile menu & Logout icon**: Same white-on-white visibility issue in the Profile dropdown and same Logout icon issue.
6. **SuperAdmin Profile menu & Logout icon**: Same white-on-white visibility issue in the Profile dropdown and same Logout icon issue.
7. **Redundant `Franchise Portal` / `Super Admin` header buttons (`SuperAdmin`)**: Since `SuperAdmin`'s `Profile` menu already contains `Franchise Portal`, `Super Admin`, and `Platform Super User`, those buttons do not need to appear after `Profile` in the main header.
8. **Wrong placement for Shopper Active/Inactive controls**: Marking registered shoppers `Active` / `Inactive` should **not** be placed under `Platform Super User`.
9. **Dedicated `Registered Shoppers` section under `Profile`**: Marking registered shoppers `Active` / `Inactive` must be accessible under `SuperAdmin`'s `Profile` menu as **`Registered Shoppers`** with heading **`Registered Shoppers`**.

---

## Root Cause Analysis
- **White-on-white dropdown text (Issues 1, 5, 6)**: In `frontend/src/index.css`, `--text` and `--muted` were referenced on `.profile-dropdown` / `.profile-dropdown-item` without being defined in `:root`. Because `.profile-dropdown` sits inside `.app-header` (which sets `color: #ffffff`), `color: var(--text)` fell back to `inherit` (`#ffffff`) on a `#ffffff` background.

---

## Proposed Changes

### 1. Fix Profile Dropdown Contrast & Styling (`frontend/src/index.css`)
- Define `--text: #212121;` and `--muted: #4b5563;` in `:root`.
- Explicitly set `color: #111827;` and `background: #ffffff;` on `.profile-dropdown` and `.profile-dropdown-item`.
- Add clear hover/focus styles (`background: #eef2ff; color: #0f2557;`) for `.profile-dropdown-item`.

### 2. Replace Logout Emoji with Shutdown / Power Icon (`frontend/src/App.tsx`, `frontend/src/index.css`)
- Replace `🚪` with a clean shutdown/power SVG icon (with `title="Logout"` and `aria-label="Logout"`) in both:
  - The top-right user bar button (`.btn-logout-icon`).
  - The bottom item of the `Profile` dropdown menu.

### 3. Simplify Top Header Navigation & Role-Scoped `Profile` Menu (`frontend/src/App.tsx`)
- Remove redundant standalone header buttons once logged in:
  - Remove `Orders` from the top `<nav>` for `Shopper` (kept under `Profile → My Orders`).
  - Remove `Franchise Portal` from the top `<nav>` for `FranchiseAdmin` and `SuperAdmin` (kept under `Profile → Franchise Portal`).
  - Remove `Super Admin` from the top `<nav>` for `SuperAdmin` (kept under `Profile → Super Admin`).
- Resulting top `<nav>` + `Profile` menu structure:
  - **Guest**: `Catalogue`, `Cart (N)`, `Login / Sign Up`
  - **Shopper**: `Catalogue`, `Cart (N)`, `Profile` (`My Details`, `My Orders`, `My Cart`, Power icon `title="Logout"`)
  - **FranchiseAdmin**: `Catalogue`, `Profile` (`My Details`, `Franchise Portal`, Power icon `title="Logout"`)
  - **SuperAdmin**: `Catalogue`, `Profile` (`My Details`, `Franchise Portal`, `Super Admin`, `Platform Super User`, `Registered Shoppers`, Power icon `title="Logout"`)

### 4. Move Registered Shoppers Active/Inactive Under `Profile → Registered Shoppers` (`frontend/src/App.tsx`, `frontend/src/pages/ProfilePage.tsx`)
- Add a `'shoppers'` view in `App.tsx` (or `activeSection` prop on `ProfilePage.tsx`) triggered by `Profile → Registered Shoppers`.
- Remove the `"Platform Super User — Registered Shoppers"` table from the default `My Details` / `Platform Super User` view in `ProfilePage.tsx`.
- Render the shopper management table (`Name`, `Email`, `Status`, `Mark Active` / `Mark Inactive`) in a dedicated **`Registered Shoppers`** view/card titled **`Registered Shoppers`** when `SuperAdmin` selects `Profile → Registered Shoppers`.

### 5. Update & Verify Automated Tests (`frontend/tests/AppFlows.test.tsx`)
- Update `AppFlows.test.tsx` to assert:
  - Standalone `Orders`, `Franchise Portal`, and `Super Admin` buttons are **not** rendered in the top `<nav>`.
  - `Profile` dropdown items are visible with dark readable text for `Shopper`, `FranchiseAdmin`, and `SuperAdmin`.
  - Logout button uses the shutdown/power icon with `title="Logout"` and `aria-label="Logout"`.
  - `SuperAdmin` clicking `Profile → Registered Shoppers` renders the **`Registered Shoppers`** section with `Mark Inactive` / `Mark Active` actions.
- Re-run `npm --prefix frontend run build && npm --prefix frontend test` and verify all tests pass, then commit and push to `main`.
