import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseApiService } from '@fe/core-http';
import { PaginationResult } from '@fe/core-models';
import { Report, ReportListParams, ReportSendPayload, ReportUpsertPayload } from './models';

@Injectable({ providedIn: 'root' })
export class ReportApiService extends BaseApiService {
  protected readonly basePath = '';

  list(params: ReportListParams): Observable<PaginationResult<Report>> {
    return this.getPaged<Report>('/api/reports', {
      tab: params.tab ?? 'all',
      departmentCode: params.departmentCode ?? undefined,
      status: params.status ?? undefined,
      search: params.search ?? undefined,
      pageNumber: params.page ?? 1,
      pageSize: params.pageSize ?? 20,
    });
  }

  getById(id: string): Observable<Report> {
    return this.get<Report>(`/api/reports/${id}`);
  }

  create(payload: ReportUpsertPayload): Observable<Report> {
    return this.post<Report>('/api/reports', payload);
  }

  update(id: string, payload: ReportUpsertPayload): Observable<Report> {
    return this.put<Report>(`/api/reports/${id}`, payload);
  }

  remove(id: string): Observable<boolean> {
    return this.delete<boolean>(`/api/reports/${id}`);
  }

  send(id: string, payload: ReportSendPayload): Observable<Report> {
    return this.post<Report>(`/api/reports/${id}/shares`, payload);
  }

  approveShare(reportId: string, shareId: string, note?: string | null): Observable<Report> {
    return this.post<Report>(`/api/reports/${reportId}/shares/${shareId}/approve`, {
      note: note ?? null,
    });
  }

  rejectShare(reportId: string, shareId: string, reason: string): Observable<Report> {
    return this.post<Report>(`/api/reports/${reportId}/shares/${shareId}/reject`, { reason });
  }
}