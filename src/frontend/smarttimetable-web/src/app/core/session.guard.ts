import { inject } from '@angular/core';
import { CanActivateFn, RedirectCommand, Router } from '@angular/router';
import { Session, Stage } from './session';

const startPages: Record<Stage, string> = {
  setup: '/setup',
  'signed-out': '/login',
  'password-change': '/change-password',
  ready: '/',
};

/** Opens a page only in the given stages and otherwise goes to the page the person needs now. */
export function allowDuring(...stages: Stage[]): CanActivateFn {
  return async () => {
    const session = inject(Session);
    const router = inject(Router);
    try {
      await session.load();
    } catch {
      return new RedirectCommand(router.parseUrl('/unavailable'), { skipLocationChange: true });
    }
    return stages.includes(session.stage()) || router.parseUrl(startPages[session.stage()]);
  };
}
