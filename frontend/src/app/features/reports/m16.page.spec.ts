import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { ApiClient } from '../../core/api/api-client.service';
import { M16Page } from './m16.page';

describe('M16Page', () => {
  it('loads the supported report catalogue', async () => {
    const api = { get: vi.fn(() => of({ available: ['R-S03'], pending: [] })), getBlob: vi.fn(() => of(new Blob())) };
    await TestBed.configureTestingModule({
      imports: [M16Page], providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(M16Page);
    fixture.detectChanges();
    await fixture.whenStable();
    expect(api.get).toHaveBeenCalledWith('/m16/catalog');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Pending orders');
  });

  it('opens the ageing invoice and exports the completed result after criteria are changed', async () => {
    const api = {
      get: vi.fn((path: string) => of(path === '/m16/catalog'
        ? { available: ['R-A01', 'R-S03'], pending: [] }
        : { reportCode: 'R-A01', from: '2026-12-10', to: '2026-12-10', columns: ['Invoice', 'Outstanding'],
          rows: [{ Invoice: 'INV-1', Outstanding: 100 }], totals: { Outstanding: 100 },
          sourceRecordIds: ['invoice-1'], snapshotToken: 'fixture-token' })),
      getBlob: vi.fn(() => throwError(() => ({ status: 409 }))),
    };
    await TestBed.configureTestingModule({
      imports: [M16Page], providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(M16Page);
    fixture.detectChanges();
    const report = fixture.componentInstance;
    report.code = 'R-A01';
    report.branchId = 'branch-1';
    report.ageingBucket = 'Current';
    report.ageingAsOf = '2026-12-10';
    report.run();
    fixture.detectChanges();
    await fixture.whenStable();
    expect(api.get).toHaveBeenLastCalledWith('/m16/reports/R-A01?branchId=branch-1&to=2026-12-10&ageingBucket=Current');
    const page = fixture.nativeElement as HTMLElement;
    expect(page.querySelector('a[href="/m10/invoices?record=invoice-1"]')?.textContent).toContain('INV-1');
    report.code = 'R-S03';
    report.branchId = 'branch-2';
    report.exportCsv();
    expect(api.getBlob).toHaveBeenCalledWith('/m16/reports/R-A01/export.csv?branchId=branch-1&to=2026-12-10&ageingBucket=Current&from=2026-12-10&snapshot=fixture-token');
    expect(report.error()).toBe('The report changed. Run it again before exporting.');
  });

  it('uses goods receipt filters and links each result to its exact receipt', async () => {
    const api = {
      get: vi.fn((path: string) => of(path === '/m16/catalog'
        ? { available: ['R-P03'], pending: [] }
        : { reportCode: 'R-P03', from: '2026-12-10', to: '2026-12-10', columns: ['Goods receipt', 'Unbilled quantity'],
          rows: [{ 'Goods receipt': 'GRN-1', 'Unbilled quantity': 3 }], totals: {},
          sourceRecordIds: ['receipt-1'], snapshotToken: 'receipt-token' })),
      getBlob: vi.fn(() => throwError(() => ({ status: 409 }))),
    };
    await TestBed.configureTestingModule({
      imports: [M16Page], providers: [provideRouter([]), { provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(M16Page);
    fixture.detectChanges();
    const report = fixture.componentInstance;
    report.goodsReceivedAsOf = '2026-12-10';
    report.supplier = 'Supply Co.';
    report.purchaseProduct = 'Aggregate';
    report.minimumAgeDays = 5;
    report.customerId = 'previous-report-filter';
    report.run();
    fixture.detectChanges();
    await fixture.whenStable();

    expect(api.get).toHaveBeenLastCalledWith('/m16/reports/R-P03?to=2026-12-10&supplier=Supply+Co.&product=Aggregate&minimumAgeDays=5');
    const page = fixture.nativeElement as HTMLElement;
    expect(page.querySelector('a[href="/m07/procurement/goods-receipts/receipt-1"]')?.textContent).toContain('GRN-1');
    report.purchaseProduct = 'New filter';
    report.exportCsv();
    expect(api.getBlob).toHaveBeenCalledWith('/m16/reports/R-P03/export.csv?to=2026-12-10&supplier=Supply+Co.&product=Aggregate&minimumAgeDays=5&from=2026-12-10&snapshot=receipt-token');
  });
});
