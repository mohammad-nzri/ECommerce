# Architecture notes

Short notes on decisions that are not obvious from the code.

## Why modules instead of one big `Program.cs`

Every project registers itself through `IStartupApplication`. The host only calls
`AddApplicationModules()` and `UseApplicationModules()`. Modules are ordered by `Priority`, so
infrastructure is registered before the services that depend on it, and the API pipeline (which maps
endpoints) runs last. A plugin assembly named `ECommerce.*.dll` dropped next to the host is picked up
the same way.

## Request flow for placing an order

1. `OrdersController.Place` reads the `Idempotency-Key` header and sends a `PlaceOrderCommand`.
2. The handler validates the key and body, then looks for an existing order with the same user and
   key. A match with the same body fingerprint is returned as a replay.
3. Cart lines are resolved against the catalog and copied into order lines (price snapshot).
4. Inside `IUnitOfWork.ExecuteAsync`, each line reserves stock with a guarded `$inc`, the order is
   inserted and the cart emptied. On a replica set this is one transaction, retried on transient
   errors.
5. Without transactions, a failure after some reservations releases them again.
6. A duplicate-key error on the idempotency index means a parallel request with the same key won;
   the handler returns that order as a replay.
7. `OrderPlacedEvent` is published after the write.

## Concurrency

| Risk | Protection |
| --- | --- |
| Overselling | Guarded `$inc` with `stockQuantity >= qty` in the filter |
| Double order on retry | Unique index on `userId + idempotencyKey` plus body fingerprint |
| Same key, parallel requests | Losers return the winner's order: on a duplicate key, on an emptied cart and on a stock failure the handler looks for the replay before giving up |
| Same refresh token, parallel requests | Rotation is written with a filter on the token still being active; the loser is treated as reuse |
| Stale stock after a failed order | Released stock publishes `ProductStockReleasedEvent`, which clears the product cache |
| Double restock on cancel | Status update filtered on the previous status |
| Stale cache | Event handlers remove cache entries by prefix after writes |
| Thundering herd on a cache miss | Per-key lock in `MemoryCacheBase` |

## Authentication schemes

The API uses JWT bearer as the default scheme. The admin area uses its own cookie scheme scoped to
`/admin` with `SameSite=Strict`, and all admin POSTs require an antiforgery token. Bearer tokens are
never accepted by admin pages, and the admin cookie is never accepted by the API.

## Refresh tokens

Refresh tokens are random 48-byte values; only their SHA-256 hash is stored on the user document.
Tokens issued from the same login share a `familyId`. Presenting a token that was already rotated
means it was copied, so every active token in the family is revoked and the user must log in again.
The rotation itself is a conditional replace (`refreshTokens` must still contain the presented hash
with no `revokedOnUtc`), so of several parallel refreshes with one token at most one gets new tokens.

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
