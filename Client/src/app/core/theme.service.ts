import { Injectable, signal } from '@angular/core';

export type Theme = 'dark' | 'light';

const STORAGE_KEY = 'ember-theme';
const META: Record<Theme, string> = { dark: '#0b0a0a', light: '#f7f2ea' };

@Injectable({ providedIn: 'root' })
export class ThemeService {
  readonly theme = signal<Theme>('dark');

  constructor() {
    this.apply(this.load(), false);
  }

  toggle(): void {
    this.apply(this.theme() === 'dark' ? 'light' : 'dark', true);
  }

  private load(): Theme {
    try {
      return localStorage.getItem(STORAGE_KEY) === 'light' ? 'light' : 'dark';
    } catch {
      return 'dark';
    }
  }

  private apply(theme: Theme, persist: boolean): void {
    this.theme.set(theme);
    if (typeof document !== 'undefined') {
      document.documentElement.dataset['theme'] = theme;
      document.querySelector('meta[name="color-scheme"]')?.setAttribute('content', theme);
      document.querySelector('meta[name="theme-color"]')?.setAttribute('content', META[theme]);
    }
    if (persist) {
      try {
        localStorage.setItem(STORAGE_KEY, theme);
      } catch {
        // storage can be unavailable (private mode); the theme still applies for the session
      }
    }
  }
}