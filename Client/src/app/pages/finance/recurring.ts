import { Component, computed, effect, HostListener, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  FINANCE_FREQUENCIES,
  FINANCE_FREQUENCY_LABEL,
  FINANCE_METHOD_LABEL,
  FINANCE_METHODS,
  FinanceApi,
  FinanceCategory,
  financeCategoryName,
  financeDay,
  FinanceFrequency,
  FinanceMethod,
  FinancePermissions,
  positiveAmount,
  RecurringBill,
  textOrNull,
} from '../../core/finance';
import { I18nService, TranslatePipe, translate } from '../../core/i18n';
import { localDateKey, money } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { ConfirmDialog } from '../../shared/confirm-dialog';
import { BranchPicker, BranchTarget, CURRENT_BRANCH_ONLY } from '../../shared/branch-picker';
import { Icon } from '../../shared/icon';

interface BillDraft {
  id: string | null;
  name: string;
  categoryId: string;
  party: string;
  amount: number | null;
  frequency: FinanceFrequency;
  nextDueDate: string;
  note: string;
  isActive: boolean;
}

interface RecordDraft {
  bill: RecurringBill;
  amount: number | null;
  isPaid: boolean;
  paidOn: string;
  paymentMethod: FinanceMethod;
  documentNumber: string;
}

@Component({
  selector: 'app-finance-recurring',
  imports: [BranchPicker, ConfirmDialog, FormsModule, Icon, RouterLink, TranslatePipe],
  template: `
    <div class="page">
      <div class="page-head">
        <div>
          <div class="eyebrow">{{ 'Finance' | t }}</div>
          <h1 class="page-title">{{ 'Recurring bills' | t }}</h1>
          <p class="page-sub">{{ 'Rent, internet and other bills that repeat. Nothing is counted until you record the real amount.' | t }}</p>
        </div>
        @if (canConfigure()) {
          <div class="head-actions">
            <button class="btn btn-primary" type="button" [disabled]="!categories().length" (click)="openNew()">
              <app-icon name="plus" /> {{ 'Add recurring bill' | t }}
            </button>
          </div>
        }
      </div>

      @if (categoriesLoaded() && !categories().length) {
        <p class="card card-pad" role="status" style="margin-bottom: 18px">
          {{ 'There are no categories yet. The owner adds them in Finance setup.' | t }}
          @if (canConfigure()) {
            <a routerLink="/finance/setup">{{ 'Finance setup' | t }}</a>
          }
        </p>
      }

      <div class="card">
        @if (error()) {
          <p class="error-text card-pad" role="alert">{{ error() }}</p>
        }
        <div class="table-wrap">
          <table class="table">
            <thead>
              <tr>
                <th>{{ 'Bill' | t }}</th>
                <th>{{ 'Repeats' | t }}</th>
                <th>{{ 'Next due' | t }}</th>
                <th class="t-right">{{ 'Usual amount (ETB)' | t }}</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (bill of bills(); track bill.id) {
                <tr>
                  <td>
                    <strong>{{ bill.name }}</strong>
                    <div class="tiny muted">{{ categoryName(bill) }}{{ bill.party ? ' · ' + bill.party : '' }}</div>
                  </td>
                  <td>{{ frequencyLabel[bill.frequency] | t }}</td>
                  <td>
                    @if (bill.isActive) {
                      {{ day(bill.nextDueDate) }}
                      @if (bill.isDue) {
                        <span class="pill no-dot pill-amber" style="margin-left: 6px">{{ 'Due' | t }}</span>
                      }
                    } @else {
                      <span class="pill no-dot pill-grey">{{ 'Paused' | t }}</span>
                    }
                  </td>
                  <td class="t-right num">{{ money(bill.amount) }}</td>
                  <td class="t-right" style="white-space: nowrap">
                    @if (bill.isActive && canRecord()) {
                      <button [class]="'btn btn-sm ' + (bill.isDue ? 'btn-primary' : 'btn-secondary')" type="button" (click)="openRecord(bill)">{{ 'Record bill' | t }}</button>
                      <button class="btn btn-ghost btn-sm" type="button" (click)="skipping.set(bill)">{{ 'Skip' | t }}</button>
                    }
                    @if (canConfigure()) {
                      <button class="btn btn-ghost btn-sm" type="button" [attr.aria-label]="'Edit' | t" [title]="'Edit' | t" (click)="openEdit(bill)">
                        <app-icon name="edit" />
                      </button>
                    }
                  </td>
                </tr>
              } @empty {
                <tr>
                  <td colspan="5">
                    <div class="empty">
                      @if (loading()) {
                        <span>{{ 'Loading…' | t }}</span>
                      } @else {
                        <app-icon name="retract" />
                        <strong>{{ 'No recurring bills yet' | t }}</strong>
                        <p>{{ 'Add bills that repeat so none is forgotten.' | t }}</p>
                      }
                    </div>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </div>
    </div>

    @if (draft(); as d) {
      <div class="modal-backdrop" (click)="close()">
        <form class="modal" role="dialog" aria-modal="true" aria-labelledby="bill-title" (click)="$event.stopPropagation()" (ngSubmit)="save(d)">
          <div class="modal-head">
            <h3 id="bill-title">{{ (d.id ? 'Edit recurring bill' : 'Add recurring bill') | t }}</h3>
            <button class="modal-close" type="button" [attr.aria-label]="'Close' | t" (click)="close()"><app-icon name="x" /></button>
          </div>
          <div class="modal-body">
            <div class="stack">
              @if (formError()) {
                <p class="error-text" role="alert">{{ formError() }}</p>
              }
              <div class="grid grid-2" style="gap: 12px">
                <div class="field">
                  <label class="label" for="bill-name">{{ 'Name' | t }}</label>
                  <input id="bill-name" name="name" class="input" maxlength="120" [(ngModel)]="d.name" required />
                </div>
                <div class="field">
                  <label class="label" for="bill-category">{{ 'Category' | t }}</label>
                  <select id="bill-category" name="category" class="select" [(ngModel)]="d.categoryId">
                    @for (category of draftCategories(d); track category.id) {
                      <option [ngValue]="category.id">{{ api.name(category) }}</option>
                    }
                  </select>
                </div>
                <div class="field">
                  <label class="label" for="bill-amount">{{ 'Usual amount (ETB)' | t }}</label>
                  <input id="bill-amount" name="amount" class="input" type="number" min="0" step="0.01" [(ngModel)]="d.amount" required max="99999999" />
                </div>
                <div class="field">
                  <label class="label" for="bill-party">{{ 'Paid to (optional)' | t }}</label>
                  <input id="bill-party" name="party" class="input" maxlength="120" [(ngModel)]="d.party" />
                </div>
                <div class="field">
                  <label class="label" for="bill-frequency">{{ 'Repeats' | t }}</label>
                  <select id="bill-frequency" name="frequency" class="select" [(ngModel)]="d.frequency">
                    @for (frequency of frequencies; track frequency) {
                      <option [ngValue]="frequency">{{ frequencyLabel[frequency] | t }}</option>
                    }
                  </select>
                </div>
                <div class="field">
                  <label class="label" for="bill-due">{{ 'Next due' | t }}</label>
                  <input id="bill-due" name="due" class="input" type="date" [(ngModel)]="d.nextDueDate" required />
                </div>
              </div>
              <div class="field">
                <label class="label" for="bill-note">{{ 'Note (optional)' | t }}</label>
                <input id="bill-note" name="note" class="input" maxlength="500" [(ngModel)]="d.note" />
              </div>
              @if (d.id) {
                <label class="row small" style="gap: 8px">
                  <input type="checkbox" name="active" [(ngModel)]="d.isActive" /> {{ 'Active' | t }}
                </label>
              }
              <app-branch-picker [(value)]="target" />
              @if (d.id && (target().allBranches || target().branchIds.length)) {
                <p class="hint">{{ 'Branches that already have this bill keep their own next due date.' | t }}</p>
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

    @if (recording(); as r) {
      <div class="modal-backdrop" (click)="close()">
        <form class="modal" style="max-width: 480px" role="dialog" aria-modal="true" aria-labelledby="record-title" (click)="$event.stopPropagation()" (ngSubmit)="record(r)">
          <div class="modal-head">
            <div>
              <h3 id="record-title">{{ r.bill.name }}</h3>
              <p>{{ 'Due {date}' | t: { date: day(r.bill.nextDueDate) } }}</p>
            </div>
            <button class="modal-close" type="button" [attr.aria-label]="'Close' | t" (click)="close()"><app-icon name="x" /></button>
          </div>
          <div class="modal-body">
            <div class="stack">
              @if (formError()) {
                <p class="error-text" role="alert">{{ formError() }}</p>
              }
              <div class="field">
                <label class="label" for="record-amount">{{ 'Amount on this bill (ETB)' | t }}</label>
                <input id="record-amount" name="amount" class="input" type="number" min="0" step="0.01" [(ngModel)]="r.amount" required max="99999999" />
              </div>
              <div class="seg">
                <button type="button" [class.active]="r.isPaid" (click)="r.isPaid = true">{{ 'Already paid' | t }}</button>
                <button type="button" [class.active]="!r.isPaid" (click)="r.isPaid = false">{{ 'Pay later' | t }}</button>
              </div>
              @if (r.isPaid) {
                <div class="grid grid-2" style="gap: 12px">
                  <div class="field">
                    <label class="label" for="record-method">{{ 'Payment method' | t }}</label>
                    <select id="record-method" name="method" class="select" [(ngModel)]="r.paymentMethod">
                      @for (method of methods; track method) {
                        <option [ngValue]="method">{{ methodLabel[method] | t }}</option>
                      }
                    </select>
                  </div>
                  <div class="field">
                    <label class="label" for="record-date">{{ 'Payment date' | t }}</label>
                    <input id="record-date" name="paidOn" class="input" type="date" [max]="today" [(ngModel)]="r.paidOn" required />
                  </div>
                </div>
              }
              <div class="field">
                <label class="label" for="record-doc">{{ 'Receipt or invoice number (optional)' | t }}</label>
                <input id="record-doc" name="document" class="input" maxlength="60" [(ngModel)]="r.documentNumber" />
              </div>
            </div>
          </div>
          <div class="modal-foot">
            <button class="btn btn-ghost" type="button" (click)="close()">{{ 'Cancel' | t }}</button>
            <button class="btn btn-primary" type="submit" [disabled]="saving()"><app-icon name="check" /> {{ (saving() ? 'Saving…' : 'Record bill') | t }}</button>
          </div>
        </form>
      </div>
    }

    @if (skipping(); as bill) {
      <app-confirm
        [title]="'Skip this bill?' | t"
        [message]="'{name} will not be recorded for {date}. The next due date moves forward.' | t: { name: bill.name, date: day(bill.nextDueDate) }"
        confirmLabel="Skip"
        (confirmed)="skip(bill)"
        (closed)="close()"
      />
    }
  `,
})
export class FinanceRecurringPage {
  protected readonly api = inject(FinanceApi);
  private readonly toast = inject(ToastService);
  private readonly i18n = inject(I18nService);

  protected readonly money = money;
  protected readonly day = financeDay;
  protected readonly methods = FINANCE_METHODS;
  protected readonly methodLabel = FINANCE_METHOD_LABEL;
  protected readonly frequencies = FINANCE_FREQUENCIES;
  protected readonly frequencyLabel = FINANCE_FREQUENCY_LABEL;
  protected readonly today = localDateKey(new Date());

  protected readonly bills = signal<RecurringBill[]>([]);
  protected readonly categories = signal<FinanceCategory[]>([]);
  protected readonly categoriesLoaded = signal(false);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal('');
  protected readonly formError = signal('');
  protected readonly target = signal<BranchTarget>(CURRENT_BRANCH_ONLY);
  protected readonly draft = signal<BillDraft | null>(null);
  protected readonly recording = signal<RecordDraft | null>(null);
  protected readonly skipping = signal<RecurringBill | null>(null);
  protected readonly canRecord = computed(() => this.api.can(FinancePermissions.record));
  protected readonly canConfigure = computed(() => this.api.can(FinancePermissions.configure));

  constructor() {
    effect(() => {
      this.api.branchId();
      untracked(() => void this.load());
    });
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    try {
      const [bills, categories] = await Promise.all([this.api.recurring(), this.api.categories(true)]);
      this.bills.set(bills);
      this.categories.set(categories.filter((c) => c.type === 'EXPENSE'));
      this.categoriesLoaded.set(true);
      this.error.set('');
    } catch (error) {
      this.bills.set([]);
      this.error.set(this.api.message(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected categoryName(bill: RecurringBill): string {
    return financeCategoryName(bill.categoryName, bill.categoryNameAm, this.i18n.lang());
  }

  protected draftCategories(draft: BillDraft): FinanceCategory[] {
    return this.categories().filter((c) => c.isActive || c.id === draft.categoryId);
  }

  protected openNew(): void {
    this.formError.set('');
    this.draft.set({
      id: null,
      name: '',
      categoryId: '',
      party: '',
      amount: null,
      frequency: 'MONTHLY',
      nextDueDate: this.today,
      note: '',
      isActive: true,
    });
  }

  protected openEdit(bill: RecurringBill): void {
    this.formError.set('');
    this.draft.set({ ...bill, party: bill.party ?? '', note: bill.note ?? '' });
  }

  protected openRecord(bill: RecurringBill): void {
    this.formError.set('');
    this.recording.set({
      bill,
      amount: bill.amount,
      isPaid: true,
      paidOn: this.today,
      paymentMethod: 'CASH',
      documentNumber: '',
    });
  }

  @HostListener('document:keydown.escape')
  protected close(): void {
    if (this.saving()) return;
    this.draft.set(null);
    this.recording.set(null);
    this.skipping.set(null);
  }

  protected async save(draft: BillDraft): Promise<void> {
    const problem =
      (!draft.name.trim() ? translate('Enter a name.') : null) ??
      (!draft.categoryId ? translate('Choose a category.') : null) ??
      positiveAmount(draft.amount) ??
      (!draft.nextDueDate ? translate('Choose a date.') : null);
    if (problem) {
      this.formError.set(problem);
      return;
    }
    await this.run(
      () =>
        this.api.saveRecurring(
          {
            name: draft.name.trim(),
            categoryId: draft.categoryId,
            party: textOrNull(draft.party),
            amount: Number(draft.amount),
            frequency: draft.frequency,
            nextDueDate: draft.nextDueDate,
            note: textOrNull(draft.note),
            isActive: draft.isActive,
            ...this.target(),
          },
          draft.id ?? undefined,
        ),
      'Recurring bill saved',
    );
  }

  protected async record(draft: RecordDraft): Promise<void> {
    const problem = positiveAmount(draft.amount) ?? (draft.isPaid && !draft.paidOn ? translate('Choose a date.') : null);
    if (problem) {
      this.formError.set(problem);
      return;
    }
    await this.run(
      () =>
        this.api.recordRecurring(draft.bill.id, {
          dueDate: draft.bill.nextDueDate,
          amount: Number(draft.amount),
          isPaid: draft.isPaid,
          paidOn: draft.isPaid ? draft.paidOn : null,
          paymentMethod: draft.isPaid ? draft.paymentMethod : null,
          documentNumber: textOrNull(draft.documentNumber),
        }),
      'Bill recorded',
    );
  }

  protected async skip(bill: RecurringBill): Promise<void> {
    await this.run(() => this.api.skipRecurring(bill.id, bill.nextDueDate), 'Bill skipped');
    // The confirm dialog has no error line of its own.
    if (this.formError()) {
      this.toast.show(this.formError(), 'error');
      this.close();
    }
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
      await this.load();
    } catch (error) {
      this.formError.set(this.api.message(error));
    } finally {
      this.saving.set(false);
    }
  }
}
