import { inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ApiClient } from '../../core/api/api-client.service';

export function contextualMasterAccess() {
  const allowed = signal(false);
  inject(ApiClient).get<{ modules?: string[]; permissions?: string[] }>('/m02/context')
    .pipe(takeUntilDestroyed())
    .subscribe({
      next: access => allowed.set(
        access?.modules?.includes('M03') === true && access.permissions?.includes('masters.create') === true,
      ),
      error: () => allowed.set(false),
    });
  return allowed.asReadonly();
}
