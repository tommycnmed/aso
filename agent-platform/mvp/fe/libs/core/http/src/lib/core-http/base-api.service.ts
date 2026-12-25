import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { map } from 'rxjs/operators';
import { PaginationResult } from '@fe/core-models';

export interface BackendEnvelope<T> {
  success: boolean;
  data: T;
  errors?: Array<{ errorCode?: number; fieldName?: string | null; description?: string | null }> | null;
}

export interface BackendPaged<T> {
  pageNumber: number;
  pageSize: number;
  totalPages: number;
  totalItems: number;
  data: T[];
  success: boolean;
}

@Injectable()
export abstract class BaseApiService {
  protected abstract readonly basePath: string;

  private readonly http = inject(HttpClient);

  protected get<T>(path: string, params?: Record<string, unknown> | HttpParams): Observable<T> {
    return this.http
      .get<BackendEnvelope<T> | T>(`${this.basePath}${path}`, { params: this.toHttpParams(params) })
      .pipe(map((res) => this.unwrap(res)));
  }

  protected getPaged<T>(
    path: string,
    params?: Record<string, unknown> | HttpParams,
  ): Observable<PaginationResult<T>> {
    return this.http
      .get<BackendPaged<T> | PaginationResult<T>>(`${this.basePath}${path}`, {
        params: this.toHttpParams(params),
      })
      .pipe(map((res) => this.unwrapPaged(res)));
  }

  protected post<T>(path: string, body?: unknown): Observable<T> {
    return this.http
      .post<BackendEnvelope<T> | T>(`${this.basePath}${path}`, body)
      .pipe(map((res) => this.unwrap(res)));
  }

  protected put<T>(path: string, body?: unknown): Observable<T> {
    return this.http
      .put<BackendEnvelope<T> | T>(`${this.basePath}${path}`, body)
      .pipe(map((res) => this.unwrap(res)));
  }

  protected patch<T>(path: string, body?: unknown): Observable<T> {
    return this.http
      .patch<BackendEnvelope<T> | T>(`${this.basePath}${path}`, body)
      .pipe(map((res) => this.unwrap(res)));
  }

  protected delete<T>(path: string): Observable<T> {
    return this.http
      .delete<BackendEnvelope<T> | T>(`${this.basePath}${path}`)
      .pipe(map((res) => this.unwrap(res)));
  }

  private unwrap<T>(res: BackendEnvelope<T> | T): T {
    if (this.isEnvelope(res)) {
      if (!res.success) {
        throw new Error(this.describeErrors(res.errors));
      }
      return res.data;
    }
    return res;
  }

  private unwrapPaged<T>(res: BackendPaged<T> | PaginationResult<T>): PaginationResult<T> {
    if (this.isBackendPaged(res)) {
      return {
        items: res.data,
        total: res.totalItems,
        page: res.pageNumber,
        pageSize: res.pageSize,
        totalPages: res.totalPages,
      };
    }
    return res;
  }

  private isEnvelope<T>(res: BackendEnvelope<T> | T): res is BackendEnvelope<T> {
    return (
      !!res &&
      typeof res === 'object' &&
      'success' in (res as object) &&
      'data' in (res as object)
    );
  }

  private isBackendPaged<T>(res: BackendPaged<T> | PaginationResult<T>): res is BackendPaged<T> {
    return (
      !!res &&
      typeof res === 'object' &&
      'data' in (res as object) &&
      'totalItems' in (res as object) &&
      'pageNumber' in (res as object)
    );
  }

  private describeErrors(errors?: BackendEnvelope<unknown>['errors']): string {
    return errors?.map((e) => e.description).filter(Boolean).join('; ') ?? 'Request failed';
  }

  private toHttpParams(params?: Record<string, unknown> | HttpParams): HttpParams | undefined {
    if (!params) return undefined;
    if (params instanceof HttpParams) return params;
    let hp = new HttpParams();
    for (const [key, value] of Object.entries(params)) {
      if (value !== undefined && value !== null && value !== '') {
        hp = hp.set(key, String(value));
      }
    }
    return hp;
  }
}