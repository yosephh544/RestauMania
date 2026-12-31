import { Routes } from '@angular/router';
import { authGuard, permissionGuard, roleGuard } from './core/guards';
import { financeGuard, financeHome, FinancePermissions, profitReportRedirect } from './core/finance';
import { InventoryPermissions } from './core/inventory';
import { Role, Station } from './core/models';
import { Shell } from './layout/shell';
import { Home } from './pages/home';
import { LoginPage } from './pages/auth/login';
import { ForgotPasswordPage } from './pages/auth/forgot-password';
import { ResetPasswordPage } from './pages/auth/reset-password';

export const routes: Routes = [
  {
    path: 'login',
    title: 'Sign in',
    component: LoginPage,
  },
  {
    path: 'forgot-password',
    title: 'Forgot password',
    component: ForgotPasswordPage,
  },
  {
    path: 'reset-password',
    title: 'Reset password',
    component: ResetPasswordPage,
  },
  {
    // Public customer QR menu. The API serves it only for restaurants whose QR
    // menu module is enabled by the SuperAdmin.
    path: 'm/:slug',
    title: 'Menu',
    loadComponent: () => import('./pages/public/menu').then((m) => m.PublicMenuPage),
  },
  {
    path: '',
    component: Shell,
    canActivate: [authGuard],
    children: [
      {
        path: '',
        pathMatch: 'full',
        component: Home,
      },
      {
        path: 'profile',
        title: 'My profile',
        loadComponent: () => import('./pages/profile/profile').then((m) => m.ProfilePage),
      },
      {
        path: 'waiter',
        canActivate: [roleGuard],
        data: { roles: [Role.Waiter] },
        children: [
          {
            path: 'new',
            title: 'New order',
            loadComponent: () => import('./pages/waiter/new-order').then((m) => m.NewOrderPage),
          },
          {
            path: 'orders',
            title: 'My orders',
            loadComponent: () => import('./pages/waiter/orders').then((m) => m.WaiterOrdersPage),
          },
          {
            path: 'orders/:id',
            title: 'Order',
            loadComponent: () => import('./pages/waiter/order-detail').then((m) => m.OrderDetailPage),
          },
          {
            path: 'issues',
            title: 'Kitchen & bar issues',
            loadComponent: () => import('./pages/waiter/issues').then((m) => m.WaiterIssuesPage),
          },
          {
            path: 'reports',
            title: 'My performance',
            loadComponent: () => import('./pages/waiter/reports').then((m) => m.WaiterReportsPage),
          },
          { path: '', pathMatch: 'full', redirectTo: 'new' },
        ],
      },
      {
        path: 'kitchen',
        canActivate: [roleGuard],
        data: { roles: [Role.Kitchen], station: Station.Kitchen },
        children: [
          {
            path: '',
            title: 'Kitchen board',
            loadComponent: () => import('./pages/kitchen/board').then((m) => m.KitchenBoardPage),
          },
          {
            path: 'reports',
            title: 'Kitchen performance',
            data: { station: Station.Kitchen },
            loadComponent: () => import('./pages/kitchen/reports').then((m) => m.StationReportsPage),
          },
          {
            path: ':id',
            title: 'Ticket',
            loadComponent: () => import('./pages/kitchen/ticket').then((m) => m.KitchenTicketPage),
          },
        ],
      },
      {
        path: 'bar',
        canActivate: [roleGuard],
        data: { roles: [Role.Bartender], station: Station.Bar },
        children: [
          {
            path: '',
            title: 'Bar board',
            loadComponent: () => import('./pages/kitchen/board').then((m) => m.KitchenBoardPage),
          },
          {
            path: 'reports',
            title: 'Bar performance',
            data: { station: Station.Bar },
            loadComponent: () => import('./pages/kitchen/reports').then((m) => m.StationReportsPage),
          },
          {
            path: ':id',
            title: 'Bar ticket',
            loadComponent: () => import('./pages/kitchen/ticket').then((m) => m.KitchenTicketPage),
          },
        ],
      },
      {
        path: 'cashier',
        children: [
          {
            path: 'bills',
            title: 'Open bills',
            canActivate: [permissionGuard],
            data: { permissions: ['payments.view'] },
            loadComponent: () => import('./pages/cashier/bills').then((m) => m.CashierBillsPage),
          },
          {
            path: 'bills/:id',
            title: 'Bill',
            canActivate: [permissionGuard],
            data: { permissions: ['payments.view'] },
            loadComponent: () => import('./pages/cashier/bill-detail').then((m) => m.BillDetailPage),
          },
          {
            path: 'bills/:id/receipt',
            title: 'Receipt',
            canActivate: [permissionGuard],
            data: { permissions: ['payments.view'] },
            loadComponent: () => import('./pages/cashier/receipt').then((m) => m.ReceiptPage),
          },
          {
            path: 'payments',
            title: 'Payments',
            canActivate: [permissionGuard],
            data: { permissions: ['payments.view'] },
            loadComponent: () => import('./pages/cashier/payments').then((m) => m.CashierPaymentsPage),
          },
          {
            path: 'reports',
            title: 'Reports',
            canActivate: [permissionGuard],
            data: { permissions: ['reports.view'] },
            loadComponent: () => import('./pages/manager/reports').then((m) => m.ReportsPage),
          },
          { path: '', pathMatch: 'full', redirectTo: 'bills' },
        ],
      },
      {
        path: 'manager',
        children: [
          {
            path: '',
            title: 'Dashboard',
            canActivate: [roleGuard],
            data: { roles: [Role.Manager, Role.Owner] },
            loadComponent: () => import('./pages/manager/dashboard').then((m) => m.ManagerDashboardPage),
          },
          {
            path: 'reports',
            title: 'Reports',
            canActivate: [permissionGuard],
            data: { permissions: ['reports.view'] },
            loadComponent: () => import('./pages/manager/reports').then((m) => m.ReportsPage),
          },
          {
            path: 'staff',
            title: 'Staff',
            canActivate: [permissionGuard],
            data: { permissions: ['users.view'] },
            loadComponent: () => import('./pages/manager/staff').then((m) => m.StaffPage),
          },
          {
            path: 'password-resets',
            title: 'Password resets',
            canActivate: [permissionGuard],
            data: { permissions: ['users.update'] },
            loadComponent: () => import('./pages/manager/password-resets').then((m) => m.PasswordResetsPage),
          },
          {
            path: 'shifts',
            title: 'Shifts',
            canActivate: [permissionGuard],
            data: { permissions: ['shifts.view'] },
            loadComponent: () => import('./pages/manager/shifts').then((m) => m.ShiftsPage),
          },
          {
            path: 'issues',
            title: 'Kitchen & bar issues',
            canActivate: [permissionGuard],
            data: { permissions: ['orders.view'] },
            loadComponent: () => import('./pages/manager/issues').then((m) => m.ManagerIssuesPage),
          },
          {
            path: 'audit',
            title: 'Audit log',
            canActivate: [permissionGuard],
            data: { permissions: ['audit.view'] },
            loadComponent: () => import('./pages/manager/audit').then((m) => m.AuditLogPage),
          },
          {
            path: 'menu',
            title: 'Menu',
            canActivate: [permissionGuard],
            data: { permissions: ['menu.categories.manage', 'menu.items.manage'], allPermissions: ['menu.view'] },
            loadComponent: () => import('./pages/manager/menu').then((m) => m.MenuPage),
          },
        ],
      },
      {
        path: 'qr-orders',
        canActivate: [permissionGuard],
        data: { permissions: ['orders.view'] },
        title: 'QR orders',
        loadComponent: () => import('./pages/qr-orders/inbox').then((m) => m.QrOrdersPage),
      },
      {
        path: 'bookings',
        canActivate: [permissionGuard],
        data: { permissions: ['tables.view'] },
        title: 'Bookings',
        loadComponent: () => import('./pages/bookings/bookings').then((m) => m.BookingsPage),
      },
      {
        path: 'inventory',
        canActivate: [permissionGuard],
        data: { permissions: [InventoryPermissions.view] },
        children: [
          {
            path: 'items',
            title: 'Inventory items',
            loadComponent: () => import('./pages/inventory/items').then((m) => m.InventoryItemsPage),
          },
          {
            path: 'stock',
            title: 'Stock',
            loadComponent: () => import('./pages/inventory/stock').then((m) => m.InventoryStockPage),
          },
          {
            path: 'stores',
            title: 'Stores',
            loadComponent: () => import('./pages/inventory/stores').then((m) => m.InventoryStoresPage),
          },
          // Old bookmarks from when every branch had a fixed main and kitchen store.
          { path: 'main', redirectTo: 'stock' },
          { path: 'kitchen', redirectTo: 'stock' },
          {
            path: 'purchases',
            title: 'Purchases',
            loadComponent: () => import('./pages/inventory/purchases').then((m) => m.InventoryPurchasesPage),
          },
          {
            path: 'transfers',
            title: 'Stock transfers',
            loadComponent: () => import('./pages/inventory/transfers').then((m) => m.InventoryTransfersPage),
          },
          {
            path: 'recipes',
            title: 'Recipes',
            loadComponent: () => import('./pages/inventory/recipes').then((m) => m.InventoryRecipesPage),
          },
          { path: '', pathMatch: 'full', redirectTo: 'items' },
        ],
      },
      {
        path: 'finance',
        children: [
          {
            path: 'report',
            title: 'Profit report',
            redirectTo: profitReportRedirect,
          },
          {
            path: 'entries',
            title: 'Expenses & income',
            canActivate: [financeGuard],
            data: { permission: FinancePermissions.view },
            loadComponent: () => import('./pages/finance/entries').then((m) => m.FinanceEntriesPage),
          },
          {
            path: 'recurring',
            title: 'Recurring bills',
            canActivate: [financeGuard],
            data: { permission: FinancePermissions.view },
            loadComponent: () => import('./pages/finance/recurring').then((m) => m.FinanceRecurringPage),
          },
          {
            path: 'payroll',
            title: 'Payroll',
            canActivate: [financeGuard],
            data: { permission: FinancePermissions.payroll },
            loadComponent: () => import('./pages/finance/payroll').then((m) => m.FinancePayrollPage),
          },
          {
            path: 'setup',
            title: 'Finance setup',
            canActivate: [financeGuard],
            data: { permission: FinancePermissions.configure },
            loadComponent: () => import('./pages/finance/setup').then((m) => m.FinanceSetupPage),
          },
          { path: '', pathMatch: 'full', redirectTo: financeHome },
        ],
      },
      {
        path: 'platform',
        canActivate: [roleGuard],
        data: { roles: [Role.SuperAdmin] },
        children: [
          {
            path: 'restaurants',
            title: 'Platform',
            loadComponent: () => import('./pages/platform/restaurants').then((m) => m.PlatformRestaurantsPage),
          },
          {
            path: 'payments',
            title: 'Payments',
            loadComponent: () => import('./pages/platform/payments').then((m) => m.PlatformPaymentsPage),
          },
          { path: '', pathMatch: 'full', redirectTo: 'restaurants' },
        ],
      },
      {
        path: 'admin',
        children: [
          {
            path: 'users',
            title: 'Users & roles',
            canActivate: [permissionGuard],
            data: { permissions: ['users.view', 'roles.manage'] },
            loadComponent: () => import('./pages/admin/users').then((m) => m.UsersPage),
          },
          {
            path: 'settings',
            title: 'Settings',
            canActivate: [permissionGuard],
            data: {
              permissions: [
                'settings.view',
                'settings.manage',
                'settings.payments.manage',
                'settings.inventory.manage',
              ],
            },
            loadComponent: () => import('./pages/admin/settings').then((m) => m.SettingsPage),
          },
          { path: '', pathMatch: 'full', redirectTo: 'users' },
        ],
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
