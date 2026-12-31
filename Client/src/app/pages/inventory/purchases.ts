import { Component, computed, HostListener, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, translate } from '../../core/i18n';
import {
  defaultUnitId,
  INVENTORY_PAGE_SIZE,
  INVENTORY_SEARCH_DEBOUNCE_MS,
  InventoryPermissions,
  receiptDay,
} from '../../core/inventory';
import { money, PurchaseLineInput } from '../../core/models';
import { Store } from '../../core/store';
import { ToastService } from '../../core/toast.service';
import { Icon } from '../../shared/icon';

interface PurchaseDraftLine {
  itemId: string;
  unitId: string;
  quantity: number | null;
  unitCost: number | null;
}

interface PurchaseDraft {
  locationId: string;
  receivedAt: string;
  note: string;
  lines: PurchaseDraftLine[];
}

@Component({
  selector: 'app-inventory-purchases',
  imports: [FormsModule, Icon, TranslatePipe],
  template: `
    <div class="page">
      <div class="page-head">
        <div>
          <div class="eyebrow">{{ 'Inventory' | t }}</div>
          <h1 class="page-title">{{ 'Purchases' | t }}</h1>
          <p class="page-sub">{{ 'Goods received into the store, with cost recorded per unit.' | t }}</p>
        </div>
        <div class="head-actions">
          <div class="search">
            <app-icon name="search" />
            <input
              type="search"
              [placeholder]="'Search purchases' | t"
              [attr.aria-label]="'Search purchases' | t"
              [ngModel]="search()"
              (ngModelChange)="onSearch($event)"
            />
          </div>
          <select class="select" [attr.aria-label]="'Filter by location' | t" [(ngModel)]="locationFilter" (ngModelChange)="reload(1)">
            <option value="">{{ 'All locations' | t }}</option>
            @for (location of store.inventoryLocations(); track location.id) {
              <option [ngValue]="location.id">{{ location.name }}</option>
            }
          </select>
          <input
            class="input"
            style="width: 150px"
            type="date"
            [attr.aria-label]="'Received from' | t"
            [(ngModel)]="from"
            (ngModelChange)="reload(1)"
          />
          <input
            class="input"
            style="width: 150px"
            type="date"
            [attr.aria-label]="'Received to' | t"
            [(ngModel)]="to"
            (ngModelChange)="reload(1)"
          />
          @if (hasFilters()) {
            <button class="btn btn-ghost btn-sm" type="button" (click)="clearFilters()">{{ 'Clear filters' | t }}</button>
          }
          @if (canPurchase()) {
            <button class="btn btn-primary" type="button" (click)="openNew()" [disabled]="!store.inventoryItems().length || !store.inventoryLocations().length">
              <app-icon name="plus" /> {{ 'New purchase' | t }}
            </button>
          }
        </div>
      </div>

      <div class="card">
        <div class="table-wrap">
          <table class="table">
            <thead>
              <tr>
                <th>{{ 'Reference' | t }}</th>
                <th>{{ 'Received' | t }}</th>
                <th>{{ 'Location' | t }}</th>
                <th class="t-right">{{ 'Items' | t }}</th>
                <th class="t-right">{{ 'Total' | t }}</th>
                <th>{{ 'Note' | t }}</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (row of purchases(); track row.id) {
                <tr>
                  <td class="mono">
                    {{ row.reference }}
                    @if (row.branchName && row.branchName !== branchName()) {
                      <div class="tiny muted">{{ row.branchName }}</div>
                    }
                  </td>
                  <td>{{ day(row.receivedAt) }}</td>
                  <td>{{ row.locationName }}</td>
                  <td class="t-right">{{ row.lines.length }}</td>
                  <td class="t-right"><strong>{{ money(row.totalCost) }}</strong></td>
                  <td class="tiny muted">{{ row.note || '—' }}</td>
                  <td class="t-right">
                    <button class="btn btn-ghost btn-sm" type="button" (click)="toggle(row.id)">
                      {{ expandedId() === row.id ? ('Hide' | t) : ('View' | t) }}
                    </button>
                  </td>
                </tr>
                @if (expandedId() === row.id) {
                  <tr>
                    <td colspan="7">
                      <table class="table">
                        <thead>
                          <tr>
                            <th>{{ 'Item' | t }}</th>
                            <th class="t-right">{{ 'Quantity' | t }}</th>
                            <th class="t-right">{{ 'Base quantity' | t }}</th>
                            <th class="t-right">{{ 'Unit cost' | t }}</th>
                            <th class="t-right">{{ 'Total' | t }}</th>
                          </tr>
                        </thead>
                        <tbody>
                          @for (line of row.lines; track $index) {
                            <tr>
                              <td>{{ line.itemName }}</td>
                              <td class="t-right">{{ line.quantity }} {{ line.unitCode }}</td>
                              <td class="t-right">{{ line.quantityInBase }} {{ line.baseUnitCode }}</td>
                              <td class="t-right">{{ money(line.unitCost) }}</td>
                              <td class="t-right">{{ money(line.lineTotal) }}</td>
                            </tr>
                          }
                        </tbody>
                      </table>
                    </td>
                  </tr>
                }
              } @empty {
                <tr>
                  <td colspan="7">
                    <div class="empty">
                      @if (hasFilters()) {
                        <strong>{{ 'No purchases match these filters' | t }}</strong>
                        <span>{{ 'Adjust the search, location or date range.' | t }}</span>
                        <button class="btn btn-secondary btn-sm" type="button" (click)="clearFilters()">
                          {{ 'Clear filters' | t }}
                        </button>
                      } @else {
                        <strong>{{ 'No purchases yet' | t }}</strong>
                        <span>{{ 'Record the first delivery to raise stock and set its cost.' | t }}</span>
                      }
                    </div>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        @if (meta(); as page) {
          @if (page.totalCount > 0) {
            <div class="card-head" style="border-top: 1px solid var(--line); justify-content: space-between">
              <span class="tiny muted">{{ page.totalCount }} {{ 'purchase receipts' | t }}</span>
              <div class="head-actions">
                <button class="btn btn-ghost btn-sm" type="button" [disabled]="!page.hasPreviousPage" (click)="reload(page.page - 1)">
                  {{ 'Previous' | t }}
                </button>
                <span class="tiny muted">{{ page.page }} / {{ page.totalPages }}</span>
                <button class="btn btn-ghost btn-sm" type="button" [disabled]="!page.hasNextPage" (click)="reload(page.page + 1)">
                  {{ 'Next' | t }}
                </button>
              </div>
            </div>
          }
        }
      </div>
    </div>

    @if (draftOpen()) {
      <div class="modal-backdrop" (click)="closeDraft()">
        <div class="modal wide" role="dialog" aria-modal="true" aria-labelledby="purchase-title" (click)="$event.stopPropagation()">
          <div class="modal-head">
            <div>
              <h3 id="purchase-title">{{ 'Record a purchase' | t }}</h3>
              <p>{{ "Quantities are converted to each item's base unit and averaged into its cost." | t }}</p>
            </div>
            <button class="modal-close" type="button" [attr.aria-label]="'Close' | t" (click)="closeDraft()">
              <app-icon name="x" />
            </button>
          </div>
          <div class="modal-body">
            <div class="stack">
              @if (draftError()) {
                <p class="error-text" role="alert">{{ draftError() }}</p>
              }
              <div class="grid grid-2" style="gap: 12px">
                <div class="field">
                  <label class="label" for="buy-location">{{ 'Location' | t }}</label>
                  <select id="buy-location" class="select" [(ngModel)]="draft.locationId">
                    @for (location of store.inventoryLocations(); track location.id) {
                      <option [ngValue]="location.id">{{ location.name }}</option>
                    }
                  </select>
                </div>
                <div class="field">
                  <label class="label" for="buy-date">{{ 'Received date' | t }}</label>
                  <input id="buy-date" class="input" type="date" [(ngModel)]="draft.receivedAt" />
                </div>
              </div>
              <div class="field">
                <label class="label" for="buy-note">{{ 'Note (optional)' | t }}</label>
                <input id="buy-note" class="input" [(ngModel)]="draft.note" maxlength="300" />
              </div>

              <div class="table-wrap">
                <table class="table">
                  <thead>
                    <tr>
                      <th>{{ 'Item' | t }}</th>
                      <th>{{ 'Unit' | t }}</th>
                      <th class="t-right">{{ 'Quantity' | t }}</th>
                      <th class="t-right">{{ 'Cost per unit (ETB)' | t }}</th>
                      <th class="t-right">{{ 'Total' | t }}</th>
                      <th></th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (line of draft.lines; track $index) {
                      <tr>
                        <td>
                          <select class="select" [(ngModel)]="line.itemId" (ngModelChange)="onItemChange(line)">
                            @for (item of store.inventoryItems(); track item.id) {
                              <option [ngValue]="item.id">{{ item.name }}</option>
                            }
                          </select>
                        </td>
                        <td>
                          <select class="select" [(ngModel)]="line.unitId">
                            @for (unit of unitsFor(line); track unit.unitId) {
                              <option [ngValue]="unit.unitId">{{ unit.code }}</option>
                            }
                          </select>
                        </td>
                        <td class="t-right">
                          <input class="input t-right" type="number" min="0" step="0.001" [(ngModel)]="line.quantity" />
                        </td>
                        <td class="t-right">
                          <input class="input t-right" type="number" min="0" step="0.01" [(ngModel)]="line.unitCost" />
                        </td>
                        <td class="t-right">{{ money(lineTotal(line)) }}</td>
                        <td class="t-right">
                          <button
                            class="btn btn-ghost btn-sm"
                            type="button"
                            [attr.aria-label]="'Remove line' | t"
                            [disabled]="draft.lines.length === 1"
                            (click)="removeLine($index)"
                          >
                            <app-icon name="trash" />
                          </button>
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
              <div class="head-actions" style="justify-content: space-between">
                <button class="btn btn-secondary btn-sm" type="button" (click)="addLine()">
                  <app-icon name="plus" /> {{ 'Add line' | t }}
                </button>
                <span class="hint">{{ 'Total' | t }}: {{ money(draftTotal()) }}</span>
              </div>
            </div>
          </div>
          <div class="modal-foot">
            <button class="btn btn-ghost" type="button" (click)="closeDraft()">{{ 'Cancel' | t }}</button>
            <button class="btn btn-primary" type="button" [disabled]="saving()" (click)="save()">
              <app-icon name="check" /> {{ saving() ? ('Saving…' | t) : ('Record purchase' | t) }}
            </button>
          </div>
        </div>
      </div>
    }
  `,
})
export class InventoryPurchasesPage implements OnInit {
  protected readonly store = inject(Store);
  private readonly toast = inject(ToastService);

  protected readonly purchases = this.store.inventoryPurchases;
  protected readonly meta = this.store.inventoryPurchaseMeta;
  protected readonly search = signal('');
  protected readonly expandedId = signal<string | null>(null);
  protected readonly draftOpen = signal(false);
  protected readonly draftError = signal('');
  protected readonly saving = signal(false);
  /** Records other branches made in a shared store are labelled with their branch. */
  protected readonly branchName = computed(() => this.store.settings().branch);
  protected readonly canPurchase = computed(() => this.store.can(InventoryPermissions.purchase));
  protected locationFilter = '';
  protected from = '';
  protected to = '';
  protected draft: PurchaseDraft = { locationId: '', receivedAt: '', note: '', lines: [] };

  protected readonly money = money;

  private searchTimer: ReturnType<typeof setTimeout> | null = null;

  async ngOnInit(): Promise<void> {
    await this.store.loadInventoryCatalogue();
    await this.reload(1);
  }

  protected hasFilters(): boolean {
    return !!this.search().trim() || !!this.locationFilter || !!this.from || !!this.to;
  }

  protected readonly day = receiptDay;

  protected onSearch(value: string): void {
    this.search.set(value);
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => void this.reload(1), INVENTORY_SEARCH_DEBOUNCE_MS);
  }

  protected toggle(id: string): void {
    this.expandedId.update((current) => (current === id ? null : id));
  }

  protected clearFilters(): void {
    this.search.set('');
    this.locationFilter = '';
    this.from = '';
    this.to = '';
    void this.reload(1);
  }

  protected async reload(page: number): Promise<void> {
    await this.store.loadInventoryPurchases({
      page,
      pageSize: INVENTORY_PAGE_SIZE,
      search: this.search(),
      locationId: this.locationFilter || undefined,
      from: this.from || undefined,
      to: this.to || undefined,
    });
    this.expandedId.set(null);
  }

  protected openNew(): void {
    const stores = this.store.inventoryLocations();
    this.draft = {
      locationId: (stores.find((l) => l.isPurchaseStore) ?? stores[0])?.id ?? '',
      receivedAt: new Date().toISOString().slice(0, 10),
      note: '',
      lines: [this.blankLine()],
    };
    this.draftError.set('');
    this.draftOpen.set(true);
  }

  protected closeDraft(): void {
    this.draftOpen.set(false);
    this.draftError.set('');
  }

  @HostListener('document:keydown.escape')
  protected onEscape(): void {
    if (this.draftOpen()) this.closeDraft();
  }

  protected unitsFor(line: PurchaseDraftLine) {
    const item = this.store.inventoryItems().find((i) => i.id === line.itemId);
    return item?.units ?? [];
  }

  protected onItemChange(line: PurchaseDraftLine): void {
    const units = this.unitsFor(line);
    line.unitId = defaultUnitId(units);
  }

  protected lineTotal(line: PurchaseDraftLine): number {
    return (Number(line.quantity) || 0) * (Number(line.unitCost) || 0);
  }

  protected draftTotal(): number {
    return this.draft.lines.reduce((sum, line) => sum + this.lineTotal(line), 0);
  }

  protected addLine(): void {
    this.draft.lines = [...this.draft.lines, this.blankLine()];
  }

  protected removeLine(index: number): void {
    this.draft.lines = this.draft.lines.filter((_, i) => i !== index);
  }

  protected async save(): Promise<void> {
    if (this.saving()) return;

    if (!this.draft.locationId) {
      this.draftError.set(translate('This inventory location is unavailable.'));
      return;
    }

    const lines: PurchaseLineInput[] = [];
    for (const line of this.draft.lines) {
      if (!line.itemId || !line.unitId) {
        this.draftError.set(translate('Choose an item and a unit.'));
        return;
      }
      if (!(Number(line.quantity) > 0)) {
        this.draftError.set(translate('Enter a quantity greater than zero.'));
        return;
      }
      if (line.unitCost === null || !(Number(line.unitCost) >= 0)) {
        this.draftError.set(translate('Enter the cost per unit.'));
        return;
      }
      lines.push({
        itemId: line.itemId,
        unitId: line.unitId,
        quantity: Number(line.quantity),
        unitCost: Number(line.unitCost),
      });
    }

    this.draftError.set('');
    this.saving.set(true);
    const result = await this.store.recordInventoryPurchase({
      locationId: this.draft.locationId,
      receivedAt: this.draft.receivedAt ? new Date(`${this.draft.receivedAt}T12:00:00Z`).toISOString() : null,
      note: this.draft.note.trim() || null,
      lines,
    });
    this.saving.set(false);

    if (!result.ok) {
      this.draftError.set(result.error);
      return;
    }

    this.closeDraft();
    this.toast.show(translate('Purchase recorded'));
    await this.reload(1);
  }

  private blankLine(): PurchaseDraftLine {
    const item = this.store.inventoryItems().find((i) => i.isActive) ?? this.store.inventoryItems()[0];
    return {
      itemId: item?.id ?? '',
      unitId: defaultUnitId(item?.units),
      quantity: null,
      unitCost: null,
    };
  }
}
