import { DEPARTMENTS, DepartmentOption } from '@fe/core-models';

export type ReportStatus = 'draft' | 'pending' | 'approved' | 'rejected';

export type ReportSource = 'manual' | 'ai';

export type ReportShareStatus = 'pending' | 'approved' | 'rejected';

export type ReportPeriod = '7d' | '30d' | '90d';

export type ReportValueFormat = 'money' | 'number' | 'percent' | 'text';

export interface ReportShare {
  id: string;
  fromDepartmentCode: string;
  toDepartmentCode: string;
  status: ReportShareStatus;
  message?: string | null;
  sentByName?: string | null;
  sentAtUtc: string;
  sentVersion: number;
  reviewedByName?: string | null;
  reviewedAtUtc?: string | null;
  reviewNote?: string | null;
  rejectReason?: string | null;
  canResend: boolean;
}

export interface ReportBlockColumn {
  key: string;
  label: string;
  format?: ReportValueFormat;
}

export interface ReportKpiItem {
  key: string;
  label: string;
  value: number;
  change?: number | null;
  format?: ReportValueFormat;
}

export interface ReportKpiBlock {
  id: string;
  type: 'kpi';
  title?: string;
  items: ReportKpiItem[];
}

export interface ReportTextBlock {
  id: string;
  type: 'text';
  title?: string;
  content: string;
}

export interface ReportTableBlock {
  id: string;
  type: 'table';
  title?: string;
  source?: string;
  columns: ReportBlockColumn[];
  rows: Record<string, unknown>[];
}

export type ReportBlock = ReportKpiBlock | ReportTextBlock | ReportTableBlock;

export interface ReportContent {
  blocks: ReportBlock[];
}

export interface Report {
  id: string;
  subTenantId?: string | null;
  departmentCode: string;
  title: string;
  description?: string | null;
  period?: string | null;
  status: ReportStatus;
  source: ReportSource;
  version: number;
  createdByName?: string | null;
  createdAt: string;
  updatedAt?: string | null;
  content?: ReportContent | null;
  shares: ReportShare[];
  canEdit: boolean;
  reviewableShareId?: string | null;
}

export interface ReportUpsertPayload {
  title: string;
  description?: string | null;
  period?: string | null;
  content?: ReportContent | null;
  departmentCode?: string | null;
}

export interface ReportSendPayload {
  toDepartmentCodes: string[];
  message?: string | null;
}

export interface ReportListParams {
  tab?: 'all' | 'inbox';
  departmentCode?: string | null;
  status?: string | null;
  search?: string | null;
  page?: number;
  pageSize?: number;
}

export const REPORT_STATUS_LABELS: Record<ReportStatus, string> = {
  draft: 'Nháp',
  pending: 'Chờ duyệt',
  approved: 'Đã duyệt',
  rejected: 'Bị từ chối',
};

export const REPORT_SOURCE_LABELS: Record<ReportSource, string> = {
  manual: 'Thủ công',
  ai: 'Trợ lý AI',
};

export const REPORT_PERIOD_OPTIONS: { value: ReportPeriod; label: string }[] = [
  { value: '7d', label: '7 ngày qua' },
  { value: '30d', label: '30 ngày qua' },
  { value: '90d', label: '90 ngày qua' },
];

export function reportPeriodLabel(period?: string | null): string {
  return REPORT_PERIOD_OPTIONS.find((p) => p.value === period)?.label ?? '30 ngày qua';
}

export function sendableDepartments(ownerDepartmentCode?: string | null): DepartmentOption[] {
  return DEPARTMENTS.filter((d) => d.code !== ownerDepartmentCode);
}
