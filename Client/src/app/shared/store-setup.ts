import { Component, computed, effect, HostListener, inject, input, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { TranslatePipe, translate } from '../core/i18n';
import { InventoryStore, InventoryStoreSetup, money } from '../core/models';
import { Store } from '../core/store';
import { ToastService } from '../core/toast.service';
import { Icon } from './icon';

interface StoreDraft {
  id: string | null;
  name: string;
  allBranches: boolean;
  branchIds: string[];
  isActive: boolean;
}

/**
 * The restaurant's stores and how each branch uses them. Anyone granted store setup permission
 * changes it; everyone else sees the stores of their own branches.
 */
@Component({
  selector: 'app-store-setup',
  imports: [FormsModule, Icon, TranslatePipe],
  template: `
    <div class="card" style="margin-bottom: 18px">
      <div class="card-head">
        <div>
          <div class="card-title">{{ 'Stores' | t }}</div>
          <div class="card-sub">{{ 'Use one store for everything, one per branch, or one shared by several branches.' | t }}</div>
        </div>
        @if (setup()?.canEdit) {
          <button class="btn btn-primary" type="button" (click)="openNew()"><app-icon name="plus" /> {{ 'Add store' | t }}</button>
        }
      </div>
      <div class="table-wrap">
        <table class="table">
          <thead>
            <tr>
              <th>{{ 'Store' | t }}</th>
              <th>{{ 'Used by' | t }}</th>
              <th class="t-right">{{ 'Items in stock' | t }}</th>
              <th class="t-right">{{ 'Stock value' | t }}</th>
              <th>{{ 'Status' | t }}</th>
              @if (setup()?.canEdit) {
                <th></th>
              }
            </tr>
          </thead>
          <tbody>
            @for (row of setup()?.stores ?? []; track row.id) {
              <tr>
                <td><strong>{{ row.name }}</strong></td>
                <td>{{ usedBy(row) }}</td>
                <td class="t-right">{{ row.itemsInStock }}</td>
                <td class="t-right">{{ money(row.stockValue) }}</td>
                <td>
                  <span [class]="'pill no-dot ' + (row.isActive ? 'pill-green' : 'pill-grey')">{{ (row.isActive ? 'Active' : 'Inactive') | t }}</span>
                </td>
                @if (setup()?.canEdit) {
                  <td class="t-right">
                    <button class="btn btn-ghost btn-sm" type="button" [attr.aria-label]="('Edit' | t) + ' ' + row.name" (click)="openEdit(row)">{{ 'Edit' | t }}</button>
                  </td>
                }
              </tr>
            } @empty {
              <tr>
                <td [attr.colspan]="setup()?.canEdit ? 6 : 5">
                  <div class="empty">
                    @if (error()) {
                      <strong role="alert">{{ error() }}</strong>
                      <button class="btn btn-secondary btn-sm" type="button" (click)="load()">{{ 'Try again' | t }}</button>
                    } @else if (setup(); as current) {
                      <strong>{{ 'No stores yet' | t }}</strong>
                      <span>{{ (current.canEdit ? 'Add your first store to start keeping stock.' : 'Someone allowed to set up stores can add one for this branch.') | t }}</span>
                    } @else {
                      <span>{{ 'Loading…' | t }}</span>
                    }
                  </div>
                </td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    </div>

    @if (setup()?.stores?.length) {
      <div class="card">
        <div class="card-head">
          <div>
            <div class="card-title">{{ 'How each branch uses them' | t }}</div>
            <div class="card-sub">{{ 'Choose the same store twice when a branch has no separate kitchen store.' | t }}</div>
          </div>
        </div>
        <div class="table-wrap">
          <table class="table">
            <thead>
              <tr>
                <th>{{ 'Branch' | t }}</th>
                <th>{{ 'Orders take ingredients from' | t }}</th>
                <th>{{ 'Purchases go to' | t }}</th>
              </tr>
            </thead>
            <tbody>
              @for (branch of setup()?.branches ?? []; track branch.branchId) {
                <tr>
                  <td><strong>{{ branch.branchName }}</strong></td>
                  @if (!storesOf(branch.branchId).length) {
                    <td colspan="2" class="muted">{{ 'No store yet. Add one, or let this branch use an existing store.' | t }}</td>
                  } @else {
                    @for (use of uses; track use) {
                      <td>
                        @if (setup()?.canEdit) {
                          <select
                            #pick
                            class="select"
                            [attr.aria-label]="branch.branchName + ': ' + ((use === 'orderStoreId' ? 'Orders take ingredients from' : 'Purchases go to') | t)"
                            [disabled]="busy()"
                            (change)="assign(branch.branchId, use, pick.value)"
                          >
                            @for (option of storesOf(branch.branchId); track option.id) {
                              <option [value]="option.id" [selected]="option.id === branch[use]">{{ option.name }}</option>
                            }
                          </select>
                        } @else {
                          {{ storeName(branch[use]) }}
                        }
                      </td>
                    }
                  }
                </tr>
              }
            </tbody>
          </table>
        </div>
        @if (!setup()?.canEdit) {
          <div class="card-pad"><span class="hint">{{ 'You do not have permission to change stores.' | t }}</span></div>
        }
      </div>
    }

    @if (draft(); as form) {
      <div class="modal-backdrop" (click)="close()">
        <div class="modal" role="dialog" aria-modal="true" aria-labelledby="store-title" (click)="$event.stopPropagation()">
          <div class="modal-head">
            <h3 id="store-title">{{ (form.id ? 'Edit store' : 'Add store') | t }}</h3>
            <button class="modal-close" type="button" [attr.aria-label]="'Close' | t" (click)="close()"><app-icon name="x" /></button>
          </div>
          <div class="modal-body">
            <div class="stack">
              @if (draftError()) {
                <p class="error-text" role="alert">{{ draftError() }}</p>
              }
              <div class="field">
                <label class="label" for="store-name">{{ 'Store name' | t }}</label>
                <input id="store-name" class="input" maxlength="80" [(ngModel)]="form.name" [placeholder]="'Main store' | t" />
              </div>
              <div class="field">
                <label class="label" for="store-scope">{{ 'Used by' | t }}</label>
                <select id="store-scope" class="select" [(ngModel)]="form.allBranches">
                  <option [ngValue]="true">{{ 'All branches, including new ones' | t }}</option>
                  <option [ngValue]="false">{{ 'Selected branches' | t }}</option>
                </select>
                @if (!form.allBranches) {
                  <div class="choices" role="group" [attr.aria-label]="'Selected branches' | t">
                    @for (branch of setup()?.branches ?? []; track branch.branchId) {
                      <label class="row small">
                        <input type="checkbox" [checked]="form.branchIds.includes(branch.branchId)" (change)="toggle(form, branch.branchId)" />
                        {{ branch.branchName }}
                      </label>
                    }
                  </div>
                }
                <span class="hint">{{ 'Branches that use the same store share its stock.' | t }}</span>
              </div>
              @if (form.id) {
                <div class="between">
                  <span>
                    <strong class="small">{{ 'Active' | t }}</strong>
                    <span class="hint" style="display: block">{{ 'A store must be empty before it can be switched off.' | t }}</span>
                  </span>
                  <button class="switch" type="button" [attr.aria-label]="'Active' | t" [class.on]="form.isActive" [attr.aria-pressed]="form.isActive" (click)="form.isActive = !form.isActive"><span></span></button>
                </div>
              }
            </div>
          </div>
          <div class="modal-foot">
            <button class="btn btn-ghost" type="button" (click)="close()">{{ 'Cancel' | t }}</button>
            <button class="btn btn-primary" type="button" [disabled]="busy()" (click)="save(form)">
              <app-icon name="check" /> {{ (busy() ? 'Saving…' : 'Save store') | t }}
            </button>
          </div>
        </div>
      </div>
    }
  `,
  styles: [
    `
      .choices { display: flex; flex-wrap: wrap; gap: 8px 18px; padding: 6px 0; max-height: 180px; overflow-y: auto; }
      .choices label { gap: 8px; cursor: pointer; }
    `,
  ],
})
export class StoreSetup {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);
  private readonly store = inject(Store);
  private readonly toast = inject(ToastService);

  /** Set on the SuperAdmin's restaurant page; the signed-in restaurant is used when left out. */
  readonly restaurantId = input<string>();

  protected readonly uses = ['orderStoreId', 'purchaseStoreId'] as const;
  protected readonly money = money;
  protected readonly setup = signal<InventoryStoreSetup | null>(null);
  protected readonly error = signal('');
  protected readonly busy = signal(false);
  protected readonly draft = signal<StoreDraft | null>(null);
  protected readonly draftError = signal('');

  private readonly base = computed(() =>
    this.restaurantId() ? `/platform/restaurants/${this.restaurantId()}/stores` : '/inventory/stores',
  );

  constructor() {
    effect(() => {
      this.base();
      this.auth.branchId();
      untracked(() => void this.load());
    });
  }

  protected async load(): Promise<void> {
    const base = this.base();
    this.error.set('');
    try {
      const setup = await this.api.get<InventoryStoreSetup>(base);
      if (base === this.base()) this.setup.set(setup);
    } catch (error) {
      this.setup.set(null);
      this.error.set(this.api.message(error));
    }
  }

  protected storesOf(branchId: string): InventoryStore[] {
    return (this.setup()?.stores ?? []).filter((s) => s.isActive && (s.allBranches || s.branchIds.includes(branchId)));
  }

  protected storeName(id: string | null): string {
    return this.setup()?.stores.find((s) => s.id === id)?.name ?? '';
  }

  protected usedBy(row: InventoryStore): string {
    if (row.allBranches) return translate('All branches');
    return (this.setup()?.branches ?? [])
      .filter((b) => row.branchIds.includes(b.branchId))
      .map((b) => b.branchName)
      .join(', ');
  }

  protected openNew(): void {
    this.open({ id: null, name: '', allBranches: this.setup()?.branches.length === 1, branchIds: [], isActive: true });
  }

  protected openEdit(row: InventoryStore): void {
    this.open({ id: row.id, name: row.name, allBranches: row.allBranches, branchIds: [...row.branchIds], isActive: row.isActive });
  }

  protected toggle(form: StoreDraft, id: string): void {
    form.branchIds = form.branchIds.includes(id) ? form.branchIds.filter((b) => b !== id) : [...form.branchIds, id];
  }

  protected async save(form: StoreDraft): Promise<void> {
    if (this.busy()) return;
    if (form.name.trim().length < 2) {
      this.draftError.set(translate('Enter a store name.'));
      return;
    }
    if (!form.allBranches && !form.branchIds.length) {
      this.draftError.set(translate('Choose at least one branch.'));
      return;
    }

    const body = { name: form.name.trim(), allBranches: form.allBranches, branchIds: form.branchIds, isActive: form.isActive };
    const failure = await this.send(() =>
      form.id
        ? this.api.put<InventoryStoreSetup>(`${this.base()}/${form.id}`, body)
        : this.api.post<InventoryStoreSetup>(this.base(), body),
    );
    if (failure) {
      this.draftError.set(failure);
      return;
    }
    this.close();
    this.toast.show(translate('Store saved'));
  }

  protected async assign(branchId: string, use: 'orderStoreId' | 'purchaseStoreId', storeId: string): Promise<void> {
    const branch = this.setup()?.branches.find((b) => b.branchId === branchId);
    if (!branch) return;
    const body = { orderStoreId: branch.orderStoreId, purchaseStoreId: branch.purchaseStoreId, [use]: storeId };
    const failure = await this.send(() => this.api.put<InventoryStoreSetup>(`${this.base()}/branches/${branchId}`, body));
    if (failure) {
      this.toast.show(failure, 'error');
      // Puts the dropdown back to what is saved.
      await this.load();
      return;
    }
    this.toast.show(translate('Saved for {name}', { name: branch.branchName }));
  }

  protected close(): void {
    this.draft.set(null);
  }

  @HostListener('document:keydown.escape')
  protected onEscape(): void {
    this.close();
  }

  private open(draft: StoreDraft): void {
    this.draftError.set('');
    this.draft.set(draft);
  }

  /** Returns the error text, or an empty string when it worked. */
  private async send(call: () => Promise<InventoryStoreSetup>): Promise<string> {
    this.busy.set(true);
    try {
      this.setup.set(await call());
      // Stock, purchases and transfers offer these stores.
      if (!this.restaurantId()) void this.store.loadInventoryCatalogue();
      return '';
    } catch (error) {
      return this.api.message(error);
    } finally {
      this.busy.set(false);
    }
  }
}
