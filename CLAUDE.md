# CLAUDE.md — King Panthera Management System

> Project reference for AI agents. Covers architecture, conventions, domain, and common patterns
> so you can work on the codebase without reading every file.

---

## Project Overview

**King Panthera** is a full-stack hair processing management system. It tracks raw materials (hair)
through a multi-stage processing pipeline — from purchase through washing, sorting, purification,
refinement, sizing, and export — with worker fee tracking, multi-currency support, and role-based
access control.

**Production URL:** `https://kingpanthera.com`

---

## Tech Stack

### Backend — `AKZ.API/`
| Layer | Technology |
|-------|-----------|
| Framework | ASP.NET Core 9.0 (Minimal hosting, `Program.cs`) |
| ORM | Entity Framework Core 9.0 (Code-First migrations) |
| Database | SQL Server (`localhost,1433`, database `AKZ`) |
| Auth | JWT Bearer tokens (24h expiry) |
| Password hashing | BCrypt.Net-Next 4.0.3 |
| Excel export | ClosedXML 0.105 |
| API docs | Swagger (dev only) |
| Serialization | System.Text.Json 10.x |

### Frontend — `client/`
| Layer | Technology |
|-------|-----------|
| Framework | React 19.2 + TypeScript 5.9 |
| Bundler | Vite 7.2 |
| Routing | React Router DOM 7.13 |
| HTTP | Axios 1.13 |
| Icons | Lucide React 0.563 |
| Dates | date-fns 4.4 |
| PDF export | html2canvas 1.4 + jspdf 4.2 |
| Styling | Vanilla CSS (no Tailwind/CSS-in-JS) |
| Font | Inter (Google Fonts CDN) |

---

## Directory Structure

```
AKZNew/
├── AKZ.sln                      # .NET solution file
├── CLAUDE.md                    # ← this file
├── README.md
│
├── AKZ.API/                     # Backend
│   ├── Program.cs               # App bootstrap (DI, auth, CORS, seed)
│   ├── appsettings.json         # Connection string, JWT config
│   ├── Controllers/             # 31 API controllers
│   ├── Models/                  # 41 EF entity classes (BaseEntity base)
│   ├── DTOs/                    # 24 DTO files (request/response shapes)
│   ├── Services/                # JwtService, AuditLogService, CurrentUserService,
│   │                            #   ReportService, ChangeNotifierService
│   ├── Data/
│   │   ├── AKZDbContext.cs      # EF DbContext
│   │   ├── DbSeeder.cs         # Initial data seed
│   │   └── Migrations/         # EF migrations
│   └── Report/Report.xlsx       # Excel report template
│
├── client/                      # Frontend
│   ├── package.json
│   ├── vite.config.ts           # Dev proxy: /api → localhost:5159
│   ├── index.html
│   └── src/
│       ├── main.tsx             # Entry point
│       ├── App.tsx              # Router + ProtectedRoute
│       ├── index.css            # Global design tokens & utilities
│       ├── assets/Logo.png
│       ├── components/
│       │   ├── Layout.tsx/css   # Sidebar + main content shell
│       │   ├── Modal.tsx/css    # Reusable modal (createPortal)
│       │   ├── AlertModal.tsx   # Success/error/info alerts
│       │   ├── ConfirmModal.tsx # Danger/warning confirms
│       │   └── AnimatedBackground.tsx/css
│       ├── context/
│       │   ├── AuthContext.tsx   # User, login, logout, hasPermission
│       │   └── NotificationContext.tsx
│       ├── hooks/
│       │   └── useLongPoll.ts   # Long-polling hook for real-time data
│       ├── services/
│       │   └── api.ts           # Axios API layer (all endpoint wrappers)
│       ├── types/
│       │   └── index.ts         # All TypeScript interfaces (~1181 lines)
│       ├── utils/
│       │   └── format.ts        # formatDateTime helper
│       └── pages/               # 25 page directories (each has index.tsx + index.css)
│           ├── Login/
│           ├── Dashboard/
│           ├── WarehouseManagement/
│           ├── Inventory/
│           ├── Sales/
│           ├── Sales6/           # "Export List" page
│           ├── WashGrading/
│           ├── MessLabour/
│           ├── Purification/
│           ├── Refinement/
│           ├── SingleDoubleDrawn/
│           ├── SemiExport/
│           ├── SemiExportPurchase/
│           ├── Staff/
│           ├── Worker/
│           ├── PurifierManagement/
│           ├── WashGradingWorkerManagement/
│           ├── MessLabourWorkerManagement/
│           ├── RefinementWorkerManagement/
│           ├── SingleDoubleDrawnWorkerManagement/
│           ├── PermissionManagement/
│           ├── ExchangeRates/
│           ├── CashFlow/
│           ├── AuditLogs/
│           └── Report/
│
└── publish/                     # Deployment artifacts
```

---

## Routes (App.tsx)

| Route | Page Component | Description |
|-------|---------------|-------------|
| `/login` | Login | JWT login form |
| `/` | Layout (wrapper) | Sidebar + main content area |
| `/dashboard` | Dashboard | Stats overview, recent sales, low stock |
| `/warehouse` | Inventory | Product/raw material registry |
| `/warehouses` | WarehouseManagement | CRUD warehouses |
| `/sales` | Sales | Raw Material Sale List (multi-unit, multi-currency) |
| `/wash-grading` | WashGrading | First processing stage |
| `/mess-labour` | MessLabour | Color sorting stage |
| `/purification` | Purification | Purification stage |
| `/refinement` | Refinement | Refinement stage |
| `/single-double-drawn` | SingleDoubleDrawn | Size sorting (6"–28" + Bar) |
| `/semi-export` | SemiExport | Pre-export assembly |
| `/semi-export-purchase` | SemiExportPurchase | External purchases for semi-export |
| `/export-list` | Sales6 | Final export ledger |
| `/staff` | Staff | Staff CRUD |
| `/workers` | Worker | General worker management |
| `/purifiers` | PurifierManagement | Purifier worker CRUD |
| `/wash-grading-workers` | WashGradingWorkerManagement | WashGrading worker CRUD |
| `/mess-labour-workers` | MessLabourWorkerManagement | MessLabour worker CRUD |
| `/refinement-workers` | RefinementWorkerManagement | Refinement worker CRUD |
| `/single-double-drawn-workers` | SingleDoubleDrawnWorkerManagement | SDD worker CRUD |
| `/permissions` | PermissionManagement | Per-user permission assignment |
| `/exchange-rates` | ExchangeRates | Currency exchange rate management |
| `/cash-flow` | CashFlow | Worker payments + ledger |
| `/audit-logs` | AuditLogs | Activity audit trail |
| `/report` | Report | Multi-marker report generation |

---

## Business Domain

### Processing Pipeline
```
Raw Material (Inventory)
  → Wash/Grading (wash + grade the raw hair)
    → Mess Labour (color sorting: Red, White, Natural, NaturalWhite, Artificial,
                    Regular, Black, RegularExtra, BlackExtra, WhiteExtra,
                    NaturalWhiteExtra, OffCuts, Reclaimed, Fluff)
      → Purification (deep cleaning, assigned to Purifiers at Places)
        → Refinement (refining processes, lost/spoilage/return/dry/increased weight)
          → Single & Double Drawn (size sorting: 6"–28" + Bar, with per-size prices)
            → Semi Export (pre-export packaging)
              → Export List (final export with ledger tracking)
```

### Key Domain Terms
| Term | Meaning |
|------|---------|
| **Viss** | Myanmar weight unit. 1 viss = 1.633 kg (results rounded to 3 decimals) |
| **Marker** | Batch identifier for a product (e.g., "A003") |
| **Category/Color** | Hair color classification (Red, White, Natural, etc.) |
| **Place** | Physical location where purification happens |
| **Purifier** | Worker assigned to purification stage |
| **Worker Fees** | Per-stage fees paid to workers for processing |
| **Ledger** | Named export group that bundles markers for shipping |
| **MMK, USD, CNY, INR** | Supported currencies (Myanmar Kyat, US Dollar, Chinese Yuan, Indian Rupee) |
| **Exchange Rate** | Stored with `fromCurrency`, `toCurrency`, `rate`, `activeStatus` |

### Units & Conversions
- Products can be registered in **Kg** or **Viss**
- Sales support both units; conversion: `weight_in_viss × 1.633 = weight_in_kg`
- Internal weight tracking is typically in viss for processing stages
- Sale price supports MMK/USD/CNY/INR with exchange rate linkage

---

## Architecture Patterns

### Authentication (JWT)
- **Login:** `POST /api/auth/login` → returns `{ token, user }` with user permissions
- **Storage:** Token + user JSON in `localStorage`
- **Axios interceptor:** Auto-attaches `Authorization: Bearer <token>` to all requests
- **401 handler:** Auto-clears localStorage and redirects to `/login`
- **Context:** `AuthContext` provides `user`, `login()`, `logout()`, `hasPermission()`

### Permission System
- Permissions follow `Entity.Action` pattern: `Dashboard.View`, `Sales.Create`, `Warehouse.Edit`, `Inventory.Delete`
- Role-based: Owner role has all permissions
- Checked via `hasPermission("Entity.Action")` from `AuthContext`
- Server-side: `[Authorize]` attribute + custom permission checks in controllers

### Real-Time Updates (Long Polling)
- `ChangeNotifierService` (singleton) tracks a version counter
- Client uses `useLongPoll` hook → `GET /api/poll/changes?lastVersion=N`
- Server holds request until version changes (long-poll pattern), then returns new version
- Client refreshes data when change detected

### API Layer (`services/api.ts`)
- Single Axios instance with base URL from `VITE_API_URL` env or `/api` (Vite proxy in dev)
- Each domain has a named API object: `productsAPI`, `salesAPI`, `processingAPI`, etc.
- Standard CRUD pattern: `getAll()`, `getById(id)`, `create(dto)`, `update(id, dto)`, `delete(id)`
- Some have specialized endpoints like `getAvailableCategories()`, `getByWarehouse(id)`

### Modal Architecture
- All modals use `ReactDOM.createPortal(jsx, document.body)` with `z-index: 99999`
- This avoids sidebar stacking context issues (sidebar is `z-index: 1000`)
- Three modal components: `Modal` (generic), `AlertModal` (info/success/error), `ConfirmModal` (actions)

### Layout Architecture
- Fixed 264px sidebar (`position: fixed`, `z-index: 1000`, translucent backdrop-filter)
- Main content offset by `margin-left: 264px`
- Sidebar shows exchange rate widget at bottom
- Responsive: sidebar collapses on mobile

---

## Backend Patterns

### Entity Base Class (`BaseEntity`)
Every model inherits:
```csharp
public int DeleteFlg { get; set; } = 0;        // Soft delete (0=active, 1=deleted)
public DateTime CreateDate { get; set; }
public string CreateBy { get; set; }
public DateTime UpdateDate { get; set; }
public string UpdateBy { get; set; }
public DateTime? DeleteDate { get; set; }
public string? DeleteBy { get; set; }
```

### Controllers (31 total)
Core controllers map 1:1 with frontend pages. Key ones:
- `AuthController` — login, logout, change-password
- `ProductsController` — raw material CRUD
- `SalesController` — sale transactions with stock deduction
- `ProcessingController` — mess labour processing records
- `WashGradingController` — wash/grading processes + records
- `PurificationController` — purification processes + purified records
- `RefinementController` — refinement processes + refining processes + records
- `SingleDoubleDrawnController` — size sorting processes + records
- `SemiExportController` — semi-export assembly
- `ExportController` — final export with ledger
- `PollController` — long-polling endpoint
- `CashFlowController` — worker payment tracking + Excel download
- `ReportsController` — multi-marker report generation
- `AuditLogsController` — activity logs

### Key Models
| Model | Purpose |
|-------|---------|
| `Product` | Raw material with weight, price, currency, warehouse |
| `Sale` | Sale record with multi-unit/multi-currency support |
| `ProcessingRecord` | Mess labour output (14 color categories with weights/counts) |
| `WashGradingProcess/Record` | Wash/grading input/output tracking |
| `PurificationProcess` / `PurifiedRecord` | Purification with place + purifier assignments |
| `RefinementProcess` / `RefiningProcess` / `RefinementRecord` | Three-stage refinement tracking |
| `SingleDoubleDrawnProcess/Record` | Size sorting (16 sizes × weight + price) |
| `SemiExportRecord` | Pre-export with exchange rate linkage |
| `Export` | Final export with selling prices per size |
| `Ledger` / `LedgerMarker` | Export grouping mechanism |
| `Worker` | General worker with multi-stage assignment flags |
| `ExchangeRate` | Currency pairs with rates and active status |

### Services
| Service | Lifetime | Purpose |
|---------|----------|---------|
| `JwtService` | Scoped | Generate/validate JWT tokens |
| `CurrentUserService` | Scoped | Extract current user from HTTP context |
| `AuditLogService` | Scoped | Log create/update/delete actions |
| `ReportService` | Scoped | Generate comprehensive marker reports |
| `ChangeNotifierService` | **Singleton** | Long-polling version counter |

---

## Frontend Conventions

### CSS
- **No CSS framework** — all vanilla CSS with page-scoped prefixes
- Each page has its own CSS file with a unique prefix to avoid collisions:
  - `sdd-` (SingleDoubleDrawn), `rf-` (Refinement), `wg-` (WashGrading)
  - `cf-` (CashFlow), `er-` (ExchangeRates), `sep-` (SemiExportPurchase)
  - `inv-` (Inventory), `wh-` (WarehouseManagement), etc.
- Global design tokens in `:root` of `index.css`:
  ```css
  --bg-canvas: #f8fafc;
  --bg-primary: #ffffff;
  --primary: #4f46e5;
  --primary-hover: #4338ca;
  --text-primary: #0f172a;
  --text-secondary: #475569;
  --text-tertiary: #94a3b8;
  --border-primary: rgba(15, 23, 42, 0.08);
  --border-secondary: rgba(15, 23, 42, 0.04);
  --success: #059669; --warning: #d97706; --danger: #dc2626;
  --radius-md: 12px; --radius-lg: 16px;
  --shadow-sm/md/lg: ...;
  --transition-fast: 150ms ease;
  ```
- Design style: **Linear × Apple** — clean, minimal, translucent surfaces, `tabular-nums`
- Hairline borders: `1px solid rgba(15, 23, 42, 0.08)`
- Typography: Inter with `font-feature-settings: 'cv01', 'cv02', 'cv03'`

### Component Patterns
- Pages are self-contained: each `pages/X/index.tsx` manages its own state, API calls, and modals
- State management: React `useState` + `useEffect` (no Redux/Zustand)
- Data fetching: `useEffect` on mount → API call → setState
- Real-time: `useLongPoll` triggers re-fetch when server data changes
- Conditional rendering based on `hasPermission()` for action buttons

### TypeScript
- All interfaces in `types/index.ts` (~1181 lines)
- API functions are fully typed with generics: `api.get<Type>(...)`
- DTOs mirror backend DTOs
- Some late-added APIs use `any` type (e.g., `importedSemiExportAPI`, `semiExportPurchaseAPI`)

---

## Development Commands

```bash
# Backend
cd AKZ.API
dotnet run                        # Starts API at http://localhost:5159
dotnet ef migrations add <Name>   # Create new migration
dotnet ef database update         # Apply migrations

# Frontend
cd client
npm install                       # Install dependencies
npm run dev                       # Starts dev server at http://localhost:5173
npm run build                     # tsc -b && vite build (type-check + production build)
npm run lint                      # ESLint
npm run preview                   # Preview production build

# Full build verification
cd client && npm run build        # Must exit 0 — always run after changes
```

---

## API Base URLs

| Environment | Frontend | API |
|-------------|----------|-----|
| Development | `http://localhost:5173` | `http://localhost:5159` (proxied via Vite `/api`) |
| Production | `https://kingpanthera.com` | Set via `VITE_API_URL` env var |

CORS is configured to allow `https://kingpanthera.com`, `https://www.kingpanthera.com`, and `http://localhost:5173`.

---

## Database

- **Engine:** SQL Server (sa/saPassword1234 on localhost:1433)
- **Database name:** `AKZ`
- **Auto-migration:** `context.Database.Migrate()` runs on startup
- **Auto-seed:** `DbSeeder.SeedData(context)` creates initial roles, permissions, admin user
- **Soft deletes:** `DeleteFlg = 1` (never hard-deleted, filtered by default in queries)

---

## Key Gotchas & Conventions

1. **Always run `cd client && npm run build`** after frontend changes — it type-checks AND builds
2. **Modals must use `createPortal`** to `document.body` with `z-index: 99999` or they'll be clipped by the sidebar
3. **Sidebar is `position: fixed`** with `z-index: 1000` — main content uses `margin-left: 264px`
4. **Weight conversions:** 1 viss = 1.633 kg; weights and bundle counts are stored with 3 decimals (rounded in `AKZDbContext.SaveChangesAsync`)
5. **Exchange rates** are stored records (not live-fetched); sales/exports link to a specific rate by ID
6. **ProcessingRecord** has 14 color categories × (weight + count + remaining) = very wide entity
7. **SingleDoubleDrawnRecord** has 16 size fields × (weight + price) = another wide entity
8. **CSS prefixes** are mandatory per page — no global class names except those in `index.css`
9. **`App.css`** is unused Vite boilerplate — can be safely deleted
10. **Long polling** via `ChangeNotifierService` (singleton) — any mutation bumps the version
11. **Report generation** uses `ReportService` which aggregates data across all pipeline stages
12. **Vite chunk warning** — the app would benefit from `React.lazy()` route-based code splitting
13. **Some API modules use `any`** type — these should be properly typed when touched
14. **`Sales6` page** = "Export List" page (legacy name from early development)
15. **`Refinement` has 3 sub-entities**: `RefinementProcess`, `RefiningProcess`, `RefinementRecord` — they represent different stages of the refinement workflow
16. **Worker assignment flags** on `Worker` model: `assignWashGrading`, `assignMessLabour`, `assignGirdleBush` (= Refinement), `assignSingleDoubleDrawn`, `assignSemiExportPurchase`
17. **"Girdle-bush"** in the sidebar = Refinement page (alternative name used in UI)
18. **Reverse proxy:** Production uses nginx (forwarded headers configured in `Program.cs`)

---

## File Size Reference

Large files that may need care when editing:
- `types/index.ts` — ~1181 lines (all interfaces)
- `services/api.ts` — ~882 lines (all API wrappers)
- `pages/MessLabour/index.css` — ~5919 lines (consider refactoring)
- `pages/SingleDoubleDrawn/index.tsx` — complex batch sorting modal with 16 size categories
