import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { I18nService, TranslatePipe } from '../../core/i18n';
import { AuthBrand } from '../../shared/auth-brand';
import { Wordmark } from '../../shared/wordmark';
import { Icon } from '../../shared/icon';
import { ThemeToggleComponent } from '../../shared/theme-toggle';

@Component({
  selector: 'app-login',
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
        headline="Service "
        accent=" Starts here."
        text="Welcome back. Sign in to connect with your floor, your kitchen, and your team."
      />

      <section class="auth-panel">
        <div class="auth-card">
          <div class="brand-mini">
            <span class="brand-mark"><app-icon name="logo" /></span>
            <span class="brand-mini-copy">
              <app-wordmark />
              <span class="brand-mini-tagline">{{ 'For every kitchen, bar and counter' | t }}</span>
            </span>
          </div>
          <span class="auth-eyebrow">{{ greeting() | t }} <span class="auth-wave" aria-hidden="true">👋</span></span>
          <h2>{{ 'Welcome back' | t }}</h2>
          <p>{{ 'Sign in with the username for your staff account.' | t }}</p>

          <div class="auth-seg" role="tablist" [attr.data-mode]="mode()">
            <span class="auth-seg-thumb" aria-hidden="true"></span>
            <button type="button" role="tab" [attr.aria-selected]="mode() === 'PASSWORD'" [class.active]="mode() === 'PASSWORD'" (click)="setMode('PASSWORD')">
              <app-icon name="lock" /> {{ 'Password' | t }}
            </button>
            <button type="button" role="tab" [attr.aria-selected]="mode() === 'PIN'" [class.active]="mode() === 'PIN'" (click)="setMode('PIN')">
              <app-icon name="phone" /> {{ 'Device PIN' | t }}
            </button>
          </div>

          @if (error()) {
            <div class="auth-error" role="alert"><app-icon name="alert-circle" /> <span>{{ error() }}</span></div>
          }

          <form class="auth-form" (ngSubmit)="submit()">
            <div class="field">
              <label class="label" for="identifier">{{ 'Username' | t }}</label>
              <div class="input-wrap">
                <app-icon name="user" />
                <input
                  id="identifier"
                  class="input"
                  name="identifier"
                  [(ngModel)]="identifier"
                  autocomplete="username"
                  autocapitalize="none"
                  spellcheck="false"
                  autofocus maxlength="60" required />
              </div>
            </div>

            @if (mode() === 'PASSWORD') {
              <div class="field auth-swap">
                <label class="label" for="password">{{ 'Password' | t }}</label>
                <div class="input-wrap">
                  <app-icon name="lock" />
                  <input
                    id="password"
                    class="input"
                    name="password"
                    [type]="showPassword() ? 'text' : 'password'"
                    [(ngModel)]="password"
                    autocomplete="current-password"
                    (keydown)="checkCaps($event)"
                    (keyup)="checkCaps($event)"
                    (blur)="capsLock.set(false)" maxlength="128" required />
                  <button
                    class="pw-toggle"
                    type="button"
                    (click)="showPassword.set(!showPassword())"
                    [attr.aria-label]="(showPassword() ? 'Hide password' : 'Show password') | t"
                  >
                    <app-icon [name]="showPassword() ? 'eye-off' : 'eye'" />
                  </button>
                </div>
                @if (capsLock()) {
                  <span class="auth-caps"><app-icon name="alert" /> {{ 'Caps Lock is on' | t }}</span>
                }
              </div>
            } @else {
              <div class="field auth-swap">
                <label class="label" for="pin">{{ 'Device PIN' | t }}</label>
                <div class="input-wrap">
                  <app-icon name="lock" />
                  <input
                    id="pin"
                    class="input"
                    name="pin"
                    [type]="showPin() ? 'text' : 'password'"
                    [(ngModel)]="pin"
                    maxlength="6"
                    inputmode="numeric"
                    autocomplete="off" minlength="4" required data-format="digits" pattern="[0-9]{4,6}" />
                  <button
                    class="pw-toggle"
                    type="button"
                    (click)="showPin.set(!showPin())"
                    [attr.aria-label]="(showPin() ? 'Hide PIN' : 'Show PIN') | t"
                  >
                    <app-icon [name]="showPin() ? 'eye-off' : 'eye'" />
                  </button>
                </div>
                <div class="pin-dots" aria-hidden="true">
                  @for (slot of pinSlots; track slot) {
                    <i [class.on]="slot < pin.length"></i>
                  }
                </div>
              </div>
            }

            <div class="auth-hint">
              <app-icon name="alert-circle" />
              @if (mode() === 'PIN') {
                <span>{{ 'Use your password if you have not set a PIN.' | t }}</span>
              } @else {
                <span>{{ 'Waiter, kitchen and bar staff can switch to Device PIN.' | t }}</span>
              }
            </div>

            <button class="btn btn-primary btn-lg btn-block auth-submit" type="submit" [disabled]="busy()" [class.busy]="busy()">
              @if (busy()) {
                <span class="btn-spinner" aria-hidden="true"></span> {{ 'Signing in…' | t }}
              } @else {
                {{ 'Sign in' | t }} <app-icon name="chevron-right" />
              }
            </button>
          </form>

          <div class="auth-forgot">
            <a class="link-btn" routerLink="/forgot-password">{{ 'Forgot password?' | t }}</a>
          </div>

          <p class="auth-note"><app-icon name="shield" /> <span>{{ 'Accounts are managed by the owner under Users & Roles. Deactivated staff cannot sign in.' | t }}</span></p>
        </div>
      </section>
    </div>
  `,
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly i18n = inject(I18nService);

  protected identifier = '';
  protected password = '';
  protected pin = '';
  protected readonly mode = signal<'PASSWORD' | 'PIN'>('PASSWORD');
  protected readonly showPassword = signal(false);
  protected readonly showPin = signal(false);
  protected readonly error = signal('');
  protected readonly busy = signal(false);
  protected readonly capsLock = signal(false);
  protected readonly pinSlots = [0, 1, 2, 3, 4, 5];

  /** Time-of-day greeting above the heading, in the device's local time. */
  protected readonly greeting = signal(LoginPage.greetingFor(new Date().getHours()));

  private static greetingFor(hour: number): string {
    if (hour < 12) return 'Good morning';
    if (hour < 17) return 'Good afternoon';
    return 'Good evening';
  }

  protected checkCaps(event: KeyboardEvent): void {
    if (typeof event.getModifierState === 'function') {
      this.capsLock.set(event.getModifierState('CapsLock'));
    }
  }

  protected setMode(mode: 'PASSWORD' | 'PIN'): void {
    this.mode.set(mode);
    this.error.set('');
    this.capsLock.set(false);
  }

  protected async submit(): Promise<void> {
    this.error.set('');
    if (this.busy()) return;
    if (!this.identifier.trim()) {
      this.error.set(this.i18n.t('Enter your username.'));
      return;
    }
    if (this.mode() === 'PIN' && !this.pin.trim()) {
      this.error.set(this.i18n.t('Enter your device PIN.'));
      return;
    }
    if (this.mode() === 'PASSWORD' && !this.password) {
      this.error.set(this.i18n.t('Enter your password.'));
      return;
    }

    this.busy.set(true);
    try {
      const failure =
        this.mode() === 'PIN'
          ? await this.auth.loginPin(this.identifier, this.pin)
          : await this.auth.login(this.identifier, this.password);
      if (failure) {
        this.error.set(failure);
        return;
      }
      const redirect = this.route.snapshot.queryParamMap.get('redirect');
      await this.router.navigateByUrl(
        redirect && redirect.startsWith('/') ? redirect : this.auth.home(),
        { replaceUrl: true },
      );
    } finally {
      this.busy.set(false);
    }
  }
}
