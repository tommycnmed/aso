import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { map } from 'rxjs/operators';
import { BaseApiService } from '@fe/core-http';
import { PaginationResult } from '@fe/core-models';
import { User, UserRole } from './models';

interface BackendUserDto {
  id: string;
  tenantId: string;
  subTenantId?: string | null;
  externalUserId?: string | null;
  email: string;
  fullName: string;
  role: string;
  departmentCode?: string | null;
  isActive: boolean;
  created: string;
}

interface BackendSubTenantDto {
  id: string;
  tenantId: string;
  name: string;
  code: string;
  status: string;
  created: string;
}

const BACKEND_ROLE_MAP: Record<string, UserRole> = {
  TenantAdmin: 'tenant_admin',
  SubTenantAdmin: 'sub_tenant_admin',
  DepartmentManager: 'department_manager',
  Member: 'member',
};

const FE_ROLE_TO_BACKEND: Record<UserRole, string> = {
  tenant_admin: 'TenantAdmin',
  sub_tenant_admin: 'SubTenantAdmin',
  department_manager: 'DepartmentManager',
  member: 'Member',
};

function toUser(dto: BackendUserDto): User {
  return {
    id: dto.id,
    tenantId: dto.tenantId,
    subTenantId: dto.subTenantId ?? undefined,
    username: dto.externalUserId ?? undefined,
    departmentCode: dto.departmentCode ?? undefined,
    email: dto.email,
    fullName: dto.fullName,
    role: BACKEND_ROLE_MAP[dto.role] ?? 'member',
    status: dto.isActive ? 'active' : 'inactive',
    createdAt: dto.created,
  };
}

export interface CreateUserPayload {
  username?: string;
  email: string;
  fullName: string;
  role: UserRole;
  subTenantId?: string;
  departmentCode?: string;
}

export interface UpdateUserPayload {
  email: string;
  fullName: string;
  role: UserRole;
  subTenantId?: string | null;
  departmentCode?: string | null;
  isActive?: boolean;
}

export interface CreatedUser {
  id: string;
  email: string;
  username?: string;
  temporaryPassword?: string;
  inviteEmailSent: boolean;
  accountAlreadyExisted: boolean;
}

@Injectable({ providedIn: 'root' })
export class UserApiService extends BaseApiService {
  protected readonly basePath = '';

  listUsers(params: {
    pageNumber?: number;
    pageSize?: number;
    search?: string;
    departmentCode?: string;
    subTenantId?: string;
  }): Observable<PaginationResult<User>> {
    return this.getPaged<BackendUserDto>('/api/users', {
      pageNumber: params.pageNumber,
      pageSize: params.pageSize,
      search: params.search || undefined,
      departmentCode: params.departmentCode || undefined,
      subTenantId: params.subTenantId || undefined,
    }).pipe(map((res) => ({ ...res, items: res.items.map(toUser) })));
  }

  createUser(body: CreateUserPayload): Observable<CreatedUser> {
    return this.post<CreatedUser>('/api/users', {
      username: body.username || undefined,
      email: body.email,
      fullName: body.fullName,
      role: FE_ROLE_TO_BACKEND[body.role],
      subTenantId: body.subTenantId || undefined,
      departmentCode: body.departmentCode || undefined,
    });
  }

  updateUser(id: string, body: UpdateUserPayload): Observable<boolean> {
    return this.put<boolean>(`/api/users/${id}`, {
      email: body.email,
      fullName: body.fullName,
      role: FE_ROLE_TO_BACKEND[body.role],
      subTenantId: body.subTenantId ?? null,
      departmentCode: body.departmentCode || null,
      isActive: body.isActive,
    });
  }

  deleteUser(id: string): Observable<boolean> {
    return this.delete<boolean>(`/api/users/${id}`);
  }
}