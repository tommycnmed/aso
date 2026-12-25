import { ChangeDetectionStrategy, Component, computed, effect, input, output, untracked, ViewEncapsulation } from '@angular/core';
import { AbstractControl, FormArray, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { ConfigOption, FormlyFieldConfig, FormlyForm, provideFormlyCore } from '@ngx-formly/core';
import { withFormlyNgZorroAntd } from '@ngx-formly/ng-zorro-antd';
import { NzFormModule } from 'ng-zorro-antd/form';
import { FormContext, initialModel, submitValues, toFormlyFields } from './form-logic';
import { FormDefinition } from './form-models';
import {
  FeCheckboxGroupType,
  FeChoiceType,
  FeDateRangeType,
  FeDateType,
  FeFileType,
  FeNumberType,
  FeRatingType,
  FeRepeaterType,
  FeStaticType,
  FeSwitchType,
} from './form-types';

export const FORM_FIELD_TYPES: ConfigOption = {
  types: [
    { name: 'fe-number', component: FeNumberType, wrappers: ['form-field'] },
    { name: 'fe-date', component: FeDateType, wrappers: ['form-field'] },
    { name: 'fe-date-range', component: FeDateRangeType, wrappers: ['form-field'] },
    { name: 'fe-choice', component: FeChoiceType, wrappers: ['form-field'] },
    { name: 'fe-checkbox-group', component: FeCheckboxGroupType, wrappers: ['form-field'] },
    { name: 'fe-switch', component: FeSwitchType, wrappers: ['form-field'] },
    { name: 'fe-rating', component: FeRatingType, wrappers: ['form-field'] },
    { name: 'fe-file', component: FeFileType, wrappers: ['form-field'] },
    { name: 'fe-repeater', component: FeRepeaterType },
    { name: 'fe-static', component: FeStaticType },
  ],
  validationMessages: [
    { name: 'required', message: 'Trường này là bắt buộc.' },
    { name: 'server', message: (error: unknown) => String(error) },
  ],
};

export interface FormFieldError {
  fieldName?: string | null;
  description?: string | null;
}

@Component({
  selector: 'fe-dd-form-renderer',
  standalone: true,
  imports: [ReactiveFormsModule, FormlyForm, NzFormModule],
  providers: [provideFormlyCore([...withFormlyNgZorroAntd(), FORM_FIELD_TYPES])],
  changeDetection: ChangeDetectionStrategy.OnPush,
  encapsulation: ViewEncapsulation.None,
  template: `
    <form class="fe-ff" [formGroup]="form" (ngSubmit)="$event.preventDefault()" nz-form nzLayout="vertical">
      <formly-form [form]="form" [fields]="fields()" [model]="model" (modelChange)="onModelChange($event)" />
    </form>
  `,
  styles: [`
    .fe-ff-grid { display: flex; flex-wrap: wrap; gap: 0 16px; }
    .fe-ff-col { flex: 1 1 100%; min-width: 0; }
    .fe-ff-col--half { flex: 1 1 calc(50% - 16px); }
    .fe-ff-col--third { flex: 1 1 calc(33.33% - 16px); }
    @media (max-width: 600px) { .fe-ff-col--half, .fe-ff-col--third { flex-basis: 100%; } }
    .fe-ff .ant-form-item { margin-bottom: 14px; }
    .fe-ff-full { width: 100%; }
    .fe-ff-hint { display: block; margin-top: 4px; font-size: 12px; color: var(--fe-ink-muted, #8c8c8c); }
    .fe-ff-files { list-style: none; margin: 6px 0 0; padding: 0; }
    .fe-ff-files li { display: flex; align-items: center; gap: 6px; font-size: 13px; }
    .fe-ff-files a { cursor: pointer; }
    .fe-ff-section { margin: 8px 0 4px; font-size: 15px; font-weight: 600; color: var(--fe-ink, #1f1f1f); }
    .fe-ff-description { margin: 0 0 12px; font-size: 13px; color: var(--fe-ink-muted, #595959); white-space: pre-line; }
    .fe-ff-repeater { margin-bottom: 14px; }
    .fe-ff-repeater__head { display: flex; justify-content: space-between; margin-bottom: 6px; }
    .fe-ff-repeater__label { font-weight: 500; }
    .fe-ff-req { color: #ff4d4f; }
    .fe-ff-repeater__row { display: flex; align-items: flex-start; gap: 8px; padding: 8px; margin-bottom: 8px; border: 1px solid var(--fe-border, #f0f0f0); border-radius: 6px; }
    .fe-ff-repeater__index { flex: 0 0 20px; padding-top: 34px; font-size: 12px; color: var(--fe-ink-muted, #8c8c8c); }
    .fe-ff-repeater__cells { flex: 1; min-width: 0; }
    .fe-ff-row { display: flex; flex-wrap: wrap; gap: 0 12px; }
    .fe-ff-cell { flex: 1 1 160px; min-width: 0; }
    .fe-ff-error { color: #ff4d4f; font-size: 13px; }
  `],
})
export class FormRendererComponent {
  readonly definition = input.required<FormDefinition>();
  readonly values = input<Record<string, unknown> | null>(null);
  readonly prefill = input<Record<string, unknown> | null>(null);
  readonly context = input<FormContext>({});
  readonly readonly = input(false);
  readonly formCode = input<string | null>(null);

  readonly modelChange = output<Record<string, unknown>>();

  readonly form = new FormGroup<Record<string, AbstractControl>>({});
  model: Record<string, unknown> = {};
  protected readonly fields = computed<FormlyFieldConfig[]>(() =>
    toFormlyFields(this.definition(), { formCode: this.formCode(), readonly: this.readonly() }));

  constructor() {
    effect(() => {
      const definition = this.definition();
      const values = this.values();
      const prefill = this.prefill();
      const ctx = this.context();
      untracked(() => {
        this.model = initialModel(definition, ctx, values, prefill);
        this.form.markAsPristine();
      });
    });
  }

  protected onModelChange(model: Record<string, unknown>): void {
    this.model = model;
    this.modelChange.emit(model);
  }

  validate(): boolean {
    this.form.markAllAsTouched();
    this.form.updateValueAndValidity();
    return this.form.valid;
  }

  get dirty(): boolean {
    return this.form.dirty;
  }

  submitValues(): Record<string, unknown> {
    return submitValues(this.definition(), this.model);
  }

  applyServerErrors(errors: FormFieldError[]): string[] {
    const unplaced: string[] = [];
    for (const e of errors) {
      const control = e.fieldName ? this.controlAt(e.fieldName) : null;
      if (control) {
        control.setErrors({ ...(control.errors ?? {}), server: e.description ?? 'Không hợp lệ.' });
        control.markAsTouched();
      } else if (e.description) {
        unplaced.push(e.description);
      }
    }
    return unplaced;
  }

  private controlAt(path: string): AbstractControl | null {
    let control: AbstractControl | null = this.form;
    for (const part of path.split('.')) {
      if (control instanceof FormGroup) control = control.controls[part as keyof typeof control.controls] ?? null;
      else if (control instanceof FormArray) control = control.at(Number(part)) ?? null;
      else return null;
    }
    return control === this.form ? null : control;
  }
}
