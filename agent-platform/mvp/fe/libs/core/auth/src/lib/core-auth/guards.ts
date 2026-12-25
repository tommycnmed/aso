import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Role } from '@fe/core-models';
import { AuthService } from './auth.service';

export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthService);
  if (auth.isAuthenticated()) return true;
  const router = inject(Router);
  return router.createUrlTree(['/login'], { queryParams: { redirect: state.url } });
};

export function roleGuard(allowed: Role[], fallback = '/forbidden'): CanActivateFn {
  return () => {
    const auth = inject(AuthService);
    if (allowed.some((r) => auth.hasRole(r))) return true;
    const router = inject(Router);
    return router.createUrlTree([fallback]);
  };
}

export function hasAnyRole(userRole: Role | undefined, allowed: Role[]): boolean {
  return !!userRole && allowed.includes(userRole);
}