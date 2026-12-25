import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';
import { FieldArrayType, FieldType, FieldTypeConfig, FormlyField, FormlyFieldConfig } from '@ngx-formly/core';
import { catchError, debounceTime, of, Subject, switchMap } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzCheckboxModule } from 'ng-zorro-antd/checkbox';
import { NzDatePickerModule } from 'ng-zorro-antd/date-picker';
import { NzDividerModule } from 'ng-zorro-antd/divider';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputNumberModule } from 'ng-zorro-antd/input-number';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzRateModule } from 'ng-zorro-antd/rate';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { NzSwitchModule } from 'ng-zorro-antd/switch';
import { NzUploadFile, NzUploadModule } from 'ng-zorro-antd/upload';
import { DEPARTMENTS } from '@fe/core-models';
import { FORM_API, FormApiService, FormOptionItem } from './form-api.service';
import { FormFileValue } from './form-models';
import { toDateString } from './form-logic';

const vnNumber = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 2 });

const EMPTY_ID_LIST: string[] = [];

@Component({
  selector: 'fe-ff-number',
  standalone: true,
  imports: [ReactiveFormsModule, NzInputNumberModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <nz-input-number class="fe-ff-full" [formControl]="formControl" [nzMin]="props.min ?? -1e15" [nzMax]="props.max ?? 1e15"
      [nzStep]="props['step'] ?? (isInteger ? 1 : 0.1)" [nzPrecision]="isInteger ? 0 : null" [nzPlaceHolder]="props.placeholder ?? ''"
      [nzFormatter]="formatter" [nzParser]="parser" [nzDisabled]="!!props.disabled" />
  `,
})
export class FeNumberType extends FieldType<FieldTypeConfig> {
  get isInteger(): boolean {
    return this.props['fieldType'] === 'integer';
  }

  protected readonly formatter = (value: number | string | null): string => {
    if (value === null || value === undefined || value === '') return '';
    const suffix = this.props['fieldType'] === 'percent' ? ' %' : this.props['fieldType'] === 'money' ? ` ${this.props['unit'] ?? '₫'}` : this.props['unit'] ? ` ${this.props['unit']}` : '';
    return `${vnNumber.format(Number(value))}${suffix}`;
  };

  protected readonly parser = (value: string): number => Number(value.replace(/[^\d,-]/g, '').replace(',', '.'));
}

@Component({
  selector: 'fe-ff-date',
  standalone: true,
  imports: [FormsModule, NzDatePickerModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <nz-date-picker class="fe-ff-full" [ngModel]="asDate()" (ngModelChange)="set($event)" [nzShowTime]="withTime" [nzDisabled]="!!props.disabled"
      [nzFormat]="withTime ? 'dd/MM/yyyy HH:mm' : 'dd/MM/yyyy'" [nzPlaceHolder]="props.placeholder ?? (withTime ? 'Chọn ngày giờ' : 'Chọn ngày')" />
  `,
})
export class FeDateType extends FieldType<FieldTypeConfig> {
  get withTime(): boolean {
    return this.props['fieldType'] === 'datetime';
  }

  protected asDate(): Date | null {
    const v = this.formControl.value as string | null;
    if (!v) return null;
    const d = new Date(this.withTime ? v : `${v}T00:00:00`);
    return Number.isNaN(d.getTime()) ? null : d;
  }

  protected set(d: Date | null): void {
    this.formControl.setValue(d ? (this.withTime ? d.toISOString() : toDateString(d)) : null);
    this.formControl.markAsDirty();
  }
}

@Component({
  selector: 'fe-ff-date-range',
  standalone: true,
  imports: [FormsModule, NzDatePickerModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <nz-range-picker class="fe-ff-full" [ngModel]="asDates()" (ngModelChange)="set($event)" nzFormat="dd/MM/yyyy" [nzDisabled]="!!props.disabled" />
  `,
})
export class FeDateRangeType extends FieldType<FieldTypeConfig> {
  protected asDates(): (Date | null)[] {
    const v = this.formControl.value as (string | null)[] | null;
    return Array.isArray(v) ? v.map((d) => (d ? new Date(`${d}T00:00:00`) : null)) : [];
  }

  protected set(range: (Date | null)[] | null): void {
    this.formControl.setValue(range && range.length === 2 ? range.map((d) => (d ? toDateString(d) : null)) : null);
    this.formControl.markAsDirty();
  }
}

@Component({
  selector: 'fe-ff-choice',
  standalone: true,
  imports: [FormsModule, ReactiveFormsModule, NzSelectModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <nz-select class="fe-ff-full" [formControl]="formControl" [nzMode]="props['multiple'] ? 'multiple' : 'default'" nzShowSearch nzAllowClear
      [nzServerSearch]="remote" [nzLoading]="loading()" [nzPlaceHolder]="props.placeholder ?? 'Chọn'" (nzOnSearch)="search$.next($event)"
      (nzOpenChange)="$event && search$.next('')" [nzDisabled]="!!props.disabled">
      @for (o of shownOptions(); track o.value) {
        <nz-option [nzValue]="o.value" [nzLabel]="o.label" />
      }
    </nz-select>
  `,
})
export class FeChoiceType extends FieldType<FieldTypeConfig> implements OnInit {
  private readonly api = inject(FORM_API, { optional: true }) ?? inject(FormApiService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly loading = signal(false);
  protected readonly loaded = signal<FormOptionItem[]>([]);
  protected readonly search$ = new Subject<string>();
  private readonly value = signal<unknown>(null);

  protected get remote(): boolean {
    return !!this.props['remote'] && this.props['fieldType'] !== 'department';
  }

  protected readonly shownOptions = computed(() => {
    const options = this.loaded();
    const selected = ([] as unknown[]).concat(this.value() ?? []).filter((v) => v !== null && v !== '');
    const missing = selected.filter((v) => !options.some((o) => o.value === v)).map((v) => ({ value: String(v), label: String(v) }));
    return [...missing, ...options];
  });

  ngOnInit(): void {
    const statics = (this.props.options as FormOptionItem[] | undefined) ?? [];
    if (this.props['fieldType'] === 'department') this.loaded.set(DEPARTMENTS.map((d) => ({ value: d.code, label: d.label })));
    else this.loaded.set(statics);
    this.value.set(this.formControl.value);
    this.formControl.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((v) => this.value.set(v));
    if (!this.remote) return;
    const code = this.props['formCode'] as string | null;
    this.search$.pipe(
      debounceTime(250),
      switchMap((term) => {
        if (!code) return of([] as FormOptionItem[]);
        this.loading.set(true);
        return this.api.fieldOptions(code, this.props['fieldKey'] as string, term).pipe(catchError(() => of([] as FormOptionItem[])));
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe((list) => {
      this.loading.set(false);
      this.loaded.set(list);
    });
  }
}

@Component({
  selector: 'fe-ff-checkbox-group',
  standalone: true,
  imports: [FormsModule, NzCheckboxModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <nz-checkbox-group [ngModel]="checkboxValue" (ngModelChange)="set($event)" [nzDisabled]="!!props.disabled"
      [nzOptions]="checkboxOptions" />
  `,
})
export class FeCheckboxGroupType extends FieldType<FieldTypeConfig> {
  protected get checkboxValue(): string[] {
    return (this.formControl.value as string[] | null) ?? EMPTY_ID_LIST;
  }

  protected get checkboxOptions() {
    return ((this.props.options as FormOptionItem[] | undefined) ?? []).map((o) => ({ label: o.label, value: o.value }));
  }

  protected set(values: string[]): void {
    this.formControl.setValue(values.length ? values : null);
    this.formControl.markAsDirty();
  }
}

@Component({
  selector: 'fe-ff-switch',
  standalone: true,
  imports: [ReactiveFormsModule, NzSwitchModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<nz-switch [formControl]="formControl" [nzDisabled]="!!props.disabled" />`,
})
export class FeSwitchType extends FieldType<FieldTypeConfig> {}

@Component({
  selector: 'fe-ff-rating',
  standalone: true,
  imports: [ReactiveFormsModule, NzRateModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<nz-rate [formControl]="formControl" [nzCount]="props.max ?? 5" [nzDisabled]="!!props.disabled" />`,
})
export class FeRatingType extends FieldType<FieldTypeConfig> {}

@Component({
  selector: 'fe-ff-file',
  standalone: true,
  imports: [NzButtonModule, NzIconModule, NzUploadModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <nz-upload [nzAccept]="acceptAttr" [nzBeforeUpload]="beforeUpload" [nzShowUploadList]="false" [nzDisabled]="!!props.disabled || full()">
      <button nz-button type="button" [nzLoading]="uploading()" [disabled]="!!props.disabled || full()">
        <span nz-icon nzType="upload"></span> Chọn tệp
      </button>
    </nz-upload>
    <span class="fe-ff-hint">Tối đa {{ props['maxFiles'] }} tệp, mỗi tệp ≤ {{ props['maxSizeMb'] }} MB</span>
    <ul class="fe-ff-files">
      @for (f of files(); track f.id) {
        <li>
          <span nz-icon nzType="paper-clip"></span>
          <a (click)="download(f)" (keyup.enter)="download(f)" tabindex="0">{{ f.name }}</a>
          @if (!props.disabled) {
            <button nz-button nzType="text" nzSize="small" type="button" aria-label="Bỏ tệp" (click)="remove(f)"><span nz-icon nzType="delete"></span></button>
          }
        </li>
      }
    </ul>
  `,
})
export class FeFileType extends FieldType<FieldTypeConfig> implements OnInit {
  private readonly api = inject(FORM_API, { optional: true }) ?? inject(FormApiService);
  private readonly message = inject(NzMessageService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly uploading = signal(false);
  protected readonly files = signal<FormFileValue[]>([]);
  protected readonly full = computed(() => this.files().length >= Number(this.props['maxFiles'] ?? 5));

  protected get acceptAttr(): string {
    return ((this.props['accept'] as string[] | undefined) ?? []).map((a) => (a.startsWith('.') ? a : `.${a}`)).join(',');
  }

  ngOnInit(): void {
    this.files.set((this.formControl.value as FormFileValue[] | null) ?? []);
    this.formControl.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((v) => this.files.set((v as FormFileValue[] | null) ?? []));
  }

  protected readonly beforeUpload = (file: NzUploadFile): boolean => {
    const raw = file as unknown as File;
    const code = this.props['formCode'] as string | null;
    if (!code) {
      this.message.info('Tải tệp hoạt động khi form đã xuất bản.');
      return false;
    }
    if (raw.size > Number(this.props['maxSizeMb'] ?? 10) * 1024 * 1024) {
      this.message.warning(`Tệp tối đa ${this.props['maxSizeMb']} MB.`);
      return false;
    }
    this.uploading.set(true);
    this.api.uploadFile(code, this.props['fieldKey'] as string, raw).subscribe({
      next: (uploaded) => {
        this.uploading.set(false);
        this.formControl.setValue([...this.files(), uploaded]);
        this.formControl.markAsDirty();
      },
      error: (err: Error) => {
        this.uploading.set(false);
        this.message.error(err.message || 'Không tải được tệp.');
      },
    });
    return false;
  };

  protected remove(file: FormFileValue): void {
    const next = this.files().filter((f) => f.id !== file.id);
    this.formControl.setValue(next.length ? next : null);
    this.formControl.markAsDirty();
  }

  protected download(file: FormFileValue): void {
    const code = this.props['formCode'] as string | null;
    if (!code) return;
    this.api.downloadFile(code, file).subscribe((blob) => {
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = file.name;
      a.click();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    });
  }
}

@Component({
  selector: 'fe-ff-repeater',
  standalone: true,
  imports: [FormlyField, NzButtonModule, NzIconModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="fe-ff-repeater">
      <div class="fe-ff-repeater__head">
        <span class="fe-ff-repeater__label">{{ props.label }} @if (props.required) { <span class="fe-ff-req">*</span> }</span>
        <span class="fe-ff-hint">{{ field.fieldGroup?.length ?? 0 }} dòng</span>
      </div>
      @for (row of field.fieldGroup; track row.id; let i = $index) {
        <div class="fe-ff-repeater__row">
          <span class="fe-ff-repeater__index">{{ i + 1 }}</span>
          <formly-field class="fe-ff-repeater__cells" [field]="row" />
          @if (!props.disabled) {
            <button nz-button nzType="text" nzDanger type="button" aria-label="Xoá dòng" [disabled]="(field.fieldGroup?.length ?? 0) <= minRows" (click)="remove(i)">
              <span nz-icon nzType="delete"></span>
            </button>
          }
        </div>
      }
      @if (!props.disabled) {
        <button nz-button nzType="dashed" type="button" class="fe-ff-full" [disabled]="(field.fieldGroup?.length ?? 0) >= maxRows" (click)="add()">
          <span nz-icon nzType="plus"></span> Thêm dòng
        </button>
      }
      @if (showError) {
        <div class="fe-ff-error">{{ errorText }}</div>
      }
    </div>
  `,
})
export class FeRepeaterType extends FieldArrayType {
  get minRows(): number {
    return Number(this.props['minRows'] ?? 0);
  }

  get maxRows(): number {
    return Number(this.props['maxRows'] ?? 500);
  }

  get errorText(): string {
    const errors = this.formControl.errors ?? {};
    if (errors['minRows']) return `${this.props.label} cần ít nhất ${this.minRows} dòng.`;
    if (errors['server']) return String(errors['server']);
    return `${this.props.label} chưa hợp lệ.`;
  }
}

@Component({
  selector: 'fe-ff-static',
  standalone: true,
  imports: [NzDividerModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @switch (props['kind']) {
      @case ('section') {
        <h4 class="fe-ff-section">{{ props.label }}</h4>
        @if (props['content']) {
          <p class="fe-ff-hint">{{ props['content'] }}</p>
        }
      }
      @case ('divider') {
        <nz-divider />
      }
      @default {
        <p class="fe-ff-description">{{ props['content'] || props.label }}</p>
      }
    }
  `,
})
export class FeStaticType extends FieldType<FormlyFieldConfig> {}
