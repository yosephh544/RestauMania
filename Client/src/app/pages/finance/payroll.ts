import { Component, computed, effect, HostListener, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  FINANCE_METHOD_LABEL,
  FINANCE_METHODS,
  FINANCE_STATUS_LABEL,
  FINANCE_STATUS_PILL,
  FinanceApi,
  financeDay,
  FinanceEmployee,
  FinanceMethod,
  financeMonth,
  PayrollLine,
  PayrollMonth,
  textOrNull,
} from '../../core/finance';
import { TranslatePipe, translate } from '../../core/i18n';
import { isOptionalPhone } from '../../core/input-guard';
import { localDateKey, money } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { Icon } from '../../shared/icon';

/** A salary not yet recorded, with the adjustments typed so far. */
interface PayRow {
  line: PayrollLine;
  selected: boolean;
  bonus: number | null;
  deduction: number | null;
}

interface EmployeeDraft {
  id: string | null;
  fullName: string;
  jobTitle: string;
  phone: string;
  bankAccount: string;
  monthlySalary: number | null;
  isActive: boolean;
}

@Component({
  selector: 'app-finance-payroll',
  imports: [FormsModule, Icon, TranslatePipe],
  template: `
    <div class="page">
      <div class="page-head">
        <div>
          <div class="eyebrow">{{ 'Finance' | t }}</div>
          <h1 class="page-title">{{ 'Payroll' | t }}</h1>
          <p class="page-sub">{{ 'Monthly pay for everyone who works here, with or without a login.' | t }}</p>
        </div>
        <div class="head-actions">
          <div class="seg">
            <button type="button" [class.active]="view() === 'month'" (click)="view.set('month')">{{ 'Monthly pay' | t }}</button>
            <button type="button" [class.active]="view() === 'employees'" (click)="view.set('employees')">{{ 'Employees' | t }}</button>
          </div>
        </div>
      </div>

      @if (error()) {
        <p class="error-text" role="alert" style="margin-bottom: 14px">{{ error() }}</p>
      }

      @if (view() === 'month') {
        <div class="between month-bar">
          <div class="row" style="gap: 8px">
            <button class="btn btn-secondary btn-sm" type="button" [attr.aria-label]="'Previous month' | t" (click)="moveMonth(-1)"><app-icon name="arrow-left" /></button>
            <strong>{{ monthLabel(period()) }}</strong>
            <button class="btn btn-secondary btn-sm" type="button" [attr.aria-label]="'Next month' | t" [disabled]="period() >= currentMonth" (click)="moveMonth(1)"><app-icon name="chevron-right" /></button>
          </div>
        </div>

        <div class="grid grid-3" style="margin-bottom: 18px">
          <div class="stat-card">
            <div class="stat-label">{{ 'Total for the month' | t }}</div>
            <div class="stat-value">{{ money(month()?.total) }}</div>
          </div>
          <div class="stat-card">
            <div class="stat-label">{{ 'Paid' | t }}</div>
            <div class="stat-value">{{ money(month()?.paid) }}</div>
          </div>
          <div class="stat-card">
            <div class="stat-label">{{ 'Still to pay' | t }}</div>
            <div class="stat-value">{{ money(month()?.remaining) }}</div>
          </div>
        </div>

        <div class="card">
          <div class="table-wrap">
            <table class="table">
              <thead>
                <tr>
                  <th style="width: 36px"></th>
                  <th>{{ 'Employee' | t }}</th>
                  <th class="t-right">{{ 'Salary' | t }}</th>
                  <th class="t-right">{{ 'Bonus' | t }}</th>
                  <th class="t-right">{{ 'Deduction' | t }}</th>
                  <th class="t-right">{{ 'To pay (ETB)' | t }}</th>
                  <th>{{ 'Status' | t }}</th>
                </tr>
              </thead>
              <tbody>
                @for (row of rows(); track row.line.employeeId) {
                  <tr>
                    <td>
                      @if (!row.line.entryId) {
                        <input type="checkbox" [(ngModel)]="row.selected" [attr.aria-label]="'Pay {name}' | t: { name: row.line.fullName }" />
                      }
                    </td>
                    <td>
                      <strong>{{ row.line.fullName }}</strong>
                      <div class="tiny muted">{{ lineDetails(row.line) }}</div>
                    </td>
                    <td class="t-right num">{{ money(row.line.baseSalary) }}</td>
                    @if (row.line.entryId) {
                      <td class="t-right num">{{ money(row.line.bonus) }}</td>
                      <td class="t-right num">{{ money(row.line.deduction) }}</td>
                      <td class="t-right num"><strong>{{ money(row.line.netPay) }}</strong></td>
                    } @else {
                      <td class="t-right">
                        <input class="input t-right pay-input" type="number" min="0" step="0.01" [attr.aria-label]="'Bonus' | t" [(ngModel)]="row.bonus" />
                      </td>
                      <td class="t-right">
                        <input class="input t-right pay-input" type="number" min="0" step="0.01" [attr.aria-label]="'Deduction' | t" [(ngModel)]="row.deduction" />
                      </td>
                      <td class="t-right num"><strong>{{ money(net(row)) }}</strong></td>
                    }
                    <td>
                      <span [class]="'pill no-dot ' + statusPill[row.line.status]">{{ statusLabel[row.line.status] | t }}</span>
                      @if (row.line.paidOn) {
                        <div class="tiny muted">{{ day(row.line.paidOn) }}</div>
                      }
                    </td>
                  </tr>
                } @empty {
                  <tr>
                    <td colspan="7">
                      <div class="empty">
                        @if (loading()) {
                          <span>{{ 'Loading…' | t }}</span>
                        } @else {
                          <app-icon name="users" />
                          <strong>{{ 'No salaries for this month' | t }}</strong>
                          <p>{{ 'Add employees and their monthly salary first.' | t }}</p>
                          <button class="btn btn-secondary btn-sm" type="button" (click)="view.set('employees')">{{ 'Open employees' | t }}</button>
                        }
                      </div>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          @if (hasOpenRows()) {
            <div class="card-head pay-bar">
              <span class="small">{{ 'Selected: {count} · {amount} ETB' | t: { count: selected().length, amount: money(selectedTotal()) } }}</span>
              <div class="head-actions">
                <select class="select" [attr.aria-label]="'Payment method' | t" [(ngModel)]="method">
                  @for (option of methods; track option) {
                    <option [ngValue]="option">{{ methodLabel[option] | t }}</option>
                  }
                </select>
                <input class="input" style="width: 150px" type="date" [max]="today" [attr.aria-label]="'Payment date' | t" [(ngModel)]="paidOn" />
                <button class="btn btn-secondary" type="button" [disabled]="saving() || !selected().length" (click)="pay(false)">{{ 'Record as unpaid' | t }}</button>
                <button class="btn btn-primary" type="button" [disabled]="saving() || !selected().length" (click)="pay(true)">
                  <app-icon name="check" /> {{ (saving() ? 'Saving…' : 'Record as paid') | t }}
                </button>
              </div>
            </div>
          }
        </div>
        <p class="hint" style="margin-top: 10px">
          {{ 'Enter income tax or pension you hold back as a deduction. The system does not calculate them. To correct a recorded salary, void it under Expenses & income and record it again.' | t }}
        </p>
      } @else {
        <div class="card">
          <div class="card-head" style="justify-content: flex-end; gap: 8px">
            <button class="btn btn-secondary" type="button" [disabled]="saving()" (click)="importStaff()"><app-icon name="users" /> {{ 'Add from staff accounts' | t }}</button>
            <button class="btn btn-primary" type="button" (click)="openNew()"><app-icon name="plus" /> {{ 'Add employee' | t }}</button>
          </div>
          <div class="table-wrap">
            <table class="table">
              <thead>
                <tr>
                  <th>{{ 'Employee' | t }}</th>
                  <th>{{ 'Phone' | t }}</th>
                  <th>{{ 'Bank account' | t }}</th>
                  <th class="t-right">{{ 'Monthly salary (ETB)' | t }}</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                @for (employee of employees(); track employee.id) {
                  <tr>
                    <td>
                      <strong>{{ employee.fullName }}</strong>
                      @if (!employee.isActive) {
                        <span class="pill no-dot pill-grey" style="margin-left: 6px">{{ 'Left' | t }}</span>
                      }
                      <div class="tiny muted">{{ employee.jobTitle || '—' }}</div>
                    </td>
                    <td>{{ employee.phone || '—' }}</td>
                    <td class="mono">{{ employee.bankAccount || '—' }}</td>
                    <td class="t-right num">
                      @if (employee.monthlySalary > 0) {
                        {{ money(employee.monthlySalary) }}
                      } @else {
                        <span class="pill no-dot pill-amber">{{ 'Salary not set' | t }}</span>
                      }
                    </td>
                    <td class="t-right">
                      <button class="btn btn-ghost btn-sm" type="button" [attr.aria-label]="'Edit' | t" [title]="'Edit' | t" (click)="openEdit(employee)"><app-icon name="edit" /></button>
                    </td>
                  </tr>
                } @empty {
                  <tr>
                    <td colspan="5">
                      <div class="empty">
                        @if (loading()) {
                          <span>{{ 'Loading…' | t }}</span>
                        } @else {
                          <app-icon name="users" />
                          <strong>{{ 'No employees yet' | t }}</strong>
                          <p>{{ 'Bring in your staff accounts, then add cleaners, guards and others by hand.' | t }}</p>
                        }
                      </div>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </div>
      }
    </div>

    @if (draft(); as d) {
      <div class="modal-backdrop" (click)="close()">
        <form class="modal" role="dialog" aria-modal="true" aria-labelledby="employee-title" (click)="$event.stopPropagation()" (ngSubmit)="save(d)">
          <div class="modal-head">
            <h3 id="employee-title">{{ (d.id ? 'Edit employee' : 'Add employee') | t }}</h3>
            <button class="modal-close" type="button" [attr.aria-label]="'Close' | t" (click)="close()"><app-icon name="x" /></button>
          </div>
          <div class="modal-body">
            <div class="stack">
              @if (formError()) {
                <p class="error-text" role="alert">{{ formError() }}</p>
              }
              <div class="grid grid-2" style="gap: 12px">
                <div class="field">
                  <label class="label" for="emp-name">{{ 'Full name' | t }}</label>
                  <input id="emp-name" name="name" class="input" maxlength="120" [(ngModel)]="d.fullName" required autocomplete="name" />
                </div>
                <div class="field">
                  <label class="label" for="emp-job">{{ 'Job title' | t }}</label>
                  <input id="emp-job" name="job" class="input" maxlength="80" [(ngModel)]="d.jobTitle" />
                </div>
                <div class="field">
                  <label class="label" for="emp-salary">{{ 'Monthly salary (ETB)' | t }}</label>
                  <input id="emp-salary" name="salary" class="input" type="number" min="0" step="0.01" [(ngModel)]="d.monthlySalary" />
                </div>
                <div class="field">
                  <label class="label" for="emp-phone">{{ 'Phone (optional)' | t }}</label>
                  <input id="emp-phone" name="phone" class="input" maxlength="13" [(ngModel)]="d.phone" type="tel" inputmode="tel" minlength="9" data-format="phone" pattern="\+?[0-9]{9,12}" autocomplete="tel" />
                </div>
              </div>
              <div class="field">
                <label class="label" for="emp-bank">{{ 'Bank account (optional)' | t }}</label>
                <input id="emp-bank" name="bank" class="input" maxlength="40" [(ngModel)]="d.bankAccount" spellcheck="false" autocomplete="off" />
              </div>
              @if (d.id) {
                <label class="row small" style="gap: 8px">
                  <input type="checkbox" name="active" [(ngModel)]="d.isActive" /> {{ 'Still works here' | t }}
                </label>
              }
            </div>
          </div>
          <div class="modal-foot">
            <button class="btn btn-ghost" type="button" (click)="close()">{{ 'Cancel' | t }}</button>
            <button class="btn btn-primary" type="submit" [disabled]="saving()"><app-icon name="check" /> {{ (saving() ? 'Saving…' : 'Save') | t }}</button>
          </div>
        </form>
      </div>
    }
  `,
  styles: [
    `
      .month-bar { margin-bottom: 14px; }
      .pay-input { width: 110px; margin-left: auto; }
      .pay-bar { border-top: 1px solid var(--line); justify-content: space-between; flex-wrap: wrap; gap: 10px; }
      .pay-bar .head-actions { flex-wrap: wrap; }
      .pay-bar .select { width: auto; }
    `,
  ],
})
export class FinancePayrollPage {
  private readonly api = inject(FinanceApi);
  private readonly toast = inject(ToastService);

  protected readonly money = money;
  protected readonly day = financeDay;
  protected readonly monthLabel = financeMonth;
  protected readonly methods = FINANCE_METHODS;
  protected readonly methodLabel = FINANCE_METHOD_LABEL;
  protected readonly statusLabel = FINANCE_STATUS_LABEL;
  protected readonly statusPill = FINANCE_STATUS_PILL;
  protected readonly today = localDateKey(new Date());
  protected readonly currentMonth = `${this.today.slice(0, 8)}01`;

  protected readonly view = signal<'month' | 'employees'>('month');
  protected readonly period = signal(this.currentMonth);
  protected readonly month = signal<PayrollMonth | null>(null);
  protected readonly rows = signal<PayRow[]>([]);
  protected readonly employees = signal<FinanceEmployee[]>([]);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal('');
  protected readonly formError = signal('');
  protected readonly draft = signal<EmployeeDraft | null>(null);
  protected readonly hasOpenRows = computed(() => this.rows().some((row) => !row.line.entryId));

  protected method: FinanceMethod = 'BANK';
  protected paidOn = this.today;

  private requestId = 0;

  constructor() {
    effect(() => {
      this.api.branchId();
      this.period();
      untracked(() => void this.load());
    });
  }

  private async load(): Promise<void> {
    const request = ++this.requestId;
    this.loading.set(true);
    try {
      const [month, employees] = await Promise.all([this.api.payroll(this.period()), this.api.employees()]);
      if (request !== this.requestId) return;
      this.show(month);
      this.employees.set(employees);
      this.error.set('');
    } catch (error) {
      if (request !== this.requestId) return;
      this.month.set(null);
      this.rows.set([]);
      this.error.set(this.api.message(error));
    } finally {
      if (request === this.requestId) this.loading.set(false);
    }
  }

  private show(month: PayrollMonth): void {
    this.month.set(month);
    this.rows.set(month.lines.map((line) => ({ line, selected: !line.entryId, bonus: null, deduction: null })));
  }

  protected moveMonth(step: number): void {
    const [year, month] = this.period().split('-').map(Number);
    this.period.set(localDateKey(new Date(year, month - 1 + step, 1)));
  }

  protected lineDetails(line: PayrollLine): string {
    return [line.jobTitle, line.bankAccount, line.reference].filter(Boolean).join(' · ');
  }

  protected net(row: PayRow): number {
    return row.line.baseSalary + (Number(row.bonus) || 0) - (Number(row.deduction) || 0);
  }

  protected selected(): PayRow[] {
    return this.rows().filter((row) => !row.line.entryId && row.selected);
  }

  protected selectedTotal(): number {
    return this.selected().reduce((sum, row) => sum + this.net(row), 0);
  }

  protected async pay(isPaid: boolean): Promise<void> {
    if (this.saving()) return;
    if (isPaid && !this.paidOn) {
      this.error.set(translate('Choose a date.'));
      return;
    }
    this.saving.set(true);
    try {
      const month = await this.api.runPayroll({
        period: this.period(),
        isPaid,
        paidOn: isPaid ? this.paidOn : null,
        paymentMethod: isPaid ? this.method : null,
        lines: this.selected().map((row) => ({
          employeeId: row.line.employeeId,
          bonus: Number(row.bonus) || 0,
          deduction: Number(row.deduction) || 0,
          note: null,
        })),
      });
      this.show(month);
      this.error.set('');
      this.toast.show(translate('Salaries recorded'));
    } catch (error) {
      this.error.set(this.api.message(error));
    } finally {
      this.saving.set(false);
    }
  }

  protected async importStaff(): Promise<void> {
    if (this.saving()) return;
    this.saving.set(true);
    try {
      const added = await this.api.importEmployees();
      this.toast.show(
        added ? translate('{count} added. Now set their salaries.', { count: added }) : translate('Everyone is already on the list.'),
      );
      await this.load();
    } catch (error) {
      this.error.set(this.api.message(error));
    } finally {
      this.saving.set(false);
    }
  }

  protected openNew(): void {
    this.formError.set('');
    this.draft.set({ id: null, fullName: '', jobTitle: '', phone: '', bankAccount: '', monthlySalary: null, isActive: true });
  }

  protected openEdit(employee: FinanceEmployee): void {
    this.formError.set('');
    this.draft.set({
      id: employee.id,
      fullName: employee.fullName,
      jobTitle: employee.jobTitle ?? '',
      phone: employee.phone ?? '',
      bankAccount: employee.bankAccount ?? '',
      monthlySalary: employee.monthlySalary || null,
      isActive: employee.isActive,
    });
  }

  @HostListener('document:keydown.escape')
  protected close(): void {
    if (!this.saving()) this.draft.set(null);
  }

  protected async save(draft: EmployeeDraft): Promise<void> {
    if (this.saving()) return;
    if (!draft.fullName.trim()) {
      this.formError.set(translate('Enter a name.'));
      return;
    }
    if (!isOptionalPhone(draft.phone)) {
      this.formError.set(translate('Enter a valid phone number, or leave it blank.'));
      return;
    }
    this.saving.set(true);
    try {
      await this.api.saveEmployee(
        {
          fullName: draft.fullName.trim(),
          jobTitle: textOrNull(draft.jobTitle),
          phone: textOrNull(draft.phone),
          bankAccount: textOrNull(draft.bankAccount),
          monthlySalary: Number(draft.monthlySalary) || 0,
          isActive: draft.isActive,
        },
        draft.id ?? undefined,
      );
      this.draft.set(null);
      this.toast.show(translate('Employee saved'));
      await this.load();
    } catch (error) {
      this.formError.set(this.api.message(error));
    } finally {
      this.saving.set(false);
    }
  }
}
