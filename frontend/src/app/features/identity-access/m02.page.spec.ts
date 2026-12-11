import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { M02Page } from './m02.page';

describe('M02 users page', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [M02Page],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: { data: { screen: 'users' } },
          },
        },
      ],
    }).compileComponents();
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function loadUsersPage(permissions: string[]) {
    const fixture = TestBed.createComponent(M02Page);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/v1/m02/context').flush({ permissions, scopeTypes: ['All'] });
    http.expectOne('/api/v1/m02/users').flush([]);
    http.expectOne('/api/v1/m02/roles').flush({
      roles: [{
        roleId: 'role-1', roleKey: 'SalesManager', name: 'Sales Manager', description: '',
        isSystem: true, version: 1, permissionCodes: [],
      }],
    });
    http.expectOne('/api/v1/m02/scopes').flush({ branches: [], plants: [] });
    fixture.detectChanges();
    return { fixture, http };
  }

  it('does not show Add User controls without users.create permission', () => {
    const { fixture } = loadUsersPage(['users.view']);
    const page = fixture.nativeElement as HTMLElement;
    expect(page.textContent).toContain('does not have permission to add or edit tenant users');
    expect(page.querySelector('form.user-form')).toBeNull();
  });

  it('submits a new user through the authenticated M02 invitation API', () => {
    const { fixture, http } = loadUsersPage(['users.view', 'users.create']);
    const component = fixture.componentInstance;
    expect(component.can('users.create')).toBe(true);
    component.userForm = {
      displayName: 'Branch Sales',
      email: 'branch.sales@example.invalid',
      mobile: '+919876543210',
    };
    component.inviteUser();

    const request = http.expectOne('/api/v1/m02/users');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toMatchObject({
      displayName: 'Branch Sales',
      email: 'branch.sales@example.invalid',
      mobile: '+919876543210',
      roles: [{ roleKey: 'SalesManager', scopeType: 'All', scopeId: null }],
    });
    request.flush({ userId: 'new-user', inviteExpiresAt: '2027-01-01T00:00:00Z' });
    http.expectOne('/api/v1/m02/users').flush([]);
    http.expectOne('/api/v1/m02/context').flush({ permissions: ['users.view', 'users.create'], scopeTypes: ['All'] });
    http.expectOne('/api/v1/m02/roles').flush({ roles: [] });
    http.expectOne('/api/v1/m02/scopes').flush({ branches: [], plants: [] });
    fixture.detectChanges();
    expect(component.can('users.create')).toBe(true);
    expect((fixture.nativeElement as HTMLElement).textContent)
      .toContain('Invitation queued. The link expires in 72 hours.');
  });

  it('keeps the saved custom role selected after reloading permissions', () => {
    const { fixture, http } = loadUsersPage(['roles.edit']);
    const component = fixture.componentInstance;
    const role = {
      roleId: 'uat-m06-role', roleKey: 'custom-m06', name: 'M06 UAT Sales Orders',
      description: '', isSystem: false, version: 1, permissionCodes: [],
    };
    component.selectRole(role);
    component.togglePermission('m06.orders.view', true);
    component.saveRole();

    const update = http.expectOne('/api/v1/m02/roles/uat-m06-role');
    expect(update.request.body).toMatchObject({ permissions: ['m06.orders.view'], version: 1 });
    update.flush({ roleId: role.roleId, version: 2 });
    http.expectOne('/api/v1/m02/roles').flush({
      roles: [
        { ...role, roleId: 'system-role', isSystem: true },
        { ...role, version: 2, permissionCodes: ['m06.orders.view'] },
      ],
      permissions: [],
    });

    expect(component.selectedRole?.roleId).toBe(role.roleId);
    expect(component.selectedPermissions.has('m06.orders.view')).toBe(true);
    expect(component.notice).toBe('Role permissions saved.');
  });
});

describe('Roles and permissions page', () => {
  const system = {
    roleId: 'system', roleKey: 'Accountant', name: 'Accountant', description: '',
    isSystem: true, version: 1, permissionCodes: [],
  };
  const custom = {
    roleId: 'custom', roleKey: 'dispatch-reviewer', name: 'Dispatch reviewer', description: '',
    isSystem: false, version: 2, permissionCodes: [],
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [M02Page],
      providers: [
        provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { data: { screen: 'roles' } } } },
      ],
    }).compileComponents();
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('renders business names and grant descriptions while preserving the permission code when saving', async () => {
    const fixture = TestBed.createComponent(M02Page);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const permissions = [
      { permissionCode: 'm08.dispatch.view', module: 'm08', action: 'dispatch.view', description: 'View the dispatch board' },
      { permissionCode: 'm09.challans.view', module: 'M09', action: 'challans.view', description: 'View delivery challans' },
    ];
    http.expectOne('/api/v1/m02/roles').flush({ roles: [system, custom], permissions });
    http.expectOne('/api/v1/m02/context').flush({ permissions: ['roles.view', 'roles.edit'] });
    fixture.detectChanges();
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    expect(Array.from(page.querySelectorAll('legend'), legend => legend.textContent?.trim()))
      .toEqual(['Delivery challans', 'Dispatch & delivery']);
    expect(page.textContent).not.toContain('dispatch.view');
    expect(page.querySelector<HTMLInputElement>('.permission-item input')?.disabled).toBe(true);
    expect(page.textContent).not.toContain('New role');

    const selector = page.querySelector<HTMLSelectElement>('.compact-role-picker select')!;
    selector.value = custom.roleId;
    selector.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    const search = page.querySelector<HTMLInputElement>('input[type="search"]')!;
    search.value = 'dispatch';
    search.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    const matches = page.querySelectorAll<HTMLInputElement>('.permission-item input');
    expect(matches.length).toBe(1);
    expect(matches[0].disabled).toBe(false);
    matches[0].click();
    fixture.componentInstance.saveRole();

    const request = http.expectOne('/api/v1/m02/roles/custom');
    expect(request.request.body).toMatchObject({ permissions: ['m08.dispatch.view'], version: 2 });
    request.flush({ roleId: 'custom', version: 3 });
    http.expectOne('/api/v1/m02/roles').flush({
      roles: [system, { ...custom, version: 3, permissionCodes: ['m08.dispatch.view'] }], permissions,
    });
  });

  it('announces a cloned role while reloading the list and selects the new role', () => {
    const fixture = TestBed.createComponent(M02Page);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/v1/m02/roles').flush({ roles: [custom], permissions: [] });
    http.expectOne('/api/v1/m02/context').flush({ permissions: ['roles.view', 'roles.create'] });

    fixture.componentInstance.cloneRole(custom);
    const request = http.expectOne('/api/v1/m02/roles/custom/clone');
    expect(request.request.method).toBe('POST');
    const clone = { ...custom, roleId: 'clone', roleKey: 'dispatch-reviewer-copy', name: 'Dispatch reviewer copy', version: 1 };
    request.flush(clone, { status: 201, statusText: 'Created' });

    fixture.detectChanges();
    const page = fixture.nativeElement as HTMLElement;
    expect(page.querySelector('.notice.success[role="status"]')?.textContent).toBe('Role cloned.');

    http.expectOne('/api/v1/m02/roles').flush({ roles: [custom, clone], permissions: [] });
    fixture.detectChanges();
    expect(fixture.componentInstance.selectedRole?.roleId).toBe(clone.roleId);
    expect(page.querySelector('.notice.success[role="status"]')?.textContent).toBe('Role cloned.');
  });

  it('keeps the deletion confirmation separate from a failure to reload the list', () => {
    const fixture = TestBed.createComponent(M02Page);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/v1/m02/roles').flush({ roles: [custom], permissions: [] });
    http.expectOne('/api/v1/m02/context').flush({ permissions: ['roles.view', 'roles.cancel'] });
    const component = fixture.componentInstance;
    component.confirmingRoleDelete = true;

    component.deleteRole(custom);
    const request = http.expectOne('/api/v1/m02/roles/custom?version=2');
    expect(request.request.method).toBe('DELETE');
    request.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne('/api/v1/m02/roles').flush(
      { detail: 'Roles could not be reloaded.' }, { status: 500, statusText: 'Server Error' },
    );

    fixture.detectChanges();
    const page = fixture.nativeElement as HTMLElement;
    expect(page.querySelector('.role-confirm')).toBeNull();
    expect(page.querySelector('.notice.success[role="status"]')?.textContent).toBe('Role deleted.');
    expect(page.querySelector('.notice.error[role="alert"]')?.textContent).toBe('Roles could not be reloaded.');
  });
});
