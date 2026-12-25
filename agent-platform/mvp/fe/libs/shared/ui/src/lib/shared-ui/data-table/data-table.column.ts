import { TemplateRef } from '@angular/core';

export type ColumnType =
  | 'text'
  | 'status'
  | 'money'
  | 'percent'
  | 'number'
  | 'date'
  | 'datetime'
  | 'custom';

export interface DataTableColumn {
  key: string;
  title: string;
  type?: ColumnType;
  width?: string;
  sortable?: boolean;
  align?: 'left' | 'right' | 'center';
  custom?: TemplateRef<{ $implicit: Record<string, unknown> }>;
}
