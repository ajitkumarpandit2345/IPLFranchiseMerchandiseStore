# IPL Frenz Store — v4 Testing Follow-Up Plan (`design_v4_test_1.md`)

## Issues Identified
1. **Duplicate `Platform Super User` menu item**: Under `SuperAdmin`'s **Profile** dropdown menu, both **`My Details`** and **`Platform Super User`** open the same account details view.
2. **Redundant `{currentUser.fullName}` / `IPL Platform Admin` button after `Profile`**: The user-name button (showing e.g. `IPL Platform Admin` for SuperAdmin) rendered in the right-side `.user-switcher` area after `Profile` is redundant because `Profile` already shows the user's name/role in its dropdown header and opens `My Details`.
3. **Header placement of `Profile`**: For all logged-in users (`Shopper`, `FranchiseAdmin`, `SuperAdmin`), **`Profile`** in the main header must sit right beside the **`Logout`** (power icon) button on the right side of the header.

---

## Proposed Changes

### 1. Remove `Platform Super User` from `SuperAdmin` Profile Menu (`frontend/src/App.tsx`)
- Remove the `Platform Super User` `<button role="menuitem">` entry from the `SuperAdmin` section of `.profile-dropdown`.
- Resulting `SuperAdmin` **Profile** menu items:
  1. `My Details`
  2. `Franchise Portal`
  3. `Super Admin`
  4. `Registered Shoppers`
  5. Shutdown/Power Icon (`title="Logout"`)

### 2. Move `Profile` Beside `Logout` & Remove Extra `{currentUser.fullName}` Button (`frontend/src/App.tsx`)
- Remove the standalone `{currentUser.fullName}` (`View Profile`) button from `.user-switcher` for all logged-in users (which displayed `IPL Platform Admin` after `Profile`).
- Move the `.profile-menu-wrapper` (**`Profile`** button + dropdown) out of `<nav className="nav-links">` and place it inside `.user-switcher` directly beside the **`Logout`** power-icon button for all logged-in roles (`Shopper`, `FranchiseAdmin`, `SuperAdmin`).
- Resulting main header layout when logged in:
  - Left/Nav: `Catalogue` (and `Cart (N)` for `Shopper` only)
  - Right (`.user-switcher`): `Profile` (with hover/click dropdown) + `Logout` power icon

### 3. Update & Verify Frontend Tests (`frontend/tests/AppFlows.test.tsx`)
- Assert that:
  - `Platform Super User` is **not** in `SuperAdmin`'s `Profile` menu.
  - The standalone `IPL Platform Admin` button is **not** rendered after `Profile`.
  - `Profile` sits inside `.user-switcher` directly beside the `Logout` power-icon button.
- Run `npm --prefix frontend run build && npm --prefix frontend test` and push to `main`.
