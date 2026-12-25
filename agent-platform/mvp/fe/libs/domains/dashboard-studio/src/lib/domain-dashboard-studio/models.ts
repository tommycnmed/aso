import {
  ColumnRole,
  DashboardDraft,
  DashboardSettings,
  QuerySpec,
  ResolvedWidget,
  TabularColumn,
  WidgetType,
  WidgetVisual,
} from '@fe/shared-dashboard-runtime';

export type StudioStatus = 'draft' | 'published' | 'hidden' | 'archived';

export const STATUS_LABELS: Record<StudioStatus, { label: string; color: string }> = {
  draft: { label: 'Nháp', color: 'default' },
  published: { label: 'Đã xuất bản', color: 'green' },
  hidden: { label: 'Ẩn', color: 'orange' },
  archived: { label: 'Lưu trữ', color: 'red' },
};

export interface WidgetListItem {
  id: string;
  code: string;
  name: string;
  description?: string | null;
  widgetType: WidgetType;
  modelId?: string | null;
  modelName?: string | null;
  status: StudioStatus;
  version: number;
  thumbnailUrl?: string | null;
  tags: string[];
  usageCount: number;
  created: string;
  lastModified?: string | null;
}

export interface WidgetDetail extends WidgetListItem {
  query?: QuerySpec | null;
  visual?: WidgetVisual | null;
  interactions?: Record<string, unknown> | null;
}

export interface WidgetBody {
  code: string;
  name: string;
  description?: string | null;
  widgetType: WidgetType;
  modelId?: string | null;
  query?: QuerySpec | null;
  visual?: WidgetVisual | null;
  interactions?: Record<string, unknown> | null;
  tags?: string[];
  thumbnailUrl?: string | null;
}

export interface WidgetValidation {
  isValid: boolean;
  issues: string[];
  columns: TabularColumn[];
}

export interface StudioModelListItem {
  id: string;
  code: string;
  name: string;
  status: string;
  publishedVersion?: number | null;
}

export interface StudioModelField {
  key: string;
  label: string;
  dataType: string;
  displayType?: string | null;
  role: ColumnRole;
  defaultAgg?: string | null;
  format?: string | null;
  semanticTag?: string | null;
  isHidden: boolean;
}

export interface StudioModelDetail extends StudioModelListItem {
  publishedFields: StudioModelField[];
}

export interface StudioMetric {
  id: string;
  modelId?: string | null;
  code: string;
  label: string;
  format?: string | null;
  description?: string | null;
  status: string;
}

export interface BuilderField {
  kind: 'field' | 'metric';
  key: string;
  label: string;
  role: ColumnRole;
  dataType: string;
  format?: string | null;
}

export interface DashboardLock {
  userId: string;
  userName: string;
  lockedAt: string;
  expiresAt: string;
  isMine: boolean;
}

export interface DashboardListItem {
  id: string;
  code: string;
  name: string;
  description?: string | null;
  icon?: string | null;
  appId?: string | null;
  status: StudioStatus;
  publishedVersion?: number | null;
  hasUnpublishedChanges: boolean;
  isTemplate: boolean;
  itemCount: number;
  usedInApps: string[];
  departments: string[];
  lock?: DashboardLock | null;
  created: string;
  lastModified?: string | null;
}

export interface DashboardWidgetRef {
  id: string;
  code: string;
  name: string;
  widgetType: WidgetType;
  version: number;
  modelId?: string | null;
  status: StudioStatus;
  isDeleted: boolean;
}

export interface DashboardDetail extends DashboardListItem {
  draft: DashboardDraft;
  settings?: DashboardSettings | null;
  widgets: DashboardWidgetRef[];
}

export interface DashboardMeta {
  code: string;
  name: string;
  description?: string | null;
  icon?: string | null;
  appId?: string | null;
  settings?: DashboardSettings | null;
  isTemplate: boolean;
}

export interface DashboardVersionInfo {
  version: number;
  publishedAt: string;
  changeNote?: string | null;
  itemCount: number;
  isCurrent: boolean;
}

export interface DashboardSnapshot {
  version: number;
  publishedAt: string;
  draft: DashboardDraft;
  widgets: Record<string, ResolvedWidget>;
  models: Record<string, number>;
}

export interface StudioAsset {
  id: string;
  fileName: string;
  contentType: string;
  size: number;
  width?: number | null;
  height?: number | null;
  url: string;
  created: string;
}

export type AppAccessMode = 'sharing' | 'roles_only';

export interface StudioApp {
  id: string;
  code: string;
  name: string;
  icon?: string | null;
  description?: string | null;
  departmentCodes: string[];
  accessMode: AppAccessMode;
  status: StudioStatus;
  sortOrder: number;
  pageCount: number;
}

export interface AppBody {
  code: string;
  name: string;
  icon?: string | null;
  description?: string | null;
  departmentCodes: string[];
  accessMode: AppAccessMode;
  status: StudioStatus;
  sortOrder: number;
}

export const ACCESS_MODE_LABELS: Record<AppAccessMode, string> = {
  sharing: 'Phòng ban được gán',
  roles_only: 'Chỉ thành viên vai trò',
};

export type MenuNodeType = 'group' | 'dashboard' | 'form' | 'link';

export interface MenuNode {
  id?: string | null;
  nodeType: MenuNodeType;
  title: string;
  icon?: string | null;
  dashboardId?: string | null;
  formId?: string | null;
  url?: string | null;
  isVisible: boolean;
  targetCode?: string | null;
  children: MenuNode[];
}

export const MENU_NODE_LABELS: Record<MenuNodeType, { label: string; icon: string }> = {
  group: { label: 'Nhóm', icon: 'folder' },
  dashboard: { label: 'Dashboard', icon: 'dashboard' },
  form: { label: 'Form', icon: 'form' },
  link: { label: 'Liên kết', icon: 'link' },
};

export type RoleSubjectType = 'user' | 'department' | 'system_role' | 'sub_tenant';

export const SUBJECT_TYPE_LABELS: Record<RoleSubjectType, string> = {
  user: 'Người dùng',
  department: 'Phòng ban',
  system_role: 'Vai trò hệ thống',
  sub_tenant: 'Công ty con',
};

export const SYSTEM_ROLE_OPTIONS = [
  { value: 'TenantAdmin', label: 'Quản trị công ty' },
  { value: 'TenantUser', label: 'Người dùng' },
];

export interface AppRoleMember {
  subjectType: RoleSubjectType;
  subjectValue: string;
  label?: string | null;
}

export interface AppRole {
  code: string;
  name: string;
  isSystem: boolean;
  members: AppRoleMember[];
}

export interface PagePerm {
  roleCode: string;
  canView: boolean;
  canExport: boolean;
}

export interface AppPagePerms {
  menuNodeId: string | null;
  title?: string | null;
  nodeType?: MenuNodeType | null;
  dashboardId?: string | null;
  dashboardStatus?: StudioStatus | null;
  perms: PagePerm[];
}

export interface AppPermissions {
  appId: string;
  accessMode: AppAccessMode;
  departmentCodes: string[];
  roles: AppRole[];
  pages: AppPagePerms[];
  warnings: string[];
}

export interface StudioFormRef {
  id: string;
  code: string;
  name: string;
  status: 'draft' | 'published' | 'closed';
}

export interface LookupOption {
  value: string;
  label: string;
}

export const ROLE_GROUPS: { role: ColumnRole; label: string; icon: string }[] = [
  { role: 'time', label: 'Thời gian', icon: 'calendar' },
  { role: 'dimension', label: 'Chiều', icon: 'tags' },
  { role: 'measure', label: 'Chỉ số', icon: 'number' },
  { role: 'id', label: 'Mã định danh', icon: 'key' },
  { role: 'attribute', label: 'Thuộc tính', icon: 'profile' },
];

export type AiCommentaryFrequency = 'daily' | 'monthly' | 'quarterly' | 'yearly';

export interface AiCommentaryConfig {
  enabled: boolean;
  frequency: AiCommentaryFrequency;
  historyPeriods?: number | null;
  timeField?: string | null;
  breakdownTop?: number;
  departments?: string[] | null;
  instruction?: string | null;
}

export const AI_COMMENTARY_FREQUENCIES: { value: AiCommentaryFrequency; label: string; history: { def: number; min: number; max: number; unit: string } }[] = [
  { value: 'daily', label: 'Ngày', history: { def: 30, min: 7, max: 90, unit: 'ngày' } },
  { value: 'monthly', label: 'Tháng', history: { def: 12, min: 3, max: 36, unit: 'tháng' } },
  { value: 'quarterly', label: 'Quý', history: { def: 8, min: 4, max: 20, unit: 'quý' } },
  { value: 'yearly', label: 'Năm', history: { def: 5, min: 2, max: 10, unit: 'năm' } },
];

export interface AiCommentaryImprovement {
  title: string;
  reason: string;
  action: string;
  priority: 'high' | 'medium' | 'low';
}

export interface AiCommentaryContent {
  headline: string;
  highlights: string[];
  risks: string[];
  improvements: AiCommentaryImprovement[];
  followUp?: string | null;
  trend?: 'up' | 'down' | 'flat' | 'mixed' | null;
}

export interface AiCommentary {
  id: string;
  widgetId: string;
  subTenantId?: string | null;
  departmentCode?: string | null;
  departmentLabel?: string | null;
  frequency: AiCommentaryFrequency;
  periodKey: string;
  periodLabel: string;
  periodFrom?: string | null;
  periodTo?: string | null;
  content?: AiCommentaryContent | null;
  markdown: string;
  providerCode?: string | null;
  model?: string | null;
  connectionLabel?: string | null;
  generatedAt: string;
  outdated: boolean;
}

export interface ViewerAiCommentary {
  departments: { code: string; label: string }[];
  department?: string | null;
  frequency?: AiCommentaryFrequency | null;
  items: AiCommentary[];
}

export interface AiCommentaryTarget {
  subTenantId?: string | null;
  departmentCode: string;
  departmentLabel: string;
  hasAi: boolean;
  connectionLabel?: string | null;
  providerCode?: string | null;
  model?: string | null;
}

export interface AiCommentaryTargets {
  enabled: boolean;
  frequency?: AiCommentaryFrequency | null;
  nextPeriodLabel?: string | null;
  targets: AiCommentaryTarget[];
  warnings: string[];
}

export interface AiCommentaryPreview {
  periodKey: string;
  periodLabel: string;
  departmentCode: string;
  content?: AiCommentaryContent | null;
  markdown: string;
  outputProblem?: string | null;
  providerCode: string;
  model: string;
  connectionLabel: string;
  promptTokens?: number | null;
  completionTokens?: number | null;
}

export type AiCommentaryTaskStatus =
  | 'pending' | 'running' | 'succeeded' | 'failed' | 'skipped_no_ai' | 'skipped_no_data' | 'expired' | 'cancelled';

export const AI_COMMENTARY_STATUS: Record<AiCommentaryTaskStatus, { label: string; color: string }> = {
  pending: { label: 'Chờ chạy', color: 'default' },
  running: { label: 'Đang chạy', color: 'processing' },
  succeeded: { label: 'Thành công', color: 'success' },
  failed: { label: 'Lỗi', color: 'error' },
  skipped_no_ai: { label: 'Chưa có Kết nối AI', color: 'warning' },
  skipped_no_data: { label: 'Không có dữ liệu', color: 'default' },
  expired: { label: 'Quá hạn', color: 'default' },
  cancelled: { label: 'Đã huỷ', color: 'default' },
};

export interface AiCommentaryTask {
  id: string;
  widgetId: string;
  widgetName?: string | null;
  subTenantId?: string | null;
  departmentCode: string;
  departmentLabel?: string | null;
  frequency: AiCommentaryFrequency;
  periodKey: string;
  status: AiCommentaryTaskStatus;
  attempts: number;
  nextAttemptAt: string;
  trigger: 'cron' | 'manual';
  commentaryId?: string | null;
  errorCode?: string | null;
  errorMessage?: string | null;
  promptTokens?: number | null;
  completionTokens?: number | null;
  durationMs?: number | null;
  createdAt: string;
  finishedAt?: string | null;
}
