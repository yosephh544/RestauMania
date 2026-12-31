import { Component, effect, HostListener, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  FINANCE_GROUP_LABEL,
  FinanceApi,
  FinanceCategory,
  FinanceEntryType,
  FinanceGroup,
  FinanceSettings,
  textOrNull,
} from '../../core/finance';
import { TranslatePipe, translate } from '../../core/i18n';
import { Store } from '../../core/store';
import { ToastService } from '../../core/toast.service';
import { BranchPicker, BranchTarget, CURRENT_BRANCH_ONLY } from '../../shared/branch-picker';
import { Icon } from '../../shared/icon';

interface CategoryDraft {
  id: string | null;
  name: string;
  nameAm: string;
  type: FinanceEntryType;
  group: FinanceGroup;
  sortOrder: number;
  isActive: boolean;
}

const GROUPS: Record<FinanceEntryType, FinanceGroup[]> = {
  EXPENSE: ['COSTOFGOODS', 'PAYROLL', 'OPERATING', 'TAXANDFINANCE', 'CASHONLY'],
  INCOME: ['OTHERINCOME', 'CASHONLY'],
};

@Component({
  selector: 'app-finance-setup',
  imports: [BranchPicker, FormsModule, Icon, TranslatePipe],
  template: `
    <div class="page">
      <div class="page-head">
        <div>
          <div class="eyebrow">{{ 'Finance' | t }}</div>
          <h1 class="page-title">{{ 'Finance setup' | t }}</h1>
          <p class="page-sub">{{ 'Choose your own categories and how profit is worked out.' | t }}</p>
        </div>
      </div>

      @if (error()) {
        <p class="error-text" role="alert" style="margin-bottom: 14px">{{ error() }}</p>
      }

      @if (settings(); as s) {
        <div class="card" style="margin-bottom: 18px">
          <div class="card-head">
            <div>
              <div class="card-title">{{ 'Profit rules' | t }}</div>
              <div class="card-sub">{{ 'These change past reports too.' | t }}</div>
            </div>
            <button class="btn btn-primary" type="button" [disabled]="saving()" (click)="saveSettings(s)"><app-icon name="check" /> {{ 'Save' | t }}</button>
          </div>
          <div class="card-pad stack">
            <app-branch-picker [(value)]="target" />
            @if (store.settings().inventoryAllowed) {
              <fieldset class="rule">
                <legend class="label">{{ 'Cost of stock from inventory' | t }}</legend>
                <label class="choice">
                  <input type="radio" name="stock" value="PURCHASES" [(ngModel)]="s.stockCostMethod" />
                  <span>
                    <strong class="small">{{ 'What was bought' | t }}</strong>
                    <span class="hint">{{ 'Every delivery counts on the day it arrives. Works without recipes.' | t }}</span>
                  </span>
                </label>
                <label class="choice">
                  <input type="radio" name="stock" value="USAGE" [(ngModel)]="s.stockCostMethod" />
                  <span>
                    <strong class="small">{{ 'What was used' | t }}</strong>
                    <span class="hint">{{ 'Counts ingredients as orders use them, plus waste and count corrections. More exact, but every dish needs a recipe.' | t }}</span>
                  </span>
                </label>
              </fieldset>
              <div class="divider"></div>
            }
            <div class="between">
              <span>
                <strong class="small">{{ 'Leave sales tax out of sales' | t }}</strong>
                <span class="hint" style="display: block">{{ 'Tax collected from customers is owed to the government, so it is not your income.' | t }}</span>
              </span>
              <button
                class="switch"
                type="button"
                role="switch"
                [attr.aria-checked]="s.deductSalesTax"
                [attr.aria-label]="'Leave sales tax out of sales' | t"
                [class.on]="s.deductSalesTax"
                (click)="s.deductSalesTax = !s.deductSalesTax"
              ><span></span></button>
            </div>
          </div>
        </div>
      }

      <div class="card">
        <div class="card-head">
          <div>
            <div class="card-title">{{ 'Categories' | t }}</div>
            <div class="card-sub">{{ 'Shared by every branch of the restaurant.' | t }}</div>
          </div>
          <button class="btn btn-secondary" type="button" (click)="openNew()"><app-icon name="plus" /> {{ 'Add category' | t }}</button>
        </div>
        <div class="table-wrap">
          <table class="table">
            <thead>
              <tr>
                <th>{{ 'Name' | t }}</th>
                <th>{{ 'Type' | t }}</th>
                <th>{{ 'Place in the report' | t }}</th>
                <th>{{ 'Status' | t }}</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (category of categories(); track category.id) {
                <tr>
                  <td><strong>{{ api.name(category) }}</strong></td>
                  <td>{{ (category.type === 'INCOME' ? 'Income' : 'Expense') | t }}</td>
                  <td>{{ groupLabel[category.group] | t }}</td>
                  <td>
                    <span [class]="'pill no-dot ' + (category.isActive ? 'pill-green' : 'pill-grey')">{{ (category.isActive ? 'Active' : 'Disabled') | t }}</span>
                  </td>
                  <td class="t-right">
                    <button class="btn btn-ghost btn-sm" type="button" [attr.aria-label]="'Edit' | t" [title]="'Edit' | t" (click)="openEdit(category)"><app-icon name="edit" /></button>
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
        <form class="modal" role="dialog" aria-modal="true" aria-labelledby="category-title" (click)="$event.stopPropagation()" (ngSubmit)="save(d)">
          <div class="modal-head">
            <h3 id="category-title">{{ (d.id ? 'Edit category' : 'Add category') | t }}</h3>
            <button class="modal-close" type="button" [attr.aria-label]="'Close' | t" (click)="close()"><app-icon name="x" /></button>
          </div>
          <div class="modal-body">
            <div class="stack">
              @if (formError()) {
                <p class="error-text" role="alert">{{ formError() }}</p>
              }
              <div class="seg">
                <button type="button" [class.active]="d.type === 'EXPENSE'" (click)="setType(d, 'EXPENSE')">{{ 'Expense' | t }}</button>
                <button type="button" [class.active]="d.type === 'INCOME'" (click)="setType(d, 'INCOME')">{{ 'Income' | t }}</button>
              </div>
              <div class="grid grid-2" style="gap: 12px">
                <div class="field">
                  <label class="label" for="cat-name">{{ 'Name' | t }}</label>
                  <input id="cat-name" name="name" class="input" maxlength="80" [(ngModel)]="d.name" />
                </div>
                <div class="field">
                  <label class="label" for="cat-name-am">{{ 'Amharic name (optional)' | t }}</label>
                  <input id="cat-name-am" name="nameAm" class="input" maxlength="80" [(ngModel)]="d.nameAm" />
                </div>
              </div>
              <div class="field">
                <label class="label" for="cat-group">{{ 'Place in the report' | t }}</label>
                <select id="cat-group" name="group" class="select" [(ngModel)]="d.group">
                  @for (group of groups[d.type]; track group) {
                    <option [ngValue]="group">{{ groupLabel[group] | t }}</option>
                  }
                </select>
                @if (d.group === 'CASHONLY') {
                  <span class="hint">{{ 'For money that is not profit or loss, such as loans, owner deposits and withdrawals. It shows in cash flow only.' | t }}</span>
                }
              </div>
              @if (d.id) {
                <label class="row small" style="gap: 8px">
                  <input type="checkbox" name="active" [(ngModel)]="d.isActive" /> {{ 'Active' | t }}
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
      .rule { border: 0; padding: 0; margin: 0; display: grid; gap: 10px; }
      .choice { display: flex; gap: 10px; align-items: flex-start; cursor: pointer; }
      .choice .hint { display: block; }
    `,
  ],
})
export class FinanceSetupPage {
  protected readonly api = inject(FinanceApi);
  protected readonly store = inject(Store);
  private readonly toast = inject(ToastService);

  protected readonly groups = GROUPS;
  protected readonly groupLabel = FINANCE_GROUP_LABEL;
  protected readonly categories = signal<FinanceCategory[]>([]);
  protected readonly settings = signal<FinanceSettings | null>(null);
  protected readonly target = signal<BranchTarget>(CURRENT_BRANCH_ONLY);
  protected readonly draft = signal<CategoryDraft | null>(null);
  protected readonly saving = signal(false);
  protected readonly error = signal('');
  protected readonly formError = signal('');

  constructor() {
    effect(() => {
      this.api.branchId();
      untracked(() => void this.load());
    });
  }

  private async load(): Promise<void> {
    try {
      const [categories, settings] = await Promise.all([this.api.categories(true), this.api.settings()]);
      this.categories.set(categories);
      this.settings.set(settings);
      this.error.set('');
    } catch (error) {
      this.error.set(this.api.message(error));
    }
  }

  protected async saveSettings(settings: FinanceSettings): Promise<void> {
    if (this.saving()) return;
    this.saving.set(true);
    try {
      this.settings.set(await this.api.saveSettings({ ...settings, ...this.target() }));
      this.error.set('');
      this.toast.show(translate('Finance settings saved'));
    } catch (error) {
      this.error.set(this.api.message(error));
    } finally {
      this.saving.set(false);
    }
  }

  protected setType(draft: CategoryDraft, type: FinanceEntryType): void {
    draft.type = type;
    if (!GROUPS[type].includes(draft.group)) draft.group = type === 'INCOME' ? 'OTHERINCOME' : 'OPERATING';
  }

  protected openNew(): void {
    this.formError.set('');
    const last = Math.max(0, ...this.categories().map((c) => c.sortOrder));
    this.draft.set({ id: null, name: '', nameAm: '', type: 'EXPENSE', group: 'OPERATING', sortOrder: last + 10, isActive: true });
  }

  protected openEdit(category: FinanceCategory): void {
    this.formError.set('');
    this.draft.set({ ...category, nameAm: category.nameAm ?? '' });
  }

  @HostListener('document:keydown.escape')
  protected close(): void {
    if (!this.saving()) this.draft.set(null);
  }

  protected async save(draft: CategoryDraft): Promise<void> {
    if (this.saving()) return;
    if (!draft.name.trim()) {
      this.formError.set(translate('Enter a name.'));
      return;
    }
    this.saving.set(true);
    try {
      await this.api.saveCategory(
        {
          name: draft.name.trim(),
          nameAm: textOrNull(draft.nameAm),
          type: draft.type,
          group: draft.group,
          sortOrder: draft.sortOrder,
          isActive: draft.isActive,
        },
        draft.id ?? undefined,
      );
      this.draft.set(null);
      this.categories.set(await this.api.categories(true));
      this.toast.show(translate('Category saved'));
    } catch (error) {
      this.formError.set(this.api.message(error));
    } finally {
      this.saving.set(false);
    }
  }
}
