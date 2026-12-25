export type UserRole = 'tenant_admin' | 'sub_tenant_admin' | 'department_manager' | 'member';

export interface User {
  id: string;
  tenantId: string;
  subTenantId?: string;
  username?: string;
  departmentCode?: string;
  email: string;
  fullName: string;
  role: UserRole;
  status: 'active' | 'inactive';
  createdAt: string;
}

export interface OrgNode {
  id: string;
  name: string;
  type: 'tenant' | 'sub_tenant' | 'department';
  children?: OrgNode[];
}

export const USER_ROLE_LABELS: Record<UserRole, string> = {
  tenant_admin: 'Quản trị tập đoàn',
  sub_tenant_admin: 'Quản trị công ty con',
  department_manager: 'Quản lý phòng ban',
  member: 'Thành viên',
};

export type OrgUnitType = 'tenant' | 'sub_tenant' | 'department';

export interface OrgTreeNode {
  id: string;
  name: string;
  code: string;
  type: OrgUnitType;
  subTenantId?: string | null;
  userCount: number;
  children: OrgTreeNode[];
}

export interface OrgProfile {
  id: string;
  name: string;
  code: string;
  plan: string;
  planExpiresAt?: string | null;
  status: string;
  defaultCurrency: string;
  timezone: string;
  shortName?: string | null;
  taxCode?: string | null;
  contactEmail?: string | null;
  contactPhone?: string | null;
  website?: string | null;
  address?: string | null;
  logoUrl?: string | null;
  description?: string | null;
  created: string;
}

export interface SubTenantDetail extends OrgProfile {
  inheritsFromTenant: boolean;
}

export interface OrgProfilePayload {
  name: string;
  shortName?: string | null;
  taxCode?: string | null;
  contactEmail?: string | null;
  contactPhone?: string | null;
  website?: string | null;
  address?: string | null;
  logoUrl?: string | null;
  description?: string | null;
  timezone?: string | null;
  defaultCurrency?: string | null;
}

export interface SubTenantPayload extends OrgProfilePayload {
  code?: string | null;
  status?: string;
  inheritsFromTenant?: boolean;
}

export interface OrgScope {
  type: OrgUnitType;
  subTenantId?: string | null;
  departmentCode?: string | null;
}