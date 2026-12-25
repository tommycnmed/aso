import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { map } from 'rxjs/operators';
import { BaseApiService } from '@fe/core-http';
import { PaginationResult } from '@fe/core-models';
import {
  OrgProfile,
  OrgProfilePayload,
  OrgTreeNode,
  SubTenantDetail,
  SubTenantPayload,
} from './models';

interface BackendOrgTreeNode {
  id: string;
  name: string;
  code: string;
  type: string;
  subTenantId?: string | null;
  userCount: number;
  children?: BackendOrgTreeNode[] | null;
}

interface BackendOrgProfileDto {
  id: string;
  name: string;
  code: string;
  plan?: string | null;
  planExpiresAt?: string | null;
  status?: string | null;
  defaultCurrency?: string | null;
  timezone?: string | null;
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

interface BackendSubTenantDto extends BackendOrgProfileDto {
  inheritsFromTenant?: boolean;
  overrideConfig?: Record<string, unknown> | null;
}

function toOrgTreeNode(dto: BackendOrgTreeNode): OrgTreeNode {
  return {
    id: dto.id,
    name: dto.name,
    code: dto.code,
    type: (dto.type as OrgTreeNode['type']) ?? 'department',
    subTenantId: dto.subTenantId ?? null,
    userCount: dto.userCount ?? 0,
    children: (dto.children ?? []).map(toOrgTreeNode),
  };
}

function toProfile(dto: BackendOrgProfileDto): OrgProfile {
  return {
    id: dto.id,
    name: dto.name,
    code: dto.code,
    plan: dto.plan ?? '',
    planExpiresAt: dto.planExpiresAt ?? null,
    status: dto.status ?? 'Active',
    defaultCurrency: dto.defaultCurrency ?? 'VND',
    timezone: dto.timezone ?? 'Asia/Ho_Chi_Minh',
    shortName: dto.shortName ?? null,
    taxCode: dto.taxCode ?? null,
    contactEmail: dto.contactEmail ?? null,
    contactPhone: dto.contactPhone ?? null,
    website: dto.website ?? null,
    address: dto.address ?? null,
    logoUrl: dto.logoUrl ?? null,
    description: dto.description ?? null,
    created: dto.created,
  };
}

function toSubTenant(dto: BackendSubTenantDto): SubTenantDetail {
  return {
    ...toProfile(dto),
    inheritsFromTenant: dto.inheritsFromTenant ?? true,
  };
}

function toPayloadBody(body: OrgProfilePayload): Record<string, unknown> {
  const out: Record<string, unknown> = { name: body.name.trim() };
  for (const key of [
    'shortName',
    'taxCode',
    'contactEmail',
    'contactPhone',
    'website',
    'address',
    'logoUrl',
    'description',
    'timezone',
    'defaultCurrency',
  ] as const) {
    const value = body[key];
    out[key] = typeof value === 'string' && value.trim() ? value.trim() : null;
  }
  return out;
}

@Injectable({ providedIn: 'root' })
export class OrgApiService extends BaseApiService {
  protected readonly basePath = '';

  tree(): Observable<OrgTreeNode> {
    return this.get<BackendOrgTreeNode>('/api/organization/tree').pipe(map(toOrgTreeNode));
  }

  getTenantProfile(): Observable<OrgProfile> {
    return this.get<BackendOrgProfileDto>('/api/organization/tenant').pipe(map(toProfile));
  }

  updateTenantProfile(body: OrgProfilePayload): Observable<boolean> {
    return this.put<boolean>('/api/organization/tenant', toPayloadBody(body));
  }

  listSubTenants(params: {
    pageNumber?: number;
    pageSize?: number;
    status?: string;
  } = {}): Observable<PaginationResult<SubTenantDetail>> {
    return this.getPaged<BackendSubTenantDto>('/api/sub-tenants', {
      pageNumber: params.pageNumber ?? 1,
      pageSize: params.pageSize ?? 100,
      status: params.status || undefined,
    }).pipe(map((res) => ({ ...res, items: res.items.map(toSubTenant) })));
  }

  getSubTenant(id: string): Observable<SubTenantDetail> {
    return this.get<BackendSubTenantDto>(`/api/sub-tenants/${id}`).pipe(map(toSubTenant));
  }

  createSubTenant(body: SubTenantPayload): Observable<string> {
    return this.post<string>('/api/sub-tenants', this.toSubTenantBody(body));
  }

  updateSubTenant(id: string, body: SubTenantPayload): Observable<boolean> {
    return this.put<boolean>(`/api/sub-tenants/${id}`, this.toSubTenantBody(body));
  }

  deleteSubTenant(id: string): Observable<boolean> {
    return this.delete<boolean>(`/api/sub-tenants/${id}`);
  }

  private toSubTenantBody(body: SubTenantPayload): Record<string, unknown> {
    return {
      ...toPayloadBody(body),
      code: body.code?.trim() ?? null,
      status: body.status ?? 'Active',
      inheritsFromTenant: body.inheritsFromTenant ?? true,
    };
  }
}
