import { setTitleBrand } from './i18n';

/** Neutral product favicon used on the shared sign-in pages and before a tenant loads. */
export const DEFAULT_FAVICON = 'favicon.svg';

/**
 * Applies the signed-in restaurant's identity to the browser chrome: the tab
 * title suffix and the favicon. Pass nulls to fall back to the neutral product
 * branding (sign-in pages, platform console, after sign-out).
 */
export function applyTenantBranding(name: string | null, logoUrl: string | null): void {
  setTitleBrand(name);
  setFavicon(logoUrl ?? DEFAULT_FAVICON);
}

export function resetTenantBranding(): void {
  applyTenantBranding(null, null);
}

function setFavicon(href: string): void {
  if (typeof document === 'undefined') return;
  let link = document.querySelector<HTMLLinkElement>('link[rel~="icon"]');
  if (!link) {
    link = document.createElement('link');
    link.rel = 'icon';
    document.head.appendChild(link);
  }
  if (link.getAttribute('href') === href) return;
  link.type = href.endsWith('.svg') ? 'image/svg+xml' : '';
  link.href = href;
}
