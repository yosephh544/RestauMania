import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService, ROLE_HOME } from './auth.service';
import { Role } from './models';

export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (auth.isAuthed()) return true;
  return router.createUrlTree(['/login'], { queryParams: { redirect: state.url } });
};

export const guestGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const user = auth.user();
  return user ? router.createUrlTree([ROLE_HOME[user.role]]) : true;
};

export const roleGuard: CanActivateFn = (route) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const user = auth.user();
  if (!user) return router.createUrlTree(['/login']);
  const roles = (route.data['roles'] as Role[] | undefined) ?? [];
  if (roles.length === 0 || roles.includes(user.role)) return true;
  return router.createUrlTree([ROLE_HOME[user.role]]);
};

/** Allows entry when the user holds any of `permissions` and all of `allPermissions`. */
export const permissionGuard: CanActivateFn = (route, state) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const user = auth.user();
  if (!user) return router.createUrlTree(['/login'], { queryParams: { redirect: state.url } });
  const permissions = (route.data['permissions'] as string[] | undefined) ?? [];
  const allPermissions = (route.data['allPermissions'] as string[] | undefined) ?? [];
  const anyGranted = permissions.length === 0 || permissions.some((permission) => auth.can(permission));
  const allGranted = allPermissions.every((permission) => auth.can(permission));
  if (anyGranted && allGranted) return true;
  return router.createUrlTree([fallbackAfterDenied(auth, state.url)]);
};

/** Never bounce back to the same guarded page when the role's home is no longer permitted. */
export function fallbackAfterDenied(auth: AuthService, deniedUrl: string): string {
  const home = auth.home();
  const current = deniedUrl.split(/[?#]/)[0];
  if (current === home) return '/profile';
  return home;
}

export const homeGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const user = auth.user();
  return user ? router.createUrlTree([ROLE_HOME[user.role]]) : router.createUrlTree(['/login']);
};
