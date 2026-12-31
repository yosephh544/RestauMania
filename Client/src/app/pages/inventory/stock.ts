import { Component, computed, HostListener, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslatePipe, translate } from '../../core/i18n';
import {
  defaultUnitId,
  INVENTORY_SEARCH_DEBOUNCE_MS,
  InventoryPermissions,
} from '../../core/inventory';
import { money } from '../../core/models';
import { Store } from '../../core/store';
import { ToastService } from '../../core/toast.service';
import { Icon } from '../../shared/icon';

interface OpeningDraft {
  itemId: string;
  unitId: string;
  quantity: number | null;
  unitCost: number | null;
  note: string;
}

@Component({
  selector: 'app-inventory-stock',
  imports: [FormsModule, Icon, RouterLink, TranslatePipe],
  template: `
    <div class="page">
      <div class="page-head">
        <div>
          <div class="eyebrow">{{ 'Inventory' | t }}</div>
          <h1 class="page-title">{{ location()?.name ?? ('Stock' | t) }}</h1>
          <p class="page-sub">
            {{ 'Live balances for every item kept in this location.' | t }}
            @if (location()?.isShared) {
              {{ 'Other branches use this store too.' | t }}
            }
          </p>
        </div>
        <div class="head-actions">
          @if (store.inventoryLocations().length > 1) {
            <select class="select" style="width: auto" [attr.aria-label]="'Store' | t" [ngModel]="locationId()" (ngModelChange)="pickStore($event)">
              @for (option of store.inventoryLocations(); track option.id) {
                <option [ngValue]="option.id">{{ option.name }}</option>
              }
            </select>
          }
          <div class="search">
            <app-icon name="search" />
            <input
              type="search"
              [placeholder]="'Search stock' | t"
              [attr.aria-label]="'Search stock' | t"
              [ngModel]="search()"
              (ngModelChange)="onSearch($event)"
            />
          </div>
          <button
            class="chip"
            type="button"
            [class.active]="lowOnly()"
            [attr.aria-pressed]="lowOnly()"
            (click)="toggleLowOnly()"
          >
            <app-icon name="alert" /> {{ 'Low stock' | t }}
          </button>
          <button
            class="chip"
            type="button"
            [class.active]="hideZero()"
            [attr.aria-pressed]="hideZero()"
            (click)="toggleHideZero()"
          >
            {{ 'Hide zero' | t }}
          </button>
          @if (hasFilters()) {
            <button class="btn btn-ghost btn-sm" type="button" (click)="clearFilters()">{{ 'Clear filters' | t }}</button>
          }
          @if (canAdjust()) {
            <button class="btn btn-primary" type="button" (click)="openOpening()" [disabled]="!store.inventoryItems().length || !location()">
              <app-icon name="plus" /> {{ 'Opening stock' | t }}
            </button>
          }
        </div>
      </div>

      <div class="grid grid-3" style="margin-bottom: 18px">
        <div class="stat-card">
          <div class="stat-label">{{ 'Items counted' | t }}</div>
          <div class="stat-value">{{ stock().length }}</div>
          <div class="stat-foot">{{ 'Balances in this location' | t }}</div>
        </div>
        <div class="stat-card">
          <div class="stat-label">{{ 'Low stock' | t }}</div>
          <div class="stat-value">{{ lowCount() }}</div>
          <div class="stat-foot">{{ 'At or below the minimum level' | t }}</div>
        </div>
        <div class="stat-card">
          <div class="stat-label">{{ 'Stock value' | t }}</div>
          <div class="stat-value">{{ money(totalValue()) }}</div>
          <div class="stat-foot">{{ 'At weighted average cost' | t }}</div>
        </div>
      </div>

      <div class="card">
        <div class="card-head" style="justify-content: space-between">
          <span class="tiny muted">{{ 'Items shown' | t }}: {{ stock().length }}</span>
          @if (hasFilters()) {
            <span class="tiny muted">{{ 'Filtered' | t }}</span>
          }
        </div>
        <div class="table-wrap">
          <table class="table">
            <thead>
              <tr>
                <th>{{ 'Item' | t }}</th>
                <th>{{ 'Category' | t }}</th>
                <th class="t-right">{{ 'On hand' | t }}</th>
                <th class="t-right">{{ 'Avg cost' | t }}</th>
                <th class="t-right">{{ 'Value' | t }}</th>
                <th class="t-right">{{ 'Min level' | t }}</th>
                <th>{{ 'Status' | t }}</th>
              </tr>
            </thead>
            <tbody>
              @for (row of stock(); track row.itemId) {
                <tr>
                  <td>
                    <strong>{{ row.itemName }}</strong>
                    @if (row.itemNameAm) {
                      <div class="tiny muted" lang="am">{{ row.itemNameAm }}</div>
                    }
                  </td>
                  <td>{{ row.categoryName }}</td>
                  <td class="t-right">
                    <strong>{{ row.quantity }} {{ row.baseUnitCode }}</strong>
                  </td>
                  <td class="t-right">{{ money(row.averageCost) }}</td>
                  <td class="t-right">{{ money(row.stockValue) }}</td>
                  <td class="t-right">{{ row.minQuantity }} {{ row.baseUnitCode }}</td>
                  <td>
                    @if (!row.isActive) {
                      <span class="pill no-dot pill-grey">{{ 'Inactive' | t }}</span>
                    } @else if (row.isLow) {
                      <span class="pill no-dot pill-amber">{{ 'Low' | t }}</span>
                    } @else {
                      <span class="pill no-dot pill-green">{{ 'OK' | t }}</span>
                    }
                  </td>
                </tr>
              } @empty {
                <tr>
                  <td colspan="7">
                    <div class="empty">
                      @if (hasFilters()) {
                        <strong>{{ 'No stock matches these filters' | t }}</strong>
                        <span>{{ 'Adjust the search, low stock or zero quantity filters.' | t }}</span>
                        <button class="btn btn-secondary btn-sm" type="button" (click)="clearFilters()">
                          {{ 'Clear filters' | t }}
                        </button>
                      } @else if (!location()) {
                        <strong>{{ 'No stores yet' | t }}</strong>
                        <a class="btn btn-secondary btn-sm" routerLink="/inventory/stores">{{ 'Open stores' | t }}</a>
                      } @else {
                        <strong>{{ 'Nothing here yet' | t }}</strong>
                        <span>{{ 'Post opening stock or add items to the catalogue first.' | t }}</span>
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

    @if (openingOpen()) {
      <div class="modal-backdrop" (click)="closeOpening()">
        <div class="modal" role="dialog" aria-modal="true" aria-labelledby="opening-title" (click)="$event.stopPropagation()">
          <div class="modal-head">
            <div>
              <h3 id="opening-title">{{ 'Post opening stock' | t }}</h3>
              <p>{{ 'Starting quantities are recorded once and stay in the movement history.' | t }}</p>
            </div>
            <button class="modal-close" type="button" [attr.aria-label]="'Close' | t" (click)="closeOpening()">
              <app-icon name="x" />
            </button>
          </div>
          <div class="modal-body">
            <div class="stack">
              @if (openingError()) {
                <p class="error-text" role="alert">{{ openingError() }}</p>
              }
              <div class="field">
                <label class="label" for="open-item">{{ 'Item' | t }}</label>
                <select id="open-item" class="select" [(ngModel)]="openingDraft.itemId" (ngModelChange)="onOpeningItemChange()">
                  @for (item of store.inventoryItems(); track item.id) {
                    <option [ngValue]="item.id">{{ item.name }}</option>
                  }
                </select>
              </div>
              <div class="grid grid-2" style="gap: 12px">
                <div class="field">
                  <label class="label" for="open-unit">{{ 'Unit' | t }}</label>
                  <select id="open-unit" class="select" [(ngModel)]="openingDraft.unitId">
                    @for (unit of openingUnits(); track unit.unitId) {
                      <option [ngValue]="unit.unitId">{{ unit.name }} ({{ unit.code }})</option>
                    }
                  </select>
                </div>
                <div class="field">
                  <label class="label" for="open-qty">{{ 'Quantity' | t }}</label>
                  <input id="open-qty" class="input" type="number" min="0" step="0.001" [(ngModel)]="openingDraft.quantity" />
                </div>
                <div class="field">
                  <label class="label" for="open-cost">{{ 'Cost per unit (ETB)' | t }}</label>
                  <input id="open-cost" class="input" type="number" min="0" step="0.01" [(ngModel)]="openingDraft.unitCost" />
                </div>
                <div class="field">
                  <label class="label" for="open-note">{{ 'Note (optional)' | t }}</label>
                  <input id="open-note" class="input" [(ngModel)]="openingDraft.note" maxlength="300" />
                </div>
              </div>
              <span class="hint">
                {{ 'Location' | t }}: {{ location()?.name }} · {{ 'Value' | t }}:
                {{ money(openingValue()) }}
              </span>
            </div>
          </div>
          <div class="modal-foot">
            <button class="btn btn-ghost" type="button" (click)="closeOpening()">{{ 'Cancel' | t }}</button>
            <button class="btn btn-primary" type="button" [disabled]="openingBusy()" (click)="saveOpening()">
              <app-icon name="check" /> {{ openingBusy() ? ('Posting…' | t) : ('Post stock' | t) }}
            </button>
          </div>
        </div>
      </div>
    }
  `,
})
export class InventoryStockPage implements OnInit {
  protected readonly store = inject(Store);
  private readonly toast = inject(ToastService);

  protected readonly locationId = signal('');
  protected readonly search = signal('');
  protected readonly lowOnly = signal(false);
  protected readonly hideZero = signal(false);
  protected readonly openingOpen = signal(false);
  protected readonly openingBusy = signal(false);
  protected readonly openingError = signal('');
  protected openingDraft: OpeningDraft = { itemId: '', unitId: '', quantity: null, unitCost: null, note: '' };

  protected readonly stock = this.store.inventoryStock;
  protected readonly money = money;

  private searchTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly location = computed(() => this.store.inventoryLocations().find((l) => l.id === this.locationId()));

  protected readonly hasFilters = computed(() => !!this.search().trim() || this.lowOnly() || this.hideZero());
  protected readonly lowCount = computed(() => this.stock().filter((row) => row.isLow && row.isActive).length);
  protected readonly totalValue = computed(() => this.stock().reduce((sum, row) => sum + row.stockValue, 0));
  protected readonly canAdjust = computed(() => this.store.can(InventoryPermissions.adjust));

  protected openingUnits() {
    const item = this.store.inventoryItems().find((i) => i.id === this.openingDraft.itemId);
    return item?.units ?? [];
  }

  async ngOnInit(): Promise<void> {
    await this.store.loadInventoryCatalogue();
    const stores = this.store.inventoryLocations();
    this.locationId.set((stores.find((l) => l.isPurchaseStore) ?? stores[0])?.id ?? '');
    await this.reload();
  }

  protected pickStore(id: string): void {
    this.locationId.set(id);
    void this.reload();
  }

  protected onSearch(value: string): void {
    this.search.set(value);
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => void this.reload(), INVENTORY_SEARCH_DEBOUNCE_MS);
  }

  protected toggleLowOnly(): void {
    this.lowOnly.update((value) => !value);
    void this.reload();
  }

  protected toggleHideZero(): void {
    this.hideZero.update((value) => !value);
    void this.reload();
  }

  protected clearFilters(): void {
    this.search.set('');
    this.lowOnly.set(false);
    this.hideZero.set(false);
    void this.reload();
  }

  protected openOpening(): void {
    const item = this.store.inventoryItems().find((i) => i.isActive) ?? this.store.inventoryItems()[0];
    this.openingDraft = {
      itemId: item?.id ?? '',
      unitId: defaultUnitId(item?.units),
      quantity: null,
      unitCost: null,
      note: '',
    };
    this.openingError.set('');
    this.openingOpen.set(true);
  }

  protected closeOpening(): void {
    this.openingOpen.set(false);
    this.openingError.set('');
  }

  @HostListener('document:keydown.escape')
  protected onEscape(): void {
    if (this.openingOpen()) this.closeOpening();
  }

  protected openingValue(): number {
    return (Number(this.openingDraft.quantity) || 0) * (Number(this.openingDraft.unitCost) || 0);
  }

  protected onOpeningItemChange(): void {
    const item = this.store.inventoryItems().find((i) => i.id === this.openingDraft.itemId);
    this.openingDraft.unitId = defaultUnitId(item?.units);
  }

  protected async saveOpening(): Promise<void> {
    if (this.openingBusy()) return;

    const draft = this.openingDraft;
    const location = this.location();
    const quantity = Number(draft.quantity);
    const unitCost = Number(draft.unitCost);

    if (!location) {
      this.openingError.set(translate('This inventory location is unavailable.'));
      return;
    }
    if (!draft.itemId || !draft.unitId) {
      this.openingError.set(translate('Choose an item and a unit.'));
      return;
    }
    if (!(quantity > 0)) {
      this.openingError.set(translate('Enter a quantity greater than zero.'));
      return;
    }
    if (!(unitCost >= 0) || draft.unitCost === null) {
      this.openingError.set(translate('Enter the cost per unit.'));
      return;
    }

    this.openingError.set('');
    this.openingBusy.set(true);
    const result = await this.store.postOpeningStock({
      itemId: draft.itemId,
      locationId: location.id,
      unitId: draft.unitId,
      quantity,
      unitCost,
      note: draft.note.trim() || null,
    });
    this.openingBusy.set(false);

    if (!result.ok) {
      this.openingError.set(result.error);
      return;
    }

    this.closeOpening();
    this.toast.show(translate('Opening stock posted'));
    await this.reload();
  }

  private async reload(): Promise<void> {
    if (!this.locationId()) {
      this.store.inventoryStock.set([]);
      return;
    }
    await this.store.loadInventoryStock(this.locationId(), {
      search: this.search(),
      lowOnly: this.lowOnly(),
      hideZero: this.hideZero(),
    });
  }
}
