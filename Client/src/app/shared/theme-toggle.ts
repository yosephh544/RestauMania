import { Component, computed, inject, input } from '@angular/core';
import { TranslatePipe } from '../core/i18n';
import { ThemeService } from '../core/theme.service';
import { Icon } from './icon';

@Component({
  selector: 'app-theme-toggle',
  imports: [Icon, TranslatePipe],
  template: `
    <button
      [class]="ghost() ? 'lang-btn auth-lang theme-toggle-pill' : 'icon-btn'"
      type="button"
      (click)="theme.toggle()"
      [attr.title]="label() | t"
      [attr.aria-label]="label() | t"
    >
      <app-icon [name]="theme.theme() === 'dark' ? 'sun' : 'moon'" />
    </button>
  `,
})
export class ThemeToggleComponent {
  readonly ghost = input(false);

  protected readonly theme = inject(ThemeService);
  protected readonly label = computed(() =>
    this.theme.theme() === 'dark' ? 'Switch to light mode' : 'Switch to dark mode',
  );
}