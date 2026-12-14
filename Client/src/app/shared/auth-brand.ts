import { Component, input } from '@angular/core';
import { PRODUCT_NAME, TranslatePipe } from '../core/i18n';
import { Icon } from './icon';

/**
 * Left-hand panel shared by the sign-in, forgot-password and reset-password
 * pages. It is deliberately tenant-neutral: every restaurant signs in on the
 * same page, and its own logo and name appear once the workspace loads.
 */
@Component({
  selector: 'app-auth-brand',
  imports: [Icon, TranslatePipe],
  host: { class: 'auth-brand' },
  template: `
    <div class="auth-product">
      <span class="brand-mark"><app-icon name="logo" /></span>
      <span class="brand-text">
        <strong>{{ productName | t }}</strong>
        <span>{{ 'For every kitchen, bar and counter' | t }}</span>
      </span>
    </div>

    <div class="auth-stage">
      <div class="auth-hero">
        <h1>{{ headline() | t }}<br /><em>{{ accent() | t }}</em></h1>
        <p>{{ text() | t }}</p>
      </div>

      <div class="auth-tickets" aria-hidden="true">
        <div class="auth-ticket t1">
          <div class="tk-head"><span>{{ 'Table' | t }} 4</span><span class="tk-pill cooking">{{ 'Preparing' | t }}</span></div>
          <div class="tk-line"><span>2 ×</span> {{ 'Special tibs' | t }}</div>
          <div class="tk-line"><span>1 ×</span> {{ 'Fresh juice' | t }}</div>
        </div>
        <div class="auth-ticket t2">
          <div class="tk-head"><span>{{ 'Bill' | t }} #1042</span><span class="tk-pill paid"><app-icon name="check" /> {{ 'Paid' | t }}</span></div>
          <div class="tk-total"><span>{{ 'Total' | t }}</span><strong>1,280 ETB</strong></div>
        </div>
        <div class="auth-ticket t3">
          <div class="tk-head"><span>{{ 'Bar' | t }}</span><span class="tk-pill ready">{{ 'Ready' | t }}</span></div>
          <div class="tk-line"><span>3 ×</span> {{ 'Macchiato' | t }}</div>
        </div>
      </div>
    </div>

    <div class="auth-bottom">
      <div class="auth-roles">
        @for (role of roles; track role) {
          <span>{{ role | t }}</span>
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

  protected readonly productName = PRODUCT_NAME;
  protected readonly year = new Date().getFullYear();
  protected readonly roles = ['Owner', 'Manager', 'Waiter', 'Kitchen', 'Bar', 'Cashier'];
}
