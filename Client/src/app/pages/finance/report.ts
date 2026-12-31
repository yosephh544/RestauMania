import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import {
  FINANCE_CASH_SOURCE_LABEL,
  FINANCE_GROUP_LABEL,
  FINANCE_METHOD_LABEL,
  FinanceApi,
  FinanceCategoryAmount,
  financeDay,
  FinancePermissions,
  FinanceReport,
  ProfitStatement,
} from '../../core/finance';
import { TranslatePipe, translate } from '../../core/i18n';
import { dateFromKey, localDateKey, money } from '../../core/models';
import { Store } from '../../core/store';
import { ToastService } from '../../core/toast.service';
import { Icon } from '../../shared/icon';
import { ProfitChart } from './profit-chart';

type Preset = 'month' | 'lastMonth' | 'quarter' | 'year' | 'custom';

interface StatementLine {
  label: string;
  key: keyof ProfitStatement;
  /** Shown with a minus because it is taken away from the line above. */
  minus?: boolean;
  total?: boolean;
  /** Left out when both periods are zero. */
  optional?: boolean;
}

const STATEMENT: StatementLine[] = [
  { label: 'Food and drink sales', key: 'grossSales' },
  { label: 'Refunds', key: 'refunds', minus: true, optional: true },
  { label: 'Sales tax collected', key: 'salesTax', minus: true, optional: true },
  { label: 'Net sales', key: 'netSales', total: true },
  { label: 'Stock from inventory', key: 'stockCost', minus: true, optional: true },
  { label: 'Other food and packaging costs', key: 'otherCostOfGoods', minus: true, optional: true },
  { label: 'Gross profit', key: 'grossProfit', total: true },
  { label: 'Other income', key: 'otherIncome' },
  { label: 'Staff pay', key: 'payroll', minus: true },
  { label: 'Running costs', key: 'operating', minus: true },
  { label: 'Operating profit', key: 'operatingProfit', total: true },
  { label: 'Tax and finance', key: 'taxAndFinance', minus: true },
  { label: 'Net profit', key: 'netProfit', total: true },
];

@Component({
  selector: 'app-finance-report',
  imports: [FormsModule, Icon, ProfitChart, RouterLink, TranslatePipe],
  template: `
    <div class="finance-report">
      <div class="report-bar">
        <div class="controls">
          <div class="seg">
            @for (option of presets; track option.id) {
              <button type="button" [class.active]="preset() === option.id" (click)="choose(option.id)">{{ option.label | t }}</button>
            }
          </div>
          @if (preset() === 'custom') {
            <input class="input" type="date" [attr.aria-label]="'From date' | t" [ngModel]="from()" (ngModelChange)="from.set($event)" />
            <input class="input" type="date" [attr.aria-label]="'To date' | t" [ngModel]="to()" (ngModelChange)="to.set($event)" />
          }
          @if (canCombineBranches()) {
            <label class="row small" style="gap: 8px">
              <input type="checkbox" [ngModel]="allBranches()" (ngModelChange)="allBranches.set($event)" /> {{ 'All branches together' | t }}
            </label>
          }
        </div>
        <div class="head-actions">
          <span class="tiny muted">{{ rangeText() }}</span>
          <button class="btn btn-secondary" type="button" [disabled]="!report()" (click)="exportCsv()">{{ 'Excel (CSV)' | t }}</button>
          <button class="btn btn-secondary" type="button" [disabled]="!report() || exporting()" (click)="exportPdf()"><app-icon name="printer" /> {{ 'PDF' | t }}</button>
        </div>
      </div>

      @if (error()) {
        <p class="error-text" role="alert" style="margin-bottom: 14px">{{ error() }}</p>
      }

      @if (report(); as r) {
        <div [style.opacity]="loading() ? 0.55 : 1">
          <div class="grid grid-4" style="margin-bottom: 18px">
            <div class="stat-card">
              <div class="stat-label">{{ (r.statement.netProfit < 0 ? 'Net loss' : 'Net profit') | t }}</div>
              <div class="stat-value" [style.color]="r.statement.netProfit < 0 ? 'var(--red)' : ''">{{ money(r.statement.netProfit) }}</div>
              <div class="stat-foot">{{ before(r.previous.netProfit) }}</div>
            </div>
            <div class="stat-card">
              <div class="stat-label">{{ 'Total income' | t }}</div>
              <div class="stat-value">{{ money(r.statement.totalIncome) }}</div>
              <div class="stat-foot">{{ before(r.previous.totalIncome) }}</div>
            </div>
            <div class="stat-card">
              <div class="stat-label">{{ 'Total expenses' | t }}</div>
              <div class="stat-value">{{ money(r.statement.totalExpenses) }}</div>
              <div class="stat-foot">{{ before(r.previous.totalExpenses) }}</div>
            </div>
            <div class="stat-card">
              <div class="stat-label">{{ 'Profit from each 100 ETB sold' | t }}</div>
              <div class="stat-value">{{ r.ratios.netMargin === null ? '—' : r.ratios.netMargin + ' ETB' }}</div>
              <div class="stat-foot">{{ 'Net profit divided by net sales' | t }}</div>
            </div>
          </div>

          <div class="card card-pad" style="margin-bottom: 18px">
            <div class="card-title">{{ (r.monthly ? 'Income and expenses by month' : 'Income and expenses by day') | t }}</div>
            <div class="card-sub" style="margin-bottom: 10px">{{ 'Touch or point at a bar to see the profit.' | t }}</div>
            <app-profit-chart [points]="r.points" [monthly]="r.monthly" />
          </div>

          <div class="split" style="margin-bottom: 18px">
            <div class="card">
              <div class="card-head">
                <div>
                  <div class="card-title">{{ 'How the profit was made' | t }}</div>
                  <div class="card-sub">{{ 'Tips belong to staff and are not included.' | t }}</div>
                </div>
              </div>
              <div class="table-wrap">
                <table class="table statement">
                  <thead>
                    <tr>
                      <th></th>
                      <th class="t-right">{{ 'This period (ETB)' | t }}</th>
                      <th class="t-right">{{ 'Period before (ETB)' | t }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (line of lines(); track line.key) {
                      <tr [class.total]="line.total">
                        <td>{{ line.label | t }}</td>
                        <td class="t-right num">{{ amount(line, r.statement) }}</td>
                        <td class="t-right num muted">{{ amount(line, r.previous) }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            </div>

            <div class="card card-pad">
              <div class="card-title">{{ 'Health of the business' | t }}</div>
              <div class="card-sub" style="margin-bottom: 14px">{{ 'Share of net sales' | t }}</div>
              @if (r.statement.netSales > 0) {
                <div class="stack">
                  <div>
                    <div class="between small"><span>{{ 'Food and drink cost' | t }}</span><strong class="num">{{ percent(r.ratios.foodCost) }}</strong></div>
                  </div>
                  <div>
                    <div class="between small"><span>{{ 'Staff cost' | t }}</span><strong class="num">{{ percent(r.ratios.labourCost) }}</strong></div>
                  </div>
                  <div>
                    <div class="between small"><span>{{ 'Food and staff together' | t }}</span><strong class="num">{{ percent(r.ratios.primeCost) }}</strong></div>
                    <span class="hint">{{ 'The two costs you control most. Watch this one every month.' | t }}</span>
                  </div>
                  <div>
                    <div class="between small"><span>{{ 'Gross margin' | t }}</span><strong class="num">{{ percent(r.ratios.grossMargin) }}</strong></div>
                    <span class="hint">{{ 'Left after paying for food and drinks.' | t }}</span>
                  </div>
                  <div class="divider"></div>
                  <div>
                    <div class="between small"><span>{{ 'Sales needed to break even' | t }}</span><strong class="num">{{ r.ratios.breakEvenSales === null ? '—' : money(r.ratios.breakEvenSales) + ' ETB' }}</strong></div>
                    <span class="hint">
                      @if (r.ratios.breakEvenSalesPerDay !== null) {
                        {{ 'About {amount} ETB each day, before tax.' | t: { amount: money(r.ratios.breakEvenSalesPerDay) } }}
                      } @else {
                        {{ 'Food costs are higher than sales, so more sales alone will not cover the costs.' | t }}
                      }
                    </span>
                  </div>
                </div>
              } @else {
                <p class="small muted">{{ 'These figures appear once there are sales in the period.' | t }}</p>
              }
            </div>
          </div>

          <div class="split" style="margin-bottom: 18px">
            <div class="card card-pad">
              <div class="card-title">{{ 'Where the money went' | t }}</div>
              <div class="card-sub" style="margin-bottom: 14px">{{ 'Expenses by category, compared with the period before' | t }}</div>
              @for (row of r.expenses; track row.categoryId ?? 'stock') {
                <div class="cat-row">
                  <div class="between small">
                    <span>
                      @if (row.categoryId && !r.allBranches && canView) {
                        <a [routerLink]="['/finance/entries']" [queryParams]="{ categoryId: row.categoryId, from: r.from, to: r.to }">{{ api.name(row) }}</a>
                      } @else {
                        {{ api.name(row) }}
                      }
                    </span>
                    <strong class="num">{{ money(row.amount) }}</strong>
                  </div>
                  <span class="bar-track"><span class="bar-fill" [style.width.%]="share(row, r)"></span></span>
                  <div class="tiny muted">{{ groupLabel[row.group] | t }} · {{ before(row.previousAmount) }}</div>
                </div>
              } @empty {
                <p class="small muted">{{ 'No expenses in this period.' | t }}</p>
              }
              @if (r.stockPurchased || r.stockUsed) {
                <p class="hint" style="margin-top: 12px">
                  {{ 'Inventory shows {bought} ETB bought and {used} ETB used.' | t: { bought: money(r.stockPurchased), used: money(r.stockUsed) } }}
                  {{ stockRule(r) | t }}
                </p>
              }
              @if (r.income.length) {
                <div class="divider"></div>
                <div class="card-title" style="margin-bottom: 10px">{{ 'Other income' | t }}</div>
                <div class="stack">
                  @for (row of r.income; track row.categoryId) {
                    <div class="between small"><span>{{ api.name(row) }}</span><strong class="num">{{ money(row.amount) }}</strong></div>
                  }
                </div>
              }
            </div>

            <div>
              <div class="card card-pad" style="margin-bottom: 18px">
                <div class="card-title">{{ 'Right now' | t }}</div>
                <div class="card-sub" style="margin-bottom: 14px">{{ 'As of today, whatever period is chosen above' | t }}</div>
                <div class="stack">
                  <div class="between small"><span>{{ 'Expenses still to pay' | t }}</span><strong class="num">{{ money(r.position.unpaidExpenses) }}</strong></div>
                  @if (r.position.overdueExpenses > 0) {
                    <div class="between small"><span class="row" style="gap: 6px"><app-icon name="alert" style="color: var(--red)" /> {{ 'Of which overdue' | t }}</span><strong class="num">{{ money(r.position.overdueExpenses) }}</strong></div>
                  }
                  <div class="between small"><span>{{ 'Income still to collect' | t }}</span><strong class="num">{{ money(r.position.incomeToCollect) }}</strong></div>
                  <div class="between small"><span>{{ 'Tips owed to staff' | t }}</span><strong class="num">{{ money(r.position.tipsOwedToStaff) }}</strong></div>
                  @if (r.position.stockValue > 0) {
                    <div class="between small"><span>{{ 'Value of stock on hand' | t }}</span><strong class="num">{{ money(r.position.stockValue) }}</strong></div>
                  }
                </div>
              </div>

              <div class="card">
                <div class="card-head">
                  <div>
                    <div class="card-title">{{ 'Money in and out' | t }}</div>
                    <div class="card-sub">{{ 'Counted on the day it moved. This is not the same as profit.' | t }}</div>
                  </div>
                </div>
                <div class="table-wrap">
                  <table class="table statement">
                    <thead>
                      <tr>
                        <th></th>
                        <th class="t-right">{{ 'In' | t }}</th>
                        <th class="t-right">{{ 'Out' | t }}</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (line of r.cashFlow.lines; track line.source) {
                        <tr>
                          <td>{{ sourceLabel[line.source] | t }}</td>
                          <td class="t-right num">{{ line.in ? money(line.in) : '' }}</td>
                          <td class="t-right num">{{ line.out ? money(line.out) : '' }}</td>
                        </tr>
                      }
                      <tr class="total">
                        <td>{{ 'Total' | t }}</td>
                        <td class="t-right num">{{ money(r.cashFlow.in) }}</td>
                        <td class="t-right num">{{ money(r.cashFlow.out) }}</td>
                      </tr>
                      <tr class="total">
                        <td>{{ 'Difference' | t }}</td>
                        <td class="t-right num" colspan="2">{{ money(r.cashFlow.net) }}</td>
                      </tr>
                    </tbody>
                    @if (r.cashFlow.methods.length) {
                      <thead>
                        <tr>
                          <th>{{ 'By payment method' | t }}</th>
                          <th class="t-right">{{ 'In' | t }}</th>
                          <th class="t-right">{{ 'Out' | t }}</th>
                        </tr>
                      </thead>
                      <tbody>
                        @for (line of r.cashFlow.methods; track line.method) {
                          <tr>
                            <td>{{ methodLabel[line.method] | t }}</td>
                            <td class="t-right num">{{ line.in ? money(line.in) : '' }}</td>
                            <td class="t-right num">{{ line.out ? money(line.out) : '' }}</td>
                          </tr>
                        }
                      </tbody>
                    }
                  </table>
                </div>
              </div>
            </div>
          </div>
        </div>
      } @else if (loading()) {
        <div class="empty"><span>{{ 'Loading…' | t }}</span></div>
      }
    </div>
  `,
  styles: [
    `
      .report-bar { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 12px; margin-bottom: 18px; }
      .report-bar .controls { margin-bottom: 0; }
      .controls { display: flex; flex-wrap: wrap; align-items: center; gap: 12px; }
      .controls .input { width: 150px; }
      /* Let wide tables scroll inside their card on a phone instead of stretching the page. */
      .split > * { min-width: 0; }
      .statement .total td { font-weight: 700; border-top: 1px solid var(--line-2); }
      .cat-row { display: grid; gap: 5px; margin-bottom: 14px; }
      .cat-row a { color: inherit; text-decoration: underline; text-decoration-color: var(--line-2); text-underline-offset: 3px; }
      .cat-row .bar-track { display: block; }
      .cat-row .bar-fill { display: block; }
    `,
  ],
})
export class FinanceReportPanel {
  protected readonly api = inject(FinanceApi);
  private readonly auth = inject(AuthService);
  private readonly store = inject(Store);
  private readonly toast = inject(ToastService);

  protected readonly money = money;
  protected readonly groupLabel = FINANCE_GROUP_LABEL;
  protected readonly sourceLabel = FINANCE_CASH_SOURCE_LABEL;
  protected readonly methodLabel = FINANCE_METHOD_LABEL;
  protected readonly presets: { id: Preset; label: string }[] = [
    { id: 'month', label: 'This month' },
    { id: 'lastMonth', label: 'Last month' },
    { id: 'quarter', label: 'Last 3 months' },
    { id: 'year', label: 'This year' },
    { id: 'custom', label: 'Custom' },
  ];

  protected readonly preset = signal<Preset>('month');
  protected readonly from = signal('');
  protected readonly to = signal('');
  protected readonly allBranches = signal(false);
  protected readonly report = signal<FinanceReport | null>(null);
  protected readonly loading = signal(false);
  protected readonly exporting = signal(false);
  protected readonly error = signal('');
  protected readonly canCombineBranches = computed(() => this.auth.can(FinancePermissions.reports));
  protected readonly canView = this.api.can(FinancePermissions.view);

  protected readonly lines = computed(() => {
    const report = this.report();
    return report ? STATEMENT.filter((l) => !l.optional || report.statement[l.key] || report.previous[l.key]) : [];
  });

  private requestId = 0;

  constructor() {
    this.choose('month');
    effect(() => {
      this.api.branchId();
      const from = this.from();
      const to = this.to();
      const allBranches = this.allBranches();
      if (from && to) untracked(() => void this.load(from, to, allBranches));
    });
  }

  protected choose(preset: Preset): void {
    this.preset.set(preset);
    if (preset === 'custom') return;
    const now = new Date();
    const year = now.getFullYear();
    const month = now.getMonth();
    const [from, to] = {
      month: [new Date(year, month, 1), now],
      lastMonth: [new Date(year, month - 1, 1), new Date(year, month, 0)],
      quarter: [new Date(year, month - 2, 1), now],
      year: [new Date(year, 0, 1), now],
    }[preset];
    this.from.set(localDateKey(from));
    this.to.set(localDateKey(to));
  }

  private async load(from: string, to: string, allBranches: boolean): Promise<void> {
    const request = ++this.requestId;
    this.loading.set(true);
    try {
      const report = await this.api.report(from, to, allBranches);
      if (request !== this.requestId) return;
      this.report.set(report);
      this.error.set('');
    } catch (error) {
      if (request !== this.requestId) return;
      this.report.set(null);
      this.error.set(this.api.message(error));
    } finally {
      if (request === this.requestId) this.loading.set(false);
    }
  }

  protected rangeText(): string {
    return this.from() && this.to() ? `${financeDay(this.from())} – ${financeDay(this.to())}` : '';
  }

  protected before(amount: number): string {
    return translate('Before: {amount}', { amount: money(amount) });
  }

  protected percent(value: number | null): string {
    return value === null ? '—' : `${value}%`;
  }

  protected amount(line: StatementLine, statement: ProfitStatement): string {
    const value = statement[line.key];
    return line.minus && value ? `−${money(value)}` : money(value);
  }

  protected share(row: FinanceCategoryAmount, report: FinanceReport): number {
    const largest = Math.max(...report.expenses.map((e) => e.amount));
    return largest > 0 ? Math.max(0, (row.amount / largest) * 100) : 0;
  }

  protected stockRule(report: FinanceReport): string {
    if (report.stockCostMethod === 'MIXED') return 'Branches use different rules for stock cost.';
    return report.stockCostMethod === 'USAGE' ? 'This report counts what was used.' : 'This report counts what was bought.';
  }

  /* ---------------------------------------------------------------- */
  /* Export                                                            */
  /* ---------------------------------------------------------------- */

  private tables(report: FinanceReport, t: (text: string) => string, name: (row: FinanceCategoryAmount) => string) {
    const period = [t('This period (ETB)'), t('Period before (ETB)')];
    return [
      {
        title: t('How the profit was made'),
        head: ['', ...period],
        rows: this.lines().map((line) => [
          t(line.label),
          ...[report.statement, report.previous].map((s) => this.plain(line.minus ? -s[line.key] : s[line.key])),
        ]),
      },
      {
        title: t('Where the money went'),
        head: [t('Category'), ...period],
        rows: report.expenses.map((row) => [name(row), this.plain(row.amount), this.plain(row.previousAmount)]),
      },
      {
        title: t('Other income'),
        head: [t('Category'), ...period],
        rows: report.income.map((row) => [name(row), this.plain(row.amount), this.plain(row.previousAmount)]),
      },
      {
        title: t('Health of the business'),
        head: ['', t('Share of net sales')],
        rows: [
          [t('Food and drink cost'), this.percent(report.ratios.foodCost)],
          [t('Staff cost'), this.percent(report.ratios.labourCost)],
          [t('Food and staff together'), this.percent(report.ratios.primeCost)],
          [t('Gross margin'), this.percent(report.ratios.grossMargin)],
          [`${t('Sales needed to break even')} (ETB)`, report.ratios.breakEvenSales === null ? '—' : this.plain(report.ratios.breakEvenSales)],
        ],
      },
      {
        title: t('Money in and out'),
        head: ['', t('In'), t('Out')],
        rows: [
          ...report.cashFlow.lines.map((l) => [t(FINANCE_CASH_SOURCE_LABEL[l.source]), this.plain(l.in), this.plain(l.out)]),
          [t('Total'), this.plain(report.cashFlow.in), this.plain(report.cashFlow.out)],
        ],
      },
      {
        title: t('Right now'),
        head: ['', 'ETB'],
        rows: [
          [t('Expenses still to pay'), this.plain(report.position.unpaidExpenses)],
          [t('Of which overdue'), this.plain(report.position.overdueExpenses)],
          [t('Income still to collect'), this.plain(report.position.incomeToCollect)],
          [t('Tips owed to staff'), this.plain(report.position.tipsOwedToStaff)],
          [t('Value of stock on hand'), this.plain(report.position.stockValue)],
        ],
      },
    ].filter((table) => table.rows.length);
  }

  /** No thousands separators, so a spreadsheet reads the cells as numbers. */
  private plain(value: number): string {
    return (value || 0).toFixed(2);
  }

  private place(report: FinanceReport): string {
    const { restaurant, branch } = this.store.settings();
    return report.allBranches ? restaurant : `${restaurant}, ${branch}`;
  }

  protected exportCsv(): void {
    const report = this.report();
    if (!report) return;
    const cell = (value: string) => {
      // A name starting with = or @ would run as a formula when the file is opened.
      const safe = /^[=+@\t\r]/.test(value) || (value.startsWith('-') && isNaN(Number(value))) ? `'${value}` : value;
      return `"${safe.replaceAll('"', '""')}"`;
    };
    const lines = [[this.place(report)], [`${report.from} – ${report.to}`]];
    for (const table of this.tables(report, translate, (row) => this.api.name(row))) lines.push([], [table.title], table.head, ...table.rows);
    // The byte order mark makes Excel read Amharic correctly.
    const blob = new Blob(['\uFEFF' + lines.map((line) => line.map(cell).join(',')).join('\r\n')], { type: 'text/csv;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = `profit-${report.from}-${report.to}.csv`;
    link.click();
    setTimeout(() => URL.revokeObjectURL(url));
  }

  protected async exportPdf(): Promise<void> {
    const report = this.report();
    if (!report || this.exporting()) return;
    this.exporting.set(true);
    try {
      const { jsPDF } = await import('jspdf');
      const autoTable = (await import('jspdf-autotable')).default;
      const doc = new jsPDF({ unit: 'mm', format: 'a4' });
      const english = (key: string) => dateFromKey(key).toLocaleDateString('en-US', { day: 'numeric', month: 'short', year: 'numeric' });

      // jsPDF's built-in fonts cannot render Ge'ez script, so PDFs use English labels.
      doc.setFontSize(18);
      doc.setTextColor(32, 37, 43);
      doc.text('Profit report', 14, 18);
      doc.setFontSize(9);
      doc.setTextColor(120, 115, 108);
      doc.text(`${this.place(report)}  |  ${english(report.from)} - ${english(report.to)}`, 14, 25, { maxWidth: 182 });

      let y = 33;
      const number = (text: string) => (/^-?\d+\.\d{2}$/.test(text) ? money(Number(text)) : text);
      for (const table of this.tables(report, (text) => text, (row) => row.name)) {
        if (y > 260) {
          doc.addPage();
          y = 18;
        }
        doc.setFontSize(11);
        doc.setTextColor(32, 37, 43);
        doc.text(table.title, 14, y);
        autoTable(doc, {
          startY: y + 3,
          head: [table.head],
          body: table.rows.map((row) => row.map((text, i) => (i ? number(text) : text))),
          theme: 'grid',
          styles: { fontSize: 8, cellPadding: 1.8, textColor: [32, 37, 43] },
          headStyles: { fillColor: [228, 87, 46], textColor: 255, fontStyle: 'bold' },
          columnStyles: { 1: { halign: 'right' }, 2: { halign: 'right' } },
          margin: { left: 14, right: 14 },
        });
        y = (doc as unknown as { lastAutoTable: { finalY: number } }).lastAutoTable.finalY + 10;
      }
      doc.save(`profit-${report.from}-${report.to}.pdf`);
      this.toast.show(translate('Report exported'));
    } catch {
      this.toast.show(translate('Could not create the file. Please try again.'), 'error');
    } finally {
      this.exporting.set(false);
    }
  }
}
