import { Component, computed, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { assetUrl } from '../../core/api.config';
import { ApiService } from '../../core/api.service';
import { TranslatePipe } from '../../core/i18n';
import { money } from '../../core/models';
import { CustomerOrder, QrMenu, QrMenuItem } from '../../core/qr-menu';
import { Icon } from '../../shared/icon';

interface CartLine {
  item: QrMenuItem;
  quantity: number;
}

const POLL_MS = 10_000;

/**
 * Customer-facing menu reached from a restaurant's menu link or QR code. The API
 * answers 404 unless the SuperAdmin enabled the QR menu for the restaurant, in
 * which case this page shows "menu not available" and offers no ordering.
 */
@Component({
  selector: 'app-public-menu',
  imports: [FormsModule, Icon, TranslatePipe],
  template: `
    <div class="pm">
      @if (loading()) {
        <div class="pm-state"><p>{{ 'Loading menu…' | t }}</p></div>
      } @else if (!menu()) {
        <div class="pm-state">
          <app-icon name="utensils" />
          <h1>{{ 'Menu not available' | t }}</h1>
          <p>{{ 'This restaurant does not offer online ordering from this link. Please ask a staff member.' | t }}</p>
        </div>
      } @else {
        @let m = menu()!;
        <header class="pm-head" [style.background-image]="cover() ? 'url(' + cover() + ')' : null">
          <div class="pm-head-inner">
            @if (logo()) {
              <img class="pm-logo" [src]="logo()" alt="" />
            }
            <div>
              <h1>{{ m.restaurantName }}</h1>
              @if (m.description) {
                <p>{{ m.description }}</p>
              }
            </div>
          </div>
        </header>

        @if (placed(); as order) {
          <section class="card card-pad pm-placed">
            @switch (order.status) {
              @case ('PENDING') {
                <app-icon name="clock" />
                <h2>{{ 'Order sent' | t }}</h2>
                <p>{{ 'A staff member will confirm your order shortly.' | t }}</p>
              }
              @case ('ACCEPTED') {
                <app-icon name="check-circle" style="color: var(--green)" />
                <h2>{{ 'Order confirmed' | t }}</h2>
                <p>{{ 'Your order is being prepared.' | t }}</p>
              }
              @default {
                <app-icon name="alert-circle" style="color: var(--red)" />
                <h2>{{ 'Order declined' | t }}</h2>
                <p>{{ order.rejectionReason || ('Please ask a staff member for help.' | t) }}</p>
              }
            }
            <div class="pm-code">{{ order.code }}</div>
            <p class="hint">{{ 'Show this code to staff if they ask.' | t }}</p>
            <ul class="pm-summary">
              @for (line of order.items; track line.menuItemId) {
                <li><span>{{ line.quantity }} × {{ line.name }}</span><span>{{ money(line.unitPrice * line.quantity) }}</span></li>
              }
            </ul>
            <div class="between"><strong>{{ 'Estimated total' | t }}</strong><strong>{{ money(order.estimatedTotal) }}</strong></div>
            <button class="btn btn-secondary btn-block" type="button" style="margin-top: 14px" (click)="startOver()">
              {{ 'Order something else' | t }}
            </button>
          </section>
        } @else {
          <nav class="pm-cats">
            @for (category of m.categories; track category.id) {
              <a [href]="'#cat-' + category.id" (click)="scrollTo($event, category.id)">{{ category.name }}</a>
            }
          </nav>

          @for (category of m.categories; track category.id) {
            <section class="pm-section" [id]="'cat-' + category.id">
              <h2>{{ category.name }}</h2>
              @if (category.description) {
                <p class="hint">{{ category.description }}</p>
              }
              @for (item of category.items; track item.id) {
                <article class="pm-item" [class.off]="!item.isAvailable">
                  @if (item.imageUrl) {
                    <img [src]="asset(item.imageUrl)" alt="" loading="lazy" />
                  }
                  <div class="pm-item-body">
                    <strong>{{ item.name }}</strong>
                    @if (item.nameAm) {
                      <span class="hint">{{ item.nameAm }}</span>
                    }
                    @if (item.description) {
                      <p>{{ item.description }}</p>
                    }
                    <span class="pm-price">{{ money(item.unitPrice) }}</span>
                  </div>
                  <div class="pm-qty">
                    @if (!item.isAvailable) {
                      <span class="pill pill-grey no-dot">{{ 'Sold out' | t }}</span>
                    } @else if (quantityOf(item.id) === 0) {
                      <button class="btn btn-primary btn-sm" type="button" (click)="add(item)"><app-icon name="plus" /> {{ 'Add' | t }}</button>
                    } @else {
                      <button class="btn btn-secondary btn-sm" type="button" (click)="remove(item)" [attr.aria-label]="'Remove one' | t">−</button>
                      <span>{{ quantityOf(item.id) }}</span>
                      <button class="btn btn-secondary btn-sm" type="button" (click)="add(item)" [attr.aria-label]="'Add one' | t">+</button>
                    }
                  </div>
                </article>
              }
            </section>
          }

          @if (count() > 0) {
            <div class="pm-bar">
              <button class="btn btn-primary btn-block btn-lg" type="button" (click)="checkout.set(true)">
                {{ 'Review order' | t }} · {{ count() }} · {{ money(total()) }}
              </button>
            </div>
          }

          @if (checkout()) {
            <div class="pm-sheet-backdrop" (click)="checkout.set(false)"></div>
            <section class="pm-sheet card" role="dialog" aria-modal="true">
              <div class="card-head">
                <div class="card-title">{{ 'Your order' | t }}</div>
                <button class="btn btn-ghost btn-sm" type="button" (click)="checkout.set(false)" [attr.aria-label]="'Close' | t"><app-icon name="x" /></button>
              </div>
              <div class="card-pad pm-form">
                <ul class="pm-summary">
                  @for (line of cartLines(); track line.item.id) {
                    <li><span>{{ line.quantity }} × {{ line.item.name }}</span><span>{{ money(line.item.unitPrice * line.quantity) }}</span></li>
                  }
                </ul>

                @if (m.branches.length > 1) {
                  <div class="field">
                    <label class="label">{{ 'Branch' | t }}</label>
                    <select class="select" [(ngModel)]="branchId">
                      <option value="" disabled>{{ 'Choose a branch' | t }}</option>
                      @for (branch of m.branches; track branch.id) {
                        <option [value]="branch.id">{{ branch.name }}</option>
                      }
                    </select>
                  </div>
                }

                <div class="pm-toggle">
                  <button type="button" class="btn btn-sm" [class.btn-primary]="orderType === 'DINE_IN'" [class.btn-secondary]="orderType !== 'DINE_IN'" (click)="orderType = 'DINE_IN'">{{ 'Eat here' | t }}</button>
                  <button type="button" class="btn btn-sm" [class.btn-primary]="orderType === 'TAKEAWAY'" [class.btn-secondary]="orderType !== 'TAKEAWAY'" (click)="orderType = 'TAKEAWAY'">{{ 'Takeaway' | t }}</button>
                </div>

                @if (orderType === 'DINE_IN') {
                  <div class="field">
                    <label class="label">{{ 'Table number' | t }}</label>
                    <input class="input" maxlength="20" [(ngModel)]="tableNumber" [readonly]="tableFromLink" />
                  </div>
                }
                <div class="field">
                  <label class="label">{{ 'Your name (optional)' | t }}</label>
                  <input class="input" maxlength="80" [(ngModel)]="customerName" />
                </div>
                <div class="field">
                  <label class="label">{{ 'Phone (optional)' | t }}</label>
                  <input class="input" type="tel" maxlength="30" [(ngModel)]="customerPhone" />
                </div>
                <div class="field">
                  <label class="label">{{ 'Notes for the kitchen (optional)' | t }}</label>
                  <textarea class="input" rows="2" maxlength="500" [(ngModel)]="notes"></textarea>
                </div>

                @if (error()) {
                  <div class="pill pill-red">{{ error() }}</div>
                }

                <div class="between"><strong>{{ 'Estimated total' | t }}</strong><strong>{{ money(total()) }}</strong></div>
                <p class="hint">{{ 'Taxes and fees are added when staff confirm your order. You pay at the restaurant.' | t }}</p>
                <button class="btn btn-primary btn-block btn-lg" type="button" [disabled]="submitting()" (click)="submit()">
                  {{ submitting() ? ('Sending…' | t) : ('Send order' | t) }}
                </button>
              </div>
            </section>
          }
        }
      }
    </div>
  `,
  styles: [
    `
      .pm {
        max-width: 720px;
        margin: 0 auto;
        min-height: 100vh;
        padding-bottom: 96px;
      }
      .pm-state {
        display: grid;
        place-items: center;
        text-align: center;
        gap: 8px;
        padding: 80px 24px;
        color: var(--muted);
      }
      .pm-state h1 {
        color: var(--ink);
        font-size: 22px;
        margin: 0;
      }
      .pm-head {
        background: var(--sidebar) center / cover no-repeat;
        color: #fff;
      }
      .pm-head-inner {
        display: flex;
        gap: 14px;
        align-items: center;
        padding: 28px 18px;
        background: linear-gradient(180deg, rgba(0, 0, 0, 0.15), rgba(0, 0, 0, 0.55));
      }
      .pm-head h1 {
        margin: 0;
        font-size: 24px;
      }
      .pm-head p {
        margin: 4px 0 0;
        opacity: 0.9;
      }
      .pm-logo {
        width: 56px;
        height: 56px;
        border-radius: 14px;
        object-fit: cover;
        background: #fff;
      }
      .pm-cats {
        position: sticky;
        top: 0;
        z-index: 2;
        display: flex;
        gap: 8px;
        overflow-x: auto;
        padding: 10px 14px;
        background: var(--bg);
        border-bottom: 1px solid var(--line);
      }
      .pm-cats a {
        white-space: nowrap;
        padding: 6px 12px;
        border-radius: 999px;
        background: var(--card);
        border: 1px solid var(--line);
        color: var(--ink);
        text-decoration: none;
        font-size: 14px;
      }
      .pm-section {
        padding: 14px;
        scroll-margin-top: 56px;
      }
      .pm-section h2 {
        font-size: 18px;
        margin: 6px 0 10px;
      }
      .pm-item {
        display: grid;
        grid-template-columns: auto 1fr auto;
        gap: 12px;
        align-items: center;
        padding: 12px;
        margin-bottom: 10px;
        background: var(--card);
        border: 1px solid var(--line);
        border-radius: var(--radius-sm);
      }
      .pm-item img {
        width: 64px;
        height: 64px;
        border-radius: 10px;
        object-fit: cover;
      }
      .pm-item.off {
        opacity: 0.55;
      }
      .pm-item-body {
        display: grid;
        gap: 2px;
        grid-column: 2;
      }
      .pm-item-body p {
        margin: 2px 0;
        color: var(--muted);
        font-size: 13px;
      }
      .pm-price {
        font-weight: 600;
        color: var(--brand-dark);
      }
      .pm-qty {
        display: flex;
        align-items: center;
        gap: 8px;
      }
      .pm-bar {
        position: fixed;
        left: 0;
        right: 0;
        bottom: 0;
        padding: 12px 14px calc(12px + env(safe-area-inset-bottom));
        background: linear-gradient(180deg, transparent, var(--bg) 30%);
        max-width: 720px;
        margin: 0 auto;
      }
      .pm-sheet-backdrop {
        position: fixed;
        inset: 0;
        background: rgba(0, 0, 0, 0.4);
        z-index: 10;
      }
      .pm-sheet {
        position: fixed;
        left: 0;
        right: 0;
        bottom: 0;
        z-index: 11;
        max-width: 720px;
        margin: 0 auto;
        max-height: 90vh;
        overflow-y: auto;
        border-radius: var(--radius) var(--radius) 0 0;
      }
      .pm-form {
        display: grid;
        gap: 12px;
      }
      .pm-toggle {
        display: flex;
        gap: 8px;
      }
      .pm-summary {
        list-style: none;
        margin: 0;
        padding: 0;
        display: grid;
        gap: 6px;
      }
      .pm-summary li {
        display: flex;
        justify-content: space-between;
        gap: 12px;
      }
      .pm-placed {
        margin: 16px 14px;
        display: grid;
        gap: 8px;
        text-align: center;
      }
      .pm-placed h2 {
        margin: 0;
      }
      .pm-placed .pm-summary,
      .pm-placed .between {
        text-align: left;
      }
      .pm-code {
        font-size: 28px;
        font-weight: 700;
        letter-spacing: 2px;
      }
    `,
  ],
})
export class PublicMenuPage implements OnInit, OnDestroy {
  private readonly api = inject(ApiService);
  private readonly route = inject(ActivatedRoute);

  protected readonly money = money;
  protected readonly asset = assetUrl;
  protected readonly loading = signal(true);
  protected readonly menu = signal<QrMenu | null>(null);
  protected readonly cart = signal<Record<string, CartLine>>({});
  protected readonly checkout = signal(false);
  protected readonly submitting = signal(false);
  protected readonly error = signal('');
  protected readonly placed = signal<CustomerOrder | null>(null);

  protected readonly logo = computed(() => assetUrl(this.menu()?.logoUrl) ?? null);
  protected readonly cover = computed(() => assetUrl(this.menu()?.coverImageUrl) ?? null);
  protected readonly cartLines = computed(() => Object.values(this.cart()));
  protected readonly count = computed(() => this.cartLines().reduce((sum, line) => sum + line.quantity, 0));
  protected readonly total = computed(() =>
    this.cartLines().reduce((sum, line) => sum + line.item.unitPrice * line.quantity, 0),
  );

  protected slug = '';
  protected branchId = '';
  protected orderType: 'DINE_IN' | 'TAKEAWAY' = 'DINE_IN';
  protected tableNumber = '';
  protected tableFromLink = false;
  protected customerName = '';
  protected customerPhone = '';
  protected notes = '';
  private pollTimer: ReturnType<typeof setInterval> | null = null;

  async ngOnInit(): Promise<void> {
    this.slug = this.route.snapshot.paramMap.get('slug') ?? '';
    const query = this.route.snapshot.queryParamMap;
    const table = query.get('table')?.trim() ?? '';
    if (table) {
      this.tableNumber = table.slice(0, 20);
      this.tableFromLink = true;
    }

    try {
      const menu = await this.api.get<QrMenu>(`/public/menu/${encodeURIComponent(this.slug)}`);
      this.menu.set(menu);
      const branchCode = query.get('branch')?.trim().toLowerCase();
      const fromLink = branchCode ? menu.branches.find((b) => b.code.toLowerCase() === branchCode) : undefined;
      this.branchId = fromLink?.id ?? (menu.branches.length === 1 ? menu.branches[0].id : '');
      if (typeof document !== 'undefined') document.title = menu.restaurantName;
    } catch {
      this.menu.set(null);
    } finally {
      this.loading.set(false);
    }
  }

  ngOnDestroy(): void {
    this.stopPolling();
  }

  protected quantityOf(id: string): number {
    return this.cart()[id]?.quantity ?? 0;
  }

  protected add(item: QrMenuItem): void {
    this.cart.update((cart) => {
      const current = cart[item.id]?.quantity ?? 0;
      return { ...cart, [item.id]: { item, quantity: Math.min(50, current + 1) } };
    });
  }

  protected remove(item: QrMenuItem): void {
    this.cart.update((cart) => {
      const next = { ...cart };
      const current = next[item.id]?.quantity ?? 0;
      if (current <= 1) delete next[item.id];
      else next[item.id] = { item, quantity: current - 1 };
      return next;
    });
    if (this.count() === 0) this.checkout.set(false);
  }

  protected scrollTo(event: Event, id: string): void {
    event.preventDefault();
    document.getElementById(`cat-${id}`)?.scrollIntoView({ behavior: 'smooth' });
  }

  protected async submit(): Promise<void> {
    const menu = this.menu();
    if (!menu) return;
    this.error.set('');
    if (menu.branches.length > 1 && !this.branchId) {
      this.error.set('Choose the branch you are ordering from.');
      return;
    }
    if (this.orderType === 'DINE_IN' && !this.tableNumber.trim()) {
      this.error.set('Enter your table number so staff can find you.');
      return;
    }

    this.submitting.set(true);
    try {
      const order = await this.api.post<CustomerOrder>(`/public/menu/${encodeURIComponent(this.slug)}/orders`, {
        branchId: this.branchId || null,
        orderType: this.orderType,
        tableNumber: this.orderType === 'DINE_IN' ? this.tableNumber.trim() : null,
        customerName: this.customerName.trim() || null,
        customerPhone: this.customerPhone.trim() || null,
        notes: this.notes.trim() || null,
        items: this.cartLines().map((line) => ({ menuItemId: line.item.id, quantity: line.quantity })),
      });
      this.placed.set(order);
      this.checkout.set(false);
      this.cart.set({});
      this.startPolling(order.id);
    } catch (error) {
      this.error.set(this.api.message(error));
    } finally {
      this.submitting.set(false);
    }
  }

  protected startOver(): void {
    this.stopPolling();
    this.placed.set(null);
    this.notes = '';
  }

  private startPolling(id: string): void {
    this.stopPolling();
    this.pollTimer = setInterval(async () => {
      try {
        const order = await this.api.get<CustomerOrder>(
          `/public/menu/${encodeURIComponent(this.slug)}/orders/${id}`,
        );
        if (this.placed()?.id !== id) return;
        this.placed.set(order);
        if (order.status !== 'PENDING') this.stopPolling();
      } catch {
        // Keep the last known state; the customer can still ask staff.
      }
    }, POLL_MS);
  }

  private stopPolling(): void {
    if (this.pollTimer) clearInterval(this.pollTimer);
    this.pollTimer = null;
  }
}
