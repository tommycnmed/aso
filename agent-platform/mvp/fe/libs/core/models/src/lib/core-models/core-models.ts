export interface BaseResult<T = unknown> {
  success: boolean;
  data: T;
  message?: string;
  code?: string;
}

export interface PaginationRequestParameter {
  page?: number;
  pageSize?: number;
  search?: string;
  sortBy?: string;
  sortOrder?: 'asc' | 'desc';
  [key: string]: unknown;
}

export interface PaginationResult<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export type ErrorCode =
  | 'UNAUTHORIZED'
  | 'FORBIDDEN'
  | 'NOT_FOUND'
  | 'VALIDATION_ERROR'
  | 'CONFLICT'
  | 'RATE_LIMITED'
  | 'INTERNAL_ERROR';

export interface ApiError {
  code: ErrorCode | string;
  message: string;
  details?: unknown;
}

export type Role =
  | 'tenant_admin'
  | 'sub_tenant_admin'
  | 'department_manager'
  | 'member';

export interface Token {
  accessToken: string;
  refreshToken?: string;
  tokenType?: string;
  expiresAt?: number;
}

export function appBasePath(): string {
  if (typeof document === 'undefined') return '/';
  try {
    return new URL(document.baseURI).pathname || '/';
  } catch {
    return '/';
  }
}

export function appBaseUrl(): string {
  return `${window.location.origin}${appBasePath()}`;
}

export function scopedStorageKey(key: string): string {
  const base = appBasePath();
  return base === '/' ? key : `${base}${key}`;
}

export interface AuditInfo {
  createdAt: string;
  createdBy?: string;
  updatedAt?: string;
  updatedBy?: string;
}

export type DepartmentCode =
  | 'BOD'
  | 'HR_ADMIN'
  | 'SALES_CS'
  | 'MARKETING'
  | 'ECOM_OPERATIONS'
  | 'WAREHOUSE'
  | 'FINANCE_ACCOUNTING';

export interface DepartmentOption {
  code: DepartmentCode;
  label: string;
}

export const DEPARTMENTS: DepartmentOption[] = [
  { code: 'BOD', label: 'Ban Giám đốc' },
  { code: 'HR_ADMIN', label: 'Hành chính nhân sự' },
  { code: 'SALES_CS', label: 'Kinh doanh - Chăm sóc khách hàng' },
  { code: 'MARKETING', label: 'Marketing' },
  { code: 'ECOM_OPERATIONS', label: 'Vận hành sàn TMĐT' },
  { code: 'WAREHOUSE', label: 'Quản lý kho' },
  { code: 'FINANCE_ACCOUNTING', label: 'Tài chính kế toán' },
];

export const DEPARTMENT_LABELS: Record<DepartmentCode, string> = Object.fromEntries(
  DEPARTMENTS.map((d) => [d.code, d.label]),
) as Record<DepartmentCode, string>;

export function departmentLabel(code?: string | null): string {
  if (!code) return '-';
  return DEPARTMENT_LABELS[code as DepartmentCode] ?? code;
}
