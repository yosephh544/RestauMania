import { Component, computed, effect, HostListener, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { PaginationMeta } from '../../core/api.service';
import {
  FINANCE_GROUP_LABEL,
  FINANCE_METHOD_LABEL,
  FINANCE_METHODS,
  FINANCE_STATUS_LABEL,
  FINANCE_STATUS_PILL,
  FinanceApi,
  FinanceCategory,
  financeCategoryName,
  financeDay,
  FinanceEntry,
  FinanceEntryFilter,
  FinanceEntryTotals,
  FinanceEntryType,
  FinanceMethod,
  FinancePermissions,
  positiveAmount,
  textOrNull,
} from '../../core/finance';
import { I18nService, TranslatePipe, translate } from '../../core/i18n';
import { localDateKey, money } from '../../core/models';
import { Store } from '../../core/store';
import { ToastService } from '../../core/toast.service';
import { Icon } from '../../shared/icon';

interface EntryDraft {
  id: string | null;
  type: FinanceEntryType;
  categoryId: string;
  description: string;
  party: string;
  amount: number | null;
  entryDate: string;
  isPaid: boolean;
  paidOn: string;
  paymentMethod: FinanceMethod;
  dueDate: string;
  documentNumber: string;
  note: string;
}

const SEARCH_DEBOUNCE_MS = 250;

@Component({
  selector: 'app-finance-entries',
  imports: [FormsModule, Icon, RouterLink, TranslatePipe],
  template: `
    <div class="page">
      <div class="page-head">
        <div>
          <div class="eyebrow">{{ 'Finance' | t }}</div>
          <h1 class="page-title">{{ 'Expenses & income' | t }}</h1>
          <p class="page-sub">{{ 'Money spent and earned outside customer orders.' | t }}</p>
        </div>
        @if (canRecord()) {
          <div class="head-actions">
            <button class="btn btn-secondary" type="button" [disabled]="!categories().length" (click)="openNew('INCOME')">
              <app-icon name="plus" /> {{ 'Add income' | t }}
            </button>
            <button class="btn btn-primary" type="button" [disabled]="!categories().length" (click)="openNew('EXPENSE')">
              <app-icon name="plus" /> {{ 'Add expense' | t }}
            </button>
          </div>
        }
      </div>

      @if (categoriesLoaded() && !categories().length) {
        <p class="card card-pad" role="status" style="margin-bottom: 18px">
          {{ 'There are no categories yet. The owner adds them in Finance setup.' | t }}
          @if (canSetup()) {
            <a routerLink="/finance/setup">{{ 'Finance setup' | t }}</a>
          }
        </p>
      }

      <div class="grid grid-4" style="margin-bottom: 18px">
        <div class="stat-card">
          <div class="stat-label">{{ 'Expenses' | t }}</div>
          <div class="stat-value">{{ money(totals()?.expenses) }}</div>
          <div class="stat-foot">{{ 'Paid and unpaid, with owner withdrawals and loans' | t }}</div>
        </div>
        <div class="stat-card">
          <div class="stat-label">{{ 'Expenses still to pay' | t }}</div>
          <div class="stat-value">{{ money(totals()?.unpaidExpenses) }}</div>
          <div class="stat-foot">{{ 'Included in expenses' | t }}</div>
        </div>
        <div class="stat-card">
          <div class="stat-label">{{ 'Other income' | t }}</div>
          <div class="stat-value">{{ money(totals()?.income) }}</div>
          <div class="stat-foot">{{ 'Customer orders are counted separately' | t }}</div>
        </div>
        <div class="stat-card">
          <div class="stat-label">{{ 'Income still to collect' | t }}</div>
          <div class="stat-value">{{ money(totals()?.unpaidIncome) }}</div>
          <div class="stat-foot">{{ 'Included in other income' | t }}</div>
        </div>
      </div>

      <div class="card">
        <div class="card-head filters">
          <div class="search">
            <app-icon name="search" />
            <input
              type="search"
              [placeholder]="'Search description, supplier or receipt' | t"
              [attr.aria-label]="'Search description, supplier or receipt' | t"
              [ngModel]="filter.search"
              (ngModelChange)="onSearch($event)" maxlength="80" autocomplete="off" />
          </div>
          <select class="select" [attr.aria-label]="'Type' | t" [(ngModel)]="filter.type" (ngModelChange)="onTypeFilter()">
            <option value="">{{ 'Expenses and income' | t }}</option>
            <option value="EXPENSE">{{ 'Expenses' | t }}</option>
            <option value="INCOME">{{ 'Income' | t }}</option>
          </select>
          <select class="select" [attr.aria-label]="'Category' | t" [(ngModel)]="filter.categoryId" (ngModelChange)="reload(1)">
            <option value="">{{ 'All categories' | t }}</option>
            @for (category of filterCategories(); track category.id) {
              <option [ngValue]="category.id">{{ api.name(category) }}</option>
            }
          </select>
          <select class="select" [attr.aria-label]="'Status' | t" [(ngModel)]="filter.status" (ngModelChange)="reload(1)">
            <option value="">{{ 'Any status' | t }}</option>
            <option value="PAID">{{ 'Paid' | t }}</option>
            <option value="UNPAID">{{ 'Unpaid' | t }}</option>
            <option value="OVERDUE">{{ 'Overdue' | t }}</option>
            <option value="VOIDED">{{ 'Voided' | t }}</option>
          </select>
          <input class="input" type="date" [attr.aria-label]="'From date' | t" [(ngModel)]="filter.from" (ngModelChange)="reload(1)" />
          <input class="input" type="date" [attr.aria-label]="'To date' | t" [(ngModel)]="filter.to" (ngModelChange)="reload(1)" />
          @if (filtered()) {
            <button class="btn btn-ghost btn-sm" type="button" (click)="clearFilters()">{{ 'Clear filters' | t }}</button>
          }
        </div>

        @if (error()) {
          <p class="error-text card-pad" role="alert">{{ error() }}</p>
        }

        <div class="table-wrap">
          <table class="table">
            <thead>
              <tr>
                <th>{{ 'Date' | t }}</th>
                <th>{{ 'Description' | t }}</th>
                <th>{{ 'Category' | t }}</th>
                <th>{{ 'Status' | t }}</th>
                <th class="t-right">{{ 'Amount (ETB)' | t }}</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (row of entries(); track row.id) {
                <tr [class.voided]="row.status === 'VOIDED'">
                  <td class="nowrap">
                    {{ day(row.entryDate) }}
                    <div class="tiny muted mono">{{ row.reference }}</div>
                  </td>
                  <td>
                    <strong class="amount-text">{{ row.description }}</strong>
                    <div class="tiny muted">
                      {{ details(row) }}
                    </div>
                  </td>
                  <td>
                    {{ categoryName(row) }}
                    <div class="tiny muted">{{ groupLabel[row.categoryGroup] | t }}</div>
                  </td>
                  <td>
                    <span [class]="'pill no-dot ' + statusPill[row.status]">{{ statusLabel[row.status] | t }}</span>
                    @if (row.status !== 'VOIDED' && row.status !== 'PAID' && row.dueDate) {
                      <div class="tiny muted">{{ 'Due {date}' | t: { date: day(row.dueDate) } }}</div>
                    }
                    @if (row.paidOn && row.paymentMethod && row.status === 'PAID') {
                      <div class="tiny muted">{{ methodLabel[row.paymentMethod] | t }} · {{ day(row.paidOn) }}</div>
                    }
                  </td>
                  <td class="t-right num nowrap">
                    <strong class="amount-text">{{ row.type === 'INCOME' ? '+' : '−' }}{{ money(row.amount) }}</strong>
                  </td>
                  <td class="t-right nowrap">
                    @if (canRecord() && row.status !== 'VOIDED') {
                      @if (row.status !== 'PAID') {
                        <button class="btn btn-secondary btn-sm" type="button" (click)="openSettle(row)">
                          {{ (row.type === 'INCOME' ? 'Mark received' : 'Mark paid') | t }}
                        </button>
                      }
                      @if (!row.employeeId) {
                        <button class="btn btn-ghost btn-sm" type="button" [attr.aria-label]="'Edit' | t" [title]="'Edit' | t" (click)="openEdit(row)">
                          <app-icon name="edit" />
                        </button>
                      }
                      <button class="btn btn-ghost btn-sm" type="button" [attr.aria-label]="'Void' | t" [title]="'Void' | t" (click)="openVoid(row)">
                        <app-icon name="trash" />
                      </button>
                    }
                  </td>
                </tr>
              } @empty {
                <tr>
                  <td colspan="6">
                    <div class="empty">
                      @if (loading()) {
                        <span>{{ 'Loading…' | t }}</span>
                      } @else if (filtered()) {
                        <strong>{{ 'Nothing matches these filters' | t }}</strong>
                        <button class="btn btn-secondary btn-sm" type="button" (click)="clearFilters()">{{ 'Clear filters' | t }}</button>
                      } @else {
                        <app-icon name="wallet" />
                        <strong>{{ 'Nothing recorded yet' | t }}</strong>
                        <p>{{ 'Add the first expense, such as rent or the electricity bill.' | t }}</p>
                      }
                    </div>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>

        @if (meta(); as page) {
          @if (page.totalPages > 1) {
            <div class="card-head pager">
              <span class="tiny muted">{{ '{count} entries' | t: { count: page.totalCount } }}</span>
              <div class="head-actions">
                <button class="btn btn-ghost btn-sm" type="button" [disabled]="!page.hasPreviousPage" (click)="reload(page.page - 1)">{{ 'Previous' | t }}</button>
                <span class="tiny muted">{{ page.page }} / {{ page.totalPages }}</span>
                <button class="btn btn-ghost btn-sm" type="button" [disabled]="!page.hasNextPage" (click)="reload(page.page + 1)">{{ 'Next' | t }}</button>
              </div>
            </div>
          }
        }
      </div>
    </div>

    @if (draft(); as d) {
      <div class="modal-backdrop" (click)="close()">
        <form class="modal" role="dialog" aria-modal="true" aria-labelledby="entry-title" (click)="$event.stopPropagation()" (ngSubmit)="save(d)">
          <div class="modal-head">
            <div>
              <h3 id="entry-title">{{ draftTitle(d) | t }}</h3>
              @if (d.type === 'EXPENSE' && store.settings().inventoryAllowed) {
                <p>{{ 'Do not add stock you already recorded under Inventory purchases. It is counted automatically.' | t }}</p>
              }
            </div>
            <button class="modal-close" type="button" [attr.aria-label]="'Close' | t" (click)="close()"><app-icon name="x" /></button>
          </div>
          <div class="modal-body">
            <div class="stack">
              @if (formError()) {
                <p class="error-text" role="alert">{{ formError() }}</p>
              }
              <div class="grid grid-2" style="gap: 12px">
                <div class="field">
                  <label class="label" for="entry-category">{{ 'Category' | t }}</label>
                  <select id="entry-category" name="category" class="select" [(ngModel)]="d.categoryId">
                    @for (group of draftGroups(d); track group.label) {
                      <optgroup [label]="group.label | t">
                        @for (category of group.categories; track category.id) {
                          <option [ngValue]="category.id">{{ api.name(category) }}</option>
                        }
                      </optgroup>
                    }
                  </select>
                </div>
                <div class="field">
                  <label class="label" for="entry-amount">{{ 'Amount (ETB)' | t }}</label>
                  <input id="entry-amount" name="amount" class="input" type="number" min="0" step="0.01" inputmode="decimal" [(ngModel)]="d.amount" max="99999999" />
                </div>
                <div class="field">
                  <label class="label" for="entry-date">{{ 'Date it belongs to' | t }}</label>
                  <input id="entry-date" name="entryDate" class="input" type="date" [(ngModel)]="d.entryDate" />
                </div>
                <div class="field">
                  <label class="label" for="entry-party">{{ (d.type === 'INCOME' ? 'Received from (optional)' : 'Paid to (optional)') | t }}</label>
                  <input id="entry-party" name="party" class="input" maxlength="120" [(ngModel)]="d.party" />
                </div>
              </div>
              <div class="field">
                <label class="label" for="entry-description">{{ 'Description (optional)' | t }}</label>
                <input id="entry-description" name="description" class="input" maxlength="200" [(ngModel)]="d.description" />
              </div>

              <div class="seg">
                <button type="button" [class.active]="d.isPaid" (click)="d.isPaid = true">{{ (d.type === 'INCOME' ? 'Already received' : 'Already paid') | t }}</button>
                <button type="button" [class.active]="!d.isPaid" (click)="d.isPaid = false">{{ (d.type === 'INCOME' ? 'Collect later' : 'Pay later') | t }}</button>
              </div>

              <div class="grid grid-2" style="gap: 12px">
                @if (d.isPaid) {
                  <div class="field">
                    <label class="label" for="entry-method">{{ 'Payment method' | t }}</label>
                    <select id="entry-method" name="method" class="select" [(ngModel)]="d.paymentMethod">
                      @for (method of methods; track method) {
                        <option [ngValue]="method">{{ methodLabel[method] | t }}</option>
                      }
                    </select>
                  </div>
                  <div class="field">
                    <label class="label" for="entry-paid">{{ 'Payment date' | t }}</label>
                    <input id="entry-paid" name="paidOn" class="input" type="date" [max]="today" [(ngModel)]="d.paidOn" />
                  </div>
                } @else {
                  <div class="field">
                    <label class="label" for="entry-due">{{ 'Due date (optional)' | t }}</label>
                    <input id="entry-due" name="dueDate" class="input" type="date" [(ngModel)]="d.dueDate" />
                  </div>
                }
                <div class="field">
                  <label class="label" for="entry-doc">{{ 'Receipt or invoice number (optional)' | t }}</label>
                  <input id="entry-doc" name="document" class="input" maxlength="60" [(ngModel)]="d.documentNumber" />
                </div>
                <div class="field">
                  <label class="label" for="entry-note">{{ 'Note (optional)' | t }}</label>
                  <input id="entry-note" name="note" class="input" maxlength="500" [(ngModel)]="d.note" />
                </div>
              </div>
            </div>
          </div>
          <div class="modal-foot">
            <button class="btn btn-ghost" type="button" (click)="close()">{{ 'Cancel' | t }}</button>
            <button class="btn btn-primary" type="submit" [disabled]="saving()">
              <app-icon name="check" /> {{ (saving() ? 'Saving…' : 'Save') | t }}
            </button>
          </div>
        </form>
      </div>
    }

    @if (settling(); as row) {
      <div class="modal-backdrop" (click)="close()">
        <form class="modal" style="max-width: 430px" role="dialog" aria-modal="true" aria-labelledby="settle-title" (click)="$event.stopPropagation()" (ngSubmit)="settle(row)">
          <div class="modal-head">
            <div>
              <h3 id="settle-title">{{ (row.type === 'INCOME' ? 'Mark received' : 'Mark paid') | t }}</h3>
              <p>{{ row.description }} · {{ money(row.amount) }} ETB</p>
            </div>
            <button class="modal-close" type="button" [attr.aria-label]="'Close' | t" (click)="close()"><app-icon name="x" /></button>
          </div>
          <div class="modal-body">
            <div class="stack">
              @if (formError()) {
                <p class="error-text" role="alert">{{ formError() }}</p>
              }
              <div class="field">
                <label class="label" for="settle-method">{{ 'Payment method' | t }}</label>
                <select id="settle-method" name="method" class="select" [(ngModel)]="settleMethod">
                  @for (method of methods; track method) {
                    <option [ngValue]="method">{{ methodLabel[method] | t }}</option>
                  }
                </select>
              </div>
              <div class="field">
                <label class="label" for="settle-date">{{ 'Payment date' | t }}</label>
                <input id="settle-date" name="paidOn" class="input" type="date" [max]="today" [(ngModel)]="settleDate" />
              </div>
            </div>
          </div>
          <div class="modal-foot">
            <button class="btn btn-ghost" type="button" (click)="close()">{{ 'Cancel' | t }}</button>
            <button class="btn btn-primary" type="submit" [disabled]="saving()"><app-icon name="check" /> {{ (saving() ? 'Saving…' : 'Save') | t }}</button>
          </div>
        </form>
      </div>
    }

    @if (voiding(); as row) {
      <div class="modal-backdrop" (click)="close()">
        <form class="modal" style="max-width: 430px" role="dialog" aria-modal="true" aria-labelledby="void-title" (click)="$event.stopPropagation()" (ngSubmit)="voidEntry(row)">
          <div class="modal-head">
            <div>
              <h3 id="void-title">{{ 'Void this entry?' | t }}</h3>
              <p>{{ row.description }} · {{ money(row.amount) }} ETB</p>
              <p>{{ 'It stops counting in every report but stays in the records.' | t }}</p>
            </div>
            <button class="modal-close" type="button" [attr.aria-label]="'Close' | t" (click)="close()"><app-icon name="x" /></button>
          </div>
          <div class="modal-body">
            @if (formError()) {
              <p class="error-text" role="alert">{{ formError() }}</p>
            }
            <div class="field">
              <label class="label" for="void-reason">{{ 'Reason' | t }}</label>
              <input id="void-reason" name="reason" class="input" maxlength="300" [(ngModel)]="voidReason" />
            </div>
          </div>
          <div class="modal-foot">
            <button class="btn btn-ghost" type="button" (click)="close()">{{ 'Cancel' | t }}</button>
            <button class="btn btn-danger" type="submit" [disabled]="saving()">{{ 'Void entry' | t }}</button>
          </div>
        </form>
      </div>
    }
  `,
  styles: [
    `
      .filters { flex-wrap: wrap; gap: 8px; justify-content: flex-start; }
      .filters .select { width: auto; max-width: 190px; }
      .filters .input { width: 145px; }
      .pager { border-top: 1px solid var(--line); justify-content: space-between; }
      .nowrap { white-space: nowrap; }
      .voided { opacity: 0.6; }
      .voided .amount-text { text-decoration: line-through; }
    `,
  ],
})
export class FinanceEntriesPage {
  protected readonly api = inject(FinanceApi);
  protected readonly store = inject(Store);
  private readonly toast = inject(ToastService);
  private readonly i18n = inject(I18nService);

  protected readonly money = money;
  protected readonly day = financeDay;
  protected readonly methods = FINANCE_METHODS;
  protected readonly methodLabel = FINANCE_METHOD_LABEL;
  protected readonly groupLabel = FINANCE_GROUP_LABEL;
  protected readonly statusLabel = FINANCE_STATUS_LABEL;
  protected readonly statusPill = FINANCE_STATUS_PILL;
  protected readonly today = localDateKey(new Date());

  protected readonly entries = signal<FinanceEntry[]>([]);
  protected readonly meta = signal<PaginationMeta | null>(null);
  protected readonly totals = signal<FinanceEntryTotals | null>(null);
  protected readonly categories = signal<FinanceCategory[]>([]);
  protected readonly categoriesLoaded = signal(false);
  protected readonly canSetup = computed(() => this.api.can(FinancePermissions.configure));
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal('');
  protected readonly formError = signal('');
  protected readonly draft = signal<EntryDraft | null>(null);
  protected readonly settling = signal<FinanceEntry | null>(null);
  protected readonly voiding = signal<FinanceEntry | null>(null);
  protected readonly canRecord = computed(() => this.api.can(FinancePermissions.record));

  protected filter: FinanceEntryFilter = this.monthFilter();
  protected settleMethod: FinanceMethod = 'CASH';
  protected settleDate = this.today;
  protected voidReason = '';

  private searchTimer: ReturnType<typeof setTimeout> | null = null;
  private requestId = 0;

  constructor() {
    // The profit report links here with the category and period already chosen.
    const query = inject(ActivatedRoute).snapshot.queryParamMap;
    if (query.has('from')) {
      this.filter = {
        ...this.emptyFilter(),
        from: query.get('from') ?? '',
        to: query.get('to') ?? '',
        categoryId: query.get('categoryId') ?? '',
        status: (query.get('status') as FinanceEntryFilter['status']) ?? '',
      };
    }

    effect(() => {
      this.api.branchId();
      untracked(() => void this.load());
    });
  }

  private async load(): Promise<void> {
    try {
      this.categories.set(await this.api.categories(true));
      this.categoriesLoaded.set(true);
    } catch {
      this.categories.set([]);
    }
    await this.reload(1);
  }

  protected async reload(page: number): Promise<void> {
    const request = ++this.requestId;
    this.loading.set(true);
    try {
      const [list, totals] = await Promise.all([this.api.entries(this.filter, page), this.api.totals(this.filter)]);
      // A slower answer to an older filter must not replace the newer one.
      if (request !== this.requestId) return;
      this.entries.set(list.data);
      this.meta.set(list.pagination);
      this.totals.set(totals);
      this.error.set('');
    } catch (error) {
      if (request !== this.requestId) return;
      this.entries.set([]);
      this.meta.set(null);
      this.totals.set(null);
      this.error.set(this.api.message(error));
    } finally {
      if (request === this.requestId) this.loading.set(false);
    }
  }

  protected filterCategories(): FinanceCategory[] {
    return this.categories().filter((c) => !this.filter.type || c.type === this.filter.type);
  }

  protected onTypeFilter(): void {
    if (this.filter.categoryId && !this.filterCategories().some((c) => c.id === this.filter.categoryId)) this.filter.categoryId = '';
    void this.reload(1);
  }

  protected onSearch(value: string): void {
    this.filter.search = value;
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => void this.reload(1), SEARCH_DEBOUNCE_MS);
  }

  protected filtered(): boolean {
    return Object.values(this.filter).some((value) => !!value);
  }

  protected clearFilters(): void {
    this.filter = this.emptyFilter();
    void this.reload(1);
  }

  protected categoryName(row: FinanceEntry): string {
    return financeCategoryName(row.categoryName, row.categoryNameAm, this.i18n.lang());
  }

  protected details(row: FinanceEntry): string {
    return [row.party, row.documentNumber, row.recordedBy, row.status === 'VOIDED' ? row.voidReason : row.note].filter(Boolean).join(' · ');
  }

  protected draftTitle(draft: EntryDraft): string {
    if (draft.id) return draft.type === 'INCOME' ? 'Edit income' : 'Edit expense';
    return draft.type === 'INCOME' ? 'Add income' : 'Add expense';
  }

  protected draftGroups(draft: EntryDraft): { label: string; categories: FinanceCategory[] }[] {
    const groups = new Map<string, FinanceCategory[]>();
    for (const category of this.categories()) {
      if (category.type !== draft.type || (!category.isActive && category.id !== draft.categoryId)) continue;
      const label = FINANCE_GROUP_LABEL[category.group];
      groups.set(label, [...(groups.get(label) ?? []), category]);
    }
    return [...groups].map(([label, categories]) => ({ label, categories }));
  }

  protected openNew(type: FinanceEntryType): void {
    this.formError.set('');
    this.draft.set({
      id: null,
      type,
      categoryId: '',
      description: '',
      party: '',
      amount: null,
      entryDate: this.today,
      isPaid: true,
      paidOn: this.today,
      paymentMethod: 'CASH',
      dueDate: '',
      documentNumber: '',
      note: '',
    });
  }

  protected openEdit(row: FinanceEntry): void {
    this.formError.set('');
    this.draft.set({
      id: row.id,
      type: row.type,
      categoryId: row.categoryId,
      description: row.description,
      party: row.party ?? '',
      amount: row.amount,
      entryDate: row.entryDate,
      isPaid: !!row.paidOn,
      paidOn: row.paidOn ?? this.today,
      paymentMethod: row.paymentMethod ?? 'CASH',
      dueDate: row.dueDate ?? '',
      documentNumber: row.documentNumber ?? '',
      note: row.note ?? '',
    });
  }

  protected openSettle(row: FinanceEntry): void {
    this.formError.set('');
    this.settleMethod = 'CASH';
    this.settleDate = this.today;
    this.settling.set(row);
  }

  protected openVoid(row: FinanceEntry): void {
    this.formError.set('');
    this.voidReason = '';
    this.voiding.set(row);
  }

  @HostListener('document:keydown.escape')
  protected close(): void {
    if (this.saving()) return;
    this.draft.set(null);
    this.settling.set(null);
    this.voiding.set(null);
  }

  protected async save(draft: EntryDraft): Promise<void> {
    const problem =
      (!draft.categoryId ? translate('Choose a category.') : null) ??
      positiveAmount(draft.amount) ??
      (!draft.entryDate || (draft.isPaid && !draft.paidOn) ? translate('Choose a date.') : null);
    if (problem) {
      this.formError.set(problem);
      return;
    }

    await this.run(
      () =>
        this.api.saveEntry(
          {
            categoryId: draft.categoryId,
            description: textOrNull(draft.description),
            party: textOrNull(draft.party),
            amount: Number(draft.amount),
            entryDate: draft.entryDate,
            isPaid: draft.isPaid,
            paidOn: draft.isPaid ? draft.paidOn : null,
            paymentMethod: draft.isPaid ? draft.paymentMethod : null,
            dueDate: draft.isPaid ? null : draft.dueDate || null,
            documentNumber: textOrNull(draft.documentNumber),
            note: textOrNull(draft.note),
          },
          draft.id ?? undefined,
        ),
      draft.type === 'INCOME' ? 'Income saved' : 'Expense saved',
    );
  }

  protected settle(row: FinanceEntry): Promise<void> {
    if (!this.settleDate) {
      this.formError.set(translate('Choose a date.'));
      return Promise.resolve();
    }
    return this.run(() => this.api.settleEntry(row.id, this.settleDate, this.settleMethod), 'Payment recorded');
  }

  protected voidEntry(row: FinanceEntry): Promise<void> {
    const reason = this.voidReason.trim();
    if (!reason) {
      this.formError.set(translate('Enter a reason.'));
      return Promise.resolve();
    }
    return this.run(() => this.api.voidEntry(row.id, reason), 'Entry voided');
  }

  private async run(work: () => Promise<unknown>, done: string): Promise<void> {
    if (this.saving()) return;
    this.saving.set(true);
    this.formError.set('');
    try {
      await work();
      this.saving.set(false);
      this.close();
      this.toast.show(translate(done));
      await this.reload(this.meta()?.page ?? 1);
    } catch (error) {
      this.formError.set(this.api.message(error));
    } finally {
      this.saving.set(false);
    }
  }

  private emptyFilter(): FinanceEntryFilter {
    return { type: '', categoryId: '', status: '', from: '', to: '', search: '' };
  }

  /** Opens on this month so the totals answer "how much so far this month". */
  private monthFilter(): FinanceEntryFilter {
    return { ...this.emptyFilter(), from: `${this.today.slice(0, 8)}01` };
  }
}
