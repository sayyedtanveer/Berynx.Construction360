import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, map, of, switchMap } from 'rxjs';
import { ApiClient } from '../api/api-client.service';
import { authGuard } from './auth.guard';

interface NavigationAccess {
  modules: string[];
  permissions: string[];
}

export const moduleAccessGuard: CanActivateFn = (route, state) => {
  const api = inject(ApiClient);
  const router = inject(Router);
  const module = String(route.data['module'] ?? '');
  const permission = String(route.data['permission'] ?? '');
  const alternate = String(route.data['alternatePermission'] ?? '');
  const additional = (route.data['additionalPermissions'] as string[] | undefined) ?? [];
  return authGuard(route, state).pipe(
    switchMap((authenticated) => authenticated === true
      ? api.get<NavigationAccess>('/m02/context').pipe(
          map((access) =>
            access.modules.includes(module) && (!permission || access.permissions.includes(permission)
              || (!!alternate && access.permissions.includes(alternate))) &&
              additional.every(code => access.permissions.includes(code))
              ? true
              : router.createUrlTree(['/'], { queryParams: { access: 'denied' } }),
          ),
          catchError(() => of(router.createUrlTree(['/'], { queryParams: { access: 'unavailable' } }))),
        )
      : of(authenticated)),
  );
};
