<!-- claude-projects-attribution -->
_Requested by **sky001** · [project thread](https://claude.ai/code/project/chan_01EqAaXoi1L4vaqy8MQxGHgs?thread=cmsg_01EqAaXoi1L4vaqy8MQxGHgs5YUz1DAyYnXiFp51cbpuQd)_

## Summary

Adds a per-restaurant **Customer QR menu**: a public menu link and QR code where customers browse the menu and send an order to staff. It is a platform module that only the SuperAdmin can switch on, built the same way as the inventory module.

### How it mirrors the inventory module
| Inventory | QR menu |
|---|---|
| `Restaurant.InventoryAllowed` | `Restaurant.QrMenuAllowed` (default **off**) |
| Migration `AddRestaurantInventoryAllowed` | Migration `AddQrMenuOrdering` |
| `PATCH /platform/restaurants/{id}/modules` → `inventoryAllowed` | same endpoint → `qrMenuAllowed` (optional, so old callers leave it unchanged) |
| `[RequireInventoryEnabled]` → 409 `INVENTORY_DISABLED` | `[RequireQrMenuEnabled]` → 409 `QR_MENU_DISABLED` on the staff inbox |
| `settings.inventoryAllowed` hides nav | `settings.qrMenuAllowed` hides nav, QR card and inbox |
| Switch in Platform → Settings → Platform modules | second switch in the same card |

### Backend
- `GET /api/v1/public/menu/{slug}`: anonymous menu (branding, active branches, categories and items).
- `POST /api/v1/public/menu/{slug}/orders`: places a customer order (dine-in with table number, or takeaway) into the branch inbox.
- `GET /api/v1/public/menu/{slug}/orders/{id}`: the customer polls status (pending, accepted, declined with reason).
- All public calls return **404 unless the restaurant is active and `QrMenuAllowed` is on**, so disabled restaurants expose nothing. They are rate-limited per IP (`public-menu` 120/min, `public-orders` 10/min).
- Staff inbox `GET/POST /api/v1/qr-orders[/{id}/accept|reject]` (`orders.view` / `orders.create`). Accepting creates a regular `Order` through `OrderService.CreateOrderAsync`, owned by the accepting staff member, so kitchen, bar, billing and inventory consumption work unchanged. `CustomerOrder.Status` is a concurrency token so two people cannot accept the same order twice, and a failed accept puts the request back in the inbox.
- New tables `customer_orders` and `customer_order_items` (branch-scoped, so tenant filters apply).

### Frontend
- **SuperAdmin**: "Customer QR menu" switch in Platform modules; when on, a QR card with the link, optional branch and table number, copy and PNG download.
- **Owner/Manager**: the same QR card at the top of Menu; a "QR Orders" nav entry.
- **Waiter**: "QR Orders" nav entry; accepting opens the new order.
- **Customers**: `/m/:slug` mobile page (outside the staff shell, no login) with a cart, dine-in or takeaway, and live status. `?table=T5` and `?branch=CODE` from the QR are prefilled.
- Uses the `qrcode` npm package to render QR codes in the browser.

## Test plan
- [x] `dotnet build`: 0 warnings, 0 errors
- [x] 12 new tests (`QrMenuServiceTests`, `QrMenuModuleGateTests`, 2 in `PlatformModuleTests`) pass
- [x] Full suite: same 27 failures as `main` before this change (`SettlementTests`, `MenuSectionTests`, `PlatformNotSupportedException` on Linux), and no new failures
- [x] `ng build --configuration production` succeeds (the initial-bundle budget warning already exists on `main`)
- [ ] Apply the migration on SQL Server (`dotnet ef database update`)
- [ ] Manual: enable the module for a restaurant, scan the QR on a phone, place an order, accept it as a waiter, and see it on the kitchen board
- [ ] Manual: disable the module and confirm `/m/<slug>` shows "Menu not available" and the nav entries disappear

## Notes
- New UI strings are in English; Amharic translations still need to be added to `i18n.ts`.
- Customers do not pay online. Taxes and fees are calculated when staff accept the order.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01C2ZrD9kKZ5cCndpFHANEcD
