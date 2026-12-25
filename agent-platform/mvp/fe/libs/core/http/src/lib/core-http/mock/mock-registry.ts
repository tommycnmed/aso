import { HttpParams } from '@angular/common/http';

export interface MockRequest {
  method: string;
  url: string;
  urlWithParams: string;
  params: HttpParams;
  body: unknown;
}

export interface MockEndpoint {
  method: string;
  path: string;
  handler: (req: MockRequest) => unknown;
}

const endpoints: MockEndpoint[] = [];

export function registerMockEndpoint(
  method: string,
  path: string,
  handler: (req: MockRequest) => unknown,
): void {
  if (!endpoints.some((e) => e.method.toUpperCase() === method.toUpperCase() && e.path === path)) {
    endpoints.push({ method, path, handler });
  }
}

export function listMockEndpoints(): MockEndpoint[] {
  return endpoints;
}

function pathToRegex(path: string): RegExp {
  const escaped = path.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  const withParams = escaped.replace(/:[A-Za-z0-9_]+/g, '([^/]+)');
  return new RegExp(`^${withParams}$`);
}

export function pathParams(path: string, url: string): Record<string, string> {
  const pathParts = path.split('/');
  const urlParts = url.split('/');
  const params: Record<string, string> = {};
  pathParts.forEach((part, i) => {
    if (part.startsWith(':')) {
      params[part.slice(1)] = decodeURIComponent(urlParts[i] ?? '');
    }
  });
  return params;
}

export function matchMockEndpoint(method: string, url: string): MockEndpoint | undefined {
  const normalized = url.split('?')[0];
  return endpoints.find(
    (e) => e.method.toUpperCase() === method.toUpperCase() && pathToRegex(e.path).test(normalized),
  );
}

export function buildMockRequest(method: string, urlWithParams: string, body: unknown): MockRequest {
  const url = urlWithParams.split('?')[0];
  const query = urlWithParams.split('?')[1] ?? '';
  return {
    method,
    url,
    urlWithParams,
    params: new HttpParams({ fromString: query }),
    body,
  };
}

export class MockHttpError extends Error {
  constructor(
    message: string,
    public status = 400,
    public code = 'VALIDATION_ERROR',
  ) {
    super(message);
  }
}

export function mockPaginate<T>(
  items: T[],
  params: HttpParams,
  filter?: (item: T, search: string) => boolean,
): { items: T[]; total: number; page: number; pageSize: number; totalPages: number } {
  let list = [...items];
  const search = (params.get('search') ?? '').toLowerCase().trim();
  if (search && filter) list = list.filter((i) => filter(i, search));
  const sortBy = params.get('sortBy');
  const sortOrder = params.get('sortOrder') === 'desc' ? -1 : 1;
  if (sortBy) {
    list.sort((a, b) => {
      const av = (a as Record<string, unknown>)[sortBy];
      const bv = (b as Record<string, unknown>)[sortBy];
      if (typeof av === 'number' && typeof bv === 'number') return (av - bv) * sortOrder;
      return String(av ?? '').localeCompare(String(bv ?? '')) * sortOrder;
    });
  }
  const page = Number(params.get('page') ?? 1);
  const pageSize = Number(params.get('pageSize') ?? 10);
  const total = list.length;
  const start = (page - 1) * pageSize;
  const paged = list.slice(start, start + pageSize);
  return { items: paged, total, page, pageSize, totalPages: Math.ceil(total / pageSize) };
}

let sequence = 100;
export function nextMockId(prefix: string): string {
  sequence += 1;
  return `${prefix}-${sequence}`;
}

export function nowIso(): string {
  return new Date().toISOString();
}
