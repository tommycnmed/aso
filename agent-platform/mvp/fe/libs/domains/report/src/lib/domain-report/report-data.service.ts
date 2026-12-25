import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseApiService } from '@fe/core-http';
import { ReportDashboardData } from './report-blocks';

@Injectable({ providedIn: 'root' })
export class ReportDataService extends BaseApiService {
  protected readonly basePath = '';

  overview(params: { period?: string; subTenantId?: string | null }): Observable<ReportDashboardData> {
    return this.get<ReportDashboardData>('/api/dashboard/overview', {
      period: params.period ?? '30d',
      subTenantId: params.subTenantId ?? undefined,
    });
  }
}
