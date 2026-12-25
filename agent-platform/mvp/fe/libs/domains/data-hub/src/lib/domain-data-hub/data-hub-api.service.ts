import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { map } from 'rxjs/operators';
import { BaseApiService } from '@fe/core-http';
import { PaginationResult } from '@fe/core-models';
import {
  BulkAssignMode,
  BulkAssignResult,
  ConnectorAuthUrlResult,
  Dataset,
  DatasetFacets,
  DatasetRecord,
  DeleteBatchResult,
  RawIngestBatch,
  SyncJob,
  SyncRunResult,
} from './models';

interface BackendDatasetDto {
  id: string;
  connectionId: string;
  code: string;
  name: string;
  kind: string;
  externalRef?: string | null;
  columns?: string[] | null;
  rowCount: number;
  lastSyncedAt?: string | null;
  lastSyncStatus: string;
  isEnabled: boolean;
  departmentCodes: string[];
}

function toDataset(dto: BackendDatasetDto): Dataset {
  return {
    id: dto.id,
    connectionId: dto.connectionId,
    code: dto.code,
    name: dto.name,
    kind: dto.kind,
    rowCount: dto.rowCount,
    lastSyncedAt: dto.lastSyncedAt ?? undefined,
    lastSyncStatus: dto.lastSyncStatus,
    departmentCodes: dto.departmentCodes ?? [],
  };
}

export interface DatasetListParams {
  connectionId?: string;
  departmentCode?: string;
  pageNumber?: number;
  pageSize?: number;
  search?: string;
  source?: string;
  dataType?: string;
  status?: string;
  syncedFrom?: string;
  syncedTo?: string;
  sortBy?: 'name' | 'rowCount' | 'lastSyncedAt';
  sortDesc?: boolean;
}

export interface SyncJobListParams {
  connectionId?: string;
  datasetId?: string;
  status?: string;
  pageNumber?: number;
  pageSize?: number;
}

@Injectable({ providedIn: 'root' })
export class DataHubApiService extends BaseApiService {
  protected readonly basePath = '';

  listDatasets(params: DatasetListParams = {}): Observable<PaginationResult<Dataset>> {
    return this.getPaged<BackendDatasetDto>('/api/data-hub/datasets', {
      connectionId: params.connectionId,
      departmentCode: params.departmentCode,
      pageNumber: params.pageNumber,
      pageSize: params.pageSize,
      search: params.search,
      source: params.source,
      dataType: params.dataType,
      status: params.status,
      syncedFrom: params.syncedFrom,
      syncedTo: params.syncedTo,
      sortBy: params.sortBy,
      sortDesc: params.sortDesc,
    }).pipe(map((res) => ({ ...res, items: res.items.map(toDataset) })));
  }

  getDatasetFacets(connectionId?: string): Observable<DatasetFacets> {
    return this.get<DatasetFacets>('/api/data-hub/datasets/facets', { connectionId });
  }

  listRecords(
    datasetId: string,
    params: { pageNumber?: number; pageSize?: number; search?: string; batchId?: string } = {},
  ): Observable<PaginationResult<DatasetRecord>> {
    return this.getPaged<DatasetRecord>(`/api/data-hub/datasets/${datasetId}/records`, {
      pageNumber: params.pageNumber,
      pageSize: params.pageSize,
      search: params.search,
      batchId: params.batchId,
    });
  }

  listBatches(
    datasetId: string,
    params: { pageNumber?: number; pageSize?: number } = {},
  ): Observable<PaginationResult<RawIngestBatch>> {
    return this.getPaged<RawIngestBatch>(`/api/data-hub/datasets/${datasetId}/batches`, {
      pageNumber: params.pageNumber,
      pageSize: params.pageSize,
    });
  }

  deleteBatch(datasetId: string, batchId: string): Observable<DeleteBatchResult> {
    return this.delete<DeleteBatchResult>(`/api/data-hub/datasets/${datasetId}/batches/${batchId}`);
  }

  deleteBatchRecord(datasetId: string, batchId: string, recordId: string): Observable<DeleteBatchResult> {
    return this.delete<DeleteBatchResult>(
      `/api/data-hub/datasets/${datasetId}/batches/${batchId}/records/${recordId}`,
    );
  }

  syncDataset(datasetId: string): Observable<SyncRunResult> {
    return this.post<SyncRunResult>(`/api/data-hub/datasets/${datasetId}/sync`);
  }

  setDatasetDepartments(datasetId: string, departmentCodes: string[]): Observable<Dataset> {
    return this.put<BackendDatasetDto>(`/api/data-hub/datasets/${datasetId}/departments`, {
      departmentCodes,
    }).pipe(map(toDataset));
  }

  bulkSetDatasetDepartments(
    datasetIds: string[],
    departmentCodes: string[],
    mode: BulkAssignMode,
  ): Observable<BulkAssignResult> {
    return this.put<BulkAssignResult>('/api/data-hub/datasets/departments', {
      datasetIds,
      departmentCodes,
      mode,
    });
  }

  listSyncJobs(params: SyncJobListParams = {}): Observable<PaginationResult<SyncJob>> {
    return this.getPaged<SyncJob>('/api/data-hub/sync-jobs', {
      connectionId: params.connectionId,
      datasetId: params.datasetId,
      status: params.status,
      pageNumber: params.pageNumber,
      pageSize: params.pageSize,
    });
  }

  getSyncJob(id: string): Observable<SyncJob> {
    return this.get<SyncJob>(`/api/data-hub/sync-jobs/${id}`);
  }

  getAuthUrl(connectorType: string, connectionId: string): Observable<ConnectorAuthUrlResult> {
    return this.get<ConnectorAuthUrlResult>(`/api/connectors/${connectorType}/auth-url`, {
      connectionId,
    });
  }
}
