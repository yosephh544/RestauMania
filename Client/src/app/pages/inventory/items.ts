import { Component, computed, HostListener, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, translate } from '../../core/i18n';
import { DEFAULT_BASE_UNIT_CODE, InventoryPermissions } from '../../core/inventory';
import {
  InventoryCategory,
  InventoryItem,
  InventoryItemInput,
  InventoryUnit,
} from '../../core/models';
import { Store } from '../../core/store';
import { ToastService } from '../../core/toast.service';
import { Icon } from '../../shared/icon';

interface PackDraft {
  unitId: string;
  quantity: number | null;
}

interface ItemDraft {
  id?: string;
  name: string;
  nameAm: string;
  sku: string;
  notes: string;
  categoryId: string;
  baseUnitId: string;
  minQuantity: number | null;
  isActive: boolean;
  packs: PackDraft[];
  defaultUnitId: string;
}

interface CategoryDraft {
  id?: string;
  name: string;
  nameAm: string;
  description: string;
  sortOrder: number | null;
  isActive: boolean;
}

@Component({
  selector: 'app-inventory-items',
  imports: [FormsModule, Icon, TranslatePipe],
  template: `
    <div class="page">
      <div class="page-head">
        <div>
          <div class="eyebrow">{{ 'Inventory' | t }}</div>
          <h1 class="page-title">{{ 'Items & categories' | t }}</h1>
          <p class="page-sub">
            {{ 'Everything the store buys, counts and converts. Recipes and stock builds on these items.' | t }}
          </p>
        </div>
        <div class="head-actions">
          <div class="search">
            <app-icon name="search" />
            <input type="search" [placeholder]="'Search items' | t" [ngModel]="query()" (ngModelChange)="query.set($event)" maxlength="60" autocomplete="off" />
          </div>
          <button class="btn btn-secondary" type="button" (click)="openCategory()" [disabled]="!canManage()">
            <app-icon name="plus" /> {{ 'Category' | t }}
          </button>
          <button
            class="btn btn-primary"
            type="button"
            (click)="openItem()"
            [disabled]="!canManage() || !store.inventoryCategories().length || !store.inventoryUnits().length"
          >
            <app-icon name="plus" /> {{ 'Add item' | t }}
          </button>
        </div>
      </div>

      <div class="grid grid-3" style="margin-bottom: 18px">
        <div class="stat-card">
          <div class="stat-label">{{ 'Items' | t }}</div>
          <div class="stat-value">{{ store.inventoryItems().length }}</div>
          <div class="stat-foot">{{ 'Tracked in the catalogue' | t }}</div>
        </div>
        <div class="stat-card">
          <div class="stat-label">{{ 'Categories' | t }}</div>
          <div class="stat-value">{{ store.inventoryCategories().length }}</div>
          <div class="stat-foot">{{ 'Grouping for counts and reports' | t }}</div>
        </div>
        <div class="stat-card">
          <div class="stat-label">{{ 'Active' | t }}</div>
          <div class="stat-value">{{ activeCount() }}</div>
          <div class="stat-foot">{{ 'Available for purchasing and recipes' | t }}</div>
        </div>
      </div>

      <div class="card">
        <div class="card-head" style="flex-wrap: wrap">
          <div class="chip-row">
            <button
              class="chip"
              type="button"
              [class.active]="categoryFilter() === 'all'"
              [attr.aria-pressed]="categoryFilter() === 'all'"
              (click)="categoryFilter.set('all')"
            >
              {{ 'All' | t }}
            </button>
            @for (category of store.inventoryCategories(); track category.id) {
              <button
                class="chip"
                type="button"
                [class.active]="categoryFilter() === category.id"
                [attr.aria-pressed]="categoryFilter() === category.id"
                (click)="categoryFilter.set(category.id)"
              >
                {{ category.name }}
              </button>
            }
          </div>
          <span class="tiny muted">{{ 'Items shown' | t }}: {{ filtered().length }}</span>
          <span class="tiny muted">{{ 'Base unit is the smallest unit stock is kept in.' | t }}</span>
        </div>

        <div class="table-wrap">
          <table class="table">
            <thead>
              <tr>
                <th>{{ 'Item' | t }}</th>
                <th>{{ 'Category' | t }}</th>
                <th>{{ 'Base unit' | t }}</th>
                <th>{{ 'Purchase units' | t }}</th>
                <th class="t-right">{{ 'Min level' | t }}</th>
                <th>{{ 'Status' | t }}</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (item of filtered(); track item.id) {
                <tr>
                  <td>
                    <strong>{{ item.name }}</strong>
                    @if (item.nameAm) {
                      <div class="tiny muted" lang="am">{{ item.nameAm }}</div>
                    }
                  </td>
                  <td>{{ item.categoryName }}</td>
                  <td>{{ item.baseUnitName }} ({{ item.baseUnitCode }})</td>
                  <td class="tiny">
                    {{ purchaseUnits(item) }}
                  </td>
                  <td class="t-right">{{ item.minQuantity }} {{ item.baseUnitCode }}</td>
                  <td>
                    <span [class]="'pill no-dot ' + (item.isActive ? 'pill-green' : 'pill-grey')">
                      {{ (item.isActive ? 'Active' : 'Inactive') | t }}
                    </span>
                  </td>
                  <td class="t-right">
                    @if (canManage()) {
                      <button class="btn btn-ghost btn-sm" type="button" (click)="openItem(item)">
                        <app-icon name="edit" /> {{ 'Edit' | t }}
                      </button>
                    }
                  </td>
                </tr>
              } @empty {
                <tr>
                  <td colspan="7">
                    <div class="empty">
                      @if (query().trim() || categoryFilter() !== 'all') {
                        <strong>{{ 'No items match these filters' | t }}</strong>
                        <span>{{ 'Adjust the search or pick another category.' | t }}</span>
                        <button class="btn btn-secondary btn-sm" type="button" (click)="clearFilters()">
                          {{ 'Clear filters' | t }}
                        </button>
                      } @else {
                        <strong>{{ 'No items yet' | t }}</strong>
                        <span>{{ 'Create categories and units, then add the items the store buys.' | t }}</span>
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

    @if (categoryOpen()) {
      <div class="modal-backdrop" (click)="closeCategory()">
        <div class="modal" role="dialog" aria-modal="true" aria-labelledby="category-title" (click)="$event.stopPropagation()">
          <div class="modal-head">
            <div>
              <h3 id="category-title">{{ categoryDraft.id ? ('Edit category' | t) : ('New category' | t) }}</h3>
              <p>{{ 'Categories keep counts and stock reports readable.' | t }}</p>
            </div>
            <button class="modal-close" type="button" [attr.aria-label]="'Close' | t" (click)="closeCategory()">
              <app-icon name="x" />
            </button>
          </div>
          <div class="modal-body">
            <div class="stack">
              @if (categoryError()) {
                <p class="error-text" role="alert">{{ categoryError() }}</p>
              }
              <div class="field">
                <label class="label" for="cat-name">{{ 'Name' | t }}</label>
                <input id="cat-name" class="input" [(ngModel)]="categoryDraft.name" maxlength="60" required />
              </div>
              <div class="field">
                <label class="label" for="cat-name-am">{{ 'Amharic name (optional)' | t }}</label>
                <input id="cat-name-am" class="input" lang="am" [(ngModel)]="categoryDraft.nameAm" maxlength="60" />
              </div>
              <div class="field">
                <label class="label">{{ 'Active' | t }}</label>
                <button
                  class="switch"
                  type="button"
                  [class.on]="categoryDraft.isActive"
                  (click)="categoryDraft.isActive = !categoryDraft.isActive"
                ><span></span></button>
              </div>
            </div>
          </div>
          <div class="modal-foot">
            <button class="btn btn-ghost" type="button" (click)="closeCategory()">{{ 'Cancel' | t }}</button>
            <button class="btn btn-primary" type="button" [disabled]="categoryBusy()" (click)="saveCategory()">
              <app-icon name="check" /> {{ categoryBusy() ? ('Saving…' | t) : ('Save category' | t) }}
            </button>
          </div>
        </div>
      </div>
    }

    @if (itemOpen()) {
      <div class="modal-backdrop" (click)="closeItem()">
        <div class="modal" role="dialog" aria-modal="true" aria-labelledby="item-title" (click)="$event.stopPropagation()">
          <div class="modal-head">
            <div>
              <h3 id="item-title">{{ itemDraft.id ? ('Edit item' | t) : ('New inventory item' | t) }}</h3>
              <p>{{ 'Count stock in its smallest unit, then add any bigger packs you buy it in.' | t }}</p>
            </div>
            <button class="modal-close" type="button" [attr.aria-label]="'Close' | t" (click)="closeItem()">
              <app-icon name="x" />
            </button>
          </div>
          <div class="modal-body">
            @if (itemError()) {
              <p class="error-text" role="alert" style="margin-bottom: 10px">{{ itemError() }}</p>
            }
            <div class="grid grid-2" style="gap: 12px">
              <div class="field">
                <label class="label" for="inv-name">{{ 'Name' | t }}</label>
                <input id="inv-name" class="input" [(ngModel)]="itemDraft.name" maxlength="80" required />
              </div>
              <div class="field">
                <label class="label" for="inv-name-am">{{ 'Amharic name (optional)' | t }}</label>
                <input id="inv-name-am" class="input" lang="am" [(ngModel)]="itemDraft.nameAm" maxlength="80" />
              </div>
              <div class="field">
                <label class="label" for="inv-category">{{ 'Category' | t }}</label>
                <select id="inv-category" class="select" [(ngModel)]="itemDraft.categoryId">
                  @for (category of store.inventoryCategories(); track category.id) {
                    <option [ngValue]="category.id">{{ category.name }}</option>
                  }
                </select>
              </div>
              <div class="field">
                <label class="label" for="inv-base-unit">{{ 'Base unit' | t }}</label>
                <select id="inv-base-unit" class="select" [(ngModel)]="itemDraft.baseUnitId" (ngModelChange)="onBaseUnitChange()">
                  @for (unit of store.inventoryUnits(); track unit.id) {
                    <option [ngValue]="unit.id">{{ unit.name }} ({{ unit.code }})</option>
                  }
                </select>
                <span class="hint">{{ 'The smallest unit you count this item in.' | t }}</span>
              </div>
              <div class="field">
                <label class="label" for="inv-min">{{ 'Minimum level' | t }}</label>
                <input id="inv-min" class="input" type="number" min="0" step="0.001" [(ngModel)]="itemDraft.minQuantity" max="999999" />
              </div>
              <div class="field">
                <label class="label">{{ 'Active' | t }}</label>
                <button
                  class="switch"
                  type="button"
                  [class.on]="itemDraft.isActive"
                  (click)="itemDraft.isActive = !itemDraft.isActive"
                ><span></span></button>
              </div>
            </div>

            <div class="field" style="margin-top: 14px">
              <label class="label">{{ 'Larger packs (optional)' | t }}</label>
              @if (itemDraft.packs.length) {
                <div class="stack" style="gap: 8px">
                  @for (pack of itemDraft.packs; track pack) {
                    <div style="display: flex; align-items: center; gap: 8px; flex-wrap: wrap">
                      <span>1</span>
                      <select class="select" style="max-width: 180px" [ngModel]="pack.unitId" (ngModelChange)="setPackUnit(pack, $event)">
                        @for (unit of packUnitOptions(pack); track unit.id) {
                          <option [ngValue]="unit.id">{{ unit.name }} ({{ unit.code }})</option>
                        }
                      </select>
                      <span>=</span>
                      <input
                        class="input"
                        style="max-width: 110px"
                        type="number"
                        min="0"
                        step="0.001"
                        [ngModel]="pack.quantity"
                        (ngModelChange)="setPackQuantity(pack, $event)"
                      />
                      <span>{{ baseUnitCode() }}</span>
                      <button class="btn btn-ghost btn-sm" type="button" (click)="removePack(pack)">
                        <app-icon name="x" /> {{ 'Remove' | t }}
                      </button>
                    </div>
                  }
                </div>
              } @else {
                <p class="hint" style="margin: 0">{{ 'No packs. This item is bought in its base unit.' | t }}</p>
              }
              <div style="margin-top: 8px">
                <button class="btn btn-secondary btn-sm" type="button" [disabled]="!packUnitOptions().length" (click)="addPack()">
                  <app-icon name="plus" /> {{ 'Add pack' | t }}
                </button>
              </div>
              <span class="hint">
                {{ 'Example: counting in ML, one L pack = 1000 ML.' | t }}
              </span>
            </div>

            @if (itemDraft.packs.length) {
              <div class="field" style="margin-top: 14px">
                <label class="label" for="inv-default-unit">{{ 'Usually bought as' | t }}</label>
                <select id="inv-default-unit" class="select" [(ngModel)]="itemDraft.defaultUnitId">
                  <option [ngValue]="itemDraft.baseUnitId">{{ unitLabel(itemDraft.baseUnitId) }}</option>
                  @for (pack of itemDraft.packs; track pack) {
                    <option [ngValue]="pack.unitId">{{ unitLabel(pack.unitId) }}</option>
                  }
                </select>
              </div>
            }
          </div>
          <div class="modal-foot">
            <button class="btn btn-ghost" type="button" (click)="closeItem()">{{ 'Cancel' | t }}</button>
            <button class="btn btn-primary" type="button" [disabled]="itemBusy()" (click)="saveItem()">
              <app-icon name="check" /> {{ itemBusy() ? ('Saving…' | t) : ('Save item' | t) }}
            </button>
          </div>
        </div>
      </div>
    }
  `,
})
export class InventoryItemsPage implements OnInit {
  protected readonly store = inject(Store);
  private readonly toast = inject(ToastService);

  protected readonly query = signal('');
  protected readonly categoryFilter = signal<'all' | string>('all');
  protected readonly categoryOpen = signal(false);
  protected readonly itemOpen = signal(false);
  protected readonly categoryBusy = signal(false);
  protected readonly itemBusy = signal(false);
  protected readonly categoryError = signal('');
  protected readonly itemError = signal('');

  protected categoryDraft: CategoryDraft = this.blankCategory();
  protected itemDraft: ItemDraft = this.blankItem();

  protected readonly canManage = computed(() => this.store.can(InventoryPermissions.itemsManage));
  protected readonly activeCount = computed(() => this.store.inventoryItems().filter((i) => i.isActive).length);

  protected clearFilters(): void {
    this.query.set('');
    this.categoryFilter.set('all');
  }

  @HostListener('document:keydown.escape')
  protected onEscape(): void {
    if (this.categoryOpen()) this.closeCategory();
    else if (this.itemOpen()) this.closeItem();
  }

  protected closeCategory(): void {
    this.categoryOpen.set(false);
    this.categoryError.set('');
  }

  protected closeItem(): void {
    this.itemOpen.set(false);
    this.itemError.set('');
  }

  protected baseUnitCode(): string {
    return this.store.inventoryUnits().find((u) => u.id === this.itemDraft.baseUnitId)?.code ?? '';
  }

  protected unitLabel(unitId: string): string {
    const unit = this.store.inventoryUnits().find((u) => u.id === unitId);
    return unit ? `${unit.name} (${unit.code})` : '';
  }

  protected packUnitOptions(current?: PackDraft): InventoryUnit[] {
    const base = this.store.inventoryUnits().find((u) => u.id === this.itemDraft.baseUnitId);
    if (!base) return [];
    const used = new Set(this.itemDraft.packs.filter((p) => p !== current).map((p) => p.unitId));
    return this.store.inventoryUnits().filter(
      (u) => u.kind === base.kind && u.id !== base.id && !used.has(u.id),
    );
  }

  protected addPack(): void {
    const next = this.packUnitOptions()[0];
    if (!next) return;
    const first = this.itemDraft.packs.length === 0;
    this.itemDraft.packs = [...this.itemDraft.packs, { unitId: next.id, quantity: null }];
    if (first) this.itemDraft.defaultUnitId = next.id;
  }

  protected removePack(pack: PackDraft): void {
    this.itemDraft.packs = this.itemDraft.packs.filter((p) => p !== pack);
    if (this.itemDraft.defaultUnitId === pack.unitId) this.itemDraft.defaultUnitId = this.itemDraft.baseUnitId;
  }

  protected setPackUnit(pack: PackDraft, unitId: string): void {
    if (this.itemDraft.defaultUnitId === pack.unitId) this.itemDraft.defaultUnitId = unitId;
    pack.unitId = unitId;
  }

  protected setPackQuantity(pack: PackDraft, value: number | null): void {
    pack.quantity = value;
  }

  protected readonly filtered = computed(() => {
    const search = this.query().trim().toLowerCase();
    const category = this.categoryFilter();
    return this.store.inventoryItems().filter((item) => {
      if (category !== 'all' && item.categoryId !== category) return false;
      if (!search) return true;
      return `${item.name} ${item.nameAm ?? ''}`.toLowerCase().includes(search);
    });
  });

  async ngOnInit(): Promise<void> {
    await this.store.loadInventoryCatalogue();
  }

  protected purchaseUnits(item: InventoryItem): string {
    return item.units
      .filter((u) => u.unitId !== item.baseUnitId)
      .map((u) => `1 ${u.code} = ${u.factorToBase} ${item.baseUnitCode}`)
      .join(' · ') || '—';
  }

  protected openCategory(category?: InventoryCategory): void {
    if (!this.canManage()) return;
    this.categoryDraft = category
      ? {
          id: category.id,
          name: category.name,
          nameAm: category.nameAm ?? '',
          description: category.description ?? '',
          sortOrder: category.sortOrder,
          isActive: category.isActive,
        }
      : this.blankCategory();
    this.categoryError.set('');
    this.categoryOpen.set(true);
  }

  protected async saveCategory(): Promise<void> {
    if (this.categoryBusy()) return;
    if (!this.categoryDraft.name.trim()) {
      this.categoryError.set(translate('Give the category a name.'));
      return;
    }

    this.categoryError.set('');
    this.categoryBusy.set(true);
    const result = await this.store.saveInventoryCategory({
      name: this.categoryDraft.name.trim(),
      nameAm: this.categoryDraft.nameAm.trim() || null,
      description: this.categoryDraft.description.trim() || null,
      sortOrder: Number(this.categoryDraft.sortOrder) || 0,
      isActive: this.categoryDraft.isActive,
    }, this.categoryDraft.id);
    this.categoryBusy.set(false);

    if (!result.ok) {
      this.categoryError.set(result.error);
      return;
    }

    this.closeCategory();
    this.toast.show(translate(this.categoryDraft.id ? 'Category updated' : 'Category added'));
  }

  protected openItem(item?: InventoryItem): void {
    if (!this.canManage()) return;
    if (item) {
      this.itemDraft = {
        id: item.id,
        name: item.name,
        nameAm: item.nameAm ?? '',
        sku: item.sku ?? '',
        notes: item.notes ?? '',
        categoryId: item.categoryId,
        baseUnitId: item.baseUnitId,
        minQuantity: item.minQuantity,
        isActive: item.isActive,
        packs: item.units
          .filter((u) => u.unitId !== item.baseUnitId)
          .map((u) => ({ unitId: u.unitId, quantity: u.factorToBase })),
        defaultUnitId: item.units.find((u) => u.isDefaultPurchase)?.unitId ?? item.baseUnitId,
      };
    } else {
      this.itemDraft = this.blankItem();
    }
    this.itemError.set('');
    this.itemOpen.set(true);
  }

  protected onBaseUnitChange(): void {
    const base = this.store.inventoryUnits().find((u) => u.id === this.itemDraft.baseUnitId);
    if (!base) return;

    const valid = new Set(
      this.store.inventoryUnits()
        .filter((u) => u.kind === base.kind && u.id !== base.id)
        .map((u) => u.id),
    );
    this.itemDraft.packs = this.itemDraft.packs.filter((p) => valid.has(p.unitId));
    if (
      this.itemDraft.defaultUnitId !== base.id &&
      !this.itemDraft.packs.some((p) => p.unitId === this.itemDraft.defaultUnitId)
    ) {
      this.itemDraft.defaultUnitId = base.id;
    }
  }

  protected async saveItem(): Promise<void> {
    if (this.itemBusy()) return;
    const draft = this.itemDraft;
    if (!draft.name.trim()) {
      this.itemError.set(translate('Give the item a name.'));
      return;
    }
    if (!draft.categoryId || !draft.baseUnitId) {
      this.itemError.set(translate('Choose a category and a base unit.'));
      return;
    }

    let input: InventoryItemInput;
    try {
      const defaultUnitId =
        draft.defaultUnitId === draft.baseUnitId || draft.packs.some((p) => p.unitId === draft.defaultUnitId)
          ? draft.defaultUnitId
          : draft.baseUnitId;

      const units = [
        { unitId: draft.baseUnitId, factorToBase: 1, isDefaultPurchase: defaultUnitId === draft.baseUnitId },
        ...draft.packs.map((pack) => {
          const quantity = Number(pack.quantity);
          if (!(quantity > 0)) throw new Error(translate('Each pack must hold more than zero.'));
          return {
            unitId: pack.unitId,
            factorToBase: quantity,
            isDefaultPurchase: defaultUnitId === pack.unitId,
          };
        }),
      ];

      input = {
        name: draft.name.trim(),
        nameAm: draft.nameAm.trim() || null,
        sku: draft.sku.trim() || null,
        notes: draft.notes.trim() || null,
        categoryId: draft.categoryId,
        baseUnitId: draft.baseUnitId,
        minQuantity: Math.max(0, Number(draft.minQuantity) || 0),
        isActive: draft.isActive,
        units,
      };
    } catch (error) {
      this.itemError.set((error as Error).message);
      return;
    }

    this.itemError.set('');
    this.itemBusy.set(true);
    const result = await this.store.saveInventoryItem(input, draft.id);
    this.itemBusy.set(false);

    if (!result.ok) {
      this.itemError.set(result.error);
      return;
    }

    this.closeItem();
    this.toast.show(translate(draft.id ? 'Item updated' : 'Item added'));
  }

  private blankCategory(): CategoryDraft {
    return { name: '', nameAm: '', description: '', sortOrder: 0, isActive: true };
  }

  private blankItem(): ItemDraft {
    const category = this.store.inventoryCategories().find((c) => c.isActive) ?? this.store.inventoryCategories()[0];
    const unit = this.store.inventoryUnits().find((u) => u.code === DEFAULT_BASE_UNIT_CODE) ?? this.store.inventoryUnits()[0];
    return {
      name: '',
      nameAm: '',
      sku: '',
      notes: '',
      categoryId: category?.id ?? '',
      baseUnitId: unit?.id ?? '',
      minQuantity: 0,
      isActive: true,
      packs: [],
      defaultUnitId: unit?.id ?? '',
    };
  }
}
