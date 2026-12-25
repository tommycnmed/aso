export type SkillStatus = 'draft' | 'published' | 'archived';
export type CustomizationStatus = 'pending' | 'approved' | 'rejected';
export type SkillTargetType = 'tenant' | 'sub_tenant' | 'department' | 'user';
export type SkillScopeType = 'tenant' | 'sub_tenant' | 'department';

export interface SkillParameter {
  key: string;
  label: string;
  type: 'text' | 'number' | 'boolean';
  default: string | null;
  required: boolean;
}

export interface SkillListItem {
  id: string;
  code: string;
  name: string;
  description: string | null;
  status: SkillStatus;
  latestVersion: number;
  publishedVersion: number | null;
  assignmentCount: number;
  pendingCustomizations: number;
  lastModified: string | null;
}

export interface SkillVersionInfo {
  version: number;
  status: 'draft' | 'published';
  checksum: string;
  changelog: string | null;
  fileCount: number;
  publishedAt: string | null;
  created: string;
}

export interface SkillAssignment {
  id?: string | null;
  targetType: SkillTargetType;
  targetValue: string;
  enabled: boolean;
  pinnedVersion: number | null;
}

export interface SkillCustomization {
  id: string;
  skillId: string;
  scopeType: SkillScopeType;
  scopeValue: string;
  parameterValues: Record<string, string>;
  extraInstructions: string | null;
  status: CustomizationStatus;
  reviewedBy: string | null;
  reviewNote: string | null;
  lastModified: string | null;
}

export interface SkillDetail extends SkillListItem {
  versions: SkillVersionInfo[];
  parameters: SkillParameter[];
  assignments: SkillAssignment[];
  customizations: SkillCustomization[];
}

export interface SkillVersionContent {
  version: number;
  status: 'draft' | 'published';
  skillMd: string;
  files: Record<string, string>;
  parameters: SkillParameter[];
}

export interface SkillImportResult {
  skill: SkillDetail;
  version: number;
  createdSkill: boolean;
  replacedDraft: boolean;
  warnings: string[];
}

export interface SkillDiff {
  from: number;
  to: number;
  added: string[];
  removed: string[];
  modified: string[];
}

export interface MySkill {
  code: string;
  name: string;
  description: string;
  version: number;
  customized: boolean;
}

export interface MySkillContent extends MySkill {
  skillMd: string;
  files: string[];
  missingParameters: string[];
}

export const SKILL_STATUS_LABEL: Record<SkillStatus, string> = {
  draft: 'Nháp',
  published: 'Đang bật',
  archived: 'Đã tắt',
};

export const CUSTOMIZATION_STATUS_LABEL: Record<CustomizationStatus, string> = {
  pending: 'Chờ duyệt',
  approved: 'Đã duyệt',
  rejected: 'Từ chối',
};

export const TARGET_TYPE_LABEL: Record<SkillTargetType, string> = {
  tenant: 'Toàn công ty',
  sub_tenant: 'Công ty con',
  department: 'Phòng ban',
  user: 'Người dùng',
};

export function skillStatusColor(status: SkillStatus): string {
  return status === 'published' ? 'green' : status === 'archived' ? 'default' : 'orange';
}

export function customizationStatusColor(status: CustomizationStatus): string {
  return status === 'approved' ? 'green' : status === 'rejected' ? 'red' : 'orange';
}

export function hasEnabledAssignment(assignments: Pick<SkillAssignment, 'enabled'>[]): boolean {
  return assignments.some((a) => a.enabled);
}

export const ASSIGN_BEFORE_PUBLISH_HINT = 'Cần gán skill cho ít nhất một đối tượng (đang bật) ở tab "Gán skill" trước khi xuất bản.';

export function targetNeedsValue(type: SkillTargetType | SkillScopeType): boolean {
  return type !== 'tenant';
}
