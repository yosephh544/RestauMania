import { Component, computed, inject, signal } from '@angular/core';
import { locale, TranslatePipe, translate } from '../../core/i18n';
import { RouterLink } from '@angular/router';
import {
  ageLabel,
  dayKey,
  Issue,
  issueLabel,
  money,
  Order,
  OrderStatus,
  orderStatusLabel,
  PayState,
  statusTone,
} from '../../core/models';
import { Store } from '../../core/store';
import { ToastService } from '../../core/toast.service';
import { Icon, IconName } from '../../shared/icon';

@Component({
  selector: 'app-manager-dashboard',
  imports: [RouterLink, Icon, TranslatePipe],
  template: `
    <div class="page dash">
      <div class="page-head dash-head">
        <div>
          <div class="eyebrow">{{ 'Manager overview' | t }}</div>
          <h1 class="page-title">{{ 'Dashboard' | t }}</h1>
          <p class="page-sub">{{ today }} {{ '· live floor, sales and kitchen health.' | t }}</p>
        </div>
        <div class="head-actions">
          <a class="btn btn-secondary" routerLink="/manager/reports"><app-icon name="chart" /> {{ 'Full reports' | t }}</a>
          <a class="btn btn-primary" routerLink="/manager/issues"><app-icon name="alert" /> {{ 'Issues (' | t }}{{ metrics().activeIssues }})</a>
        </div>
      </div>

      <section class="dash-kpis" aria-label="Today at a glance">
        <article class="kpi-card">
          <div class="kpi-top">
            <span class="kpi-icon tone-brand"><app-icon name="receipt" /></span>
            <span class="kpi-tag">{{ 'Today' | t }}</span>
          </div>
          <div class="kpi-label">{{ "Today's orders" | t }}</div>
          <div class="kpi-value">{{ metrics().orders }}</div>
          <div class="kpi-foot">{{ 'Across all waiters' | t }}</div>
          <svg class="kpi-spark" viewBox="0 0 124 34" preserveAspectRatio="none" aria-hidden="true">
            <path [attr.d]="sparkArea()" class="kpi-spark-area" />
            <path [attr.d]="sparkLine()" class="kpi-spark-line" />
          </svg>
        </article>

        <article class="kpi-card">
          <div class="kpi-top">
            <span class="kpi-icon tone-green"><app-icon name="chart" /></span>
            <span class="kpi-tag">{{ 'Sales' | t }}</span>
          </div>
          <div class="kpi-label">{{ 'Sales today' | t }}</div>
          <div class="kpi-value">{{ money(metrics().sales) }}</div>
          <div class="kpi-foot">{{ 'Food and drinks, no tips' | t }}</div>
          <svg class="kpi-spark" viewBox="0 0 124 34" preserveAspectRatio="none" aria-hidden="true">
            <path [attr.d]="sparkArea()" class="kpi-spark-area green" />
            <path [attr.d]="sparkLine()" class="kpi-spark-line green" />
          </svg>
        </article>

        <article class="kpi-card">
          <div class="kpi-top">
            <span class="kpi-icon tone-blue"><app-icon name="check-circle" /></span>
            <span class="kpi-tag">{{ 'Collected' | t }}</span>
          </div>
          <div class="kpi-label">{{ 'Money received' | t }}</div>
          <div class="kpi-value">{{ money(metrics().collected) }}</div>
          <div class="kpi-foot">{{ 'Paid today, includes tips' | t }}</div>
          <svg class="kpi-spark" viewBox="0 0 124 34" preserveAspectRatio="none" aria-hidden="true">
            <path [attr.d]="sparkArea()" class="kpi-spark-area blue" />
            <path [attr.d]="sparkLine()" class="kpi-spark-line blue" />
          </svg>
        </article>

        <article class="kpi-card kpi-attention">
          <div class="kpi-top">
            <span class="kpi-icon tone-red"><app-icon name="wallet" /></span>
            <span class="kpi-tag">{{ 'Open' | t }}</span>
          </div>
          <div class="kpi-label">{{ 'Not paid yet' | t }}</div>
          <div class="kpi-value">{{ money(metrics().outstanding) }}</div>
          <div class="kpi-foot">{{ 'Open bills to collect' | t }}</div>
          <svg class="kpi-spark" viewBox="0 0 124 34" preserveAspectRatio="none" aria-hidden="true">
            <path [attr.d]="sparkArea()" class="kpi-spark-area red" />
            <path [attr.d]="sparkLine()" class="kpi-spark-line red" />
          </svg>
        </article>
      </section>

      <section class="dash-bento">
        <div class="card dash-chart">
          <div class="card-head">
            <div>
              <div class="card-title">{{ 'Revenue overview' | t }}</div>
              <div class="card-sub">{{ 'Payments taken in the selected period' | t }}</div>
            </div>
            <div class="seg">
              <button type="button" [class.active]="range() === 'today'" (click)="range.set('today')">{{ 'Today' | t }}</button>
              <button type="button" [class.active]="range() === 'week'" (click)="range.set('week')">{{ '7 days' | t }}</button>
            </div>
          </div>

          <div class="dash-chart-summary">
            <div>
              <div class="eyebrow">{{ 'Money received' | t }}</div>
              <div class="dash-total">{{ money(seriesTotal()) }} <small>{{ 'ETB' | t }}</small></div>
            </div>
            <div class="dash-chips">
              <span class="dash-chip"><i class="dot brand"></i>{{ paymentsCount() }} {{ 'payments' | t }}</span>
              <span class="dash-chip"><i class="dot green"></i>{{ 'Tips' | t }} <strong>{{ money(metrics().tips) }}</strong></span>
              <span class="dash-chip"><i class="dot amber"></i>{{ 'Refunded' | t }} <strong>{{ money(metrics().refunds) }}</strong></span>
            </div>
          </div>

          <div class="dash-bars" role="img" [attr.aria-label]="'Sales chart' | t">
            @for (bar of bars(); track bar.label) {
              <div class="dash-bar-col" [class.peak]="bar.peak" [attr.title]="bar.label + ' · ' + money(bar.value) + ' ETB'">
                <div class="dash-bar-track">
                  <span class="dash-bar" [style.height.%]="bar.height" [style.--i]="$index">
                    <span class="dash-bar-value">{{ money(bar.value) }}</span>
                  </span>
                </div>
                <span class="dash-bar-label">{{ bar.label }}</span>
              </div>
            }
          </div>
        </div>

        <div class="card dash-issues">
          <div class="card-head">
            <div>
              <div class="card-title">{{ 'Active kitchen issues' | t }}</div>
              <div class="card-sub">{{ 'Items removed or flagged by the line' | t }}</div>
            </div>
            <a class="link-btn" routerLink="/manager/issues">{{ 'View all' | t }} <app-icon name="chevron-right" /></a>
          </div>

          @if (issues().length) {
            <div class="list">
              @for (issue of issues(); track issue.id) {
                <div class="list-row">
                  <span class="tl-dot" style="background: var(--red-soft); color: var(--red)"><app-icon name="alert" /></span>
                  <div class="list-main">
                    <strong>#{{ issue.orderNumber }} · {{ issue.item }}</strong>
                    <span>{{ reasonLabel(issue.reason) }} · {{ ageLabel(issue.createdAt) }} {{ 'ago' | t }}</span>
                  </div>
                  <button class="btn btn-sm btn-secondary" type="button" (click)="resolve(issue.id)">{{ 'Resolve' | t }}</button>
                </div>
              }
            </div>
          } @else {
            <div class="empty" style="padding: 32px 16px">
              <app-icon name="check-circle" style="color: var(--green)" />
              <strong>{{ 'No open issues' | t }}</strong>
              <p>{{ 'The kitchen line is clear.' | t }}</p>
            </div>
          }

          <div class="dash-card-foot">
            <a class="btn btn-secondary btn-sm btn-block" routerLink="/manager/issues">{{ 'Open issue management' | t }}</a>
          </div>
        </div>
      </section>

      <section class="dash-bento">
        <div class="card dash-recent">
          <div class="card-head">
            <div>
              <div class="card-title">{{ 'Recent orders' | t }}</div>
              <div class="card-sub">{{ 'Latest tickets from the floor' | t }}</div>
            </div>
            <a class="link-btn" routerLink="/manager/reports">{{ 'Reports' | t }} <app-icon name="chevron-right" /></a>
          </div>

          @if (recentOrders().length) {
            <div class="table-wrap">
              <table class="table dash-table">
                <thead>
                  <tr>
                    <th>{{ 'Order' | t }}</th>
                    <th>{{ 'Table' | t }}</th>
                    <th>{{ 'Waiter' | t }}</th>
                    <th>{{ 'Items' | t }}</th>
                    <th class="t-right">{{ 'Total' | t }}</th>
                    <th>{{ 'Status' | t }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (order of recentOrders(); track order.id) {
                    <tr>
                      <td><strong class="num">#{{ order.number }}</strong></td>
                      <td>{{ order.table }}</td>
                      <td>{{ order.waiterName }}</td>
                      <td class="num">{{ orderQty(order) }}</td>
                      <td class="t-right num"><strong>{{ money(order.total) }}</strong></td>
                      <td><span [class]="'pill pill-' + statusTone(order.status)">{{ statusLabel(order) }}</span></td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          } @else {
            <div class="empty">
              <app-icon name="receipt" />
              <strong>{{ 'No orders yet' | t }}</strong>
              <p>{{ 'New orders from the floor will appear here.' | t }}</p>
            </div>
          }
        </div>

        <div class="card dash-trending">
          <div class="card-head">
            <div>
              <div class="card-title">{{ 'Trending menu items' | t }}</div>
              <div class="card-sub">{{ 'Best sellers from today’s orders' | t }}</div>
            </div>
            <span class="pill pill-brand no-dot">{{ 'Today' | t }}</span>
          </div>

          @if (topItems().length) {
            <div class="trend-list">
              @for (item of topItems(); track item.name; let i = $index) {
                <div class="trend-row" [style.--row]="i">
                  <span class="trend-rank" [class.top]="i === 0">{{ i + 1 }}</span>
                  <div class="trend-main">
                    <div class="between">
                      <strong>{{ item.name }}</strong>
                      <span class="num">{{ money(item.revenue) }}</span>
                    </div>
                    <div class="trend-meta">
                      <span>{{ item.qty }} {{ 'sold' | t }}</span>
                      <span>{{ item.share }}%</span>
                    </div>
                    <span class="trend-bar"><i [style.--share]="item.share / 100"></i></span>
                  </div>
                </div>
              }
            </div>
          } @else {
            <div class="empty">
              <app-icon name="utensils" />
              <strong>{{ 'Nothing sold yet today' | t }}</strong>
              <p>{{ 'Once orders start flowing, your best sellers show up here.' | t }}</p>
            </div>
          }
        </div>
      </section>

      <section class="dash-bento dash-bento-even">
        <div class="card">
          <div class="card-head">
            <div>
              <div class="card-title">{{ 'Service performance' | t }}</div>
              <div class="card-sub">{{ 'Prep and pickup time across served tickets' | t }}</div>
            </div>
            <a class="link-btn" routerLink="/manager/reports">{{ 'Reports' | t }} <app-icon name="chevron-right" /></a>
          </div>
          <div class="card-pad">
            <div class="dash-metrics-row">
              <div class="dash-metric">
                <span class="stat-label">{{ 'Avg. preparation' | t }}</span>
                <strong>{{ performance().prep }} <small>{{ 'min' | t }}</small></strong>
              </div>
              <div class="dash-metric">
                <span class="stat-label">{{ 'Avg. pickup' | t }}</span>
                <strong>{{ performance().pickup }} <small>{{ 'min' | t }}</small></strong>
              </div>
              <div class="dash-metric">
                <span class="stat-label">{{ 'On time' | t }}</span>
                <strong>{{ performance().onTime }}<small>%</small></strong>
              </div>
            </div>

            <div class="bar-row">
              <span class="muted">{{ 'Prep vs 15 min' | t }}</span>
              <span class="bar-track"><span class="bar-fill" [style.width.%]="performance().prepBar"></span></span>
              <span class="bar-val">{{ performance().prep }} {{ 'min' | t }}</span>
            </div>
            <div class="bar-row">
              <span class="muted">{{ 'Pickup vs 8 min' | t }}</span>
              <span class="bar-track"><span class="bar-fill green" [style.width.%]="performance().pickupBar"></span></span>
              <span class="bar-val">{{ performance().pickup }} {{ 'min' | t }}</span>
            </div>

            <div class="divider"></div>

            <div class="floor-grid">
              <div class="floor-cell">
                <span class="stat-label">{{ 'Waiting for kitchen' | t }}</span>
                <strong>{{ floor().pending }}</strong>
              </div>
              <div class="floor-cell">
                <span class="stat-label">{{ 'Preparing' | t }}</span>
                <strong>{{ floor().preparing }}</strong>
              </div>
              <div class="floor-cell">
                <span class="stat-label">{{ 'Ready at pass' | t }}</span>
                <strong>{{ floor().ready }}</strong>
              </div>
              <div class="floor-cell">
                <span class="stat-label">{{ 'Open bills' | t }}</span>
                <strong>{{ floor().bills }}</strong>
              </div>
            </div>
          </div>
        </div>

        <div class="card">
          <div class="card-head">
            <div>
              <div class="card-title">{{ 'Staff activity' | t }}</div>
              <div class="card-sub">{{ 'Latest floor events' | t }}</div>
            </div>
            <a class="link-btn" routerLink="/manager/audit">{{ 'Audit log' | t }} <app-icon name="chevron-right" /></a>
          </div>
          @if (activity().length) {
            <div class="timeline">
              @for (event of activity(); track event.id) {
                <div class="tl-item">
                  <span [class]="'tl-dot ' + event.kind"><app-icon [name]="kindIcon(event.kind)" /></span>
                  <div class="tl-main">
                    <strong>{{ event.action }}</strong>
                    <p>{{ event.detail }}</p>
                    <span>{{ event.actor }} · {{ ageLabel(event.at) }} {{ 'ago' | t }}</span>
                  </div>
                </div>
              }
            </div>
          } @else {
            <div class="empty">
              <app-icon name="clock" />
              <strong>{{ 'No recent activity' | t }}</strong>
              <p>{{ 'Floor events will appear here as your team works.' | t }}</p>
            </div>
          }
        </div>
      </section>
    </div>
  `,
})
export class ManagerDashboardPage {
  private readonly store = inject(Store);
  private readonly toast = inject(ToastService);

  protected readonly money = money;
  protected readonly ageLabel = ageLabel;
  protected readonly statusTone = statusTone;
  protected readonly range = signal<'today' | 'week'>('today');

  protected readonly today = new Date().toLocaleDateString(locale(), {
    weekday: 'short',
    day: 'numeric',
    month: 'short',
    year: 'numeric',
  });

  protected readonly metrics = computed(() => {
    const today = dayKey(new Date().toISOString());
    const todaysOrders = this.store.orders().filter((o) => dayKey(o.createdAt) === today);
    const paidToday = this.store.payments().filter((p) => p.status === PayState.Paid && dayKey(p.settledAt ?? p.createdAt) === today);
    const refundedToday = this.store
      .payments()
      .filter((p) => p.status === PayState.Refunded && dayKey(p.createdAt) === today);
    const collected = paidToday.reduce((sum, p) => sum + p.total, 0);
    return {
      orders: todaysOrders.length,
      sales: paidToday.reduce((sum, p) => sum + p.base, 0),
      // Refunded payments no longer carry PAID, so they are not subtracted a second time.
      collected,
      refunds: refundedToday.reduce((sum, p) => sum + p.total, 0),
      tips: paidToday.reduce((sum, p) => sum + p.tip, 0),
      outstanding: this.store.openBills().reduce((sum, b) => sum + b.total, 0),
      activeIssues: this.store.openIssues().length,
    };
  });
  protected readonly issues = computed(() => this.store.openIssues().slice(0, 4));
  protected readonly activity = computed(() => this.store.audit().slice(0, 5));

  protected readonly recentOrders = computed(() =>
    [...this.store.orders()]
      .sort((a, b) => new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime())
      .slice(0, 6),
  );

  protected readonly topItems = computed(() => {
    const today = dayKey(new Date().toISOString());
    const totals = new Map<string, { qty: number; revenue: number }>();
    for (const order of this.store.orders()) {
      if (dayKey(order.createdAt) !== today || order.status === OrderStatus.CancelledByKitchen) continue;
      for (const line of order.lines) {
        const entry = totals.get(line.name) ?? { qty: 0, revenue: 0 };
        entry.qty += line.qty;
        entry.revenue += line.lineTotal;
        totals.set(line.name, entry);
      }
    }
    const ranked = [...totals.entries()]
      .map(([name, value]) => ({ name, ...value }))
      .sort((a, b) => b.qty - a.qty || b.revenue - a.revenue)
      .slice(0, 5);
    const maxQty = Math.max(...ranked.map((item) => item.qty), 1);
    return ranked.map((item) => ({ ...item, share: Math.round((item.qty / maxQty) * 100) }));
  });

  protected readonly series = computed(() => {
    const paid = this.store.payments().filter((p) => p.status === PayState.Paid);
    if (this.range() === 'today') {
      const start = new Date();
      start.setHours(0, 0, 0, 0);
      const end = new Date();
      const buckets = Array.from({ length: 8 }, (_, i) => ({
        label: `${String(i * 3).padStart(2, '0')}:00`,
        value: 0,
      }));
      for (const payment of paid) {
        const at = new Date(payment.createdAt);
        if (at < start || at > end) continue;
        buckets[Math.min(7, Math.floor(at.getHours() / 3))].value += payment.total;
      }
      return buckets;
    }
    const days: { label: string; value: number; key: string }[] = [];
    for (let i = 6; i >= 0; i--) {
      const day = new Date();
      day.setHours(0, 0, 0, 0);
      day.setDate(day.getDate() - i);
      days.push({
        label: day.toLocaleDateString(locale(), { weekday: 'short' }),
        value: 0,
        key: dayKey(day.toISOString()),
      });
    }
    for (const payment of paid) {
      const day = days.find((d) => d.key === dayKey(payment.createdAt));
      if (day) day.value += payment.total;
    }
    return days.map(({ label, value }) => ({ label, value }));
  });
  protected readonly seriesTotal = computed(() => this.series().reduce((sum, point) => sum + point.value, 0));
  protected readonly paymentsCount = computed(() => {
    const days = this.range() === 'today' ? 1 : 7;
    const start = new Date();
    start.setHours(0, 0, 0, 0);
    const cutoff = start.getTime() - (days - 1) * 86400000;
    return this.store
      .payments()
      .filter((p) => p.status === PayState.Paid && new Date(p.createdAt).getTime() >= cutoff).length;
  });

  protected readonly bars = computed(() => {
    const data = this.series();
    const max = Math.max(...data.map((d) => d.value), 1);
    return data.map((d) => ({
      label: d.label,
      value: d.value,
      height: d.value > 0 ? Math.max(6, Math.round((d.value / max) * 100)) : 2,
      peak: d.value === max && d.value > 0,
    }));
  });

  private readonly sparkPoints = computed(() => {
    const data = this.series();
    const max = Math.max(...data.map((d) => d.value), 1);
    const step = data.length > 1 ? 116 / (data.length - 1) : 0;
    return data.map((d, index) => ({ x: 4 + index * step, y: 29 - (d.value / max) * 22 }));
  });

  protected readonly sparkLine = computed(() =>
    this.sparkPoints()
      .map((p, index) => `${index === 0 ? 'M' : 'L'}${p.x.toFixed(1)} ${p.y.toFixed(1)}`)
      .join(' '),
  );

  protected readonly sparkArea = computed(() => {
    const points = this.sparkPoints();
    if (!points.length) return '';
    const line = points.map((p) => `L${p.x.toFixed(1)} ${p.y.toFixed(1)}`).join(' ');
    return `M${points[0].x} 31 ${line} L${points[points.length - 1].x} 31 Z`;
  });

  protected readonly performance = computed(() => {
    const served = this.store
      .orders()
      .filter((o) => o.status === OrderStatus.Served && o.preparingAt && o.readyAt && o.servedAt);
    const prep = served.length
      ? Math.round(
          served.reduce(
            (sum, o) => sum + (new Date(o.readyAt as string).getTime() - new Date(o.preparingAt as string).getTime()) / 60000,
            0,
          ) / served.length,
        )
      : 0;
    const pickup = served.length
      ? Math.round(
          served.reduce(
            (sum, o) => sum + (new Date(o.servedAt as string).getTime() - new Date(o.readyAt as string).getTime()) / 60000,
            0,
          ) / served.length,
        )
      : 0;
    const onTime = served.length
      ? Math.round(
          (served.filter(
            (o) =>
              (new Date(o.readyAt as string).getTime() - new Date(o.preparingAt as string).getTime()) / 60000 <= 15,
          ).length /
            served.length) *
            100,
        )
      : 0;
    return {
      prep,
      pickup,
      onTime,
      prepBar: Math.min(100, Math.round((prep / 15) * 100)),
      pickupBar: Math.min(100, Math.round((pickup / 8) * 100)),
    };
  });

  protected readonly floor = computed(() => ({
    pending: this.store.orders().filter((o) => o.status === OrderStatus.Pending).length,
    preparing: this.store.orders().filter((o) => o.status === OrderStatus.Preparing).length,
    ready: this.store.readyOrders().length,
    bills: this.store.openBills().length,
  }));

  protected reasonLabel(reason: Issue['reason']): string {
    return issueLabel(reason);
  }

  protected statusLabel(order: Order): string {
    return orderStatusLabel(order.status);
  }

  protected orderQty(order: Order): number {
    return order.lines.reduce((sum, line) => sum + line.qty, 0);
  }

  protected kindIcon(kind: string): IconName {
    switch (kind) {
      case 'payment':
        return 'card';
      case 'cancel':
        return 'alert';
      case 'refund':
        return 'retract';
      case 'transfer':
        return 'transfer';
      case 'staff':
        return 'users';
      case 'menu':
        return 'utensils';
      default:
        return 'receipt';
    }
  }

  protected async resolve(issueId: string): Promise<void> {
    const result = await this.store.resolveIssue(issueId);
    if (!result.ok) this.toast.show(result.error, 'error');
    else this.toast.show(translate('Issue resolved'));
  }
}
