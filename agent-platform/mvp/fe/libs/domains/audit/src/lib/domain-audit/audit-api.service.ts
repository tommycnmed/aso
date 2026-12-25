import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { map } from 'rxjs/operators';
import { BaseApiService } from '@fe/core-http';
import { PaginationResult } from '@fe/core-models';
import { AuditLog, AuditLogDetail } from './models';

interface BackendAuditDto {
  id: string;
  tenantId?: string | null;
  subTenantId?: string | null;
  plane: string;
  actorType: string;
  actorId: string;
  actorName?: string | null;
  action: string;
  resourceType?: string | null;
  resourceId?: string | null;
  requestId?: string | null;
  result: string;
  errorMessage?: string | null;
  occurredAt: string;
}

interface BackendAuditDetailDto extends BackendAuditDto {
  ipAddress?: string | null;
  userAgent?: string | null;
  correlationId?: string | null;
  inputData?: Record<string, unknown> | null;
  outputData?: Record<string, unknown> | null;
  changes?: Record<string, unknown> | null;
  created?: string;
}

function toAuditLog(dto: BackendAuditDto): AuditLog {
  return {
    id: dto.id,
    tenantId: dto.tenantId ?? undefined,
    subTenantId: dto.subTenantId ?? undefined,
    actor: dto.actorName ?? dto.actorId,
    actorRole: dto.actorType,
    action: dto.action,
    target: [dto.resourceType, dto.resourceId].filter(Boolean).join(' / ') || dto.plane,
    result: dto.result === 'success' ? 'success' : 'failed',
    detail: dto.errorMessage ?? undefined,
    createdAt: dto.occurredAt,
  };
}

function toAuditDetail(dto: BackendAuditDetailDto): AuditLogDetail {
  return {
    ...toAuditLog(dto),
    plane: dto.plane,
    actorType: dto.actorType,
    actorId: dto.actorId,
    resourceType: dto.resourceType ?? undefined,
    resourceId: dto.resourceId ?? undefined,
    ipAddress: dto.ipAddress ?? undefined,
    userAgent: dto.userAgent ?? undefined,
    requestId: dto.requestId ?? undefined,
    correlationId: dto.correlationId ?? undefined,
    inputData: dto.inputData ?? undefined,
    outputData: dto.outputData ?? undefined,
    changes: dto.changes ?? undefined,
    occurredAt: dto.occurredAt,
  };
}

export interface AuditListParams {
  pageNumber?: number;
  pageSize?: number;
  action?: string;
  result?: string;
  search?: string;
}

@Injectable({ providedIn: 'root' })
export class AuditApiService extends BaseApiService {
  protected readonly basePath = '';

  listTenant(params: { pageNumber?: number; pageSize?: number; search?: string; result?: string }): Observable<PaginationResult<AuditLog>> {
    return this.list({ ...params });
  }

  getById(id: string): Observable<AuditLogDetail> {
    return this.get<BackendAuditDetailDto>(`/api/audit-logs/${id}`).pipe(map(toAuditDetail));
  }

  private list(params: AuditListParams): Observable<PaginationResult<AuditLog>> {
    return this.getPaged<BackendAuditDto>('/api/audit-logs', {
      pageNumber: params.pageNumber,
      pageSize: params.pageSize,
      action: params.action || undefined,
      result: params.result || undefined,
      search: params.search || undefined,
    }).pipe(map((res) => ({ ...res, items: res.items.map(toAuditLog) })));
  }
}