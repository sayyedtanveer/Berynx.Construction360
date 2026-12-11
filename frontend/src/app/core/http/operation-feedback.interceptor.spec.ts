import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { apiErrorInterceptor } from './api-error.interceptor';
import { HttpErrorService } from './http-error.service';
import { operationFeedbackInterceptor } from './operation-feedback.interceptor';
import { OperationFeedbackService } from './operation-feedback.service';

describe('workspace operation feedback', () => {
  beforeEach(() => TestBed.configureTestingModule({
    providers: [
      provideHttpClient(withInterceptors([operationFeedbackInterceptor, apiErrorInterceptor])),
      provideHttpClientTesting(),
    ],
  }));
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('shares simultaneous identical writes and reports the response once', () => {
    const client = TestBed.inject(HttpClient);
    const feedback = TestBed.inject(OperationFeedbackService);
    const requests = TestBed.inject(HttpTestingController);
    const responses: unknown[] = [];
    const path = '/api/v1/platform/tenants/tenant-1/subscription';
    client.put(path, { version: 3, reason: 'Add deliveries' }).subscribe(value => responses.push(value));
    client.put(path, { version: 3, reason: 'Add deliveries' }).subscribe(value => responses.push(value));
    expect(feedback.progress()).toBe('Saving changes…');
    requests.expectOne(path).flush({ version: 4 });
    expect(responses).toEqual([{ version: 4 }, { version: 4 }]);
    expect(feedback.progress()).toBeUndefined();
    expect(feedback.notice()?.message).toBe('Plan and module access saved.');

    client.put(path, { version: 4, reason: 'Another deliberate change' }).subscribe();
    requests.expectOne(path).flush({ version: 4, unchanged: true });
    expect(feedback.notice()?.kind).toBe('info');
  });

  it('shows approval and field validation outcomes without showing them as successful posting', () => {
    const client = TestBed.inject(HttpClient);
    const feedback = TestBed.inject(OperationFeedbackService);
    const errors = TestBed.inject(HttpErrorService);
    const requests = TestBed.inject(HttpTestingController);
    const path = '/api/v1/m07/purchase-orders/order/supplier-invoices';
    client.post(path, {}).subscribe();
    requests.expectOne(path).flush({ status: 'Pending approval' }, { status: 202, statusText: 'Accepted' });
    expect(feedback.notice()).toEqual({ kind: 'info', message: 'Saved and awaiting approval.' });

    const activate = '/api/v1/platform/tenants/tenant-1/subscription/activate';
    client.post(activate, {}).subscribe({ error: () => {} });
    requests.expectOne(activate).flush(
      { title: 'Validation failed.', errors: { endsAt: ['Set an end date in the future.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    expect(feedback.notice()).toBeNull();
    expect(errors.notice()?.message).toBe('Set an end date in the future.');
    client.post(activate, { endsAt: '2028-01-01' }).subscribe();
    requests.expectOne(activate).flush({ status: 'Active' });
    expect(errors.notice()).toBeNull();
    expect(feedback.notice()?.message).toBe('Subscription activated.');
  });

  it('excludes previews and background maintenance and preserves writes with a different payload', () => {
    const client = TestBed.inject(HttpClient);
    const feedback = TestBed.inject(OperationFeedbackService);
    const requests = TestBed.inject(HttpTestingController);
    for (const path of ['/api/v1/openings/preview', '/api/v1/m19/reminders/refresh']) {
      client.post(path, {}).subscribe();
      expect(feedback.progress()).toBeUndefined();
      requests.expectOne(path).flush({});
      expect(feedback.notice()).toBeNull();
    }
    const path = '/api/v1/m14/expenses';
    client.post(path, { reference: 'first' }).subscribe();
    client.post(path, { reference: 'second' }).subscribe();
    const writes = requests.match(path);
    expect(writes).toHaveLength(2);
    expect(feedback.progress()).toContain('2 changes');
    for (const write of writes) write.flush({});
    expect(feedback.progress()).toBeUndefined();
    expect(feedback.notice()?.message).toBe('Changes saved in Expenses.');
  });
});
