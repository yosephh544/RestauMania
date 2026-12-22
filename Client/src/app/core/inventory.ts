import { locale, translate } from './i18n';

/** Mirrors RestaurantManagement.Infrustructure.Enums.Inventory.InventoryLocationCode. */
export enum InventoryLocationCode {
  Main = 'MAIN',
  Kitchen = 'KITCHEN',
}

/** Permission strings issued by the API (RestaurantManagement.Infrustructure.Common.Constants.Permissions). */
export const InventoryPermissions = {
  view: 'inventory.view',
  itemsManage: 'inventory.items.manage',
  purchase: 'inventory.purchase',
  transfer: 'inventory.transfer',
  recipesManage: 'inventory.recipes.manage',
  adjust: 'inventory.adjust',
  settingsManage: 'settings.inventory.manage',
  marginView: 'inventory.margin.view',
} as const;

/** Rows per page for purchase and transfer receipts; mirrors the store defaults. */
export const INVENTORY_PAGE_SIZE = 20;

/** Debounce applied to inventory search boxes before querying the API. */
export const INVENTORY_SEARCH_DEBOUNCE_MS = 250;

/** Base unit seeded by the API; used as the preferred default when adding an item. */
export const DEFAULT_BASE_UNIT_CODE = 'KG';

export function inventoryLocationLabel(
  code: string,
  locations: ReadonlyArray<{ code: string; name: string }>,
): string {
  const location = locations.find((entry) => entry.code === code);
  if (location) return location.name;
  return translate(code === InventoryLocationCode.Kitchen ? 'Kitchen store' : 'Main store');
}

/** Unit a new document line starts with: the item's default purchase unit, else its first unit. */
export function defaultUnitId(
  units: ReadonlyArray<{ unitId: string; isDefaultPurchase: boolean }> | null | undefined,
  fallback = '',
): string {
  return units?.find((u) => u.isDefaultPurchase)?.unitId ?? units?.[0]?.unitId ?? fallback;
}

/** Location with the given code, else the one at fallbackIndex (stores without seeded codes). */
export function locationByCode<T extends { code: string }>(
  locations: ReadonlyArray<T>,
  code: InventoryLocationCode,
  fallbackIndex = 0,
): T | undefined {
  return locations.find((l) => l.code === code) ?? locations[fallbackIndex];
}

/** Date shown on purchase and transfer receipts. */
export function receiptDay(value: string): string {
  return new Date(value).toLocaleDateString(locale(), { day: 'numeric', month: 'short', year: 'numeric' });
}
