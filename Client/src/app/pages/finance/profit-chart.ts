import { Component, computed, ElementRef, inject, input, OnDestroy, signal } from '@angular/core';
import { FinancePoint } from '../../core/finance';
import { locale, TranslatePipe } from '../../core/i18n';
import { dateFromKey, money } from '../../core/models';

const HEIGHT = 240;
const PAD = { top: 12, right: 4, bottom: 26, left: 48 };

/** Income beside expenses for each day or month, with the profit in the tooltip. */
@Component({
  selector: 'app-profit-chart',
  imports: [TranslatePipe],
  template: `
    <div class="legend">
      <span><i class="key income"></i>{{ 'Income' | t }}</span>
      <span><i class="key expense"></i>{{ 'Expenses' | t }}</span>
    </div>
    <div class="plot" (pointerleave)="active.set(null)">
      <svg [attr.width]="width()" [attr.height]="height" role="group" [attr.aria-label]="'Income and expenses' | t">
        @for (tick of scale().ticks; track tick) {
          <line class="grid-line" [class.zero]="tick === 0" [attr.x1]="pad.left" [attr.x2]="width() - pad.right" [attr.y1]="y(tick)" [attr.y2]="y(tick)" />
          <text class="axis" [attr.x]="pad.left - 8" [attr.y]="y(tick) + 4" text-anchor="end">{{ short(tick) }}</text>
        }
        @for (bar of bars(); track bar.point.date; let i = $index) {
          <g
            class="slot"
            tabindex="0"
            role="img"
            [class.on]="active() === i"
            [attr.aria-label]="describe(bar.point)"
            (pointerenter)="active.set(i)"
            (pointerdown)="active.set(i)"
            (focus)="active.set(i)"
            (blur)="active.set(null)"
          >
            <rect class="hit" [attr.x]="bar.left" [attr.y]="pad.top" [attr.width]="slot()" [attr.height]="height - pad.top - pad.bottom" />
            <path class="income" [attr.d]="bar.income" />
            <path class="expense" [attr.d]="bar.expense" />
          </g>
          @if (i % labelEvery() === 0) {
            <text class="axis" [attr.x]="bar.left + slot() / 2" [attr.y]="height - 8" text-anchor="middle">{{ tickLabel(bar.point.date) }}</text>
          }
        }
      </svg>
      @if (tip(); as t) {
        <div class="tip" [style.left.px]="t.left">
          <div class="tiny muted">{{ fullLabel(t.point.date) }}</div>
          <div class="tip-row"><i class="line income"></i><strong>{{ money(t.point.income) }}</strong><span>{{ 'Income' | t }}</span></div>
          <div class="tip-row"><i class="line expense"></i><strong>{{ money(t.point.expenses) }}</strong><span>{{ 'Expenses' | t }}</span></div>
          <div class="tip-row total"><i class="line"></i><strong>{{ money(t.point.profit) }}</strong><span>{{ (t.point.profit < 0 ? 'Loss' : 'Profit') | t }}</span></div>
        </div>
      }
    </div>
  `,
  styles: [
    `
      /* Checked for colour-blind separation and contrast on both card colours. */
      :host { display: block; --c-income: #3f8fe0; --c-expense: #e06a33; }
      :host-context([data-theme='light']) { --c-income: #2a78d6; --c-expense: #c9601c; }
      .legend { display: flex; gap: 16px; font-size: 12px; color: var(--ink-2); margin-bottom: 6px; }
      .legend span { display: inline-flex; align-items: center; gap: 6px; }
      .key { width: 10px; height: 10px; border-radius: 3px; }
      .key.income, .line.income { background: var(--c-income); }
      .key.expense, .line.expense { background: var(--c-expense); }
      .plot { position: relative; }
      svg { display: block; overflow: visible; }
      .grid-line { stroke: var(--line); stroke-width: 1; }
      .grid-line.zero { stroke: var(--line-2); }
      .axis { fill: var(--muted); font-size: 11px; font-variant-numeric: tabular-nums; }
      .hit { fill: transparent; }
      path.income { fill: var(--c-income); }
      path.expense { fill: var(--c-expense); }
      .slot { outline: none; }
      .slot.on .hit { fill: var(--tint-1); }
      .slot:focus-visible .hit { fill: var(--ctl-2); }
      .tip {
        position: absolute; top: 4px; width: 176px; padding: 9px 11px; pointer-events: none;
        background: var(--menu-bg); border: 1px solid var(--line-2); border-radius: 10px; box-shadow: var(--shadow);
      }
      .tip-row { display: flex; align-items: center; gap: 7px; font-size: 12px; margin-top: 4px; }
      .tip-row span { color: var(--muted); }
      .line { width: 10px; height: 2px; }
    `,
  ],
})
export class ProfitChart implements OnDestroy {
  readonly points = input.required<FinancePoint[]>();
  readonly monthly = input(false);

  protected readonly height = HEIGHT;
  protected readonly pad = PAD;
  protected readonly money = money;
  protected readonly width = signal(640);
  protected readonly active = signal<number | null>(null);

  private readonly observer: ResizeObserver;

  constructor() {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    this.observer = new ResizeObserver(([entry]) => this.width.set(Math.max(280, Math.floor(entry.contentRect.width))));
    this.observer.observe(host);
  }

  ngOnDestroy(): void {
    this.observer.disconnect();
  }

  /** Round axis steps that cover every value; refunds can push a day's income below zero. */
  protected readonly scale = computed(() => {
    const values = this.points().flatMap((p) => [p.income, p.expenses]);
    const max = Math.max(0, ...values);
    const min = Math.min(0, ...values);
    const rough = (max - min || 1) / 4;
    const power = 10 ** Math.floor(Math.log10(rough));
    const step = [1, 2, 2.5, 5, 10].map((n) => n * power).find((n) => n >= rough) ?? rough;
    const first = Math.floor(min / step);
    const last = Math.max(first + 1, Math.ceil(max / step));
    return {
      min: first * step,
      max: last * step,
      ticks: Array.from({ length: last - first + 1 }, (_, i) => (first + i) * step),
    };
  });

  protected readonly slot = computed(() => (this.width() - PAD.left - PAD.right) / Math.max(1, this.points().length));

  protected readonly bars = computed(() => {
    const slot = this.slot();
    const thick = Math.min(24, Math.max(1.5, (slot * 0.76 - 2) / 2));
    return this.points().map((point, i) => {
      const left = PAD.left + i * slot;
      const middle = left + slot / 2;
      return {
        point,
        left,
        income: this.bar(middle - 1 - thick, thick, point.income),
        expense: this.bar(middle + 1, thick, point.expenses),
      };
    });
  });

  protected readonly labelEvery = computed(() => Math.max(1, Math.ceil((this.monthly() ? 58 : 46) / this.slot())));

  protected readonly tip = computed(() => {
    const index = this.active();
    const bar = index === null ? undefined : this.bars()[index];
    if (!bar) return null;
    // Sit beside the bars, on whichever side has room.
    const right = bar.left + this.slot() + 8;
    return { point: bar.point, left: right + 176 > this.width() ? Math.max(0, bar.left - 184) : right };
  });

  protected y(value: number): number {
    const { min, max } = this.scale();
    return PAD.top + ((max - value) / (max - min)) * (HEIGHT - PAD.top - PAD.bottom);
  }

  private bar(x: number, width: number, value: number): string {
    if (!value) return '';
    const base = this.y(0);
    const end = this.y(value);
    const radius = Math.min(4, width / 2, Math.abs(base - end));
    const inner = value > 0 ? end + radius : end - radius;
    return `M${x},${base}V${inner}Q${x},${end} ${x + radius},${end}H${x + width - radius}Q${x + width},${end} ${x + width},${inner}V${base}Z`;
  }

  protected short(value: number): string {
    return new Intl.NumberFormat('en-US', { notation: 'compact', maximumFractionDigits: 1 }).format(value);
  }

  protected tickLabel(date: string): string {
    return dateFromKey(date).toLocaleDateString(locale(), this.monthly() ? { month: 'short', year: '2-digit' } : { day: 'numeric', month: 'short' });
  }

  protected fullLabel(date: string): string {
    return dateFromKey(date).toLocaleDateString(
      locale(),
      this.monthly() ? { month: 'long', year: 'numeric' } : { weekday: 'short', day: 'numeric', month: 'short', year: 'numeric' },
    );
  }

  protected describe(point: FinancePoint): string {
    return `${this.fullLabel(point.date)}: ${money(point.income)} / ${money(point.expenses)} / ${money(point.profit)} ETB`;
  }
}
