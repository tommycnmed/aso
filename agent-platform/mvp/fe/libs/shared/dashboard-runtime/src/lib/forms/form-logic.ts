import { FormlyFieldConfig } from '@ngx-formly/core';
import { FormDefinition, FormField, FormShowIf, isInputField } from './form-models';

export interface FormContext {
  user?: Record<string, unknown>;
  filter?: Record<string, unknown>;
  row?: Record<string, unknown>;
  now?: Date;
}

const isEmpty = (v: unknown) => v === null || v === undefined || v === '' || (Array.isArray(v) && v.length === 0);

function same(a: unknown, b: unknown): boolean {
  if (typeof a === 'number' || typeof b === 'number') return Number(a) === Number(b) && a !== '' && b !== '';
  return JSON.stringify(a) === JSON.stringify(b);
}

function eq(value: unknown, target: unknown): boolean {
  if (isEmpty(value) || target === undefined) return false;
  return Array.isArray(value) ? value.some((v) => same(v, target)) : same(value, target);
}

export function showIfMatches(cond: FormShowIf, value: unknown): boolean {
  switch (cond.op) {
    case 'eq':
      return eq(value, cond.value);
    case 'neq':
      return !eq(value, cond.value);
    case 'in':
      return Array.isArray(cond.value) && cond.value.some((t) => eq(value, t));
    case 'not_empty':
      return !isEmpty(value);
    case 'empty':
      return isEmpty(value);
    default:
      return false;
  }
}

export function visibleKeys(definition: FormDefinition, model: Record<string, unknown>): Set<string> {
  const visible = new Set<string>();
  for (const f of definition.fields.filter(isInputField)) {
    const value = f.showIf && visible.has(f.showIf.field) ? model[f.showIf.field] : undefined;
    if (!f.showIf || showIfMatches(f.showIf, value)) visible.add(f.key);
  }
  return visible;
}

function lookup(ctx: FormContext, path: string): unknown {
  const [root, ...rest] = path.split('.');
  if (root === 'now') return (ctx.now ?? new Date()).toISOString();
  if (root === 'today') return toDateString(ctx.now ?? new Date());
  let cur: unknown = (ctx as Record<string, unknown>)[root];
  const key = rest.join('.');
  if (!key) return cur;
  if (cur && typeof cur === 'object' && key in (cur as Record<string, unknown>)) return (cur as Record<string, unknown>)[key];
  for (const part of rest) cur = cur && typeof cur === 'object' ? (cur as Record<string, unknown>)[part] : undefined;
  return cur;
}

export function toDateString(d: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
}

export function resolveDefault(template: unknown, ctx: FormContext): unknown {
  if (typeof template !== 'string') return template ?? null;
  const whole = /^\s*\{\{\s*([\w.]+)\s*\}\}\s*$/.exec(template);
  if (whole) return lookup(ctx, whole[1]) ?? null;
  return template.replace(/\{\{\s*([\w.]+)\s*\}\}/g, (_, p: string) => {
    const v = lookup(ctx, p);
    return v === null || v === undefined ? '' : String(v);
  });
}

export function initialModel(definition: FormDefinition, ctx: FormContext, values?: Record<string, unknown> | null, prefill?: Record<string, unknown> | null): Record<string, unknown> {
  const model: Record<string, unknown> = {};
  for (const f of definition.fields.filter(isInputField)) {
    if (values && f.key in values) model[f.key] = values[f.key];
    else if (prefill && f.key in prefill && prefill[f.key] !== undefined) model[f.key] = prefill[f.key];
    else if (f.default !== undefined && f.default !== null) model[f.key] = resolveDefault(f.default, ctx);
  }
  return model;
}

export function submitValues(definition: FormDefinition, model: Record<string, unknown>): Record<string, unknown> {
  const visible = visibleKeys(definition, model);
  const out: Record<string, unknown> = {};
  for (const f of definition.fields.filter(isInputField)) {
    const v = model[f.key];
    if (!visible.has(f.key) || isEmpty(v)) continue;
    out[f.key] = f.type === 'repeater' && Array.isArray(v) ? v.map((row) => cleanRow(row as Record<string, unknown>)) : v;
  }
  return out;
}

function cleanRow(row: Record<string, unknown>): Record<string, unknown> {
  return Object.fromEntries(Object.entries(row ?? {}).filter(([, v]) => !isEmpty(v)));
}

const WIDTH_CLASS = { full: 'fe-ff-col', half: 'fe-ff-col fe-ff-col--half', third: 'fe-ff-col fe-ff-col--third' } as const;

const PATTERNS: Partial<Record<FormField['type'], { pattern: string; message: string }>> = {
  email: { pattern: '^[^@\\s]+@[^@\\s]+\\.[^@\\s]+$', message: 'Email không hợp lệ.' },
  phone: { pattern: '^\\+?[0-9 .\\-()]{6,20}$', message: 'Số điện thoại không hợp lệ.' },
  url: { pattern: '^https?://\\S+$', message: 'Liên kết phải bắt đầu bằng http:// hoặc https://.' },
};

export interface FormlyBuildOptions {
  formCode?: string | null;
  readonly?: boolean;
}

export function toFormlyFields(definition: FormDefinition, options: FormlyBuildOptions = {}): FormlyFieldConfig[] {
  return [{ fieldGroupClassName: 'fe-ff-grid', fieldGroup: definition.fields.map((f) => toField(f, options, false)) }];
}

function toField(f: FormField, options: FormlyBuildOptions, inRepeater: boolean): FormlyFieldConfig {
  const className = inRepeater ? 'fe-ff-cell' : WIDTH_CLASS[f.width ?? 'full'];
  if (f.type === 'section' || f.type === 'description' || f.type === 'divider') {
    return { type: 'fe-static', className: WIDTH_CLASS.full, props: { kind: f.type, label: f.label, content: f.content ?? '' } };
  }

  const pattern = f.pattern ? { pattern: f.pattern, message: `${f.label}: không đúng định dạng.` } : PATTERNS[f.type];
  const props: Record<string, unknown> = {
    label: f.label,
    placeholder: f.placeholder ?? undefined,
    description: f.help ?? undefined,
    required: !!f.required && !f.hidden,
    disabled: !!options.readonly || !!f.readOnly,
    min: f.min ?? undefined,
    max: f.max ?? undefined,
    minLength: f.minLength ?? undefined,
    maxLength: f.maxLength ?? undefined,
    pattern: pattern?.pattern,
    fieldType: f.type,
    unit: f.unit ?? undefined,
    step: f.step ?? undefined,
    formCode: options.formCode ?? null,
    fieldKey: f.key,
  };
  const config: FormlyFieldConfig = {
    key: f.key,
    className,
    type: formlyType(f),
    props,
    validation: { messages: messages(f, pattern?.message) },
  };

  switch (f.type) {
    case 'select':
    case 'radio':
    case 'multi_select':
    case 'checkbox':
      props['options'] = (f.options ?? []).map((o) => ({ value: o.value, label: o.label }));
      props['multiple'] = f.type === 'multi_select' || f.type === 'checkbox';
      props['remote'] = !f.options?.length && !!f.optionsSource;
      break;
    case 'user':
    case 'sub_tenant':
    case 'department':
      props['remote'] = true;
      break;
    case 'file':
      props['accept'] = f.accept ?? [];
      props['maxFiles'] = f.maxFiles ?? 5;
      props['maxSizeMb'] = f.maxSizeMb ?? 10;
      break;
    case 'rating':
      props['max'] = f.max ?? 5;
      break;
    case 'repeater':
      props['minRows'] = f.minRows ?? 0;
      props['maxRows'] = f.maxRows ?? 500;
      config.fieldArray = {
        fieldGroupClassName: 'fe-ff-row',
        fieldGroup: (f.columns ?? []).filter(isInputField).map((c) => {
          const column = toField(c, options, true);
          return { ...column, props: { ...column.props, fieldKey: `${f.key}.${c.key}` } };
        }),
      };
      config.validators = {
        minRows: { expression: (control: { value: unknown }) => (Array.isArray(control.value) ? control.value.length : 0) >= Math.max(f.minRows ?? 0, f.required ? 1 : 0) },
      };
      break;
  }

  if (f.hidden) config.hide = true;
  else if (f.showIf) {
    const cond = f.showIf;
    config.expressions = { hide: (field: FormlyFieldConfig) => !showIfMatches(cond, (field.model as Record<string, unknown> | undefined)?.[cond.field]) };
  }
  return config;
}

function formlyType(f: FormField): string {
  switch (f.type) {
    case 'text':
    case 'email':
    case 'phone':
    case 'url':
      return 'input';
    case 'textarea':
      return 'textarea';
    case 'integer':
    case 'decimal':
    case 'money':
    case 'percent':
      return 'fe-number';
    case 'date':
    case 'datetime':
      return 'fe-date';
    case 'date_range':
      return 'fe-date-range';
    case 'radio':
      return f.options?.length ? 'radio' : 'fe-choice';
    case 'switch':
      return 'fe-switch';
    case 'rating':
      return 'fe-rating';
    case 'file':
      return 'fe-file';
    case 'repeater':
      return 'fe-repeater';
    case 'checkbox':
      return f.options?.length ? 'fe-checkbox-group' : 'fe-choice';
    default:
      return 'fe-choice';
  }
}

function messages(f: FormField, patternMessage?: string): Record<string, string> {
  return {
    required: `${f.label} là bắt buộc.`,
    min: `${f.label} tối thiểu ${f.min}.`,
    max: `${f.label} tối đa ${f.max ?? (f.type === 'rating' ? 5 : '')}.`,
    minLength: `${f.label} cần ít nhất ${f.minLength} ký tự.`,
    maxLength: `${f.label} tối đa ${f.maxLength} ký tự.`,
    pattern: patternMessage ?? `${f.label}: không đúng định dạng.`,
  };
}
