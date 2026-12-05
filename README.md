# Apartment Expense Ledger

Admins record an apartment's monthly common expenses and flat-specific charges. The app splits the
common expenses across flats (equally or by area) and produces a monthly ledger. Flat owners sign in
and see a read-only statement for their own flat(s), showing exactly how their share was calculated.

| Layer | Tech |
|---|---|
| API | ASP.NET Core Web API (.NET 10 LTS), EF Core 10 + SQL Server, ASP.NET Core Identity, JWT bearer + rotating refresh tokens, FluentValidation, Serilog, Swagger |
| Web | React 18 + TypeScript (Vite), Tailwind CSS, React Router, TanStack Query, React Hook Form + Zod, Axios |
| Tests | xUnit (calculation engine + service layer on EF Core InMemory) |

> **Target framework:** the spec asked for .NET 8, but .NET 8 reached end of support on 10 Nov 2026, so the
> solution targets **.NET 10 (LTS)**. The code uses nothing .NET 10-specific beyond package versions. To
> retarget, change `TargetFramework` in [Directory.Build.props](Directory.Build.props) and set the
> `Microsoft.*` package versions to `8.0.x`.

---

## Repository layout

```
ApartmentLedger.sln
Directory.Build.props                  shared TargetFramework / nullable settings
src/
  ApartmentLedger.Domain/              entities, enums, role names (no EF dependency)
  ApartmentLedger.Application/         services, DTOs, validators, LedgerCalculator, IApplicationDbContext
  ApartmentLedger.Infrastructure/      EF Core DbContext + configurations + migrations, Identity, JWT, seeding
  presentation/
    ApartmentLedger.Api/               controllers, ProblemDetails handler, auth/CORS/Swagger setup
    ApartmentLedger.Web/               React app
tests/
  ApartmentLedger.Tests/               xUnit tests
```

Frontend (`src/presentation/ApartmentLedger.Web/src`): `api/` (Axios client, endpoints), `features/{auth, apartments, flats, owners,
users, categories, expenses, flatCharges, ledger, dashboard}`, `components/ui` (Button, Input, Select, Modal, DataTable,
MonthYearPicker, Card, Toast, ConfirmDialog, EmptyState, Loader, …), `components/layout`, `hooks`, `routes`, `types`, `utils`.

---

## Prerequisites

- .NET SDK 10.0+ (`dotnet --list-sdks`)
- Node.js 20+ and npm
- SQL Server 2019+ (LocalDB, a full instance, or Docker), for example:

  ```sh
  docker run -d --name ledger-sql -e ACCEPT_EULA=Y -e "MSSQL_SA_PASSWORD=<YourStrong!Passw0rd>" \
    -p 1433:1433 mcr.microsoft.com/mssql/server:2022-latest
  ```

## 1. Configure secrets (no secrets are committed)

`appsettings.json` holds empty placeholders. In development, set the real values with user-secrets:

```sh
cd src/presentation/ApartmentLedger.Api
dotnet user-secrets set "ConnectionStrings:DefaultConnection" \
  "Server=localhost,1433;Database=ApartmentLedger;User Id=sa;Password=<YourStrong!Passw0rd>;TrustServerCertificate=True"
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 48)"   # any random string of 32+ characters
```

In other environments use environment variables instead: `ConnectionStrings__DefaultConnection`, `Jwt__SigningKey`.
The API refuses to start if either is missing.

## 2. Create the database

The `Development` profile applies migrations and seeds data automatically on startup
(`Database:ApplyMigrationsOnStartup` and `Database:Seed` in `appsettings.Development.json`).
To migrate manually instead:

```sh
dotnet tool restore                      # installs the pinned dotnet-ef
dotnet ef database update \
  --project src/ApartmentLedger.Infrastructure --startup-project src/presentation/ApartmentLedger.Api
```

Adding a migration after a model change:

```sh
dotnet ef migrations add <Name> --project src/ApartmentLedger.Infrastructure \
  --startup-project src/ApartmentLedger.Infrastructure --output-dir Persistence/Migrations
```

## 3. Run the API

```sh
dotnet run --project src/presentation/ApartmentLedger.Api --launch-profile http
```

- API: http://localhost:5080. Swagger UI: http://localhost:5080/swagger. Health check: http://localhost:5080/health.
- In Swagger, call `POST /api/auth/login`, click **Authorize**, and paste the `accessToken`.
- [ApartmentLedger.Api.http](src/presentation/ApartmentLedger.Api/ApartmentLedger.Api.http) contains ready-made requests.

## 4. Run the web app

```sh
cd src/presentation/ApartmentLedger.Web
npm install
npm run dev            # http://localhost:5173 – /api is proxied to http://localhost:5080
```

`npm run build` type-checks and produces `dist/`. Copy `.env.example` to `.env.local` to change the proxy target or API base URL.

## 5. Run the tests

```sh
dotnet test
```

The 141 tests cover:
- Equal and by-area splits, rounding and remainder placement, and a randomized check that shares always sum to the total.
- Ledger assembly: category breakdown, flat-specific charges, soft-deleted rows, owner-by-month, and INR formula text.
- Owner access rules: the previous-month default (including the January → December rollover), the forbidden other-flat check, and access ending with ownership.
- Expense validation and batch save, bulk flat creation, ownership transfer, and category rules.
- Payments: balance, extra and status rules, arrears carried forward, late lump-sum payments, instalments, the cumulative spare fund, recalculation after expense edits, and validation.
- Water metering: the by-consumption split and its rounding, carried-forward opening readings, reading corrections, validation, and water flowing into the ledger, statements and payments.
- PDF exports: rendering full and empty flat statements and collections reports, and the download file names.

---

## Default logins (Development seed)

The sign-in page defaults to **Mobile number**; switch to **Email** to use the email address instead. Mobile numbers match regardless of spaces, dashes or a `+91`/`0` prefix.

| Role | Mobile | Email | Password | Notes |
|---|---|---|---|---|
| Admin | — (use Email) | `admin@ledger.local` | `Admin@123` | |
| Flat owner | `9845011111` | `ravi@ledger.local` | `Owner@123` | owns **101 and 202** (shows the flat selector) |
| Flat owner | `9845022222` | `priya@ledger.local` | `Owner@123` | 102 |
| Flat owner | `9845033333` | `arjun@ledger.local` | `Owner@123` | 201 |
| Flat owner | `9845055555` | `lakshmi@ledger.local` | `Owner@123` | 301 (bought from Suresh in Apr 2024, so 301 has ownership history) |
| Flat owner | `9845066666` | `faiz@ledger.local` | `Owner@123` | 302 |
| Flat owner | `9845044444` | `suresh@ledger.local` | `Owner@123` | former owner of 301, no current flats |
| Apartment admin | `9845077777` | `meera@ledger.local` | `Owner@123` | manages *Green Meadows Residency* only |

Seed data:
- One apartment: *Green Meadows Residency*, Bengaluru, 6 flats, Equal split.
- The 8 default categories.
- Payments for both months: in the earlier month everyone paid and flat 101 paid ₹375 extra. In the later month there's a mix of paid, partial (102), unpaid (202, 302) and an overpayment (301, ₹460.92 extra). That makes a ₹835.92 spare fund.
- Common expenses for the **two months before the first run**. The earlier month is ₹78,750 (an even ₹13,125 per flat). The later month is ₹81,234.50, which demonstrates the rounding adjustment on the last flat.
- A few flat-specific charges.

Seeding is idempotent. Sample data is only created when no apartment exists. Seed passwords come from configuration (`Database:AdminPassword`, `Database:SampleOwnerPassword`) and are set only in `appsettings.Development.json`.

---

## How it works

### Data model

```
ApplicationUser (Identity) 1─* FlatOwner *─1 Flat *─1 Apartment (SplitMethod: Equal | ByArea)
ApplicationUser (ApartmentAdmin) *─* Apartment   via ApartmentAdminAssignment
                                                │                │
                FlatExpense *, Payment *, WaterMeterReading *        ApartmentExpense *, WaterTankerPurchase *
                                                └──── ExpenseCategory ────┘
RefreshToken *─1 ApplicationUser
```

- Every business entity has audit fields (`CreatedAt/By`, `UpdatedAt/By`) and **soft delete** (`IsDeleted`, `DeletedAt/By`).
  The DbContext stamps the audit fields and turns `Remove()` into a soft delete. A global query filter hides deleted rows.
- Database constraints:
  - Unique indexes (filtered on `IsDeleted = 0`): `(ApartmentId, FlatNumber)`, apartment name, category name.
  - At most one current owner per flat: filtered unique index on `FlatId WHERE OwnershipEndDate IS NULL`.
  - Check constraints: amounts > 0, month between 1 and 12, area > 0, owner end date ≥ start date.
  - Money columns are `decimal(18,2)`.
- **Ownership history:** assigning a new owner closes the current ownership the day before the new start date.
  The ledger shows the owner whose ownership period covers that month.

### Calculation rules ([LedgerCalculator](src/ApartmentLedger.Application/Features/Ledger/LedgerCalculator.cs), [LedgerService](src/ApartmentLedger.Application/Features/Ledger/LedgerService.cs))

- `Equal`: share = total ÷ number of flats.
- `ByArea`: share = total × flat area ÷ sum of all flat areas.
- Each share is rounded to 2 decimals (midpoint away from zero). The **last flat** absorbs the remainder, so the shares
  add up exactly to the total. Flats are ordered by floor, then flat number.
- Flat total = share + sum of that flat's flat-specific charges for the month.
- An owner's statement is cut from the full apartment ledger, so the owner sees exactly what the admin sees, including any rounding adjustment.

### Metered water ([WaterCalculator](src/ApartmentLedger.Application/Features/Water/WaterCalculator.cs), [WaterService](src/ApartmentLedger.Application/Features/Water/WaterService.cs))

- **Admin → Water**: pick an apartment and month, then record the **tankers** bought (number × price per tanker, one
  line per delivery or price) and each flat's **meter readings** in liters. Everything saves in one go.
- **Readings carry forward.** In the first month you enter an opening and a closing reading. After that, a month's opening
  reading defaults to the flat's previous closing reading, so each month you only enter closing readings.
  Overwrite the opening reading if a meter was replaced. Correcting a closing reading also moves next month's opening
  reading, unless that one was changed on purpose.
- *Liters used* = closing − opening. *Cost per liter* = month's tanker cost ÷ liters used by all flats.
  *Water charge* = liters × cost per liter, rounded to 2 decimals. The last flat that used water absorbs the
  remainder, so the charges add up exactly to the tanker cost. Flats with no closing reading pay no water that month,
  and the Water and Ledger screens flag them.
- The water charge is a separate column in the ledger and a "Water usage" section on statements and PDFs.
  *Total due* = common share + flat-specific charges + water, so payments, arrears and the spare fund include it.
- Tanker costs belong on the Water screen only. Entering them under the "Water" category in Monthly Expenses
  as well would charge flats twice.

### Payments and the spare fund ([PaymentCalculator](src/ApartmentLedger.Application/Features/Payments/PaymentCalculator.cs), [PaymentService](src/ApartmentLedger.Application/Features/Payments/PaymentService.cs))

- **Admin → Payments**: pick an apartment and month to see every flat's total due, amount paid, balance and status
  (Paid, Partial, Unpaid, or Paid + extra). **Record** adds a payment (amount, date, mode, reference, notes). A flat can pay
  in instalments, and the dialog previews how the payment settles the month before you save.
- **Each flat has a running account.** A month's unpaid balance is carried into the next month as *arrears*, so an
  owner can pay late, even months later, and the payment clears the oldest arrears first. Arrears belong to the flat,
  not the owner, so they stay with the flat when it changes hands.
- For each flat and month: *arrears* = previous month's balance due. *Total payable* = arrears + this month's due.
  *Paid* = Σ payments recorded for the month. *Balance due* = max(0, payable − paid), which is carried to the next
  month. *Extra* = max(0, paid − payable).
- **Extra goes to the apartment's spare fund.** Only money left after clearing all arrears counts as extra. The
  spare-fund balance is the sum of every flat's extra across all months.
  The card on the Payments screen opens a breakdown by month and flat.
- **Nothing derived is stored.** Balances and extras are recalculated from the ledger every time. If an expense is
  edited after people have paid, their balances and the spare fund adjust automatically.
- Payments can't be recorded for future months or with a future date. Overpayments are not carried forward as credit
  against the flat's next month.
- Owners see their payment status, balance and payment history on their statement, read-only.

### PDF exports ([StatementPdfRenderer](src/ApartmentLedger.Infrastructure/Reports/StatementPdfRenderer.cs), [PaymentsPdfRenderer](src/ApartmentLedger.Infrastructure/Reports/PaymentsPdfRenderer.cs))

- **Download PDF** on the owner dashboard, and on the admin ledger (each row, and the statement dialog), produces an A4
  monthly statement for one flat: apartment, flat number, owner name and month in the header, then the amount payable,
  the share formula, common expenses by category, flat-specific charges, payments received and the payable summary.
- It is rendered with [QuestPDF](https://www.questpdf.com/) from the same `FlatLedgerDto` as the on-screen statement, so
  the two always match. The owner endpoint applies the same ownership check as `me/ledger`.
- File name: `Statement-Flat-<flat>-<yyyy>-<mm>.pdf`.
- **Download PDF** on the admin Payments screen produces a landscape collections report for the apartment and month:
  the summary figures (total payable, collected, outstanding, extra, spare-fund balance), every flat's arrears, dues,
  payments, balance, extra and status with totals, and each payment received (date, mode, reference, notes). It always
  covers all flats; the on-screen All / Outstanding / Settled filter doesn't apply. File name:
  `Payments-<apartment>-<yyyy>-<mm>.pdf`.
- QuestPDF's Community licence is free for organisations with under USD 1M annual revenue; larger ones need a paid licence.

### Security

- Access tokens are JWTs (15 minutes) held **in memory only**.
- Refresh tokens are random 512-bit values. They are stored as SHA-256 hashes, rotated on every use, and travel in an
  **httpOnly, SameSite=Strict cookie** scoped to `/api/auth`. A page reload restores the session through `/auth/refresh`.
  JavaScript never sees the refresh token, which is the main defence against token theft through XSS.
  The trade-off: the API and UI must share a site, which the Vite proxy (or same-origin hosting) provides.
- On a 401, Axios performs a single-flight refresh and retries the request once.
- Every request re-checks that the user is still active and still has the role in their token. Deactivating a user
  or changing their role cuts access immediately, not when the token expires.
- Authorization:
  - A fallback policy requires authentication everywhere.
  - Admin endpoints use `[Authorize(Roles = "Admin", Policy = "AdminOnly")]`.
  - Apartment management endpoints (flats, owners, expenses, flat charges, ledger, payments, dashboard, and reading
    apartments) use the `ManageApartments` policy: Admin or **ApartmentAdmin**. An ApartmentAdmin manages only the
    apartments assigned to them (table `ApartmentAdminAssignments`; one user can manage several). The global
    `ApartmentScopeFilter` returns 403 when an `apartmentId` or `flatId` route value lies outside the caller's apartments.
    Name new apartment/flat route parameters `apartmentId`/`flatId` so they are covered. The apartment list and the
    dashboard are filtered to the same apartments. Assignments are read on every request, so changes apply at once.
  - Users, categories, and creating/editing/deleting apartments stay Admin-only. ApartmentAdmins pick owners from
    `GET users/owner-options` (active flat-owner accounts: id, name and email only).
  - `/me/*` requires the FlatOwner role. The **service verifies that the requested flat is currently owned by the
    caller's user id** (taken from the token, never from the request); otherwise it returns 403.
- Users sign in with a mobile number or an email address. A mobile number may belong to only one user account; creating or editing a user with a number already in use returns 409.
- Identity enforces the password policy and locks an account for 10 minutes after 5 failed attempts.
  The auth endpoints are rate-limited to 20 requests per minute per IP.
- Admins cannot deactivate or demote themselves or the last active admin. Users who currently own flats cannot be
  moved out of the FlatOwner role.
- Errors are RFC 7807 ProblemDetails. Validation errors carry field-keyed `errors`, and every response includes a `traceId`.

### API overview (all under `/api`)

| Endpoint | Access |
|---|---|
| `POST auth/login`, `auth/refresh`, `auth/logout`, `auth/change-password` | anonymous / signed-in |
| `GET/POST users`, `GET/PUT users/{id}` (body takes `apartmentIds` for ApartmentAdmin), `PATCH users/{id}/deactivate`, `PATCH users/{id}/activate`, `POST users/{id}/reset-password` | Admin |
| `GET users/owner-options` | Admin, ApartmentAdmin |
| `GET apartments`, `GET apartments/{id}` | Admin, ApartmentAdmin (own apartments) |
| `POST apartments`, `PUT/DELETE apartments/{id}` | Admin |
| `GET/POST apartments/{id}/flats`, `POST apartments/{id}/flats/bulk`, `GET/PUT/DELETE flats/{id}` | Admin, ApartmentAdmin (own apartments) |
| `GET/POST/PUT flats/{id}/owner`, `POST flats/{id}/owner/end` | Admin, ApartmentAdmin (own apartments) |
| `GET categories` (all signed-in), `POST categories`, `PUT/DELETE categories/{id}` | Admin for writes |
| `GET/POST apartments/{id}/expenses?month=&year=`, `PUT apartments/{id}/expenses` (save the whole month), `PUT/DELETE apartments/{id}/expenses/{expenseId}` | Admin, ApartmentAdmin (own apartments) |
| `GET/POST flats/{id}/expenses?month=&year=`, `PUT/DELETE flats/{id}/expenses/{expenseId}`, `GET apartments/{id}/flat-expenses?month=&year=` | Admin, ApartmentAdmin (own apartments) |
| `GET apartments/{id}/ledger?month=&year=`, `GET flats/{id}/ledger?month=&year=`, `GET flats/{id}/ledger/pdf?month=&year=`, `GET dashboard` | Admin, ApartmentAdmin (own apartments) |
| `GET apartments/{id}/payments?month=&year=`, `GET apartments/{id}/payments/pdf?month=&year=`, `GET apartments/{id}/spare-fund`, `POST flats/{id}/payments`, `PUT/DELETE flats/{id}/payments/{paymentId}` | Admin, ApartmentAdmin (own apartments) |
| `GET/PUT apartments/{id}/water?month=&year=` (tankers + meter readings for the month) | Admin, ApartmentAdmin (own apartments) |
| `GET me/flats`, `GET me/ledger?flatId=&month=&year=`, `GET me/ledger/pdf?flatId=&month=&year=` (defaults: first flat, previous month) | FlatOwner |

List endpoints for users, apartments, and flats are paginated
(`page`, `pageSize` ≤ 200, `search`, `sortBy`, `sortDir`) and return `{ items, page, pageSize, totalCount, totalPages }`.

---

## Assumptions

1. **Share denominator:** "number of flats" means the flats actually registered (not deleted) in the apartment, not
   `Apartment.TotalFlats`. Otherwise the shares would not add up to the total. `TotalFlats` is informational (planned capacity).
2. **Vacant or unassigned flats still pay their share.** Common expenses are split across every registered flat, whether or not it is occupied or has an owner.
3. **Owner visibility:** owners see flats they *currently* own, for any month, including months before they bought the flat. Former owners lose access once their ownership ends.
4. **Previous month** is computed in the configured time zone (`App:TimeZoneId`, default `Asia/Kolkata`).
5. **Categories:** a category used by any expense can't be deleted, only deactivated. Inactive categories stay on old records but can't be picked for new ones.
6. **Deleting** an apartment or flat soft-deletes it (along with its flats and ownership records). Recorded expenses are kept for audit.
7. **Repositories:** EF Core's `DbSet`s, exposed through `IApplicationDbContext`, serve as the repositories and `SaveChangesAsync` as the unit of work, instead of wrapping EF in a generic repository.
8. **Mapping is manual**, using LINQ projections straight into DTOs. AutoMapper is not used; it now has a commercial licence and adds little for flat DTOs.
9. **A flat belongs to one owner at a time.** One user can own several flats.

## Phase 2 (designed for, not built)

- **Spending the spare fund:** add a `SpareFundWithdrawal` entity (ApartmentId, Date, Amount, Purpose) so the balance can be drawn down.
  Optionally, let an overpayment be carried forward as credit against the same flat's next month instead.
- **Publishing and email notifications:** add a `MonthlyLedger` entity (ApartmentId, Month, Year, Status Draft/Published, PublishedAt).
  `OwnerPortalService` is the single choke point where owners could be limited to published months.
  On publish, write an outbox row that a hosted service sends through an `IEmailSender`. Owner emails are on `FlatOwner.Email`.
- **Whole-apartment export:** `GET apartments/{id}/ledger/export?format=pdf|xlsx&month=&year=`, rendered from
  `ApartmentLedgerDto` (QuestPDF is already in use for flat statements; ClosedXML for Excel).
- **Bill attachments:** add an `ExpenseAttachment` entity (ApartmentExpenseId, StorageKey, FileName, ContentType, Size)
  behind an `IFileStorage` abstraction (local disk or Azure Blob). `BillReference` already exists on expenses.
