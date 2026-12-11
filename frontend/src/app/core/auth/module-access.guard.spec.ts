import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { firstValueFrom, Observable, of, Subject, throwError } from 'rxjs';
import { vi } from 'vitest';
import { ApiClient } from '../api/api-client.service';
import { AuthSessionService } from './auth-session.service';
import { moduleAccessGuard } from './module-access.guard';

describe('moduleAccessGuard', () => {
  const auth = { isAuthenticated: vi.fn<() => Observable<boolean>>() };
  const route = {
    data: { module: 'M10', permission: 'm10.invoices.view' },
  } as unknown as ActivatedRouteSnapshot;

  beforeEach(() => {
    auth.isAuthenticated.mockReturnValue(of(true));
    TestBed.configureTestingModule({
      providers: [{ provide: AuthSessionService, useValue: auth }],
    });
  });

  it('waits for session restoration before requesting module access on a direct link', async () => {
    const restored = new Subject<boolean>();
    auth.isAuthenticated.mockReturnValue(restored);
    const api = { get: vi.fn(() => of({ modules: ['M10'], permissions: ['m10.invoices.view'] })) };
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    });
    const result = firstValueFrom(TestBed.runInInjectionContext(
      () => moduleAccessGuard(route, { url: '/m10/invoices' } as RouterStateSnapshot),
    ) as Observable<boolean | UrlTree>);

    expect(api.get).not.toHaveBeenCalled();
    restored.next(true);
    expect(await result).toBe(true);
    expect(api.get).toHaveBeenCalledWith('/m02/context');
  });

  it('allows a route only when both the licensed module and view permission are present', async () => {
    const api = {
      get: vi.fn(() => of({
        modules: ['M10', 'M11', 'M12'],
        permissions: ['m10.invoices.view', 'm11.receipts.view', 'm12.reports.view'],
      })),
    };
    await TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();

    const result = await firstValueFrom(TestBed.runInInjectionContext(
      () => moduleAccessGuard(route, {} as RouterStateSnapshot),
    ) as Observable<boolean | UrlTree>);

    expect(result).toBe(true);
    expect(api.get).toHaveBeenCalledWith('/m02/context');
  });

  it('redirects when the module is unlicensed or the view permission is absent', async () => {
    const api = { get: vi.fn(() => of({ modules: ['M10'], permissions: [] })) };
    await TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const router = TestBed.inject(Router);

    const result = await firstValueFrom(TestBed.runInInjectionContext(
      () => moduleAccessGuard(route, {} as RouterStateSnapshot),
    ) as Observable<boolean | UrlTree>);

    expect(result).toBeInstanceOf(UrlTree);
    expect(router.serializeUrl(result as UrlTree)).toContain('access=denied');
  });

  it.each([true, false])('checks the entitlement for a module-only route (%s)', async (entitled) => {
    const api = { get: vi.fn(() => of({ modules: entitled ? ['M03'] : [], permissions: [] })) };
    await TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();

    const mastersRoute = { data: { module: 'M03' } } as unknown as ActivatedRouteSnapshot;
    const result = await firstValueFrom(TestBed.runInInjectionContext(
      () => moduleAccessGuard(mastersRoute, {} as RouterStateSnapshot),
    ) as Observable<boolean | UrlTree>);

    if (entitled) expect(result).toBe(true);
    else expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toContain('access=denied');
  });

  it('fails closed when the server access contract is unavailable', async () => {
    const api = { get: vi.fn(() => throwError(() => new Error('offline'))) };
    await TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const router = TestBed.inject(Router);

    const result = await firstValueFrom(TestBed.runInInjectionContext(
      () => moduleAccessGuard(route, {} as RouterStateSnapshot),
    ) as Observable<boolean | UrlTree>);

    expect(result).toBeInstanceOf(UrlTree);
    expect(router.serializeUrl(result as UrlTree)).toContain('access=unavailable');
  });
});
