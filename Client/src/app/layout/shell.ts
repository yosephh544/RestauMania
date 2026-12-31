import { Component, computed, effect, HostListener, inject, OnDestroy, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { AuthService, ROLE_HOME } from '../core/auth.service';
import { assetUrl } from '../core/api.config';
import { ApiService } from '../core/api.service';
import { applyTenantBranding, resetTenantBranding } from '../core/branding';
import { I18nService, locale, TranslatePipe } from '../core/i18n';
import { financeTabs } from '../core/finance';
import { InventoryPermissions } from '../core/inventory';
import { initials, MyShift, Role, ROLE_LABEL } from '../core/models';
import { NotificationService } from '../core/notification.service';
import { PasswordResetService } from '../core/password-reset.service';
import { Store } from '../core/store';
import { ToastService, ToastTone } from '../core/toast.service';
import { BrandMark } from '../shared/brand-mark';
import { Wordmark } from '../shared/wordmark';
import { Icon, IconName } from '../shared/icon';
import { ThemeToggleComponent } from '../shared/theme-toggle';

interface NavItem {
  label: string;
  path: string;
  icon: IconName;
  count?: number;
}

interface NavGroup {
  label: string;
  items: NavItem[];
}

interface NavSection {
  label: string;
  path: string;
  icon: IconName;
  tabs?: NavItem[];
}

interface BranchOption {
  id: string;
  name: string;
  code: string;
  isActive: boolean;
}

interface SidebarPromo {
  icon: IconName;
  title: string;
  text: string;
  cta: string;
  path: string;
}

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, BrandMark, Icon, TranslatePipe, Wordmark, ThemeToggleComponent],
  template: `
    <div class="app-shell">
      @if (mobileOpen()) {
        <div class="sidebar-overlay" (click)="mobileOpen.set(false)"></div>
      }

      <aside class="sidebar" [class.open]="mobileOpen()">
        <a class="sidebar-wordmark" [routerLink]="home()">
          <span class="sidebar-wordmark-main">
            <span class="brand-mark sidebar-product-mark"><app-icon name="logo" /></span>
            <app-wordmark />
          </span>
          <span class="sidebar-tagline">{{ 'For every kitchen, bar and counter' | t }}</span>
        </a>

        @for (group of navGroups(); track group.label) {
          <div class="nav-group">
            <div class="nav-label">{{ group.label }}</div>
            @for (item of group.items; track item.path) {
              <a
                class="nav-item"
                [routerLink]="item.path"
                [class.active]="isSectionActive(item)"
                (click)="mobileOpen.set(false)"
              >
                <app-icon [name]="item.icon" />
                <span>{{ item.label }}</span>
                @if (item.count) {
                  <span class="nav-count">{{ item.count }}</span>
                }
              </a>
            }
          </div>
        }

        @if (promo(); as p) {
          <div class="sidebar-promo">
            <span class="sidebar-promo-icon"><app-icon [name]="p.icon" /></span>
            <div class="sidebar-promo-title">{{ p.title | t }}</div>
            <p>{{ p.text | t }}</p>
            <a class="sidebar-promo-btn" [routerLink]="p.path" (click)="mobileOpen.set(false)">
              {{ p.cta | t }} <app-icon name="chevron-right" />
            </a>
          </div>
        }

        <div class="sidebar-foot">
          <a class="side-user" routerLink="/profile" (click)="mobileOpen.set(false)">
            <span class="avatar">{{ initials(user()?.name ?? '') }}</span>
            <div class="side-user-copy">
              <strong>{{ user()?.name }}</strong>
              <span>{{ roleLabel() }} · {{ 'My profile' | t }}</span>
            </div>
          </a>
          <button class="side-logout" type="button" (click)="logout()">
            <app-icon name="logout" /> {{ 'Sign out' | t }} </button>
        </div>
      </aside>

      <div class="main-col">
        <header class="topbar">
          <button class="hamburger" type="button" [attr.aria-label]="'Open menu' | t" (click)="mobileOpen.set(true)">
            <app-icon name="menu" />
          </button>
          <a class="topbar-brand" [routerLink]="home()" [attr.aria-label]="isPlatform() ? 'Platform console' : settings().restaurant">
            <app-brand-mark [logo]="isPlatform() ? null : brandLogo()" [name]="isPlatform() ? null : settings().restaurant" />
            <app-wordmark class="topbar-wordmark" />
          </a>

          <div class="topbar-greeting">
            <span class="topbar-hello">{{ greeting() }}, <strong>{{ firstName() || roleLabel() }}</strong></span>
            <span class="topbar-sub">{{ isPlatform() ? ('Platform overview' | t) : ('Here is your floor at a glance.' | t) }}</span>
          </div>

          @if (!isPlatform()) {
          <div class="branch-wrap">
            @if (canSwitchBranch()) {
              <button
                class="branch-btn clickable"
                type="button"
                (click)="toggleBranchMenu()"
                [attr.aria-expanded]="branchMenu()"
                [attr.aria-label]="'Switch branch' | t"
              >
                <app-icon name="table" />
                <span class="branch-name">{{ settings().branch }}</span>
                <app-icon class="chev" name="chevron-down" />
              </button>

              @if (branchMenu()) {
                <div class="branch-menu">
                  <div class="menu-top">
                    <strong>{{ 'Switch branch' | t }}</strong>
                    <span>{{ settings().restaurant }}</span>
                  </div>
                  @for (branch of branches(); track branch.id) {
                    <button
                      type="button"
                      [class.current]="branch.id === activeBranchId()"
                      [disabled]="switching()"
                      (click)="chooseBranch(branch)"
                    >
                      <app-icon name="table" />
                      <span class="branch-option">
                        <strong>{{ branch.name }}</strong>
                        <small>{{ branch.code }}</small>
                      </span>
                      @if (branch.id === activeBranchId()) {
                        <app-icon name="check" />
                      }
                    </button>
                  } @empty {
                    <div class="branch-empty">{{ 'No other branches available.' | t }}</div>
                  }
                </div>
              }
            } @else {
              <div class="branch-btn">
                <app-icon name="table" />
                <span class="branch-name">{{ settings().branch }}</span>
                <app-icon class="chev" name="chevron-down" />
              </div>
            }
          </div>
          }

          @if (!isPlatform()) {
            <div class="topbar-restaurant" [attr.title]="settings().restaurant">
              <span class="topbar-restaurant-mark" aria-hidden="true">
                <app-brand-mark [logo]="brandLogo()" [name]="settings().restaurant" />
              </span>
              <span class="topbar-restaurant-copy">
                <strong>{{ settings().restaurant }}</strong>
              </span>
            </div>
          }

          <div class="top-right">
            @if (store.myShift(); as shift) {
              <span
                class="shift-badge"
                [class.on]="shift.canSignInNow"
                [class.free]="shift.unrestricted"
                [title]="shift.message ?? ''"
              >
                <app-icon name="clock" />
                {{ shiftBadge(shift) }}
              </span>
            }
            <span class="top-date">{{ today() }}</span>
            <app-theme-toggle />
            <button
              class="lang-btn"
              type="button"
              (click)="i18n.toggle()"
              [attr.title]="(i18n.lang() === 'en' ? 'Switch to Amharic' : 'Switch to English') | t"
              [attr.aria-label]="(i18n.lang() === 'en' ? 'Switch to Amharic' : 'Switch to English') | t"
            >
              {{ i18n.lang() === 'en' ? 'አማርኛ' : ('English' | t) }}
            </button>
            <div class="notify-wrap">
              <button
                class="icon-btn"
                type="button"
                (click)="toggleNotifications()"
                [attr.aria-label]="'Notifications' | t"
                [attr.aria-expanded]="notifyOpen()"
              >
                <app-icon name="bell" />
                @if (notifications.unread()) {
                  <span class="bell-badge pulse">{{ notifications.unread() }}</span>
                }
              </button>

              @if (notifyOpen()) {
                <div class="notify-menu">
                  <div class="notify-menu-head">
                    <strong>{{ 'Notifications' | t }}</strong>
                    <div class="notify-tools">
                      <button type="button" (click)="notifications.toggleSound()">
                        {{ notifications.soundEnabled() ? ('Sound on' | t) : ('Sound off' | t) }}
                      </button>
                      @if (notifications.recent().length) {
                        <button type="button" (click)="notifications.clear()">{{ 'Clear' | t }}</button>
                      }
                    </div>
                  </div>
                  <div class="notify-list">
                    @for (item of notifications.recent(); track item.id) {
                      @if (item.link; as link) {
                        <a
                          class="notify-item"
                          [class.unread]="!item.read"
                          [routerLink]="link.path"
                          (click)="notifyOpen.set(false)"
                        >
                          <span [class]="'notify-icon tone-' + item.tone"><app-icon [name]="iconFor(item.tone)" /></span>
                          <span class="notify-copy">
                            <strong>{{ item.title }}</strong>
                            <span>{{ item.message }}</span>
                            <span class="notify-time">{{ timeOf(item.at) }}</span>
                          </span>
                        </a>
                      } @else {
                        <div class="notify-item" [class.unread]="!item.read">
                          <span [class]="'notify-icon tone-' + item.tone"><app-icon [name]="iconFor(item.tone)" /></span>
                          <span class="notify-copy">
                            <strong>{{ item.title }}</strong>
                            <span>{{ item.message }}</span>
                            <span class="notify-time">{{ timeOf(item.at) }}</span>
                          </span>
                        </div>
                      }
                    } @empty {
                      <div class="notify-empty">
                        <app-icon name="bell" />
                        <strong>{{ 'No notifications yet' | t }}</strong>
                        <span>{{ 'Order updates and reminders will appear here.' | t }}</span>
                      </div>
                    }
                  </div>
                </div>
              }
            </div>
            <button class="user-chip" type="button" (click)="userMenu.set(!userMenu())">
              <span class="avatar">{{ initials(user()?.name ?? '') }}</span>
              <span class="user-meta">
                <strong>{{ user()?.name }}</strong>
              </span>
              <app-icon name="chevron-down" />
            </button>

            @if (userMenu()) {
              <div class="user-menu">
                <div class="menu-top">
                  <strong>{{ user()?.name }}</strong>
                  <span>&#64;{{ user()?.username }} · {{ roleLabel() }}</span>
                </div>
                <a routerLink="/profile" (click)="userMenu.set(false)">
                  <app-icon name="user" /> {{ 'My profile' | t }} </a>
                <a [routerLink]="home()" (click)="userMenu.set(false)">
                  <app-icon name="home" /> {{ 'My workspace' | t }} </a>
                <button type="button" (click)="logout()">
                  <app-icon name="logout" /> {{ 'Sign out' | t }} </button>
              </div>
            }
          </div>
        </header>

        @if (activeSection(); as section) {
          <nav class="section-tabs" [attr.aria-label]="section.label">
            @for (tab of section.tabs ?? []; track tab.path) {
              <a [routerLink]="tab.path" [class.active]="matches(tab.path)">
                {{ tab.label }}
                @if (tab.count) {
                  <span class="section-tab-count">{{ tab.count }}</span>
                }
              </a>
            }
          </nav>
        }

        <main class="page-wrap">
          <router-outlet />
        </main>
      </div>
    </div>
  `,
})
export class Shell implements OnDestroy {
  private readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly store = inject(Store);
  protected readonly i18n = inject(I18nService);
  protected readonly notifications = inject(NotificationService);
  protected readonly resets = inject(PasswordResetService);

  protected readonly user = this.auth.user;
  protected readonly settings = this.store.settings;
  protected readonly mobileOpen = signal(false);
  protected readonly userMenu = signal(false);
  protected readonly notifyOpen = signal(false);
  protected readonly branchMenu = signal(false);
  protected readonly branches = signal<BranchOption[]>([]);
  protected readonly switching = signal(false);
  protected readonly initials = initials;

  protected readonly brandLogo = computed(() => assetUrl(this.settings().logoUrl) ?? null);
  protected readonly activeBranchId = computed(
    () => this.auth.branchId() ?? this.settings().branchId ?? null,
  );
  protected readonly canSwitchBranch = computed(() => {
    const role = this.user()?.role;
    return role === Role.Owner || role === Role.Manager;
  });
  protected readonly isPlatform = computed(() => this.user()?.role === Role.SuperAdmin);
  protected readonly inventoryActive = computed(() => this.settings().inventoryAllowed);
  /** Number of items at or below their minimum level across the stores this person can see. */
  protected readonly lowStockCount = computed(() =>
    this.inventoryActive() && this.store.can(InventoryPermissions.view) ? this.store.inventoryLowStock().length : 0,
  );
  /** Online ordering and booking are a SuperAdmin-controlled module, hidden like inventory while off. */
  protected readonly onlineServicesActive = computed(() => this.settings().onlineServicesAllowed);
  protected readonly canOpenSettings = computed(
    () =>
      this.store.can('settings.view') ||
      this.store.can('settings.manage') ||
      this.store.can('settings.payments.manage') ||
      this.store.can('settings.inventory.manage'),
  );

  protected readonly today = computed(() =>
    new Date().toLocaleDateString(this.i18n.lang() === 'am' ? 'am-ET' : 'en-US', {
      weekday: 'short',
      day: 'numeric',
      month: 'short',
      year: 'numeric',
    }),
  );

  constructor() {
    this.i18n.bindUser(this.user()?.id ?? null);
    // Once signed in, the tab title and favicon follow the tenant restaurant.
    effect(() => {
      if (this.isPlatform()) {
        applyTenantBranding('Platform console', null);
      } else {
        applyTenantBranding(this.settings().restaurant || null, this.brandLogo());
      }
    });
    void this.bootstrap();
  }

  ngOnDestroy(): void {
    this.notifications.stop();
    resetTenantBranding();
  }

  private async bootstrap(): Promise<void> {
    // Platform operators are not bound to a tenant, so there is nothing to refresh.
    if (this.isPlatform()) return;

    await this.auth.reloadProfile();
    await this.store.refreshAll();
    if (this.auth.isAuthed()) {
      this.notifications.start();
      if (this.auth.can('users.update')) void this.resets.load();
    }
  }

  private permissionSyncBusy = false;

  /** Picks up role permission changes made by an owner or manager without a manual reload. */
  @HostListener('window:focus')
  protected async onWindowFocus(): Promise<void> {
    if (this.permissionSyncBusy || this.isPlatform() || !this.auth.isAuthed()) return;
    this.permissionSyncBusy = true;
    try {
      const before = [...this.auth.permissions()].sort().join('|');
      await this.auth.reloadProfile();
      const after = [...this.auth.permissions()].sort().join('|');
      if (before === after) return;
      this.store.reset();
      await this.store.refreshAll();
      const url = this.router.url.split(/[?#]/)[0];
      if (url !== '/' && url !== '/profile') await this.router.navigateByUrl(this.auth.home());
    } finally {
      this.permissionSyncBusy = false;
    }
  }

  protected readonly roleLabel = computed(() => {
    const role = this.user()?.role;
    return role ? this.i18n.t(ROLE_LABEL[role]) : '';
  });

  protected readonly firstName = computed(() => (this.user()?.name ?? '').trim().split(/\s+/)[0] ?? '');

  protected readonly greeting = computed(() => {
    const hour = new Date().getHours();
    return this.i18n.t(hour < 12 ? 'Good morning' : hour < 17 ? 'Good afternoon' : 'Good evening');
  });

  protected readonly promo = computed<SidebarPromo | null>(() => {
    const role = this.user()?.role;
    if (!role) return null;
    if (role === Role.SuperAdmin) {
      return {
        icon: 'home',
        title: 'Restaurant network',
        text: 'Review tenants and their payment connections.',
        cta: 'View restaurants',
        path: '/platform/restaurants',
      };
    }
    if (role === Role.Waiter) {
      return {
        icon: 'plus',
        title: 'Start an order',
        text: 'Pick a table, add dishes and send them to the line.',
        cta: 'New order',
        path: '/waiter/new',
      };
    }
    if (role === Role.Kitchen) {
      return {
        icon: 'utensils',
        title: 'Kitchen board',
        text: 'See what is cooking and move tickets to the pass.',
        cta: 'Open board',
        path: '/kitchen',
      };
    }
    if (role === Role.Bartender) {
      return {
        icon: 'glass',
        title: 'Bar board',
        text: 'Keep drinks moving and mark tickets ready.',
        cta: 'Open bar',
        path: '/bar',
      };
    }
    if (role === Role.Cashier) {
      return {
        icon: 'bill',
        title: 'Open bills',
        text: 'Collect payment and close tables quickly.',
        cta: 'View bills',
        path: '/cashier/bills',
      };
    }
    return {
      icon: 'utensils',
      title: 'Shape the menu',
      text: 'Add dishes, set prices and tune availability.',
      cta: 'Open menu',
      path: '/manager/menu',
    };
  });

  protected home(): string {
    const role = this.user()?.role;
    return role ? ROLE_HOME[role] : '/login';
  }

  protected readonly navGroups = computed<NavGroup[]>(() => {
    const t = (key: string) => this.i18n.t(key);
    const role: Role | undefined = this.user()?.role;
    if (!role) return [];
    const issues = this.store.openIssues().length;
    const queue = this.store.kitchenQueue().length;
    const bills = this.store.openBills().length;

    if (role === Role.Waiter) {
      const waiterItems: NavItem[] = [];
      if (this.store.can('orders.create')) waiterItems.push({ label: t('New Order'), path: '/waiter/new', icon: 'plus' });
      if (this.store.can('orders.view')) {
        waiterItems.push({ label: t('My Orders'), path: '/waiter/orders', icon: 'receipt' });
        if (this.onlineServicesActive()) waiterItems.push({ label: t('QR Orders'), path: '/qr-orders', icon: 'qr' });
        waiterItems.push({ label: t('Kitchen & Bar Issues'), path: '/waiter/issues', icon: 'alert', count: issues });
        waiterItems.push({ label: t('My Performance'), path: '/waiter/reports', icon: 'chart' });
      }
      const items = this.withGranted(waiterItems);
      return items.length ? [{ label: t('Workspace'), items }] : [];
    }

    if (role === Role.Kitchen) {
      const kitchenItems: NavItem[] = [];
      if (this.store.can('kitchen.view')) {
        kitchenItems.push(
          { label: t('Kitchen Board'), path: '/kitchen', icon: 'table', count: queue },
          { label: t('Kitchen Performance'), path: '/kitchen/reports', icon: 'chart' },
        );
      }
      const items = this.withGranted(kitchenItems);
      return items.length ? [{ label: t('Workspace'), items }] : [];
    }

    if (role === Role.Bartender) {
      const barItems: NavItem[] = [];
      if (this.store.can('bar.view')) {
        barItems.push(
          { label: t('Bar Board'), path: '/bar', icon: 'glass', count: this.store.barQueue().length },
          { label: t('Bar Performance'), path: '/bar/reports', icon: 'chart' },
        );
      }
      const items = this.withGranted(barItems);
      return items.length ? [{ label: t('Workspace'), items }] : [];
    }

    if (role === Role.Cashier) {
      const cashierItems: NavItem[] = [];
      if (this.store.can('payments.view')) {
        cashierItems.push(
          { label: t('Open Bills'), path: '/cashier/bills', icon: 'bill', count: bills },
          { label: t('Payments'), path: '/cashier/payments', icon: 'card' },
        );
      }
      if (this.store.can('reports.view')) cashierItems.push({ label: t('Reports'), path: '/cashier/reports', icon: 'chart' });
      if (this.onlineServicesActive() && this.store.can('tables.view')) {
        cashierItems.push({ label: t('Bookings'), path: '/bookings', icon: 'clock' });
      }
      const items = this.withGranted(cashierItems);
      return items.length ? [{ label: t('Workspace'), items }] : [];
    }

    if (role === Role.Storekeeper) {
      const storeItems = this.withGranted([]);
      return storeItems.length ? [{ label: t('Workspace'), items: storeItems }] : [];
    }

    if (role === Role.SuperAdmin) {
      return [
        {
          label: t('Platform'),
          items: [
            { label: t('Restaurants'), path: '/platform/restaurants', icon: 'home' },
            { label: t('Payments'), path: '/platform/payments', icon: 'card' },
          ],
        },
      ];
    }

    if (role === Role.Owner) {
      return [
        {
          label: t('Workspace'),
          items: this.ownerSections().map((section) => ({
            label: section.label,
            path: section.path,
            icon: section.icon,
            count: section.tabs?.reduce((sum, tab) => sum + (tab.count ?? 0), 0) || undefined,
          })),
        },
      ];
    }

    const items: NavItem[] = [{ label: t('Overview'), path: '/manager', icon: 'home' }];
    if (this.store.can('payments.view')) items.push({ label: t('Payments'), path: '/cashier/payments', icon: 'card' });
    if (this.store.can('reports.view')) items.push({ label: t('Reports'), path: '/manager/reports', icon: 'chart' });
    if (this.store.can('users.view')) items.push({ label: t('Staff'), path: '/manager/staff', icon: 'users' });
    if (this.store.can('users.update'))
      items.push({ label: t('Password resets'), path: '/manager/password-resets', icon: 'lock', count: this.resets.pendingCount() });
    if (this.store.can('shifts.view')) items.push({ label: t('Shifts'), path: '/manager/shifts', icon: 'clock' });
    if (this.store.can('orders.view'))
      items.push({ label: t('Kitchen & Bar Issues'), path: '/manager/issues', icon: 'alert', count: issues });
    if (this.store.can('audit.view')) items.push({ label: t('Audit Log'), path: '/manager/audit', icon: 'clock' });
    if (this.store.can('menu.view') && (this.store.can('menu.categories.manage') || this.store.can('menu.items.manage')))
      items.push({ label: t('Menu'), path: '/manager/menu', icon: 'utensils' });
    if (this.onlineServicesActive()) {
      if (this.store.can('orders.view')) items.push({ label: t('QR Orders'), path: '/qr-orders', icon: 'qr' });
      if (this.store.can('tables.view')) items.push({ label: t('Bookings'), path: '/bookings', icon: 'clock' });
    }
    return [{ label: t('Workspace'), items: this.withGranted(items) }];
  });

  /** Adds the workspaces a person was granted beyond their role's usual ones. */
  private withGranted(items: NavItem[]): NavItem[] {
    const t = (key: string) => this.i18n.t(key);
    const result = [...items];
    const add = (item: NavItem, covered?: (path: string) => boolean) => {
      if (covered && result.some((existing) => covered(existing.path))) return;
      if (!result.some((existing) => existing.path === item.path)) result.push(item);
    };
    const inventory = this.inventorySection();
    if (inventory) add({ label: inventory.label, path: inventory.path, icon: inventory.icon, count: this.lowStockCount() || undefined }, (path) => path.startsWith('/inventory/'));
    const finance = this.financeSection();
    if (finance) add({ label: finance.label, path: finance.path, icon: finance.icon }, (path) => path.startsWith('/finance/'));
    if (this.store.can('users.view') || this.store.can('roles.manage'))
      add({ label: t('Users & Roles'), path: '/admin/users', icon: 'shield' });
    if (this.store.can('reports.view')) {
      add(
        { label: t('Reports'), path: '/manager/reports', icon: 'chart' },
        (path) => path === '/manager/reports' || path === '/cashier/reports',
      );
    }
    if (this.store.can('shifts.view')) add({ label: t('Shifts'), path: '/manager/shifts', icon: 'clock' });
    if (this.store.can('audit.view')) add({ label: t('Audit Log'), path: '/manager/audit', icon: 'clock' });
    if (this.store.can('orders.view') && this.store.can('issues.resolve')) {
      add(
        { label: t('Kitchen & Bar Issues'), path: '/manager/issues', icon: 'alert', count: this.store.openIssues().length },
        (path) => path === '/manager/issues' || path === '/waiter/issues',
      );
    }
    if (this.store.can('menu.view') && (this.store.can('menu.categories.manage') || this.store.can('menu.items.manage'))) {
      add(
        { label: t('Menu'), path: '/manager/menu', icon: 'utensils' },
        (path) => path === '/manager/menu',
      );
    }
    if (this.onlineServicesActive() && this.store.can('tables.view') && this.store.can('tables.manage')) {
      add({ label: t('Bookings'), path: '/bookings', icon: 'clock' }, (path) => path === '/bookings');
    }
    if (this.canOpenSettings()) add({ label: t('Settings'), path: '/admin/settings', icon: 'settings' });
    return result;
  }

  protected readonly ownerSections = computed<NavSection[]>(() => {
    const t = (key: string) => this.i18n.t(key);
    const issues = this.store.openIssues().length;
    const resets = this.resets.pendingCount();
    const sections: NavSection[] = [
      { label: t('Overview'), path: '/manager', icon: 'home' },
      {
        label: t('Operations'),
        path: '/manager/menu',
        icon: 'utensils',
        tabs: [
          { label: t('Menu'), path: '/manager/menu', icon: 'utensils' },
          ...(this.onlineServicesActive()
            ? [
                { label: t('QR Orders'), path: '/qr-orders', icon: 'qr' as IconName },
                { label: t('Bookings'), path: '/bookings', icon: 'clock' as IconName },
              ]
            : []),
          { label: t('Kitchen & Bar Issues'), path: '/manager/issues', icon: 'alert', count: issues },
          { label: t('Payments'), path: '/cashier/payments', icon: 'card' },
        ],
      },
      {
        label: t('Team'),
        path: '/manager/staff',
        icon: 'users',
        tabs: [
          { label: t('Staff'), path: '/manager/staff', icon: 'users' },
          { label: t('Users & Roles'), path: '/admin/users', icon: 'shield' },
          { label: t('Shifts'), path: '/manager/shifts', icon: 'clock' },
        ],
      },
      { label: t('Reports'), path: '/manager/reports', icon: 'chart' },
    ];

    if (this.inventoryActive() && this.store.can(InventoryPermissions.view)) {
      sections.push({
        label: t('Inventory'),
        path: '/inventory/items',
        icon: 'bag',
        tabs: [
          { label: t('Items'), path: '/inventory/items', icon: 'bag' },
          { label: t('Stock'), path: '/inventory/stock', icon: 'home', count: this.lowStockCount() || undefined },
          { label: t('Purchases'), path: '/inventory/purchases', icon: 'receipt' },
          { label: t('Transfers'), path: '/inventory/transfers', icon: 'transfer' },
          { label: t('Recipes'), path: '/inventory/recipes', icon: 'bill' },
          { label: t('Stores'), path: '/inventory/stores', icon: 'settings' },
        ],
      });
    }

    const finance = this.financeSection();
    if (finance) sections.push(finance);

    sections.push({
      label: t('Settings'),
      path: '/admin/settings',
      icon: 'settings',
      tabs: [
        { label: t('General'), path: '/admin/settings', icon: 'settings' },
        { label: t('Password resets'), path: '/manager/password-resets', icon: 'lock', count: resets },
        { label: t('Audit Log'), path: '/manager/audit', icon: 'clock' },
      ],
    });

    return sections;
  });

  protected readonly inventorySection = computed<NavSection | undefined>(() => {
    if (!this.inventoryActive() || !this.store.can(InventoryPermissions.view)) return undefined;
    const t = (key: string) => this.i18n.t(key);
    return {
      label: t('Inventory'),
      path: '/inventory/items',
      icon: 'bag',
      tabs: [
        { label: t('Items'), path: '/inventory/items', icon: 'bag' },
        { label: t('Stock'), path: '/inventory/stock', icon: 'home', count: this.lowStockCount() || undefined },
        { label: t('Purchases'), path: '/inventory/purchases', icon: 'receipt' },
        { label: t('Transfers'), path: '/inventory/transfers', icon: 'transfer' },
        { label: t('Recipes'), path: '/inventory/recipes', icon: 'bill' },
        { label: t('Stores'), path: '/inventory/stores', icon: 'settings' },
      ],
    };
  });

  /** Finance is switched on by the SuperAdmin; its tabs depend on each person's permissions. */
  protected readonly financeSection = computed<NavSection | undefined>(() => {
    if (!this.settings().financeAllowed) return undefined;
    const tabs = financeTabs((permission) => this.store.can(permission));
    if (!tabs.length) return undefined;
    return {
      label: this.i18n.t('Finance'),
      path: tabs[0].path,
      icon: 'wallet',
      tabs: tabs.map((tab) => ({ ...tab, label: this.i18n.t(tab.label) })),
    };
  });

  private readonly currentUrl = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map(() => this.router.url),
    ),
    { initialValue: this.router.url },
  );

  protected readonly activeSection = computed<NavSection | undefined>(() => {
    const role = this.user()?.role;
    const inventory = this.inventorySection();
    if (inventory && this.currentUrl().startsWith('/inventory')) return inventory;
    const finance = this.financeSection();
    if (finance && this.currentUrl().startsWith('/finance')) return finance;
    if (role !== Role.Owner) return undefined;
    return this.ownerSections().find((section) => section.tabs?.some((tab) => this.matches(tab.path)));
  });

  protected matches(path: string): boolean {
    const url = this.currentUrl().split(/[?#]/)[0];
    if (path === '/manager') return url === '/manager';
    return url === path || url.startsWith(path + '/');
  }

  protected isSectionActive(item: NavItem): boolean {
    const role = this.user()?.role;
    if (item.path.startsWith('/finance/')) return this.currentUrl().startsWith('/finance');
    if (item.path.startsWith('/inventory/')) return this.currentUrl().startsWith('/inventory');
    if (role !== Role.Owner) return this.matches(item.path);
    const section = this.ownerSections().find((entry) => (entry.tabs?.[0]?.path ?? entry.path) === item.path);
    if (!section) return this.matches(item.path);
    return this.matches(section.path) || (section.tabs ?? []).some((tab) => this.matches(tab.path));
  }

  protected shiftBadge(shift: MyShift): string {
    if (shift.unrestricted) return this.i18n.t('Any time');

    const now = Date.now();
    const upcoming = shift.shifts
      .filter((window) => new Date(window.endsAt).getTime() >= now)
      .sort((a, b) => new Date(a.startsAt).getTime() - new Date(b.startsAt).getTime());

    const active = upcoming.find((window) => new Date(window.startsAt).getTime() <= now);
    if (active) return `${active.name} · ${this.i18n.t('now')}`;
    if (upcoming[0]) return `${upcoming[0].name} · ${this.clockTime(upcoming[0].startsAt)}`;
    return shift.shiftRequired ? this.i18n.t('Off shift') : '—';
  }

  protected toggleNotifications(): void {
    const open = !this.notifyOpen();
    this.notifyOpen.set(open);
    if (open) this.notifications.markAllRead();
  }

  protected toggleBranchMenu(): void {
    const open = !this.branchMenu();
    this.branchMenu.set(open);
    if (open) void this.loadBranches();
  }

  protected async chooseBranch(branch: BranchOption): Promise<void> {
    this.branchMenu.set(false);
    if (this.switching() || branch.id === this.activeBranchId()) return;

    this.switching.set(true);
    try {
      const error = await this.auth.switchBranch(branch.id);
      if (error) {
        this.toast.notify({ message: error, tone: 'error' });
        return;
      }
      this.store.reset();
      await this.store.refreshAll();
      this.toast.notify({ message: `Now working in ${branch.name}.`, tone: 'success' });
    } finally {
      this.switching.set(false);
    }
  }

  private async loadBranches(): Promise<void> {
    try {
      this.branches.set(await this.api.get<BranchOption[]>('/branches'));
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    }
  }

  protected timeOf(at: number): string {
    return new Date(at).toLocaleTimeString(locale(), { hour: 'numeric', minute: '2-digit' });
  }

  protected iconFor(tone: ToastTone): IconName {
    switch (tone) {
      case 'success':
        return 'check-circle';
      case 'error':
        return 'alert-circle';
      case 'warning':
      case 'alert':
        return 'alert';
      default:
        return 'bell';
    }
  }

  protected async logout(): Promise<void> {
    this.notifications.stop();
    await this.auth.logout();
    this.store.reset();
    await this.router.navigate(['/login']);
  }

  private clockTime(iso: string): string {
    return new Date(iso).toLocaleTimeString(this.i18n.lang() === 'am' ? 'am-ET' : 'en-US', {
      hour: 'numeric',
      minute: '2-digit',
    });
  }

  @HostListener('document:click', ['$event'])
  protected onDocumentClick(event: MouseEvent): void {
    const target = event.target as HTMLElement | null;
    if (!target) return;
    if (!target.closest('.user-chip') && !target.closest('.user-menu')) {
      this.userMenu.set(false);
    }
    if (!target.closest('.notify-wrap')) {
      this.notifyOpen.set(false);
    }
    if (!target.closest('.branch-wrap')) {
      this.branchMenu.set(false);
    }
  }
}
