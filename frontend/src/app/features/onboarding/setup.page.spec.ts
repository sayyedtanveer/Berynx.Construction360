import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { of, Subject, throwError } from 'rxjs';
import { vi } from 'vitest';
import { ApiClient } from '../../core/api/api-client.service';
import { SetupPage } from './setup.page';

describe('Setup screens', () => {
  async function render(
    page: string,
    state: object,
    session: object = { authenticated: true, admin: true },
  ) {
    const calls: string[] = [];
    const requests: Array<{ method: string; path: string; body?: unknown }> = [];
    const client = {
      get: (path: string) => {
        calls.push(path);
        const data = state as Record<string, unknown>;
        if (path === 'auth/session') return of(session);
        if (path === 'm02/context') return of(data['access'] ?? {});
        if (path === 'platform/plans') return of(data['plans'] ?? []);
        if (path === 'platform/modules') return of(data['modules'] ?? []);
        if (path.startsWith('platform/tenants?page=')) return of(data['tenants'] ?? []);
        if (path.endsWith('/first-invitation')) return data['invitationReadFailed']
          ? throwError(() => new Error('Invitation unavailable')) : of(data['firstInvitation'] ?? {});
        if (path.endsWith('/audit')) return data['auditReadFailed']
          ? throwError(() => new Error('Audit unavailable')) : of(data['audit'] ?? []);
        if (path.startsWith('platform/tenants/')) {
          if (data['licenceReadFailed']) return throwError(() => new Error('Licence refresh failed.'));
          return of(data['tenantDetail'] ?? {});
        }
        if (path.startsWith('onboarding/usage')) return of(data);
        return of(data);
      },
      post: (path: string, body?: unknown) => {
        requests.push({ method: 'POST', path, body });
        return of({ rows: [], difference: 0, errors: [], tenantId: 'tenant-1' });
      },
      put: (path: string, body?: unknown) => {
        requests.push({ method: 'PUT', path, body });
        const pending = (state as Record<string, unknown>)['pendingAssignment'];
        if (path.endsWith('/subscription') && pending instanceof Subject) return pending;
        return of({});
      },
    };
    await TestBed.configureTestingModule({
      imports: [SetupPage],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { data: { page } } } },
        { provide: ApiClient, useValue: client },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(SetupPage);
    const initialLoad = vi.spyOn(fixture.componentInstance, 'load');
    fixture.detectChanges();
    await initialLoad.mock.results[0].value;
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, calls, requests, element: fixture.nativeElement as HTMLElement };
  }
  it('disables go-live and links a failed check to the correct form', async () => {
    const { element } = await render('checklist', {
      checks: [{ label: 'Bank account', route: 'accounts', passed: false }],
    });
    expect(element.querySelector<HTMLButtonElement>('button')?.disabled).toBe(true);
    expect(element.querySelector('a[href="/setup/accounts"]')?.textContent).toContain(
      'Bank account',
    );
  });
  it('resumes the server progress and displays the read-only banner', async () => {
    const { element } = await render('wizard', { progress: 50, status: 'Suspended' });
    expect(element.querySelector('progress')?.value).toBe(50);
    expect(element.textContent).toContain('Read-only');
    expect(element.querySelector('a[href="/m03/units"]')).toBeNull();
  });
  it('guides entitled company admins to the setup workbook', async () => {
    const { element } = await render('wizard', {
      progress: 50, access: { modules: ['M03'], permissions: ['masters.view', 'masters.import'] },
    });
    expect(element.querySelector('a[href="/m03/units"]')?.textContent).toContain('setup workbook');
    expect(element.textContent).toContain('units before conversions and products');
  });
  it('does not request the platform list for a tenant principal', async () => {
    const { element, calls } = await render('platform', {});
    expect(calls).toEqual(['auth/session']);
    expect(element.querySelector('[role="alert"]')?.textContent).toContain(
      'Platform administrator',
    );
  });
  it('loads the platform tenant workspace only for a PlatformAdmin session', async () => {
    const { calls, element } = await render(
      'platform',
      { plans: [], modules: [], tenants: [] },
      { authenticated: true, platform: true },
    );
    expect(calls).toEqual([
      'auth/session',
      'platform/plans',
      'platform/modules',
      'platform/tenants?page=1',
    ]);
    expect(element.textContent).toContain('Create tenant');
    expect(element.textContent).toContain('Create a plan');
  });

  it('shows the active tenant administrator when the invitation record is missing', async () => {
    const { fixture, element } = await render('platform', {
      tenantDetail: { name: 'Legacy tenant', status: 'Active' },
      firstInvitation: {
        status: 'No invitation record',
        activeAdministratorEmails: ['admin@example.invalid'],
      },
    }, { authenticated: true, platform: true });

    await fixture.componentInstance.openTenant({ tenantId: 'tenant-1' });
    fixture.detectChanges();

    expect(element.textContent).toContain('Active tenant administrators');
    expect(element.textContent).toContain('admin@example.invalid');
    expect(element.textContent).toContain('No invitation record');
    expect(element.textContent).not.toContain('Copy activation link');
  });
  it('groups licence details and sends lifecycle changes through the existing tenant endpoint', async () => {
    const tenant = { tenantId: 'tenant-1', name: 'Review Construction', plan: 'Standard', status: 'Trial' };
    const { fixture, element, requests } = await render('platform', {
      tenants: [tenant],
      modules: [{ moduleCode: 'M08', name: 'Dispatch & delivery', isCore: false, isActive: true }],
      tenantDetail: {
        ...tenant, subscription: { planCode: 'standard', status: 'Trial', version: 3, endsAt: '2028-02-01T00:00:00Z' },
        usage: { users: 4, storageBytes: 1048576, quotas: { users: 10, storageBytes: 1073741824 } },
        entitlements: [{ moduleCode: 'M08', source: 'AddOn', isEnabled: true }],
      },
      firstInvitation: { status: 'Pending', email: 'admin@example.invalid' },
      audit: [{ eventId: 'event-1', at: '2027-09-01T00:00:00Z', action: 'Tenant provisioned', reason: 'Pilot' }],
    }, { authenticated: true, platform: true });
    await fixture.componentInstance.openTenant(tenant);
    fixture.detectChanges();

    expect(element.querySelector('#tenant-detail-heading')?.textContent).toBe('Review Construction licence');
    expect(element.querySelector('.licence-quota meter')?.getAttribute('aria-labelledby')).toBe('licence-quota-0');
    expect(element.textContent).toContain('1 MiB');
    expect(element.textContent).toContain('Dispatch & delivery');
    expect(element.textContent).not.toContain('Licence change history');

    const tab = (label: string) => Array.from(element.querySelectorAll<HTMLButtonElement>('.licence-tabs button'))
      .find(button => button.textContent?.trim() === label)!;
    tab('History').click();
    fixture.detectChanges();
    expect(element.textContent).toContain('Tenant provisioned');
    expect(element.textContent).not.toContain('Usage and quotas');

    tab('Lifecycle').click();
    fixture.detectChanges();
    await fixture.whenStable();
    const action = element.querySelector<HTMLSelectElement>('select[name="licenceAction"]')!;
    action.value = 'activate';
    action.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    expect(element.querySelector('input[name="actionEnd"]')).toBeTruthy();
    fixture.componentInstance.actionEndsAt = '';
    fixture.componentInstance.actionReason = 'Approved activation';
    await fixture.componentInstance.runSubscriptionAction();
    expect(requests).toHaveLength(0);
    fixture.componentInstance.actionEndsAt = '2028-04-01T12:00';
    await fixture.componentInstance.runSubscriptionAction();
    expect(requests[0]).toMatchObject({
      method: 'POST', path: 'platform/tenants/tenant-1/subscription/activate',
      body: { version: 3, reason: 'Approved activation' },
    });
    expect(fixture.componentInstance.licenceView).toBe('lifecycle');
  });

  it('blocks repeat plan clicks and clears the refresh warning after a successful retry', async () => {
    const pendingAssignment = new Subject<Record<string, unknown>>();
    const tenant = { tenantId: 'tenant-1', name: 'Review Construction', plan: 'Standard', status: 'Trial' };
    const state = {
      pendingAssignment, licenceReadFailed: false, tenants: [tenant],
      plans: [{ planCode: 'standard', name: 'Standard', version: 1 }, { planCode: 'growth', name: 'Growth', version: 1 }],
      tenantDetail: {
        ...tenant,
        subscription: { planCode: 'standard', planVersion: 1, status: 'Trial', version: 3,
          startsAt: '2026-12-01T09:10:15.123Z', endsAt: '2028-02-01T00:00:42.456Z' },
      },
    };
    const { fixture, element, requests } = await render('platform', state, { authenticated: true, platform: true });
    const page = fixture.componentInstance;
    await page.openTenant(tenant);
    page.licenceView = 'plan';
    fixture.changeDetectorRef.markForCheck();
    fixture.detectChanges();
    expect(element.querySelector('button[type="submit"][disabled]')).toBeTruthy();
    expect(element.textContent).toContain('Activate in Lifecycle');
    expect(element.querySelector('[name="subscriptionStatus"]')).toBeNull();

    page.assignment['planCode'] = 'growth';
    page.assignment['reason'] = 'Move to Growth';
    const save = page.assignSubscription();
    await page.assignSubscription();
    expect(requests).toHaveLength(1);
    expect(requests[0].body).toMatchObject({
      planCode: 'growth', startsAt: state.tenantDetail.subscription.startsAt, endsAt: state.tenantDetail.subscription.endsAt,
    });
    state.licenceReadFailed = true;
    pendingAssignment.next({ version: 4 });
    await save;
    expect(page.notice).toBe('Plan and module access saved.');
    expect(page.licenceNeedsRefresh).toBe(true);
    await page.assignSubscription();
    expect(requests).toHaveLength(1);

    fixture.detectChanges();
    expect(element.querySelector('[role="alert"]')?.textContent).toContain('The change was saved');
    const reloadButton = Array.from(element.querySelectorAll('button'))
      .find(button => button.textContent?.trim() === 'Reload licence');
    expect(reloadButton).toBeDefined();
    state.licenceReadFailed = false;
    state.tenantDetail.subscription.planCode = 'growth';
    state.tenantDetail.subscription.version = 4;
    const refresh = vi.spyOn(page, 'refreshLicence');
    reloadButton!.click();
    await refresh.mock.results[0].value;
    fixture.detectChanges();

    expect(page.licenceNeedsRefresh).toBe(false);
    expect(element.querySelector('[role="alert"]')).toBeNull();
    expect(element.textContent).toContain('Plan and module access saved.');
    expect(element.textContent).not.toContain('Reload licence');
    expect(requests).toHaveLength(1);
  });

  it('keeps licence controls available if supplemental sections fail and reloads those sections', async () => {
    const tenant = { tenantId: 'tenant-1', name: 'Review Construction', status: 'Active' };
    const state = { tenants: [tenant], tenantDetail: tenant, invitationReadFailed: true, auditReadFailed: true };
    const { fixture, element } = await render('platform', state, { authenticated: true, platform: true });
    const page = fixture.componentInstance;
    await page.openTenant(tenant);
    fixture.detectChanges();
    expect(element.textContent).toContain('Review Construction licence');
    expect(element.textContent).toContain('Invitation details are unavailable.');
    expect(page.error).toBe('');
    Array.from(element.querySelectorAll<HTMLButtonElement>('.licence-tabs button'))
      .find(button => button.textContent?.trim() === 'History')!.click();
    fixture.detectChanges();
    expect(element.textContent).toContain('Licence history is unavailable.');
    expect(element.textContent).not.toContain('No licence changes recorded.');

    state.invitationReadFailed = false;
    state.auditReadFailed = false;
    await page.refreshLicence();
    fixture.detectChanges();
    expect(element.textContent).toContain('No licence changes recorded.');
  });

  it('keeps plan changes disabled for a suspended subscription and exposes the existing lifecycle action', async () => {
    const tenant = { tenantId: 'tenant-1', name: 'Review Construction', status: 'Suspended' };
    const { fixture, element, requests } = await render('platform', {
      tenants: [tenant], tenantDetail: { ...tenant, subscription: {
        planCode: 'standard', status: 'Suspended', version: 4, startsAt: '2026-12-01T09:10:15Z', endsAt: '2028-02-01T00:00:00Z',
      } },
    }, { authenticated: true, platform: true });
    const page = fixture.componentInstance;
    await page.openTenant(tenant);
    page.licenceView = 'plan';
    fixture.detectChanges();
    expect(element.querySelector<HTMLFieldSetElement>('fieldset[aria-label="Plan and term"]')?.disabled).toBe(true);
    expect(element.textContent).toContain('Reactivate the subscription in Lifecycle');
    page.assignment['planCode'] = 'growth';
    page.assignment['reason'] = 'Change plan';
    await page.assignSubscription();
    expect(requests).toHaveLength(0);
    page.openLicenceLifecycle();
    expect(page.availableLicenceActions.map(action => action.id)).toContain('reactivate');
  });

  it('includes the monthly API request quota when creating a plan', async () => {
    const { fixture, requests } = await render(
      'plans',
      {
        plans: [],
        modules: [
          { moduleCode: 'M01', name: 'Onboarding', isCore: true, isActive: true },
          { moduleCode: 'M02', name: 'Identity', isCore: true, isActive: true },
        ],
      },
      { authenticated: true, platform: true },
    );
    fixture.componentInstance.planForm['planCode'] = 'launch';
    fixture.componentInstance.planForm['name'] = 'Launch';
    fixture.componentInstance.planForm['maxUsers'] = 10;
    fixture.componentInstance.planForm['maxStorageBytes'] = 100000;
    fixture.componentInstance.planForm['maxDocumentsPerMonth'] = 1000;
    fixture.componentInstance.planForm['maxMessagesPerMonth'] = 100;
    fixture.componentInstance.planForm['maxApiRequestsPerMonth'] = 50000;
    fixture.componentInstance.planForm['trialDays'] = 14;
    await fixture.componentInstance.savePlan();

    expect(requests.find((request) => request.path === 'platform/plans')?.body).toMatchObject({
      maxApiRequestsPerMonth: 50000,
    });
  });
});
