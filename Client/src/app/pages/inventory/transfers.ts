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
import { money, TransferLineInput } from '../../core/models';
import { Store } from '../../core/store';
import { ToastService } from '../../core/toast.service';
import { Icon } from '../../shared/icon';

interface TransferDraftLine {
  itemId: string;
  unitId: string;
  quantity: number | null;
}

interface TransferDraft {
  fromLocationId: string;
  toLocationId: string;
  note: string;
  lines: TransferDraftLine[];
}

@Component({
  selector: 'app-inventory-transfers',
  imports: [FormsModule, Icon, TranslatePipe],
  template: `
    <div class="page">
      <div class="page-head">
        <div>
          <div class="eyebrow">{{ 'Inventory' | t }}</div>
          <h1 class="page-title">{{ 'Stock transfers' | t }}</h1>
          <p class="page-sub">{{ 'Move stock between stores without changing its value.' | t }}</p>
        </div>
        <div class="head-actions">
          <div class="search">
            <app-icon name="search" />
            <input
              type="search"
              [placeholder]="'Search transfers' | t"
              [attr.aria-label]="'Search transfers' | t"
              [ngModel]="search()"
              (ngModelChange)="onSearch($event)"
            />
          </div>
          <select class="select" [attr.aria-label]="'From location filter' | t" [(ngModel)]="fromFilter" (ngModelChange)="reload(1)">
            <option value="">{{ 'From any location' | t }}</option>
            @for (location of store.inventoryLocations(); track location.id) {
              <option [ngValue]="location.id">{{ location.name }}</option>
            }
          </select>
          <select class="select" [attr.aria-label]="'To location filter' | t" [(ngModel)]="toFilter" (ngModelChange)="reload(1)">
            <option value="">{{ 'To any location' | t }}</option>
            @for (location of store.inventoryLocations(); track location.id) {
              <option [ngValue]="location.id">{{ location.name }}</option>
            }
          </select>
          @if (hasFilters()) {
            <button class="btn btn-ghost btn-sm" type="button" (click)="clearFilters()">{{ 'Clear filters' | t }}</button>
          }
          @if (canTransfer()) {
            <button class="btn btn-primary" type="button" (click)="openNew()" [disabled]="!store.inventoryItems().length || !canMove()">
              <app-icon name="plus" /> {{ 'New transfer' | t }}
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
                <th>{{ 'Date' | t }}</th>
                <th>{{ 'From' | t }}</th>
                <th>{{ 'To' | t }}</th>
                <th class="t-right">{{ 'Items' | t }}</th>
                <th class="t-right">{{ 'Value' | t }}</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (row of transfers(); track row.id) {
                <tr>
                  <td class="mono">
                    {{ row.reference }}
                    @if (row.branchName && row.branchName !== branchName()) {
                      <div class="tiny muted">{{ row.branchName }}</div>
                    }
                  </td>
                  <td>{{ day(row.createdAt) }}</td>
                  <td>{{ row.fromLocationName }}</td>
                  <td>{{ row.toLocationName }}</td>
                  <td class="t-right">{{ row.lines.length }}</td>
                  <td class="t-right"><strong>{{ money(row.totalCost) }}</strong></td>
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
                            <th class="t-right">{{ 'Value' | t }}</th>
                          </tr>
                        </thead>
                        <tbody>
                          @for (line of row.lines; track $index) {
                            <tr>
                              <td>{{ line.itemName }}</td>
                              <td class="t-right">{{ line.quantity }} {{ line.unitCode }}</td>
                              <td class="t-right">{{ line.quantityInBase }} {{ line.baseUnitCode }}</td>
                              <td class="t-right">{{ money(line.lineTotal) }}</td>
                            </tr>
                          }
                        </tbody>
                      </table>
                      @if (row.note) {
                        <div class="tiny muted" style="padding: 8px 0 0">{{ row.note }}</div>
                      }
                    </td>
                  </tr>
                }
              } @empty {
                <tr>
                  <td colspan="7">
                    <div class="empty">
                      @if (hasFilters()) {
                        <strong>{{ 'No transfers match these filters' | t }}</strong>
                        <span>{{ 'Adjust the search or the from and to locations.' | t }}</span>
                        <button class="btn btn-secondary btn-sm" type="button" (click)="clearFilters()">
                          {{ 'Clear filters' | t }}
                        </button>
                      } @else {
                        <strong>{{ 'No transfers yet' | t }}</strong>
                        <span>{{ (canMove() ? 'Move stock to the store that orders use when preparation needs it.' : 'This branch uses one store, so there is nothing to transfer.') | t }}</span>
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
              <span class="tiny muted">{{ page.totalCount }} {{ 'transfers' | t }}</span>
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
        <div class="modal wide" role="dialog" aria-modal="true" aria-labelledby="transfer-title" (click)="$event.stopPropagation()">
          <div class="modal-head">
            <div>
              <h3 id="transfer-title">{{ 'Move stock' | t }}</h3>
              <p>{{ 'Both movements post together; the destination takes the source average cost.' | t }}</p>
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
                  <label class="label" for="move-from">{{ 'From' | t }}</label>
                  <select id="move-from" class="select" [(ngModel)]="draft.fromLocationId">
                    @for (location of store.inventoryLocations(); track location.id) {
                      <option [ngValue]="location.id">{{ location.name }}</option>
                    }
                  </select>
                </div>
                <div class="field">
                  <label class="label" for="move-to">{{ 'To' | t }}</label>
                  <select id="move-to" class="select" [(ngModel)]="draft.toLocationId">
                    @for (location of store.inventoryLocations(); track location.id) {
                      <option [ngValue]="location.id">{{ location.name }}</option>
                    }
                  </select>
                </div>
              </div>
              <div class="field">
                <label class="label" for="move-note">{{ 'Note (optional)' | t }}</label>
                <input id="move-note" class="input" [(ngModel)]="draft.note" maxlength="300" />
              </div>

              <div class="table-wrap">
                <table class="table">
                  <thead>
                    <tr>
                      <th>{{ 'Item' | t }}</th>
                      <th>{{ 'Unit' | t }}</th>
                      <th class="t-right">{{ 'Quantity' | t }}</th>
                      <th class="t-right">{{ 'Base quantity' | t }}</th>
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
                        <td class="t-right">{{ baseQuantity(line) }}</td>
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
              <button class="btn btn-secondary btn-sm" type="button" style="align-self: flex-start" (click)="addLine()">
                <app-icon name="plus" /> {{ 'Add line' | t }}
              </button>
            </div>
          </div>
          <div class="modal-foot">
            <button class="btn btn-ghost" type="button" (click)="closeDraft()">{{ 'Cancel' | t }}</button>
            <button class="btn btn-primary" type="button" [disabled]="saving()" (click)="save()">
              <app-icon name="check" /> {{ saving() ? ('Saving…' | t) : ('Post transfer' | t) }}
            </button>
          </div>
        </div>
      </div>
    }
  `,
})
export class InventoryTransfersPage implements OnInit {
  protected readonly store = inject(Store);
  private readonly toast = inject(ToastService);

  protected readonly transfers = this.store.inventoryTransfers;
  protected readonly meta = this.store.inventoryTransferMeta;
  protected readonly search = signal('');
  protected readonly expandedId = signal<string | null>(null);
  protected readonly draftOpen = signal(false);
  protected readonly draftError = signal('');
  protected readonly saving = signal(false);
  protected readonly canMove = computed(() => this.store.inventoryLocations().length > 1);
  /** Records other branches made in a shared store are labelled with their branch. */
  protected readonly branchName = computed(() => this.store.settings().branch);
  protected readonly canTransfer = computed(() => this.store.can(InventoryPermissions.transfer));
  protected fromFilter = '';
  protected toFilter = '';
  protected draft: TransferDraft = { fromLocationId: '', toLocationId: '', note: '', lines: [] };

  protected readonly money = money;

  private searchTimer: ReturnType<typeof setTimeout> | null = null;

  async ngOnInit(): Promise<void> {
    await this.store.loadInventoryCatalogue();
    await this.reload(1);
  }

  protected hasFilters(): boolean {
    return !!this.search().trim() || !!this.fromFilter || !!this.toFilter;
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
    this.fromFilter = '';
    this.toFilter = '';
    void this.reload(1);
  }

  protected async reload(page: number): Promise<void> {
    await this.store.loadInventoryTransfers({
      page,
      pageSize: INVENTORY_PAGE_SIZE,
      search: this.search(),
      fromLocationId: this.fromFilter || undefined,
      toLocationId: this.toFilter || undefined,
    });
    this.expandedId.set(null);
  }

  protected openNew(): void {
    const stores = this.store.inventoryLocations();
    const from = stores.find((l) => l.isPurchaseStore) ?? stores[0];
    const to = stores.find((l) => l.isOrderStore && l !== from) ?? stores.find((l) => l !== from);
    this.draft = {
      fromLocationId: from?.id ?? '',
      toLocationId: to?.id ?? '',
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

  protected unitsFor(line: TransferDraftLine) {
    const item = this.store.inventoryItems().find((i) => i.id === line.itemId);
    return item?.units ?? [];
  }

  protected onItemChange(line: TransferDraftLine): void {
    const units = this.unitsFor(line);
    line.unitId = defaultUnitId(units);
  }

  protected baseQuantity(line: TransferDraftLine): number {
    const unit = this.unitsFor(line).find((u) => u.unitId === line.unitId);
    return Math.round((Number(line.quantity) || 0) * (unit?.factorToBase ?? 0) * 1000) / 1000;
  }

  protected addLine(): void {
    this.draft.lines = [...this.draft.lines, this.blankLine()];
  }

  protected removeLine(index: number): void {
    this.draft.lines = this.draft.lines.filter((_, i) => i !== index);
  }

  protected async save(): Promise<void> {
    if (this.saving()) return;

    if (!this.draft.fromLocationId || !this.draft.toLocationId) {
      this.draftError.set(translate('This inventory location is unavailable.'));
      return;
    }
    if (this.draft.fromLocationId === this.draft.toLocationId) {
      this.draftError.set(translate('The destination must differ from the source location.'));
      return;
    }

    const lines: TransferLineInput[] = [];
    for (const line of this.draft.lines) {
      if (!line.itemId || !line.unitId) {
        this.draftError.set(translate('Choose an item and a unit.'));
        return;
      }
      if (!(Number(line.quantity) > 0)) {
        this.draftError.set(translate('Enter a quantity greater than zero.'));
        return;
      }
      lines.push({ itemId: line.itemId, unitId: line.unitId, quantity: Number(line.quantity) });
    }

    this.draftError.set('');
    this.saving.set(true);
    const result = await this.store.createInventoryTransfer({
      fromLocationId: this.draft.fromLocationId,
      toLocationId: this.draft.toLocationId,
      note: this.draft.note.trim() || null,
      lines,
    });
    this.saving.set(false);

    if (!result.ok) {
      this.draftError.set(result.error);
      return;
    }

    this.closeDraft();
    this.toast.show(translate('Transfer posted'));
    await this.reload(1);
  }

  private blankLine(): TransferDraftLine {
    const item = this.store.inventoryItems().find((i) => i.isActive) ?? this.store.inventoryItems()[0];
    return {
      itemId: item?.id ?? '',
      unitId: defaultUnitId(item?.units),
      quantity: null,
    };
  }
}
