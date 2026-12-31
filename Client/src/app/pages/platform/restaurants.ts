import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../core/api.service';
import { assetUrl } from '../../core/api.config';
import { isDigits, isOptionalPhone } from '../../core/input-guard';
import { Role, ROLE_LABEL, roleFrom } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { Icon } from '../../shared/icon';
import { QrMenuCard } from '../../shared/qr-menu-card';

interface RestaurantSummary {
  id: string;
  name: string;
  slug: string;
  logoUrl?: string | null;
  coverImageUrl?: string | null;
  city?: string | null;
  country?: string | null;
  isActive: boolean;
  branchCount: number;
  staffCount: number;
  menuItemCount: number;
  tableCount: number;
  hasOwner: boolean;
  inventoryAllowed: boolean;
  onlineServicesAllowed: boolean;
  financeAllowed: boolean;
  onboardingCompleted: number;
  onboardingTotal: number;
  createdAt: string;
}

interface Onboarding {
  profileComplete: boolean;
  hasBranch: boolean;
  hasOwner: boolean;
  hasMenu: boolean;
  hasTables: boolean;
  completed: number;
  total: number;
}

interface RestaurantPhoto {
  id: string;
  restaurantId: string;
  url: string;
  caption?: string | null;
  sortOrder: number;
}

interface Branch {
  id: string;
  restaurantId: string;
  name: string;
  code: string;
  phone?: string | null;
  address?: string | null;
  city?: string | null;
  mapUrl?: string | null;
  isActive: boolean;
}

interface RestaurantDetail extends RestaurantSummary {
  description?: string | null;
  phone?: string | null;
  email?: string | null;
  website?: string | null;
  address?: string | null;
  onboarding: Onboarding;
  branches: Branch[];
  photos: RestaurantPhoto[];
}

interface PlatformUser {
  id: string;
  restaurantId?: string | null;
  branchId?: string | null;
  branchIds?: string[];
  fullName: string;
  username: string;
  phone?: string | null;
  role: string;
  isActive: boolean;
  hasPassword: boolean;
  createdAt: string;
  defaultShifts: { id: string; name: string }[];
}

interface ShiftOption {
  id: string;
  name: string;
  startMinutes: number;
  endMinutes: number;
  isActive: boolean;
  branchLabel?: string;
}

interface PlatformSettings {
  restaurant: string;
  branch: string;
  phone?: string | null;
  address?: string | null;
  taxRate: number;
  pricesIncludeTax: boolean;
  serviceCharge: number;
  takeawayFee: number;
  tipPresets: number[];
  cash: boolean;
  qr: boolean;
  phonePay: boolean;
  webhookSecret?: string | null;
  telebirr?: string | null;
  cbe?: string | null;
  accountName?: string | null;
  paymentQr?: string | null;
  inventoryAllowed: boolean;
  inventoryBlockNegativeStock: boolean;
  inventoryAdjustmentApprovalThreshold: number;
}

type PlatformTab = 'profile' | 'branches' | 'team' | 'settings';

@Component({
  selector: 'app-platform-restaurants',
  imports: [FormsModule, Icon, QrMenuCard],
  template: `
    <div class="page">
      @if (selected(); as restaurant) {
        <div class="page-head">
          <div>
            <button class="back-link" type="button" (click)="closeDetail()">
              <app-icon name="arrow-left" /> All restaurants
            </button>
            <h1 class="page-title">
              {{ restaurant.name }}
              <small>{{ restaurant.slug }}</small>
            </h1>
            <p class="page-sub">
              {{ restaurant.city || 'No city' }} · {{ restaurant.branches.length }} branch(es)
            </p>
          </div>
          <div class="head-actions">
            <span class="pill no-dot pill-grey">
              Setup {{ restaurant.onboarding.completed }}/{{ restaurant.onboarding.total }}
            </span>
            <span [class]="'pill no-dot ' + (restaurant.isActive ? 'pill-green' : 'pill-red')">
              {{ restaurant.isActive ? 'Active' : 'Suspended' }}
            </span>
            <button class="btn btn-secondary" type="button" [disabled]="busy()" (click)="toggleRestaurant(restaurant)">
              {{ restaurant.isActive ? 'Suspend' : 'Activate' }}
            </button>
          </div>
        </div>

        <div class="seg" style="margin-bottom: 16px">
          <button type="button" [class.active]="tab() === 'profile'" (click)="tab.set('profile')">Brand profile</button>
          <button type="button" [class.active]="tab() === 'branches'" (click)="openTab('branches')">Branches</button>
          <button type="button" [class.active]="tab() === 'team'" (click)="openTab('team')">Team</button>
          <button type="button" [class.active]="tab() === 'settings'" (click)="openTab('settings')">Settings</button>
        </div>

        @if (error()) {
          <div class="pill pill-red" style="margin-bottom: 14px">{{ error() }}</div>
        }

        @if (tab() === 'profile') {
          <div class="card" style="margin-bottom: 16px">
            <div class="card-head">
              <div>
                <div class="card-title">Brand identity</div>
                <div class="card-sub">Name, story and contact details shown to guests.</div>
              </div>
              <div class="head-actions">
                <button class="btn btn-primary" type="button" [disabled]="busy()" (click)="saveProfile()">
                  <app-icon name="check" /> Save profile
                </button>
              </div>
            </div>
            <div class="card-pad">
              <div class="grid grid-2" style="gap: 12px">
                <div class="field">
                  <label class="label">Restaurant name</label>
                  <input class="input" [(ngModel)]="profile.name" maxlength="80" required />
                </div>
                <div class="field">
                  <label class="label">Public slug</label>
                  <input class="input" [(ngModel)]="profile.slug" placeholder="my-restaurant" maxlength="40" data-format="slug" pattern="[a-z0-9]+(-[a-z0-9]+)*" spellcheck="false" autocapitalize="none" />
                  <span class="hint">Used by the public menu link.</span>
                </div>
                <div class="field">
                  <label class="label">Phone</label>
                  <input class="input" [(ngModel)]="profile.phone" type="tel" inputmode="tel" maxlength="13" minlength="9" data-format="phone" pattern="\+?[0-9]{9,12}" autocomplete="tel" placeholder="09xx xxx xxx" />
                </div>
                <div class="field">
                  <label class="label">Email</label>
                  <input class="input" type="email" [(ngModel)]="profile.email" maxlength="120" autocomplete="email" />
                </div>
                <div class="field">
                  <label class="label">Website</label>
                  <input class="input" [(ngModel)]="profile.website" maxlength="200" inputmode="url" placeholder="https://…" />
                </div>
                <div class="field">
                  <label class="label">City</label>
                  <input class="input" [(ngModel)]="profile.city" maxlength="60" />
                </div>
                <div class="field">
                  <label class="label">Country</label>
                  <input class="input" [(ngModel)]="profile.country" maxlength="60" />
                </div>
                <div class="field">
                  <label class="label">Address</label>
                  <input class="input" [(ngModel)]="profile.address" maxlength="160" />
                </div>
              </div>
              <div class="field" style="margin-top: 12px">
                <label class="label">Description</label>
                <textarea class="input" rows="3" [(ngModel)]="profile.description" maxlength="600"></textarea>
              </div>
            </div>
          </div>

          <div class="card" style="margin-bottom: 16px">
            <div class="card-head">
              <div>
                <div class="card-title">Logo &amp; cover</div>
                <div class="card-sub">PNG, JPEG, WebP or GIF up to 5 MB.</div>
              </div>
            </div>
            <div class="card-pad">
              <div class="grid grid-2" style="gap: 16px">
                <div>
                  <div class="label">Logo</div>
                  <div class="brand-preview">
                    @if (restaurant.logoUrl) {
                      <img [src]="asset(restaurant.logoUrl)" alt="Restaurant logo" />
                    } @else {
                      <app-icon name="logo" />
                    }
                  </div>
                  <div class="head-actions" style="margin-top: 10px">
                    <label class="btn btn-secondary" [class.disabled]="busy()">
                      <app-icon name="edit" /> Upload
                      <input type="file" accept="image/*" hidden [disabled]="busy()" (change)="uploadLogo($event)" />
                    </label>
                    @if (restaurant.logoUrl) {
                      <button class="btn btn-ghost" type="button" [disabled]="busy()" (click)="removeLogo()">Remove</button>
                    }
                  </div>
                </div>
                <div>
                  <div class="label">Cover image</div>
                  <div class="cover-preview">
                    @if (restaurant.coverImageUrl) {
                      <img [src]="asset(restaurant.coverImageUrl)" alt="Restaurant cover" />
                    } @else {
                      <span>No cover image</span>
                    }
                  </div>
                  <div class="head-actions" style="margin-top: 10px">
                    <label class="btn btn-secondary" [class.disabled]="busy()">
                      <app-icon name="edit" /> Upload
                      <input type="file" accept="image/*" hidden [disabled]="busy()" (change)="uploadCover($event)" />
                    </label>
                    @if (restaurant.coverImageUrl) {
                      <button class="btn btn-ghost" type="button" [disabled]="busy()" (click)="removeCover()">Remove</button>
                    }
                  </div>
                </div>
              </div>
            </div>
          </div>

          <div class="card">
            <div class="card-head">
              <div>
                <div class="card-title">Gallery</div>
                <div class="card-sub">{{ restaurant.photos.length }} photo(s) for the restaurant profile.</div>
              </div>
              <label class="btn btn-secondary" [class.disabled]="busy()">
                <app-icon name="plus" /> Add photo
                <input type="file" accept="image/*" hidden [disabled]="busy()" (change)="uploadPhoto($event)" />
              </label>
            </div>
            <div class="card-pad">
              @if (restaurant.photos.length) {
                <div class="gallery">
                  @for (photo of restaurant.photos; track photo.id) {
                    <div class="gallery-item">
                      <img [src]="asset(photo.url)" [alt]="photo.caption || 'Restaurant photo'" />
                      <button type="button" title="Remove photo" [disabled]="busy()" (click)="removePhoto(photo)">
                        <app-icon name="trash" />
                      </button>
                    </div>
                  }
                </div>
              } @else {
                <div class="empty">
                  <app-icon name="bag" />
                  <strong>No photos yet</strong>
                  <p>Add photos of the venue, dishes and dining rooms.</p>
                </div>
              }
            </div>
          </div>
        }

        @if (tab() === 'branches') {
          <div class="card">
            <div class="card-head">
              <div>
                <div class="card-title">Branches</div>
                <div class="card-sub">Each branch keeps its own tables, orders, stock and settings.</div>
              </div>
              <button class="btn btn-primary" type="button" (click)="openBranch()">
                <app-icon name="plus" /> New branch
              </button>
            </div>
            <div class="table-wrap">
              <table class="table">
                <thead>
                  <tr>
                    <th>Branch</th>
                    <th>Code</th>
                    <th>Phone</th>
                    <th>City</th>
                    <th>Status</th>
                    <th class="t-right">Actions</th>
                  </tr>
                </thead>
                <tbody>
                  @for (branch of restaurant.branches; track branch.id) {
                    <tr>
                      <td>
                        <strong>{{ branch.name }}</strong>
                        @if (branch.code === 'MAIN') {
                          <span class="pill no-dot pill-grey" style="margin-left: 6px">Main</span>
                        }
                      </td>
                      <td>{{ branch.code }}</td>
                      <td>{{ branch.phone || '—' }}</td>
                      <td>{{ branch.city || '—' }}</td>
                      <td>
                        <span [class]="'pill no-dot ' + (branch.isActive ? 'pill-green' : 'pill-red')">
                          {{ branch.isActive ? 'Active' : 'Suspended' }}
                        </span>
                      </td>
                      <td class="t-right">
                        <button class="btn btn-ghost btn-sm" type="button" (click)="openBranch(branch)">Edit</button>
                        <button class="btn btn-ghost btn-sm" type="button" [disabled]="busy()" (click)="toggleBranch(branch)">
                          {{ branch.isActive ? 'Suspend' : 'Activate' }}
                        </button>
                      </td>
                    </tr>
                  } @empty {
                    <tr>
                      <td colspan="6">
                        <div class="empty">
                          <app-icon name="table" />
                          <strong>No branches yet</strong>
                          <p>Add the first location before creating staff accounts.</p>
                        </div>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </div>
        }

        @if (tab() === 'team') {
          <div class="card">
            <div class="card-head">
              <div>
                <div class="card-title">Team</div>
                <div class="card-sub">Staff accounts for this restaurant. Owners work across every branch; managers can cover several.</div>
              </div>
              <div class="head-actions">
                <button class="btn btn-ghost" type="button" (click)="loadTeam()">Refresh</button>
                <button class="btn btn-primary" type="button" (click)="openUser()">
                  <app-icon name="plus" /> New staff
                </button>
              </div>
            </div>
            <div class="table-wrap">
              <table class="table">
                <thead>
                  <tr>
                    <th>Name</th>
                    <th>Username</th>
                    <th>Role</th>
                    <th>Branch</th>
                    <th>Status</th>
                    <th class="t-right">Actions</th>
                  </tr>
                </thead>
                <tbody>
                  @for (member of team(); track member.id) {
                    <tr>
                      <td>
                        <strong>{{ member.fullName }}</strong>
                        @if (member.phone) {
                          <div class="hint">{{ member.phone }}</div>
                        }
                      </td>
                      <td>&#64;{{ member.username }}</td>
                      <td>{{ roleLabel(member.role) }}</td>
                      <td>
                        @if (isOwnerRole(member.role)) {
                          <span class="pill no-dot pill-grey">All branches</span>
                        } @else if (isManagerRole(member.role)) {
                          {{ branchNames(member) }}
                        } @else {
                          {{ branchName(member.branchId) }}
                        }
                      </td>
                      <td>
                        <span [class]="'pill no-dot ' + (member.isActive ? 'pill-green' : 'pill-red')">
                          {{ member.isActive ? 'Active' : 'Inactive' }}
                        </span>
                      </td>
                      <td class="t-right">
                        <button class="btn btn-ghost btn-sm" type="button" (click)="openUser(member)">Edit</button>
                        <button class="btn btn-ghost btn-sm" type="button" [disabled]="busy()" (click)="toggleUser(member)">
                          {{ member.isActive ? 'Deactivate' : 'Activate' }}
                        </button>
                      </td>
                    </tr>
                  } @empty {
                    <tr>
                      <td colspan="6">
                        <div class="empty">
                          <app-icon name="users" />
                          <strong>No staff yet</strong>
                          <p>Create the owner account, then add the branch team.</p>
                        </div>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </div>
        }

        @if (tab() === 'settings') {
          <div class="card" style="margin-bottom: 16px">
            <div class="card-head">
              <div>
                <div class="card-title">Platform modules</div>
                <div class="card-sub">Restaurant-wide capabilities. Enabling a module turns it on for every branch.</div>
              </div>
              <button class="btn btn-primary" type="button" [disabled]="busy()" (click)="saveModules()">
                <app-icon name="check" /> Save modules
              </button>
            </div>
            <div class="card-pad">
              <div class="between">
                <span>
                  <strong class="small">Inventory module</strong>
                  <span class="hint" style="display: block">Stock, purchasing, transfers and recipes for every branch.</span>
                </span>
                <button
                  class="switch"
                  type="button"
                  [class.on]="moduleInventoryAllowed()"
                  (click)="moduleInventoryAllowed.set(!moduleInventoryAllowed())"
                ><span></span></button>
              </div>
              @if (!moduleInventoryAllowed()) {
                <p class="hint" style="margin-top: 10px">
                  Inventory is withdrawn for this restaurant. Branches cannot enable it until it is available again.
                </p>
              }

              <div class="divider"></div>

              <div class="between">
                <span>
                  <strong class="small">Online ordering &amp; booking</strong>
                  <span class="hint" style="display: block">Lets customers order and book a table from the public menu link and QR code. The menu itself is always public.</span>
                </span>
                <button
                  class="switch"
                  type="button"
                  [class.on]="moduleOnlineServicesAllowed()"
                  (click)="moduleOnlineServicesAllowed.set(!moduleOnlineServicesAllowed())"
                ><span></span></button>
              </div>
              @if (!moduleOnlineServicesAllowed()) {
                <p class="hint" style="margin-top: 10px">
                  Customers can view the menu but cannot order or book online.
                </p>
              }

              <div class="divider"></div>

              <div class="between">
                <span>
                  <strong class="small">Finance module</strong>
                  <span class="hint" style="display: block">Expenses, other income, payroll and the profit report for every branch.</span>
                </span>
                <button
                  class="switch"
                  type="button"
                  [class.on]="moduleFinanceAllowed()"
                  (click)="moduleFinanceAllowed.set(!moduleFinanceAllowed())"
                ><span></span></button>
              </div>
              @if (!moduleFinanceAllowed()) {
                <p class="hint" style="margin-top: 10px">
                  Finance is hidden for this restaurant. Anything already recorded is kept.
                </p>
              }
            </div>
          </div>

          <div style="margin-bottom: 16px">
            <app-qr-menu-card
              [slug]="restaurant.slug"
              [restaurantName]="restaurant.name"
              [branches]="restaurant.branches"
              [onlineServices]="restaurant.onlineServicesAllowed"
            />
          </div>

          <div class="card">
            <div class="card-head">
              <div>
                <div class="card-title">Operations settings</div>
                <div class="card-sub">Tax, service charges, payment methods and inventory per branch.</div>
              </div>
              <div class="head-actions">
                <select class="select" [ngModel]="settingsBranchId" (ngModelChange)="onSettingsBranchChange($event)">
                  <option value="" disabled>Choose a branch</option>
                  @for (branch of restaurant.branches; track branch.id) {
                    <option [value]="branch.id">{{ branch.name }} ({{ branch.code }})</option>
                  }
                </select>
                @if (applyConfirm()) {
                  <button class="btn btn-secondary" type="button" (click)="applyConfirm.set(false)">Cancel</button>
                  <button class="btn btn-primary" type="button" [disabled]="busy()" (click)="applyToAllBranches()">
                    {{ busy() ? 'Applying…' : 'Confirm copy' }}
                  </button>
                } @else {
                  <button
                    class="btn btn-secondary"
                    type="button"
                    [disabled]="busy() || !settingsDraft || restaurant.branches.length < 2"
                    (click)="applyConfirm.set(true)"
                  >
                    <app-icon name="transfer" /> Apply to all
                  </button>
                }
                <button class="btn btn-primary" type="button" [disabled]="busy() || !settingsDraft" (click)="saveSettings()">
                  <app-icon name="check" /> Save settings
                </button>
              </div>
            </div>

            @if (applyConfirm()) {
              <div class="card-pad" style="padding-bottom: 0">
                <div class="pill pill-grey">
                  Copy tax, payment, tip and inventory settings from this branch to every other branch? Their current values will be overwritten.
                </div>
              </div>
            }

            @if (settingsDraft; as form) {
              <div class="card-pad">
                <div class="grid grid-2" style="gap: 12px">
                  <div class="field">
                    <label class="label">Restaurant name</label>
                    <input class="input" [(ngModel)]="form.restaurant" maxlength="80" required />
                  </div>
                  <div class="field">
                    <label class="label">Branch name</label>
                    <input class="input" [(ngModel)]="form.branch" maxlength="60" />
                  </div>
                  <div class="field">
                    <label class="label">Phone</label>
                    <input class="input" [(ngModel)]="form.phone" type="tel" inputmode="tel" maxlength="13" minlength="9" data-format="phone" pattern="\+?[0-9]{9,12}" autocomplete="tel" placeholder="09xx xxx xxx" />
                  </div>
                  <div class="field">
                    <label class="label">Address</label>
                    <input class="input" [(ngModel)]="form.address" maxlength="160" />
                  </div>
                  <div class="field">
                    <label class="label">VAT rate (%)</label>
                    <input class="input" type="number" min="0" max="100" [(ngModel)]="form.taxRate" step="1" />
                  </div>
                  <div class="field">
                    <label class="label">Service charge (%)</label>
                    <input class="input" type="number" min="0" max="100" [(ngModel)]="form.serviceCharge" step="1" />
                  </div>
                  <div class="field">
                    <label class="label">Takeaway packaging fee</label>
                    <input class="input" type="number" min="0" step="0.01" [(ngModel)]="form.takeawayFee" max="99999" />
                  </div>
                  <div class="field">
                    <label class="label">Tip presets (%)</label>
                    <input class="input" [(ngModel)]="tipPresetsText" placeholder="5, 10, 15" maxlength="60" />
                  </div>
                </div>

                <div class="between" style="margin-top: 14px">
                  <span>
                    <strong class="small">Prices include tax</strong>
                    <span class="hint" style="display: block">Menu prices already contain VAT.</span>
                  </span>
                  <button class="switch" type="button" [class.on]="form.pricesIncludeTax" (click)="form.pricesIncludeTax = !form.pricesIncludeTax"><span></span></button>
                </div>

                <div class="settings-split">
                  <div>
                    <div class="label">Payment methods</div>
                    <div class="between" style="margin-top: 8px">
                      <span class="small">Cash</span>
                      <button class="switch" type="button" [class.on]="form.cash" (click)="form.cash = !form.cash"><span></span></button>
                    </div>
                    <div class="between" style="margin-top: 8px">
                      <span class="small">QR payment</span>
                      <button class="switch" type="button" [class.on]="form.qr" (click)="form.qr = !form.qr"><span></span></button>
                    </div>
                    <div class="between" style="margin-top: 8px">
                      <span class="small">Phone pay</span>
                      <button class="switch" type="button" [class.on]="form.phonePay" (click)="form.phonePay = !form.phonePay"><span></span></button>
                    </div>
                  </div>
                  <div>
                    <div class="grid grid-2" style="gap: 12px">
                      <div class="field">
                        <label class="label">Telebirr number</label>
                        <input class="input" [(ngModel)]="form.telebirr" type="tel" inputmode="tel" maxlength="13" minlength="9" data-format="phone" pattern="\+?[0-9]{9,12}" placeholder="09xx xxx xxx" autocomplete="off" />
                      </div>
                      <div class="field">
                        <label class="label">CBE account</label>
                        <input class="input" [(ngModel)]="form.cbe" inputmode="numeric" maxlength="13" data-format="digits" pattern="[0-9]{10,13}" />
                      </div>
                      <div class="field">
                        <label class="label">Account name</label>
                        <input class="input" [(ngModel)]="form.accountName" maxlength="80" />
                      </div>
                      <div class="field">
                        <label class="label">Payment QR image URL</label>
                        <input class="input" [(ngModel)]="form.paymentQr" maxlength="300" inputmode="url" />
                      </div>
                    </div>
                  </div>
                </div>

                <div class="divider"></div>

                <div class="between">
                  <span>
                    <strong class="small">Inventory policy</strong>
                    <span class="hint" style="display: block">
                      @if (moduleInventoryAllowed()) {
                        Applies to this branch while the inventory module is available.
                      } @else {
                        Inventory is withdrawn for this restaurant by the platform administrator.
                      }
                    </span>
                  </span>
                  <span [class]="'pill no-dot ' + (moduleInventoryAllowed() ? 'pill-green' : 'pill-grey')">
                    {{ moduleInventoryAllowed() ? 'Module active' : 'Module off' }}
                  </span>
                </div>
                @if (moduleInventoryAllowed()) {
                  <div class="grid grid-2" style="gap: 12px; margin-top: 12px">
                    <div class="between">
                      <span class="small">Block negative stock</span>
                      <button class="switch" type="button" [class.on]="form.inventoryBlockNegativeStock" (click)="form.inventoryBlockNegativeStock = !form.inventoryBlockNegativeStock"><span></span></button>
                    </div>
                    <div class="field">
                      <label class="label">Adjustment approval threshold</label>
                      <input class="input" type="number" min="0" step="0.01" [(ngModel)]="form.inventoryAdjustmentApprovalThreshold" />
                    </div>
                  </div>
                }
              </div>
            } @else {
              <div class="card-pad">
                <div class="empty">
                  <app-icon name="settings" />
                  <strong>Choose a branch</strong>
                  <p>Settings are stored per branch so every location can trade differently.</p>
                </div>
              </div>
            }
          </div>
        }
      } @else {
        <div class="page-head">
          <div>
            <div class="eyebrow">Platform administration</div>
            <h1 class="page-title">Restaurants</h1>
            <p class="page-sub">Brand identity, locations, staff and operations for every tenant.</p>
          </div>
          <div class="head-actions">
            <button class="btn btn-primary" type="button" (click)="openRestaurant()">
              <app-icon name="plus" /> New restaurant
            </button>
          </div>
        </div>

        @if (error()) {
          <div class="pill pill-red" style="margin-bottom: 14px">{{ error() }}</div>
        }

        <div class="kpi-grid">
          <div class="card kpi">
            <span class="kpi-label">Restaurants</span>
            <strong>{{ restaurants().length }}</strong>
            <span class="hint">{{ kpis().active }} active · {{ restaurants().length - kpis().active }} suspended</span>
          </div>
          <div class="card kpi">
            <span class="kpi-label">Branches</span>
            <strong>{{ kpis().branches }}</strong>
            <span class="hint">Across all tenants</span>
          </div>
          <div class="card kpi">
            <span class="kpi-label">Staff accounts</span>
            <strong>{{ kpis().staff }}</strong>
            <span class="hint">{{ kpis().ownersMissing }} without an owner</span>
          </div>
          <div class="card kpi">
            <span class="kpi-label">Onboarding</span>
            <strong>{{ kpis().setupPending }}</strong>
            <span class="hint">restaurant(s) still need setup</span>
          </div>
        </div>

        <div class="list-toolbar">
          <input
            class="input"
            placeholder="Search by name, slug or city"
            [ngModel]="query()"
            (ngModelChange)="query.set($event)" maxlength="80" autocomplete="off" />
          <div class="seg">
            <button type="button" [class.active]="statusFilter() === 'all'" (click)="statusFilter.set('all')">
              All
            </button>
            <button type="button" [class.active]="statusFilter() === 'active'" (click)="statusFilter.set('active')">
              Active
            </button>
            <button type="button" [class.active]="statusFilter() === 'suspended'" (click)="statusFilter.set('suspended')">
              Suspended
            </button>
          </div>
        </div>

        @if (loading()) {
          <div class="empty">
            <app-icon name="clock" />
            <strong>Loading restaurants…</strong>
          </div>
        } @else if (filteredRestaurants().length) {
          <div class="restaurant-grid">
            @for (restaurant of filteredRestaurants(); track restaurant.id) {
              <button class="restaurant-card" type="button" (click)="openDetail(restaurant)">
                <span class="restaurant-cover">
                  @if (restaurant.coverImageUrl) {
                    <img [src]="asset(restaurant.coverImageUrl)" alt="" />
                  }
                </span>
                <span class="restaurant-body">
                  <span class="restaurant-logo">
                    @if (restaurant.logoUrl) {
                      <img [src]="asset(restaurant.logoUrl)" alt="" />
                    } @else {
                      <app-icon name="logo" />
                    }
                  </span>
                  <span class="restaurant-title">
                    <strong>{{ restaurant.name }}</strong>
                    <span>{{ restaurant.city || 'No city' }}</span>
                  </span>
                  <span class="restaurant-meta">
                    <span [class]="'pill no-dot ' + (restaurant.isActive ? 'pill-green' : 'pill-red')">
                      {{ restaurant.isActive ? 'Active' : 'Suspended' }}
                    </span>
                    <span class="pill no-dot pill-grey">{{ restaurant.branchCount }} branch(es)</span>
                    @if (!restaurant.hasOwner) {
                      <span class="pill no-dot pill-red">No owner</span>
                    }
                    @if (!restaurant.inventoryAllowed) {
                      <span class="pill no-dot pill-grey">Inventory off</span>
                    }
                    @if (restaurant.onlineServicesAllowed) {
                      <span class="pill no-dot pill-green">Online orders</span>
                    }
                    @if (restaurant.financeAllowed) {
                      <span class="pill no-dot pill-green">Finance</span>
                    }
                  </span>
                  <span class="restaurant-stats">
                    <span><strong>{{ restaurant.staffCount }}</strong> staff</span>
                    <span><strong>{{ restaurant.menuItemCount }}</strong> dishes</span>
                    <span><strong>{{ restaurant.tableCount }}</strong> tables</span>
                  </span>
                  <span class="onboard">
                    <span class="onboard-bar">
                      <span class="onboard-fill" [style.width.%]="setupPercent(restaurant)"></span>
                    </span>
                    <span class="hint">Setup {{ restaurant.onboardingCompleted }}/{{ restaurant.onboardingTotal }}</span>
                  </span>
                </span>
              </button>
            }
          </div>
        } @else if (restaurants().length) {
          <div class="card">
            <div class="card-pad">
              <div class="empty">
                <app-icon name="search" />
                <strong>No restaurants match</strong>
                <p>Try a different search term or status filter.</p>
              </div>
            </div>
          </div>
        } @else {
          <div class="card">
            <div class="card-pad">
              <div class="empty">
                <app-icon name="utensils" />
                <strong>No restaurants yet</strong>
                <p>Create the first tenant to start onboarding a restaurant.</p>
                <button class="btn btn-primary" type="button" (click)="openRestaurant()">
                  <app-icon name="plus" /> New restaurant
                </button>
              </div>
            </div>
          </div>
        }
      }
    </div>

    @if (restaurantModal()) {
      <div class="modal-backdrop" (click)="restaurantModal.set(false)">
        <div class="modal" (click)="$event.stopPropagation()">
          <div class="modal-head">
            <div>
              <h3>{{ restaurantEditingId ? 'Edit restaurant' : 'New restaurant' }}</h3>
              <p>Brand details can be refined later from the profile tab.</p>
            </div>
            <button class="modal-close" type="button" (click)="restaurantModal.set(false)"><app-icon name="x" /></button>
          </div>
          <div class="modal-body">
            <div class="grid grid-2" style="gap: 12px">
              <div class="field">
                <label class="label">Name</label>
                <input class="input" [(ngModel)]="restaurantForm.name" maxlength="80" required />
              </div>
              <div class="field">
                <label class="label">Slug</label>
                <input class="input" [(ngModel)]="restaurantForm.slug" placeholder="auto-generated when empty" maxlength="40" data-format="slug" pattern="[a-z0-9]+(-[a-z0-9]+)*" spellcheck="false" />
              </div>
              <div class="field">
                <label class="label">Phone</label>
                <input class="input" [(ngModel)]="restaurantForm.phone" type="tel" inputmode="tel" maxlength="13" minlength="9" data-format="phone" pattern="\+?[0-9]{9,12}" autocomplete="tel" placeholder="09xx xxx xxx" />
              </div>
              <div class="field">
                <label class="label">Email</label>
                <input class="input" type="email" [(ngModel)]="restaurantForm.email" maxlength="120" />
              </div>
              <div class="field">
                <label class="label">City</label>
                <input class="input" [(ngModel)]="restaurantForm.city" maxlength="60" />
              </div>
              <div class="field">
                <label class="label">Country</label>
                <input class="input" [(ngModel)]="restaurantForm.country" maxlength="60" />
              </div>
            </div>
            <div class="field" style="margin-top: 12px">
              <label class="label">Address</label>
              <input class="input" [(ngModel)]="restaurantForm.address" maxlength="160" />
              @if (!restaurantEditingId) {
                <span class="hint">Saved as the address of the restaurant's first, main branch.</span>
              }
            </div>
            <div class="field" style="margin-top: 12px">
              <label class="label">Description</label>
              <textarea class="input" rows="3" [(ngModel)]="restaurantForm.description" maxlength="600"></textarea>
            </div>
          </div>
          <div class="modal-foot">
            <button class="btn btn-secondary" type="button" (click)="restaurantModal.set(false)">Cancel</button>
            <button class="btn btn-primary" type="button" [disabled]="busy()" (click)="saveRestaurant()">
              {{ busy() ? 'Saving…' : 'Save restaurant' }}
            </button>
          </div>
        </div>
      </div>
    }

    @if (branchModal()) {
      <div class="modal-backdrop" (click)="branchModal.set(false)">
        <div class="modal" (click)="$event.stopPropagation()">
          <div class="modal-head">
            <div>
              <h3>{{ branchEditingId ? 'Edit branch' : 'New branch' }}</h3>
              <p>Branches trade independently under the same brand.</p>
            </div>
            <button class="modal-close" type="button" (click)="branchModal.set(false)"><app-icon name="x" /></button>
          </div>
          <div class="modal-body">
            <div class="grid grid-2" style="gap: 12px">
              <div class="field">
                <label class="label">Branch name</label>
                <input class="input" [(ngModel)]="branchForm.name" maxlength="80" required />
              </div>
              <div class="field">
                <label class="label">Code</label>
                <input class="input" [(ngModel)]="branchForm.code" placeholder="MAIN" maxlength="10" data-format="code" pattern="[A-Z0-9_-]{2,10}" required />
              </div>
              <div class="field">
                <label class="label">Phone</label>
                <input class="input" [(ngModel)]="branchForm.phone" type="tel" inputmode="tel" maxlength="13" minlength="9" data-format="phone" pattern="\+?[0-9]{9,12}" autocomplete="tel" placeholder="09xx xxx xxx" />
              </div>
              <div class="field">
                <label class="label">City</label>
                <input class="input" [(ngModel)]="branchForm.city" maxlength="60" />
              </div>
            </div>
            <div class="field" style="margin-top: 12px">
              <label class="label">Address</label>
              <input class="input" [(ngModel)]="branchForm.address" maxlength="160" />
            </div>
            <div class="field" style="margin-top: 12px">
              <label class="label">Map URL</label>
              <input class="input" [(ngModel)]="branchForm.mapUrl" maxlength="300" inputmode="url" />
            </div>
          </div>
          <div class="modal-foot">
            <button class="btn btn-secondary" type="button" (click)="branchModal.set(false)">Cancel</button>
            <button class="btn btn-primary" type="button" [disabled]="busy()" (click)="saveBranch()">
              {{ busy() ? 'Saving…' : 'Save branch' }}
            </button>
          </div>
        </div>
      </div>
    }

    @if (userModal()) {
      <div class="modal-backdrop" (click)="userModal.set(false)">
        <div class="modal wide" (click)="$event.stopPropagation()">
          <div class="modal-head">
            <div>
              <h3>{{ userEditingId ? 'Edit staff account' : 'New staff account' }}</h3>
              <p>Floor roles need a branch and at least one shift. Managers can work in several branches and switch between them.</p>
            </div>
            <button class="modal-close" type="button" (click)="userModal.set(false)"><app-icon name="x" /></button>
          </div>
          <div class="modal-body">
            <div class="grid grid-2" style="gap: 12px">
              <div class="field">
                <label class="label">Full name</label>
                <input class="input" [(ngModel)]="userForm.fullName" maxlength="120" required />
              </div>
              <div class="field">
                <label class="label">Username</label>
                <input class="input" [(ngModel)]="userForm.username" maxlength="30" data-format="username" pattern="[a-z0-9._-]{3,30}" required autocomplete="off" spellcheck="false" autocapitalize="none" />
              </div>
              <div class="field">
                <label class="label">Phone</label>
                <input class="input" [(ngModel)]="userForm.phone" type="tel" inputmode="tel" maxlength="13" minlength="9" data-format="phone" pattern="\+?[0-9]{9,12}" autocomplete="tel" placeholder="09xx xxx xxx" />
              </div>
              <div class="field">
                <label class="label">Role</label>
                <select class="select" [(ngModel)]="userForm.role" (ngModelChange)="onUserRoleChange()">
                  @for (role of assignableRoles; track role) {
                    <option [value]="role">{{ roleLabel(role) }}</option>
                  }
                </select>
              </div>
              <div class="field">
                @if (isManagerRole(userForm.role)) {
                  <label class="label">Branches</label>
                  <div class="chip-row">
                    @for (branch of branches(); track branch.id) {
                      <label class="chip" [class.active]="userForm.branchIds.includes(branch.id)">
                        <input
                          type="checkbox"
                          hidden
                          [checked]="userForm.branchIds.includes(branch.id)"
                          (change)="setUserBranch(branch.id, $any($event.target).checked)"
                        />
                        {{ branch.name }}
                      </label>
                    } @empty {
                      <span class="hint">Add a branch first.</span>
                    }
                  </div>
                  <span class="hint">The manager can manage every selected branch and switch between them.</span>
                } @else if (isOwnerRole(userForm.role)) {
                  <label class="label">Branches</label>
                  <div class="pill no-dot pill-grey">All branches</div>
                  <span class="hint">Owners can switch between every branch of the restaurant.</span>
                } @else {
                  <label class="label">Branch</label>
                  <select class="select" [(ngModel)]="userForm.branchId" (ngModelChange)="onUserBranchChange($event)">
                    <option value="">Unassigned</option>
                    @for (branch of branches(); track branch.id) {
                      <option [value]="branch.id">{{ branch.name }}</option>
                    }
                  </select>
                }
              </div>
              <div class="field">
                <label class="label">{{ needsPassword(userForm.role) ? 'Password' : 'PIN' }}</label>
                @if (needsPassword(userForm.role)) {
                  <div class="input-wrap">
                    <app-icon name="lock" />
                    <input
                      class="input"
                      [type]="showPassword() ? 'text' : 'password'"
                      [(ngModel)]="userForm.password"
                      [placeholder]="userEditingId ? 'Leave blank to keep' : 'At least 6 characters'"
                      autocomplete="new-password"
                      maxlength="72"
                      minlength="6"
                    />
                    <button
                      class="pw-toggle"
                      type="button"
                      (click)="showPassword.set(!showPassword())"
                      [attr.aria-label]="showPassword() ? 'Hide password' : 'Show password'"
                    >
                      <app-icon [name]="showPassword() ? 'eye-off' : 'eye'" />
                    </button>
                  </div>
                } @else {
                  <div class="input-wrap">
                    <app-icon name="lock" />
                    <input
                      class="input"
                      [type]="showPin() ? 'text' : 'password'"
                      [(ngModel)]="userForm.pin"
                      [placeholder]="userEditingId ? 'Leave blank to keep' : '4-6 digits'"
                      maxlength="6"
                      inputmode="numeric"
                      autocomplete="off"
                      data-format="digits"
                      pattern="[0-9]{4,6}"
                    />
                    <button
                      class="pw-toggle"
                      type="button"
                      (click)="showPin.set(!showPin())"
                      [attr.aria-label]="showPin() ? 'Hide PIN' : 'Show PIN'"
                    >
                      <app-icon [name]="showPin() ? 'eye-off' : 'eye'" />
                    </button>
                  </div>
                }
              </div>
            </div>

            @if (needsShifts(userForm.role)) {
              <div class="field" style="margin-top: 12px">
                <label class="label">Default shifts</label>
                @if (userShifts().length) {
                  <div class="chip-row">
                    @for (shift of userShifts(); track shift.id) {
                      <label class="chip" [class.active]="userForm.shiftIds.includes(shift.id)">
                        <input
                          type="checkbox"
                          hidden
                          [checked]="userForm.shiftIds.includes(shift.id)"
                          (change)="setShift(shift.id, $any($event.target).checked)"
                        />
                        {{ shift.name }}{{ shift.branchLabel ? ' · ' + shift.branchLabel : '' }}
                      </label>
                    }
                  </div>
                } @else {
                  <span class="hint">{{ shiftHint() }}</span>
                }
              </div>
            }
          </div>
          <div class="modal-foot">
            <button class="btn btn-secondary" type="button" (click)="userModal.set(false)">Cancel</button>
            <button class="btn btn-primary" type="button" [disabled]="busy()" (click)="saveUser()">
              {{ busy() ? 'Saving…' : 'Save staff' }}
            </button>
          </div>
        </div>
      </div>
    }
  `,
  styles: [
    `
      .back-link {
        display: inline-flex;
        align-items: center;
        gap: 6px;
        border: 0;
        background: none;
        color: var(--muted);
        font-size: 12px;
        font-weight: 600;
        padding: 0;
        margin-bottom: 8px;
        cursor: pointer;
      }
      .back-link:hover {
        color: var(--brand);
      }
      .restaurant-grid {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(260px, 1fr));
        gap: 16px;
      }
      .restaurant-card {
        text-align: left;
        padding: 0;
        border: 1px solid var(--line);
        border-radius: var(--radius);
        background: var(--card);
        box-shadow: var(--shadow);
        overflow: hidden;
        cursor: pointer;
        transition: transform 0.15s ease, box-shadow 0.15s ease;
      }
      .restaurant-card:hover {
        transform: translateY(-2px);
        box-shadow: var(--shadow-lg);
      }
      .restaurant-cover {
        display: block;
        height: 104px;
        background:
          radial-gradient(circle at 20% 0%, rgba(255, 138, 76, 0.28), transparent 55%),
          linear-gradient(135deg, #221a16, #141110);
      }
      .restaurant-cover img {
        width: 100%;
        height: 100%;
        object-fit: cover;
        display: block;
      }
      .restaurant-body {
        display: block;
        padding: 0 16px 16px;
      }
      .restaurant-logo {
        width: 46px;
        height: 46px;
        margin-top: -23px;
        border-radius: 12px;
        border: 3px solid var(--card);
        background: var(--brand-gradient);
        color: var(--on-brand);
        display: grid;
        place-items: center;
        font-size: 22px;
        overflow: hidden;
        position: relative;
      }
      .restaurant-logo img {
        width: 100%;
        height: 100%;
        object-fit: cover;
      }
      .restaurant-title {
        display: block;
        margin-top: 8px;
      }
      .restaurant-title strong {
        display: block;
        font-size: 15px;
      }
      .restaurant-title span {
        font-size: 12px;
        color: var(--muted);
      }
      .restaurant-meta {
        display: flex;
        gap: 6px;
        margin-top: 10px;
        flex-wrap: wrap;
      }
      .brand-preview {
        width: 96px;
        height: 96px;
        border-radius: 16px;
        border: 1px solid var(--line);
        background: var(--brand-gradient);
        color: var(--on-brand);
        display: grid;
        place-items: center;
        font-size: 38px;
        overflow: hidden;
        margin-top: 8px;
      }
      .brand-preview img {
        width: 100%;
        height: 100%;
        object-fit: cover;
      }
      .cover-preview {
        height: 132px;
        border-radius: 16px;
        border: 1px solid var(--line);
        background: var(--card-2);
        display: grid;
        place-items: center;
        color: var(--muted);
        font-size: 12px;
        overflow: hidden;
        margin-top: 8px;
      }
      .cover-preview img {
        width: 100%;
        height: 100%;
        object-fit: cover;
      }
      .gallery {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(150px, 1fr));
        gap: 10px;
      }
      .gallery-item {
        position: relative;
        border-radius: 12px;
        overflow: hidden;
        border: 1px solid var(--line);
        aspect-ratio: 4 / 3;
        background: var(--bg);
      }
      .gallery-item img {
        width: 100%;
        height: 100%;
        object-fit: cover;
        display: block;
      }
      .gallery-item button {
        position: absolute;
        top: 6px;
        right: 6px;
        width: 28px;
        height: 28px;
        border: 0;
        border-radius: 8px;
        background: rgba(11, 10, 10, 0.72);
        border: 1px solid var(--line-2);
        color: var(--ink);
        display: grid;
        place-items: center;
        cursor: pointer;
      }
      .settings-split {
        display: grid;
        grid-template-columns: 220px 1fr;
        gap: 18px;
        margin-top: 18px;
      }
      .divider {
        height: 1px;
        background: var(--line);
        margin: 18px 0;
      }
      .btn.disabled {
        opacity: 0.6;
        pointer-events: none;
      }
      .kpi-grid {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(160px, 1fr));
        gap: 12px;
        margin-bottom: 16px;
      }
      .kpi {
        padding: 16px;
        display: flex;
        flex-direction: column;
        gap: 4px;
      }
      .kpi strong {
        font-size: 26px;
        line-height: 1.1;
      }
      .kpi-label {
        font-size: 11px;
        font-weight: 700;
        letter-spacing: 0.04em;
        text-transform: uppercase;
        color: var(--muted);
      }
      .list-toolbar {
        display: flex;
        gap: 12px;
        align-items: center;
        flex-wrap: wrap;
        margin-bottom: 16px;
      }
      .list-toolbar .input {
        flex: 1;
        min-width: 200px;
      }
      .restaurant-stats {
        display: flex;
        gap: 12px;
        flex-wrap: wrap;
        margin-top: 10px;
        font-size: 12px;
        color: var(--muted);
      }
      .restaurant-stats strong {
        color: var(--text);
      }
      .onboard {
        display: flex;
        align-items: center;
        gap: 8px;
        margin-top: 10px;
      }
      .onboard-bar {
        flex: 1;
        height: 6px;
        border-radius: 999px;
        background: var(--bg);
        overflow: hidden;
      }
      .onboard-fill {
        display: block;
        height: 100%;
        border-radius: 999px;
        background: var(--brand);
        transition: width 0.25s ease;
      }
      .switch[disabled] {
        cursor: not-allowed;
      }
      @media (max-width: 720px) {
        .settings-split {
          grid-template-columns: 1fr;
        }
      }
    `,
  ],
})
export class PlatformRestaurantsPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  protected readonly asset = assetUrl;
  protected readonly roleLabel = (role: string) => ROLE_LABEL[roleFrom(role)] ?? role;
  protected readonly restaurants = signal<RestaurantSummary[]>([]);
  protected readonly selected = signal<RestaurantDetail | null>(null);
  protected readonly branches = computed(() => this.selected()?.branches ?? []);
  protected readonly query = signal('');
  protected readonly statusFilter = signal<'all' | 'active' | 'suspended'>('all');
  protected readonly moduleInventoryAllowed = signal(true);
  protected readonly moduleOnlineServicesAllowed = signal(false);
  protected readonly moduleFinanceAllowed = signal(false);
  protected readonly applyConfirm = signal(false);
  protected readonly filteredRestaurants = computed(() => {
    const term = this.query().trim().toLowerCase();
    const status = this.statusFilter();
    return this.restaurants().filter((restaurant) => {
      if (status === 'active' && !restaurant.isActive) return false;
      if (status === 'suspended' && restaurant.isActive) return false;
      if (!term) return true;
      return (
        restaurant.name.toLowerCase().includes(term) ||
        restaurant.slug.toLowerCase().includes(term) ||
        (restaurant.city ?? '').toLowerCase().includes(term)
      );
    });
  });
  protected readonly kpis = computed(() => {
    const list = this.restaurants();
    return {
      active: list.filter((restaurant) => restaurant.isActive).length,
      branches: list.reduce((total, restaurant) => total + restaurant.branchCount, 0),
      staff: list.reduce((total, restaurant) => total + restaurant.staffCount, 0),
      ownersMissing: list.filter((restaurant) => !restaurant.hasOwner).length,
      setupPending: list.filter((restaurant) => restaurant.onboardingCompleted < restaurant.onboardingTotal).length,
    };
  });
  protected readonly tab = signal<PlatformTab>('profile');
  protected readonly team = signal<PlatformUser[]>([]);
  protected readonly userShifts = signal<ShiftOption[]>([]);
  protected readonly loading = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly restaurantModal = signal(false);
  protected readonly branchModal = signal(false);
  protected readonly userModal = signal(false);
  protected readonly showPassword = signal(false);
  protected readonly showPin = signal(false);

  protected readonly assignableRoles = [
    Role.Owner,
    Role.Manager,
    Role.Cashier,
    Role.Waiter,
    Role.Kitchen,
    Role.Bartender,
  ];

  restaurantEditingId: string | null = null;
  restaurantForm = {
    name: '',
    slug: '',
    description: '',
    phone: '',
    email: '',
    website: '',
    address: '',
    city: '',
    country: '',
    isActive: true,
  };

  profile = {
    name: '',
    slug: '',
    description: '',
    phone: '',
    email: '',
    website: '',
    address: '',
    city: '',
    country: '',
  };

  branchEditingId: string | null = null;
  branchForm = { name: '', code: '', phone: '', address: '', city: '', mapUrl: '' };

  userEditingId: string | null = null;
  userForm = {
    fullName: '',
    username: '',
    phone: '',
    role: Role.Manager as string,
    password: '',
    pin: '',
    branchId: '',
    branchIds: [] as string[],
    shiftIds: [] as string[],
  };

  settingsBranchId = '';
  settingsDraft: PlatformSettings | null = null;
  tipPresetsText = '';

  ngOnInit(): void {
    void this.loadRestaurants();
  }

  protected async loadRestaurants(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      this.restaurants.set(await this.api.get<RestaurantSummary[]>('/platform/restaurants'));
    } catch (error) {
      this.error.set(this.api.message(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected async openDetail(restaurant: RestaurantSummary): Promise<void> {
    this.error.set(null);
    this.tab.set('profile');
    this.team.set([]);
    this.settingsDraft = null;
    this.settingsBranchId = '';
    try {
      const detail = await this.api.get<RestaurantDetail>(`/platform/restaurants/${restaurant.id}`);
      this.applyDetail(detail);
    } catch (error) {
      this.error.set(this.api.message(error));
    }
  }

  protected closeDetail(): void {
    this.selected.set(null);
    void this.loadRestaurants();
  }

  private applyDetail(detail: RestaurantDetail): void {
    this.selected.set(detail);
    this.moduleInventoryAllowed.set(detail.inventoryAllowed);
    this.moduleOnlineServicesAllowed.set(detail.onlineServicesAllowed);
    this.moduleFinanceAllowed.set(detail.financeAllowed);
    this.applyConfirm.set(false);
    this.profile = {
      name: detail.name,
      slug: detail.slug,
      description: detail.description ?? '',
      phone: detail.phone ?? '',
      email: detail.email ?? '',
      website: detail.website ?? '',
      address: detail.address ?? '',
      city: detail.city ?? '',
      country: detail.country ?? '',
    };
  }

  private async refreshDetail(): Promise<void> {
    const current = this.selected();
    if (!current) return;
    const detail = await this.api.get<RestaurantDetail>(`/platform/restaurants/${current.id}`);
    this.applyDetail(detail);
  }

  protected openTab(tab: PlatformTab): void {
    this.tab.set(tab);
    if (tab === 'team') void this.loadTeam();
    if (tab === 'settings' && !this.settingsBranchId) {
      const first = this.selected()?.branches[0];
      if (first) this.onSettingsBranchChange(first.id);
    }
  }

  /* ------------------------------ restaurants ----------------------------- */

  protected openRestaurant(): void {
    this.restaurantEditingId = null;
    this.restaurantForm = {
      name: '',
      slug: '',
      description: '',
      phone: '',
      email: '',
      website: '',
      address: '',
      city: '',
      country: '',
      isActive: true,
    };
    this.restaurantModal.set(true);
  }

  protected async saveRestaurant(): Promise<void> {
    if (!this.restaurantForm.name.trim()) {
      this.toast.notify({ message: 'Restaurant name is required.', tone: 'warning' });
      return;
    }
    if (!isOptionalPhone(this.restaurantForm.phone)) {
      this.toast.notify({ message: 'Enter a valid phone number, or leave it blank.', tone: 'warning' });
      return;
    }
    this.busy.set(true);
    try {
      const body = {
        ...this.restaurantForm,
        slug: this.restaurantForm.slug.trim() || null,
        description: this.restaurantForm.description.trim() || null,
        phone: this.restaurantForm.phone.trim() || null,
        email: this.restaurantForm.email.trim() || null,
        website: this.restaurantForm.website.trim() || null,
        address: this.restaurantForm.address.trim() || null,
        city: this.restaurantForm.city.trim() || null,
        country: this.restaurantForm.country.trim() || null,
      };

      if (this.restaurantEditingId) {
        const updated = await this.api.put<RestaurantDetail>(`/platform/restaurants/${this.restaurantEditingId}`, body);
        this.applyDetail(updated);
      } else {
        const created = await this.api.post<RestaurantDetail>('/platform/restaurants', body);
        this.restaurantModal.set(false);
        await this.loadRestaurants();
        await this.openDetail(created);
        this.openTab('branches');
        this.toast.notify({ message: 'Restaurant created with its main branch.', tone: 'success' });
        return;
      }

      this.restaurantModal.set(false);
      await this.loadRestaurants();
      this.toast.notify({ message: 'Restaurant saved.', tone: 'success' });
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
    }
  }

  protected async toggleRestaurant(restaurant: RestaurantSummary | RestaurantDetail): Promise<void> {    this.busy.set(true);
    try {
      const updated = await this.api.patch<RestaurantDetail>(
        `/platform/restaurants/${restaurant.id}/status`,
        { isActive: !restaurant.isActive },
      );
      if (this.selected()) this.applyDetail(updated);
      await this.loadRestaurants();
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
    }
  }

  protected async saveProfile(): Promise<void> {
    const restaurant = this.selected();
    if (!restaurant) return;
    if (!this.profile.name.trim()) {
      this.toast.notify({ message: 'Restaurant name is required.', tone: 'warning' });
      return;
    }
    if (!isOptionalPhone(this.profile.phone)) {
      this.toast.notify({ message: 'Enter a valid phone number, or leave it blank.', tone: 'warning' });
      return;
    }
    this.busy.set(true);
    try {
      const body = {
        name: this.profile.name.trim(),
        slug: this.profile.slug.trim() || null,
        description: this.profile.description.trim() || null,
        phone: this.profile.phone.trim() || null,
        email: this.profile.email.trim() || null,
        website: this.profile.website.trim() || null,
        address: this.profile.address.trim() || null,
        city: this.profile.city.trim() || null,
        country: this.profile.country.trim() || null,
      };
      const updated = await this.api.put<RestaurantDetail>(`/platform/restaurants/${restaurant.id}`, body);
      this.applyDetail(updated);
      await this.loadRestaurants();
      this.toast.notify({ message: 'Brand profile saved.', tone: 'success' });
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
    }
  }

  protected setupPercent(restaurant: RestaurantSummary): number {
    const total = restaurant.onboardingTotal || 1;
    return Math.round((restaurant.onboardingCompleted / total) * 100);
  }

  protected async saveModules(): Promise<void> {
    const restaurant = this.selected();
    if (!restaurant) return;
    this.busy.set(true);
    try {
      const updated = await this.api.patch<RestaurantDetail>(`/platform/restaurants/${restaurant.id}/modules`, {
        inventoryAllowed: this.moduleInventoryAllowed(),
        onlineServicesAllowed: this.moduleOnlineServicesAllowed(),
        financeAllowed: this.moduleFinanceAllowed(),
      });
      // Keep the brand profile form untouched; only the tenant snapshot changes.
      this.selected.set(updated);
      this.moduleInventoryAllowed.set(updated.inventoryAllowed);
      this.moduleOnlineServicesAllowed.set(updated.onlineServicesAllowed);
      this.moduleFinanceAllowed.set(updated.financeAllowed);
      this.applyConfirm.set(false);
      await this.loadRestaurants();
      if (this.settingsBranchId) await this.onSettingsBranchChange(this.settingsBranchId);
      this.toast.notify({
        message: 'Platform modules saved for this restaurant.',
        tone: 'success',
      });
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
    }
  }

  /* -------------------------------- branding ------------------------------ */

  protected async uploadLogo(event: Event): Promise<void> {
    await this.uploadBrand(event, 'logo');
  }

  protected async uploadCover(event: Event): Promise<void> {
    await this.uploadBrand(event, 'cover');
  }

  protected async removeLogo(): Promise<void> {
    await this.deleteBrand('logo', 'Logo removed.');
  }

  protected async removeCover(): Promise<void> {
    await this.deleteBrand('cover', 'Cover image removed.');
  }

  private async uploadBrand(event: Event, kind: 'logo' | 'cover'): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    const restaurant = this.selected();
    if (!file || !restaurant) return;

    this.busy.set(true);
    try {
      const updated = await this.api.upload<RestaurantDetail>(
        `/platform/restaurants/${restaurant.id}/${kind}`,
        file,
      );
      this.applyDetail(updated);
      await this.loadRestaurants();
      this.toast.notify({ message: kind === 'logo' ? 'Logo uploaded.' : 'Cover uploaded.', tone: 'success' });
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
    }
  }

  private async deleteBrand(kind: 'logo' | 'cover', message: string): Promise<void> {
    const restaurant = this.selected();
    if (!restaurant) return;
    this.busy.set(true);
    try {
      const updated = await this.api.delete<RestaurantDetail>(`/platform/restaurants/${restaurant.id}/${kind}`);
      this.applyDetail(updated);
      await this.loadRestaurants();
      this.toast.notify({ message, tone: 'success' });
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
    }
  }

  protected async uploadPhoto(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    const restaurant = this.selected();
    if (!file || !restaurant) return;

    this.busy.set(true);
    try {
      await this.api.upload<RestaurantPhoto>(`/platform/restaurants/${restaurant.id}/photos/upload`, file);
      await this.refreshDetail();
      this.toast.notify({ message: 'Photo added.', tone: 'success' });
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
    }
  }

  protected async removePhoto(photo: RestaurantPhoto): Promise<void> {
    const restaurant = this.selected();
    if (!restaurant) return;
    this.busy.set(true);
    try {
      await this.api.delete(`/platform/restaurants/${restaurant.id}/photos/${photo.id}`);
      await this.refreshDetail();
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
    }
  }

  /* -------------------------------- branches ------------------------------ */

  protected openBranch(branch?: Branch): void {
    this.branchEditingId = branch?.id ?? null;
    this.branchForm = {
      name: branch?.name ?? '',
      code: branch?.code ?? '',
      phone: branch?.phone ?? '',
      address: branch?.address ?? '',
      city: branch?.city ?? '',
      mapUrl: branch?.mapUrl ?? '',
    };
    this.branchModal.set(true);
  }

  protected async saveBranch(): Promise<void> {
    const restaurant = this.selected();
    if (!restaurant) return;
    if (!this.branchForm.name.trim() || !this.branchForm.code.trim()) {
      this.toast.notify({ message: 'Branch name and code are required.', tone: 'warning' });
      return;
    }
    if (!isOptionalPhone(this.branchForm.phone)) {
      this.toast.notify({ message: 'Enter a valid phone number, or leave it blank.', tone: 'warning' });
      return;
    }

    this.busy.set(true);
    try {
      const body = {
        name: this.branchForm.name.trim(),
        code: this.branchForm.code.trim(),
        phone: this.branchForm.phone.trim() || null,
        address: this.branchForm.address.trim() || null,
        city: this.branchForm.city.trim() || null,
        mapUrl: this.branchForm.mapUrl.trim() || null,
      };
      if (this.branchEditingId) {
        await this.api.put(`/platform/restaurants/${restaurant.id}/branches/${this.branchEditingId}`, body);
      } else {
        await this.api.post(`/platform/restaurants/${restaurant.id}/branches`, { ...body, isActive: true });
      }
      this.branchModal.set(false);
      await this.refreshDetail();
      await this.loadRestaurants();
      this.toast.notify({ message: 'Branch saved.', tone: 'success' });
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
    }
  }

  protected async toggleBranch(branch: Branch): Promise<void> {
    const restaurant = this.selected();
    if (!restaurant) return;
    this.busy.set(true);
    try {
      await this.api.patch(
        `/platform/restaurants/${restaurant.id}/branches/${branch.id}/status`,
        { isActive: !branch.isActive },
      );
      await this.refreshDetail();
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
    }
  }

  /* --------------------------------- team --------------------------------- */

  protected async loadTeam(): Promise<void> {
    const restaurant = this.selected();
    if (!restaurant) return;
    this.busy.set(true);
    try {
      this.team.set(
        await this.api.getAll<PlatformUser>(`/platform/restaurants/${restaurant.id}/users`),
      );
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
    }
  }

  protected openUser(member?: PlatformUser): void {
    const restaurant = this.selected();
    if (!restaurant) return;

    const role = member ? roleFrom(member.role) : Role.Manager;
    const activeBranchIds = new Set(
      restaurant.branches.filter((branch) => branch.isActive !== false).map((branch) => branch.id),
    );
    const defaultBranchId = restaurant.branches.find((branch) => branch.isActive !== false)?.id ?? '';
    const memberBranchId = member?.branchId ?? defaultBranchId;
    const assignedBranchIds = (member?.branchIds?.length ? member.branchIds : member?.branchId ? [member.branchId] : [])
      .filter((id) => activeBranchIds.has(id));
    const memberBranchIds =
      role === Role.Manager
        ? assignedBranchIds.length
          ? assignedBranchIds
          : defaultBranchId
            ? [defaultBranchId]
            : []
        : [];

    this.userEditingId = member?.id ?? null;
    this.showPassword.set(false);
    this.showPin.set(false);
    this.userShifts.set([]);
    this.userForm = {
      fullName: member?.fullName ?? '',
      username: member?.username ?? '',
      phone: member?.phone ?? '',
      role,
      password: '',
      pin: '',
      branchId: memberBranchId,
      branchIds: memberBranchIds,
      shiftIds: member?.defaultShifts.map((shift) => shift.id) ?? [],
    };
    this.userModal.set(true);
    if (this.needsShifts(this.userForm.role) && this.selectedShiftBranchIds().length) void this.loadShifts();
  }

  protected isOwnerRole(role: string): boolean {
    return roleFrom(role) === Role.Owner;
  }

  protected isManagerRole(role: string): boolean {
    return roleFrom(role) === Role.Manager;
  }

  protected onUserRoleChange(): void {
    const firstActiveBranchId = this.branches().find((branch) => branch.isActive !== false)?.id;
    if (this.isManagerRole(this.userForm.role)) {
      if (!this.userForm.branchIds.length) {
        const seed = this.userForm.branchId || firstActiveBranchId;
        this.userForm.branchIds = seed ? [seed] : [];
      }
    } else if (!this.isOwnerRole(this.userForm.role)) {
      if (!this.userForm.branchId) {
        this.userForm.branchId = this.userForm.branchIds[0] || firstActiveBranchId || '';
      }
    }

    this.userForm.shiftIds = [];
    this.userShifts.set([]);
    if (this.needsShifts(this.userForm.role) && this.selectedShiftBranchIds().length) void this.loadShifts();
  }

  protected onUserBranchChange(branchId: string): void {
    this.userForm.shiftIds = [];
    this.userShifts.set([]);
    if (branchId && this.needsShifts(this.userForm.role)) void this.loadShifts();
  }

  protected setUserBranch(branchId: string, checked: boolean): void {
    this.userForm.branchIds = checked
      ? [...this.userForm.branchIds, branchId]
      : this.userForm.branchIds.filter((id) => id !== branchId);
    this.userForm.branchId = this.userForm.branchIds[0] ?? '';
    this.userForm.shiftIds = [];
    this.userShifts.set([]);
    if (this.needsShifts(this.userForm.role) && this.selectedShiftBranchIds().length) void this.loadShifts();
  }

  protected shiftHint(): string {
    return this.selectedShiftBranchIds().length
      ? 'No shifts found for the selected branch.'
      : 'Pick a branch to load its shifts.';
  }

  private selectedShiftBranchIds(): string[] {
    if (this.isManagerRole(this.userForm.role)) return this.userForm.branchIds;
    return this.userForm.branchId ? [this.userForm.branchId] : [];
  }

  private async loadShifts(): Promise<void> {
    const restaurant = this.selected();
    if (!restaurant) return;
    const branchIds = this.selectedShiftBranchIds();
    if (!branchIds.length) {
      this.userShifts.set([]);
      return;
    }
    try {
      const lists = await Promise.all(
        branchIds.map((branchId) =>
          this.api.get<ShiftOption[]>(
            `/platform/restaurants/${restaurant.id}/branches/${branchId}/shifts`,
          ),
        ),
      );
      const merged: ShiftOption[] = [];
      lists.forEach((shifts, index) => {
        const label = branchIds.length > 1 ? this.branchName(branchIds[index]) : null;
        for (const shift of shifts) merged.push({ ...shift, branchLabel: label ?? undefined });
      });
      this.userShifts.set(merged);
      this.userForm.shiftIds = this.userForm.shiftIds.filter((id) => merged.some((shift) => shift.id === id));
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    }
  }

  protected setShift(shiftId: string, checked: boolean): void {
    this.userForm.shiftIds = checked
      ? [...this.userForm.shiftIds, shiftId]
      : this.userForm.shiftIds.filter((id) => id !== shiftId);
  }

  protected needsPassword(role: string): boolean {
    return [Role.Owner, Role.Manager, Role.Cashier, Role.Storekeeper].includes(role as Role);
  }

  protected needsShifts(role: string): boolean {
    return role !== Role.Owner;
  }

  protected async saveUser(): Promise<void> {
    const restaurant = this.selected();
    if (!restaurant) return;
    if (!this.userForm.fullName.trim() || !this.userForm.username.trim()) {
      this.toast.notify({ message: 'Full name and username are required.', tone: 'warning' });
      return;
    }
    if (!/^[a-z0-9._-]{3,30}$/.test(this.userForm.username.trim())) {
      this.toast.notify({ message: 'Use a username of 3–30 letters, numbers, dots, dashes or underscores.', tone: 'warning' });
      return;
    }
    if (!isOptionalPhone(this.userForm.phone)) {
      this.toast.notify({ message: 'Enter a valid phone number, or leave it blank.', tone: 'warning' });
      return;
    }
    if (this.userForm.pin && !/^\d{4,6}$/.test(this.userForm.pin.trim())) {
      this.toast.notify({ message: 'The PIN must be 4–6 digits.', tone: 'warning' });
      return;
    }
    if (this.userForm.password && this.userForm.password.length < 6) {
      this.toast.notify({ message: 'Use a password of at least 6 characters.', tone: 'warning' });
      return;
    }
    const manager = this.isManagerRole(this.userForm.role);
    const owner = this.isOwnerRole(this.userForm.role);
    if (manager && this.userForm.branchIds.length === 0) {
      this.toast.notify({ message: 'Choose at least one branch for a manager.', tone: 'warning' });
      return;
    }
    if (!manager && !owner && this.needsShifts(this.userForm.role) && !this.userForm.branchId) {
      this.toast.notify({ message: 'Choose a branch for this role.', tone: 'warning' });
      return;
    }
    if (this.needsShifts(this.userForm.role) && this.userForm.shiftIds.length === 0) {
      this.toast.notify({ message: 'Choose at least one default shift.', tone: 'warning' });
      return;
    }

    this.busy.set(true);
    try {
      const shifts = this.needsShifts(this.userForm.role) ? this.userForm.shiftIds : [];
      const branchId = manager ? this.userForm.branchIds[0] : owner ? undefined : this.userForm.branchId || undefined;
      const branchIds = manager ? this.userForm.branchIds : undefined;
      if (this.userEditingId) {
        await this.api.patch(`/platform/restaurants/${restaurant.id}/users/${this.userEditingId}`, {
          fullName: this.userForm.fullName.trim(),
          username: this.userForm.username.trim(),
          phone: this.userForm.phone.trim(),
          role: this.userForm.role,
          password: this.userForm.password || undefined,
          pin: this.userForm.pin || undefined,
          shiftIds: shifts,
          branchId,
          branchIds,
        });
      } else {
        await this.api.post(`/platform/restaurants/${restaurant.id}/users`, {
          fullName: this.userForm.fullName.trim(),
          username: this.userForm.username.trim(),
          phone: this.userForm.phone.trim() || null,
          role: this.userForm.role,
          password: this.userForm.password || null,
          pin: this.userForm.pin || null,
          shiftIds: shifts,
          branchId: branchId ?? null,
          branchIds: branchIds ?? null,
        });
      }
      this.userModal.set(false);
      await this.loadTeam();
      this.toast.notify({ message: 'Staff account saved.', tone: 'success' });
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
    }
  }

  protected async toggleUser(member: PlatformUser): Promise<void> {
    const restaurant = this.selected();
    if (!restaurant) return;
    this.busy.set(true);
    try {
      await this.api.patch(
        `/platform/restaurants/${restaurant.id}/users/${member.id}/status`,
        { isActive: !member.isActive },
      );
      await this.loadTeam();
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
    }
  }

  protected branchName(branchId?: string | null): string {
    if (!branchId) return 'Unassigned';
    return this.selected()?.branches.find((branch) => branch.id === branchId)?.name ?? '—';
  }

  protected branchNames(member: PlatformUser): string {
    const ids = member.branchIds?.length ? member.branchIds : member.branchId ? [member.branchId] : [];
    const names = ids
      .map((id) => this.selected()?.branches.find((branch) => branch.id === id)?.name)
      .filter((name): name is string => !!name);
    return names.length ? names.join(', ') : '—';
  }

  /* -------------------------------- settings ------------------------------ */

  protected async onSettingsBranchChange(branchId: string): Promise<void> {
    const restaurant = this.selected();
    if (!restaurant || !branchId) return;

    this.settingsBranchId = branchId;
    this.settingsDraft = null;
    this.applyConfirm.set(false);
    this.busy.set(true);
    try {
      const form = await this.api.get<PlatformSettings>(
        `/platform/restaurants/${restaurant.id}/branches/${branchId}/settings`,
      );
      this.settingsDraft = form;
      this.tipPresetsText = (form.tipPresets ?? []).join(', ');
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
    }
  }

  protected async applyToAllBranches(): Promise<void> {
    const restaurant = this.selected();
    if (!restaurant || !this.settingsBranchId) return;
    this.busy.set(true);
    try {
      const result = await this.api.post<{ branchesUpdated: number }>(
        `/platform/restaurants/${restaurant.id}/branches/${this.settingsBranchId}/settings/apply-to-all`,
      );
      this.applyConfirm.set(false);
      await this.refreshDetail();
      this.toast.notify({
        message: result.branchesUpdated
          ? `Settings applied to ${result.branchesUpdated} other branch(es).`
          : 'This is the only branch; nothing to copy.',
        tone: result.branchesUpdated ? 'success' : 'warning',
      });
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
    }
  }

  protected async saveSettings(): Promise<void> {
    const restaurant = this.selected();
    const form = this.settingsDraft;
    if (!restaurant || !form || !this.settingsBranchId) return;

    this.busy.set(true);
    try {
      await this.api.put(
        `/platform/restaurants/${restaurant.id}/branches/${this.settingsBranchId}/settings`,
        {
          restaurant: form.restaurant,
          branch: form.branch,
          phone: form.phone || null,
          address: form.address || null,
          taxRate: Number(form.taxRate) || 0,
          pricesIncludeTax: form.pricesIncludeTax,
          serviceCharge: Number(form.serviceCharge) || 0,
          takeawayFee: Number(form.takeawayFee) || 0,
          tipPresets: this.parsePresets(),
          cash: form.cash,
          qr: form.qr,
          phonePay: form.phonePay,
          webhookSecret: form.webhookSecret || null,
          telebirr: form.telebirr || null,
          cbe: form.cbe || null,
          accountName: form.accountName || null,
          paymentQr: form.paymentQr || null,
        },
      );
      if (this.moduleInventoryAllowed()) {
        await this.api.patch(
          `/platform/restaurants/${restaurant.id}/branches/${this.settingsBranchId}/settings/inventory`,
          {
            enabled: true,
            blockNegativeStock: form.inventoryBlockNegativeStock,
            approvalThreshold: Number(form.inventoryAdjustmentApprovalThreshold) || 0,
          },
        );
      }
      await this.onSettingsBranchChange(this.settingsBranchId);
      this.toast.notify({ message: 'Branch settings saved.', tone: 'success' });
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.busy.set(false);
    }
  }

  private parsePresets(): number[] {
    return this.tipPresetsText
      .split(',')
      .map((value) => Number(value.trim()))
      .filter((value) => Number.isFinite(value) && value > 0);
  }
}
