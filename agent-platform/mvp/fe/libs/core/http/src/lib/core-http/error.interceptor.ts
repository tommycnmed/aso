import { HttpErrorResponse, HttpEvent, HttpHandlerFn, HttpRequest } from '@angular/common/http';
import { catchError, Observable, throwError } from 'rxjs';

function backendDescription(body: unknown): string | null {
  if (!body || typeof body !== 'object') return null;
  const errors = (body as { errors?: Array<{ description?: string | null }> | null }).errors;
  const description = errors?.find((e) => !!e?.description)?.description;
  return description?.trim() ? description : null;
}

function backendErrorCode(body: unknown): number | null {
  if (!body || typeof body !== 'object') return null;
  const errors = (body as { errors?: Array<{ errorCode?: number | null }> | null }).errors;
  return errors?.find((e) => typeof e?.errorCode === 'number')?.errorCode ?? null;
}

export interface ApiError extends Error {
  status?: number;
  errorCode?: number | null;
  errors?: { errorCode?: number | null; fieldName?: string | null; description?: string | null }[];
}

export function apiErrorOf(err: unknown): ApiError | null {
  return err instanceof Error ? (err as ApiError) : null;
}

export function errorInterceptor(
  req: HttpRequest<unknown>,
  next: HttpHandlerFn,
): Observable<HttpEvent<unknown>> {
  return next(req).pipe(
    catchError((err: unknown) => {
      if (err instanceof HttpErrorResponse) {
        console.error(`[HTTP ${err.status}] ${req.method} ${req.url}`, err.error);
        const description = backendDescription(err.error);
        if (description) {
          const errors = (err.error as { errors?: ApiError['errors'] }).errors ?? [];
          const error: ApiError = Object.assign(new Error(description), { status: err.status, errorCode: backendErrorCode(err.error), errors });
          return throwError(() => error);
        }
      }
      return throwError(() => err);
    }),
  );
}
