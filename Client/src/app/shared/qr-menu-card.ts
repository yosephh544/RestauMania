import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '../core/i18n';
import { qrCodeDataUrl, qrMenuUrl } from '../core/qr-menu';
import { ToastService } from '../core/toast.service';
import { Icon } from './icon';

export interface QrMenuCardBranch {
  code: string;
  name: string;
}

/**
 * Shows a restaurant's public menu link and its QR code, with an optional table
 * number for table tents. The menu is public for every restaurant; the text says
 * whether customers can also order and book from it.
 */
@Component({
  selector: 'app-qr-menu-card',
  imports: [FormsModule, Icon, TranslatePipe],
  template: `
    <div class="card qr-card">
      <div class="card-head">
        <div>
          <div class="card-title">{{ 'Customer QR menu' | t }}</div>
          <div class="card-sub">
            @if (onlineServices()) {
              {{ 'Customers scan this code to see the menu, order and book a table.' | t }}
            } @else {
              {{ 'Customers scan this code to see the menu. Online ordering and booking are off.' | t }}
            }
          </div>
        </div>
      </div>
      <div class="card-pad qr-body">
        <div class="qr-image">
          @if (qrImage()) {
            <img [src]="qrImage()" [alt]="'QR code for the menu link' | t" width="180" height="180" />
          }
        </div>
        <div class="qr-fields">
          @if (branches().length > 1) {
            <div class="field">
              <label class="label">{{ 'Branch' | t }}</label>
              <select class="select" [ngModel]="branch()" (ngModelChange)="branch.set($event)">
                <option value="">{{ 'Let the customer choose' | t }}</option>
                @for (option of branches(); track option.code) {
                  <option [value]="option.code">{{ option.name }} ({{ option.code }})</option>
                }
              </select>
            </div>
          }
          <div class="field">
            <label class="label">{{ 'Table number (optional)' | t }}</label>
            <input class="input" maxlength="20" [ngModel]="table()" (ngModelChange)="table.set($event)" [placeholder]="'e.g. T5' | t" />
          </div>
          <div class="field">
            <label class="label">{{ 'Menu link' | t }}</label>
            <div class="qr-link">
              <input class="input" readonly [value]="link()" (focus)="$any($event.target).select()" />
            </div>
          </div>
          <div class="qr-actions">
            <button class="btn btn-secondary" type="button" (click)="copy()"><app-icon name="check" /> {{ 'Copy link' | t }}</button>
            <a class="btn btn-secondary" [href]="link()" target="_blank" rel="noopener"><app-icon name="eye" /> {{ 'Open' | t }}</a>
            <button class="btn btn-primary" type="button" [disabled]="!qrImage()" (click)="download()"><app-icon name="qr" /> {{ 'Download QR' | t }}</button>
          </div>
        </div>
      </div>
    </div>
  `,
  styles: [
    `
      .qr-body {
        display: grid;
        grid-template-columns: 180px 1fr;
        gap: 18px;
        align-items: start;
      }
      .qr-image {
        width: 180px;
        height: 180px;
        border-radius: 16px;
        background: #fff;
        border: 1px solid var(--line-2);
        box-shadow: 0 10px 26px rgba(0, 0, 0, 0.32);
        padding: 8px;
        display: grid;
        place-items: center;
        overflow: hidden;
      }
      .qr-fields {
        display: grid;
        gap: 10px;
      }
      .qr-actions {
        display: flex;
        flex-wrap: wrap;
        gap: 8px;
      }
      @media (max-width: 640px) {
        .qr-body {
          grid-template-columns: 1fr;
          justify-items: center;
        }
        .qr-fields {
          width: 100%;
        }
      }
    `,
  ],
})
export class QrMenuCard {
  private readonly toast = inject(ToastService);

  readonly slug = input.required<string>();
  readonly restaurantName = input<string>('');
  readonly branches = input<QrMenuCardBranch[]>([]);
  readonly onlineServices = input<boolean>(false);

  protected readonly branch = signal('');
  protected readonly table = signal('');
  protected readonly qrImage = signal('');
  protected readonly link = computed(() =>
    qrMenuUrl(this.slug(), { branch: this.branch() || null, table: this.table() || null }),
  );

  constructor() {
    effect(() => {
      const link = this.link();
      void qrCodeDataUrl(link, 480).then(
        (image) => {
          if (this.link() === link) this.qrImage.set(image);
        },
        () => this.qrImage.set(''),
      );
    });
  }

  protected async copy(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.link());
      this.toast.notify({ message: 'Menu link copied.', tone: 'success' });
    } catch {
      this.toast.notify({ message: 'Copy failed. Select the link and copy it manually.', tone: 'error' });
    }
  }

  protected download(): void {
    const anchor = document.createElement('a');
    const parts = [this.slug(), this.branch(), this.table()].filter(Boolean).join('-');
    anchor.href = this.qrImage();
    anchor.download = `menu-qr-${parts.replace(/[^a-z0-9-]+/gi, '_')}.png`;
    anchor.click();
  }
}
