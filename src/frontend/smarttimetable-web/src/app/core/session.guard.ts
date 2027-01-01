import { inject } from '@angular/core';
import { CanActivateFn, CanDeactivateFn, RedirectCommand, Router } from '@angular/router';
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

/** Keeps people out of pages they cannot use. The API refuses them in any case. */
export function requirePermission(permission: string): CanActivateFn {
  return () => inject(Session).can(permission) || inject(Router).parseUrl('/');
}

/** A page that may hold unsaved changes. */
export interface EditingPage {
  hasChanges(): boolean;
}

/** Asks before unsaved changes are lost, unless the session has ended anyway. */
export const confirmLeaving: CanDeactivateFn<EditingPage> = (page) =>
  inject(Session).stage() !== 'ready' ||
  !page.hasChanges() ||
  confirm('Bạn có thay đổi chưa lưu. Rời trang và bỏ các thay đổi này?');
