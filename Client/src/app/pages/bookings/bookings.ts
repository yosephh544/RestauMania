import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../core/api.service';
import { locale, TranslatePipe } from '../../core/i18n';
import { TableBooking, TableBookingStatus } from '../../core/qr-menu';
import { Store } from '../../core/store';
import { ToastService } from '../../core/toast.service';
import { Icon } from '../../shared/icon';

const POLL_MS = 30_000;

const STATUS_PILL: Partial<Record<TableBookingStatus, string>> = {
  [TableBookingStatus.Pending]: 'pill-amber',
  [TableBookingStatus.Confirmed]: 'pill-green',
};

type Action = { id: string; kind: 'confirm' | 'decline' | 'cancel' } | null;

/**
 * Table bookings customers requested from the public menu. Reachable from the
 * navigation only while the SuperAdmin keeps online services enabled; the API
 * refuses every call otherwise.
 */
@Component({
  selector: 'app-bookings',
  imports: [FormsModule, Icon, NgTemplateOutlet, TranslatePipe],
  template: `
    <div class="page">
      <div class="page-head">
        <div>
          <div class="eyebrow">{{ 'Online services' | t }}</div>
          <h1 class="page-title">{{ 'Table bookings' | t }}</h1>
          <p class="page-sub">{{ 'Booking requests customers sent from the menu link. Confirm to hold a table for them.' | t }}</p>
        </div>
        <div class="head-actions">
          <button class="btn btn-secondary" type="button" [disabled]="loading()" (click)="load()">{{ 'Refresh' | t }}</button>
        </div>
      </div>

      @if (!enabled()) {
        <div class="card card-pad">
          <div class="empty">
            <app-icon name="clock" />
            <strong>{{ 'Online booking is not enabled' | t }}</strong>
            <p>{{ 'The platform administrator has not enabled online ordering and booking for this restaurant.' | t }}</p>
          </div>
        </div>
      } @else if (!bookings().length) {
        <div class="card card-pad">
          <div class="empty">
            <app-icon name="clock" />
            <strong>{{ 'No bookings yet' | t }}</strong>
            <p>{{ 'New booking requests appear here automatically.' | t }}</p>
          </div>
        </div>
      } @else {
        @if (pending().length) {
          <h2 class="section-title">{{ 'Waiting for confirmation' | t }} ({{ pending().length }})</h2>
          <div class="grid grid-2" style="margin-bottom: 18px">
            @for (booking of pending(); track booking.id) {
              <ng-container *ngTemplateOutlet="card; context: { $implicit: booking }" />
            }
          </div>
        }
        <h2 class="section-title">{{ 'Upcoming' | t }}</h2>
        @if (!upcoming().length) {
          <p class="hint">{{ 'No confirmed bookings from today on.' | t }}</p>
        }
        <div class="grid grid-2">
          @for (booking of upcoming(); track booking.id) {
            <ng-container *ngTemplateOutlet="card; context: { $implicit: booking }" />
          }
        </div>
      }
    </div>

    <ng-template #card let-booking>
      <article class="card">
        <div class="card-head">
          <div>
            <div class="card-title">{{ when(booking.reservedFor) }} · {{ booking.partySize }} {{ 'guests' | t }}</div>
            <div class="card-sub">{{ booking.code }} · {{ booking.customerName }} · <a [href]="'tel:' + booking.customerPhone">{{ booking.customerPhone }}</a></div>
          </div>
          <span [class]="'pill no-dot ' + pill(booking.status)">{{ booking.status | t }}</span>
        </div>
        <div class="card-pad" style="display: grid; gap: 8px">
          @if (booking.notes) {
            <p class="hint" style="margin: 0"><strong>{{ 'Notes' | t }}:</strong> {{ booking.notes }}</p>
          }
          @if (booking.tableNumber) {
            <span>{{ 'Table' | t }} {{ booking.tableNumber }}</span>
          }
          @if (booking.staffNote) {
            <span class="hint">{{ booking.staffNote }}</span>
          }

          @if (action()?.id === booking.id) {
            @if (action()?.kind === 'confirm') {
              <input class="input" maxlength="20" [(ngModel)]="table" [placeholder]="'Table number (optional)' | t" />
              <input class="input" maxlength="250" [(ngModel)]="note" [placeholder]="'Note to the customer (optional)' | t" />
            } @else {
              <input class="input" maxlength="250" [(ngModel)]="note" [placeholder]="'Reason shown to the customer (optional)' | t" />
            }
            <div class="head-actions">
              <button class="btn btn-secondary" type="button" (click)="action.set(null)">{{ 'Back' | t }}</button>
              <button
                [class]="'btn ' + (action()?.kind === 'confirm' ? 'btn-primary' : 'btn-danger')"
                type="button"
                [disabled]="busy()"
                (click)="submit(booking)"
              >
                {{ (action()?.kind === 'confirm' ? 'Confirm booking' : action()?.kind === 'decline' ? 'Decline booking' : 'Cancel booking') | t }}
              </button>
            </div>
          } @else if (booking.status === TableBookingStatus.Pending) {
            <div class="head-actions">
              <button class="btn btn-secondary" type="button" (click)="open(booking, 'decline')"><app-icon name="x" /> {{ 'Decline' | t }}</button>
              <button class="btn btn-primary" type="button" (click)="open(booking, 'confirm')"><app-icon name="check" /> {{ 'Confirm' | t }}</button>
            </div>
          } @else if (booking.status === TableBookingStatus.Confirmed) {
            <div class="head-actions">
              <button class="btn btn-secondary" type="button" (click)="open(booking, 'cancel')">{{ 'Cancel booking' | t }}</button>
            </div>
          }
        </div>
      </article>
    </ng-template>
  `,
  styles: [
    `
      .section-title {
        font-size: 15px;
        margin: 6px 0 10px;
      }
    `,
  ],
})
export class BookingsPage implements OnInit, OnDestroy {
  private readonly api = inject(ApiService);
  private readonly store = inject(Store);
  private readonly toast = inject(ToastService);

  protected readonly TableBookingStatus = TableBookingStatus;
  protected readonly enabled = computed(() => this.store.settings().onlineServicesAllowed);
  protected readonly bookings = signal<TableBooking[]>([]);
  protected readonly pending = computed(() => this.bookings().filter((b) => b.status === TableBookingStatus.Pending));
  protected readonly upcoming = computed(() => this.bookings().filter((b) => b.status !== TableBookingStatus.Pending));
  protected readonly loading = signal(false);
  protected readonly busy = signal(false);
  protected readonly action = signal<Action>(null);
  protected table = '';
  protected note = '';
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
      this.bookings.set([]);
      return;
    }
    this.loading.set(true);
    try {
      const startOfToday = new Date();
      startOfToday.setHours(0, 0, 0, 0);
      this.bookings.set(await this.api.get<TableBooking[]>('/bookings', { from: startOfToday.toISOString() }));
    } catch {
      this.bookings.set([]);
    } finally {
      this.loading.set(false);
    }
  }

  protected when(iso: string): string {
    return new Date(iso).toLocaleString(locale(), {
      weekday: 'short',
      day: 'numeric',
      month: 'short',
      hour: '2-digit',
      minute: '2-digit',
    });
  }

  protected pill(status: TableBookingStatus): string {
    return STATUS_PILL[status] ?? 'pill-grey';
  }

  protected open(booking: TableBooking, kind: 'confirm' | 'decline' | 'cancel'): void {
    this.table = booking.tableNumber ?? '';
    this.note = '';
    this.action.set({ id: booking.id, kind });
  }

  protected async submit(booking: TableBooking): Promise<void> {
    const action = this.action();
    if (!action) return;
    this.busy.set(true);
    try {
      const body =
        action.kind === 'confirm'
          ? { tableNumber: this.table.trim() || null, note: this.note.trim() || null }
          : { reason: this.note.trim() || null };
      await this.api.post(`/bookings/${booking.id}/${action.kind}`, body);
      this.toast.notify({
        message:
          action.kind === 'confirm' ? 'Booking confirmed.' : action.kind === 'decline' ? 'Booking declined.' : 'Booking cancelled.',
        tone: 'success',
      });
      this.action.set(null);
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
      await this.load();
    }
  }
}
