import { Component, computed, HostListener, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslatePipe, locale, translate } from '../../core/i18n';
import { defaultUnitId, InventoryPermissions } from '../../core/inventory';
import { money, StockAdjustment } from '../../core/models';
import { Store } from '../../core/store';
import { ToastService } from '../../core/toast.service';
import { CURRENT_BRANCH_ONLY } from '../../shared/branch-picker';
import { Icon } from '../../shared/icon';

interface OpeningDraft {
  itemId: string;
  unitId: string;
  quantity: number | null;
  unitCost: number | null;
  note: string;
}

interface WasteDraft {
  itemId: string;
  unitId: string;
  quantity: number | null;
  note: string;
}

type CorrectionMode = 'count' | 'add' | 'remove';

interface CountDraft {
  /** What the quantity means: the amount counted, or an amount to add or remove. */
  mode: CorrectionMode;
  itemId: string;
  unitId: string;
  quantity: number | null;
  note: string;
}

interface SheetLine {
  itemId: string;
  unitId: string;
  counted: number | null;
}

const round3 = (value: number): number => Math.round(value * 1000) / 1000;

const isFilled = (value: number | null | undefined): value is number => `${value ?? ''}`.trim() !== '';

@Component({
  selector: 'app-inventory-stock',
  imports: [FormsModule, Icon, RouterLink, TranslatePipe],
  styles: [
    `
      .stock-alert {
        display: flex;
        align-items: center;
        gap: 12px;
        padding: 12px 14px;
        margin-bottom: 18px;
        border: 1px solid var(--amber-line);
        background: var(--amber-soft);
        color: var(--amber);
        border-radius: 14px;
      }
      .stock-alert-icon {
        width: 32px;
        height: 32px;
        border-radius: 10px;
        display: grid;
        place-items: center;
        background: rgba(255, 255, 255, 0.35);
        flex: none;
      }
      .stock-alert-copy {
        display: flex;
        flex-direction: column;
        gap: 2px;
        min-width: 0;
        flex: 1;
      }
      .stock-alert-copy strong { font-size: 13px; }
      .stock-alert-copy span { font-size: 12px; opacity: 0.9; overflow-wrap: anywhere; }
      .stock-alert .btn { flex: none; }
    `,
  ],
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
          @if (canWaste()) {
            <button class="btn btn-secondary" type="button" (click)="openWaste()" [disabled]="!activeItems().length || !location()">
              <app-icon name="trash" /> {{ 'Record waste' | t }}
            </button>
          }
          @if (canAdjust()) {
            <button class="btn btn-secondary" type="button" (click)="openCount()" [disabled]="!activeItems().length || !location()">
              <app-icon name="edit" /> {{ 'Correct stock' | t }}
            </button>
            <button class="btn btn-secondary" type="button" (click)="openSheet()" [disabled]="!activeItems().length || !location()">
              <app-icon name="check-circle" /> {{ 'Stock count' | t }}
            </button>
            <button class="btn btn-primary" type="button" (click)="openOpening()" [disabled]="!store.inventoryItems().length || !location()">
              <app-icon name="plus" /> {{ 'Opening stock' | t }}
            </button>
          }
        </div>
      </div>

      @if (lowStock().length) {
        <div class="stock-alert" role="status">
          <span class="stock-alert-icon"><app-icon name="alert" /></span>
          <div class="stock-alert-copy">
            <strong>{{ lowStockTitle() }}</strong>
            <span>{{ lowStockPreview() }}</span>
          </div>
          <button class="btn btn-secondary btn-sm" type="button" (click)="showLowStock()">
            {{ 'Show low stock' | t }}
          </button>
        </div>
      }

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

      <div class="card" style="margin-top: 18px">
        <div class="card-head" style="justify-content: space-between; gap: 12px; flex-wrap: wrap">
          <div>
            <div class="card-title">{{ 'Waste & corrections' | t }}</div>
            <div class="card-sub">
              {{ 'Approval threshold' | t }}:
              @if (threshold() > 0) {
                <strong>{{ money(threshold()) }} ETB</strong>
              } @else {
                <strong>{{ 'All waste, counts and corrections need approval' | t }}</strong>
              }
              @if (pendingCount()) {
                · <span class="pill no-dot pill-amber">{{ pendingCount() }} {{ 'waiting approval' | t }}</span>
              }
            </div>
          </div>
          @if (canSettings()) {
            <button class="btn btn-ghost btn-sm" type="button" (click)="openThreshold()">
              <app-icon name="edit" /> {{ 'Change threshold' | t }}
            </button>
          }
        </div>
        <div class="table-wrap">
          <table class="table">
            <thead>
              <tr>
                <th>{{ 'Date' | t }}</th>
                <th>{{ 'Item' | t }}</th>
                <th>{{ 'Type' | t }}</th>
                <th class="t-right">{{ 'Change' | t }}</th>
                <th class="t-right">{{ 'Value' | t }}</th>
                <th>{{ 'Recorded by' | t }}</th>
                <th>{{ 'Status' | t }}</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (row of adjustments(); track row.id) {
                <tr>
                  <td>{{ when(row.createdAt) }}</td>
                  <td>
                    <strong>{{ row.itemName }}</strong>
                    @if (row.note) {
                      <div class="tiny muted">{{ row.note }}</div>
                    }
                  </td>
                  <td>
                    <span
                      class="pill no-dot"
                      [class.pill-orange]="row.kind === 'WASTE'"
                      [class.pill-blue]="row.kind !== 'WASTE'"
                    >{{ kindLabel(row) }}</span>
                  </td>
                  <td class="t-right">
                    <strong>{{ row.quantityDelta > 0 ? '+' : '' }}{{ row.quantityDelta }} {{ row.baseUnitCode }}</strong>
                  </td>
                  <td class="t-right">{{ money(row.value) }}</td>
                  <td>
                    {{ row.createdByName ?? '—' }}
                    @if (row.decidedByName && row.decidedByName !== row.createdByName) {
                      <div class="tiny muted">{{ 'Decided by' | t }}: {{ row.decidedByName }}</div>
                    }
                  </td>
                  <td>
                    @if (row.status === 'PENDING') {
                      <span class="pill no-dot pill-amber">{{ 'Waiting approval' | t }}</span>
                    } @else if (row.status === 'POSTED') {
                      <span class="pill no-dot pill-green">{{ 'Posted' | t }}</span>
                    } @else {
                      <span class="pill no-dot pill-grey">{{ 'Rejected' | t }}</span>
                    }
                  </td>
                  <td class="t-right">
                    @if (row.status === 'PENDING' && canApprove()) {
                      <div class="row" style="gap: 6px; justify-content: flex-end">
                        <button
                          class="btn btn-secondary btn-sm"
                          type="button"
                          [disabled]="decidingId() === row.id"
                          (click)="rejectAdjustment(row)"
                        >
                          {{ 'Reject' | t }}
                        </button>
                        <button
                          class="btn btn-primary btn-sm"
                          type="button"
                          [disabled]="decidingId() === row.id"
                          (click)="approveAdjustment(row)"
                        >
                          {{ 'Approve' | t }}
                        </button>
                      </div>
                    }
                  </td>
                </tr>
              } @empty {
                <tr>
                  <td colspan="8">
                    <div class="empty">
                      <strong>{{ 'No waste, counts or corrections yet' | t }}</strong>
                      <span>{{ 'Waste, counts and corrections recorded for this store appear here.' | t }}</span>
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

    @if (wasteOpen()) {
      <div class="modal-backdrop" (click)="closeWaste()">
        <div class="modal" role="dialog" aria-modal="true" aria-labelledby="waste-title" (click)="$event.stopPropagation()">
          <div class="modal-head">
            <div>
              <h3 id="waste-title">{{ 'Record waste' | t }}</h3>
              <p>{{ 'Spoiled, damaged or lost stock is removed from this store.' | t }}</p>
            </div>
            <button class="modal-close" type="button" [attr.aria-label]="'Close' | t" (click)="closeWaste()">
              <app-icon name="x" />
            </button>
          </div>
          <div class="modal-body">
            <div class="stack">
              @if (wasteError()) {
                <p class="error-text" role="alert">{{ wasteError() }}</p>
              }
              <div class="field">
                <label class="label" for="waste-item">{{ 'Item' | t }}</label>
                <select id="waste-item" class="select" [(ngModel)]="wasteDraft.itemId" (ngModelChange)="onWasteItemChange()">
                  @for (item of activeItems(); track item.id) {
                    <option [ngValue]="item.id">{{ item.name }}</option>
                  }
                </select>
              </div>
              <div class="grid grid-2" style="gap: 12px">
                <div class="field">
                  <label class="label" for="waste-unit">{{ 'Unit' | t }}</label>
                  <select id="waste-unit" class="select" [(ngModel)]="wasteDraft.unitId">
                    @for (unit of draftUnits(wasteDraft.itemId); track unit.unitId) {
                      <option [ngValue]="unit.unitId">{{ unit.name }} ({{ unit.code }})</option>
                    }
                  </select>
                </div>
                <div class="field">
                  <label class="label" for="waste-qty">{{ 'Quantity' | t }}</label>
                  <input id="waste-qty" class="input" type="number" min="0" step="0.001" [(ngModel)]="wasteDraft.quantity" />
                </div>
              </div>
              <div class="field">
                <label class="label" for="waste-note">{{ 'Reason or note (optional)' | t }}</label>
                <input id="waste-note" class="input" [(ngModel)]="wasteDraft.note" maxlength="300" [placeholder]="'Spoiled, damaged, lost…' | t" />
              </div>
              <span class="hint">{{ 'On hand at' | t }} {{ location()?.name }}: {{ onHand(wasteDraft.itemId) }}</span>
              @if (planFor('remove', wasteDraft.itemId, wasteDraft.unitId, wasteDraft.quantity); as plan) {
                @if (plan.deltaBase !== 0) {
                  <span class="hint">
                    @if (plan.value > 0) {
                      {{ 'Value' | t }}: {{ money(plan.value) }} ETB ·
                    }
                    {{ (plan.waits ? 'This will be sent for approval before stock changes.' : 'This waste will be posted immediately.') | t }}
                  </span>
                }
              }
            </div>
          </div>
          <div class="modal-foot">
            <button class="btn btn-ghost" type="button" (click)="closeWaste()">{{ 'Cancel' | t }}</button>
            <button class="btn btn-primary" type="button" [disabled]="wasteBusy()" (click)="saveWaste()">
              <app-icon name="check" /> {{ wasteBusy() ? ('Saving…' | t) : ('Record waste' | t) }}
            </button>
          </div>
        </div>
      </div>
    }

    @if (countOpen()) {
      <div class="modal-backdrop" (click)="closeCount()">
        <div class="modal" role="dialog" aria-modal="true" aria-labelledby="count-title" (click)="$event.stopPropagation()">
          <div class="modal-head">
            <div>
              <h3 id="count-title">{{ 'Correct stock' | t }}</h3>
              <p>
                {{ (countDraft.mode === 'count' ? 'Enter what you actually counted. The difference adjusts the stock.' : 'Enter how much to add or remove, and say why.') | t }}
              </p>
            </div>
            <button class="modal-close" type="button" [attr.aria-label]="'Close' | t" (click)="closeCount()">
              <app-icon name="x" />
            </button>
          </div>
          <div class="modal-body">
            <div class="stack">
              @if (countError()) {
                <p class="error-text" role="alert">{{ countError() }}</p>
              }
              <div class="seg" role="group" [attr.aria-label]="'Type of correction' | t">
                @for (mode of correctionModes; track mode.value) {
                  <button
                    type="button"
                    [class.active]="countDraft.mode === mode.value"
                    [attr.aria-pressed]="countDraft.mode === mode.value"
                    (click)="countDraft.mode = mode.value"
                  >{{ mode.label | t }}</button>
                }
              </div>
              <div class="field">
                <label class="label" for="count-item">{{ 'Item' | t }}</label>
                <select id="count-item" class="select" [(ngModel)]="countDraft.itemId" (ngModelChange)="onCountItemChange()">
                  @for (item of activeItems(); track item.id) {
                    <option [ngValue]="item.id">{{ item.name }}</option>
                  }
                </select>
              </div>
              <div class="grid grid-2" style="gap: 12px">
                <div class="field">
                  <label class="label" for="count-unit">{{ 'Unit' | t }}</label>
                  <select id="count-unit" class="select" [(ngModel)]="countDraft.unitId">
                    @for (unit of draftUnits(countDraft.itemId); track unit.unitId) {
                      <option [ngValue]="unit.unitId">{{ unit.name }} ({{ unit.code }})</option>
                    }
                  </select>
                </div>
                <div class="field">
                  <label class="label" for="count-qty">{{ (countDraft.mode === 'count' ? 'Counted quantity' : 'Quantity') | t }}</label>
                  <input id="count-qty" class="input" type="number" min="0" step="0.001" [(ngModel)]="countDraft.quantity" />
                </div>
              </div>
              <div class="field">
                <label class="label" for="count-note">{{ (countDraft.mode === 'count' ? 'Reason or note (optional)' : 'Reason') | t }}</label>
                <input id="count-note" class="input" [(ngModel)]="countDraft.note" maxlength="300" [placeholder]="'Monthly count, spillage…' | t" />
              </div>
              <span class="hint">{{ 'On hand at' | t }} {{ location()?.name }}: {{ onHand(countDraft.itemId) }}</span>
              @if (countPlan(); as plan) {
                @if (plan.deltaBase === 0) {
                  <span class="hint">{{ 'The counted quantity matches the current balance.' | t }}</span>
                } @else {
                  <span class="hint">
                    {{ 'Difference' | t }}: {{ plan.deltaBase > 0 ? '+' : '' }}{{ plan.deltaBase }} {{ plan.baseUnitCode }}
                    @if (plan.value > 0) {
                      · {{ 'Value' | t }}: {{ money(plan.value) }} ETB
                    }
                    — {{ plan.waits ? ('This will be sent for approval before stock changes.' | t) : ('This correction will be posted immediately.' | t) }}
                  </span>
                }
              }
            </div>
          </div>
          <div class="modal-foot">
            <button class="btn btn-ghost" type="button" (click)="closeCount()">{{ 'Cancel' | t }}</button>
            <button class="btn btn-primary" type="button" [disabled]="countBusy()" (click)="saveCount()">
              <app-icon name="check" /> {{ countBusy() ? ('Saving…' | t) : ('Save correction' | t) }}
            </button>
          </div>
        </div>
      </div>
    }

    @if (sheetOpen()) {
      <div class="modal-backdrop">
        <div class="modal wide" role="dialog" aria-modal="true" aria-labelledby="sheet-title">
          <div class="modal-head">
            <div>
              <h3 id="sheet-title">{{ 'Stock count' | t }} · {{ location()?.name }}</h3>
              <p>{{ 'Fill in what you counted. Items left empty are not changed.' | t }}</p>
            </div>
            <button class="modal-close" type="button" [attr.aria-label]="'Close' | t" (click)="closeSheet()">
              <app-icon name="x" />
            </button>
          </div>
          <div class="modal-body">
            <div class="stack">
              @if (sheetError()) {
                <p class="error-text" role="alert">{{ sheetError() }}</p>
              }
              <div class="table-wrap">
                <table class="table">
                  <thead>
                    <tr>
                      <th>{{ 'Item' | t }}</th>
                      <th class="t-right">{{ 'On hand' | t }}</th>
                      <th>{{ 'Counted quantity' | t }}</th>
                      <th class="t-right">{{ 'Difference' | t }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (line of sheet; track line.itemId) {
                      <tr>
                        <td><strong>{{ itemName(line.itemId) }}</strong></td>
                        <td class="t-right">{{ onHandQuantity(line.itemId) }} {{ baseUnit(line.itemId) }}</td>
                        <td>
                          <div class="row" style="gap: 6px">
                            <input
                              class="input"
                              style="width: 110px"
                              type="number"
                              min="0"
                              step="0.001"
                              [attr.aria-label]="('Counted quantity' | t) + ': ' + itemName(line.itemId)"
                              [(ngModel)]="line.counted"
                            />
                            <select
                              class="select"
                              style="width: auto"
                              [attr.aria-label]="('Unit' | t) + ': ' + itemName(line.itemId)"
                              [(ngModel)]="line.unitId"
                            >
                              @for (unit of draftUnits(line.itemId); track unit.unitId) {
                                <option [ngValue]="unit.unitId">{{ unit.code }}</option>
                              }
                            </select>
                          </div>
                        </td>
                        <td class="t-right">
                          @if (planFor('count', line.itemId, line.unitId, line.counted); as plan) {
                            <strong>{{ plan.deltaBase > 0 ? '+' : '' }}{{ plan.deltaBase }} {{ plan.baseUnitCode }}</strong>
                            @if (plan.waits && plan.deltaBase !== 0) {
                              <div class="tiny muted">{{ 'Needs approval' | t }}</div>
                            }
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
              <div class="field">
                <label class="label" for="sheet-note">{{ 'Reason or note (optional)' | t }}</label>
                <input id="sheet-note" class="input" [(ngModel)]="sheetNote" maxlength="300" [placeholder]="'Monthly count, spillage…' | t" />
              </div>
            </div>
          </div>
          <div class="modal-foot">
            <button class="btn btn-ghost" type="button" (click)="closeSheet()">{{ 'Cancel' | t }}</button>
            <button class="btn btn-primary" type="button" [disabled]="sheetBusy()" (click)="saveSheet()">
              <app-icon name="check" /> {{ sheetBusy() ? ('Saving…' | t) : ('Save count' | t) }}
            </button>
          </div>
        </div>
      </div>
    }

    @if (thresholdOpen()) {
      <div class="modal-backdrop" (click)="closeThreshold()">
        <div class="modal" role="dialog" aria-modal="true" aria-labelledby="threshold-title" (click)="$event.stopPropagation()">
          <div class="modal-head">
            <div>
              <h3 id="threshold-title">{{ 'Adjustment approval threshold (ETB)' | t }}</h3>
              <p>{{ 'Waste, counts and corrections above this value wait for approval.' | t }}</p>
            </div>
            <button class="modal-close" type="button" [attr.aria-label]="'Close' | t" (click)="closeThreshold()">
              <app-icon name="x" />
            </button>
          </div>
          <div class="modal-body">
            <div class="stack">
              @if (thresholdError()) {
                <p class="error-text" role="alert">{{ thresholdError() }}</p>
              }
              <div class="field">
                <label class="label" for="threshold-value">{{ 'Threshold (ETB)' | t }}</label>
                <input id="threshold-value" class="input" type="number" min="0" step="0.01" [(ngModel)]="thresholdDraft" />
                <span class="hint">
                  {{ 'Zero means all waste, counts and corrections wait for approval. What people with the approval permission record themselves is posted immediately.' | t }}
                </span>
              </div>
            </div>
          </div>
          <div class="modal-foot">
            <button class="btn btn-ghost" type="button" (click)="closeThreshold()">{{ 'Cancel' | t }}</button>
            <button class="btn btn-primary" type="button" [disabled]="thresholdBusy()" (click)="saveThreshold()">
              <app-icon name="check" /> {{ thresholdBusy() ? ('Saving…' | t) : ('Save threshold' | t) }}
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

  protected readonly wasteOpen = signal(false);
  protected readonly wasteBusy = signal(false);
  protected readonly wasteError = signal('');
  protected wasteDraft: WasteDraft = { itemId: '', unitId: '', quantity: null, note: '' };

  protected readonly countOpen = signal(false);
  protected readonly countBusy = signal(false);
  protected readonly countError = signal('');
  protected countDraft: CountDraft = { mode: 'count', itemId: '', unitId: '', quantity: null, note: '' };
  protected readonly correctionModes: { value: CorrectionMode; label: string }[] = [
    { value: 'count', label: 'I counted it' },
    { value: 'add', label: 'Add stock' },
    { value: 'remove', label: 'Remove stock' },
  ];

  protected readonly sheetOpen = signal(false);
  protected readonly sheetBusy = signal(false);
  protected readonly sheetError = signal('');
  protected sheet: SheetLine[] = [];
  protected sheetNote = '';

  protected readonly thresholdOpen = signal(false);
  protected readonly thresholdBusy = signal(false);
  protected readonly thresholdError = signal('');
  protected thresholdDraft: number | null = 0;

  protected readonly decidingId = signal('');

  protected readonly fullStock = this.store.inventoryStock;
  protected readonly lowStock = this.store.inventoryLowStock;
  protected readonly adjustments = this.store.inventoryAdjustments;
  protected readonly money = money;

  protected readonly location = computed(() => this.store.inventoryLocations().find((l) => l.id === this.locationId()));

  protected readonly stock = computed(() => {
    const term = this.search().trim().toLowerCase();
    const lowOnly = this.lowOnly();
    const hideZero = this.hideZero();
    return this.fullStock().filter((row) => {
      if (term && !`${row.itemName} ${row.itemNameAm ?? ''} ${row.sku ?? ''}`.toLowerCase().includes(term)) return false;
      if (hideZero && row.quantity === 0) return false;
      if (lowOnly && !row.isLow) return false;
      return true;
    });
  });

  protected readonly hasFilters = computed(() => !!this.search().trim() || this.lowOnly() || this.hideZero());
  protected readonly lowCount = computed(() => this.stock().filter((row) => row.isLow && row.isActive).length);
  protected readonly totalValue = computed(() => this.stock().reduce((sum, row) => sum + row.stockValue, 0));
  protected readonly activeItems = computed(() => this.store.inventoryItems().filter((item) => item.isActive));
  protected readonly canAdjust = computed(() => this.store.can(InventoryPermissions.adjust));
  protected readonly canWaste = computed(() => this.store.can(InventoryPermissions.waste));
  protected readonly canApprove = computed(() => this.store.can(InventoryPermissions.approve));
  protected readonly canSettings = computed(() => this.store.can(InventoryPermissions.settingsManage));
  protected readonly threshold = computed(() => this.store.settings().inventoryAdjustmentApprovalThreshold);
  protected readonly pendingCount = computed(() => this.adjustments().filter((row) => row.status === 'PENDING').length);

  protected readonly lowStockTitle = computed(() => {
    const count = this.lowStock().length;
    return count === 1
      ? translate('{count} item is low on stock', { count })
      : translate('{count} items are low on stock', { count });
  });

  protected readonly lowStockPreview = computed(() => {
    const alerts = this.lowStock();
    const names = alerts
      .slice(0, 4)
      .map((a) => `${a.itemName} (${a.locationName}): ${a.quantity} / ${a.minQuantity} ${a.baseUnitCode}`)
      .join(' · ');
    return alerts.length > 4 ? `${names} · +${alerts.length - 4}` : names;
  });

  protected openingUnits() {
    const item = this.store.inventoryItems().find((i) => i.id === this.openingDraft.itemId);
    return item?.units ?? [];
  }

  protected draftUnits(itemId: string) {
    return this.store.inventoryItems().find((i) => i.id === itemId)?.units ?? [];
  }

  protected onHand(itemId: string): string {
    const row = this.fullStock().find((r) => r.itemId === itemId);
    return row ? `${row.quantity} ${row.baseUnitCode}` : translate('Not in stock at this store');
  }

  protected kindLabel(row: StockAdjustment): string {
    if (row.kind === 'WASTE') return translate('Waste');
    return translate(row.kind === 'CORRECTION' ? 'Correction' : 'Count');
  }

  protected when(value: string): string {
    return new Date(value).toLocaleString(locale(), { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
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
  }

  protected toggleLowOnly(): void {
    this.lowOnly.update((value) => !value);
  }

  protected toggleHideZero(): void {
    this.hideZero.update((value) => !value);
  }

  protected clearFilters(): void {
    this.search.set('');
    this.lowOnly.set(false);
    this.hideZero.set(false);
  }

  protected showLowStock(): void {
    const first = this.lowStock()[0];
    if (first && first.locationId !== this.locationId()) {
      this.locationId.set(first.locationId);
      void this.reload();
    }
    this.search.set('');
    this.hideZero.set(false);
    this.lowOnly.set(true);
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

  protected openWaste(): void {
    const item = this.activeItems()[0] ?? this.store.inventoryItems()[0];
    this.wasteDraft = {
      itemId: item?.id ?? '',
      unitId: defaultUnitId(item?.units),
      quantity: null,
      note: '',
    };
    this.wasteError.set('');
    this.wasteOpen.set(true);
  }

  protected closeWaste(): void {
    this.wasteOpen.set(false);
    this.wasteError.set('');
  }

  protected onWasteItemChange(): void {
    const item = this.store.inventoryItems().find((i) => i.id === this.wasteDraft.itemId);
    this.wasteDraft.unitId = defaultUnitId(item?.units);
  }

  protected async saveWaste(): Promise<void> {
    if (this.wasteBusy()) return;

    const draft = this.wasteDraft;
    const location = this.location();
    const quantity = Number(draft.quantity);

    if (!location) {
      this.wasteError.set(translate('This inventory location is unavailable.'));
      return;
    }
    if (!draft.itemId || !draft.unitId) {
      this.wasteError.set(translate('Choose an item and a unit.'));
      return;
    }
    if (!(quantity > 0)) {
      this.wasteError.set(translate('Enter a quantity greater than zero.'));
      return;
    }

    this.wasteError.set('');
    this.wasteBusy.set(true);
    const result = await this.store.recordInventoryWaste({
      locationId: location.id,
      itemId: draft.itemId,
      unitId: draft.unitId,
      quantity,
      note: draft.note.trim() || null,
    });
    this.wasteBusy.set(false);

    if (!result.ok) {
      this.wasteError.set(result.error);
      return;
    }

    this.closeWaste();
    this.toast.show(translate(result.data.status === 'PENDING' ? 'Waste sent for approval' : 'Waste recorded'));
    await this.reload();
  }

  protected openCount(): void {
    const item = this.activeItems()[0] ?? this.store.inventoryItems()[0];
    this.countDraft = {
      mode: 'count',
      itemId: item?.id ?? '',
      unitId: defaultUnitId(item?.units),
      quantity: null,
      note: '',
    };
    this.countError.set('');
    this.countOpen.set(true);
  }

  protected closeCount(): void {
    this.countOpen.set(false);
    this.countError.set('');
  }

  protected onCountItemChange(): void {
    const item = this.store.inventoryItems().find((i) => i.id === this.countDraft.itemId);
    this.countDraft.unitId = defaultUnitId(item?.units);
  }

  protected countPlan() {
    const draft = this.countDraft;
    return this.planFor(draft.mode, draft.itemId, draft.unitId, draft.quantity);
  }

  /** What saving would do, by the same rule as the API. */
  protected planFor(
    mode: CorrectionMode,
    itemId: string,
    unitId: string,
    entered: number | null,
  ): { deltaBase: number; value: number; baseUnitCode: string; waits: boolean } | null {
    if (!isFilled(entered)) return null;
    const item = this.store.inventoryItems().find((i) => i.id === itemId);
    const unit = item?.units.find((u) => u.unitId === unitId);
    const quantity = Number(entered);
    if (!item || !unit || Number.isNaN(quantity) || quantity < 0) return null;

    const base = round3(quantity * unit.factorToBase);
    const row = this.fullStock().find((r) => r.itemId === itemId);
    const deltaBase = mode === 'count' ? round3(base - (row?.quantity ?? 0)) : mode === 'add' ? base : -base;
    const unitCost = row?.averageCost ?? 0;
    const value = Math.round(Math.abs(deltaBase) * unitCost * 100) / 100;
    const threshold = this.threshold();
    const needsApproval = threshold <= 0 || unitCost <= 0 || value > threshold;
    return { deltaBase, value, baseUnitCode: item.baseUnitCode, waits: needsApproval && !this.canApprove() };
  }

  protected async saveCount(): Promise<void> {
    if (this.countBusy()) return;

    const { mode, itemId, unitId, ...draft } = this.countDraft;
    const location = this.location();
    const quantity = Number(draft.quantity);
    const note = draft.note.trim();

    if (!location) {
      this.countError.set(translate('This inventory location is unavailable.'));
      return;
    }
    if (!itemId || !unitId) {
      this.countError.set(translate('Choose an item and a unit.'));
      return;
    }
    if (mode === 'count' && (!isFilled(draft.quantity) || !(quantity >= 0))) {
      this.countError.set(translate('Enter the counted quantity.'));
      return;
    }
    if (mode !== 'count' && !(quantity > 0)) {
      this.countError.set(translate('Enter a quantity greater than zero.'));
      return;
    }
    if (mode !== 'count' && !note) {
      this.countError.set(translate('Say why the stock is being corrected.'));
      return;
    }
    if (this.countPlan()?.deltaBase === 0) {
      this.countError.set(translate('The counted quantity matches the current balance.'));
      return;
    }

    this.countError.set('');
    this.countBusy.set(true);
    const target = { locationId: location.id, itemId, unitId };
    const result =
      mode === 'count'
        ? await this.store.recordInventoryCountCorrection({ ...target, countedQuantity: quantity, note: note || null })
        : await this.store.recordInventoryCorrection({
            ...target,
            quantityChange: mode === 'add' ? quantity : -quantity,
            note,
          });
    this.countBusy.set(false);

    if (!result.ok) {
      this.countError.set(result.error);
      return;
    }

    this.closeCount();
    this.toast.show(translate(result.data.status === 'PENDING' ? 'Correction sent for approval' : 'Correction posted'));
    await this.reload();
  }

  protected openSheet(): void {
    this.sheet = this.activeItems().map((item) => ({ itemId: item.id, unitId: defaultUnitId(item.units), counted: null }));
    this.sheetNote = '';
    this.sheetError.set('');
    this.sheetOpen.set(true);
  }

  protected closeSheet(): void {
    this.sheetOpen.set(false);
    this.sheetError.set('');
  }

  protected async saveSheet(): Promise<void> {
    const location = this.location();
    if (this.sheetBusy() || !location) return;

    const counted = this.sheet.filter((line) => isFilled(line.counted));
    if (!counted.length) {
      this.sheetError.set(translate('Enter at least one counted quantity.'));
      return;
    }
    if (counted.some((line) => !(Number(line.counted) >= 0))) {
      this.sheetError.set(translate('Enter an amount of zero or more.'));
      return;
    }
    if (counted.every((line) => this.planFor('count', line.itemId, line.unitId, line.counted)?.deltaBase === 0)) {
      this.closeSheet();
      this.toast.show(translate('Everything you counted matches the stock.'));
      return;
    }

    this.sheetError.set('');
    this.sheetBusy.set(true);
    const result = await this.store.recordInventoryStockCount({
      locationId: location.id,
      note: this.sheetNote.trim() || null,
      lines: counted.map((line) => ({ itemId: line.itemId, unitId: line.unitId, countedQuantity: Number(line.counted) })),
    });
    this.sheetBusy.set(false);

    if (!result.ok) {
      this.sheetError.set(result.error);
      return;
    }

    this.closeSheet();
    const waiting = result.data.filter((row) => row.status === 'PENDING').length;
    this.toast.show(
      waiting
        ? translate('Count saved. {count} differences wait for approval.', { count: waiting })
        : translate('Count saved and stock updated'),
    );
    await this.reload();
  }

  protected itemName(itemId: string): string {
    return this.store.inventoryItems().find((i) => i.id === itemId)?.name ?? '';
  }

  protected baseUnit(itemId: string): string {
    return this.store.inventoryItems().find((i) => i.id === itemId)?.baseUnitCode ?? '';
  }

  protected onHandQuantity(itemId: string): number {
    return this.fullStock().find((r) => r.itemId === itemId)?.quantity ?? 0;
  }

  protected async approveAdjustment(row: StockAdjustment): Promise<void> {
    if (this.decidingId()) return;
    this.decidingId.set(row.id);
    const result = await this.store.approveInventoryAdjustment(row.id);
    this.decidingId.set('');
    if (!result.ok) {
      this.toast.show(result.error, 'error');
      return;
    }
    this.toast.show(translate('Adjustment approved'));
    await this.reload();
  }

  protected async rejectAdjustment(row: StockAdjustment): Promise<void> {
    if (this.decidingId()) return;
    this.decidingId.set(row.id);
    const result = await this.store.rejectInventoryAdjustment(row.id);
    this.decidingId.set('');
    if (!result.ok) {
      this.toast.show(result.error, 'error');
      return;
    }
    this.toast.show(translate('Adjustment rejected'));
    await this.reload();
  }

  protected openThreshold(): void {
    this.thresholdDraft = this.threshold();
    this.thresholdError.set('');
    this.thresholdOpen.set(true);
  }

  protected closeThreshold(): void {
    this.thresholdOpen.set(false);
    this.thresholdError.set('');
  }

  protected async saveThreshold(): Promise<void> {
    if (this.thresholdBusy()) return;

    const value = Number(this.thresholdDraft);
    if (this.thresholdDraft === null || Number.isNaN(value) || value < 0) {
      this.thresholdError.set(translate('Enter an amount of zero or more.'));
      return;
    }

    this.thresholdError.set('');
    this.thresholdBusy.set(true);
    const result = await this.store.saveInventorySettings({
      blockNegativeStock: this.store.settings().inventoryBlockNegativeStock,
      approvalThreshold: Math.round(value * 100) / 100,
      ...CURRENT_BRANCH_ONLY,
    });
    this.thresholdBusy.set(false);

    if (!result.ok) {
      this.thresholdError.set(result.error);
      return;
    }

    this.closeThreshold();
    this.toast.show(translate('Approval threshold saved'));
  }

  @HostListener('document:keydown.escape')
  protected onEscape(): void {
    if (this.openingOpen()) this.closeOpening();
    else if (this.wasteOpen()) this.closeWaste();
    else if (this.countOpen()) this.closeCount();
    else if (this.sheetOpen()) this.closeSheet();
    else if (this.thresholdOpen()) this.closeThreshold();
  }

  private async reload(): Promise<void> {
    if (!this.locationId()) {
      this.store.inventoryStock.set([]);
      this.store.inventoryAdjustments.set([]);
      return;
    }
    await Promise.all([
      this.store.loadInventoryStock(this.locationId()),
      this.store.loadInventoryAdjustments({ locationId: this.locationId(), pageSize: 50 }),
      this.store.loadInventoryLowStock(),
    ]);
  }
}
