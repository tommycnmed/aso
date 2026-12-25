import { HttpHandlerFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { OAuthService } from 'angular-oauth2-oidc';
import { APP_ENVIRONMENT } from '@fe/core-config';

const TOKEN_KEY = 'access_token';

export function authInterceptor(req: HttpRequest<unknown>, next: HttpHandlerFn) {
  const env = inject(APP_ENVIRONMENT);

  if (!req.url.startsWith(env.apiBaseUrl) || req.url.startsWith('/api/auth')) {
    return next(req);
  }

  let token: string | null = null;

  if (!env.useMock) {
    token = inject(OAuthService).getAccessToken() ?? null;
  } else {
    token = localStorage.getItem(TOKEN_KEY);
  }

  let headers = req.headers;
  if (token) {
    headers = headers.set('Authorization', `Bearer ${token}`);
  }

  return headers === req.headers ? next(req) : next(req.clone({ headers }));
}
