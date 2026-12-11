import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { ApiClient } from '../../core/api/api-client.service';
import { HomePage } from './home.page';

describe('Tenant workspace dashboard', () => {
  it('shows permitted destinations and uses scoped API counts without requiring M15', async () => {
    const get = vi.fn((path: string) => {
      switch (path) {
        case 'auth/session': return of({ platform: false, admin: true });
        case '/m02/context': return of({
          modules: ['M01', 'M04', 'M05', 'M06', 'M15'],
          permissions: ['m04.enquiries.view', 'm05.quotations.view', 'm06.orders.view', 'm11.receipts.view'],
        });
        case '/m04/enquiries?page=1&pageSize=1': return of({ total: 2 });
        case '/m05/quotations?page=1&pageSize=1': return throwError(() => new Error('Unavailable'));
        case '/m06/orders?page=1&pageSize=1': return of({ total: 0 });
        default: throw new Error(`Unexpected request: ${path}`);
      }
    });
    await TestBed.configureTestingModule({
      imports: [HomePage],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap({}) } } },
        { provide: ApiClient, useValue: { get } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(HomePage);
    fixture.detectChanges();

    const page = fixture.nativeElement as HTMLElement;
    expect(page.querySelector('a[href="/m04/enquiries"]')?.textContent).toContain('2 records');
    expect(page.querySelector('a[href="/m05/quotations"]')?.textContent).toContain('Record count unavailable');
    expect(page.querySelector('a[href="/m06/orders"]')?.textContent).toContain('No records yet');
    expect(page.querySelector('a[href="/setup/company"]')).not.toBeNull();
    expect(page.querySelector('a[href="/m15/dashboard"]')).toBeNull();
    expect(page.querySelector('a[href="/m11/receipts"]')).toBeNull();
    expect(page.querySelector('a[href="/setup/platform"]')).toBeNull();
    expect(get).toHaveBeenCalledTimes(5);
  });
});
