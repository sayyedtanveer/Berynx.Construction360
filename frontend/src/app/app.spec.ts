import { Component } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
import { App } from './app';
import { routes } from './app.routes';
import { ApiClient } from './core/api/api-client.service';
import { navigationCatalogue } from './core/layout/navigation-catalogue';

@Component({ template: '<h1>Route content</h1><button>Filter</button>' })
class RouteContent {
  static instances = 0;
  constructor() { RouteContent.instances++; }
}

describe('App', () => {
  beforeEach(async () => {
    RouteContent.instances = 0;
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideHttpClient(),
        provideRouter([
          { path: '', component: RouteContent }, { path: 'roles', component: RouteContent },
          { path: 'login', component: RouteContent },
        ]),
        {
          provide: ApiClient,
          useValue: {
            get: (path: string) => of(path === 'm02/notifications' ? [] : {
              modules: [], permissions: [], scopeTypes: [], email: '', platform: false,
            }),
          },
        },
      ],
    }).compileComponents();
  });

  it('keeps the shell unmounted until workspace navigation succeeds', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('.app-layout')).toBeNull();

    const router = TestBed.inject(Router);
    await router.navigateByUrl('/');
    fixture.detectChanges();
    expect(element.querySelector('.app-layout')).not.toBeNull();
    expect(element.textContent).toContain('Route content');
    expect(RouteContent.instances).toBe(1);

    await router.navigateByUrl('/login');
    fixture.detectChanges();
    expect(element.querySelector('.app-layout')).toBeNull();
    expect(element.textContent).toContain('Route content');
    expect(RouteContent.instances).toBe(2);
  });

  it('focuses the new page heading and keeps focus on query-only navigation', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/');
    fixture.detectChanges();
    await router.navigateByUrl('/roles');
    fixture.detectChanges();
    await new Promise(requestAnimationFrame);
    const shell = fixture.nativeElement as HTMLElement;
    expect(document.activeElement).toBe(shell.querySelector('h1'));
    const filter = shell.querySelector<HTMLButtonElement>('#workspace-content button')!;
    filter.focus();
    await router.navigateByUrl('/roles?status=active');
    fixture.detectChanges();
    await new Promise(requestAnimationFrame);
    expect(document.activeElement).toBe(filter);
  });
});

describe('workspace destinations', () => {
  it('links each navigation item to a registered page and keeps company links separate from platform tenants', () => {
    const routesByPath = new Map(routes.map(route => ['/' + route.path, route]));
    const items = navigationCatalogue.flatMap(group => group.items);
    for (const item of items.flatMap(item => item.children ?? [item])) {
      expect(routesByPath.get(item.path!), item.label).toBeDefined();
    }
    expect(items.find(item => item.label === 'Company setup')?.path).toBe('/setup/company');
    expect(items.find(item => item.label === 'Branches & plants')?.path).toBe('/setup/locations');
    expect(items.find(item => item.label === 'Tenants')?.path).toBe('/setup/platform');
    expect(routesByPath.get('/setup/home')?.redirectTo).toBe('setup/company');
    expect(routesByPath.get('/m08/dispatch')?.title).toBe('Dispatch board · Berynx Construction 360');
  });
});
