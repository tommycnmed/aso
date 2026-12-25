import { HttpHandlerFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { APP_ENVIRONMENT } from '@fe/core-config';
import { TenantContextService } from '@fe/core-tenant';

export function tenantContextInterceptor(req: HttpRequest<unknown>, next: HttpHandlerFn) {
  const env = inject(APP_ENVIRONMENT);
  if (!req.url.startsWith(env.apiBaseUrl)) return next(req);

  const context = inject(TenantContextService);
  let headers = req.headers;
  const tenantCode = context.activeTenantCode();
  const subTenantId = context.activeSubTenantId();
  if (tenantCode) headers = headers.set('X-Tenant-ID', tenantCode);
  if (subTenantId) headers = headers.set('X-Sub-Tenant-ID', subTenantId);
  return next(req.clone({ headers }));
}