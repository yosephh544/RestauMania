import { Component, ElementRef, inject, input } from '@angular/core';
import { PRODUCT_NAME, TranslatePipe } from '../core/i18n';
import { Icon, IconName } from './icon';
import { Wordmark } from './wordmark';

/**
 * Left-hand panel shared by the sign-in, forgot-password and reset-password
 * pages. It is deliberately tenant-neutral: every restaurant signs in on the
 * same page, and its own logo and name appear once the workspace loads.
 *
 * Everything in the scene is decorative (aria-hidden). The pointer handlers
 * only feed two CSS variables used for a light parallax; CSS turns that off
 * for people who prefer reduced motion.
 */
@Component({
  selector: 'app-auth-brand',
  imports: [Icon, TranslatePipe, Wordmark],
  host: {
    class: 'auth-brand',
    '(pointermove)': 'onPointerMove($event)',
    '(pointerleave)': 'onPointerLeave()',
  },
  template: `
    <div class="auth-product">
      <span class="brand-mark"><app-icon name="logo" /></span>
      <span class="brand-text">
        <app-wordmark />
        <span>{{ 'For every kitchen, bar and counter' | t }}</span>
      </span>
    </div>

    <div class="auth-stage">
      <div class="auth-hero">
        <h1>
          <span class="auth-line">{{ headline() | t }}</span> <em class="auth-line">{{ accent() | t }}</em>
        </h1>
        <p>{{ text() | t }}</p>
      </div>

      <div class="auth-scene" aria-hidden="true">
        <span class="auth-orbit o1"><i></i></span>
        <span class="auth-orbit o2"><i></i></span>
        <span class="auth-glow"></span>

        <div class="auth-ticket t1">
          <div class="tk-head"><span>{{ 'Table' | t }} 4</span><span class="tk-pill cooking"><i class="tk-dot"></i>{{ 'Preparing' | t }}</span></div>
          <div class="tk-line"><span>2 ×</span> {{ 'Special tibs' | t }}</div>
          <div class="tk-line"><span>1 ×</span> {{ 'Fresh juice' | t }}</div>
          <div class="tk-progress"><i></i></div>
        </div>
        <div class="auth-ticket t2">
          <div class="tk-head"><span>{{ 'Bill' | t }} #1042</span><span class="tk-pill paid"><app-icon name="check" /> {{ 'Paid' | t }}</span></div>
          <div class="tk-total"><span>{{ 'Total' | t }}</span><strong>1,280 ETB</strong></div>
        </div>
        <div class="auth-ticket t3">
          <div class="tk-head"><span>{{ 'Bar' | t }}</span><span class="tk-pill ready"><i class="tk-dot"></i>{{ 'Ready' | t }}</span></div>
          <div class="tk-line"><span>3 ×</span> {{ 'Macchiato' | t }}</div>
        </div>
      </div>

      <div class="auth-flow" aria-hidden="true">
        <span class="flow-track"><i></i></span>
        @for (step of flow; track step.label; let i = $index) {
          <span class="flow-step" [style.--i]="i">
            <span class="flow-bubble"><app-icon [name]="step.icon" /></span>
            <span class="flow-label">{{ step.label | t }}</span>
          </span>
        }
      </div>
    </div>

    <div class="auth-bottom">
      <div class="auth-roles">
        @for (role of roles; track role.label; let i = $index) {
          <span [style.--i]="i"><app-icon [name]="role.icon" />{{ role.label | t }}</span>
        }
      </div>
      <div class="auth-foot">© {{ year }} · {{ productName | t }}</div>
    </div>
  `,
})
export class AuthBrand {
  readonly headline = input.required<string>();
  readonly accent = input.required<string>();
  readonly text = input.required<string>();

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  protected readonly productName = PRODUCT_NAME;
  protected readonly year = new Date().getFullYear();
  protected readonly flow: { label: string; icon: IconName }[] = [
    { label: 'Order', icon: 'receipt' },
    { label: 'Kitchen', icon: 'utensils' },
    { label: 'Ready', icon: 'bell' },
    { label: 'Paid', icon: 'check-circle' },
  ];
  protected readonly roles: { label: string; icon: IconName }[] = [
    { label: 'Owner', icon: 'shield' },
    { label: 'Manager', icon: 'chart' },
    { label: 'Waiter', icon: 'table' },
    { label: 'Kitchen', icon: 'utensils' },
    { label: 'Bar', icon: 'glass' },
    { label: 'Cashier', icon: 'cash' },
  ];

  protected onPointerMove(event: PointerEvent): void {
    if (event.pointerType !== 'mouse') return;
    const el = this.host.nativeElement;
    const rect = el.getBoundingClientRect();
    const x = ((event.clientX - rect.left) / rect.width) * 2 - 1;
    const y = ((event.clientY - rect.top) / rect.height) * 2 - 1;
    el.style.setProperty('--mx', x.toFixed(3));
    el.style.setProperty('--my', y.toFixed(3));
  }

  protected onPointerLeave(): void {
    const el = this.host.nativeElement;
    el.style.setProperty('--mx', '0');
    el.style.setProperty('--my', '0');
  }
}
