import { Component, computed, input, linkedSignal } from '@angular/core';
import { initials } from '../core/models';
import { Icon } from './icon';

/**
 * A restaurant's brand mark: the tenant's uploaded logo when there is one,
 * otherwise a monogram of its name, otherwise the neutral product mark.
 * Nothing restaurant-specific is baked into the client.
 */
@Component({
  selector: 'app-brand-mark',
  imports: [Icon],
  template: `
    <span class="brand-mark" [class.has-img]="showImage()" [class.is-mono]="!showImage() && !!monogram()">
      @if (showImage()) {
        <img [src]="logo()!" [alt]="name() ?? ''" (error)="broken.set(true)" />
      } @else if (monogram()) {
        <span class="brand-mono" aria-hidden="true">{{ monogram() }}</span>
      } @else {
        <app-icon name="logo" />
      }
    </span>
  `,
  styles: [
    `
      :host {
        display: inline-flex;
        flex: none;
      }
      .brand-mono {
        font-size: 0.72em;
        font-weight: 800;
        letter-spacing: 0.4px;
        line-height: 1;
      }
    `,
  ],
})
export class BrandMark {
  readonly logo = input<string | null | undefined>(null);
  readonly name = input<string | null | undefined>(null);

  /** Resets whenever a new logo URL comes in, so a fixed upload shows again. */
  protected readonly broken = linkedSignal({ source: this.logo, computation: () => false });
  protected readonly showImage = computed(() => !!this.logo() && !this.broken());
  protected readonly monogram = computed(() => initials(this.name()?.trim() ?? ''));
}
