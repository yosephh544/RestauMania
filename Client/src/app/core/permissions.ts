export interface PermissionOption {
  name: string;
  label: string;
}

export interface PermissionGroup {
  key: string;
  label: string;
  options: PermissionOption[];
}

const G = (key: string, label: string, options: [string, string][]): PermissionGroup => ({
  key,
  label,
  options: options.map(([name, text]) => ({ name, label: text })),
});

export const PERMISSION_GROUPS: PermissionGroup[] = [
  G('staff', 'Staff & access', [
    ['users.view', 'View staff accounts'],
    ['users.create', 'Create staff accounts'],
    ['users.update', 'Edit staff and reset passwords'],
    ['users.status.manage', 'Activate or deactivate staff'],
    ['roles.manage', 'Change role permissions'],
  ]),
  G('shifts', 'Shifts & schedule', [
    ['shifts.view', 'View shifts and schedule'],
    ['shifts.manage', 'Assign, swap and cover shifts'],
    ['shifts.configure', 'Set up shift windows'],
  ]),
  G('menu', 'Menu', [
    ['menu.view', 'View menu'],
    ['menu.categories.manage', 'Manage menu categories'],
    ['menu.items.manage', 'Add and edit menu items'],
    ['menu.availability.manage', 'Mark items sold out'],
  ]),
  G('orders', 'Orders & tables', [
    ['orders.view', 'View orders'],
    ['orders.create', 'Create orders'],
    ['orders.items.add', 'Add items to orders'],
    ['orders.reorder', 'Reorder cancelled items'],
    ['orders.serve', 'Mark orders served'],
    ['tables.view', 'View tables and floor'],
    ['tables.manage', 'Manage tables and bookings'],
    ['bills.generate', 'Generate bills'],
    ['bills.discount', 'Apply bill discounts'],
    ['bills.reopen', 'Reopen bills'],
  ]),
  G('stations', 'Kitchen & bar', [
    ['kitchen.view', 'View kitchen board'],
    ['kitchen.update', 'Update kitchen tickets'],
    ['kitchen.cancel', 'Cancel kitchen orders'],
    ['bar.view', 'View bar board'],
    ['bar.update', 'Update bar tickets'],
    ['bar.cancel', 'Cancel bar orders'],
    ['issues.resolve', 'Resolve kitchen and bar issues'],
  ]),
  G('payments', 'Payments & tips', [
    ['payments.initiate', 'Collect payments'],
    ['payments.view', 'View bills and payments'],
    ['payments.retract', 'Refund or transfer payments'],
    ['tips.view', 'View own tips'],
    ['tips.view_all', 'View all staff tips'],
  ]),
  G('reports', 'Reports & audit', [
    ['reports.view', 'View reports'],
    ['audit.view', 'View audit log'],
  ]),
  G('inventory', 'Inventory', [
    ['inventory.view', 'View inventory'],
    ['inventory.items.manage', 'Manage inventory items'],
    ['inventory.purchase', 'Record stock purchases'],
    ['inventory.transfer', 'Transfer stock between stores'],
    ['inventory.recipes.manage', 'Manage recipes'],
    ['inventory.waste', 'Record spoiled or lost stock'],
    ['inventory.adjust', 'Record count corrections'],
    ['inventory.approve', 'Approve stock adjustments'],
    ['inventory.reports', 'View inventory reports'],
    ['inventory.margin.view', 'View menu profit and margin'],
    ['settings.inventory.manage', 'Change inventory rules and stores'],
  ]),
  G('finance', 'Finance', [
    ['finance.view', 'View expenses and income'],
    ['finance.record', 'Record and settle expenses'],
    ['finance.configure', 'Set up finance categories and rules'],
    ['finance.payroll', 'Manage payroll and salaries'],
    ['finance.reports', 'View the profit report'],
  ]),
  G('settings', 'Restaurant settings', [
    ['settings.view', 'View restaurant settings'],
    ['settings.manage', 'Change restaurant settings'],
    ['settings.payments.manage', 'Manage payment accounts'],
  ]),
];

const MODULE_BY_PREFIX: [string, string][] = [
  ['users.', 'Staff & access'],
  ['roles.', 'Staff & access'],
  ['shifts.', 'Shifts & schedule'],
  ['menu.', 'Menu'],
  ['orders.', 'Orders & tables'],
  ['tables.', 'Orders & tables'],
  ['bills.', 'Orders & tables'],
  ['kitchen.', 'Kitchen & bar'],
  ['bar.', 'Kitchen & bar'],
  ['issues.', 'Kitchen & bar'],
  ['payments.', 'Payments & tips'],
  ['tips.', 'Payments & tips'],
  ['reports.', 'Reports & audit'],
  ['audit.', 'Reports & audit'],
  ['inventory.', 'Inventory'],
  ['settings.inventory.', 'Inventory'],
  ['finance.', 'Finance'],
  ['settings.', 'Restaurant settings'],
];

export function permissionLabel(name: string): string {
  for (const group of PERMISSION_GROUPS) {
    const option = group.options.find((o) => o.name === name);
    if (option) return option.label;
  }
  return name;
}

/** Groups filtered to the catalog returned by the API, appending unknown permissions at the end. */
export function permissionGroups(catalog: string[]): PermissionGroup[] {
  const allowed = new Set(catalog);
  const known = new Set<string>();
  const groups: PermissionGroup[] = [];
  for (const group of PERMISSION_GROUPS) {
    const options = group.options.filter((o) => {
      known.add(o.name);
      return allowed.size === 0 || allowed.has(o.name);
    });
    if (options.length) groups.push({ ...group, options });
  }
  const extras = catalog.filter((name) => !known.has(name));
  if (extras.length) {
    groups.push(
      G(
        'other',
        'Other',
        extras.map((name) => [name, name]),
      ),
    );
  }
  return groups;
}

/** Friendly module names covered by a role's permission set, in display order. */
export function roleModuleLabels(permissions: string[]): string[] {
  const labels = new Set<string>();
  for (const name of permissions) {
    const match = MODULE_BY_PREFIX.find(([prefix]) => name.startsWith(prefix));
    labels.add(match ? match[1] : 'Other');
  }
  const order = [...PERMISSION_GROUPS.map((g) => g.label), 'Other'];
  return order.filter((label) => labels.has(label));
}
