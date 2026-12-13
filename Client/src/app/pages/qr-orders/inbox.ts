import { Component, computed, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { TranslatePipe } from '../../core/i18n';
import { CustomerOrderStatus, minutesSince, money, OrderType, Role } from '../../core/models';
import { CustomerOrder } from '../../core/qr-menu';
import { Store } from '../../core/store';
import { ToastService } from '../../core/toast.service';
import { Icon } from '../../shared/icon';

const POLL_MS = 15_000;

const STATUS_PILL: Partial<Record<CustomerOrderStatus, string>> = {
  [CustomerOrderStatus.Pending]: 'pill-amber',
  [CustomerOrderStatus.Accepted]: 'pill-green',
};

/**
 * Staff inbox for orders customers sent from the QR menu. Accepting one turns it
 * into a regular order owned by the accepting staff member. Only reachable from
 * the navigation while the SuperAdmin keeps online services enabled; the API refuses
 * every call otherwise.
 */
@Component({
  selector: 'app-qr-orders',
  imports: [FormsModule, Icon, TranslatePipe],
  template: `
    <div class="page">
      <div class="page-head">
        <div>
          <div class="eyebrow">{{ 'QR menu' | t }}</div>
          <h1 class="page-title">{{ 'Customer QR orders' | t }}</h1>
          <p class="page-sub">{{ 'Orders customers sent by scanning the menu QR code. Accept to send them to the kitchen and bar.' | t }}</p>
        </div>
        <div class="head-actions">
          <button class="btn btn-secondary" type="button" (click)="showHandled.set(!showHandled()); load()">
            {{ showHandled() ? ('Hide handled' | t) : ('Show handled' | t) }}
          </button>
          <button class="btn btn-secondary" type="button" [disabled]="loading()" (click)="load()">{{ 'Refresh' | t }}</button>
        </div>
      </div>

      @if (!enabled()) {
        <div class="card card-pad">
          <div class="empty">
            <app-icon name="qr" />
            <strong>{{ 'Online ordering is not enabled' | t }}</strong>
            <p>{{ 'The platform administrator has not enabled online ordering and booking for this restaurant.' | t }}</p>
          </div>
        </div>
      } @else if (!orders().length) {
        <div class="card card-pad">
          <div class="empty">
            <app-icon name="qr" />
            <strong>{{ 'No customer orders waiting' | t }}</strong>
            <p>{{ 'New QR orders appear here automatically.' | t }}</p>
          </div>
        </div>
      } @else {
        <div class="grid grid-2">
          @for (order of orders(); track order.id) {
            <article class="card">
              <div class="card-head">
                <div>
                  <div class="card-title">
                    {{ order.orderType === OrderType.DineIn ? ('Table' | t) + ' ' + order.tableNumber : ('Takeaway' | t) }}
                  </div>
                  <div class="card-sub">
                    {{ order.code }} · {{ minutesSince(order.createdAt) }} {{ 'min ago' | t }}
                    @if (order.customerName) { · {{ order.customerName }} }
                    @if (order.customerPhone) { · {{ order.customerPhone }} }
                  </div>
                </div>
                <span [class]="'pill no-dot ' + pill(order.status)">{{ order.status | t }}</span>
              </div>
              <div class="card-pad" style="display: grid; gap: 8px">
                @for (line of order.items; track line.menuItemId) {
                  <div class="between">
                    <span>{{ line.quantity }} × {{ line.name }}</span>
                    <span>{{ money(line.unitPrice * line.quantity) }}</span>
                  </div>
                  @if (line.notes) {
                    <span class="hint">{{ line.notes }}</span>
                  }
                }
                @if (order.notes) {
                  <p class="hint" style="margin: 0"><strong>{{ 'Notes' | t }}:</strong> {{ order.notes }}</p>
                }
                <div class="between"><strong>{{ 'Estimated total' | t }}</strong><strong>{{ money(order.estimatedTotal) }}</strong></div>
                @if (order.status === CustomerOrderStatus.Pending) {
                  @if (rejecting() === order.id) {
                    <input class="input" maxlength="250" [(ngModel)]="reason" [placeholder]="'Reason shown to the customer (optional)' | t" />
                    <div class="head-actions">
                      <button class="btn btn-secondary" type="button" (click)="rejecting.set(null)">{{ 'Cancel' | t }}</button>
                      <button class="btn btn-danger" type="button" [disabled]="busy() === order.id" (click)="reject(order)">{{ 'Decline order' | t }}</button>
                    </div>
                  } @else {
                    <div class="head-actions">
                      <button class="btn btn-secondary" type="button" [disabled]="busy() === order.id" (click)="rejecting.set(order.id); reason = ''">
                        <app-icon name="x" /> {{ 'Decline' | t }}
                      </button>
                      <button class="btn btn-primary" type="button" [disabled]="busy() === order.id" (click)="accept(order)">
                        <app-icon name="check" /> {{ 'Accept' | t }}
                      </button>
                    </div>
                  }
                } @else if (order.rejectionReason) {
                  <span class="hint">{{ order.rejectionReason }}</span>
                }
              </div>
            </article>
          }
        </div>
      }
    </div>
  `,
})
export class QrOrdersPage implements OnInit, OnDestroy {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly store = inject(Store);
  private readonly toast = inject(ToastService);

  protected readonly money = money;
  protected readonly OrderType = OrderType;
  protected readonly CustomerOrderStatus = CustomerOrderStatus;
  protected readonly minutesSince = minutesSince;
  protected readonly enabled = computed(() => this.store.settings().onlineServicesAllowed);
  protected readonly orders = signal<CustomerOrder[]>([]);
  protected readonly loading = signal(false);
  protected readonly busy = signal<string | null>(null);
  protected readonly rejecting = signal<string | null>(null);
  protected readonly showHandled = signal(false);
  protected reason = '';
  private timer: ReturnType<typeof setInterval> | null = null;

  async ngOnInit(): Promise<void> {
    await this.load();
    this.timer = setInterval(() => void this.load(), POLL_MS);
  }

  ngOnDestroy(): void {
    if (this.timer) clearInterval(this.timer);
  }

  protected async load(): Promise<void> {
    if (!this.enabled()) {
      this.orders.set([]);
      return;
    }
    this.loading.set(true);
    try {
      this.orders.set(
        await this.api.get<CustomerOrder[]>('/qr-orders', { includeHandled: this.showHandled() }),
      );
    } catch {
      // A withdrawn module answers 409; the empty state explains it after the next settings refresh.
      this.orders.set([]);
    } finally {
      this.loading.set(false);
    }
  }

  protected pill(status: CustomerOrderStatus): string {
    return STATUS_PILL[status] ?? 'pill-grey';
  }

  protected async accept(order: CustomerOrder): Promise<void> {
    this.busy.set(order.id);
    try {
      const created = await this.api.post<{ id: string }>(`/qr-orders/${order.id}/accept`);
      this.toast.notify({ message: 'Order accepted and sent to the stations.', tone: 'success' });
      void this.store.loadOrders();
      if (this.auth.user()?.role === Role.Waiter) {
        await this.router.navigate(['/waiter/orders', created.id]);
        return;
      }
      await this.load();
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
      await this.load();
    } finally {
      this.busy.set(null);
    }
  }

  protected async reject(order: CustomerOrder): Promise<void> {
    this.busy.set(order.id);
    try {
      await this.api.post(`/qr-orders/${order.id}/reject`, { reason: this.reason.trim() || null });
      this.toast.notify({ message: 'Customer order declined.', tone: 'success' });
      this.rejecting.set(null);
      await this.load();
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(null);
    }
  }
}
