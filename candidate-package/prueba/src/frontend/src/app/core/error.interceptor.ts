import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { catchError, throwError } from 'rxjs';
import { parseApiError } from './api-error';

/** Turns every failed HTTP call into an ApiError; callers decide between a field error and a notice. */
export const errorInterceptor: HttpInterceptorFn = (req, next) =>
  next(req).pipe(
    catchError((err: unknown) =>
      throwError(() => (err instanceof HttpErrorResponse ? parseApiError(err) : err)),
    ),
  );
