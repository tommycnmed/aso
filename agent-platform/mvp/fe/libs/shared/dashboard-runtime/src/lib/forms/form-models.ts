export type FormFieldType =
  | 'text' | 'textarea' | 'email' | 'phone' | 'url'
  | 'integer' | 'decimal' | 'money' | 'percent'
  | 'date' | 'datetime' | 'date_range'
  | 'select' | 'radio' | 'multi_select' | 'checkbox'
  | 'user' | 'department' | 'sub_tenant'
  | 'switch' | 'file' | 'rating' | 'repeater'
  | 'section' | 'divider' | 'description';

export type FormFieldWidth = 'full' | 'half' | 'third';

export type ShowIfOp = 'eq' | 'neq' | 'in' | 'not_empty' | 'empty';

export interface FormShowIf {
  field: string;
  op: ShowIfOp;
  value?: unknown;
}

export interface FormOption {
  value: string;
  label: string;
}

export interface FormField {
  key: string;
  type: FormFieldType;
  label: string;
  placeholder?: string | null;
  help?: string | null;
  required?: boolean;
  width?: FormFieldWidth;
  min?: number | null;
  max?: number | null;
  minLength?: number | null;
  maxLength?: number | null;
  pattern?: string | null;
  step?: number | null;
  unit?: string | null;
  default?: unknown;
  showIf?: FormShowIf | null;
  options?: FormOption[] | null;
  optionsSource?: { modelId: string; field: string } | null;
  accept?: string[] | null;
  maxFiles?: number | null;
  maxSizeMb?: number | null;
  minRows?: number | null;
  maxRows?: number | null;
  columns?: FormField[] | null;
  content?: string | null;
  hidden?: boolean;
  readOnly?: boolean;
}

export interface FormDefinition {
  fields: FormField[];
}

export interface FormSettings {
  submitDepartments: string[];
  submitRoles: string[];
  allowUpdate: boolean;
  editScope: 'own' | 'all';
  successMessage?: string | null;
  submitLabel: string;
}

export const DEFAULT_FORM_SETTINGS: FormSettings = {
  submitDepartments: [],
  submitRoles: [],
  allowUpdate: true,
  editScope: 'own',
  successMessage: null,
  submitLabel: 'Lưu',
};

export interface PublicForm {
  id: string;
  code: string;
  name: string;
  description?: string | null;
  version: number;
  definition: FormDefinition;
  submitLabel: string;
  successMessage?: string | null;
  allowUpdate: boolean;
  mode: 'create' | 'update';
  recordId?: string | null;
  values?: Record<string, unknown> | null;
  canSubmit: boolean;
  reason?: string | null;
}

export interface FormSubmitResult {
  recordId: string;
  created: boolean;
  duplicate: boolean;
  revision: number;
}

export interface FormFileValue {
  id: string;
  name: string;
  size?: number;
  contentType?: string;
}

export const LAYOUT_TYPES: ReadonlySet<FormFieldType> = new Set(['section', 'divider', 'description']);

export function isInputField(field: FormField): boolean {
  return !LAYOUT_TYPES.has(field.type);
}

export const FIELD_TYPE_GROUPS: { label: string; types: { type: FormFieldType; label: string; icon: string }[] }[] = [
  {
    label: 'Văn bản',
    types: [
      { type: 'text', label: 'Một dòng', icon: 'font-size' },
      { type: 'textarea', label: 'Nhiều dòng', icon: 'align-left' },
      { type: 'email', label: 'Email', icon: 'mail' },
      { type: 'phone', label: 'Số điện thoại', icon: 'phone' },
      { type: 'url', label: 'Liên kết', icon: 'link' },
    ],
  },
  {
    label: 'Số',
    types: [
      { type: 'integer', label: 'Số nguyên', icon: 'number' },
      { type: 'decimal', label: 'Số thập phân', icon: 'field-number' },
      { type: 'money', label: 'Tiền tệ', icon: 'dollar' },
      { type: 'percent', label: 'Phần trăm', icon: 'percentage' },
    ],
  },
  {
    label: 'Thời gian',
    types: [
      { type: 'date', label: 'Ngày', icon: 'calendar' },
      { type: 'datetime', label: 'Ngày giờ', icon: 'field-time' },
      { type: 'date_range', label: 'Khoảng ngày', icon: 'swap' },
    ],
  },
  {
    label: 'Lựa chọn',
    types: [
      { type: 'select', label: 'Chọn một', icon: 'down-square' },
      { type: 'multi_select', label: 'Chọn nhiều', icon: 'unordered-list' },
      { type: 'radio', label: 'Radio', icon: 'check-circle' },
      { type: 'checkbox', label: 'Checkbox', icon: 'check-square' },
      { type: 'switch', label: 'Bật / tắt', icon: 'swap-right' },
    ],
  },
  {
    label: 'Hệ thống',
    types: [
      { type: 'user', label: 'Chọn người dùng', icon: 'user' },
      { type: 'department', label: 'Chọn phòng ban', icon: 'apartment' },
      { type: 'sub_tenant', label: 'Chọn công ty con', icon: 'bank' },
    ],
  },
  {
    label: 'Khác',
    types: [
      { type: 'file', label: 'Tệp / ảnh', icon: 'paper-clip' },
      { type: 'rating', label: 'Đánh giá', icon: 'star' },
      { type: 'repeater', label: 'Bảng lặp', icon: 'table' },
    ],
  },
  {
    label: 'Bố cục',
    types: [
      { type: 'section', label: 'Tiêu đề nhóm', icon: 'border-top' },
      { type: 'description', label: 'Mô tả', icon: 'info-circle' },
      { type: 'divider', label: 'Đường kẻ', icon: 'line' },
    ],
  },
];

export const FIELD_TYPE_LABELS: Record<FormFieldType, string> = Object.fromEntries(
  FIELD_TYPE_GROUPS.flatMap((g) => g.types.map((t) => [t.type, t.label])),
) as Record<FormFieldType, string>;
