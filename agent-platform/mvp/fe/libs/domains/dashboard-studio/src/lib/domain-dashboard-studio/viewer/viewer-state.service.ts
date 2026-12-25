import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { AuthService } from '@fe/core-auth';
import { MenuNode, StudioApp } from '../models';
import { MyAppGroup, ViewerApiService } from './viewer-api.service';
import { defaultDepartment, pickApp } from './viewer-menu';

const STORAGE = { app: 'fe.dd.viewer.app', open: 'fe.dd.viewer.open.' } as const;

function read<T>(key: string, fallback: T): T {
  try {
    const raw = localStorage.getItem(key);
    return raw ? (JSON.parse(raw) as T) : fallback;
  } catch {
    return fallback;
  }
}

function write(key: string, value: unknown): void {
  try {
    localStorage.setItem(key, JSON.stringify(value));
  } catch {
    return;
  }
}

@Injectable()
export class ViewerStateService {
  private readonly api = inject(ViewerApiService);
  private readonly auth = inject(AuthService);

  readonly groups = signal<MyAppGroup[]>([]);
  readonly department = signal<string | null>(null);
  readonly app = signal<StudioApp | null>(null);
  readonly menu = signal<MenuNode[]>([]);
  readonly appsLoaded = signal(false);
  readonly menuLoaded = signal(false);
  readonly error = signal<string | null>(null);
  readonly openKeys = signal<string[]>([]);
  readonly currentSlug = signal<string | null>(null);

  readonly appsOfDepartment = computed(() => this.groups().find((g) => g.departmentCode === this.department())?.apps ?? []);

  private menuSub?: { unsubscribe(): void };

  constructor() {
    inject(DestroyRef).onDestroy(() => this.menuSub?.unsubscribe());
  }

  load(wanted: string | null): void {
    this.api.myApps().subscribe({
      next: (groups) => {
        this.groups.set(groups);
        this.appsLoaded.set(true);
        const app = pickApp(groups, defaultDepartment(groups, this.auth.departmentCode()), wanted ?? read<string | null>(STORAGE.app, null));
        this.selectApp(app?.code ?? null);
      },
      error: (err: Error) => {
        this.appsLoaded.set(true);
        this.menuLoaded.set(true);
        this.error.set(err.message || 'Không tải được ứng dụng.');
      },
    });
  }

  selectDepartment(code: string): void {
    this.department.set(code);
    const app = this.appsOfDepartment()[0] ?? null;
    if (app && app.code !== this.app()?.code) this.selectApp(app.code);
  }

  selectApp(code: string | null): void {
    const groups = this.groups();
    const app = code ? groups.flatMap((g) => g.apps).find((a) => a.code === code) ?? null : null;
    if (app?.code === this.app()?.code && this.menuLoaded()) return;
    this.app.set(app);
    const current = this.department();
    if (!app) this.department.set(current ?? defaultDepartment(groups, this.auth.departmentCode()));
    else if (!groups.some((g) => g.departmentCode === current && g.apps.some((a) => a.code === app.code)))
      this.department.set(groups.find((g) => g.apps.some((a) => a.code === app.code))?.departmentCode ?? null);
    this.menu.set([]);
    this.menuLoaded.set(false);
    this.menuSub?.unsubscribe();
    if (!app) {
      this.menuLoaded.set(true);
      return;
    }
    write(STORAGE.app, app.code);
    this.openKeys.set(read<string[]>(STORAGE.open + app.code, []));
    this.menuSub = this.api.appMenu(app.code).subscribe({
      next: (menu) => {
        this.menu.set(menu);
        this.menuLoaded.set(true);
      },
      error: (err: Error) => {
        this.menuLoaded.set(true);
        this.error.set(err.message);
      },
    });
  }

  setOpen(key: string, open: boolean): void {
    const next = open ? [...new Set([...this.openKeys(), key])] : this.openKeys().filter((k) => k !== key);
    this.openKeys.set(next);
    const app = this.app();
    if (app) write(STORAGE.open + app.code, next);
  }

  ensureOpen(keys: string[]): void {
    if (keys.every((k) => this.openKeys().includes(k))) return;
    for (const k of keys) this.setOpen(k, true);
  }
}
