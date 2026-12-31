import { Component, computed, effect, inject, input, model, signal, untracked } from '@angular/core';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { TranslatePipe } from '../core/i18n';
import { Role } from '../core/models';

/** Sent with a configuration change. The current branch is always included by the server. */
export interface BranchTarget {
  allBranches: boolean;
  branchIds: string[];
}

export const CURRENT_BRANCH_ONLY: BranchTarget = { allBranches: false, branchIds: [] };

interface PickerBranch {
  id: string;
  name: string;
  isActive: boolean;
}

type Scope = 'current' | 'selected' | 'all';

let nextId = 0;

/**
 * "Apply to" choice for branch settings: this branch, some branches or all of them. Shows
 * nothing for staff who work in one branch, or when the restaurant has a single branch.
 */
@Component({
  selector: 'app-branch-picker',
  imports: [TranslatePipe],
  template: `
    @if (others().length) {
      <div class="field">
        <label class="label" [attr.for]="id">{{ 'Apply to' | t }}</label>
        <select #scopeSelect [id]="id" class="select" (change)="setScope(scopeSelect.value)">
          <option value="current" [selected]="scope() === 'current'">{{ 'This branch only' | t }} ({{ currentName() }})</option>
          <option value="selected" [selected]="scope() === 'selected'">{{ 'Selected branches' | t }}</option>
          <option value="all" [selected]="scope() === 'all'">{{ 'All branches' | t }}</option>
        </select>
        @if (scope() === 'selected') {
          <div class="choices" role="group" [attr.aria-label]="'Selected branches' | t">
            <label class="row small"><input type="checkbox" checked disabled /> {{ currentName() }}</label>
            @for (branch of others(); track branch.id) {
              <label class="row small">
                <input type="checkbox" [checked]="value().branchIds.includes(branch.id)" (change)="toggle(branch.id)" />
                {{ branch.name }}
              </label>
            }
          </div>
        }
        @if (targetNames(); as names) {
          <span class="hint">{{ 'Also saved in {names}. The values there are replaced.' | t: { names } }}</span>
        } @else if (scope() === 'selected') {
          <span class="hint">{{ 'Tick the other branches to include.' | t }}</span>
        }
      </div>
    }
  `,
  styles: [
    `
      .choices { display: flex; flex-wrap: wrap; gap: 8px 18px; padding: 6px 0; max-height: 180px; overflow-y: auto; }
      .choices label { gap: 8px; cursor: pointer; }
    `,
  ],
})
export class BranchPicker {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);

  readonly value = model<BranchTarget>(CURRENT_BRANCH_ONLY);
  /** Branches to offer; loaded for the signed-in restaurant when left out. */
  readonly branches = input<PickerBranch[]>();
  /** Branch being edited; the one the user is working in when left out. */
  readonly currentId = input<string>();

  protected readonly id = `branch-scope-${++nextId}`;
  protected readonly scope = signal<Scope>('current');
  private readonly loaded = signal<PickerBranch[]>([]);
  private readonly current = computed(() => this.currentId() ?? this.auth.branchId() ?? '');
  private readonly all = computed(() => (this.branches() ?? this.loaded()).filter((b) => b.isActive));

  protected readonly others = computed(() => (this.current() ? this.all().filter((b) => b.id !== this.current()) : []));
  protected readonly currentName = computed(() => this.all().find((b) => b.id === this.current())?.name ?? '');
  protected readonly targetNames = computed(() =>
    this.others()
      .filter((b) => this.value().allBranches || this.value().branchIds.includes(b.id))
      .map((b) => b.name)
      .join(', '),
  );

  constructor() {
    effect(() => {
      this.current();
      // A choice made for one branch must not carry over to the next one.
      untracked(() => {
        this.setScope('current');
        void this.load();
      });
    });
  }

  protected setScope(scope: string): void {
    this.scope.set(scope as Scope);
    this.value.set({ allBranches: scope === 'all', branchIds: [] });
  }

  protected toggle(id: string): void {
    const ids = this.value().branchIds;
    this.value.set({
      allBranches: false,
      branchIds: ids.includes(id) ? ids.filter((other) => other !== id) : [...ids, id],
    });
  }

  private async load(): Promise<void> {
    const role = this.auth.user()?.role;
    if (this.branches() || (role !== Role.Owner && role !== Role.SuperAdmin)) return;
    try {
      this.loaded.set(await this.api.get<PickerBranch[]>('/branches'));
    } catch {
      // Without the list the change simply stays in the current branch.
      this.loaded.set([]);
    }
  }
}
