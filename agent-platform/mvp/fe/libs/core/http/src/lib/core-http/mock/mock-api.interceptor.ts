import {
  HttpErrorResponse,
  HttpEvent,
  HttpHandlerFn,
  HttpRequest,
  HttpResponse,
} from '@angular/common/http';
import { Observable, of, switchMap, throwError, timer } from 'rxjs';
import {
  buildMockRequest,
  matchMockEndpoint,
  MockHttpError,
} from './mock-registry';

export function mockApiInterceptor(
  req: HttpRequest<unknown>,
  next: HttpHandlerFn,
): Observable<HttpEvent<unknown>> {
  const endpoint = matchMockEndpoint(req.method, req.url);
  if (!endpoint) return next(req);

  const request = buildMockRequest(req.method, req.urlWithParams, req.body);
  const delayMs = req.method === 'GET' ? 300 : 250;

  return timer(delayMs).pipe(
    switchMap(() => {
      try {
        const data = endpoint.handler(request);
        return of(new HttpResponse({ status: 200, body: data }));
      } catch (err) {
        if (err instanceof MockHttpError) {
          return throwError(
            () =>
              new HttpErrorResponse({
                status: err.status,
                error: { code: err.code, message: err.message },
              }),
          );
        }
        return throwError(
          () =>
            new HttpErrorResponse({
              status: 500,
              error: { code: 'INTERNAL_ERROR', message: String(err) },
            }),
        );
      }
    }),
  );
}
