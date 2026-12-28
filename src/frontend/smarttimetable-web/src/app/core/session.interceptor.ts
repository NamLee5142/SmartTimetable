import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { tap } from 'rxjs';
import { Session } from './session';

// Here 401 is an ordinary answer: a wrong password, or nobody is signed in yet
const expected = ['/api/auth/login', '/api/auth/me'];

/** Goes to the login page when the API reports that the session has ended. */
export const sessionInterceptor: HttpInterceptorFn = (request, next) => {
  const session = inject(Session);
  const router = inject(Router);
  return next(request).pipe(
    tap({
      error: (error: unknown) => {
        if (
          error instanceof HttpErrorResponse &&
          error.status === 401 &&
          !expected.includes(request.url)
        ) {
          session.expire();
          void router.navigateByUrl('/login');
        }
      },
    }),
  );
};
