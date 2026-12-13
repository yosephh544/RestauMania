import { inject, Injectable, NgZone } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from './auth.service';
import { translate } from './i18n';
import { Role } from './models';
import { SessionService } from './session.service';
import { ToastService } from './toast.service';

/** Signs the user out after this long without a click, key press, touch or scroll. */
export const IDLE_TIMEOUT_MINUTES = 30;
/** How long before the sign-out the warning appears. */
const WARNING_SECONDS = 60;
/**
 * Kitchen and bar screens are wall displays that are watched, not touched, for long
 * stretches; signing them out would hide incoming tickets. Their sessions still end at the
 * API's maximum session length (Jwt:MaxSessionHours).
 */
const EXEMPT_ROLES: ReadonlySet<Role> = new Set([Role.Kitchen, Role.Bartender]);
const TOAST_KEY = 'idle-timeout';
const ACTIVITY_EVENTS = ['pointerdown', 'pointermove', 'keydown', 'wheel', 'touchstart', 'scroll'] as const;

/**
 * Idle sign-out for shared tills and tablets: a screen left open does not stay signed in.
 * Time is measured from the wall clock, so a device that slept still signs out on wake.
 */
@Injectable({ providedIn: 'root' })
export class IdleTimeoutService {
  private readonly session = inject(SessionService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly toasts = inject(ToastService);
  private readonly zone = inject(NgZone);

  private lastActivity = Date.now();
  private warned = false;
  private signingOut = false;
  private started = false;

  start(): void {
    if (this.started || typeof window === 'undefined') return;
    this.started = true;

    // Activity events fire constantly; keep them out of change detection.
    this.zone.runOutsideAngular(() => {
      for (const name of ACTIVITY_EVENTS) {
        window.addEventListener(name, this.onActivity, { passive: true, capture: true });
      }
      document.addEventListener('visibilitychange', this.check);
      window.setInterval(this.check, 10_000);
    });
  }

  private readonly onActivity = (): void => {
    this.lastActivity = Date.now();
    if (this.warned) {
      this.warned = false;
      this.zone.run(() => this.toasts.dismissKey(TOAST_KEY));
    }
  };

  private readonly check = (): void => {
    if (this.signingOut) return;

    const role = this.session.user()?.role;
    if (!this.session.accessToken() || (role !== undefined && EXEMPT_ROLES.has(role))) {
      // Not signed in (or exempt): the idle clock starts when a timed session does.
      this.lastActivity = Date.now();
      return;
    }

    const idleMs = Date.now() - this.lastActivity;
    const limitMs = IDLE_TIMEOUT_MINUTES * 60_000;

    if (idleMs >= limitMs) {
      this.zone.run(() => void this.signOut());
    } else if (idleMs >= limitMs - WARNING_SECONDS * 1000 && !this.warned) {
      this.warned = true;
      this.zone.run(() =>
        this.toasts.notify({
          key: TOAST_KEY,
          tone: 'warning',
          title: translate('Still there?'),
          message: translate('You will be signed out in a minute. Tap anywhere to stay signed in.'),
          duration: 0,
        }),
      );
    }
  };

  private async signOut(): Promise<void> {
    this.signingOut = true;
    this.warned = false;
    try {
      this.toasts.dismissKey(TOAST_KEY);
      await this.auth.logout();
      await this.router.navigate(['/login']);
      this.toasts.notify({
        key: TOAST_KEY,
        tone: 'info',
        message: translate('You were signed out after {minutes} minutes without activity.', {
          minutes: IDLE_TIMEOUT_MINUTES,
        }),
        duration: 0,
      });
    } finally {
      this.lastActivity = Date.now();
      this.signingOut = false;
    }
  }
}
