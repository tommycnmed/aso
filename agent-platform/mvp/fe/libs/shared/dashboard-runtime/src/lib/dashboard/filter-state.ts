import { computed, signal } from '@angular/core';
import { Observable } from 'rxjs';
import { DashboardFilterDef } from './dashboard-models';

export interface FilterOption {
  value: unknown;
  label: string;
  count?: number | null;
}

export type FilterOptionsLoader = (key: string, search: string, parentValues: Record<string, unknown>) => Observable<FilterOption[]>;

export const DATE_PRESETS: { value: string; label: string }[] = [
  { value: 'today', label: 'Hôm nay' },
  { value: 'yesterday', label: 'Hôm qua' },
  { value: 'last_7_days', label: '7 ngày qua' },
  { value: 'last_30_days', label: '30 ngày qua' },
  { value: 'last_90_days', label: '90 ngày qua' },
  { value: 'this_week', label: 'Tuần này' },
  { value: 'last_week', label: 'Tuần trước' },
  { value: 'this_month', label: 'Tháng này' },
  { value: 'last_month', label: 'Tháng trước' },
  { value: 'mtd', label: 'Đầu tháng đến nay' },
  { value: 'this_quarter', label: 'Quý này' },
  { value: 'last_quarter', label: 'Quý trước' },
  { value: 'this_year', label: 'Năm nay' },
  { value: 'last_year', label: 'Năm trước' },
  { value: 'ytd', label: 'Đầu năm đến nay' },
];

const PREFIX = 'f.';

export function hasValue(value: unknown): boolean {
  if (value === null || value === undefined || value === '') return false;
  if (Array.isArray(value)) return value.some(hasValue);
  return true;
}

export function encodeFilterValue(def: DashboardFilterDef, value: unknown): string | null {
  if (!hasValue(value)) return null;
  switch (def.type) {
    case 'date_range':
    case 'number_range':
      return Array.isArray(value) ? value.map((v) => (v === null || v === undefined ? '' : String(v))).join('~') : String(value);
    case 'multi_select':
      return (Array.isArray(value) ? value : [value]).map((v) => String(v).replace(/,/g, '\\,')).join(',');
    case 'boolean':
      return value ? 'true' : 'false';
    default:
      return String(value);
  }
}

export function decodeFilterValue(def: DashboardFilterDef, raw: string | null | undefined): unknown {
  if (raw === null || raw === undefined || raw === '') return null;
  switch (def.type) {
    case 'date_range':
      return raw.includes('~') ? raw.split('~').map((v) => v || null) : raw;
    case 'number_range':
      return raw.split('~').map((v) => (v === '' || Number.isNaN(Number(v)) ? null : Number(v)));
    case 'multi_select':
      return raw.split(/(?<!\\),/).map((v) => v.replace(/\\,/g, ','));
    case 'boolean':
      return raw === 'true' ? true : raw === 'false' ? false : null;
    default:
      return raw;
  }
}

export class FilterStateStore {
  private readonly defs = signal<DashboardFilterDef[]>([]);
  private readonly selected = signal<Record<string, unknown>>({});

  readonly values = computed<Record<string, unknown>>(() => {
    const out: Record<string, unknown> = {};
    for (const def of this.defs()) {
      const chosen = this.selected()[def.key];
      out[def.key] = chosen !== undefined ? chosen : def.default ?? null;
    }
    return out;
  });

  readonly requestValues = computed<Record<string, unknown>>(() =>
    Object.fromEntries(Object.entries(this.values()).filter(([, v]) => hasValue(v))),
  );

  readonly filters = this.defs.asReadonly();

  setDefinitions(defs: DashboardFilterDef[]): void {
    this.defs.set(defs);
    const keys = new Set(defs.map((d) => d.key));
    this.selected.update((s) => Object.fromEntries(Object.entries(s).filter(([k]) => keys.has(k))));
  }

  set(key: string, value: unknown): void {
    this.selected.update((s) => {
      const next = { ...s, [key]: value };
      for (const def of this.defs()) if (def.dependsOn?.includes(key)) next[def.key] = null;
      return next;
    });
  }

  reset(): void {
    this.selected.set({});
  }

  toQueryParams(): Record<string, string | null> {
    const params: Record<string, string | null> = {};
    for (const def of this.defs()) {
      const chosen = this.selected()[def.key];
      params[PREFIX + def.key] = chosen === undefined ? null : encodeFilterValue(def, chosen) ?? (hasValue(def.default) ? '' : null);
    }
    return params;
  }

  fromQueryParams(params: Record<string, string | null | undefined>): void {
    const next: Record<string, unknown> = {};
    for (const def of this.defs()) {
      const raw = params[PREFIX + def.key];
      if (raw === undefined || raw === null) continue;
      next[def.key] = raw === '' ? null : decodeFilterValue(def, raw);
    }
    this.selected.set(next);
  }
}
