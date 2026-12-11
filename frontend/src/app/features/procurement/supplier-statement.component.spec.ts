import { TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { vi } from 'vitest';
import { ApiClient } from '../../core/api/api-client.service';
import { SupplierStatementComponent } from './supplier-statement.component';

describe('Supplier statement', () => {
  it('loads branch-scoped choices, prevents a duplicate request, and clears results when the branch changes', async () => {
    const request = new Subject<unknown>();
    const branches = [{ id: 'west', name: 'West' }, { id: 'east', name: 'East' }];
    const api = {
      get: vi.fn((path: string) => path.includes('/options')
        ? of({ branches, suppliers: path.endsWith('branchId=west') ? [{ id: 'supplier-1', name: 'Aggregates' }] : [] })
        : request),
      getBlob: vi.fn(() => throwError(() => ({ status: 409 }))),
    };
    await TestBed.configureTestingModule({
      imports: [SupplierStatementComponent], providers: [{ provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(SupplierStatementComponent);
    const root = fixture.nativeElement as HTMLElement;
    const render = async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();
    };
    const choose = async (name: string, value: string) => {
      const field = root.querySelector<HTMLSelectElement>(`select[name="${name}"]`)!;
      field.value = value;
      field.dispatchEvent(new Event('change', { bubbles: true }));
      await render();
    };
    await render();
    expect(root.querySelector<HTMLSelectElement>('select[name="supplier"]')?.disabled).toBe(true);
    await choose('branch', 'west');
    expect(api.get).toHaveBeenLastCalledWith('/m07/supplier-statements/options?branchId=west', expect.anything());
    await choose('supplier', 'supplier-1');

    const form = root.querySelector('form')!;
    for (let i = 0; i < 2; i++) form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    expect(api.get).toHaveBeenCalledTimes(3);
    expect(api.get).toHaveBeenLastCalledWith(expect.stringContaining('branchId=west&supplierId=supplier-1'), expect.anything());
    request.next({
      branch: 'West', supplier: 'Aggregates', opening: 500, credit: 1000, debit: 1400, closing: 100,
      ageing: { asOf: '2026-12-10', current: 500, pastDue30: 0, pastDue60: 0, pastDue90: 0, pastDueOver90: 0, total: 500 },
      total: 1, page: 1, pageSize: 25, entries: [{
        lineId: 'line-1', date: '2026-12-10', number: 'V-001', kind: 'Payment', reference: 'Transfer', debit: 1400, credit: 0,
      }],
    });
    request.complete();
    await render();
    expect(root.textContent).toContain('Closing balance');
    expect(root.textContent).toContain('₹100.00');
    expect(root.textContent).toContain('V-001');
    expect(root.textContent).toContain('Open bill ageing');
    [...root.querySelectorAll('button')].find(button => button.textContent?.trim() === 'Download CSV')!.click();
    await render();
    expect(api.getBlob).toHaveBeenCalledWith(expect.stringContaining('/export.csv?branchId=west&supplierId=supplier-1'), expect.anything());
    expect(root.textContent).toContain('Choose a shorter period to export.');

    await choose('branch', 'east');
    expect(root.textContent).not.toContain('V-001');
    expect(root.textContent).not.toContain('Download CSV');
    expect(root.textContent).toContain('No suppliers with verified postings were found in this branch.');
  });
});
