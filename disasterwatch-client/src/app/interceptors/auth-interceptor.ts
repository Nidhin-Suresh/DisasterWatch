import { inject } from '@angular/core';

import {
  HttpInterceptorFn,
  HttpErrorResponse
} from '@angular/common/http';

import {
  catchError,
  switchMap,
  throwError,
  from
} from 'rxjs';

import { Auth } from '../services/auth';

export const authInterceptor: HttpInterceptorFn = (
  request,
  next
) => {

  const auth = inject(Auth);

  const apiBaseUrl =
    'http://localhost:5273/api/';

  // Never send authentication tokens
  // to external services.

  if (!request.url.startsWith(apiBaseUrl)) {
    return next(request);
  }

  const publicAuthEndpoints = [
    'auth/login',
    'auth/register',
    'auth/verify-email',
    'auth/resend-verification',
    'auth/forgot-password',
    'auth/reset-password',
    'auth/google-login',
    'auth/refresh',
    'auth/logout'
  ];

  const endpoint = request.url
    .substring(apiBaseUrl.length)
    .split('?')[0]
    .replace(/\/+$/, '')
    .toLowerCase();

  if (publicAuthEndpoints.includes(endpoint)) {
    return next(request);
  }

  return from(
    auth.ensureAccessToken()
  ).pipe(

    switchMap(token => {

      const authenticatedRequest = token
        ? request.clone({
            setHeaders: {
              Authorization: `Bearer ${token}`
            }
          })
        : request;

      return next(authenticatedRequest).pipe(

        catchError((error: HttpErrorResponse) => {

          if (
            error.status !== 401 ||
            !token ||
            !auth.currentUser() ||
            auth.loggingOut()
          ) {

            return throwError(() => error);

          }

          const originalUserId =
            auth.currentUser()?.id;

          const currentToken =
            auth.getAccessToken();

          // Another request may have already
          // refreshed the access token.

          const renewal =
            currentToken && currentToken !== token
              ? Promise.resolve(currentToken)
              : auth.refreshAccessToken();

          return from(renewal).pipe(

            switchMap(newToken => {

              if (
                !newToken ||
                auth.loggingOut() ||
                auth.currentUser()?.id !== originalUserId
              ) {

                return throwError(() => error);

              }

              // Retry the original request once.

              const retryRequest = request.clone({
                setHeaders: {
                  Authorization: `Bearer ${newToken}`
                }
              });

              return next(retryRequest);

            })

          );

        })

      );

    })

  );

};