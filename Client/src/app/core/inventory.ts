import { locale } from './i18n';

/** Permission strings issued by the API (RestaurantManagement.Infrustructure.Common.Constants.Permissions). */
export const InventoryPermissions = {
  view: 'inventory.view',
  itemsManage: 'inventory.items.manage',
  purchase: 'inventory.purchase',
  transfer: 'inventory.transfer',
  recipesManage: 'inventory.recipes.manage',
  adjust: 'inventory.adjust',
  waste: 'inventory.waste',
  approve: 'inventory.approve',
  settingsManage: 'settings.inventory.manage',
  marginView: 'inventory.margin.view',
} as const;

/** Rows per page for purchase and transfer receipts; mirrors the store defaults. */
export const INVENTORY_PAGE_SIZE = 20;

/** Debounce applied to inventory search boxes before querying the API. */
export const INVENTORY_SEARCH_DEBOUNCE_MS = 250;

/** Base unit seeded by the API; used as the preferred default when adding an item. */
export const DEFAULT_BASE_UNIT_CODE = 'KG';

/** Unit a new document line starts with: the item's default purchase unit, else its first unit. */
export function defaultUnitId(
  units: ReadonlyArray<{ unitId: string; isDefaultPurchase: boolean }> | null | undefined,
  fallback = '',
): string {
  return units?.find((u) => u.isDefaultPurchase)?.unitId ?? units?.[0]?.unitId ?? fallback;
}

/** Date shown on purchase and transfer receipts. */
export function receiptDay(value: string): string {
  return new Date(value).toLocaleDateString(locale(), { day: 'numeric', month: 'short', year: 'numeric' });
}
