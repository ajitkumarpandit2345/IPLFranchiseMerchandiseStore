# IPL Frenz Store — 3D Effects, Animations, Redesigned Cards/Buttons & All-Device Responsive Plan (`DESIGN_v6.md`)

## Goal
Upgrade **IPL Frenz Store** with interactive 3D depth & tilt effects, smooth animations and click micro-interactions, redesigned card and button aesthetics, and full all-device responsiveness (320px mobile, tablet, laptop, and wide desktop), while preserving all v1–v5 functionality and `vitest-axe` accessibility compliance.

---

## 1. 3D Depth, Perspective & Interactive Tilt (`index.css`, `ProductArtwork.tsx`, `ProductListPage.tsx`, `ProductDetailPage.tsx`)
- **3D Card Perspective & Pointer Tilt**:
  - Apply `perspective: 1000px` and `transform-style: preserve-3d` to `.product-card` and `.detail-showcase-3d`.
  - Track pointer position (`onPointerMove` / `onPointerLeave` on desktop fine-pointer devices) to update CSS custom properties (`--rx`, `--ry`, `--gx`, `--gy`) for smooth 3D `rotateX`/`rotateY` tilt and a subtle dynamic specular light sheen across the card.
  - Reset cleanly to flat (`0deg`) on pointer leave.
- **3D Layered Artwork (`ProductArtwork.tsx`)**:
  - Elevate the SVG merchandise illustration (`Jersey`, `Cap`, `Flag`, `SignedPhotograph`, `Other`) with multi-layered drop-shadow and `translateZ(24px)` depth so the gear pops out from the team-colored backdrop.
  - Add animated stadium light-sweep / shimmer on `LIMITED` badges.

---

## 2. Animations & Click Micro-Interactions (`index.css`, `App.tsx`, `ProductListPage.tsx`, `ProductDetailPage.tsx`)
- **View & Staggered Card Entrance**:
  - `@keyframes fadeSlideUp` for route/view transitions (`main.app-main > section`).
  - Staggered card entrance (`animation-delay: calc(var(--i, 0) * 45ms)`) when catalogue items load.
- **Click & Press Effects**:
  - Tactile spring press (`transform: scale(0.96)`) on `:active` for buttons, chips, and clickable cards.
  - Ripple/glow burst on primary CTA clicks (`Add to cart`, `Go To Kart`, `View Details`, `Pay & Place Secured Order`).
  - Animated cart count pop (`@keyframes badgePop`) when `cartCount` increments.
  - Smooth animated dropdown open (`@keyframes menuDrop`) for the `Profile` menu.
- **Reduced Motion Safety**:
  - Wrap continuous/3D animations inside `@media (prefers-reduced-motion: reduce)` fallback rules that disable transforms and transitions cleanly.

---

## 3. Redesigned Card & Button System (`index.css`)
- **Redesigned Cards**:
  - Layered glass-edge border (`1px solid rgba(226, 232, 240, 0.9)`), soft ambient + contact shadows, top team-color accent bar, and interactive clickable artwork/title area (clicking the artwork or title opens Product Details in addition to the button).
  - Updated **Hero Banner**, **KPI Summary Cards**, **Order Cards**, and **Address Cards** with subtle inner borders and crisp hover elevation.
- **Redesigned Buttons**:
  - **Primary (`.btn-primary`)**: Deep navy-to-indigo gradient (`linear-gradient(135deg, #0b1633 0%, #1e3a8a 100%)`) with inner top highlight, subtle shadow, and hover glow.
  - **Accent (`.btn-accent`)**: Vibrant saffron-to-gold gradient (`linear-gradient(135deg, #ea580c 0%, #f59e0b 100%)`) for `Go To Kart` and Checkout CTAs.
  - **Secondary / Chips**: Crisp bordered pill/rounded controls with smooth hover background fill and `>= 44px` touch target height on mobile.

---

## 4. Full All-Device Responsiveness (`index.css`, `CartPage.tsx`, `OrderHistoryPage.tsx`, `FranchisePortalPage.tsx`, `SuperAdminPage.tsx`, `ProfilePage.tsx`)
- **Breakpoints**:
  - **Wide Desktop (`>= 1200px`)**: 4-column product grid, sticky sidebar & cart summary.
  - **Laptop (`960px–1199px`)**: 3-column product grid.
  - **Tablet (`600px–959px`)**: 2-column product grid, stacked cart/detail/sidebar layouts.
  - **Mobile (`320px–599px`)**: 1-column product grid, compact stacked header with full-width search, horizontally scrollable snap-scroll `.quick-strip` (`overflow-x: auto; scroll-snap-type: x mandatory`), fluid `clamp()` hero headings, and `44px` minimum tap targets.
- **Overflow-Safe Responsive Tables**:
  - Wrap `.data-table` instances in `.table-scroll` (`overflow-x: auto; -webkit-overflow-scrolling: touch;`) so Cart, Order History, Franchise Portal, Registered Shoppers, and Super Admin tables scroll smoothly on narrow phones without breaking page layout.

---

## 5. Verification Plan
1. Run `npm --prefix frontend run build` (`tsc -b && vite build`) to verify zero TypeScript or CSS/bundle issues.
2. Run `npm --prefix frontend test` (`vitest run`) to verify all 9+ frontend tests and `vitest-axe` accessibility checks pass.
3. Commit and push to `main` to trigger automatic production deployment on Vercel (`https://iplfrenzstore.vercel.app`).
