export type DataSourceType = 'tiktok' | 'lark' | 'custom';

export const EXTERNAL_PUSH_CONNECTOR_TYPE = 'external_push';
export type ConnectionStatus =
  | 'not_connected'
  | 'connected'
  | 'disconnected'
  | 'syncing'
  | 'error'
  | 'paused';

export interface Connection {
  id: string;
  subTenantId?: string;
  name: string;
  type: DataSourceType;
  connectorType: string;
  credentialRef: string;
  sourceToken?: string;
  includeSheets?: boolean;
  scopes?: string[];
  externalAccountName?: string;
  status: ConnectionStatus;
  syncEnabled: boolean;
  syncFrequencyMinutes: number;
  scheduleLabel: string;
  hasToken: boolean;
  lastSyncAt?: string;
  lastSyncStatus: string;
  healthStatus: string;
  createdAt: string;
}

export interface Dataset {
  id: string;
  connectionId: string;
  code: string;
  name: string;
  kind: string;
  rowCount: number;
  lastSyncedAt?: string;
  lastSyncStatus: string;
  departmentCodes: string[];
}

export interface DatasetRecord {
  id: string;
  externalId: string;
  batchId?: string | null;
  batchVersion?: number | null;
  payload: Record<string, unknown>;
  receivedAt: string;
  processed: boolean;
}

export type BulkAssignMode = 'add' | 'remove' | 'replace';

export interface BulkAssignResult {
  datasets: number;
  added: number;
  removed: number;
}

export interface FacetCount {
  value: string;
  count: number;
}

export interface DatasetFacets {
  connections: { connectionId: string; count: number }[];
  sources: FacetCount[];
  dataTypes: FacetCount[];
  statuses: FacetCount[];
}

export interface RawIngestBatch {
  id: string;
  datasetId: string;
  version: number;
  recordCount: number;
  receivedAt: string;
}

export interface DeleteBatchResult {
  datasetId: string;
  batchId: string;
  version: number;
  deleted: number;
  remainingInBatch: number;
}

export type SyncJobStatus = 'pending' | 'running' | 'completed' | 'failed' | 'cancelled';
export type SyncTrigger = 'schedule' | 'manual';

export interface SyncJob {
  id: string;
  connectionId: string;
  connectionName?: string;
  datasetId?: string;
  datasetName?: string;
  jobType: string;
  targetEntity: string;
  status: SyncJobStatus | string;
  triggeredBy: SyncTrigger | string;
  startedAt?: string;
  completedAt?: string;
  durationMs?: number;
  recordsProcessed: number;
  recordsCreated: number;
  recordsUpdated: number;
  recordsDeleted: number;
  errorsCount: number;
  errorMessage?: string;
}

export interface SyncRunResult {
  jobIds: string[];
  recordsProcessed: number;
  datasetsSynced: number;
  success: boolean;
}

export interface ConnectorAuthUrlResult {
  configured: boolean;
  url?: string | null;
  message?: string | null;
}

export interface ConnectionPreviewDataset {
  code: string;
  name: string;
  kind: string;
  isExisting: boolean;
}

export interface ConnectionPreview {
  datasets: ConnectionPreviewDataset[];
}

export interface ConnectionRequestLog {
  id: string;
  method: string;
  path: string;
  statusCode?: number;
  resultCode?: string;
  errorMessage?: string;
  success: boolean;
  durationMs: number;
  requestedAt: string;
}

export const SYNC_FREQUENCY_OPTIONS: { value: number; label: string }[] = [
  { value: 15, label: 'Mỗi 15 phút' },
  { value: 30, label: 'Mỗi 30 phút' },
  { value: 60, label: 'Mỗi 1 giờ' },
  { value: 360, label: 'Mỗi 6 giờ' },
  { value: 720, label: 'Mỗi 12 giờ' },
  { value: 1440, label: 'Mỗi ngày' },
];

export function scheduleLabel(minutes: number, syncEnabled: boolean): string {
  if (!syncEnabled || minutes <= 0) return 'Không tự động';
  const preset = SYNC_FREQUENCY_OPTIONS.find((option) => option.value === minutes);
  if (preset) return preset.label;
  if (minutes < 60) return `Mỗi ${minutes} phút`;
  if (minutes < 1440) return `Mỗi ${Math.round(minutes / 60)} giờ`;
  return `Mỗi ${Math.round(minutes / 1440)} ngày`;
}

export function sourceTypeLabel(type: DataSourceType | string): string {
  switch (type) {
    case 'tiktok':
      return 'TikTok Shop';
    case 'lark':
      return 'Lark Base';
    default:
      return 'Khác';
  }
}

export function datasetKindLabel(kind: string): string {
  switch (kind) {
    case 'tiktok_entity':
      return 'Dữ liệu TikTok';
    case 'lark_table':
      return 'Bảng Lark';
    case 'lark_sheet':
      return 'Sheet Lark';
    case 'external_json':
      return 'Dữ liệu đẩy vào (API)';
    default:
      return kind;
  }
}

export function syncTriggerLabel(triggeredBy: string): string {
  return triggeredBy === 'manual' ? 'Thủ công' : 'Tự động';
}

export function syncJobTypeLabel(jobType: string): string {
  switch (jobType) {
    case 'full_sync':
      return 'Toàn phần';
    case 'incremental_sync':
      return 'Tăng dần';
    default:
      return jobType;
  }
}
