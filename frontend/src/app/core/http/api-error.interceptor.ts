import {
  HttpContextToken,
  HttpErrorResponse,
  HttpInterceptorFn,
} from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { HttpErrorService } from './http-error.service';

export const HANDLE_READ_ERROR_LOCALLY = new HttpContextToken(() => false);

interface ProblemDetailsResponse {
  detail?: string;
  title?: string;
  traceId?: string;
  extensions?: { traceId?: string };
  errors?: Record<string, string[]>;
}

export function firstValidationMessage(problem: ProblemDetailsResponse | null): string | undefined {
  return Object.values(problem?.errors ?? {}).flat()
    .find(issue => typeof issue === 'string' && issue.trim());
}

export const apiErrorInterceptor: HttpInterceptorFn = (request, next) => {
  const errors = inject(HttpErrorService);

  return next(request).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse) {
        const problem = error.error as ProblemDetailsResponse | null;
        const explanation = firstValidationMessage(problem);
        const isRead = request.method === 'GET' || request.method === 'HEAD';
        const message =
          error.status === 0
            ? isRead
              ? 'The service could not be reached. Check your connection and try again.'
              : 'The connection was interrupted. Check whether the change was recorded before retrying.'
            : explanation ?? problem?.detail ??
              problem?.title ??
              'The request could not be completed.';

        if (error.status !== 401 && !(isRead && request.context.get(HANDLE_READ_ERROR_LOCALLY))) {
          errors.report({
            message,
            traceId: problem?.traceId ?? problem?.extensions?.traceId,
          });
        }
      }

      return throwError(() => error);
    }),
  );
};
