/**
 * Document-level input guard. Capture-phase listeners run before Angular's
 * ngModel listeners, so sanitising the element value here keeps the model in
 * sync without an extra event dispatch. Format is chosen from `data-format`
 * first, then inferred from `type` / `inputmode`.
 */

type Format = 'phone' | 'digits' | 'int' | 'decimal' | 'username' | 'slug' | 'code' | 'url' | 'email';

const PHONE_LOCAL_DIGITS = 10;
const PHONE_INTL_DIGITS = 12;

export const PHONE_PATTERN = '\\+?[0-9]{9,12}';
export const USERNAME_PATTERN = '[a-z0-9._-]{3,30}';
export const SLUG_PATTERN = '[a-z0-9]+(-[a-z0-9]+)*';

export function isPhone(value: string | null | undefined): boolean {
  const v = (value ?? '').trim();
  if (!v) return false;
  if (!/^\+?\d+$/.test(v)) return false;
  const digits = v.replace(/\D/g, '').length;
  return digits >= 9 && digits <= PHONE_INTL_DIGITS;
}

export function isOptionalPhone(value: string | null | undefined): boolean {
  const v = (value ?? '').trim();
  return !v || isPhone(v);
}

export function isDigits(value: string | null | undefined, min: number, max: number): boolean {
  const v = (value ?? '').trim();
  return new RegExp(`^\\d{${min},${max}}$`).test(v);
}

function target(event: Event): HTMLInputElement | HTMLTextAreaElement | null {
  const el = event.target;
  if (el instanceof HTMLInputElement || el instanceof HTMLTextAreaElement) return el;
  return null;
}

function formatOf(el: HTMLInputElement | HTMLTextAreaElement): Format | null {
  if (el.disabled || el.readOnly) return null;
  const explicit = el.getAttribute('data-format');
  if (explicit === 'none') return null;
  if (explicit) return explicit as Format;
  if (el instanceof HTMLTextAreaElement) return null;
  const type = el.getAttribute('type');
  if (type === 'tel') return 'phone';
  if (type === 'number') {
    const step = el.getAttribute('step');
    return step && step.includes('.') ? 'decimal' : 'int';
  }
  if (['date', 'time', 'datetime-local', 'month', 'week', 'email', 'password', 'file', 'checkbox', 'radio'].includes(type ?? '')) {
    return null;
  }
  const mode = el.getAttribute('inputmode');
  if (mode === 'tel') return 'phone';
  if (mode === 'numeric') return 'digits';
  if (mode === 'decimal') return 'decimal';
  return null;
}

function localPhone(value: string): string {
  const raw = value.replace(/[^\d+]/g, '');
  const digits = raw.replace(/\D/g, '');
  if (raw.startsWith('+')) return '+' + digits.slice(0, PHONE_INTL_DIGITS);
  if (digits.startsWith('251') && digits.length > PHONE_LOCAL_DIGITS) {
    return '+' + digits.slice(0, PHONE_INTL_DIGITS);
  }
  return digits.slice(0, PHONE_LOCAL_DIGITS);
}

function stepDecimals(el: HTMLInputElement | HTMLTextAreaElement): number {
  const step = el.getAttribute('step');
  if (!step || !step.includes('.')) return 0;
  return Math.min(4, step.split('.')[1].length);
}

function maxLengthOf(el: HTMLInputElement | HTMLTextAreaElement, fallback: number): number {
  const raw = el.getAttribute('maxlength');
  const parsed = raw ? parseInt(raw, 10) : NaN;
  return Number.isFinite(parsed) && parsed > 0 ? parsed : fallback;
}

function sanitize(el: HTMLInputElement | HTMLTextAreaElement, format: Format): void {
  // Number inputs already reject non-numeric text and ignore maxlength; typing is
  // filtered by keydown and range-clamped on change/blur.
  if (el instanceof HTMLInputElement && el.type === 'number') return;
  const original = el.value;
  let next = original;
  switch (format) {
    case 'phone':
      next = localPhone(original);
      break;
    case 'digits':
      next = original.replace(/\D/g, '').slice(0, maxLengthOf(el, 13));
      break;
    case 'int':
      next = original.replace(/\D/g, '');
      break;
    case 'decimal': {
      const decimals = Math.max(1, stepDecimals(el));
      const cleaned = original.replace(/[^\d.]/g, '');
      const dot = cleaned.indexOf('.');
      const whole = (dot >= 0 ? cleaned.slice(0, dot) : cleaned).replace(/^0+(?=\d)/, '').slice(0, 9);
      if (dot < 0) {
        next = whole;
      } else {
        const fraction = cleaned.slice(dot + 1).replace(/\./g, '').slice(0, decimals);
        next = `${whole || '0'}.${fraction}`;
      }
      break;
    }
    case 'username':
      next = original.toLowerCase().replace(/[^a-z0-9._-]/g, '').slice(0, 30);
      break;
    case 'slug':
      next = original
        .toLowerCase()
        .replace(/[^a-z0-9\s-]/g, '')
        .trimStart()
        .replace(/[\s-]+/g, '-')
        .slice(0, 40);
      break;
    case 'code':
      next = original.toUpperCase().replace(/[^A-Z0-9-]/g, '').slice(0, 12);
      break;
    case 'email':
      next = original.replace(/\s+/g, '').slice(0, 120);
      break;
    case 'url':
      next = original.replace(/\s+/g, '').slice(0, 300);
      break;
  }
  // type=number discards unparseable text itself, so only rewrite when the value is stable.
  if (next !== original) el.value = next;
}

function clampNumber(el: HTMLInputElement): boolean {
  if (el.value === '') return false;
  const num = Number(el.value);
  if (!Number.isFinite(num)) {
    el.value = '';
    return true;
  }
  const decimals = stepDecimals(el);
  let out = num;
  const min = el.getAttribute('min');
  const max = el.getAttribute('max');
  if (min !== null && min !== '' && Number.isFinite(Number(min)) && out < Number(min)) out = Number(min);
  if (max !== null && max !== '' && Number.isFinite(Number(max)) && out > Number(max)) out = Number(max);
  const next = String(Number(out.toFixed(decimals)));
  if (next !== el.value) {
    el.value = next;
    return true;
  }
  return false;
}

const KEY_ALLOWED: Record<Format, RegExp> = {
  phone: /^[0-9+]$/,
  digits: /^[0-9]$/,
  int: /^[0-9]$/,
  decimal: /^[0-9.]$/,
  username: /^[a-zA-Z0-9._-]$/,
  slug: /^[a-zA-Z0-9 -]$/,
  code: /^[a-zA-Z0-9-]$/,
  url: /^\S$/,
  email: /^\S$/,
};

function onKeydown(event: KeyboardEvent): void {
  if (event.ctrlKey || event.metaKey || event.altKey) return;
  const el = target(event);
  if (!el) return;
  const format = formatOf(el);
  if (!format) return;
  if (event.key.length !== 1) return;
  const allowed = KEY_ALLOWED[format];
  if (!allowed.test(event.key)) {
    event.preventDefault();
    return;
  }
  const numeric = format === 'phone' || format === 'digits' || format === 'int' || format === 'decimal';
  if (numeric && !el.readOnly) {
    // type=number inputs ignore maxlength, so cap digit entry by hand.
    const digits = el.value.replace(/\D/g, '').length;
    if (format === 'phone') {
      const max = el.value.startsWith('+') ? PHONE_INTL_DIGITS : PHONE_LOCAL_DIGITS;
      if (event.key !== '+' && digits >= max) event.preventDefault();
    } else {
      const cap = maxLengthOf(el, format === 'digits' ? 13 : 12);
      if (event.key !== '.' && digits >= cap) event.preventDefault();
    }
  }
  if (format === 'decimal' && event.key === '.') {
    if (el.value.includes('.') || stepDecimals(el) === 0) event.preventDefault();
  }
  if (format === 'phone' && event.key === '+') {
    const atStart = el.selectionStart === 0 && el.selectionEnd === 0;
    if (!atStart || el.value.includes('+')) event.preventDefault();
  }
}

function onInput(event: Event): void {
  const el = target(event);
  if (!el) return;
  const format = formatOf(el);
  if (!format) return;
  sanitize(el, format);
}

function onCommit(event: Event): void {
  const el = target(event);
  if (!el || !(el instanceof HTMLInputElement)) return;
  if (el.type !== 'number') return;
  if (clampNumber(el)) el.dispatchEvent(new Event('input', { bubbles: true }));
}

let installed = false;

export function installInputGuard(): void {
  if (installed || typeof document === 'undefined') return;
  installed = true;
  document.addEventListener('keydown', onKeydown, true);
  document.addEventListener('input', onInput, true);
  document.addEventListener('change', onCommit, true);
  document.addEventListener('blur', onCommit, true);
}
