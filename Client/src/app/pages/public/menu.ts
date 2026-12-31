import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, HostListener, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { assetUrl } from '../../core/api.config';
import { ApiService } from '../../core/api.service';
import { isPhone } from '../../core/input-guard';
import { TranslatePipe } from '../../core/i18n';
import { CustomerOrderStatus, money, OrderType, TableBookingStatus } from '../../core/models';
import { CustomerOrder, PublicTableBooking, QrMenu, QrMenuItem } from '../../core/qr-menu';
import { Icon } from '../../shared/icon';

interface CartLine {
  item: QrMenuItem;
  quantity: number;
}

const POLL_MS = 10_000;

/**
 * Customer-facing menu reached from a restaurant's menu link or QR code. The menu
 * is public for every active restaurant. Ordering and table booking appear only
 * when the SuperAdmin enabled online services for the restaurant.
 */
@Component({
  selector: 'app-public-menu',
  imports: [FormsModule, Icon, TranslatePipe],
  template: `
    <div class="pm">
      @if (loading()) {
        <div class="pm-state"><p>{{ 'Loading menu…' | t }}</p></div>
      } @else if (!menu()) {
        <div class="pm-state">
          <app-icon name="utensils" />
          <h1>{{ 'Menu not available' | t }}</h1>
          <p>{{ loadError() || ('We could not find this menu. Please ask a staff member.' | t) }}</p>
        </div>
      } @else {
        @let m = menu()!;
        <header class="pm-head" [class.has-cover]="!!cover()" [style.background-image]="cover() ? 'url(' + cover() + ')' : null">
          <div class="pm-head-inner">
            <div class="pm-brand">
              @if (logo() && !logoBroken()) {
                <img class="pm-logo" [src]="logo()" [alt]="m.restaurantName" (error)="logoBroken.set(true)" />
              } @else {
                <span class="pm-logo pm-mono" aria-hidden="true">{{ initials() }}</span>
              }
              <div class="pm-title">
                <span class="pm-kicker">{{ 'Menu' | t }}</span>
                <h1>{{ m.restaurantName }}</h1>
                @if (m.description) {
                  <p>{{ m.description }}</p>
                }
              </div>
            </div>
          </div>
        </header>

        @if (m.onlineServicesEnabled && !placed()) {
          <div class="pm-actions">
            <span class="hint">{{ 'Add dishes to order, or reserve a table for later.' | t }}</span>
            <button class="btn btn-secondary btn-sm" type="button" (click)="openBooking()">
              <app-icon name="clock" /> {{ 'Book a table' | t }}
            </button>
          </div>
        }

        @if (booked(); as booking) {
          <section class="card card-pad pm-placed">
            @switch (booking.status) {
              @case (TableBookingStatus.Pending) {
                <app-icon name="clock" />
                <h2>{{ 'Booking request sent' | t }}</h2>
                <p>{{ 'The restaurant will confirm your table shortly.' | t }}</p>
              }
              @case (TableBookingStatus.Confirmed) {
                <app-icon name="check-circle" style="color: var(--green)" />
                <h2>{{ 'Booking confirmed' | t }}</h2>
                @if (booking.tableNumber) {
                  <p>{{ 'Table' | t }} {{ booking.tableNumber }}</p>
                }
              }
              @default {
                <app-icon name="alert-circle" style="color: var(--red)" />
                <h2>{{ (booking.status === TableBookingStatus.Cancelled ? 'Booking cancelled' : 'Booking declined') | t }}</h2>
              }
            }
            <div class="pm-code">{{ booking.code }}</div>
            <p>{{ when(booking.reservedFor) }} · {{ booking.partySize }} {{ 'guests' | t }}</p>
            @if (booking.staffNote) {
              <p class="hint">{{ booking.staffNote }}</p>
            }
            <button class="btn btn-ghost btn-sm" type="button" (click)="dismissBooking()">{{ 'Close' | t }}</button>
          </section>
        }

        @if (placed(); as order) {
          <section class="card card-pad pm-placed">
            @switch (order.status) {
              @case (CustomerOrderStatus.Pending) {
                <app-icon name="clock" />
                <h2>{{ 'Order sent' | t }}</h2>
                <p>{{ 'A staff member will confirm your order shortly.' | t }}</p>
              }
              @case (CustomerOrderStatus.Accepted) {
                <app-icon name="check-circle" style="color: var(--green)" />
                <h2>{{ 'Order confirmed' | t }}</h2>
                <p>{{ 'Your order is being prepared.' | t }}</p>
              }
              @default {
                <app-icon name="alert-circle" style="color: var(--red)" />
                <h2>{{ 'Order declined' | t }}</h2>
                <p>{{ order.rejectionReason || ('Please ask a staff member for help.' | t) }}</p>
              }
            }
            <div class="pm-code">{{ order.code }}</div>
            <p class="hint">{{ 'Show this code to staff if they ask.' | t }}</p>
            <ul class="pm-summary">
              @for (line of order.items; track line.menuItemId) {
                <li><span>{{ line.quantity }} × {{ line.name }}</span><span>{{ money(line.unitPrice * line.quantity) }}</span></li>
              }
            </ul>
            <div class="between"><strong>{{ 'Estimated total' | t }}</strong><strong>{{ money(order.estimatedTotal) }}</strong></div>
            <button class="btn btn-secondary btn-block" type="button" style="margin-top: 14px" (click)="startOver()">
              {{ 'Order something else' | t }}
            </button>
          </section>
        } @else {
          <div class="pm-toolbar">
            <div class="pm-search">
              <app-icon name="search" />
              <input
                type="search"
                [placeholder]="'Search dishes and drinks' | t"
                [ngModel]="query()"
                (ngModelChange)="query.set($event)"
                [attr.aria-label]="'Search the menu' | t" maxlength="60" autocomplete="off" />
              @if (query()) {
                <button type="button" (click)="query.set('')" [attr.aria-label]="'Clear search' | t"><app-icon name="x" /></button>
              }
              <button type="button" class="pm-filter-btn" [class.on]="filtersOpen() || activeFilterCount() > 0" (click)="filtersOpen.set(!filtersOpen())">
                <app-icon name="filter" />
                @if (activeFilterCount()) {
                  <span>{{ activeFilterCount() }}</span>
                }
              </button>
            </div>

            @if (filtersOpen()) {
              <div class="pm-filters">
                @if (types().length > 1) {
                  <div class="pm-chips">
                    <button type="button" [class.on]="typeFilter() === 0" (click)="typeFilter.set(0)">{{ 'All' | t }}</button>
                    @for (type of types(); track type.value) {
                      <button type="button" [class.on]="typeFilter() === type.value" (click)="typeFilter.set(type.value)">{{ type.label | t }}</button>
                    }
                  </div>
                }
                @if (hasFastingInfo()) {
                  <div class="pm-chips">
                    <button type="button" [class.on]="fasting() === 'all'" (click)="fasting.set('all')">{{ 'Any' | t }}</button>
                    <button type="button" [class.on]="fasting() === 'fasting'" (click)="fasting.set('fasting')">🌱 {{ 'Fasting' | t }}</button>
                    <button type="button" [class.on]="fasting() === 'non'" (click)="fasting.set('non')">{{ 'Non-fasting' | t }}</button>
                  </div>
                }
                <div class="pm-chips">
                  <button type="button" [class.on]="availableOnly()" (click)="availableOnly.set(!availableOnly())">✓ {{ 'Available now' | t }}</button>
                  @if (hasFeatured()) {
                    <button type="button" [class.on]="featuredOnly()" (click)="featuredOnly.set(!featuredOnly())">★ {{ 'Popular' | t }}</button>
                  }
                  <select class="pm-sort" [ngModel]="sort()" (ngModelChange)="sort.set($event)" [attr.aria-label]="'Sort' | t">
                    <option value="menu">{{ 'Menu order' | t }}</option>
                    <option value="price-asc">{{ 'Price: low to high' | t }}</option>
                    <option value="price-desc">{{ 'Price: high to low' | t }}</option>
                    <option value="name">{{ 'Name A–Z' | t }}</option>
                  </select>
                </div>
              </div>
            }

            <nav class="pm-cats" [attr.aria-label]="'Menu categories' | t">
              @for (category of visibleCategories(); track category.id) {
                <a
                  [href]="'#cat-' + category.id"
                  [class.active]="(activeCategory() ?? visibleCategories()[0]?.id) === category.id"
                  (click)="scrollTo($event, category.id)"
                >{{ category.name }} <small>{{ category.items.length }}</small></a>
              }
            </nav>
          </div>

          @if (isFiltering()) {
            <div class="pm-result">
              <span>{{ resultCount() }} {{ (resultCount() === 1 ? 'item' : 'items') | t }}</span>
              <button type="button" (click)="clearFilters()">{{ 'Clear all' | t }}</button>
            </div>
          }

          @if (!visibleCategories().length) {
            <div class="pm-state">
              <app-icon name="search" />
              <h1>{{ 'Nothing matches' | t }}</h1>
              <p>{{ 'Try another name or clear the filters.' | t }}</p>
              <button class="btn btn-secondary btn-sm" type="button" (click)="clearFilters()">{{ 'Clear all' | t }}</button>
            </div>
          }

          @for (category of visibleCategories(); track category.id) {
            <section class="pm-section" [id]="'cat-' + category.id">
              <h2>{{ category.name }}</h2>
              @if (category.description) {
                <p class="hint">{{ category.description }}</p>
              }
              <div class="pm-grid">
                @for (item of category.items; track item.id) {
                  <article class="pm-card" [class.off]="!item.isAvailable" [class.in-cart]="quantityOf(item.id) > 0">
                    <div class="pm-media" [style.--tint]="tint(item.name)">
                      @if (item.imageUrl && !brokenImages().has(item.id)) {
                        <img [src]="asset(item.imageUrl)" [alt]="item.name" loading="lazy" (error)="markBroken(item.id)" />
                      } @else {
                        <span class="pm-initial" aria-hidden="true">{{ item.name.charAt(0) }}</span>
                      }
                      @if (!item.isAvailable) {
                        <span class="pm-flag">{{ 'Sold out' | t }}</span>
                      } @else if (item.isFeatured) {
                        <span class="pm-flag pm-pop">★ {{ 'Popular' | t }}</span>
                      }
                      @if (item.fastingType === 1) {
                        <span class="pm-tag">🌱 {{ 'Fasting' | t }}</span>
                      }
                      @if (item.isAvailable && quantityOf(item.id) > 0) {
                        <span class="pm-badge">{{ quantityOf(item.id) }}</span>
                      }
                    </div>
                    <div class="pm-card-body">
                      <h3>{{ item.name }}</h3>
                      @if (item.nameAm) {
                        <span class="pm-sub">{{ item.nameAm }}</span>
                      }
                      @if (item.description) {
                        <p>{{ item.description }}</p>
                      }
                      <div class="pm-card-foot">
                        <span class="pm-price">{{ money(item.unitPrice) }}</span>
                        @if (item.isAvailable && m.onlineServicesEnabled) {
                          @if (quantityOf(item.id) === 0) {
                            <button class="pm-add" type="button" (click)="add(item)" [attr.aria-label]="('Add' | t) + ' ' + item.name">
                              <app-icon name="plus" />
                            </button>
                          } @else {
                            <div class="pm-stepper">
                              <button type="button" (click)="remove(item)" [attr.aria-label]="'Remove one' | t">−</button>
                              <span>{{ quantityOf(item.id) }}</span>
                              <button type="button" (click)="add(item)" [attr.aria-label]="'Add one' | t">+</button>
                            </div>
                          }
                        }
                      </div>
                    </div>
                  </article>
                }
              </div>
            </section>
          }

          @if (m.onlineServicesEnabled && count() > 0) {
            <div class="pm-bar">
              <button class="btn btn-primary btn-block btn-lg" type="button" (click)="checkout.set(true)">
                {{ 'Review order' | t }} · {{ count() }} · {{ money(total()) }}
              </button>
            </div>
          }

          @if (checkout()) {
            <div class="pm-sheet-backdrop" (click)="checkout.set(false)"></div>
            <section class="pm-sheet card" role="dialog" aria-modal="true">
              <div class="card-head">
                <div class="card-title">{{ 'Your order' | t }}</div>
                <button class="btn btn-ghost btn-sm" type="button" (click)="checkout.set(false)" [attr.aria-label]="'Close' | t"><app-icon name="x" /></button>
              </div>
              <div class="card-pad pm-form">
                <ul class="pm-summary">
                  @for (line of cartLines(); track line.item.id) {
                    <li><span>{{ line.quantity }} × {{ line.item.name }}</span><span>{{ money(line.item.unitPrice * line.quantity) }}</span></li>
                  }
                </ul>

                @if (m.branches.length > 1) {
                  <div class="field">
                    <label class="label">{{ 'Branch' | t }}</label>
                    <select class="select" [(ngModel)]="branchId">
                      <option value="" disabled>{{ 'Choose a branch' | t }}</option>
                      @for (branch of m.branches; track branch.id) {
                        <option [value]="branch.id">{{ branch.name }}</option>
                      }
                    </select>
                  </div>
                }

                <div class="pm-toggle">
                  <button type="button" class="btn btn-sm" [class.btn-primary]="orderType === OrderType.DineIn" [class.btn-secondary]="orderType !== OrderType.DineIn" (click)="orderType = OrderType.DineIn">{{ 'Eat here' | t }}</button>
                  <button type="button" class="btn btn-sm" [class.btn-primary]="orderType === OrderType.Takeaway" [class.btn-secondary]="orderType !== OrderType.Takeaway" (click)="orderType = OrderType.Takeaway">{{ 'Takeaway' | t }}</button>
                </div>

                @if (orderType === OrderType.DineIn) {
                  <div class="field">
                    <label class="label">{{ 'Table number' | t }}</label>
                    <input class="input" maxlength="20" [(ngModel)]="tableNumber" [readonly]="tableFromLink" required />
                  </div>
                }
                <div class="field">
                  <label class="label">{{ 'Your name (optional)' | t }}</label>
                  <input class="input" maxlength="80" [(ngModel)]="customerName" autocomplete="name" required />
                </div>
                <div class="field">
                  <label class="label">{{ 'Phone (optional)' | t }}</label>
                  <input class="input" type="tel" maxlength="13" [(ngModel)]="customerPhone" inputmode="tel" minlength="9" data-format="phone" pattern="\+?[0-9]{9,12}" autocomplete="tel" />
                </div>
                <div class="field">
                  <label class="label">{{ 'Notes for the kitchen (optional)' | t }}</label>
                  <textarea class="input" rows="2" maxlength="500" [(ngModel)]="notes"></textarea>
                </div>

                @if (error()) {
                  <div class="pill pill-red">{{ error() }}</div>
                }

                <div class="between"><strong>{{ 'Estimated total' | t }}</strong><strong>{{ money(total()) }}</strong></div>
                <p class="hint">{{ 'Taxes and fees are added when staff confirm your order. You pay at the restaurant.' | t }}</p>
                <button class="btn btn-primary btn-block btn-lg" type="button" [disabled]="submitting()" (click)="submit()">
                  {{ submitting() ? ('Sending…' | t) : ('Send order' | t) }}
                </button>
              </div>
            </section>
          }
        }

        @if (booking()) {
          <div class="pm-sheet-backdrop" (click)="booking.set(false)"></div>
          <section class="pm-sheet card" role="dialog" aria-modal="true">
            <div class="card-head">
              <div class="card-title">{{ 'Book a table' | t }}</div>
              <button class="btn btn-ghost btn-sm" type="button" (click)="booking.set(false)" [attr.aria-label]="'Close' | t"><app-icon name="x" /></button>
            </div>
            <div class="card-pad pm-form">
              @if (m.branches.length > 1) {
                <div class="field">
                  <label class="label">{{ 'Branch' | t }}</label>
                  <select class="select" [(ngModel)]="branchId">
                    <option value="" disabled>{{ 'Choose a branch' | t }}</option>
                    @for (branch of m.branches; track branch.id) {
                      <option [value]="branch.id">{{ branch.name }}</option>
                    }
                  </select>
                </div>
              }
              <div class="field">
                <label class="label">{{ 'Date and time' | t }}</label>
                <input class="input" type="datetime-local" [min]="minBookingTime()" [(ngModel)]="bookingTime" />
              </div>
              <div class="field">
                <label class="label">{{ 'Guests' | t }}</label>
                <input class="input" type="number" min="1" max="50" [(ngModel)]="partySize" step="1" />
              </div>
              <div class="field">
                <label class="label">{{ 'Your name' | t }}</label>
                <input class="input" maxlength="80" [(ngModel)]="customerName" autocomplete="name" required />
              </div>
              <div class="field">
                <label class="label">{{ 'Phone' | t }}</label>
                <input class="input" type="tel" maxlength="13" [(ngModel)]="customerPhone" inputmode="tel" minlength="9" data-format="phone" pattern="\+?[0-9]{9,12}" autocomplete="tel" />
              </div>
              <div class="field">
                <label class="label">{{ 'Notes (optional)' | t }}</label>
                <textarea class="input" rows="2" maxlength="500" [(ngModel)]="bookingNotes"></textarea>
              </div>
              @if (bookingError()) {
                <div class="pill pill-red">{{ bookingError() }}</div>
              }
              <button class="btn btn-primary btn-block btn-lg" type="button" [disabled]="submitting()" (click)="submitBooking()">
                {{ submitting() ? ('Sending…' | t) : ('Request booking' | t) }}
              </button>
            </div>
          </section>
        }
      }
    </div>
  `,
  styles: [
    `
      :host{display:block;overflow-x:clip}
      .pm {
        max-width: 960px;
        margin: 0 auto;
        min-height: 100vh;
        padding-bottom: 96px;
      }
      .pm-state {
        display: grid;
        place-items: center;
        text-align: center;
        gap: 8px;
        padding: 80px 24px;
        color: var(--muted);
      }
      .pm-state h1 {
        color: var(--ink);
        font-size: 22px;
        margin: 0;
      }
      .pm-head{position:relative;margin:0 calc(50% - 50vw);background:linear-gradient(135deg,#1c1f24,#2b2118) center/cover no-repeat;color:#fff}
      .pm-head::before{content:'';position:absolute;inset:0;background:linear-gradient(180deg,rgba(0,0,0,0),rgba(0,0,0,.35))}
      .pm-head-inner{position:relative;max-width:960px;margin:0 auto;padding:22px 18px 26px}
      .pm-head.has-cover::before{background:linear-gradient(180deg,rgba(0,0,0,.2),rgba(0,0,0,.7))}
      .pm-head.has-cover .pm-head-inner{padding-top:56px}
      .pm-brand{display:flex;align-items:center;gap:14px;min-width:0}
      .pm-logo{flex:none;width:64px;height:64px;border-radius:18px;object-fit:cover;background:#fff;box-shadow:0 0 0 3px rgba(255,255,255,.9),0 6px 18px rgba(0,0,0,.3)}
      .pm-mono{display:grid;place-items:center;background:var(--brand-gradient);color:var(--on-brand);font-weight:700;font-size:22px;letter-spacing:.5px}
      .pm-title{min-width:0}
      .pm-kicker{font-size:11px;font-weight:600;letter-spacing:1.2px;text-transform:uppercase;opacity:.7}
      .pm-head h1{margin:2px 0 0;font-size:24px;line-height:1.15;overflow-wrap:anywhere}
      .pm-head p{margin:4px 0 0;font-size:14px;opacity:.85;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden}
      @media (min-width:720px){.pm-logo{width:76px;height:76px;border-radius:20px}.pm-head h1{font-size:30px}.pm-head-inner{padding:30px 18px 32px}}
      .pm-actions {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 10px;
        padding: 10px 14px 0;
      }
      .pm-toolbar{position:sticky;top:0;z-index:3;background:var(--bg);border-bottom:1px solid var(--line);padding:10px 14px 0;display:grid;gap:8px}
      .pm-search{display:flex;align-items:center;gap:8px;background:var(--card);border:1px solid var(--line);border-radius:999px;padding:4px 4px 4px 14px;color:var(--muted)}
      .pm-search input{flex:1;min-width:0;border:0;outline:0;background:none;font:inherit;font-size:15px;padding:6px 0;color:var(--ink)}
      .pm-search button{border:0;background:none;color:var(--muted);display:grid;place-items:center;width:32px;height:32px;border-radius:50%;cursor:pointer}
      .pm-search .pm-filter-btn{width:auto;min-width:36px;padding:0 10px;gap:4px;grid-auto-flow:column;background:var(--bg)}
      .pm-filter-btn.on{background:var(--brand-gradient);color:var(--on-brand)}
      .pm-filter-btn span{font-size:12px;font-weight:700}
      .pm-filters{display:grid;gap:8px}
      .pm-chips,.pm-cats{display:flex;gap:8px;overflow-x:auto;scrollbar-width:none}
      .pm-chips button,.pm-sort{flex:none;border:1px solid var(--line);background:var(--card);color:var(--ink);border-radius:999px;padding:6px 12px;font:inherit;font-size:13px;cursor:pointer}
      .pm-chips button.on{background:var(--brand-gradient);border-color:transparent;color:var(--on-brand)}
      .pm-cats a{flex:none;padding:8px 2px 10px;margin-right:12px;color:var(--muted);text-decoration:none;font-size:14px;font-weight:500;border-bottom:2px solid transparent;white-space:nowrap}
      .pm-cats a small{font-size:11px;opacity:.7}
      .pm-cats a.active{color:var(--brand-dark);border-color:var(--brand)}
      .pm-result{display:flex;justify-content:space-between;align-items:center;padding:10px 14px 0;font-size:13px;color:var(--muted)}
      .pm-result button{border:0;background:none;color:var(--brand-dark);font:inherit;font-weight:600;cursor:pointer}
      .pm-pop{background:rgba(255,106,53,.94)!important}
      .pm-tag{position:absolute;left:8px;bottom:8px;font-size:11px;font-weight:600;padding:2px 8px;border-radius:999px;background:rgba(11,10,10,.82);color:var(--green);border:1px solid var(--green-line)}
      .pm-section {
        padding: 14px;
        scroll-margin-top: 120px;
      }
      .pm-section h2 {
        font-size: 18px;
        margin: 6px 0 10px;
      }
      .pm-grid {
        display: grid;
        grid-template-columns: repeat(2, minmax(0, 1fr));
        gap: 12px;
      }
      @media (min-width: 640px) {
        .pm-grid {
          grid-template-columns: repeat(3, minmax(0, 1fr));
          gap: 16px;
        }
      }
      @media (min-width: 900px) {
        .pm-grid {
          grid-template-columns: repeat(4, minmax(0, 1fr));
        }
      }
      .pm-card {
        display: flex;
        flex-direction: column;
        background: var(--card);
        border: 1px solid var(--line);
        border-radius: var(--radius);
        overflow: hidden;
        box-shadow: var(--shadow);
        transition: transform 0.15s ease, box-shadow 0.15s ease, border-color 0.15s ease;
      }
      @media (hover: hover) {
        .pm-card:hover {
          transform: translateY(-2px);
          box-shadow: var(--shadow-lg);
        }
      }
      .pm-card.in-cart {
        border-color: var(--brand);
      }
      .pm-card.off {
        opacity: 0.6;
      }
      .pm-card.off img {
        filter: grayscale(1);
      }
      .pm-media {
        position: relative;
        aspect-ratio: 4 / 3;
        display: grid;
        place-items: center;
        background:
          radial-gradient(circle at 30% 25%, rgba(255, 255, 255, 0.08), transparent 60%),
          linear-gradient(160deg, hsl(var(--tint, 24) 26% 17%), hsl(var(--tint, 24) 30% 10%));
      }
      .pm-media img {
        position: absolute;
        inset: 0;
        width: 100%;
        height: 100%;
        object-fit: cover;
      }
      .pm-initial {
        font-size: 40px;
        font-weight: 700;
        color: hsl(var(--tint, 24) 52% 68%);
        text-transform: uppercase;
      }
      .pm-flag,
      .pm-badge {
        position: absolute;
        top: 8px;
        font-size: 12px;
        font-weight: 600;
        border-radius: 999px;
      }
      .pm-flag {
        left: 8px;
        padding: 3px 10px;
        background: rgba(32, 37, 43, 0.82);
        color: #fff;
      }
      .pm-badge {
        right: 8px;
        min-width: 24px;
        height: 24px;
        display: grid;
        place-items: center;
        padding: 0 6px;
        background: var(--brand-gradient);
        color: var(--on-brand);
      }
      .pm-card-body {
        display: flex;
        flex-direction: column;
        gap: 2px;
        padding: 10px 12px 12px;
        flex: 1;
      }
      .pm-card-body h3 {
        margin: 0;
        font-size: 15px;
        line-height: 1.25;
      }
      .pm-sub {
        font-size: 12px;
        color: var(--muted);
      }
      .pm-card-body p {
        margin: 2px 0 0;
        color: var(--muted);
        font-size: 12.5px;
        line-height: 1.4;
        display: -webkit-box;
        -webkit-line-clamp: 2;
        -webkit-box-orient: vertical;
        overflow: hidden;
      }
      .pm-card-foot {
        margin-top: auto;
        padding-top: 8px;
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 8px;
      }
      .pm-price {
        font-weight: 700;
        color: var(--brand-dark);
      }
      .pm-add {
        width: 34px;
        height: 34px;
        border-radius: 50%;
        border: 0;
        display: grid;
        place-items: center;
        background: var(--brand-gradient);
        color: var(--on-brand);
        cursor: pointer;
        box-shadow: 0 4px 12px rgba(255, 106, 53, 0.35);
      }
      .pm-add:active {
        transform: scale(0.94);
      }
      .pm-stepper {
        display: flex;
        align-items: center;
        border-radius: 999px;
        background: var(--brand-soft);
        border: 1px solid var(--brand-line);
      }
      .pm-stepper button {
        width: 30px;
        height: 30px;
        border: 0;
        background: transparent;
        color: var(--brand-dark);
        font-size: 18px;
        cursor: pointer;
      }
      .pm-stepper span {
        min-width: 18px;
        text-align: center;
        font-weight: 600;
      }
      .pm-bar {
        position: fixed;
        left: 0;
        right: 0;
        bottom: 0;
        padding: 12px 14px calc(12px + env(safe-area-inset-bottom));
        background: linear-gradient(180deg, transparent, var(--bg) 30%);
        max-width: 720px;
        margin: 0 auto;
      }
      .pm-sheet-backdrop {
        position: fixed;
        inset: 0;
        background: rgba(0, 0, 0, 0.4);
        z-index: 10;
      }
      .pm-sheet {
        position: fixed;
        left: 0;
        right: 0;
        bottom: 0;
        z-index: 11;
        max-width: 720px;
        margin: 0 auto;
        max-height: 90vh;
        overflow-y: auto;
        border-radius: var(--radius) var(--radius) 0 0;
      }
      .pm-form {
        display: grid;
        gap: 12px;
      }
      .pm-toggle {
        display: flex;
        gap: 8px;
      }
      .pm-summary {
        list-style: none;
        margin: 0;
        padding: 0;
        display: grid;
        gap: 6px;
      }
      .pm-summary li {
        display: flex;
        justify-content: space-between;
        gap: 12px;
      }
      .pm-placed {
        margin: 16px 14px;
        display: grid;
        gap: 8px;
        text-align: center;
      }
      .pm-placed h2 {
        margin: 0;
      }
      .pm-placed .pm-summary,
      .pm-placed .between {
        text-align: left;
      }
      .pm-code {
        font-size: 28px;
        font-weight: 700;
        letter-spacing: 2px;
      }
    `,
  ],
})
export class PublicMenuPage implements OnInit, OnDestroy {
  private readonly api = inject(ApiService);
  private readonly route = inject(ActivatedRoute);

  protected readonly money = money;
  protected readonly OrderType = OrderType;
  protected readonly CustomerOrderStatus = CustomerOrderStatus;
  protected readonly TableBookingStatus = TableBookingStatus;
  protected readonly asset = assetUrl;
  protected readonly loading = signal(true);
  protected readonly menu = signal<QrMenu | null>(null);
  /** Why the menu could not be loaded, so a server or network problem is not mistaken for a missing menu. */
  protected readonly loadError = signal('');
  protected readonly cart = signal<Record<string, CartLine>>({});
  protected readonly checkout = signal(false);
  protected readonly submitting = signal(false);
  protected readonly error = signal('');
  protected readonly placed = signal<CustomerOrder | null>(null);
  protected readonly booking = signal(false);
  protected readonly booked = signal<PublicTableBooking | null>(null);
  protected readonly bookingError = signal('');

  protected readonly logo = computed(() => assetUrl(this.menu()?.logoUrl) ?? null);
  protected readonly logoBroken = signal(false);
  /** Two-letter monogram shown when the restaurant has no logo. */
  protected readonly initials = computed(() =>
    (this.menu()?.restaurantName ?? '')
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((w) => w[0]!.toUpperCase())
      .join(''),
  );
  protected readonly cover = computed(() => assetUrl(this.menu()?.coverImageUrl) ?? null);
  protected readonly cartLines = computed(() => Object.values(this.cart()));
  protected readonly count = computed(() => this.cartLines().reduce((sum, line) => sum + line.quantity, 0));
  protected readonly total = computed(() =>
    this.cartLines().reduce((sum, line) => sum + line.item.unitPrice * line.quantity, 0),
  );

  protected slug = '';
  protected branchId = '';
  protected orderType: OrderType.DineIn | OrderType.Takeaway = OrderType.DineIn;
  protected tableNumber = '';
  protected tableFromLink = false;
  protected customerName = '';
  protected customerPhone = '';
  protected notes = '';
  protected bookingTime = '';
  protected partySize = 2;
  protected bookingNotes = '';
  private pollTimer: ReturnType<typeof setInterval> | null = null;
  private bookingTimer: ReturnType<typeof setInterval> | null = null;

  async ngOnInit(): Promise<void> {
    this.slug = this.route.snapshot.paramMap.get('slug') ?? '';
    const query = this.route.snapshot.queryParamMap;
    const table = query.get('table')?.trim() ?? '';
    if (table) {
      this.tableNumber = table.slice(0, 20);
      this.tableFromLink = true;
    }

    try {
      const menu = await this.api.get<QrMenu>(`/public/menu/${encodeURIComponent(this.slug)}`);
      this.menu.set(menu);
      const branchCode = query.get('branch')?.trim().toLowerCase();
      const fromLink = branchCode ? menu.branches.find((b) => b.code.toLowerCase() === branchCode) : undefined;
      this.branchId = fromLink?.id ?? (menu.branches.length === 1 ? menu.branches[0].id : '');
      if (typeof document !== 'undefined') document.title = menu.restaurantName;
    } catch (error) {
      this.menu.set(null);
      const status = error instanceof HttpErrorResponse ? error.status : -1;
      if (status === 404) this.loadError.set('');
      else if (status === 0) this.loadError.set('The menu server could not be reached. Check your connection and try again.');
      else this.loadError.set(this.api.message(error));
      console.error('[public-menu] failed to load menu', error);
    } finally {
      this.loading.set(false);
    }
  }

  ngOnDestroy(): void {
    this.stopPolling();
    this.stopBookingPolling();
  }

  protected when(iso: string): string {
    return new Date(iso).toLocaleString(undefined, {
      weekday: 'short',
      day: 'numeric',
      month: 'short',
      hour: '2-digit',
      minute: '2-digit',
    });
  }

  /** Earliest value for the datetime-local picker, in the customer's local time. */
  protected minBookingTime(): string {
    const now = new Date();
    now.setMinutes(now.getMinutes() - now.getTimezoneOffset());
    return now.toISOString().slice(0, 16);
  }

  protected openBooking(): void {
    this.bookingError.set('');
    this.booking.set(true);
  }

  protected dismissBooking(): void {
    this.stopBookingPolling();
    this.booked.set(null);
  }

  protected async submitBooking(): Promise<void> {
    const menu = this.menu();
    if (!menu) return;
    this.bookingError.set('');
    if (menu.branches.length > 1 && !this.branchId) {
      this.bookingError.set('Choose the branch you want to book at.');
      return;
    }
    const when = this.bookingTime ? new Date(this.bookingTime) : null;
    if (!when || Number.isNaN(when.getTime())) {
      this.bookingError.set('Choose a date and time.');
      return;
    }
    if (!this.customerName.trim() || !this.customerPhone.trim()) {
      this.bookingError.set('Enter your name and phone number.');
      return;
    }
    if (!isPhone(this.customerPhone)) {
      this.bookingError.set('Enter a valid phone number, e.g. 0912 345 678.');
      return;
    }

    this.submitting.set(true);
    try {
      const booking = await this.api.post<PublicTableBooking>(
        `/public/menu/${encodeURIComponent(this.slug)}/bookings`,
        {
          branchId: this.branchId || null,
          customerName: this.customerName.trim(),
          customerPhone: this.customerPhone.trim(),
          partySize: Math.max(1, Math.min(50, Math.round(Number(this.partySize) || 1))),
          reservedFor: when.toISOString(),
          notes: this.bookingNotes.trim() || null,
        },
      );
      this.booked.set(booking);
      this.booking.set(false);
      this.bookingNotes = '';
      this.startBookingPolling(booking.id);
    } catch (error) {
      this.bookingError.set(this.api.message(error));
    } finally {
      this.submitting.set(false);
    }
  }

  private startBookingPolling(id: string): void {
    this.stopBookingPolling();
    this.bookingTimer = setInterval(async () => {
      try {
        const booking = await this.api.get<PublicTableBooking>(
          `/public/menu/${encodeURIComponent(this.slug)}/bookings/${id}`,
        );
        if (this.booked()?.id !== id) return;
        this.booked.set(booking);
        if (booking.status !== TableBookingStatus.Pending) this.stopBookingPolling();
      } catch {
        // Keep the last known state.
      }
    }, POLL_MS);
  }

  private stopBookingPolling(): void {
    if (this.bookingTimer) clearInterval(this.bookingTimer);
    this.bookingTimer = null;
  }

  /* --------------------------- search and filters --------------------------- */

  protected readonly query = signal('');
  protected readonly filtersOpen = signal(false);
  /** 0 = all; otherwise MenuCategoryType (1 food, 2 beverage, 3 extra). */
  protected readonly typeFilter = signal(0);
  protected readonly fasting = signal<'all' | 'fasting' | 'non'>('all');
  protected readonly availableOnly = signal(false);
  protected readonly featuredOnly = signal(false);
  protected readonly sort = signal<'menu' | 'price-asc' | 'price-desc' | 'name'>('menu');
  protected readonly activeCategory = signal<string | null>(null);

  protected readonly types = computed(() => {
    const labels: Record<number, string> = { 1: 'Food', 2: 'Drinks', 3: 'Extras' };
    const present = new Set((this.menu()?.categories ?? []).map((c) => c.type ?? 1));
    return [1, 2, 3].filter((t) => present.has(t)).map((value) => ({ value, label: labels[value] }));
  });
  protected readonly hasFastingInfo = computed(() =>
    (this.menu()?.categories ?? []).some((c) => c.items.some((i) => i.fastingType === 1 || i.fastingType === 2)),
  );
  protected readonly hasFeatured = computed(() =>
    (this.menu()?.categories ?? []).some((c) => c.items.some((i) => i.isFeatured)),
  );
  protected readonly activeFilterCount = computed(
    () =>
      (this.typeFilter() ? 1 : 0) +
      (this.fasting() !== 'all' ? 1 : 0) +
      (this.availableOnly() ? 1 : 0) +
      (this.featuredOnly() ? 1 : 0) +
      (this.sort() !== 'menu' ? 1 : 0),
  );
  protected readonly isFiltering = computed(() => !!this.query().trim() || this.activeFilterCount() > 0);

  /** Categories and items left after search, filters and sorting; empty categories are dropped. */
  protected readonly visibleCategories = computed(() => {
    const term = this.query().trim().toLowerCase();
    const type = this.typeFilter();
    const fasting = this.fasting();
    const sort = this.sort();
    return (this.menu()?.categories ?? [])
      .filter((c) => !type || (c.type ?? 1) === type)
      .map((c) => {
        const items = c.items.filter(
          (i) =>
            (!term ||
              i.name.toLowerCase().includes(term) ||
              (i.nameAm ?? '').toLowerCase().includes(term) ||
              (i.description ?? '').toLowerCase().includes(term) ||
              c.name.toLowerCase().includes(term)) &&
            (fasting === 'all' || i.fastingType === (fasting === 'fasting' ? 1 : 2)) &&
            (!this.availableOnly() || i.isAvailable) &&
            (!this.featuredOnly() || i.isFeatured),
        );
        if (sort === 'price-asc') items.sort((a, b) => a.unitPrice - b.unitPrice);
        else if (sort === 'price-desc') items.sort((a, b) => b.unitPrice - a.unitPrice);
        else if (sort === 'name') items.sort((a, b) => a.name.localeCompare(b.name));
        return { ...c, items };
      })
      .filter((c) => c.items.length > 0);
  });
  protected readonly resultCount = computed(() =>
    this.visibleCategories().reduce((sum, c) => sum + c.items.length, 0),
  );

  protected clearFilters(): void {
    this.query.set('');
    this.typeFilter.set(0);
    this.fasting.set('all');
    this.availableOnly.set(false);
    this.featuredOnly.set(false);
    this.sort.set('menu');
  }

  /** Highlights the category whose section is currently under the sticky toolbar. */
  @HostListener('window:scroll')
  protected onScroll(): void {
    const offset = (document.querySelector('.pm-toolbar')?.getBoundingClientRect().bottom ?? 0) + 16;
    let current: string | null = null;
    for (const category of this.visibleCategories()) {
      const top = document.getElementById(`cat-${category.id}`)?.getBoundingClientRect().top;
      if (top !== undefined && top <= offset) current = category.id;
    }
    current ??= this.visibleCategories()[0]?.id ?? null;
    if (current !== this.activeCategory()) {
      this.activeCategory.set(current);
      document.querySelector(`.pm-cats a[href="#cat-${current}"]`)?.scrollIntoView({ block: 'nearest', inline: 'center' });
    }
  }

  /** Items whose photo failed to load fall back to the lettered tile. */
  protected readonly brokenImages = signal<ReadonlySet<string>>(new Set());

  protected markBroken(id: string): void {
    this.brokenImages.update((set) => new Set(set).add(id));
  }

  /** Stable warm hue per dish name for the placeholder tile of items without a photo. */
  protected tint(name: string): number {
    let hash = 0;
    for (const char of name) hash = (hash * 31 + char.charCodeAt(0)) >>> 0;
    return 8 + (hash % 42);
  }

  protected quantityOf(id: string): number {
    return this.cart()[id]?.quantity ?? 0;
  }

  protected add(item: QrMenuItem): void {
    this.cart.update((cart) => {
      const current = cart[item.id]?.quantity ?? 0;
      return { ...cart, [item.id]: { item, quantity: Math.min(50, current + 1) } };
    });
  }

  protected remove(item: QrMenuItem): void {
    this.cart.update((cart) => {
      const next = { ...cart };
      const current = next[item.id]?.quantity ?? 0;
      if (current <= 1) delete next[item.id];
      else next[item.id] = { item, quantity: current - 1 };
      return next;
    });
    if (this.count() === 0) this.checkout.set(false);
  }

  protected scrollTo(event: Event, id: string): void {
    event.preventDefault();
    document.getElementById(`cat-${id}`)?.scrollIntoView({ behavior: 'smooth' });
  }

  protected async submit(): Promise<void> {
    const menu = this.menu();
    if (!menu) return;
    this.error.set('');
    if (menu.branches.length > 1 && !this.branchId) {
      this.error.set('Choose the branch you are ordering from.');
      return;
    }
    if (this.orderType === OrderType.DineIn && !this.tableNumber.trim()) {
      this.error.set('Enter your table number so staff can find you.');
      return;
    }
    if (this.customerPhone.trim() && !isPhone(this.customerPhone)) {
      this.error.set('Enter a valid phone number, or leave it blank.');
      return;
    }

    this.submitting.set(true);
    try {
      const order = await this.api.post<CustomerOrder>(`/public/menu/${encodeURIComponent(this.slug)}/orders`, {
        branchId: this.branchId || null,
        orderType: this.orderType,
        tableNumber: this.orderType === OrderType.DineIn ? this.tableNumber.trim() : null,
        customerName: this.customerName.trim() || null,
        customerPhone: this.customerPhone.trim() || null,
        notes: this.notes.trim() || null,
        items: this.cartLines().map((line) => ({ menuItemId: line.item.id, quantity: line.quantity })),
      });
      this.placed.set(order);
      this.checkout.set(false);
      this.cart.set({});
      this.startPolling(order.id);
    } catch (error) {
      this.error.set(this.api.message(error));
    } finally {
      this.submitting.set(false);
    }
  }

  protected startOver(): void {
    this.stopPolling();
    this.placed.set(null);
    this.notes = '';
  }

  private startPolling(id: string): void {
    this.stopPolling();
    this.pollTimer = setInterval(async () => {
      try {
        const order = await this.api.get<CustomerOrder>(
          `/public/menu/${encodeURIComponent(this.slug)}/orders/${id}`,
        );
        if (this.placed()?.id !== id) return;
        this.placed.set(order);
        if (order.status !== CustomerOrderStatus.Pending) this.stopPolling();
      } catch {
        // Keep the last known state; the customer can still ask staff.
      }
    }, POLL_MS);
  }

  private stopPolling(): void {
    if (this.pollTimer) clearInterval(this.pollTimer);
    this.pollTimer = null;
  }
}
