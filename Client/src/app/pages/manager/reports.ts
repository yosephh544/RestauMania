import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FinancePermissions } from '../../core/finance';
import { locale, TranslatePipe, translate } from '../../core/i18n';
import { CancellationItem, IssueReason, money, OrderReportItem, OrderStatus, OrderType, PaymentStatus, periodLabel, periodStart, ReportPeriod, SalesSummary, Station, StationReport } from '../../core/models';
import { Store } from '../../core/store';
import { ToastService } from '../../core/toast.service';
import { FinanceReportPanel } from '../finance/report';
import { Icon, IconName } from '../../shared/icon';

type Tab = 'sales' | 'orders' | 'rush' | 'waiters' | 'cancellations' | 'kitchen' | 'profit';
type RushView = 'hours' | 'items' | 'margins' | 'forecast';
type OrderFilter = 'all' | 'unpaid' | 'pending' | 'paid' | 'refunded';

@Component({
  selector: 'app-reports',
  imports: [FinanceReportPanel, Icon, TranslatePipe],
  template: `
    <div class="page">
      <div class="page-head">
        <div>
          <div class="eyebrow">{{ 'Reports & analytics' | t }}</div>
          <h1 class="page-title">{{ 'Reports' | t }}</h1>
          <p class="page-sub">{{ 'Sales, collections, staff, menu demand, cancellations and station timing.' | t }}</p>
        </div>
        <div class="head-actions">
          @if (tab() !== 'profit') {
            <div class="seg">
              <button type="button" [class.active]="period() === 'today'" (click)="setPeriod('today')">{{ 'Today' | t }}</button>
              <button type="button" [class.active]="period() === 'week'" (click)="setPeriod('week')">{{ 'This week' | t }}</button>
              <button type="button" [class.active]="period() === 'month'" (click)="setPeriod('month')">{{ 'This month' | t }}</button>
            </div>
            <button class="btn btn-secondary" type="button" (click)="exportOpen.set(true)"><app-icon name="printer" /> {{ 'Export' | t }}</button>
          }
        </div>
      </div>

      <div class="card" style="margin-bottom: 18px">
        <div class="card-head" style="padding-bottom: 0; border-bottom: 0">
          <div class="seg">
            <button type="button" [class.active]="tab() === 'sales'" (click)="tab.set('sales')">{{ 'Money' | t }}</button>
            <button type="button" [class.active]="tab() === 'orders'" (click)="tab.set('orders')">{{ 'Orders' | t }}</button>
            <button type="button" [class.active]="tab() === 'rush'" (click)="tab.set('rush')">{{ 'Rush & demand' | t }}</button>
            <button type="button" [class.active]="tab() === 'waiters'" (click)="tab.set('waiters')">{{ 'Waiters' | t }}</button>
            <button type="button" [class.active]="tab() === 'cancellations'" (click)="tab.set('cancellations')">{{ 'Cancellations' | t }}</button>
            <button type="button" [class.active]="tab() === 'kitchen'" (click)="tab.set('kitchen')">{{ 'Kitchen & bar' | t }}</button>
            @if (financeAvailable()) {
              <button type="button" [class.active]="tab() === 'profit'" (click)="tab.set('profit')">{{ 'Profit report' | t }}</button>
            }
          </div>
          @if (tab() !== 'profit') {
            <span class="tiny muted">{{ 'Range:' | t }} {{ rangeLabel() }}</span>
          }
        </div>
      </div>

      @if (tab() === 'profit' && financeAvailable()) {
        <app-finance-report />
      }

      @if (tab() === 'sales') {
        <div class="grid grid-4" style="margin-bottom: 18px">
          <div class="stat-card">
            <div class="stat-icon" style="background: var(--blue-soft); color: var(--blue)"><app-icon name="receipt" /></div>
            <div class="stat-label">{{ 'Total ordered' | t }}</div>
            <div class="stat-value">{{ money(summary()?.expectedAmount ?? 0) }}</div>
            <div class="stat-foot">{{ summary()?.totalOrders ?? 0 }} {{ 'orders opened' | t }}</div>
          </div>
          <div class="stat-card">
            <div class="stat-icon" style="background: var(--green-soft); color: var(--green)"><app-icon name="cash" /></div>
            <div class="stat-label">{{ 'Money received' | t }}</div>
            <div class="stat-value">{{ money(summary()?.collectedAmount ?? 0) }}</div>
            <div class="stat-foot">{{ 'After refunds, includes tips' | t }}</div>
          </div>
          <div class="stat-card">
            <div class="stat-icon" style="background: var(--red-soft); color: var(--red)"><app-icon name="wallet" /></div>
            <div class="stat-label">{{ 'Not paid yet' | t }}</div>
            <div class="stat-value">{{ money(summary()?.outstandingAmount ?? 0) }}</div>
            <div class="stat-foot">{{ summary()?.unpaidOrders ?? 0 }} {{ 'unpaid' | t }} · {{ summary()?.pendingPaymentOrders ?? 0 }} {{ 'pending' | t }}</div>
          </div>
          <div class="stat-card">
            <div class="stat-icon" style="background: var(--amber-soft); color: var(--amber)"><app-icon name="retract" /></div>
            <div class="stat-label">{{ 'Refunded' | t }}</div>
            <div class="stat-value">{{ money(summary()?.refundedAmount ?? 0) }}</div>
            <div class="stat-foot">{{ summary()?.refundPendingOrders ?? 0 }} {{ 'refund pending' | t }}</div>
          </div>
        </div>

        <div class="grid grid-4" style="margin-bottom: 18px">
          <div class="stat-card">
            <div class="stat-icon" style="background: var(--green-soft); color: var(--green)"><app-icon name="check-circle" /></div>
            <div class="stat-label">{{ 'Paid orders' | t }}</div>
            <div class="stat-value">{{ summary()?.paidOrders ?? 0 }}</div>
            <div class="stat-foot">{{ summary()?.completedOrders ?? 0 }} {{ 'completed' | t }}</div>
          </div>
          <div class="stat-card">
            <div class="stat-icon" style="background: var(--brand-soft); color: var(--brand-dark)"><app-icon name="cash" /></div>
            <div class="stat-label">{{ 'Tips received' | t }}</div>
            <div class="stat-value">{{ money(summary()?.tipsCollected ?? 0) }}</div>
            <div class="stat-foot">{{ 'Included in money received' | t }}</div>
          </div>
          <div class="stat-card">
            <div class="stat-icon"><app-icon name="chart" /></div>
            <div class="stat-label">{{ 'Sales before refunds' | t }}</div>
            <div class="stat-value">{{ money(summary()?.grossSales ?? 0) }}</div>
            <div class="stat-foot">{{ 'Food and drinks, no tips' | t }}</div>
          </div>
          <div class="stat-card">
            <div class="stat-icon" style="background: var(--red-soft); color: var(--red)"><app-icon name="alert" /></div>
            <div class="stat-label">{{ 'Cancelled orders' | t }}</div>
            <div class="stat-value">{{ summary()?.cancelledOrders ?? 0 }}</div>
            <div class="stat-foot">{{ 'Removed before serving' | t }}</div>
          </div>
        </div>

        <div class="split">
          <div class="card card-pad">
            <div class="card-title">{{ 'Money summary' | t }}</div>
            <div class="card-sub" style="margin-bottom: 14px">{{ rangeLabel() }}</div>
            <div class="stack">
              <div class="between small"><span class="muted">{{ 'Sales before refunds' | t }}</span><span class="strong num">{{ money(summary()?.grossSales ?? 0) }} ETB</span></div>
              <div class="between small"><span class="muted">{{ 'Tips received' | t }}</span><span class="strong num">{{ money(summary()?.tipsCollected ?? 0) }} ETB</span></div>
              <div class="divider"></div>
              <div class="between small"><span class="muted">{{ 'Total ordered' | t }}</span><span class="strong num">{{ money(summary()?.expectedAmount ?? 0) }} ETB</span></div>
              <div class="between small"><span class="muted">{{ 'Money received' | t }}</span><span class="strong num">{{ money(summary()?.collectedAmount ?? 0) }} ETB</span></div>
              <div class="between small"><span class="muted">{{ 'Not paid yet' | t }}</span><span class="strong num">{{ money(summary()?.outstandingAmount ?? 0) }} ETB</span></div>
              <div class="between small"><span class="muted">{{ 'Refunded' | t }}</span><span class="strong num">{{ money(summary()?.refundedAmount ?? 0) }} ETB</span></div>
              <div class="divider"></div>
              <div class="between small"><span class="muted">{{ 'Orders opened' | t }}</span><span class="strong">{{ summary()?.totalOrders ?? 0 }}</span></div>
              <div class="between small"><span class="muted">{{ 'Completed' | t }}</span><span class="strong">{{ summary()?.completedOrders ?? 0 }}</span></div>
              <div class="between small"><span class="muted">{{ 'Cancelled' | t }}</span><span class="strong">{{ summary()?.cancelledOrders ?? 0 }}</span></div>
              <div class="between small"><span class="muted">{{ 'Average paid order' | t }}</span><span class="strong">{{ money(avgPaidOrder()) }} ETB</span></div>
            </div>
          </div>

          <div class="card card-pad">
            <div class="card-title">{{ 'How customers paid' | t }}</div>
            <div class="card-sub" style="margin-bottom: 14px">{{ 'Sales before refunds, by payment method' | t }}</div>

            @for (method of methods(); track method.label) {
              <div class="bar-row">
                <span class="row" style="gap: 6px">
                  <app-icon [name]="method.icon" style="font-size: 15px; color: var(--muted)" />
                  {{ method.label }}
                  <span class="tiny muted">({{ method.count }})</span>
                </span>
                <span class="bar-track"><span [class]="'bar-fill ' + method.tone" [style.width.%]="method.share"></span></span>
                <span class="bar-val">{{ money(method.amount) }}</span>
              </div>
            }

            <div class="divider"></div>
            <div class="card-title" style="font-size: 13px; margin-bottom: 8px">{{ 'Payment status' | t }}</div>
            <div class="stack">
              <div class="between small"><span class="muted">{{ 'Paid' | t }}</span><span class="strong">{{ summary()?.paidOrders ?? 0 }}</span></div>
              <div class="between small"><span class="muted">{{ 'Not paid' | t }}</span><span class="strong">{{ summary()?.unpaidOrders ?? 0 }}</span></div>
              <div class="between small"><span class="muted">{{ 'Payment pending' | t }}</span><span class="strong">{{ summary()?.pendingPaymentOrders ?? 0 }}</span></div>
              <div class="between small"><span class="muted">{{ 'Refund pending' | t }}</span><span class="strong">{{ summary()?.refundPendingOrders ?? 0 }}</span></div>
              <div class="between small"><span class="muted">{{ 'Refunded' | t }}</span><span class="strong">{{ summary()?.refundedOrders ?? 0 }}</span></div>
              <div class="between small"><span class="muted">{{ 'Transferred' | t }}</span><span class="strong">{{ summary()?.transferredOrders ?? 0 }}</span></div>
            </div>
          </div>
        </div>

        <div class="card" style="margin-top: 18px">
          <div class="card-head">
            <div>
              <div class="card-title">{{ 'Daily breakdown' | t }}</div>
              <div class="card-sub">{{ 'Total ordered is the value of orders placed that day. Money received is what customers paid that day after refunds, before tips.' | t }}</div>
            </div>
            <span class="tiny muted">{{ rangeLabel() }}</span>
          </div>
          @if (summary()?.daily?.length) {
            <div class="table-wrap">
              <table class="table">
                <thead>
                  <tr>
                    <th>{{ 'Date' | t }}</th>
                    <th class="t-right">{{ 'Orders' | t }}</th>
                    <th class="t-right">{{ 'Total ordered' | t }}</th>
                    <th class="t-right">{{ 'Money received' | t }}</th>
                    <th class="t-right">{{ 'Refunded' | t }}</th>
                    <th class="t-right">{{ 'Tips' | t }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of summary()?.daily ?? []; track row.date) {
                    <tr>
                      <td class="strong">{{ row.date }}</td>
                      <td class="t-right num">{{ row.orders }}</td>
                      <td class="t-right num">{{ money(row.expected) }}</td>
                      <td class="t-right strong num">{{ money(row.collected) }}</td>
                      <td class="t-right num" [style.color]="row.refunds ? 'var(--red)' : ''">{{ money(row.refunds) }}</td>
                      <td class="t-right num">{{ money(row.tips) }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          } @else {
            <div class="empty">
              <app-icon name="chart" />
              <strong>{{ 'No activity in this period' | t }}</strong>
              <p>{{ 'Orders and payments will appear here.' | t }}</p>
            </div>
          }
        </div>
      }

      @if (tab() === 'orders') {
        <div class="card">
          <div class="card-head">
            <div>
              <div class="card-title">{{ 'Order report' | t }}</div>
              <div class="card-sub">
                @if (appliedMenuItemIds().length) {
                  {{ 'Orders containing the selected items. Totals include every item on the order.' | t }}
                } @else {
                  {{ 'Every order opened in the period with its payment status.' | t }}
                }
              </div>
            </div>
            <div class="seg">
              <button type="button" [class.active]="orderFilter() === 'all'" (click)="orderFilter.set('all')">{{ 'All' | t }}</button>
              <button type="button" [class.active]="orderFilter() === 'unpaid'" (click)="orderFilter.set('unpaid')">{{ 'Unpaid' | t }}</button>
              <button type="button" [class.active]="orderFilter() === 'pending'" (click)="orderFilter.set('pending')">{{ 'Pending' | t }}</button>
              <button type="button" [class.active]="orderFilter() === 'paid'" (click)="orderFilter.set('paid')">{{ 'Paid' | t }}</button>
              <button type="button" [class.active]="orderFilter() === 'refunded'" (click)="orderFilter.set('refunded')">{{ 'Refunded' | t }}</button>
            </div>
          </div>
          <div class="order-filter-bar">
            <div class="item-filter">
              <button class="btn btn-secondary" type="button" (click)="toggleItemFilter()" [attr.aria-expanded]="itemFilterOpen()">
                <app-icon name="utensils" /> {{ itemFilterLabel() }}
              </button>
              @if (itemFilterOpen()) {
                <div class="item-filter-scrim" (click)="closeItemFilter()"></div>
                <div class="item-filter-panel">
                  <div class="search">
                    <app-icon name="search" />
                    <input
                      type="search"
                      [placeholder]="'Search menu items' | t"
                      [value]="itemQuery()"
                      (input)="itemQuery.set($any($event.target).value)" maxlength="60" autocomplete="off" />
                  </div>
                  <div class="item-filter-list">
                    @for (item of filteredMenuItems(); track item.id) {
                      <label class="item-filter-option" [class.checked]="draftMenuItemIds().includes(item.id)">
                        <input
                          type="checkbox"
                          [checked]="draftMenuItemIds().includes(item.id)"
                          (change)="toggleMenuItem(item.id)"
                        />
                        <span class="strong">{{ item.name }}</span>
                        @if (item.nameAm) {
                          <span class="tiny muted">{{ item.nameAm }}</span>
                        }
                      </label>
                    } @empty {
                      <p class="tiny muted" style="padding: 8px 2px">{{ 'No menu items match.' | t }}</p>
                    }
                  </div>
                  <div class="item-filter-foot">
                    <button class="btn btn-secondary" type="button" (click)="clearItemFilter()">{{ 'Clear' | t }}</button>
                    <button class="btn btn-primary" type="button" (click)="applyItemFilter()">{{ 'Apply' | t }}</button>
                  </div>
                </div>
              }
            </div>
            @if (appliedMenuItemIds().length) {
              <span class="tiny muted">{{ 'Totals include every item on the order.' | t }}</span>
            }
          </div>
          @if (filteredOrders().length) {
            <div class="table-wrap">
              <table class="table">
                <thead>
                  <tr>
                    <th>{{ 'Order' | t }}</th>
                    @if (appliedMenuItemIds().length) {
                      <th>{{ 'Items' | t }}</th>
                    }
                    <th>{{ 'Table' | t }}</th>
                    <th>{{ 'Waiter' | t }}</th>
                    <th>{{ 'Status' | t }}</th>
                    <th>{{ 'Payment' | t }}</th>
                    <th class="t-right">{{ 'Order total' | t }}</th>
                    <th class="t-right">{{ 'Amount paid' | t }}</th>
                    <th class="t-right">{{ 'Opened' | t }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of filteredOrders(); track row.orderId) {
                    <tr>
                      <td>
                        <strong>#{{ row.orderNumber }}</strong>
                        <div class="tiny muted">{{ row.orderType === OrderType.Takeout ? ('Takeout' | t) : row.orderType === OrderType.Takeaway ? ('Takeaway' | t) : ('Dine-in' | t) }}</div>
                      </td>
                      @if (appliedMenuItemIds().length) {
                        <td>
                          @for (item of row.matchedItems ?? []; track $index) {
                            <div class="tiny">
                              {{ item.menuItemName }} <span class="muted">×{{ item.quantity }}</span>
                              <span class="muted">· {{ money(item.lineTotal) }}</span>
                            </div>
                          }
                        </td>
                      }
                      <td>{{ row.tableNumber || '—' }}</td>
                      <td>{{ row.waiterName }}</td>
                      <td><span [class]="'pill pill-' + orderTone(row.orderStatus) + ' no-dot'">{{ orderLabel(row.orderStatus) }}</span></td>
                      <td><span [class]="'pill pill-' + paymentTone(row.paymentStatus) + ' no-dot'">{{ paymentLabel(row.paymentStatus) }}</span></td>
                      <td class="t-right num">{{ money(row.expectedAmount) }}</td>
                      <td class="t-right strong num">{{ money(row.collectedAmount) }}</td>
                      <td class="t-right tiny muted">{{ dateTime(row.createdAt) }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          } @else {
            <div class="empty">
              <app-icon name="receipt" />
              <strong>{{ 'No orders in this period' | t }}</strong>
              <p>{{ (appliedMenuItemIds().length ? 'Try another period, item, or payment filter.' : 'Try another period or payment filter.') | t }}</p>
            </div>
          }
        </div>
      }

      @if (tab() === 'rush') {
        <div class="grid grid-4" style="margin-bottom: 18px">
          <div class="stat-card">
            <div class="stat-icon"><app-icon name="clock" /></div>
            <div class="stat-label">{{ 'Rush window' | t }}</div>
            <div class="stat-value" style="font-size: 21px">{{ rushWindowLabel() }}</div>
            <div class="stat-foot">{{ 'Busiest hour' | t }} {{ hourLabel(operations()?.peakHour) }}</div>
          </div>
          <div class="stat-card">
            <div class="stat-icon" style="background: var(--blue-soft); color: var(--blue)"><app-icon name="chart" /></div>
            <div class="stat-label">{{ 'Busiest day' | t }}</div>
            <div class="stat-value" style="font-size: 20px">{{ dayLabel(operations()?.peakDay) }}</div>
            <div class="stat-foot">{{ operations()?.peakDayOrders ?? 0 }} {{ 'Orders' | t }}</div>
          </div>
          <div class="stat-card">
            <div class="stat-icon" style="background: var(--green-soft); color: var(--green)"><app-icon name="utensils" /></div>
            <div class="stat-label">{{ 'Items sold' | t }}</div>
            <div class="stat-value">{{ operations()?.itemsSold ?? 0 }}</div>
            <div class="stat-foot">{{ 'Across all orders' | t }}</div>
          </div>
          <div class="stat-card">
            <div class="stat-icon" style="background: var(--amber-soft); color: var(--amber)"><app-icon name="receipt" /></div>
            <div class="stat-label">{{ 'Not ordered' | t }}</div>
            <div class="stat-value">{{ operations()?.neverOrderedCount ?? 0 }}</div>
            <div class="stat-foot">{{ 'Menu items in this period' | t }}</div>
          </div>
        </div>

        <div class="seg rush-tabs" role="tablist" [attr.aria-label]="'Rush & demand' | t">
          <button type="button" role="tab" [class.active]="rushView() === 'hours'" [attr.aria-selected]="rushView() === 'hours'" (click)="rushView.set('hours')">
            <app-icon name="clock" /> {{ 'Rush hours' | t }}
          </button>
          <button type="button" role="tab" [class.active]="rushView() === 'items'" [attr.aria-selected]="rushView() === 'items'" (click)="rushView.set('items')">
            <app-icon name="utensils" /> {{ 'Most selected' | t }}
          </button>
          <button type="button" role="tab" [class.active]="rushView() === 'margins'" [attr.aria-selected]="rushView() === 'margins'" (click)="rushView.set('margins')">
            <app-icon name="cash" /> {{ 'Most profitable' | t }}
          </button>
          <button type="button" role="tab" [class.active]="rushView() === 'forecast'" [attr.aria-selected]="rushView() === 'forecast'" (click)="rushView.set('forecast')">
            <app-icon name="chart" /> {{ 'Expected demand' | t }}
          </button>
        </div>

        @switch (rushView()) {
          @case ('hours') {
        <div class="card">
          <div class="card-head">
            <div>
              <div class="card-title">{{ 'Rush hours' | t }}</div>
              <div class="card-sub">{{ 'How many orders opened in each hour of the day. The highlighted bar is the busiest hour.' | t }}</div>
            </div>
            <span class="tiny muted">{{ rangeLabel() }}</span>
          </div>
          @if (hourlyRows().length) {
            <div class="dash-bars rush-bars" role="img" [attr.aria-label]="'Orders by hour' | t">
              @for (bar of hourlyBars(); track bar.hour) {
                <div class="dash-bar-col" [class.peak]="bar.peak" [attr.title]="bar.title">
                  <div class="dash-bar-track">
                    <span class="dash-bar" [style.height.%]="bar.height" [style.--i]="$index">
                      <span class="dash-bar-value">{{ bar.orders }}</span>
                    </span>
                  </div>
                  <span class="dash-bar-label">{{ bar.label }}</span>
                </div>
              }
            </div>
            <div class="table-wrap">
              <table class="table">
                <thead>
                  <tr>
                    <th>{{ 'Hour' | t }}</th>
                    <th class="t-right">{{ 'Orders' | t }}</th>
                    <th class="t-right">{{ 'Items' | t }}</th>
                    <th class="t-right">{{ 'Sales' | t }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of hourlyRows(); track row.hour) {
                    <tr [class.peak-row]="row.peak">
                      <td class="strong">
                        {{ hourLabel(row.hour) }}
                        @if (row.peak) {
                          <span class="pill pill-brand no-dot">{{ 'Peak' | t }}</span>
                        }
                      </td>
                      <td class="t-right num">{{ row.orders }}</td>
                      <td class="t-right num">{{ row.items }}</td>
                      <td class="t-right num">{{ money(row.revenue) }} ETB</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          } @else {
            <div class="empty">
              <app-icon name="clock" />
              <strong>{{ 'No orders in this period' | t }}</strong>
              <p>{{ 'Orders will appear here once guests start ordering.' | t }}</p>
            </div>
          }
        </div>
          }
          @case ('items') {
        <div class="split">
          <div class="card">
            <div class="card-head">
              <div>
                <div class="card-title">{{ 'Most selected items' | t }}</div>
                <div class="card-sub">{{ 'What guests ordered most in this period, ranked by quantity sold.' | t }}</div>
              </div>
              <span class="tiny muted">{{ rangeLabel() }}</span>
            </div>
            @if (operations()?.topItems?.length) {
              <div class="table-wrap">
                <table class="table">
                  <thead>
                    <tr>
                      <th>#</th>
                      <th>{{ 'Item' | t }}</th>
                      <th class="t-right">{{ 'Sold' | t }}</th>
                      <th class="t-right">{{ 'Orders' | t }}</th>
                      <th class="t-right">{{ 'Sales' | t }}</th>
                      <th>{{ 'Share' | t }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (row of operations()?.topItems ?? []; track row.menuItemId; let i = $index) {
                      <tr>
                        <td class="num muted">{{ i + 1 }}</td>
                        <td class="strong">{{ row.name }}</td>
                        <td class="t-right num">{{ row.quantity }}</td>
                        <td class="t-right num">{{ row.orders }}</td>
                        <td class="t-right num">{{ money(row.revenue ?? 0) }}</td>
                        <td>
                          <div class="share-cell">
                            <span class="bar-track"><span class="bar-fill" [style.width.%]="row.sharePercentage ?? 0"></span></span>
                            <span class="tiny num">{{ row.sharePercentage ?? 0 }}%</span>
                          </div>
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            } @else {
              <div class="empty">
                <app-icon name="utensils" />
                <strong>{{ 'No items sold in this period' | t }}</strong>
                <p>{{ 'Orders will appear here once guests start ordering.' | t }}</p>
              </div>
            }
          </div>

          <div class="card">
            <div class="card-head">
              <div>
                <div class="card-title">{{ 'Not ordered in this period' | t }}</div>
                <div class="card-sub">{{ 'Available menu items with no orders.' | t }}</div>
              </div>
              <span class="tiny muted">{{ operations()?.neverOrderedCount ?? 0 }}</span>
            </div>
            @if (operations()?.neverOrderedItems?.length) {
              <div class="table-wrap">
                <table class="table">
                  <thead>
                    <tr>
                      <th>{{ 'Item' | t }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (row of operations()?.neverOrderedItems ?? []; track row.menuItemId) {
                      <tr>
                        <td>{{ row.name }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            } @else {
              <div class="empty">
                <app-icon name="check-circle" />
                <strong>{{ 'Everything was ordered' | t }}</strong>
                <p>{{ 'Every available menu item was ordered at least once.' | t }}</p>
              </div>
            }
          </div>
        </div>
          }
          @case ('margins') {
            <div class="card">
              <div class="card-head">
                <div>
                  <div class="card-title">{{ 'Most profitable items' | t }}</div>
                  <div class="card-sub">{{ 'Available menu items with a recipe, ranked by profit margin from ingredient costs. Sold and estimated profit cover this period.' | t }}</div>
                </div>
                <span class="tiny muted">{{ rangeLabel() }}</span>
              </div>
              @if (!canViewMargin()) {
                <div class="empty">
                  <app-icon name="lock" />
                  <strong>{{ 'Profit margins are hidden' | t }}</strong>
                  <p>{{ 'Ask an owner or manager for the "View menu profit and margin" permission to see this list.' | t }}</p>
                </div>
              } @else if (marginItems().length) {
                <div class="table-wrap">
                  <table class="table">
                    <thead>
                      <tr>
                        <th>#</th>
                        <th>{{ 'Item' | t }}</th>
                        <th class="t-right">{{ 'Price' | t }}</th>
                        <th class="t-right">{{ 'Ingredient cost' | t }}</th>
                        <th class="t-right">{{ 'Profit per item' | t }}</th>
                        <th>{{ 'Margin' | t }}</th>
                        <th class="t-right">{{ 'Sold' | t }}</th>
                        <th class="t-right">{{ 'Estimated profit' | t }}</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (row of marginItems(); track row.menuItemId; let i = $index) {
                        <tr>
                          <td class="num muted">{{ i + 1 }}</td>
                          <td class="strong">{{ row.name }}</td>
                          <td class="t-right num">{{ money(row.price) }}</td>
                          <td class="t-right num">{{ money(row.ingredientCost) }}</td>
                          <td class="t-right num">
                            <strong [style.color]="row.profitPerItem < 0 ? 'var(--red)' : null">{{ money(row.profitPerItem) }}</strong>
                          </td>
                          <td>
                            <div class="share-cell">
                              <span class="bar-track">
                                <span
                                  class="bar-fill"
                                  [style.width.%]="marginBar(row.marginPercent)"
                                  [style.background]="row.marginPercent < 0 ? 'var(--red)' : null"
                                ></span>
                              </span>
                              <span class="tiny num">{{ marginText(row.marginPercent) }}</span>
                            </div>
                          </td>
                          <td class="t-right num">{{ row.soldQuantity }}</td>
                          <td class="t-right num">{{ money(row.estimatedProfit) }}</td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
                <div class="card-head" style="border-top: 1px solid var(--line); border-bottom: 0">
                  <span class="tiny muted">{{ 'Costs come from the ingredients’ current moving average or latest purchase price. Items without a recipe or a known cost are left out.' | t }}</span>
                </div>
              } @else {
                <div class="empty">
                  <app-icon name="utensils" />
                  <strong>{{ 'No margin data yet' | t }}</strong>
                  <p>{{ 'Link ingredients to menu items in Recipes. Items with a recipe and a known ingredient cost appear here.' | t }}</p>
                </div>
              }
            </div>
          }
          @case ('forecast') {
        <div class="card">
          <div class="card-head">
            <div>
              <div class="card-title">{{ 'Expected orders & customers' | t }}</div>
              <div class="card-sub">{{ 'Next 7 days, based on your last 4 weeks of orders plus upcoming table bookings. Each seated table or takeaway ticket counts as one customer.' | t }}</div>
            </div>
            @if (operations()?.forecastHistoryDays) {
              <span class="tiny muted">{{ 'Based on {count} days with orders' | t: { count: operations()?.forecastHistoryDays ?? 0 } }}</span>
            }
          </div>
          @if (hasForecast()) {
            <div class="table-wrap">
              <table class="table">
                <thead>
                  <tr>
                    <th>{{ 'Day' | t }}</th>
                    <th class="t-right">{{ 'Expected orders' | t }}</th>
                    <th class="t-right">{{ 'Expected customers' | t }}</th>
                    <th class="t-right">{{ 'Expected sales' | t }}</th>
                    <th class="t-right">{{ 'Bookings' | t }}</th>
                    <th class="t-right">{{ 'Booked guests' | t }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of forecastRows(); track row.date) {
                    <tr>
                      <td>
                        <span class="strong">{{ row.dayName }}</span>
                        @if (row.isToday) {
                          <span class="pill pill-brand no-dot">{{ 'Today' | t }}</span>
                        }
                        <span class="tiny muted">{{ row.dateLabel }}</span>
                      </td>
                      <td class="t-right num strong">{{ forecastCount(row.expectedOrders) }}</td>
                      <td class="t-right num">{{ forecastCount(row.expectedCustomers) }}</td>
                      <td class="t-right num">{{ money(row.expectedRevenue) }} ETB</td>
                      <td class="t-right num">{{ row.bookedParties || '—' }}</td>
                      <td class="t-right num">{{ row.bookedCustomers || '—' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          } @else {
            <div class="empty">
              <app-icon name="chart" />
              <strong>{{ 'No forecast yet' | t }}</strong>
              <p>{{ 'Orders from your last 4 weeks will build the daily forecast. Upcoming bookings show here too.' | t }}</p>
            </div>
          }
        </div>
          }
        }
      }

      @if (tab() === 'waiters') {
        <div class="card">
          <div class="card-head">
            <div>
              <div class="card-title">{{ 'Waiter performance' | t }}</div>
              <div class="card-sub">{{ 'Amounts paid exclude tips; tips are listed separately.' | t }}</div>
            </div>
          </div>
          @if (waiterRows().length) {
            <div class="table-wrap">
              <table class="table">
                <thead>
                  <tr>
                    <th>{{ 'Waiter' | t }}</th>
                    <th class="t-right">{{ 'Orders' | t }}</th>
                    <th class="t-right">{{ 'Completed' | t }}</th>
                    <th class="t-right">{{ 'Total ordered' | t }}</th>
                    <th class="t-right">{{ 'Amount paid' | t }}</th>
                    <th class="t-right">{{ 'Tips' | t }}</th>
                    <th class="t-right">{{ 'Tips not paid out' | t }}</th>
                    <th class="t-right">{{ 'Cancelled' | t }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of waiterRows(); track row.waiterId) {
                    <tr>
                      <td>
                        <span class="row">
                          <span class="avatar">{{ row.waiterName.slice(0, 1) }}</span>
                          <strong>{{ row.waiterName }}</strong>
                        </span>
                      </td>
                      <td class="t-right num">{{ row.totalOrders }}</td>
                      <td class="t-right num">{{ row.completedOrders }}</td>
                      <td class="t-right num">{{ money(row.expectedRevenue) }}</td>
                      <td class="t-right strong num">{{ money(row.totalRevenue) }}</td>
                      <td class="t-right num">{{ money(row.totalTips) }}</td>
                      <td class="t-right num">{{ money(row.unsettledTips) }}</td>
                      <td class="t-right num" [style.color]="row.cancelledOrders ? 'var(--red)' : ''">{{ row.cancelledOrders }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          } @else {
            <div class="empty">
              <app-icon name="users" />
              <strong>{{ 'No waiter activity' | t }}</strong>
              <p>{{ 'No orders were placed in this range.' | t }}</p>
            </div>
          }
        </div>
      }

      @if (tab() === 'cancellations') {
        <div class="grid grid-3" style="margin-bottom: 18px">
          <div class="stat-card">
            <div class="stat-icon" style="background: var(--red-soft); color: var(--red)"><app-icon name="alert" /></div>
            <div class="stat-label">{{ 'Cancellations' | t }}</div>
            <div class="stat-value">{{ cancellations()?.totalCancellations ?? 0 }}</div>
            <div class="stat-foot">{{ 'Whole tickets and single items' | t }}</div>
          </div>
          <div class="stat-card">
            <div class="stat-icon" style="background: var(--amber-soft); color: var(--amber)"><app-icon name="wallet" /></div>
            <div class="stat-label">{{ 'Lost sales' | t }}</div>
            <div class="stat-value">{{ money(cancellations()?.totalLostRevenue ?? 0) }} <small>{{ 'ETB' | t }}</small></div>
            <div class="stat-foot">{{ 'Removed from bills' | t }}</div>
          </div>
          <div class="stat-card">
            <div class="stat-icon" style="background: var(--green-soft); color: var(--green)"><app-icon name="retract" /></div>
            <div class="stat-label">{{ 'Recovery rate' | t }}</div>
            <div class="stat-value">{{ cancellations()?.recoveryRatePercentage ?? 0 }}<small>%</small></div>
            <div class="stat-foot">{{ 'Tickets reordered by the waiter' | t }}</div>
          </div>
        </div>

        <div class="card">
          <div class="card-head">
            <div class="card-title">{{ 'Cancellations by reason' | t }}</div>
            <span class="tiny muted">{{ rangeLabel() }}</span>
          </div>
          @if (cancelRows().length) {
            <div class="table-wrap">
              <table class="table">
                <thead>
                  <tr>
                    <th>{{ 'Reason' | t }}</th>
                    <th class="t-right">{{ 'Count' | t }}</th>
                    <th class="t-right">{{ 'Lost' | t }}</th>
                    <th class="t-right">{{ 'Reordered' | t }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of cancelRows(); track row.reasonCode) {
                    <tr>
                      <td class="strong">{{ reasonLabel(row.reasonCode) }}</td>
                      <td class="t-right num">{{ row.count }}</td>
                      <td class="t-right num">{{ money(row.lostRevenue) }}</td>
                      <td class="t-right num">{{ row.reordersCreated }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          } @else {
            <div class="empty">
              <app-icon name="check-circle" />
              <strong>{{ 'No cancellations' | t }}</strong>
              <p>{{ 'Nothing was cancelled in this range.' | t }}</p>
            </div>
          }
        </div>
      }

      @if (tab() === 'kitchen') {
        <div class="grid grid-3" style="margin-bottom: 18px">
          <div class="stat-card">
            <div class="stat-icon" style="background: var(--green-soft); color: var(--green)"><app-icon name="check-circle" /></div>
            <div class="stat-label">{{ 'Tickets analysed' | t }}</div>
            <div class="stat-value">{{ kitchen()?.totalOrdersAnalyzed ?? 0 }}</div>
            <div class="stat-foot">{{ 'Served with timing recorded' | t }}</div>
          </div>
          <div class="stat-card">
            <div class="stat-icon"><app-icon name="clock" /></div>
            <div class="stat-label">{{ 'Avg. preparation' | t }}</div>
            <div class="stat-value">{{ kitchen()?.avgPrepMinutes ?? 0 }} <small>{{ 'min' | t }}</small></div>
            <div class="stat-foot">{{ 'Accepted to ready' | t }}</div>
          </div>
          <div class="stat-card">
            <div class="stat-icon" style="background: var(--blue-soft); color: var(--blue)"><app-icon name="utensils" /></div>
            <div class="stat-label">{{ 'Avg. pickup' | t }}</div>
            <div class="stat-value">{{ kitchen()?.avgPickupMinutes ?? 0 }} <small>{{ 'min' | t }}</small></div>
            <div class="stat-foot">{{ 'Ready to served' | t }}</div>
          </div>
        </div>

        <div class="card card-pad" style="margin-bottom: 18px">
          <div class="card-title">{{ 'Kitchen turnaround' | t }}</div>
          <div class="card-sub" style="margin-bottom: 14px">{{ rangeLabel() }}</div>
          @if (kitchen()?.totalOrdersAnalyzed) {
            <div class="stack">
              <div class="between small"><span class="muted">{{ 'Average preparation' | t }}</span><span class="strong">{{ kitchen()?.avgPrepMinutes }} {{ 'min' | t }}</span></div>
              <div class="between small"><span class="muted">{{ 'Average pickup' | t }}</span><span class="strong">{{ kitchen()?.avgPickupMinutes }} {{ 'min' | t }}</span></div>
              <div class="between small"><span class="muted">{{ 'Tickets analysed' | t }}</span><span class="strong">{{ kitchen()?.totalOrdersAnalyzed }}</span></div>
            </div>
          } @else {
            <p class="tiny muted">{{ 'No served tickets in this range.' | t }}</p>
          }
        </div>

        @if (stationCards().length) {
          <div class="split">
            @for (station of stationCards(); track station.station) {
              <div class="card card-pad">
                <div class="card-title">{{ station.station === Station.Bar ? ('Bar performance' | t) : ('Kitchen performance' | t) }}</div>
                <div class="card-sub" style="margin-bottom: 14px">{{ 'Orders and items handled by this station.' | t }}</div>
                <div class="stack">
                  <div class="between small"><span class="muted">{{ 'Orders handled' | t }}</span><span class="strong">{{ station.totalOrders }}</span></div>
                  <div class="between small"><span class="muted">{{ 'Items handled' | t }}</span><span class="strong">{{ station.totalItems }}</span></div>
                  <div class="between small"><span class="muted">{{ 'Items ready' | t }}</span><span class="strong">{{ station.itemsReady }}</span></div>
                  <div class="between small"><span class="muted">{{ 'Items in progress' | t }}</span><span class="strong">{{ station.itemsInProgress }}</span></div>
                  <div class="between small"><span class="muted">{{ 'Avg. preparation' | t }}</span><span class="strong">{{ station.avgPrepMinutes }} {{ 'min' | t }}</span></div>
                  <div class="between small"><span class="muted">{{ 'Avg. pickup' | t }}</span><span class="strong">{{ station.avgPickupMinutes }} {{ 'min' | t }}</span></div>
                </div>
              </div>
            }
          </div>
        }
      }
    </div>

    @if (exportOpen()) {
      <div class="modal-backdrop" (click)="closeExport()">
        <div class="modal" style="max-width: 480px" (click)="$event.stopPropagation()">
          <div class="modal-head">
            <div>
              <h3>{{ 'Export report' | t }}</h3>
              <p>{{ tabLabel() }} · {{ rangeLabel() }}</p>
            </div>
            <button class="modal-close" type="button" (click)="closeExport()"><app-icon name="x" /></button>
          </div>
          <div class="modal-body">
            <p class="tiny muted" style="margin-bottom: 12px">{{ 'Choose a format for the report you are viewing.' | t }}</p>
            <div class="grid" style="grid-template-columns: 1fr 1fr; gap: 10px">
              <button class="btn btn-secondary" type="button" [disabled]="exporting()" (click)="exportPptx()">
                <app-icon name="chart" /> {{ 'PowerPoint (.pptx)' | t }}
              </button>
              <button class="btn btn-secondary" type="button" [disabled]="exporting()" (click)="exportPdf()">
                <app-icon name="printer" /> {{ 'PDF (.pdf)' | t }}
              </button>
            </div>
            @if (exporting()) {
              <p class="tiny muted mt-3">{{ 'Preparing your file…' | t }}</p>
            }
          </div>
        </div>
      </div>
    }
  `,
  styles: [
    `
      .order-filter-bar {
        display: flex;
        align-items: center;
        gap: 10px;
        flex-wrap: wrap;
        padding: 10px 18px;
        border-bottom: 1px solid var(--line);
      }
      .item-filter {
        position: relative;
      }
      .item-filter-scrim {
        position: fixed;
        inset: 0;
        z-index: 20;
      }
      .item-filter-panel {
        position: absolute;
        z-index: 21;
        top: calc(100% + 6px);
        left: 0;
        width: min(340px, calc(100vw - 48px));
        background: var(--card);
        border: 1px solid var(--line);
        border-radius: 12px;
        box-shadow: var(--shadow-lg);
        padding: 12px;
      }
      .item-filter-panel .search {
        min-width: 0;
      }
      .item-filter-list {
        display: flex;
        flex-direction: column;
        gap: 2px;
        max-height: 260px;
        overflow: auto;
        margin-top: 10px;
      }
      .item-filter-option {
        display: flex;
        align-items: center;
        gap: 8px;
        padding: 7px 8px;
        border-radius: 8px;
        cursor: pointer;
        font-size: 12.5px;
      }
      .item-filter-option:hover {
        background: rgba(255, 246, 235, 0.05);
      }
      .item-filter-option.checked {
        background: var(--brand-soft);
      }
      .item-filter-option input {
        width: 15px;
        height: 15px;
        accent-color: var(--brand);
        flex: none;
      }
      .item-filter-foot {
        display: flex;
        justify-content: space-between;
        gap: 8px;
        margin-top: 10px;
        padding-top: 10px;
        border-top: 1px solid var(--line);
      }

      .rush-tabs {
        max-width: 100%;
        overflow-x: auto;
        scrollbar-width: none;
        margin-bottom: 16px;
      }
      .rush-tabs::-webkit-scrollbar {
        display: none;
      }
      .rush-tabs button {
        display: inline-flex;
        align-items: center;
        gap: 6px;
        white-space: nowrap;
      }
      .rush-bars {
        gap: clamp(4px, 0.9vw, 10px);
        padding: 28px 18px 14px;
      }
      .rush-bars .dash-bar-track {
        max-width: 34px;
      }
      .rush-bars .dash-bar-label {
        font-size: 9.5px;
        letter-spacing: 0.01em;
      }
      .rush-bars .dash-bar-value {
        font-size: 9px;
        padding: 1px 5px;
      }
      .share-cell {
        display: flex;
        align-items: center;
        gap: 8px;
        min-width: 110px;
      }
      .share-cell .bar-track {
        flex: 1;
        display: block;
      }
      .share-cell .bar-fill {
        display: block;
      }
      tr.peak-row td {
        background: var(--brand-soft);
      }
      @media (max-width: 560px) {
        .rush-bars {
          gap: 2px;
          padding: 24px 10px 12px;
        }
        .rush-bars .dash-bar-label {
          font-size: 8px;
        }
      }
    `,
  ],
})
export class ReportsPage implements OnInit {
  private readonly store = inject(Store);
  private readonly toast = inject(ToastService);
  private readonly route = inject(ActivatedRoute);

  protected readonly money = money;
  protected readonly financeAvailable = computed(
    () => this.store.settings().financeAllowed && this.store.can(FinancePermissions.reports),
  );
  protected readonly tab = signal<Tab>('sales');
  protected readonly rushView = signal<RushView>('hours');
  protected readonly period = signal<ReportPeriod>('today');
  protected readonly orderFilter = signal<OrderFilter>('all');
  protected readonly exportOpen = signal(false);
  protected readonly exporting = signal(false);
  protected readonly itemFilterOpen = signal(false);
  protected readonly itemQuery = signal('');
  protected readonly draftMenuItemIds = signal<string[]>([]);
  protected readonly appliedMenuItemIds = signal<string[]>([]);

  protected readonly menuItems = computed(() =>
    [...this.store.menu()].sort((a, b) => a.name.localeCompare(b.name)),
  );

  protected readonly filteredMenuItems = computed(() => {
    const query = this.itemQuery().trim().toLowerCase();
    if (!query) return this.menuItems();
    return this.menuItems().filter(
      (item) =>
        item.name.toLowerCase().includes(query) || (item.nameAm ?? '').toLowerCase().includes(query),
    );
  });

  protected readonly summary = computed(() => this.store.reports().summary);
  protected readonly cancellations = computed(() => this.store.reports().cancellations);
  protected readonly operations = computed(() => this.store.reports().operations);
  protected readonly kitchen = computed(() => this.store.reports().turnaround);
  protected readonly kitchenStation = computed(() => this.store.reports().kitchenStation);
  protected readonly barStation = computed(() => this.store.reports().barStation);

  async ngOnInit(): Promise<void> {
    if (this.route.snapshot.queryParamMap.get('tab') === 'profit' && this.financeAvailable()) {
      this.tab.set('profit');
    }
    await this.reload();
  }

  protected rangeLabel(): string {
    return periodLabel(this.period());
  }

  protected async setPeriod(period: ReportPeriod): Promise<void> {
    this.period.set(period);
    await this.reload();
  }

  protected itemFilterLabel(): string {
    const ids = this.appliedMenuItemIds();
    if (!ids.length) return translate('All items');
    if (ids.length === 1) {
      return this.store.menu().find((item) => item.id === ids[0])?.name ?? translate('1 item');
    }
    return translate('{count} items', { count: ids.length });
  }

  protected appliedItemNames(): string[] {
    return this.appliedMenuItemIds()
      .map((id) => this.store.menu().find((item) => item.id === id)?.name)
      .filter((name): name is string => !!name);
  }

  protected toggleItemFilter(): void {
    if (this.itemFilterOpen()) {
      this.closeItemFilter();
      return;
    }
    this.draftMenuItemIds.set([...this.appliedMenuItemIds()]);
    this.itemQuery.set('');
    this.itemFilterOpen.set(true);
  }

  protected closeItemFilter(): void {
    this.itemFilterOpen.set(false);
  }

  protected toggleMenuItem(id: string): void {
    this.draftMenuItemIds.update((ids) =>
      ids.includes(id) ? ids.filter((value) => value !== id) : [...ids, id],
    );
  }

  protected async applyItemFilter(): Promise<void> {
    this.appliedMenuItemIds.set([...this.draftMenuItemIds()]);
    this.itemFilterOpen.set(false);
    await this.reload();
  }

  protected async clearItemFilter(): Promise<void> {
    this.draftMenuItemIds.set([]);
    this.appliedMenuItemIds.set([]);
    this.itemFilterOpen.set(false);
    await this.reload();
  }

  protected readonly avgPaidOrder = computed(() => {
    const paid = this.orderRows().filter((row) => row.paymentStatus === PaymentStatus.Paid);
    if (!paid.length) return 0;
    const total = paid.reduce((sum, row) => sum + row.collectedAmount, 0);
    return Math.round((total / paid.length) * 100) / 100;
  });

  protected readonly methods = computed(() => {
    const summary: SalesSummary | null = this.summary();
    const entries: { amount: number; count: number; key: string; label: string; icon: IconName; tone: string }[] = [
      { amount: summary?.cashAmount ?? 0, count: summary?.cashVolume ?? 0, key: 'Cash', label: translate('Cash'), icon: 'cash', tone: '' },
      { amount: summary?.qrScanAmount ?? 0, count: summary?.qrScanVolume ?? 0, key: 'QR code', label: translate('QR code'), icon: 'qr', tone: 'green' },
      { amount: summary?.phonePushAmount ?? 0, count: summary?.phonePushVolume ?? 0, key: 'Phone', label: translate('Phone'), icon: 'phone', tone: 'amber' },
      { amount: summary?.telebirrAmount ?? 0, count: summary?.telebirrVolume ?? 0, key: 'Telebirr', label: translate('Telebirr'), icon: 'phone', tone: 'blue' },
      { amount: summary?.cbeAmount ?? 0, count: summary?.cbeVolume ?? 0, key: 'CBE', label: translate('CBE'), icon: 'bill', tone: 'blue' },
      { amount: summary?.otherBankAmount ?? 0, count: summary?.otherBankVolume ?? 0, key: 'Other banks and wallets', label: translate('Other banks and wallets'), icon: 'bill', tone: 'blue' },
    ];
    const gross = entries.reduce((sum, entry) => sum + entry.amount, 0) || 1;
    return entries.map((entry) => ({ ...entry, share: Math.round((entry.amount / gross) * 100) }));
  });

  protected readonly waiterRows = computed(() => this.store.reports().waiters);

  protected readonly cancelRows = computed<CancellationItem[]>(() => this.store.reports().cancellations?.byReasonCode ?? []);

  protected readonly orderRows = computed<OrderReportItem[]>(() => this.store.reports().orders?.orders ?? []);

  protected readonly filteredOrders = computed(() => {
    const filter = this.orderFilter();
    return this.orderRows().filter((row) => {
      switch (filter) {
        case 'unpaid':
          return row.paymentStatus === PaymentStatus.Unpaid || row.paymentStatus === PaymentStatus.Retracted;
        case 'pending':
          return row.paymentStatus === PaymentStatus.PaymentInitiated;
        case 'paid':
          return row.paymentStatus === PaymentStatus.Paid;
        case 'refunded':
          return row.paymentStatus === PaymentStatus.Refunded || row.paymentStatus === PaymentStatus.RefundPending;
        default:
          return true;
      }
    });
  });

  protected readonly stationCards = computed<StationReport[]>(() =>
    [this.kitchenStation(), this.barStation()].filter((station): station is StationReport => !!station),
  );

  protected readonly OrderType = OrderType;
  protected readonly Station = Station;

  protected orderTone(status: OrderStatus): string {
    switch (status) {
      case OrderStatus.Served:
        return 'green';
      case OrderStatus.Ready:
        return 'blue';
      case OrderStatus.Preparing:
        return 'amber';
      case OrderStatus.CancelledByKitchen:
        return 'red';
      default:
        return 'grey';
    }
  }

  protected orderLabel(status: OrderStatus, localize = true): string {
    const label =
      status === OrderStatus.Served
        ? 'Served'
        : status === OrderStatus.Ready
          ? 'Ready'
          : status === OrderStatus.Preparing
            ? 'Preparing'
            : status === OrderStatus.CancelledByKitchen
              ? 'Cancelled'
              : 'Pending';
    return localize ? translate(label) : label;
  }

  protected paymentTone(status: PaymentStatus): string {
    switch (status) {
      case PaymentStatus.Paid:
        return 'green';
      case PaymentStatus.PaymentInitiated:
        return 'amber';
      case PaymentStatus.RefundPending:
      case PaymentStatus.Refunded:
        return 'red';
      case PaymentStatus.Transferred:
        return 'blue';
      default:
        return 'grey';
    }
  }

  protected paymentLabel(status: PaymentStatus, localize = true): string {
    const label =
      status === PaymentStatus.Paid
        ? 'Paid'
        : status === PaymentStatus.PaymentInitiated
          ? 'Pending payment'
          : status === PaymentStatus.RefundPending
            ? 'Refund pending'
            : status === PaymentStatus.Refunded
              ? 'Refunded'
              : status === PaymentStatus.Transferred
                ? 'Transferred'
                : status === PaymentStatus.Retracted
                  ? 'Retracted'
                  : 'Unpaid';
    return localize ? translate(label) : label;
  }

  protected hourLabel(hour: number | undefined): string {
    if (hour === undefined || hour === null) return '—';
    const start = String(hour).padStart(2, '0');
    const end = String((hour + 1) % 24).padStart(2, '0');
    return `${start}:00–${end}:00`;
  }

  protected dayLabel(day: string | undefined): string {
    if (!day) return '—';
    return new Date(`${day}T00:00:00`).toLocaleDateString(locale(), {
      weekday: 'short',
      day: 'numeric',
      month: 'short',
    });
  }

  protected rushWindowLabel(): string {
    const operations = this.operations();
    const start = operations?.rushStartHour;
    const end = operations?.rushEndHour;
    if (start === undefined || end === undefined) return '—';
    return `${String(start).padStart(2, '0')}:00–${String(end + 1).padStart(2, '0')}:00`;
  }

  protected readonly hourlyRows = computed(() => {
    const peak = this.operations()?.peakHour;
    return (this.operations()?.hourly ?? []).map((row) => ({ ...row, peak: row.hour === peak }));
  });

  protected readonly hourlyBars = computed(() => {
    const rows = this.hourlyRows();
    const max = Math.max(...rows.map((row) => row.orders), 1);
    return rows.map((row) => ({
      hour: row.hour,
      label: String(row.hour).padStart(2, '0'),
      orders: row.orders,
      height: row.orders > 0 ? Math.max(6, Math.round((row.orders / max) * 100)) : 2,
      peak: row.peak,
      title: `${this.hourLabel(row.hour)} · ${row.orders} ${translate('Orders')} · ${row.items} ${translate('Items')} · ${money(row.revenue)} ETB`,
    }));
  });

  protected readonly forecastRows = computed(() => {
    const localeCode = locale();
    const todayKey = ReportsPage.localDateKey(new Date());
    return (this.operations()?.forecast ?? []).map((day) => {
      const date = new Date(`${day.date}T00:00:00`);
      return {
        ...day,
        dayName: date.toLocaleDateString(localeCode, { weekday: 'long' }),
        dateLabel: date.toLocaleDateString(localeCode, { day: 'numeric', month: 'short' }),
        isToday: day.date === todayKey,
      };
    });
  });

  protected readonly hasForecast = computed(() =>
    this.forecastRows().some((day) => day.expectedOrders > 0 || day.bookedParties > 0),
  );

  protected forecastCount(value: number): string {
    const rounded = Math.round(value * 10) / 10;
    return Number.isInteger(rounded) ? String(rounded) : rounded.toFixed(1);
  }

  protected readonly canViewMargin = computed(() => this.operations()?.canViewMargin ?? false);
  protected readonly marginItems = computed(() => this.operations()?.marginItems ?? []);

  protected marginBar(percent: number): number {
    return Math.max(0, Math.min(100, percent));
  }

  protected marginText(percent: number): string {
    return `${Number(percent ?? 0).toFixed(1)}%`;
  }

  private static localDateKey(date: Date): string {
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${date.getFullYear()}-${month}-${day}`;
  }

  protected dateTime(iso: string, localize = true): string {
    return new Date(iso).toLocaleString(localize ? locale() : 'en-US', {
      day: 'numeric',
      month: 'short',
      hour: 'numeric',
      minute: '2-digit',
    });
  }

  protected reasonLabel(reasonCode: string, localize = true): string {
    const reason = reasonCode as IssueReason;
    const label =
      reason === IssueReason.OutOfStock
        ? 'Out of stock'
        : reason === IssueReason.EquipmentIssue
          ? 'Equipment issue'
          : reason === IssueReason.PrepDelay
            ? 'Prep delay'
            : 'Other';
    return localize ? translate(label) : label;
  }

  protected closeExport(): void {
    if (!this.exporting()) this.exportOpen.set(false);
  }

  protected tabLabel(localize = true): string {
    const label =
      this.tab() === 'sales'
        ? 'Money'
        : this.tab() === 'orders'
          ? 'Orders'
          : this.tab() === 'rush'
            ? 'Rush & demand'
            : this.tab() === 'waiters'
              ? 'Waiters'
              : this.tab() === 'cancellations'
                ? 'Cancellations'
                : this.tab() === 'profit'
                  ? 'Profit report'
                  : 'Kitchen & bar';
    return localize ? translate(label) : label;
  }

  protected async exportPptx(): Promise<void> {
    if (this.exporting()) return;
    this.exporting.set(true);
    try {
      const PptxGenJS = (await import('pptxgenjs')).default;
      const data = this.buildExport();
      const pptx = new PptxGenJS();
      pptx.layout = 'LAYOUT_16x9';
      pptx.author = 'Ember';
      pptx.title = data.title;

      const brand = 'FF7A3D';
      const ink = '231B15';
      const border = { type: 'solid' as const, pt: 0.5, color: 'E7DACB' };

      const cover = pptx.addSlide();
      cover.background = { color: '141110' };
      cover.addShape(pptx.ShapeType.rect, { x: 0.6, y: 1.9, w: 1.1, h: 0.08, fill: { color: brand } });
      cover.addText('EMBER', { x: 0.6, y: 2.1, w: 8.8, h: 0.4, fontSize: 13, color: 'FFB068', charSpacing: 4 });
      cover.addText(data.title, { x: 0.6, y: 2.5, w: 8.8, h: 0.9, fontSize: 30, bold: true, color: 'F7F1E8' });
      cover.addText(data.subtitle, { x: 0.6, y: 3.5, w: 8.5, h: 0.9, fontSize: 12, color: 'BFB3A6' });

      const addTable = (heading: string, head: string[], rows: string[][]) => {
        if (!rows.length) return;
        const slide = pptx.addSlide();
        slide.background = { color: 'F7F4EE' };
        slide.addShape(pptx.ShapeType.rect, { x: 0, y: 0, w: 10, h: 0.06, fill: { color: brand } });
        slide.addText(heading, { x: 0.45, y: 0.28, w: 9.1, h: 0.5, fontSize: 20, bold: true, color: ink });
        const width = 9.1 / head.length;
        const body = rows.map((row) => row.map((cell) => ({ text: cell, options: { color: ink } })));
        slide.addTable(
          [head.map((cell) => ({ text: cell, options: { bold: true, color: '1B0D06', fill: { color: brand } } })), ...body],
          {
            x: 0.45,
            y: 1.0,
            w: 9.1,
            colW: head.map(() => width),
            fontSize: 10,
            valign: 'middle',
            border,
            margin: 0.05,
            rowH: 0.28,
            autoPage: true,
            autoPageRepeatHeader: true,
          },
        );
      };

      if (data.summary.length) {
        addTable(data.title, [translate('Metric'), translate('Value')], data.summary);
      }
      for (const table of data.tables) addTable(table.title, table.head, table.rows);

      await pptx.writeFile({ fileName: `ember-${this.tab()}-${this.period()}.pptx` });
      this.toast.show(translate('Report exported'));
      this.exportOpen.set(false);
    } catch {
      this.toast.show(translate('Could not create the file. Please try again.'), 'error');
    } finally {
      this.exporting.set(false);
    }
  }

  protected async exportPdf(): Promise<void> {
    if (this.exporting()) return;
    this.exporting.set(true);
    try {
      const { jsPDF } = await import('jspdf');
      const autoTable = (await import('jspdf-autotable')).default;
      // jsPDF's built-in fonts cannot render Ge'ez script, so PDFs use English labels.
      const data = this.buildExport(false);
      const doc = new jsPDF({ unit: 'mm', format: 'a4' });
      const brand: [number, number, number] = [228, 87, 46];
      const margin = { left: 14, right: 14 };

      doc.setFontSize(18);
      doc.setTextColor(32, 37, 43);
      doc.text(data.title, 14, 18);
      doc.setFontSize(9);
      doc.setTextColor(120, 115, 108);
      doc.text(data.subtitle, 14, 25, { maxWidth: 182 });

      let y = 32;
      const runTable = (heading: string, head: string[], rows: string[][]) => {
        if (!rows.length) return;
        if (y > 20) y += 4;
        doc.setFontSize(11);
        doc.setTextColor(32, 37, 43);
        doc.text(heading, 14, y);
        y += 3;
        autoTable(doc, {
          startY: y,
          head: [head],
          body: rows,
          theme: 'grid',
          styles: { fontSize: 8, cellPadding: 1.8, textColor: [32, 37, 43] },
          headStyles: { fillColor: brand, textColor: 255, fontStyle: 'bold' },
          alternateRowStyles: { fillColor: [250, 246, 241] },
          margin,
        });
        y = (doc as unknown as { lastAutoTable: { finalY: number } }).lastAutoTable.finalY + 8;
      };

      runTable(data.title, ['Metric', 'Value'], data.summary);
      for (const table of data.tables) runTable(table.title, table.head, table.rows);

      doc.save(`ember-${this.tab()}-${this.period()}.pdf`);
      this.toast.show(translate('Report exported'));
      this.exportOpen.set(false);
    } catch {
      this.toast.show(translate('Could not create the file. Please try again.'), 'error');
    } finally {
      this.exporting.set(false);
    }
  }

  private buildExport(localize = true): { title: string; subtitle: string; summary: string[][]; tables: { title: string; head: string[]; rows: string[][] }[] } {
    const t = (text: string) => (localize ? translate(text) : text);
    const summary = this.summary();
    const cancellations = this.cancellations();
    const kitchen = this.kitchen();
    const moneyText = (value: number | null | undefined) => `${money(value ?? 0)} ETB`;
    const range = localize
      ? this.rangeLabel()
      : this.period() === 'today'
        ? 'Today'
        : this.period() === 'week'
          ? 'This week'
          : 'This month';
    const orderItems =
      this.tab() === 'orders' && this.appliedMenuItemIds().length
        ? ` · ${this.appliedItemNames().join(', ')}`
        : '';
    const subtitle = [this.store.settings().restaurant, this.store.settings().branch, `${this.tabLabel(localize)} · ${range}${orderItems}`]
      .filter(Boolean)
      .join(' · ');
    const summaryRows: string[][] = [];
    const tables: { title: string; head: string[]; rows: string[][] }[] = [];

    switch (this.tab()) {
      case 'sales':
        summaryRows.push(
          [t('Total ordered'), moneyText(summary?.expectedAmount)],
          [t('Money received'), moneyText(summary?.collectedAmount)],
          [t('Not paid yet'), moneyText(summary?.outstandingAmount)],
          [t('Refunded'), moneyText(summary?.refundedAmount)],
          [t('Sales before refunds'), moneyText(summary?.grossSales)],
          [t('Tips received'), moneyText(summary?.tipsCollected)],
          [t('Average paid order'), moneyText(this.avgPaidOrder())],
          [t('Orders opened'), String(summary?.totalOrders ?? 0)],
          [t('Completed'), String(summary?.completedOrders ?? 0)],
          [t('Cancelled'), String(summary?.cancelledOrders ?? 0)],
        );
        tables.push({
          title: t('How customers paid'),
          head: [t('Method'), t('Payments'), t('Amount')],
          rows: this.methods().map((method) => [localize ? method.label : method.key, String(method.count), moneyText(method.amount)]),
        });
        tables.push({
          title: t('Daily breakdown'),
          head: [t('Date'), t('Orders'), t('Total ordered'), t('Money received'), t('Refunded'), t('Tips')],
          rows: (summary?.daily ?? []).map((day) => [
            day.date,
            String(day.orders),
            moneyText(day.expected),
            moneyText(day.collected),
            moneyText(day.refunds),
            moneyText(day.tips),
          ]),
        });
        break;

      case 'orders': {
        const hasItemFilter = this.appliedMenuItemIds().length > 0;
        tables.push({
          title: t('Order report'),
          head: [
            t('Order'),
            ...(hasItemFilter ? [t('Items')] : []),
            t('Table'),
            t('Waiter'),
            t('Order status'),
            t('Payment status'),
            t('Order total'),
            t('Amount paid'),
            t('Opened'),
          ],
          rows: this.filteredOrders().map((row) => [
            `#${row.orderNumber}`,
            ...(hasItemFilter
              ? [(row.matchedItems ?? []).map((item) => `${item.menuItemName} ×${item.quantity}`).join(', ') || '—']
              : []),
            row.tableNumber || '—',
            row.waiterName,
            this.orderLabel(row.orderStatus, localize),
            this.paymentLabel(row.paymentStatus, localize),
            moneyText(row.expectedAmount),
            moneyText(row.collectedAmount),
            this.dateTime(row.createdAt, localize),
          ]),
        });
        break;
      }

      case 'rush': {
        const operations = this.operations();
        summaryRows.push(
          [t('Rush window'), this.rushWindowLabel()],
          [t('Busiest hour'), this.hourLabel(operations?.peakHour)],
          [t('Busiest day'), this.dayLabel(operations?.peakDay)],
          [t('Items sold'), String(operations?.itemsSold ?? 0)],
          [t('Not ordered'), String(operations?.neverOrderedCount ?? 0)],
        );
        tables.push({
          title: t('Orders by hour'),
          head: [t('Hour'), t('Orders'), t('Items'), t('Sales')],
          rows: (operations?.hourly ?? []).map((row) => [
            this.hourLabel(row.hour),
            String(row.orders),
            String(row.items),
            moneyText(row.revenue),
          ]),
        });
        tables.push({
          title: t('Most selected items'),
          head: [t('Item'), t('Sold'), t('Orders'), t('Sales'), t('Share')],
          rows: (operations?.topItems ?? []).map((item) => [
            item.name,
            String(item.quantity),
            String(item.orders),
            moneyText(item.revenue ?? 0),
            `${item.sharePercentage ?? 0}%`,
          ]),
        });
        if (operations?.canViewMargin) {
          tables.push({
            title: t('Most profitable items'),
            head: [t('Item'), t('Price'), t('Ingredient cost'), t('Profit per item'), t('Margin'), t('Sold'), t('Estimated profit')],
            rows: (operations.marginItems ?? []).map((item) => [
              item.name,
              moneyText(item.price),
              moneyText(item.ingredientCost),
              moneyText(item.profitPerItem),
              this.marginText(item.marginPercent),
              String(item.soldQuantity),
              moneyText(item.estimatedProfit),
            ]),
          });
        }
        tables.push({
          title: t('Expected orders & customers'),
          head: [t('Day'), t('Expected orders'), t('Expected customers'), t('Expected sales'), t('Bookings'), t('Booked guests')],
          rows: (operations?.forecast ?? []).map((day) => {
            const date = new Date(`${day.date}T00:00:00`);
            const localeCode = localize ? locale() : 'en-US';
            const dayName = date.toLocaleDateString(localeCode, { weekday: 'long' });
            const dateLabel = date.toLocaleDateString(localeCode, { day: 'numeric', month: 'short' });
            const isToday = day.date === ReportsPage.localDateKey(new Date());
            return [
              `${dayName} ${dateLabel}${isToday ? ` (${t('Today')})` : ''}`,
              this.forecastCount(day.expectedOrders),
              this.forecastCount(day.expectedCustomers),
              moneyText(day.expectedRevenue),
              String(day.bookedParties),
              String(day.bookedCustomers),
            ];
          }),
        });
        tables.push({
          title: t('Not ordered in this period'),
          head: [t('Item')],
          rows: (operations?.neverOrderedItems ?? []).map((item) => [item.name]),
        });
        break;
      }

      case 'waiters':
        tables.push({
          title: t('Waiter performance'),
          head: [t('Waiter'), t('Orders'), t('Completed'), t('Total ordered'), t('Amount paid'), t('Tips'), t('Tips not paid out'), t('Cancelled')],
          rows: this.waiterRows().map((row) => [
            row.waiterName,
            String(row.totalOrders ?? 0),
            String(row.completedOrders ?? 0),
            moneyText(row.expectedRevenue),
            moneyText(row.totalRevenue),
            moneyText(row.totalTips),
            moneyText(row.unsettledTips),
            String(row.cancelledOrders),
          ]),
        });
        break;

      case 'cancellations':
        summaryRows.push(
          [t('Cancellations'), String(cancellations?.totalCancellations ?? 0)],
          [t('Lost sales'), moneyText(cancellations?.totalLostRevenue)],
          [t('Recovery rate'), `${cancellations?.recoveryRatePercentage ?? 0}%`],
        );
        tables.push({
          title: t('Cancellations by reason'),
          head: [t('Reason'), t('Count'), t('Lost'), t('Reordered')],
          rows: this.cancelRows().map((row) => [this.reasonLabel(row.reasonCode, localize), String(row.count), moneyText(row.lostRevenue), String(row.reordersCreated)]),
        });
        break;

      default:
        summaryRows.push(
          [t('Tickets analysed'), String(kitchen?.totalOrdersAnalyzed ?? 0)],
          [t('Avg. preparation'), `${kitchen?.avgPrepMinutes ?? 0} ${t('min')}`],
          [t('Avg. pickup'), `${kitchen?.avgPickupMinutes ?? 0} ${t('min')}`],
        );
        tables.push({
          title: t('Kitchen & bar'),
          head: [t('Station'), t('Orders handled'), t('Items handled'), t('Items ready'), t('Items in progress'), t('Avg. preparation'), t('Avg. pickup')],
          rows: this.stationCards().map((station) => [
            station.station === Station.Bar ? t('Bar') : t('Kitchen'),
            String(station.totalOrders),
            String(station.totalItems),
            String(station.itemsReady),
            String(station.itemsInProgress),
            `${station.avgPrepMinutes} ${t('min')}`,
            `${station.avgPickupMinutes} ${t('min')}`,
          ]),
        });
        break;
    }

    return { title: `${t('Reports')} — ${this.tabLabel(localize)}`, subtitle, summary: summaryRows, tables };
  }

  private async reload(): Promise<void> {
    const now = new Date();
    const from = periodStart(this.period(), now);
    await this.store.loadReports(from, now, this.appliedMenuItemIds());
  }
}
