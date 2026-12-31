import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../core/i18n';
import { InventoryPermissions } from '../../core/inventory';
import { money } from '../../core/models';
import { Store } from '../../core/store';
import { StoreSetup } from '../../shared/store-setup';

@Component({
  selector: 'app-inventory-stores',
  imports: [RouterLink, StoreSetup, TranslatePipe],
  template: `
    <div class="page">
      <div class="page-head">
        <div>
          <div class="eyebrow">{{ 'Inventory' | t }}</div>
          <h1 class="page-title">{{ 'Stores' | t }}</h1>
          <p class="page-sub">{{ 'Set up where stock is kept and which branches use it.' | t }}</p>
        </div>
      </div>
      <app-store-setup />

      <div class="card" style="margin-top: 18px">
        <div class="card-head">
          <div>
            <div class="card-title">{{ 'Inventory rules for this branch' | t }}</div>
          </div>
          @if (canManage()) {
            <a class="btn btn-secondary btn-sm" routerLink="/admin/settings">{{ 'Change rules' | t }}</a>
          }
        </div>
        <div class="card-pad stack">
          <div class="between">
            <span class="small">{{ 'Block preparation on insufficient stock' | t }}</span>
            <strong class="small">{{ (settings().inventoryBlockNegativeStock ? 'On' : 'Off') | t }}</strong>
          </div>
          <div class="between">
            <span class="small">{{ 'Adjustment approval threshold (ETB)' | t }}</span>
            <strong class="small">{{ money(settings().inventoryAdjustmentApprovalThreshold) }}</strong>
          </div>
        </div>
      </div>
    </div>
  `,
})
export class InventoryStoresPage {
  private readonly store = inject(Store);

  protected readonly money = money;
  protected readonly settings = this.store.settings;
  protected readonly canManage = computed(() => this.store.can(InventoryPermissions.settingsManage));
}
