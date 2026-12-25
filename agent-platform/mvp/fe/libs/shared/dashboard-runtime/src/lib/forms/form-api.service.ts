import { HttpClient, HttpHeaders } from '@angular/common/http';
import { inject, Injectable, InjectionToken } from '@angular/core';
import { map, Observable } from 'rxjs';
import { BaseApiService } from '@fe/core-http';
import { FormFileValue, FormSubmitResult, PublicForm } from './form-models';

export interface FormOptionItem {
  value: string;
  label: string;
}

export interface FormSubmitBody {
  mode: 'create' | 'update';
  recordId?: string | null;
  values: Record<string, unknown>;
  sourceDashboard?: string | null;
}

export abstract class FormApi {
  abstract getForm(code: string, mode?: 'create' | 'update', recordId?: string | null): Observable<PublicForm>;
  abstract submit(code: string, body: FormSubmitBody, idempotencyKey: string): Observable<FormSubmitResult>;
  abstract fieldOptions(code: string, fieldKey: string, search: string): Observable<FormOptionItem[]>;
  abstract uploadFile(code: string, fieldKey: string, file: File): Observable<FormFileValue>;
  abstract downloadFile(code: string, file: FormFileValue): Observable<Blob>;
}

export const FORM_API = new InjectionToken<FormApi>('FORM_API');

@Injectable({ providedIn: 'root' })
export class FormApiService extends BaseApiService implements FormApi {
  protected readonly basePath = '';
  private readonly httpClient = inject(HttpClient);

  getForm(code: string, mode: 'create' | 'update' = 'create', recordId?: string | null): Observable<PublicForm> {
    return this.get<PublicForm>(`/api/forms/${encodeURIComponent(code)}`, { mode, ...(recordId ? { recordId } : {}) });
  }

  submit(code: string, body: FormSubmitBody, idempotencyKey: string): Observable<FormSubmitResult> {
    return this.httpClient
      .post<{ success: boolean; data: FormSubmitResult }>(`/api/forms/${encodeURIComponent(code)}/submissions`, body, {
        headers: new HttpHeaders({ 'Idempotency-Key': idempotencyKey }),
      })
      .pipe(map((res) => res.data));
  }

  fieldOptions(code: string, fieldKey: string, search: string): Observable<FormOptionItem[]> {
    return this.get<FormOptionItem[]>(`/api/forms/${encodeURIComponent(code)}/fields/${encodeURIComponent(fieldKey)}/options`, search ? { search } : undefined);
  }

  uploadFile(code: string, fieldKey: string, file: File): Observable<FormFileValue> {
    const body = new FormData();
    body.append('file', file, file.name);
    body.append('field', fieldKey);
    return this.post<FormFileValue>(`/api/forms/${encodeURIComponent(code)}/files`, body);
  }

  downloadFile(code: string, file: FormFileValue): Observable<Blob> {
    return this.httpClient.get(`/api/forms/${encodeURIComponent(code)}/files/${file.id}`, { params: { name: file.name }, responseType: 'blob' });
  }
}

export function newIdempotencyKey(): string {
  if (typeof crypto !== 'undefined' && 'randomUUID' in crypto) return crypto.randomUUID();
  return `k${Date.now().toString(36)}${Math.random().toString(36).slice(2, 12)}`;
}
