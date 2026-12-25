import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { map } from 'rxjs/operators';
import { BackendEnvelope, BaseApiService } from '@fe/core-http';
import {
  MySkill,
  MySkillContent,
  SkillAssignment,
  SkillCustomization,
  SkillDetail,
  SkillDiff,
  SkillImportResult,
  SkillListItem,
  SkillScopeType,
  SkillStatus,
  SkillVersionContent,
} from './models';

export interface SaveCustomizationRequest {
  scopeType: SkillScopeType;
  scopeValue: string;
  parameterValues: Record<string, string>;
  extraInstructions: string | null;
}

@Injectable({ providedIn: 'root' })
export class SkillHubApiService extends BaseApiService {
  protected readonly basePath = '/api/skills';

  private readonly rawHttp = inject(HttpClient);

  list(): Observable<SkillListItem[]> {
    return this.get<SkillListItem[]>('');
  }

  detail(id: string): Observable<SkillDetail> {
    return this.get<SkillDetail>(`/${id}`);
  }

  importZip(file: File, skillId?: string, changelog?: string): Observable<SkillImportResult> {
    const params: Record<string, string> = {};
    if (skillId) params['skillId'] = skillId;
    if (changelog) params['changelog'] = changelog;
    return this.rawHttp
      .post<BackendEnvelope<SkillImportResult>>(`${this.basePath}/import`, file, {
        params,
        headers: new HttpHeaders({ 'Content-Type': 'application/zip' }),
      })
      .pipe(map((res) => unwrapEnvelope(res)));
  }

  version(id: string, version: number): Observable<SkillVersionContent> {
    return this.get<SkillVersionContent>(`/${id}/versions/${version}`);
  }

  diff(id: string, from: number, to: number): Observable<SkillDiff> {
    return this.get<SkillDiff>(`/${id}/diff`, { from, to });
  }

  publish(id: string, version: number): Observable<SkillDetail> {
    return this.post<SkillDetail>(`/${id}/versions/${version}/publish`);
  }

  setStatus(id: string, status: Exclude<SkillStatus, 'draft'>): Observable<SkillDetail> {
    return this.put<SkillDetail>(`/${id}/status`, { status });
  }

  remove(id: string): Observable<unknown> {
    return this.delete<unknown>(`/${id}`);
  }

  saveAssignments(id: string, assignments: SkillAssignment[]): Observable<SkillAssignment[]> {
    return this.put<SkillAssignment[]>(`/${id}/assignments`, { assignments });
  }

  saveCustomization(id: string, body: SaveCustomizationRequest): Observable<SkillCustomization> {
    return this.put<SkillCustomization>(`/${id}/customizations`, body);
  }

  reviewCustomization(customizationId: string, approve: boolean, note?: string): Observable<SkillCustomization> {
    return this.post<SkillCustomization>(`/customizations/${customizationId}/review`, { approve, note });
  }

  deleteCustomization(customizationId: string): Observable<unknown> {
    return this.delete<unknown>(`/customizations/${customizationId}`);
  }

  preview(id: string, departments: string[], subTenantId?: string): Observable<MySkillContent> {
    let params = new HttpParams();
    for (const department of departments) params = params.append('departments', department);
    if (subTenantId) params = params.set('subTenantId', subTenantId);
    return this.rawHttp
      .get<BackendEnvelope<MySkillContent>>(`${this.basePath}/${id}/preview`, { params })
      .pipe(map((res) => unwrapEnvelope(res)));
  }

  mine(): Observable<MySkill[]> {
    return this.get<MySkill[]>('/mine');
  }

  mineByCode(code: string): Observable<MySkillContent> {
    return this.get<MySkillContent>(`/mine/${encodeURIComponent(code)}`, { channel: 'web' });
  }

  exportMine(code: string): Observable<Blob> {
    return this.rawHttp.get(`${this.basePath}/mine/${encodeURIComponent(code)}/export`, { responseType: 'blob' });
  }
}

function unwrapEnvelope<T>(res: BackendEnvelope<T>): T {
  if (!res.success) {
    const message = (res.errors ?? [])
      .map((e) => e.description)
      .filter((d): d is string => !!d)
      .join(' ');
    throw new Error(message || 'Yêu cầu không thành công.');
  }
  return res.data;
}
