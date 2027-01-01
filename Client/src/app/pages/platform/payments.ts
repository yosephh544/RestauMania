import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ApiService } from '../../core/api.service';
import { CHEKI_PAYMENT_METHODS } from '../../core/models';
import type { BankReachabilityItem, BankReachabilityResponse } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { Icon } from '../../shared/icon';

interface PaymentProvider {
  code: string;
  name: string;
  kind: string;
  probeUrl?: string | null;
  isIntegrated: boolean;
  isAvailable: boolean;
  sortOrder: number;
  updatedAt: string;
}

/** Providers with a file in public/provider-logos, named after the lower-case code. */
const PROVIDERS_WITH_LOGO = new Set([
  'CBE', 'BOA', 'DASHEN', 'AWASH', 'ZEMEN', 'CBE_BIRR', 'SIINQEE', 'EBIRR', 'WEGAGEN',
  'KAAFI', 'ABAY', 'AMHARA', 'BUNNA', 'ZAMZAM', 'HIJRA', 'TELEBIRR', 'ARIFPAY',
]);

interface ProviderGroup {
  key: 'receipt-verification' | 'payment-integrations';
  title: string;
  description: string;
  providers: PaymentProvider[];
  availableCount: number;
}

interface Banner {
  tone: 'ok' | 'bad' | 'idle';
  title: string;
  detail: string;
}

const KIND_LABEL: Record<string, string> = {
  WALLET: 'Mobile wallet',
  BANK: 'Bank transfer',
  GATEWAY: 'Payment gateway',
};

@Component({
  selector: 'app-platform-payments',
  imports: [Icon],
  template: `
    <div class="page">
      <div class="page-head">
        <div>
          <div class="eyebrow">Platform administration</div>
          <h1 class="page-title">Payments</h1>
          <p class="page-sub">Choose which payment methods restaurants can use and check their service connections.</p>
        </div>
        <div class="head-actions">
          <button class="btn btn-primary" type="button" [disabled]="checking()" (click)="runCheck()">
            <app-icon name="retract" /> {{ checking() ? 'Checking…' : 'Check connections' }}
          </button>
        </div>
      </div>

      <div class="card banner" [class.ok]="banner().tone === 'ok'" [class.bad]="banner().tone === 'bad'">
        @if (banner().tone === 'ok') {
          <app-icon name="check-circle" />
        } @else if (banner().tone === 'bad') {
          <app-icon name="alert-circle" />
        } @else {
          <app-icon name="clock" />
        }
        <div class="banner-copy">
          <strong>{{ banner().title }}</strong>
          <span class="hint">{{ banner().detail }}</span>
        </div>
        @if (health()) {
          <span class="hint banner-when">{{ checkedLabel() }}</span>
        }
      </div>

      <div class="list-head">
        <h2 class="section-title">Payment providers</h2>
        @if (!loading()) {
          <span class="hint">{{ offeredCount() }} of {{ providers().length }} available to restaurants</span>
        }
      </div>

      @if (loading()) {
        <div class="card">
          <div class="card-pad">
            <div class="empty">
              <app-icon name="clock" />
              <strong>Loading integrations…</strong>
            </div>
          </div>
        </div>
      } @else if (!providers().length) {
        <div class="card">
          <div class="card-pad">
            <div class="empty">
              <app-icon name="card" />
              <strong>No integrations yet</strong>
              <p>Payment integrations are set up with the platform.</p>
            </div>
          </div>
        </div>
      } @else {
        <div class="provider-groups">
          @for (group of providerGroups(); track group.key) {
            @if (group.providers.length) {
              <section class="provider-group">
                <div class="group-head">
                  <div>
                    <h3 class="group-title">{{ group.title }}</h3>
                    <p class="hint group-description">{{ group.description }}</p>
                  </div>
                  <span class="hint group-count">{{ group.availableCount }} of {{ group.providers.length }} available</span>
                </div>
                <div class="provider-list">
                  @for (provider of group.providers; track provider.code) {
                    <div class="card provider" [class.hidden-provider]="!provider.isAvailable">
                      <div class="provider-row">
                        @if (logoFor(provider.code); as logo) {
                          <span class="provider-mark has-logo">
                            <img [src]="logo" alt="" width="32" height="32" (error)="logoFailed(provider.code)" />
                          </span>
                        } @else {
                          <span class="provider-mark">{{ provider.code.slice(0, 2) }}</span>
                        }
                        <div class="provider-id">
                          <strong>{{ provider.name }}</strong>
                          <span class="hint">{{ kindLabel(provider.kind) }}</span>
                        </div>
                        <div class="provider-switch">
                          @if (provider.isIntegrated) {
                            <span class="integration-status">Integrated</span>
                            <span class="switch-label">{{ provider.isAvailable ? 'Available' : 'Hidden' }}</span>
                            <button
                              class="switch"
                              type="button"
                              role="switch"
                              [class.on]="provider.isAvailable"
                              [attr.aria-checked]="provider.isAvailable"
                              [attr.aria-label]="provider.name + ': available to restaurants'"
                              [attr.aria-busy]="toggling() === provider.code"
                              [disabled]="toggling() === provider.code"
                              (click)="toggle(provider)"
                            ><span></span></button>
                          } @else {
                            <span class="integration-status planned">Planned</span>
                          }
                        </div>
                      </div>

                      <div class="provider-foot">
                        @if (!provider.isIntegrated) {
                          <span class="conn idle">
                            <app-icon name="clock" />
                            Not yet integrated; unavailable to restaurants
                          </span>
                        } @else if (probeFor(provider.code); as probe) {
                          <span class="conn" [class.ok]="probe.reachable" [class.bad]="!probe.reachable">
                            <app-icon [name]="probe.reachable ? 'check-circle' : 'alert-circle'" />
                            {{ probeLabel(probe) }}
                          </span>
                          <details class="details">
                            <summary>Details</summary>
                            <dl class="detail-grid">
                              <div>
                                <dt>Latency</dt>
                                <dd [class.slow]="probe.elapsedMs > 900">{{ probe.elapsedMs }} ms</dd>
                              </div>
                              <div>
                                <dt>HTTP status</dt>
                                <dd>{{ probe.httpStatus ?? '—' }}</dd>
                              </div>
                              <div>
                                <dt>TLS</dt>
                                <dd>{{ probe.tlsProtocol ?? '—' }}</dd>
                              </div>
                              <div>
                                <dt>Certificate</dt>
                                <dd [class.slow]="probe.certificateValid === false">
                                  {{ probe.certificateValid === false ? 'Invalid' : probe.certificateValid ? 'Valid' : '—' }}
                                </dd>
                              </div>
                            </dl>
                            @if (probe.certificateExpires) {
                              <p class="detail-line">Certificate expires {{ probe.certificateExpires }}</p>
                            }
                            @if (probe.server) {
                              <p class="detail-line">Server {{ probe.server }}</p>
                            }
                            @if (probe.error) {
                              <p class="detail-error">{{ probe.error }}</p>
                            }
                          </details>
                        } @else if (provider.probeUrl) {
                          <span class="conn idle">
                            <app-icon name="clock" />
                            Not checked yet
                          </span>
                        } @else {
                          <span class="conn idle">
                            <app-icon name="clock" />
                            No automatic check for this service
                          </span>
                        }
                      </div>
                    </div>
                  }
                </div>
              </section>
            }
          }
        </div>

        <p class="hint foot-note">
          Turning an integration off hides it from every restaurant. Payments already recorded are kept.
        </p>
      }
    </div>
  `,
  styles: [
    `
      .banner {
        display: flex;
        align-items: center;
        gap: 12px;
        padding: 14px 18px;
        margin-bottom: 22px;
      }
      .banner > app-icon {
        font-size: 22px;
        color: var(--muted-2);
        flex: none;
      }
      .banner.ok {
        border-color: var(--green-line);
        background: var(--green-soft);
      }
      .banner.ok > app-icon {
        color: var(--green);
      }
      .banner.bad {
        border-color: var(--red-line);
        background: var(--red-soft);
      }
      .banner.bad > app-icon {
        color: var(--red);
      }
      .banner-copy {
        flex: 1;
        min-width: 0;
      }
      .banner-copy strong {
        display: block;
        font-size: 14px;
      }
      .banner-copy .hint {
        display: block;
        margin-top: 2px;
      }
      .banner-when {
        flex: none;
      }
      .list-head {
        display: flex;
        align-items: baseline;
        justify-content: space-between;
        gap: 12px;
        flex-wrap: wrap;
        margin-bottom: 12px;
      }
      .provider-groups {
        display: grid;
        gap: 24px;
      }
      .group-head {
        display: flex;
        align-items: flex-start;
        justify-content: space-between;
        gap: 12px;
        margin-bottom: 12px;
      }
      .group-title {
        margin: 0;
        font-size: 15px;
        font-weight: 700;
      }
      .group-description {
        margin: 3px 0 0;
      }
      .group-count {
        flex: none;
        white-space: nowrap;
      }
      .section-title {
        font-size: 15px;
        font-weight: 700;
      }
      .provider-list {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(min(340px, 100%), 1fr));
        gap: 12px;
      }
      .provider {
        padding: 16px 18px;
      }
      .provider.hidden-provider {
        background: var(--bg);
      }
      .provider-row {
        display: flex;
        align-items: center;
        gap: 12px;
      }
      .provider-id {
        flex: 1;
        min-width: 0;
      }
      .provider-id strong {
        display: block;
        font-size: 15px;
      }
      .provider-id .hint {
        display: block;
      }
      .provider-mark {
        width: 40px;
        height: 40px;
        border-radius: 11px;
        display: grid;
        place-items: center;
        font-size: 12px;
        font-weight: 800;
        letter-spacing: 0.03em;
        background: var(--brand-soft);
        color: var(--brand-dark);
        border: 1px solid var(--brand-line);
        flex: none;
      }
      /* Logos are drawn for a white background, so the tile stays white in dark mode too. */
      .provider-mark.has-logo,
      .hidden-provider .provider-mark.has-logo {
        width: 44px;
        height: 44px;
        overflow: hidden;
        background: #fff;
        border-color: var(--line);
      }
      .provider-mark img {
        width: 34px;
        height: 34px;
        object-fit: contain;
      }
      .hidden-provider .provider-mark img {
        opacity: 0.55;
      }
      .hidden-provider .provider-mark {
        background: var(--bg);
        color: var(--muted);
        border-color: var(--line);
      }
      .provider-switch {
        display: flex;
        align-items: center;
        gap: 10px;
        flex: none;
      }
      .integration-status {
        padding: 4px 8px;
        border: 1px solid var(--green-line);
        border-radius: 999px;
        background: var(--green-soft);
        color: var(--green);
        font-size: 11px;
        font-weight: 700;
      }
      .integration-status.planned {
        border-color: var(--line);
        background: var(--bg);
        color: var(--muted);
      }
      .switch-label {
        font-size: 12px;
        font-weight: 600;
        color: var(--muted);
      }
      .switch {
        position: relative;
      }
      .switch::after {
        content: '';
        position: absolute;
        inset: -12px -8px;
      }
      .switch:focus-visible,
      .details summary:focus-visible {
        outline: 2px solid var(--brand);
        outline-offset: 2px;
      }
      .switch[disabled] {
        cursor: not-allowed;
      }
      .provider-foot {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 10px;
        flex-wrap: wrap;
        margin-top: 12px;
        padding-top: 12px;
        border-top: 1px solid var(--line);
      }
      .conn {
        display: inline-flex;
        align-items: center;
        gap: 7px;
        font-size: 12.5px;
        font-weight: 600;
        color: var(--muted);
      }
      .conn.ok {
        color: var(--green);
      }
      .conn.bad {
        color: var(--red);
      }
      .conn.idle {
        font-weight: 500;
      }
      .conn app-icon {
        flex: none;
      }
      .details {
        font-size: 12px;
      }
      .details summary {
        cursor: pointer;
        color: var(--muted);
        font-weight: 600;
        padding: 6px 2px;
        list-style-position: inside;
      }
      .details summary:hover {
        color: var(--brand);
      }
      .details[open] summary {
        margin-bottom: 8px;
      }
      .detail-grid {
        display: grid;
        grid-template-columns: repeat(4, minmax(0, 1fr));
        gap: 10px;
        margin: 0;
        padding: 12px;
        border: 1px solid var(--line);
        border-radius: var(--radius-sm);
        background: var(--bg);
      }
      .detail-grid dt {
        font-size: 10px;
        font-weight: 700;
        letter-spacing: 0.05em;
        text-transform: uppercase;
        color: var(--muted);
      }
      .detail-grid dd {
        margin: 2px 0 0;
        font-weight: 600;
        font-variant-numeric: tabular-nums;
        overflow-wrap: anywhere;
      }
      .detail-grid dd.slow {
        color: var(--amber);
      }
      .detail-line {
        margin: 8px 2px 0;
        color: var(--muted);
        overflow-wrap: anywhere;
      }
      .detail-error {
        margin: 8px 2px 0;
        color: var(--red);
        overflow-wrap: anywhere;
      }
      .foot-note {
        margin: 16px 2px 0;
      }
      @media (max-width: 720px) {
        .banner {
          align-items: flex-start;
          flex-wrap: wrap;
        }
        .banner-when {
          width: 100%;
        }
        .group-head {
          flex-wrap: wrap;
        }
        .detail-grid {
          grid-template-columns: repeat(2, minmax(0, 1fr));
        }
        .provider-switch {
          gap: 8px;
        }
        .switch-label {
          display: none;
        }
      }
    `,
  ],
})
export class PlatformPaymentsPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  protected readonly providers = signal<PaymentProvider[]>([]);
  protected readonly providerGroups = computed<ProviderGroup[]>(() => {
    const receiptProviders = this.providers().filter((provider) => provider.kind !== 'GATEWAY');
    const gatewayProviders = this.providers().filter((provider) => provider.kind === 'GATEWAY');
    return [
      {
        key: 'receipt-verification',
        title: 'Receipt verification',
        description: 'Banks and wallets verified from a receipt before recording payment.',
        providers: receiptProviders,
        availableCount: receiptProviders.filter((provider) => provider.isAvailable).length,
      },
      {
        key: 'payment-integrations',
        title: 'Payment integrations',
        description: 'Payment gateways that handle checkout and provider status updates.',
        providers: gatewayProviders,
        availableCount: gatewayProviders.filter((provider) => provider.isAvailable).length,
      },
    ];
  });
  protected readonly health = signal<BankReachabilityResponse | null>(null);
  protected readonly loading = signal(false);
  protected readonly checking = signal(false);
  private readonly failedLogos = signal<ReadonlySet<string>>(new Set());
  protected readonly toggling = signal<string | null>(null);

  protected readonly offeredCount = computed(() => this.providers().filter((provider) => provider.isAvailable).length);

  protected readonly banner = computed<Banner>(() => {
    const result = this.health();
    if (!result || !result.banks.length) {
      return {
        tone: 'idle',
        title: 'Connections not checked yet',
        detail: 'Run a check to test the configured payment connection endpoints.',
      };
    }

    const total = result.banks.length;
    const down = result.banks.filter((bank) => !bank.reachable).length;
    if (down === 0) {
      return {
        tone: 'ok',
        title: `All ${total} payment connections are reachable`,
        detail: 'This checks network reachability only; it does not test a payment or restaurant account.',
      };
    }

    return {
      tone: 'bad',
      title: `${down} of ${total} payment connections unreachable`,
      detail: 'Cheki-backed banks and wallets share one connection check. Open Details to see what failed.',
    };
  });

  protected readonly checkedLabel = computed(() => {
    const result = this.health();
    if (!result) return '';
    const checked = new Date(result.checkedAt);
    const at = Number.isNaN(checked.getTime()) ? result.checkedAt : checked.toLocaleTimeString();
    return `Checked at ${at}`;
  });

  async ngOnInit(): Promise<void> {
    await this.loadProviders();
  }

  /** The provider's logo, or null to show its initials instead. */
  protected logoFor(code: string): string | null {
    return PROVIDERS_WITH_LOGO.has(code) && !this.failedLogos().has(code)
      ? `provider-logos/${code.toLowerCase()}.svg`
      : null;
  }

  protected logoFailed(code: string): void {
    this.failedLogos.update((codes) => new Set(codes).add(code));
  }

  protected kindLabel(kind: string): string {
    return KIND_LABEL[kind] ?? kind;
  }

  protected probeFor(code: string): BankReachabilityItem | null {
    const probeCode = CHEKI_PAYMENT_METHODS.some((provider) => provider.code === code) ? 'CHEKI' : code;
    return this.health()?.banks.find((bank) => bank.bank === probeCode) ?? null;
  }

  protected probeLabel(probe: BankReachabilityItem): string {
    if (probe.bank === 'CHEKI') {
      return probe.reachable
        ? `Cheki shared verifier reachable — ${probe.elapsedMs} ms`
        : 'Cheki shared verifier unreachable';
    }
    if (probe.bank === 'ARIFPAY') {
      return probe.reachable
        ? `ArifPay checkout host reachable — ${probe.elapsedMs} ms`
        : 'ArifPay checkout host unreachable';
    }
    return probe.reachable
      ? `Online — answered in ${probe.elapsedMs} ms`
      : 'Offline — could not reach this service';
  }

  protected async runCheck(): Promise<void> {
    this.checking.set(true);
    try {
      this.health.set(await this.api.get<BankReachabilityResponse>('/diagnostics/banks'));
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.checking.set(false);
    }
  }

  protected async toggle(provider: PaymentProvider): Promise<void> {
    const isAvailable = !provider.isAvailable;
    this.toggling.set(provider.code);
    try {
      const updated = await this.api.patch<PaymentProvider>(`/platform/payments/${provider.code}`, { isAvailable });
      this.providers.update((list) => list.map((item) => (item.code === updated.code ? updated : item)));
      this.toast.notify({
        message: isAvailable
          ? `${provider.name} is now available to restaurants.`
          : `${provider.name} is hidden from all restaurants.`,
        tone: 'success',
      });
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.toggling.set(null);
    }
  }

  private async loadProviders(): Promise<void> {
    this.loading.set(true);
    try {
      this.providers.set(await this.api.get<PaymentProvider[]>('/platform/payments'));
    } catch (error) {
      this.toast.notify({ message: this.api.message(error), tone: 'error' });
    } finally {
      this.loading.set(false);
    }
  }
}
