import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { ApiService } from '../../core/api.service';
import { I18nService, PRODUCT_NAME, TranslatePipe } from '../../core/i18n';
import { AuthBrand } from '../../shared/auth-brand';
import { Wordmark } from '../../shared/wordmark';
import { Icon } from '../../shared/icon';
import { ThemeToggleComponent } from '../../shared/theme-toggle';

@Component({
  selector: 'app-forgot-password',
  imports: [FormsModule, RouterLink, AuthBrand, Icon, TranslatePipe, Wordmark, ThemeToggleComponent],
  template: `
    <div class="auth">
      <div class="auth-controls">
        <app-theme-toggle [ghost]="true" />
        <button
          class="lang-btn auth-lang"
          type="button"
          (click)="i18n.toggle()"
          [attr.title]="(i18n.lang() === 'en' ? 'Switch to Amharic' : 'Switch to English') | t"
          [attr.aria-label]="(i18n.lang() === 'en' ? 'Switch to Amharic' : 'Switch to English') | t"
        >
          {{ i18n.lang() === 'en' ? 'አማርኛ' : ('English' | t) }}
        </button>
      </div>
      <app-auth-brand
        headline="Back to service"
        accent="in a minute."
        text="Ask your manager to approve a reset for your staff account. No email or phone number needed."
      />

      <section class="auth-panel">
        <div class="auth-card">
          <div class="brand-mini">
            <span class="brand-mark"><app-icon name="logo" /></span>
            <app-wordmark />
          </div>

          @if (!sent()) {
            <h2>{{ 'Forgot password?' | t }}</h2>
            <p>{{ 'Enter the username on your account and your manager will approve a reset.' | t }}</p>
            <form class="auth-form" (ngSubmit)="submit()">
              <div class="field">
                <label class="label" for="username">{{ 'Username' | t }}</label>
                <div class="input-wrap">
                  <app-icon name="user" />
                  <input
                    id="username"
                    class="input"
                    name="username"
                    [(ngModel)]="username"
                    autocomplete="username"
                    autocapitalize="none"
                    spellcheck="false" maxlength="30" required data-format="username" pattern="[a-z0-9._-]{3,30}" />
                </div>
              </div>
              @if (error()) {
                <div class="auth-error">{{ error() }}</div>
              }
              <button class="btn btn-primary btn-lg btn-block" type="submit" [disabled]="busy()">
                {{ busy() ? ('Sending…' | t) : ('Request password reset' | t) }}
              </button>
              <a class="link-btn" routerLink="/login"><app-icon name="arrow-left" /> {{ 'Back to sign in' | t }}</a>
            </form>
          } @else {
            <div class="auth-success">
              <div class="big-tick"><app-icon name="check" /></div>
              <h2>{{ 'Request received' | t }}</h2>
              <p class="muted small mt-2">
                {{ 'If an active account matches' | t }} <strong>{{ username }}</strong>{{ ', your manager will approve the reset and give you a one-time code.' | t }}
                {{ 'Open Reset password with that code to choose a new password.' | t }}
              </p>
              <a class="btn btn-secondary btn-block mt-4" [routerLink]="['/reset-password']" [queryParams]="{ username }">
                {{ 'I have a reset code' | t }}
              </a>
              <a class="link-btn mt-3" routerLink="/login"><app-icon name="arrow-left" /> {{ 'Back to sign in' | t }}</a>
            </div>
          }
        </div>
      </section>
    </div>
  `,
})
export class ForgotPasswordPage {
  protected readonly productName = PRODUCT_NAME;
  private readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);
  protected readonly i18n = inject(I18nService);
  protected username = '';
  protected readonly sent = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  protected async submit(): Promise<void> {
    if (this.busy()) return;
    if (this.username.trim().length < 3) {
      this.error.set(this.i18n.t('Enter your username.'));
      return;
    }
    this.error.set('');
    this.busy.set(true);
    try {
      await this.auth.requestPasswordReset(this.username);
      this.sent.set(true);
    } catch (error) {
      this.error.set(this.api.message(error));
    } finally {
      this.busy.set(false);
    }
  }
}
