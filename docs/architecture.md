# Architecture notes

Short notes on decisions that are not obvious from the code.

## Why modules instead of one big `Program.cs`

Every project registers itself through `IStartupApplication`, and `Program.cs` lists the modules.
Modules are ordered by `Priority`, so infrastructure is registered before the services that depend on
it, and the API pipeline (which maps endpoints) runs last. The list is explicit on purpose: an earlier
version scanned the output folder for `ECommerce.*.dll`, which made the set of loaded modules depend on
what happened to be deployed.

## Design choices a reviewer may question

- **A small custom mediator.** It carries the order commands (place, cancel, change status), where a
  handler per use case keeps the checkout logic in one place, and the domain events that drive cache
  invalidation across the catalog, settings and permissions. Catalog and cart reads stay in plain
  services because they have no cross-cutting behaviour. MediatR would do the same job; the in-house
  version is under 200 lines and has no licence or version constraints.
- **Permission records in the database.** Roles are fixed (`Admin`, `Customer`), but the mapping from
  role to permission is stored and synchronised by a migration, so the authorization policy, the admin
  settings page and the cache use one source. There is no editing UI yet; until there is, the records
  are effectively configuration.
- **Admin tab providers.** Only the product *Sales* tab uses `IAdminTabProvider` today. It shows how a
  feature in another project adds a tab without the product form knowing about it; for a single tab a
  partial view would be enough.

## Request flow for placing an order

1. `OrdersController.Place` reads the `Idempotency-Key` header and sends a `PlaceOrderCommand`.
2. The handler validates the key and body, then looks for an existing order with the same user and
   key. A match with the same body fingerprint is returned as a replay.
3. Cart lines are resolved against the catalog and copied into order lines (price snapshot).
4. Inside `IUnitOfWork.ExecuteAsync`, each line reserves stock with a guarded `$inc`, the order is
   inserted and the ordered quantities are taken out of the cart (a versioned write, so lines added in
   the meantime stay). On a replica set this is one transaction, retried on transient errors.
5. Without transactions, a failure after some reservations releases them again.
6. A duplicate-key error on the idempotency index means a parallel request with the same key won;
   the handler returns that order as a replay. A duplicate on the order number index is retried with
   a new number (up to three attempts).
7. `OrderPlacedEvent` is published after the write.

## Concurrency

| Risk | Protection |
| --- | --- |
| Overselling | Guarded `$inc` with `stockQuantity >= qty` in the filter |
| Product edit during checkout | Product updates `$set` only catalog fields and never write `stockQuantity`; stock changes go through a guarded `$inc` adjustment |
| Double order on retry | Unique index on `userId + idempotencyKey` plus body fingerprint |
| Same key, parallel requests | Losers return the winner's order: on a duplicate key, on an emptied cart and on a stock failure the handler looks for the replay before giving up |
| Same refresh token, parallel requests | Rotation is a conditional update on the token still being active; the loser is treated as reuse |
| Login next to a refresh | Tokens live in their own collection, so a login inserts a new token and never rewrites the others |
| Parallel wrong passwords | Failure counter is an atomic `$inc`; the lock is set from the returned value, and a successful login is conditional on the account not being locked |
| Stale stock after a failed order | Released stock publishes `ProductStockReleasedEvent`, which clears the product cache |
| Double restock on cancel | Status update filtered on the previous status |
| Customer cancels while the order is being marked paid | The status the policy checked is passed as the expected status |
| Two changes to one cart | Cart `version` in the update filter; the loser re-reads and re-applies its change |
| Stale value cached after an invalidation | Generation counter in `MemoryCacheBase`; a load that overlaps an invalidation is not stored |
| Stale cache | Event handlers remove cache entries by prefix after writes |
| Thundering herd on a cache miss | Per-key lock in `MemoryCacheBase` |

## Authentication schemes

The API uses JWT bearer as the default scheme. The admin area uses its own cookie scheme scoped to
`/admin` with `SameSite=Strict`, and all admin POSTs require an antiforgery token. Bearer tokens are
never accepted by admin pages, and the admin cookie is never accepted by the API.

## Refresh tokens

Refresh tokens are random 48-byte values; only their SHA-256 hash is stored, one document per token
in the `refresh_tokens` collection (unique index on the hash, TTL index on the expiry). Tokens issued
from the same login share a `familyId`. Presenting a token that was already rotated means it was
copied, so every active token in the family is revoked and the user must log in again.

Every change is a single atomic update: rotation sets `revokedOnUtc` only where it is still null and
the token has not expired, logout revokes one token, reuse revokes the family with one `updateMany`.
On refresh the successor token is stored before the old one is retired, so if a parallel refresh won
the race, the family revocation also catches the successor. Nothing ever rewrites the user document
to change tokens, which is what used to let a login undo a rotation that happened at the same time.

## Sign-in protection

- Failed logins increment `failedLoginAttempts` with `$inc`; the request that reaches the limit sets
  `lockoutEndUtc` with a conditional update. Parallel guesses are all counted.
- A successful login resets the counter with an update that only matches while the account is not
  locked, so a correct password racing the lock cannot slip through.
- Unknown emails are verified against a dummy BCrypt hash, so response times do not reveal which
  accounts exist. A locked account answers `account_locked` only when the password is correct; wrong
  guesses get the same `invalid_credentials` as everyone else and do not extend the lock.
- The API auth endpoints and the admin login form share the per-IP `auth` rate limit.

## Admin sessions

The admin cookie is validated on every request against the stored user: it must still exist, be
active, not be locked out, have the same role, and that role must still hold `AccessAdminPanel`.
Otherwise the cookie is rejected and removed.

## Settings

Settings are stored as one document per settings class (`name` = class name, `value` = JSON). The
cache holds the serialized form, so callers always receive their own instance and cannot change the
cached copy by accident.

## Admin tab strips

`<admin-tabstrip>` collects its `<tab>` children, asks every `IAdminTabProvider` for extra tabs, sorts
them by order and renders Bootstrap tabs. Tab ids are prefixed with the strip name, which allows more
than one strip on a page. The selected tab travels in a hidden field on POST and in `?tab=` on
redirects; `admin.js` keeps both in sync and marks tabs that contain validation errors.
