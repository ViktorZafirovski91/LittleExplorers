import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { SessionService } from './session.service';

const withToken = (req: HttpRequest<unknown>, token: string) => req.clone({ setHeaders: { Authorization: `Bearer ${token}` } });
const isAuthCall = (url: string) => url.endsWith('/auth/login') || url.endsWith('/auth/refresh');
const is401 = (e: unknown) => e instanceof HttpErrorResponse && e.status === 401;

/** Adds the bearer token; on 401 refreshes once and retries; if that fails the user is sent to sign-in. */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  if (isAuthCall(req.url)) return next(req);
  const session = inject(SessionService);
  const token = session.accessToken();
  return next(token ? withToken(req, token) : req).pipe(
    catchError((err: unknown) => {
      if (!is401(err)) return throwError(() => err);
      if (!session.hasRefreshToken()) {
        session.expire();
        return throwError(() => err);
      }
      return session.refresh(token).pipe(
        catchError((refreshErr: unknown) => {
          // Only a rejected refresh token ends the session; network or server trouble may pass, so keep the tokens.
          if (refreshErr instanceof HttpErrorResponse && (refreshErr.status === 400 || refreshErr.status === 401)) session.expire();
          return throwError(() => refreshErr);
        }),
        switchMap((fresh) => next(withToken(req, fresh))),
        catchError((retryErr: unknown) => {
          if (is401(retryErr)) session.expire();
          return throwError(() => retryErr);
        }),
      );
    }),
  );
};
