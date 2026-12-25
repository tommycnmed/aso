import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { debounceTime, Subject, switchMap, of, catchError } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NzDatePickerModule } from 'ng-zorro-antd/date-picker';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzInputNumberModule } from 'ng-zorro-antd/input-number';
import { NzRadioModule } from 'ng-zorro-antd/radio';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { DashboardFilterDef } from './dashboard-models';
import { DATE_PRESETS, FilterOption, FilterOptionsLoader } from './filter-state';

const CUSTOM = '__custom__';

function iso(date: Date | null): string | null {
  if (!date) return null;
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

@Component({
  selector: 'fe-dd-filter-control',
  standalone: true,
  imports: [FormsModule, NzDatePickerModule, NzInputModule, NzInputNumberModule, NzRadioModule, NzSelectModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="fe-fc">
      @if (showLabel()) {
        <span class="fe-fc__label">{{ filter().label }}@if (filter().required) {<span class="fe-fc__req">*</span>}</span>
      }
      @switch (filter().type) {
        @case ('date_range') {
          <div class="fe-fc__row">
            <nz-select class="fe-fc__preset" [ngModel]="presetValue()" (ngModelChange)="setPreset($event)" nzPlaceHolder="Tất cả thời gian" nzAllowClear>
              @for (p of presets; track p.value) {
                <nz-option [nzValue]="p.value" [nzLabel]="p.label" />
              }
              <nz-option [nzValue]="custom" nzLabel="Tuỳ chọn…" />
            </nz-select>
            @if (presetValue() === custom) {
              <nz-range-picker class="fe-fc__range" nzFormat="dd/MM/yyyy" [ngModel]="rangeValue()" (ngModelChange)="setRange($event)" />
            }
          </div>
        }
        @case ('number_range') {
          <div class="fe-fc__row">
            <nz-input-number class="fe-fc__num" nzPlaceHolder="Từ" [ngModel]="pair()[0]" (ngModelChange)="setPair(0, $event)" />
            <span class="fe-fc__sep">–</span>
            <nz-input-number class="fe-fc__num" nzPlaceHolder="Đến" [ngModel]="pair()[1]" (ngModelChange)="setPair(1, $event)" />
          </div>
        }
        @case ('text') {
          <input nz-input class="fe-fc__text" placeholder="Tìm…" [ngModel]="value()" (ngModelChange)="text$.next($event)" />
        }
        @case ('boolean') {
          <nz-radio-group nzButtonStyle="solid" nzSize="small" [ngModel]="value() === true ? 'yes' : value() === false ? 'no' : 'all'" (ngModelChange)="setBool($event)">
            <label nz-radio-button nzValue="all">Tất cả</label>
            <label nz-radio-button nzValue="yes">Có</label>
            <label nz-radio-button nzValue="no">Không</label>
          </nz-radio-group>
        }
        @default {
          <nz-select
            class="fe-fc__select"
            [nzMode]="filter().type === 'multi_select' ? 'multiple' : 'default'"
            nzShowSearch
            nzServerSearch
            nzAllowClear
            [nzMaxTagCount]="2"
            [nzPlaceHolder]="'Tất cả'"
            [nzLoading]="loading()"
            [ngModel]="value()"
            (ngModelChange)="valueChange.emit($event)"
            (nzOnSearch)="search$.next($event)"
            (nzOpenChange)="$event && search$.next('')"
          >
            @for (o of displayOptions(); track $index) {
              <nz-option [nzValue]="o.value" [nzLabel]="o.label" />
            }
          </nz-select>
        }
      }
    </div>
  `,
  styles: [`
    .fe-fc { display: flex; flex-direction: column; gap: 4px; min-width: 0; }
    .fe-fc__label { font-size: 12px; color: var(--fe-ink-muted, #8c8c8c); }
    .fe-fc__req { color: #cf1322; margin-left: 2px; }
    .fe-fc__row { display: flex; align-items: center; gap: 6px; flex-wrap: wrap; }
    .fe-fc__preset { min-width: 160px; }
    .fe-fc__range { width: 240px; }
    .fe-fc__num { width: 110px; }
    .fe-fc__select { min-width: 180px; width: 100%; }
    .fe-fc__text { min-width: 160px; }
    .fe-fc__sep { color: var(--fe-ink-muted, #8c8c8c); }
  `],
})
export class FilterControlComponent {
  private readonly destroyRef = inject(DestroyRef);

  readonly filter = input.required<DashboardFilterDef>();
  readonly value = input<unknown>(null);
  readonly allValues = input<Record<string, unknown>>({});
  readonly loader = input<FilterOptionsLoader | null>(null);
  readonly showLabel = input(true);
  readonly valueChange = output<unknown>();

  protected readonly presets = DATE_PRESETS;
  protected readonly custom = CUSTOM;
  protected readonly options = signal<FilterOption[]>([]);
  protected readonly loading = signal(false);
  protected readonly search$ = new Subject<string>();
  protected readonly text$ = new Subject<string>();
  private readonly customMode = signal(false);

  protected readonly displayOptions = computed<FilterOption[]>(() => {
    const options = this.options();
    const selected = ([] as unknown[]).concat(this.value() ?? []).filter((v) => v !== null && v !== '');
    const missing = selected.filter((v) => !options.some((o) => o.value === v)).map((v) => ({ value: v, label: String(v) }));
    return missing.length > 0 ? [...missing, ...options] : options;
  });
  protected readonly presetValue = computed(() => {
    const v = this.value();
    if (Array.isArray(v) || this.customMode()) return CUSTOM;
    return typeof v === 'string' ? v : null;
  });
  protected readonly rangeValue = computed(() => {
    const v = this.value();
    return Array.isArray(v) ? v.map((d) => (d ? new Date(`${d}T00:00:00`) : null)) : null;
  });
  protected readonly pair = computed(() => {
    const v = this.value();
    return Array.isArray(v) ? [v[0] ?? null, v[1] ?? null] : [null, null];
  });

  constructor() {
    this.search$.pipe(
      debounceTime(250),
      switchMap((term) => {
        const loader = this.loader();
        if (!loader) {
          const statics = this.filter().optionsSource?.options ?? [];
          return of(statics.filter((o) => !term || o.label.toLowerCase().includes(term.toLowerCase())).map((o) => ({ value: o.value, label: o.label })));
        }
        this.loading.set(true);
        const parents = Object.fromEntries((this.filter().dependsOn ?? []).map((k) => [k, this.allValues()[k]]));
        return loader(this.filter().key, term, parents).pipe(catchError(() => of([] as FilterOption[])));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe((options) => {
      this.loading.set(false);
      this.options.set(options);
    });
    this.text$.pipe(debounceTime(400), takeUntilDestroyed(this.destroyRef)).subscribe((t) => this.valueChange.emit(t?.trim() || null));
  }

  protected setPreset(value: string | null): void {
    if (value === CUSTOM) {
      this.customMode.set(true);
      return;
    }
    this.customMode.set(false);
    this.valueChange.emit(value);
  }

  protected setRange(range: (Date | null)[] | null): void {
    this.valueChange.emit(range && range.length === 2 ? [iso(range[0]), iso(range[1])] : null);
  }

  protected setPair(index: 0 | 1, value: number | null): void {
    const next = [...this.pair()];
    next[index] = value;
    this.valueChange.emit(next.every((v) => v === null) ? null : next);
  }

  protected setBool(value: 'all' | 'yes' | 'no'): void {
    this.valueChange.emit(value === 'all' ? null : value === 'yes');
  }
}
