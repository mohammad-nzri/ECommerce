# ECommerce

A modular e-commerce backend on **.NET 8** and **MongoDB**: a REST API for storefront clients and a
server-rendered admin panel for staff, in one deployable application.

The design borrows the proven parts of large .NET commerce platforms: self-registering startup
modules, a generic repository over MongoDB, event-driven cache invalidation, settings stored in the
database, permission records instead of hard-coded roles, versioned migrations, and an admin UI built
from tab strips whose tabs are separate Razor partials.

![Product editor](docs/screenshots/admin-product-edit-inventory.png)

## Contents

- [Features](#features)
- [Tech stack](#tech-stack)
- [Architecture](#architecture)
- [Project layout](#project-layout)
- [Getting started](#getting-started)
- [Configuration](#configuration)
- [API overview](#api-overview)
- [Orders: idempotency, stock and status](#orders-idempotency-stock-and-status)
- [Admin panel and tab strips](#admin-panel-and-tab-strips)
- [Settings, permissions and caching](#settings-permissions-and-caching)
- [Database: migrations and seeding](#database-migrations-and-seeding)
- [Error format](#error-format)
- [Testing](#testing)
- [Production readiness](#production-readiness)
- [CI and Docker](#ci-and-docker)
- [Postman](#postman)
- [Screenshots](#screenshots)
- [Roadmap](#roadmap)
- [License](#license)

## Features

**Storefront API**

- Registration and login with JWT access tokens and rotating refresh tokens. Refresh tokens are stored
  hashed; reusing a rotated token revokes its whole family.
- Account lockout after repeated failed logins, password policy and registration switch, all editable
  from the admin panel.
- Categories and products with search, category and price filters, in-stock filter, sorting and
  paging.
- Server-side cart that always shows current prices and flags lines that are no longer available.
- Checkout with an `Idempotency-Key` header, price snapshot on every order line, atomic stock
  reservation and flat-rate / free shipping rules.
- Order history, customer cancellation within a configurable window, and staff status changes through
  an explicit state machine. Cancelling returns stock exactly once.
- RFC 7807 problem responses with stable error codes, correlation ids, structured logging and a rate
  limit on the auth endpoints.
- Swagger UI with JWT support, XML comments and request examples.

**Admin panel** (`/admin`)

- Cookie sign-in, separate from the API's bearer tokens.
- Dashboard with revenue, orders waiting for payment or shipping, and low-stock products.
- Category and product management; the product editor is split into *Product info*, *Inventory*,
  *Pictures* and *SEO* tabs, plus a *Sales* tab contributed by a tab provider.
- Order list by status, order details with items and status history, status actions.
- Store settings in four tabs (*General*, *Catalog*, *Orders*, *Security*) that take effect without a
  restart.

## Tech stack

| Area | Choice |
| --- | --- |
| Runtime | .NET 8, ASP.NET Core (controllers + MVC area) |
| Database | MongoDB 7 via `MongoDB.Driver` 2.30 (`Decimal128` money, transactions on replica sets) |
| Auth | JWT bearer for the API, cookie authentication for the admin panel, BCrypt password hashing |
| Validation | FluentValidation |
| Logging | Serilog (console + rolling file), request logging with correlation id |
| Docs | Swashbuckle / Swagger UI |
| Admin UI | Razor views, tag helpers, view components, Bootstrap 5, plain JavaScript |
| Tests | xUnit, FluentAssertions, NSubstitute, `WebApplicationFactory`, Testcontainers |
| Delivery | Dockerfile, docker-compose, GitHub Actions |

## Architecture

```mermaid
flowchart LR
    subgraph Hosts
        API[ECommerce.API<br/>REST controllers, middleware, Swagger]
        Admin[ECommerce.Admin<br/>MVC area, tab strips, tag helpers]
    end
    Web[ECommerce.Web.Common<br/>module loader, current user, permission policies]
    App[ECommerce.Application<br/>services, commands, queries, validators, event handlers]
    Infra[ECommerce.Infrastructure<br/>MongoDB, repositories, cache, JWT, migrations, seeding]
    Domain[ECommerce.Domain<br/>entities, rules, events, settings]
    Kernel[ECommerce.SharedKernel<br/>mediator, paging, module contract]

    API --> Web
    Admin --> Web
    Web --> App
    Infra --> App
    App --> Domain
    App --> Kernel
    Domain --> Kernel
    Infra --> Mongo[(MongoDB)]
```

**Startup modules.** Each project exposes an `IStartupApplication` with a `Priority`. At start-up the
`ModuleLoader` finds every `ECommerce.*.dll` next to the executable, orders the modules and lets each
one register its services; modules that also implement `IStartupPipeline` add middleware and
endpoints. `Program.cs` is a few lines long and adding a module (for example a payment plugin) does
not require touching it.

| Module | Priority | Responsibility |
| --- | --- | --- |
| `InfrastructureStartup` | 0 | Mongo client and mappings, repositories, unit of work, cache, JWT, migrations, seeding, health check |
| `ApplicationStartup` | 100 | Application services, validators, mediator handlers |
| `WebCommonStartup` | 200 | Current user, permission policy provider |
| `AdminStartup` | 500 | Admin cookie scheme, MVC area route, tab providers |
| `ApiStartup` | 1000 | Controllers, JWT bearer, Swagger, rate limiting, request pipeline |

**Mediator.** A small in-house mediator (`IRequest<T>`, `IRequestHandler<,>`, `INotification`) carries
order commands and queries and publishes domain events. Handlers are discovered by assembly scan.

**Repository.** `IRepository<T>` works for every `BaseEntity` and covers lookups, paging, inserts,
updates with an expected-state guard (optimistic concurrency) and atomic increments. A scoped session
context lets repositories join a transaction started by `IUnitOfWork` without passing sessions around.

**Domain events.** Catalog services publish `EntityInserted/Updated/Deleted<T>`; the order handlers publish
`OrderPlacedEvent` and `OrderStatusChangedEvent`. Cache invalidation is done by event handlers, not by
the services that change data.

## Project layout

```
ECommerce.sln
├── src
│   ├── ECommerce.SharedKernel       mediator, paging, IStartupApplication
│   ├── ECommerce.Domain             entities, enums, settings, events, domain exceptions
│   ├── ECommerce.Application        DTOs, services, Orders (commands/queries), validators, event handlers
│   ├── ECommerce.Infrastructure     persistence, repositories, migrations, caching, identity, seeding, logging
│   ├── ECommerce.Web.Common         module loader, current user, permission authorization
│   ├── ECommerce.Admin              Razor class library: Areas/Admin, TagHelpers, Tabs, ViewComponents, wwwroot
│   └── ECommerce.API                host: Program.cs, controllers, middleware, appsettings
├── tests
│   ├── ECommerce.UnitTests          domain rules, handlers with in-memory fakes, cache, tokens, mediator
│   └── ECommerce.IntegrationTests   full HTTP tests against MongoDB
├── docs
│   ├── architecture.md
│   ├── postman/ECommerce.postman_collection.json
│   └── screenshots/
├── Dockerfile
├── docker-compose.yml
└── .github/workflows/ci.yml
```

## Getting started

### Option 1: Docker Compose

```bash
docker compose up --build
```

| URL | |
| --- | --- |
| http://localhost:8080/swagger | Swagger UI |
| http://localhost:8080/admin | Admin panel |
| http://localhost:8080/health | Health check |

Compose starts MongoDB as a single-node replica set (so transactions are available), waits until it
is healthy, then starts the API with demo data. Set `JWT_SIGNING_KEY`, `ADMIN_EMAIL` and
`ADMIN_PASSWORD` in your shell or an `.env` file to override the defaults.

### Option 2: Run locally

Requirements: .NET 8 SDK and MongoDB 6 or newer.

```bash
# MongoDB as a single-node replica set (recommended)
docker run -d --name ecommerce-mongo -p 27017:27017 mongo:7.0 --replSet rs0
docker exec ecommerce-mongo mongosh --quiet --eval "rs.initiate()"

dotnet run --project src/ECommerce.API
```

The `Development` environment ships with a signing key, Swagger enabled and demo data, so the API is
usable right away at https://localhost:5001/swagger and https://localhost:5001/admin.

A standalone MongoDB (no replica set) also works. The application detects that transactions are not
available and falls back to compensating writes: if an order cannot be completed, stock that was
already reserved is released.

### Demo accounts (Development and Compose)

| Role | Email | Password |
| --- | --- | --- |
| Admin | `admin@shop.local` | `Admin123!` |
| Customer | `customer@shop.local` | `Customer123!` |

Demo data contains 4 categories and 12 products. Seeding only runs against an empty database.

## Configuration

All values can be set in `appsettings.json`, user secrets or environment variables
(`Section__Key`, e.g. `Jwt__SigningKey`).

| Key | Default | Notes |
| --- | --- | --- |
| `Mongo:ConnectionString` | `mongodb://localhost:27017/?directConnection=true` | |
| `Mongo:Database` | `ecommerce` | |
| `Mongo:UseTransactions` | `true` | Used only when the server is a replica set |
| `Jwt:SigningKey` | *(empty)* | **Required outside Development**, at least 32 characters |
| `Jwt:Issuer` / `Jwt:Audience` | `ECommerce` / `ECommerce.Clients` | |
| `Jwt:AccessTokenMinutes` | `15` | Refresh token lifetime is a store setting |
| `Cache:DefaultCacheMinutes` | `60` | |
| `Cache:MaxEntries` | `10000` | Upper bound on cached entries |
| `Seed:InitializeDatabase` | `true` | Run migrations and seeding on start-up |
| `Seed:SampleData` | `false` | Demo categories, products and customer |
| `Seed:AdminEmail` / `Seed:AdminPassword` | *(empty)* | Creates the first admin if no admin exists |
| `RateLimiting:AuthPermitLimit` | `20` | Requests per minute per client on `/api/auth/*` |
| `Swagger:Enabled` | `false` | Always on in Development |

Business rules (currency, page sizes, shipping, cancellation window, password policy, lockout...) are
**store settings**, edited in the admin panel and stored in MongoDB. See
[Settings](#settings-permissions-and-caching).

## API overview

| Method | Route | Access | Description |
| --- | --- | --- | --- |
| POST | `/api/auth/register` | anonymous | Create a customer account, returns tokens |
| POST | `/api/auth/login` | anonymous | Returns access and refresh token |
| POST | `/api/auth/refresh` | anonymous | Rotates the refresh token |
| POST | `/api/auth/logout` | refresh token | Revokes the refresh token sent in the body |
| GET | `/api/auth/me` | user | Current user |
| GET | `/api/categories` | anonymous | Published categories |
| GET | `/api/categories/{id}` | anonymous | |
| POST / PUT / DELETE | `/api/categories[/{id}]` | `ManageCatalog` | |
| GET | `/api/products` | anonymous | `search`, `categoryId`, `minPrice`, `maxPrice`, `inStock`, `sortBy` (`name`, `price`, `newest`, `stock`), `sortDirection`, `page`, `pageSize` |
| GET | `/api/products/{id}` | anonymous | |
| POST / PUT / DELETE | `/api/products[/{id}]` | `ManageCatalog` | |
| GET | `/api/cart` | `PlaceOrders` | Cart with current prices, shipping and warnings |
| POST | `/api/cart/items` | `PlaceOrders` | Add a product |
| PUT / DELETE | `/api/cart/items/{productId}` | `PlaceOrders` | Change quantity / remove |
| DELETE | `/api/cart` | `PlaceOrders` | Empty the cart |
| POST | `/api/orders` | `PlaceOrders` | Place an order from the cart, requires `Idempotency-Key` |
| GET | `/api/orders` | user | Own orders; all orders with `ManageOrders` |
| GET | `/api/orders/{id}` | owner or `ManageOrders` | |
| PATCH | `/api/orders/{id}/status` | `ManageOrders` | Move an order through the state machine |
| POST | `/api/orders/{id}/cancel` | owner | Customer cancellation |
| GET | `/health` | anonymous | MongoDB health check |

Every response carries an `X-Correlation-Id` header; send your own to trace a request across services.

## Orders: idempotency, stock and status

### Idempotency

`POST /api/orders` requires an `Idempotency-Key` header (max 64 characters). The key is unique per
user (unique index on `userId + idempotencyKey`) and stored with a SHA-256 fingerprint of the request
body.

| Situation | Result |
| --- | --- |
| New key | `201 Created`, order is placed |
| Same key, same body | `200 OK` with the original order and `Idempotent-Replayed: true` |
| Same key, different body | `409 Conflict`, code `idempotency_key_reused` |
| Two identical requests at the same time | One order; the loser of the race returns the replay |

### Stock

Each order line reserves stock with one guarded update:

```
updateOne({ _id: productId, stockQuantity: { $gte: qty } }, { $inc: { stockQuantity: -qty } })
```

If the filter does not match, there is not enough stock and the request fails with `409` and code
`insufficient_stock`. Two customers can never buy the last unit twice; the integration tests fire
concurrent orders for a product with one unit and expect exactly one success.

On a replica set the reservations, the order insert and the cart reset run in one transaction. On a
standalone server, lines that were already reserved are released if a later step fails.

Prices are copied into the order lines when the order is placed, so later catalog changes do not
alter existing orders.

### Status

```mermaid
stateDiagram-v2
    [*] --> Pending
    Pending --> Paid
    Pending --> Cancelled
    Paid --> Shipped
    Paid --> Cancelled
    Shipped --> Delivered
    Delivered --> [*]
    Cancelled --> [*]
```

- Anything outside the diagram returns `422` with code `invalid_status_transition` and the list of
  allowed statuses.
- Status updates are written with an expected-state filter, so two concurrent cancellations cannot both
  succeed and stock is returned exactly once.
- Customers can cancel a `Pending` order at any time and a `Paid` order within the cancellation window
  (store setting, default 24 hours) if cancellation after payment is enabled.
- Each change is recorded in the order's status history with time, user and note.

## Admin panel and tab strips

The admin panel is an MVC area inside a Razor class library (`ECommerce.Admin`). Large forms are split
into tabs, and **every tab is its own partial view**. The main view only declares the tab strip:

```cshtml
@* Views/Setting/Settings.cshtml *@
<admin-tabstrip name="settings">
    <tab id="general"  title="General"  partial="Settings.TabGeneral" />
    <tab id="catalog"  title="Catalog"  partial="Settings.TabCatalog" />
    <tab id="orders"   title="Orders"   partial="Settings.TabOrders" />
    <tab id="security" title="Security" partial="Settings.TabSecurity" />
</admin-tabstrip>
```

```
Views/Setting/
├── Settings.cshtml
├── Settings.TabGeneral.cshtml
├── Settings.TabCatalog.cshtml
├── Settings.TabOrders.cshtml
└── Settings.TabSecurity.cshtml
```

The same pattern is used for categories (`_CreateOrUpdate.TabInfo`, `_CreateOrUpdate.TabSeo`),
products (`TabInfo`, `TabInventory`, `TabPictures`, `TabSeo`) and order details (`_Details.TabInfo`,
`_Details.TabItems`, `_Details.TabHistory`).

What the tab strip does for you:

- **Remembers the selected tab.** The active tab is posted in a hidden `selected-tab-{name}` field.
  After a failed save the page comes back on the same tab; after a successful save the redirect
  carries `?tab=...`.
- **Points at errors.** Tabs that contain invalid fields get an error badge, and the first one is
  opened automatically.
- **Accepts tabs from outside.** Any `IAdminTabProvider` registered in DI can add tabs to a strip by
  name, rendered from a view component or a partial. `ProductSalesTabProvider` adds the *Sales* tab to
  the product editor this way without changing the product views:

```csharp
public sealed class ProductSalesTabProvider : IAdminTabProvider
{
    public IEnumerable<AdminTab> GetTabs(string tabStripName, object? model)
    {
        if (tabStripName != "product-edit" || model is not ProductModel { Id: { Length: > 0 } productId })
            yield break;

        yield return new AdminTab("sales", "Sales")
        {
            Order = 100,
            ViewComponent = "ProductSales",
            Arguments = new { productId }
        };
    }
}
```

Form rows use the `admin-field` tag helper, which renders label, input, hint, add-on and validation
message from a single line:

```cshtml
<admin-field asp-for="General.Currency" label="Currency" hint="ISO 4217 code shown on carts and orders, e.g. USD or EUR." />
<admin-field asp-for="Catalog.ProductCacheMinutes" label="Product cache duration" addon="minutes" />
<admin-field asp-for="General.SupportEmail" label="Support email" type="email" />
```

### Adding a tab

1. Create `Views/Product/_CreateOrUpdate.TabShipping.cshtml` with `@model ProductModel`.
2. Add `<tab id="shipping" title="Shipping" partial="_CreateOrUpdate.TabShipping" />` to the strip.

Or, from another assembly, implement `IAdminTabProvider` and register it in that assembly's startup
module.

## Settings, permissions and caching

**Settings.** `StoreSettings`, `CatalogSettings`, `OrderSettings` and `SecuritySettings` are plain
classes implementing `ISettings`. `ISettingService` loads them from the `settings` collection, falls
back to defaults, caches them and drops the cache entry on save, so admin changes apply on the next
request. Adding a setting is adding a property.

**Permissions.** Access is checked against permission records (`AccessAdminPanel`, `ManageCatalog`,
`ManageOrders`, `ManageSettings`, `PlaceOrders`), each listing the roles that hold it. Controllers use
`[PermissionAuthorize(Permissions.ManageOrders)]`; a dynamic policy provider turns that into an
authorization policy. The matrix is visible on the *Security* settings tab.

**Caching.** `ICacheBase` is backed by a size-limited memory cache. Keys are grouped by prefix
(`ecommerce.product.`, `ecommerce.category.`, `ecommerce.setting.`, `ecommerce.permission.`) and
removed by event handlers when the underlying entities change. Concurrent misses for the same key
load the value once.

## Database: migrations and seeding

On start-up (`Seed:InitializeDatabase`) the application:

1. Runs pending migrations in version order and records them in the `migrations` collection.
2. Seeds settings, the admin account and, if enabled, demo data.

| Version | Migration |
| --- | --- |
| 1.0.0 | Collections and indexes (unique email, SKU, slugs, `userId + idempotencyKey`, ...) |
| 1.1.0 | Order status index for the admin order list |
| 1.2.0 | Default permission records |

To add a migration, implement `IMigration` with the next version; it is discovered automatically.

Mongo conventions: camelCase fields, enums stored as strings, `decimal` stored as `Decimal128`,
string ids generated as ObjectIds, unknown fields ignored.

## Error format

Errors are returned as `application/problem+json` with a stable `code` and the `traceId`:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Conflict",
  "status": 409,
  "detail": "Only 1 unit(s) of 'USB-C Hub 7-in-1' are available, 2 requested.",
  "code": "insufficient_stock",
  "productId": "6b0d6c...",
  "requested": 2,
  "available": 1,
  "traceId": "0HNQERMNGH6UL:00000001"
}
```

| Status | When |
| --- | --- |
| 400 | Validation errors (`errors` dictionary), missing `Idempotency-Key`, malformed JSON |
| 401 | Missing or invalid token, wrong credentials, locked account, refresh token reuse |
| 403 | Missing permission, or registration is disabled |
| 404 | Unknown resource or route; also returned for orders that belong to another customer |
| 409 | Duplicate email / SKU / slug, insufficient stock, idempotency key reuse, concurrent update |
| 422 | Business rule: empty cart, invalid status transition, cancellation not allowed, minimum order total, unknown category |
| 429 | Auth rate limit exceeded |

## Testing

```bash
dotnet test
```

**Unit tests** (`tests/ECommerce.UnitTests`) need nothing external. They cover the state machine,
cancellation policy, order totals, shipping, slugs, validators, the mediator, the bounded cache, JWT
and password hashing, and the order and auth flows through in-memory repositories (idempotent replay,
stock release on failure, refresh token rotation and reuse detection, lockout).

**Integration tests** (`tests/ECommerce.IntegrationTests`) host the real application with
`WebApplicationFactory` against a real MongoDB. MongoDB is resolved in this order:

1. `ECOMMERCE_TEST_MONGO` environment variable, e.g.
   `mongodb://localhost:27017/?directConnection=true`
2. A `mongo:7.0` replica-set container started with Testcontainers (requires Docker)
3. Otherwise the tests are reported as **skipped**, not failed

They cover the auth flow and token handling, admin and API authorization, catalog permissions,
checkout and idempotent replay, parallel orders and parallel same-key requests, failures in the
middle of checkout, cache invalidation, and the admin sign-in and tabbed pages. The checkout
consistency tests run twice, once with transactions and once without, so both code paths stay
covered.

```powershell
$env:ECOMMERCE_TEST_MONGO = "mongodb://localhost:27017/?directConnection=true"
dotnet test
```

### Test database isolation

- Every test gets its own `WebApplicationFactory` and its own database, named
  `ecommerce_test_<run timestamp>_<run id>_<random>`. Migrations and seed data run against it, so each
  test starts from the same known state no matter what ran before or in parallel.
- The factory drops its database when the test finishes. At the end of the run every database that
  still carries the run prefix (for example after a crashed test) is dropped as well.
- Nothing is shared between tests except the MongoDB server, so tests can be run in any order, singly
  or all together, and repeatedly against the same server. Database names are unique per run, so two
  runs on the same server do not interfere either.
- Product ids, emails and idempotency keys are generated per test; assertions read the database
  directly (`ApiFactory.Collection(...)`) where the API's cache could hide a problem.

## Production readiness

Pre-release review of the parts that usually go wrong in a shop backend, with the tests that prove
each point.

| Area | How it is handled | Tests |
| --- | --- | --- |
| Refresh tokens | 48 random bytes, only the SHA-256 hash is stored. Rotated on every use; the rotation is a conditional write, so two parallel refreshes with the same token cannot both succeed. Presenting a rotated or revoked token revokes the whole token family. Expiry is enforced; logout revokes. | `SecurityTests`, `AuthServiceTests` |
| Passwords | BCrypt (SHA-384 pre-hash, work factor 12, per-hash salt). Older hashes with a lower work factor are upgraded on the next successful login. Lockout after repeated failures. | `PasswordHashingTests`, `SecurityTests`, `AuthServiceTests` |
| Access tokens | HMAC-SHA256 only (`alg` pinned), issuer, audience, lifetime and signature validated, 30 s clock skew. | `SecurityTests.Tampered_access_token_is_rejected` |
| Admin authorization | Every admin controller derives from `BaseAdminController`: admin cookie scheme + `AccessAdminPanel`, plus a section permission (`ManageCatalog`, `ManageOrders`, `ManageSettings`). Bearer tokens are not accepted by admin pages. The signed-in user is re-checked on every admin request, so disabling an account or removing its permission ends the session immediately. All admin POSTs require an antiforgery token. | `AuthorizationCoverageTests`, `SecurityTests`, `AdminPanelTests` |
| API authorization | Every non-GET API action requires authentication or a permission, apart from register/login/refresh/logout. A reflection test fails the build when a new action is added without it. | `AuthorizationCoverageTests` |
| Overselling | One guarded `$inc` per line with `stockQuantity >= qty` in the filter. Stock can never go negative and the sum sold always equals the stock taken. | `ConsistencyTests` (8 buyers for 1 unit; 10 buyers with mixed quantities for 7 units) |
| Idempotency | Unique index on `userId + idempotencyKey` plus a request fingerprint. Parallel requests with one key produce one order; the others return it as a replay, whether they lose on the index, find the cart already emptied or find the stock already taken by the winner. | `ConsistencyTests.Parallel_requests_with_the_same_key_create_one_order`, `PlaceOrderFailureTests` |
| Multi-step writes | On a replica set, stock reservations, order insert and cart reset run in one transaction (retried on transient errors). Without transactions, reservations are released if anything fails before the order is stored; once the order is stored it is the commit point and a failure to empty the cart is logged, not undone. Status changes use an expected-state filter, so concurrent cancellations restock once. | `ConsistencyTests` (both modes), `PlaceOrderFailureTests`, `ChangeOrderStatusCommandHandlerTests` |
| Caching | Product, category, setting and permission caches are cleared by event handlers after inserts, updates, deletes, orders, cancellations and released stock. Settings are cached as JSON, so callers cannot change the cached copy. | `CachingTests`, `MemoryCacheBaseTests` |

### Before going live

- Set `Jwt__SigningKey` to a random value of at least 32 characters and keep it out of source control.
- Run MongoDB as a replica set (Atlas, or three nodes) so the transactional path is used; enable
  authentication and TLS and put credentials in the connection string through secrets.
- Serve the application over HTTPS only. Behind a reverse proxy that terminates TLS, add the
  forwarded-headers middleware (`app.UseForwardedHeaders()` with your proxy's address) so the admin
  cookie is issued as `Secure`.
- Persist ASP.NET Core data protection keys (shared volume, Redis or blob storage) when running more
  than one instance, otherwise admin cookies and antiforgery tokens stop working across instances.
- The cache is in-process. With several instances, either keep cache durations short or replace
  `ICacheBase` with a distributed implementation and publish invalidations to all nodes.
- Access tokens stay valid until they expire (15 minutes by default) after an account is disabled;
  shorten `Jwt:AccessTokenMinutes` if that window is too long.
- Without a replica set, a crash between "order cancelled" and "stock returned" can leave stock lower
  than it should be. The replica-set setup does not have this gap.
- Review the rate limit on `/api/auth/*` (`RateLimiting:AuthPermitLimit`) for your traffic and put the
  API behind a gateway or WAF for wider rate limiting.

## CI and Docker

`.github/workflows/ci.yml` restores, builds with warnings as errors, runs unit tests and integration
tests against a MongoDB service container, uploads test results and builds the Docker image.

The `Dockerfile` is a multi-stage build (SDK image for restore/publish, ASP.NET runtime image to run,
non-root user, port 8080).

## Postman

Import `docs/postman/ECommerce.postman_collection.json`. Set `baseUrl` (default
`https://localhost:5001`), then run *Auth > Login (customer)* and *Auth > Login (admin)*; the scripts
store the tokens and the ids of the last listed product, category and order in collection variables.
*Place order* sends a new `Idempotency-Key` each time; *Place order (fixed key, replay)* shows the
replay behaviour.

## Screenshots

| | |
| --- | --- |
| ![Dashboard](docs/screenshots/admin-dashboard.png) | ![Products](docs/screenshots/admin-product-list.png) |
| ![Order details](docs/screenshots/admin-order-details.png) | ![Security settings](docs/screenshots/admin-settings-security.png) |

More in [docs/screenshots](docs/screenshots/README.md).

## Roadmap

- Payment provider integration as a separate module (webhook moves orders to `Paid`)
- Product variants and attributes
- Discounts and coupon codes
- Customer addresses and wish lists
- Distributed cache (Redis) behind `ICacheBase` for multi-instance deployments
- Admin user and role management screens

## License

[MIT](LICENSE)
