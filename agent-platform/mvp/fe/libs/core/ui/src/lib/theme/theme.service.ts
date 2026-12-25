import { computed, effect, Injectable, signal } from '@angular/core';

export type ThemePreference = 'light' | 'dark' | 'system';

const STORAGE_KEY = 'fe-theme';
const DARK_LINK_ID = 'fe-theme-dark';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly media =
    typeof window !== 'undefined' && typeof window.matchMedia === 'function'
      ? window.matchMedia('(prefers-color-scheme: dark)')
      : null;

  private readonly preferenceSignal = signal<ThemePreference>(this.readPreference());
  private readonly systemDarkSignal = signal<boolean>(this.media?.matches ?? false);

  readonly preference = this.preferenceSignal.asReadonly();

  readonly isDark = computed(() =>
    this.preferenceSignal() === 'system'
      ? this.systemDarkSignal()
      : this.preferenceSignal() === 'dark',
  );

  constructor() {
    this.media?.addEventListener('change', (event) => this.systemDarkSignal.set(event.matches));
    effect(() => this.apply(this.isDark()));
  }

  toggle(): void {
    this.setPreference(this.isDark() ? 'light' : 'dark');
  }

  setPreference(preference: ThemePreference): void {
    this.preferenceSignal.set(preference);
    try {
      localStorage.setItem(STORAGE_KEY, preference);
    } catch {
      return;
    }
  }

  private apply(isDark: boolean): void {
    if (typeof document === 'undefined') return;
    document.documentElement.classList.toggle('dark', isDark);

    const link = document.getElementById(DARK_LINK_ID) as HTMLLinkElement | null;
    if (isDark) {
      const darkLink = link ?? this.createDarkLink();
      darkLink.disabled = false;
    } else if (link) {
      link.disabled = true;
    }
  }

  private createDarkLink(): HTMLLinkElement {
    const link = document.createElement('link');
    link.id = DARK_LINK_ID;
    link.rel = 'stylesheet';
    link.href = 'ng-zorro-dark.css';
    document.head.appendChild(link);
    return link;
  }

  private readPreference(): ThemePreference {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      if (raw === 'light' || raw === 'dark' || raw === 'system') return raw;
    } catch {
      return 'system';
    }
    return 'system';
  }
}
