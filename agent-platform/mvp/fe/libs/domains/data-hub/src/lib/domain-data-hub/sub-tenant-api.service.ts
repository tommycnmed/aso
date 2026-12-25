import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { map } from 'rxjs/operators';
import { BaseApiService } from '@fe/core-http';

interface BackendSubTenantDto {
  id: string;
  name: string;
  code: string;
  status: string;
}

export interface SubTenantOption {
  id: string;
  name: string;
  code: string;
  status: string;
}

@Injectable({ providedIn: 'root' })
export class SubTenantApiService extends BaseApiService {
  protected readonly basePath = '';

  list(): Observable<SubTenantOption[]> {
    return this.getPaged<BackendSubTenantDto>('/api/sub-tenants', {
      pageNumber: 1,
      pageSize: 100,
    }).pipe(
      map((res) =>
        res.items.map((item) => ({
          id: item.id,
          name: item.name,
          code: item.code,
          status: item.status,
        })),
      ),
    );
  }
}
