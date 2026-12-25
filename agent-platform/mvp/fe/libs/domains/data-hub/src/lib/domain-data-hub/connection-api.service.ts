import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { map } from 'rxjs/operators';
import { BaseApiService } from '@fe/core-http';
import { PaginationResult } from '@fe/core-models';
import {
  Connection,
  ConnectionPreview,
  ConnectionRequestLog,
  ConnectionStatus,
  DataSourceType,
  SyncRunResult,
  scheduleLabel,
} from './models';

interface BackendConnectionDto {
  id: string;
  subTenantId?: string | null;
  name: string;
  connectorType: string;
  credentialRef: string;
  sourceToken?: string | null;
  includeSheets?: boolean | null;
  externalAccountName?: string | null;
  hasToken: boolean;
  scopes?: string[] | null;
  syncEnabled: boolean;
  syncFrequencyMinutes: number;
  lastSyncAt?: string | null;
  lastSyncStatus: string;
  healthStatus: string;
  lastHealthCheckAt?: string | null;
  created: string;
}

export interface ConnectionCreateBody {
  name: string;
  type: DataSourceType;
  subTenantId?: string;
  syncFrequencyMinutes?: number;
  sourceToken?: string;
  includeSheets?: boolean;
}

export interface ConnectionUpdateBody {
  name: string;
  connectorType: string;
  credentialRef: string;
  subTenantId?: string | null;
  sourceToken?: string | null;
  includeSheets?: boolean | null;
  scopes?: string[] | null;
  syncEnabled: boolean;
  syncFrequencyMinutes: number;
}

function toType(connectorType: string): DataSourceType {
  if (connectorType.startsWith('tiktok')) return 'tiktok';
  if (connectorType.startsWith('lark')) return 'lark';
  return 'custom';
}

function toStatus(dto: BackendConnectionDto): ConnectionStatus {
  if (!dto.hasToken) return 'not_connected';
  if (!dto.syncEnabled) return 'paused';
  switch (dto.healthStatus) {
    case 'healthy':
      return 'connected';
    case 'degraded':
      return 'syncing';
    case 'unhealthy':
      return 'error';
    default:
      return 'connected';
  }
}

function toConnection(dto: BackendConnectionDto): Connection {
  return {
    id: dto.id,
    subTenantId: dto.subTenantId ?? undefined,
    name: dto.name,
    type: toType(dto.connectorType),
    connectorType: dto.connectorType,
    credentialRef: dto.credentialRef,
    sourceToken: dto.sourceToken ?? undefined,
    includeSheets: dto.includeSheets ?? undefined,
    scopes: dto.scopes ?? undefined,
    externalAccountName: dto.externalAccountName ?? undefined,
    status: toStatus(dto),
    syncEnabled: dto.syncEnabled,
    syncFrequencyMinutes: dto.syncFrequencyMinutes,
    scheduleLabel: scheduleLabel(dto.syncFrequencyMinutes, dto.syncEnabled),
    hasToken: dto.hasToken,
    lastSyncAt: dto.lastSyncAt ?? undefined,
    lastSyncStatus: dto.lastSyncStatus,
    healthStatus: dto.healthStatus,
    createdAt: dto.created,
  };
}

@Injectable({ providedIn: 'root' })
export class ConnectionApiService extends BaseApiService {
  protected readonly basePath = '';

  list(params: { pageNumber?: number; pageSize?: number; connectorType?: string } = {}): Observable<
    PaginationResult<Connection>
  > {
    return this.getPaged<BackendConnectionDto>('/api/connections', {
      pageNumber: params.pageNumber,
      pageSize: params.pageSize,
      connectorType: params.connectorType,
    }).pipe(map((res) => ({ ...res, items: res.items.map(toConnection) })));
  }

  create(body: ConnectionCreateBody): Observable<string> {
    return this.post<string>('/api/connections', {
      name: body.name,
      subTenantId: body.subTenantId || undefined,
      connectorType: body.type === 'lark' ? 'lark_base' : 'tiktok_shop',
      credentialRef: 'local/tenant/connection',
      sourceToken: body.sourceToken || undefined,
      includeSheets: body.includeSheets,
      syncEnabled: false,
      syncFrequencyMinutes: body.syncFrequencyMinutes ?? 360,
    });
  }

  update(id: string, body: ConnectionUpdateBody): Observable<boolean> {
    return this.put<boolean>(`/api/connections/${id}`, body);
  }

  test(id: string): Observable<{ success: boolean; message: string }> {
    return this.post<{ success: boolean; message: string }>(`/api/connections/${id}/test`);
  }

  runSync(id: string, datasetIds?: string[]): Observable<SyncRunResult> {
    return this.post<SyncRunResult>(
      `/api/connections/${id}/sync`,
      datasetIds?.length ? { datasetIds } : {},
    );
  }

  setStatus(id: string, status: ConnectionStatus): Observable<Connection> {
    return this.patch<BackendConnectionDto>(`/api/connections/${id}/status`, { status }).pipe(
      map(toConnection),
    );
  }

  disconnect(id: string): Observable<Connection> {
    return this.post<BackendConnectionDto>(`/api/connections/${id}/disconnect`).pipe(
      map(toConnection),
    );
  }

  preview(id: string): Observable<ConnectionPreview> {
    return this.post<ConnectionPreview>(`/api/connections/${id}/preview`);
  }

  requestLogs(id: string, limit = 200): Observable<ConnectionRequestLog[]> {
    return this.get<ConnectionRequestLog[]>(`/api/connections/${id}/request-logs`, { limit });
  }

  remove(id: string): Observable<boolean> {
    return this.delete<boolean>(`/api/connections/${id}`);
  }
}
