import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { ApiClient } from '../../core/api/api-client.service';
import { SupplierOffer, SupplierSourcingComponent } from './supplier-sourcing.component';

describe('Supplier sourcing comparison', () => {
  it('loads branches through the procurement-scoped endpoint', async () => {
    const api = { get: vi.fn(() => of({ branches: [{ id: 'branch-1', name: 'Main branch' }] })) };
    await TestBed.configureTestingModule({
      imports: [SupplierSourcingComponent], providers: [{ provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(SupplierSourcingComponent);
    fixture.componentRef.setInput('products', []);
    fixture.componentRef.setInput('suppliers', []);
    fixture.detectChanges();
    expect(api.get).toHaveBeenCalledWith('/m07/supplier-offers/branches');
    expect(fixture.componentInstance.branchOptions()).toEqual([{ value: 'branch-1', label: 'Main branch' }]);
  });
  it('binds workbook confirmation to the selected branch and uploads the previewed file again', async () => {
    const changes = [{ rowNumber: 2, action: 'Create', supplier: 'North Quarry', productCode: 'AGG', rate: 10 }];
    const api = {
      get: vi.fn(() => of([])),
      post: vi.fn().mockReturnValueOnce(of({ rows: 1, previewToken: 'preview-token', changes }))
        .mockReturnValueOnce(of({ created: 1, updated: 0 })),
    };
    await TestBed.configureTestingModule({
      imports: [SupplierSourcingComponent], providers: [{ provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(SupplierSourcingComponent);
    const workspace = fixture.componentInstance;
    const workbook = new File(['working-file'], 'supplier-offers.xlsx');
    workspace.branchId = 'west';
    workspace.changeWorkbook(workbook);
    workspace.importWorkbook(false);
    expect(workspace.canConfirmWorkbook()).toBe(true);
    workspace.branchId = 'east';
    workspace.importWorkbook(true);
    expect(api.post).toHaveBeenCalledTimes(1);
    workspace.branchId = 'west';
    workspace.importWorkbook(true);
    const [preview, confirmation] = api.post.mock.calls;
    expect(preview[0]).toBe('/m07/supplier-offers/import/preview?branchId=west');
    expect(confirmation[0]).toBe('/m07/supplier-offers/import/confirm?branchId=west&previewToken=preview-token');
    expect(preview[1].get('file')).toBe(workbook);
    expect(confirmation[1].get('file')).toBe(workbook);
    expect(workspace.notice()).toContain('1 created and 0 updated');
    expect(workspace.canConfirmWorkbook()).toBe(false);
  });

  it('ranks comparable offers and leaves incomplete costs unknown', async () => {
    const offers = [
      { offerId: '1', supplierName: 'North Quarry', status: 'Eligible', landedCost: 120, effectiveUnitCost: 12, normalizedBaseRate: 10 },
      { offerId: '2', supplierName: 'River Materials', status: 'Expired', landedCost: 90, effectiveUnitCost: 9, normalizedBaseRate: 8 },
      { offerId: '3', supplierName: 'West Aggregates', status: 'Incomplete', landedCost: null, effectiveUnitCost: null },
    ].map(row => ({ ...row, productName: 'Aggregate', productId: 'product', purchaseUnitCode: 'T',
      rate: 10, effectiveFrom: '2026-12-01' } as SupplierOffer));
    const api = { get: vi.fn(() => of(offers)) };
    await TestBed.configureTestingModule({
      imports: [SupplierSourcingComponent], providers: [{ provide: ApiClient, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(SupplierSourcingComponent);
    fixture.componentRef.setInput('products', [{ productId: 'product', name: 'Aggregate', code: 'AGG', baseUnitCode: 'T' }]);
    fixture.componentRef.setInput('suppliers', []);
    fixture.componentRef.setInput('contextual', true);
    fixture.componentRef.setInput('initialBranch', 'branch');
    fixture.componentRef.setInput('initialProduct', 'product');
    fixture.componentRef.setInput('initialQuantity', 10);
    fixture.componentRef.setInput('initialDate', '2026-12-11');
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const view = fixture.nativeElement as HTMLElement;
    const rows = view.querySelectorAll('tbody tr');
    expect(rows[0].textContent).toContain('River Materials');
    expect(rows[0].textContent).not.toContain('Lowest');
    expect(rows[1].textContent).toContain('Lowest comparable');
    expect(rows[1].textContent).toContain('Lowest agreed rate per base unit');
    expect(rows[2].textContent).toContain('Unknown');
    expect(view.querySelector('.offers')?.textContent).toContain('Landed cost unknown');
    expect(api.get).toHaveBeenCalledWith(expect.stringContaining('quantity=10'));
  });
});
